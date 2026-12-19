namespace PICXY.Pad.UnitTests;

using PICXY.Pad.Core.Exceptions;
using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Core.Models;
using PICXY.Pad.Virtual;
using PICXY.Pad.Virtual.Backends;
using Xunit;

/// <summary>Phase 5: slots, routing, feedback guard, duplicate prevention, recovery.</summary>
public class VirtualControllerServiceTests : IDisposable
{
    private readonly string _dir =
        Path.Combine(Path.GetTempPath(), "picxy-virtual-" + Guid.NewGuid().ToString("N"));
    private readonly string _statePath;

    public VirtualControllerServiceTests()
    {
        Directory.CreateDirectory(_dir);
        _statePath = Path.Combine(_dir, "virtual-controllers.json");
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch { /* best effort */ }
    }

    private static VirtualControllerConfiguration Config(int slot = 0, string type = "Xbox360") => new()
    {
        OutputType = type,
        SourceDeviceId = "phys-1",
        SlotIndex = slot,
    };

    private static ControllerState StateWithSouth() => new()
    {
        Buttons = Buttons.Mask(ButtonId.South),
        LeftTrigger = 1f,
    };

    // ===== Honest unavailable state =====

    [Fact]
    public async Task UnconfiguredBackend_ReportsNotInstalled_AndAttachFailsHonestly()
    {
        var service = new VirtualControllerService(new UnconfiguredBackend(), _statePath);

        var status = await service.GetStatusAsync();
        Assert.Equal(BackendStatus.NotInstalled, status.Status);

        await Assert.ThrowsAsync<BackendException>(() => service.AttachAsync(Config()));
        Assert.All(service.GetSlots(), s => Assert.False(s.Occupied));
    }

    // ===== Slot lifecycle (simulated backend, clearly labeled) =====

    [Fact]
    public async Task Simulation_AttachThenDetach_ManagesSlotAndOutputRegistry()
    {
        var sim = new SimulatedVirtualBackend();
        var service = new VirtualControllerService(new UnconfiguredBackend(), _statePath);
        await service.UseBackendAsync(sim);

        int slot = await service.AttachAsync(Config());
        Assert.Equal(0, slot);

        var slots = service.GetSlots();
        Assert.True(slots[0].Occupied);
        Assert.Equal("Xbox360", slots[0].OutputType);
        Assert.True(slots[0].IsSimulated);
        Assert.StartsWith("virtual:", slots[0].VirtualDeviceId);

        // Output registry: the virtual id is refused as an input source.
        Assert.True(service.IsOutputDevice(slots[0].VirtualDeviceId!));

        await service.DetachAsync(slot);
        Assert.False(service.GetSlots()[0].Occupied);
        Assert.Single(sim.Controllers);
        Assert.True(sim.Controllers[0].Released); // detach always releases first
    }

    [Fact]
    public async Task Attach_FifthController_Rejected()
    {
        var service = new VirtualControllerService(new SimulatedVirtualBackend(), _statePath);

        for (int i = 0; i < VirtualControllerService.MaxSlots; i++)
            await service.AttachAsync(Config(slot: i));

        var ex = await Assert.ThrowsAsync<PicxyException>(() => service.AttachAsync(Config()));
        Assert.Contains("slots are occupied", ex.Message);
    }

    // ===== Output routing =====

    [Fact]
    public async Task RouteState_EncodesAndSubmits_ToAttachedController()
    {
        var sim = new SimulatedVirtualBackend();
        var service = new VirtualControllerService(new UnconfiguredBackend(), _statePath);
        await service.UseBackendAsync(sim);
        await service.AttachAsync(Config());

        service.RouteState(StateWithSouth());

        var controller = Assert.Single(sim.Controllers);
        Assert.Equal(1, controller.StateCount);
        Assert.NotNull(controller.LastReport);
        Assert.Equal(1, controller.LastReport![0] & 1);          // South = bit 0
        Assert.Equal(255, controller.LastReport![2]);            // L2 fully pressed
        Assert.Equal(1, service.TotalRoutedStates);
    }

    [Fact]
    public async Task RouteState_WhenRoutingDisabled_SubmitsNothing()
    {
        var sim = new SimulatedVirtualBackend();
        var service = new VirtualControllerService(new UnconfiguredBackend(), _statePath);
        await service.UseBackendAsync(sim);
        await service.AttachAsync(Config());

        service.RoutingEnabled = false;
        service.RouteState(StateWithSouth());

        Assert.Equal(0, sim.Controllers[0].StateCount);
        Assert.Equal(0, service.TotalRoutedStates);
    }

