namespace PICXY.Pad.DeviceTests;

using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Core.Models;
using PICXY.Pad.Devices;
using PICXY.Pad.Devices.Providers;
using Xunit;

public class DeviceManagerTests : IDisposable
{
    private readonly string _dir =
        Path.Combine(Path.GetTempPath(), "picxy-dm-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    private static SimulatedDeviceProvider NewProvider() => new();

    [Fact]
    public void Attach_RaisesManagerEvent_AndAppearsInList()
    {
        using var provider = NewProvider();
        using var manager = new DeviceManager(_dir, [provider]);

        DevicesChangedEventArgs? received = null;
        manager.DeviceChanged += (_, e) => received = e;

        provider.Attach("pad-1", "Test Pad");

        Assert.NotNull(received);
        Assert.Equal(DeviceChangeKind.Attached, received!.Kind);
        Assert.Contains(manager.Devices, d => d.DeviceId == "pad-1");
    }

    [Fact]
    public void Detach_RemovesFromList()
    {
        using var provider = NewProvider();
        using var manager = new DeviceManager(_dir, [provider]);
        provider.Attach("pad-1");
        provider.Detach("pad-1");

        Assert.DoesNotContain(manager.Devices, d => d.DeviceId == "pad-1");
    }

    [Fact]
    public void Open_KnownDevice_ReturnsSource_Unknown_Null()
    {
        using var provider = NewProvider();
        using var manager = new DeviceManager(_dir, [provider]);
        provider.Attach("pad-1");

        using var source = manager.Open("pad-1");
        Assert.NotNull(source);
        Assert.Null(manager.Open("missing"));
    }

    [Fact]
    public void SetAlias_AppliesImmediately_AndPersistsAcrossRestart()
    {
        // First run: set the alias.
        using (var provider = NewProvider())
        using (var manager = new DeviceManager(_dir, [provider]))
        {
            provider.Attach("pad-1", "Original Name");
            manager.SetAlias("pad-1", "Living Room Pad");

            var info = manager.GetDevice("pad-1");
            Assert.NotNull(info);
            Assert.Equal("Living Room Pad", info!.UserAlias);
        }

        // Second run (fresh manager + fresh provider): alias must survive.
        using (var provider = NewProvider())
        using (var manager = new DeviceManager(_dir, [provider]))
        {
            provider.Attach("pad-1", "Original Name");
            var info = manager.GetDevice("pad-1");
            Assert.NotNull(info);
            Assert.Equal("Living Room Pad", info!.UserAlias);
        }
    }

    [Fact]
    public void Priority_OrdersDeviceList()
    {
        using var provider = NewProvider();
        using var manager = new DeviceManager(_dir, [provider]);
        provider.Attach("a", "Alpha");
        provider.Attach("b", "Bravo");

        // Default order: alphabetical → Alpha first.
        Assert.Equal("a", manager.Devices[0].DeviceId);

        manager.SetPriority("b", 10);
        Assert.Equal("b", manager.Devices[0].DeviceId);
    }

    [Fact]
    public async Task RefreshAsync_MergesEnumeratedDevices()
    {
        using var provider = NewProvider();
        using var manager = new DeviceManager(_dir, [provider]);
        provider.Attach("x");
        provider.Attach("y");

        await manager.RefreshAsync();

        Assert.Equal(2, manager.Devices.Count);
    }

    [Fact]
    public void SimulatedDevices_AreFlagged()
    {
        using var provider = NewProvider();
        using var manager = new DeviceManager(_dir, [provider]);
        provider.Attach("pad-1");

        Assert.True(manager.Devices[0].IsSimulated);
        Assert.True(manager.Devices[0].Supports(DeviceCapability.StandardInput));
    }
}
