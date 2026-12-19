namespace PICXY.Pad.Virtual.Backends;

using PICXY.Pad.Core.Exceptions;
using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Core.Models;

/// <summary>
/// Deterministic SIMULATED backend for unit tests and the clearly-labeled UI
/// demo mode. It never claims to be real hardware: status messages say
/// "simulated", controllers expose <see cref="SimulatedVirtualController.IsSimulated"/>
/// and reports never leave this process.
/// </summary>
public sealed class SimulatedVirtualBackend : IVirtualControllerBackend
{
    private readonly object _gate = new();

    public string Name => "Simulated (testing only)";
    public bool Initialized { get; private set; }
    public int CreatedCount { get; private set; }
    public int RemovedCount { get; private set; }

    /// <summary>Every controller this backend created (test inspection).</summary>
    public List<SimulatedVirtualController> Controllers { get; } = [];

    public Task<BackendStatusInfo> GetStatusAsync(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            return Task.FromResult(new BackendStatusInfo
            {
                Status = Initialized ? BackendStatus.Running : BackendStatus.Ready,
                Message = "Simulated backend — no real device is created (testing/demo only).",
                Version = "sim-1",
            });
        }
    }

    public Task InitializeAsync(CancellationToken cancellationToken)
    {
        lock (_gate) Initialized = true;
        return Task.CompletedTask;
    }

    public Task<IVirtualController> CreateAsync(
        VirtualControllerConfiguration configuration,
        CancellationToken cancellationToken)
    {
        SimulatedVirtualController controller;
        lock (_gate)
        {
            if (!Initialized)
                throw new BackendException(Name, "InitializeAsync must run before CreateAsync.");
            CreatedCount++;
            controller = new SimulatedVirtualController(configuration);
            Controllers.Add(controller);
        }
        return Task.FromResult<IVirtualController>(controller);
    }

    public Task RemoveAsync(Guid controllerId, CancellationToken cancellationToken)
    {
        lock (_gate) RemovedCount++;
        return Task.CompletedTask;
    }

    public Task ShutdownAsync(CancellationToken cancellationToken)
    {
        lock (_gate) Initialized = false;
        return Task.CompletedTask;
    }
}

/// <summary>A simulated controller: records reports in-process, creates nothing.</summary>
public sealed class SimulatedVirtualController : IVirtualController
{
    private readonly object _gate = new();
    private bool _disposed;

    public SimulatedVirtualController(VirtualControllerConfiguration configuration)
    {
        OutputType = configuration.OutputType;
        SlotIndex = configuration.SlotIndex;
    }

    public Guid Id { get; } = Guid.NewGuid();
    public string OutputType { get; }
    public int SlotIndex { get; }

    /// <summary>Always true — callers can tell this is not a real device.</summary>
    public bool IsSimulated => true;

    public long StateCount { get; private set; }
    public byte[]? LastReport { get; private set; }
    public bool Released { get; private set; }

    /// <summary>Test hook: invoked (under the controller lock) before each submit.</summary>
    public Action<SimulatedVirtualController>? BeforeSubmit { get; set; }

    public event EventHandler? Removed;

    public void Submit(ReadOnlySpan<byte> outputReport)
    {
        lock (_gate)
        {
            if (_disposed) return;
            LastReport = outputReport.ToArray();
            StateCount++;
        }
    }

    public void SubmitState(ControllerState state)
    {
        // Deterministic little-endian wire format for the simulation only:
        // [0..1] buttons u16 · [2] L2 · [3] R2 · [4..7] LX,LY i16 · [8..11] RX,RY i16
        Span<byte> report = stackalloc byte[12];
        ushort buttons = (ushort)(state.Buttons & 0xFFFF);
        report[0] = (byte)(buttons & 0xFF);
        report[1] = (byte)(buttons >> 8);
        report[2] = (byte)Math.Clamp(state.LeftTrigger * 255f, 0f, 255f);
        report[3] = (byte)Math.Clamp(state.RightTrigger * 255f, 0f, 255f);
        WriteI16(report[4..], state.LeftStickX);
        WriteI16(report[6..], state.LeftStickY);
        WriteI16(report[8..], state.RightStickX);
        WriteI16(report[10..], state.RightStickY);

        BeforeSubmit?.Invoke(this);
        Submit(report);
    }

    private static void WriteI16(Span<byte> target, float value)
    {
        short v = (short)Math.Clamp((int)MathF.Round(value * 32767f), short.MinValue, short.MaxValue);
        target[0] = (byte)(v & 0xFF);
        target[1] = (byte)((v >> 8) & 0xFF);
    }

    public void ReleaseAll()
    {
        lock (_gate)
        {
            if (_disposed) return;
            Released = true;
            LastReport = new byte[12]; // neutral frame
        }
    }

    /// <summary>Simulates OS/backend-side removal (raises <see cref="Removed"/>).</summary>
    public void RaiseRemoved()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
        }
        Removed?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        lock (_gate) _disposed = true;
    }
}