    [Fact]
    public async Task RouteState_WithoutAttachedController_IsNoOp()
    {
        var service = new VirtualControllerService(new SimulatedVirtualBackend(), _statePath);
        service.RouteState(StateWithSouth());
        Assert.Equal(0, service.TotalRoutedStates);
    }

    // ===== Feedback-loop prevention =====

    [Fact]
    public async Task FeedbackGuard_RefusesReentrantRouting()
    {
        var sim = new SimulatedVirtualBackend();
        var service = new VirtualControllerService(new UnconfiguredBackend(), _statePath);
        await service.UseBackendAsync(sim);
        await service.AttachAsync(Config());

        // Attach happened above — wire the malicious re-entry hook.
        var controller = sim.Controllers[0];
        controller.BeforeSubmit = _ => service.RouteState(StateWithSouth()); // echo!

        service.RouteState(StateWithSouth());

        Assert.Equal(1, service.FeedbackGuardTrips);
        Assert.Equal(1, controller!.StateCount); // only the original submit landed
        Assert.Equal(1, service.TotalRoutedStates);
    }

    // ===== Duplicate-input prevention =====

    [Fact]
    public async Task DuplicateInput_PrefixedVirtualIds_AreAlwaysBlocked()
    {
        var service = new VirtualControllerService(new SimulatedVirtualBackend(), _statePath);

        Assert.True(service.IsOutputDevice("virtual:deadbeef"));
        Assert.True(service.IsOutputDevice("VIRTUAL:cafe"));   // scheme is case-insensitive
        Assert.False(service.IsOutputDevice("hid-vid054c-pid0ce6"));
        Assert.Equal(2, service.DuplicateInputBlocks);         // only blocked ids count
    }

    // ===== Crash recovery =====

    [Fact]
    public async Task CrashRecovery_RecreatesSimulatedSlot_FromPersistedState()
    {
        // Run 1: attach, then "crash" (no clean detach — state file remains).
        var service1 = new VirtualControllerService(new SimulatedVirtualBackend(), _statePath);
        await service1.AttachAsync(Config(slot: 0, type: "DualShock4"));
        Assert.True(File.Exists(_statePath));

        // Run 2: fresh service + fresh backend, same state file.
        var sim2 = new SimulatedVirtualBackend();
        var service2 = new VirtualControllerService(new UnconfiguredBackend(), _statePath);
        await service2.UseBackendAsync(sim2);
        await service2.RecoverAsync();

        var slot = service2.GetSlots()[0];
        Assert.True(slot.Occupied);
        Assert.Equal("DualShock4", slot.OutputType);
        Assert.Equal("phys-1", slot.SourceDeviceId);
        Assert.Single(sim2.Controllers);
    }

    [Fact]
    public async Task CrashRecovery_WithUnconfiguredBackend_DropsStaleEntries()
    {
        var service1 = new VirtualControllerService(new SimulatedVirtualBackend(), _statePath);
        await service1.AttachAsync(Config());

        // Run 2: no usable backend → stale entries dropped, file rewritten empty.
        var service2 = new VirtualControllerService(new UnconfiguredBackend(), _statePath);
        await service2.RecoverAsync();

        Assert.All(service2.GetSlots(), s => Assert.False(s.Occupied));
        var json = await File.ReadAllTextAsync(_statePath);
        Assert.Equal("[]", json.Replace("\r", "").Replace("\n", "").Replace(" ", ""));
    }

    // ===== Emergency release =====

    [Fact]
    public async Task EmergencyStop_DetachesAll_ClearsState_RaisesEvent()
    {
        var service = new VirtualControllerService(new SimulatedVirtualBackend(), _statePath);
        await service.AttachAsync(Config(slot: 0));
        await service.AttachAsync(Config(slot: 1, type: "DualSense"));

        string? reason = null;
        service.EmergencyStopped += (_, r) => reason = r;

        await service.EmergencyStopAsync();

        Assert.All(service.GetSlots(), s => Assert.False(s.Occupied));
        Assert.False(File.Exists(_statePath));
        Assert.Equal("emergency-release", reason);
    }

    // ===== Backend swap =====

    [Fact]
    public async Task UseBackend_SwapDetachesExistingControllers()
    {
        var sim1 = new SimulatedVirtualBackend();
        var service = new VirtualControllerService(new UnconfiguredBackend(), _statePath);
        await service.UseBackendAsync(sim1);
        await service.AttachAsync(Config());

        var sim2 = new SimulatedVirtualBackend();
        await service.UseBackendAsync(sim2);

        Assert.All(service.GetSlots(), s => Assert.False(s.Occupied));
        Assert.True(sim1.Controllers[0].Released);
        Assert.Empty(sim2.Controllers);
    }
}
