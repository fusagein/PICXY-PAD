namespace PICXY.Pad.Devices.Providers;

using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Core.Models;

/// <summary>
/// Simulated device provider for automated tests and hardware-free development.
/// ⚠️ SIMULATED — results from this provider are never real hardware verification.
/// Produces deterministic, scripted input so tests are reproducible.
/// </summary>
public sealed class SimulatedDeviceProvider : IDeviceProvider
{
    public string Name => "Simulated";
    public bool IsSimulated => true;

    public event EventHandler<DevicesChangedEventArgs>? DevicesChanged;

    private readonly Dictionary<string, SimulatedDevice> _devices = [];

    /// <summary>Create (attach) a simulated controller.</summary>
    public ControllerDeviceInfo Attach(
        string deviceId,
        string displayName = "Simulated Controller",
        DeviceCapability capabilities = DeviceCapability.StandardInput |
                                        DeviceCapability.AnalogSticks |
                                        DeviceCapability.Triggers)
    {
        var info = new ControllerDeviceInfo
        {
            DeviceId = deviceId,
            DisplayName = displayName,
            Connection = ConnectionType.Usb,
            Capabilities = capabilities,
            Provider = Name,
            IsSimulated = true,
            VendorId = 0x1234,
            ProductId = 0x5678,
        };
        _devices[deviceId] = new SimulatedDevice(info);
        DevicesChanged?.Invoke(this, new DevicesChangedEventArgs
        {
            Device = info,
            Kind = DeviceChangeKind.Attached,
        });
        return info;
    }

    /// <summary>Detach (unplug) a simulated controller.</summary>
    public void Detach(string deviceId)
    {
        if (!_devices.Remove(deviceId, out var device)) return;
        DevicesChanged?.Invoke(this, new DevicesChangedEventArgs
        {
            Device = device.Info,
            Kind = DeviceChangeKind.Removed,
        });
    }

    public IReadOnlyList<ControllerDeviceInfo> Enumerate() =>
        _devices.Values.Select(d => d.Info).ToList();

    public IControllerInputSource? Open(string deviceId) =>
        _devices.TryGetValue(deviceId, out var device)
            ? new SimulatedInputSource(device)
            : null;

    public void Dispose() => _devices.Clear();

    private sealed class SimulatedDevice
    {
        public ControllerDeviceInfo Info { get; }
        public SimulatedDevice(ControllerDeviceInfo info) => Info = info;
    }

    private sealed class SimulatedInputSource : IControllerInputSource
    {
        private readonly SimulatedDevice _device;
        private long _sequence;
        public string DeviceId => _device.Info.DeviceId;
        public event EventHandler? DeviceLost;

        public SimulatedInputSource(SimulatedDevice device) => _device = device;

        public bool TryReadState(ControllerState state)
        {
            // Deterministic neutral frame; tests script specific states via
            // SimulatedScriptedSource in the test project.
            state.ReleaseAll();
            state.Sequence = ++_sequence;
            state.TimestampTicks = System.Diagnostics.Stopwatch.GetTimestamp();
            state.BatteryPercent = 80;
            return true;
        }

        public void Dispose() { }
        public void RaiseDeviceLost() => DeviceLost?.Invoke(this, EventArgs.Empty);
    }
}
