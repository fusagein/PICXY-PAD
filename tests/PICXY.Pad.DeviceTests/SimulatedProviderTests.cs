namespace PICXY.Pad.DeviceTests;

using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Core.Models;
using PICXY.Pad.Devices.Providers;
using Xunit;

/// <summary>
/// ⚠️ These tests use the SIMULATED provider. They verify pipeline contracts,
/// not real hardware behaviour — clearly labeled per spec §36.
/// </summary>
public class SimulatedProviderTests
{
    [Fact]
    public void Provider_IsFlaggedAsSimulated()
    {
        using var provider = new SimulatedDeviceProvider();
        Assert.True(provider.IsSimulated);
        Assert.Equal("Simulated", provider.Name);
    }

    [Fact]
    public void Attach_RaisesAttachedEvent()
    {
        using var provider = new SimulatedDeviceProvider();
        DevicesChangedEventArgs? received = null;
        provider.DevicesChanged += (_, e) => received = e;

        provider.Attach("pad-1");

        Assert.NotNull(received);
        Assert.Equal(DeviceChangeKind.Attached, received!.Kind);
        Assert.True(received.Device.IsSimulated);
    }

    [Fact]
    public void Detach_RaisesRemovedEvent()
    {
        using var provider = new SimulatedDeviceProvider();
        provider.Attach("pad-1");
        DevicesChangedEventArgs? received = null;
        provider.DevicesChanged += (_, e) => received = e;

        provider.Detach("pad-1");

        Assert.NotNull(received);
        Assert.Equal(DeviceChangeKind.Removed, received!.Kind);
    }

    [Fact]
    public void Enumerate_ReturnsAttachedDevices()
    {
        using var provider = new SimulatedDeviceProvider();
        provider.Attach("a");
        provider.Attach("b");

        Assert.Equal(2, provider.Enumerate().Count);
    }

    [Fact]
    public void Open_UnknownDevice_ReturnsNull()
    {
        using var provider = new SimulatedDeviceProvider();
        Assert.Null(provider.Open("missing"));
    }

    [Fact]
    public void Open_KnownDevice_ProducesNeutralState()
    {
        using var provider = new SimulatedDeviceProvider();
        provider.Attach("pad-1");
        using var source = provider.Open("pad-1");

        Assert.NotNull(source);
        var state = new ControllerState();
        Assert.True(source!.TryReadState(state));
        Assert.Equal(0ul, state.Buttons);
        Assert.Equal(0f, state.LeftStickX);
        Assert.Equal(80, state.BatteryPercent); // scripted value
    }

    [Fact]
    public void States_AreMonotonicInSequence()
    {
        using var provider = new SimulatedDeviceProvider();
        provider.Attach("pad-1");
        using var source = provider.Open("pad-1")!;

        var state = new ControllerState();
        source.TryReadState(state);
        long first = state.Sequence;
        source.TryReadState(state);
        Assert.True(state.Sequence > first);
    }
}
