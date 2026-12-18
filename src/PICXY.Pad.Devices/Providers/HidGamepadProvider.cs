namespace PICXY.Pad.Devices.Providers;

using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Core.Models;
using PICXY.Pad.Devices.Parsing;
using Windows.Devices.Enumeration;
using Windows.Devices.HumanInterfaceDevice;
using Windows.Storage;
using Windows.Storage.Streams;

/// <summary>
/// Real Windows HID provider (DualShock 4, DualSense, Switch Pro, generic HID).
/// Uses DeviceWatcher for attach/detach/reconnect notifications and the
/// event-driven InputReportReceived path (no polling in the input loop).
/// Microsoft (Xbox) devices are skipped here — they are served by XInputProvider
/// to avoid duplicate entries.
/// </summary>
public sealed class HidGamepadProvider : IDeviceProvider
{
    public string Name => "HID";
    public bool IsSimulated => false;

    public event EventHandler<DevicesChangedEventArgs>? DevicesChanged;

    private readonly object _gate = new();
    private readonly Dictionary<string, HidDevice> _open = [];
    private readonly Dictionary<string, ControllerDeviceInfo> _infos = [];
    private readonly Dictionary<string, CachedInput> _cache = [];
    private readonly List<DeviceWatcher> _watchers = [];
    private bool _started;

    private sealed class CachedInput
    {
        public ControllerState Latest = new();
        public long Sequence;
    }

    public IReadOnlyList<ControllerDeviceInfo> Enumerate()
    {
        EnsureStarted();
        lock (_gate) return _infos.Values.ToList();
    }

    private void EnsureStarted()
    {
        if (_started) return;
        _started = true;

        // Gamepad (0x01/0x05) and Joystick (0x01/0x04) usage pairs.
        foreach (var (page, usage) in new ushort[] { 0x01, 0x01 }
                     .Zip(new ushort[] { 0x05, 0x04 }))
        {
            var selector = HidDevice.GetDeviceSelector(page, usage);
            var watcher = DeviceInformation.CreateWatcher(selector);
            watcher.Added += (sender, info) => { _ = OnAddedAsync(info); };
            watcher.Removed += (sender, id) => OnRemoved(id.Id);
            watcher.Start();
            _watchers.Add(watcher);
        }
    }

    private async Task OnAddedAsync(DeviceInformation info)
    {
        try
        {
            // Prefer ReadWrite (future output/rumble); fall back to read-only
            // for devices that reject shared/output access.
            var device = await HidDevice.FromIdAsync(info.Id, FileAccessMode.ReadWrite)
                         ?? await HidDevice.FromIdAsync(info.Id, FileAccessMode.Read);
            if (device is null) return; // opened exclusively elsewhere

            ParseVidPid(info.Id, out ushort vid, out ushort pid);

            // Xbox devices belong to the XInput provider — never double-list.
            if (vid == 0x045E)
            {
                device.Dispose();
                return;
            }

            bool bluetooth = info.Id.Contains("BTHENUM", StringComparison.OrdinalIgnoreCase) ||
                             info.Id.Contains("BTH", StringComparison.OrdinalIgnoreCase);

            var deviceInfo = new ControllerDeviceInfo
            {
                DeviceId = info.Id,
                DisplayName = string.IsNullOrWhiteSpace(info.Name) ? "HID Controller" : info.Name,
                VendorId = vid,
                ProductId = pid,
                HardwareId = info.Id,
                Connection = bluetooth ? ConnectionType.Bluetooth : ConnectionType.Usb,
                Provider = Name,
                Capabilities = DeviceCapability.StandardInput |
                              DeviceCapability.AnalogSticks |
                              DeviceCapability.Triggers,
            };

            lock (_gate)
            {
                _open[info.Id] = device;
                _infos[info.Id] = deviceInfo;
                _cache[info.Id] = new CachedInput();
            }

            device.InputReportReceived += OnInputReport;

            DevicesChanged?.Invoke(this, new DevicesChangedEventArgs
            {
                Device = deviceInfo,
                Kind = DeviceChangeKind.Attached,
            });
        }
        catch (Exception)
        {
            // A single device failing to open must never break the provider.
        }
    }

    private void OnRemoved(string deviceId)
    {
        ControllerDeviceInfo? removed = null;
        HidDevice? device = null;

        lock (_gate)
        {
            if (_infos.Remove(deviceId, out removed))
            {
                _cache.Remove(deviceId);
                if (_open.Remove(deviceId, out device))
                    device.InputReportReceived -= OnInputReport;
            }
        }

        device?.Dispose();

        if (removed is not null)
        {
            DevicesChanged?.Invoke(this, new DevicesChangedEventArgs
            {
                Device = removed,
                Kind = DeviceChangeKind.Removed,
            });
        }
    }

    private void OnInputReport(HidDevice sender, HidInputReportReceivedEventArgs args)
    {
        // HidDevice does not expose its DeviceId — resolve via reverse map.
        string? deviceId;
        lock (_gate)
        {
            deviceId = null;
            foreach (var pair in _open)
            {
                if (ReferenceEquals(pair.Value, sender)) { deviceId = pair.Key; break; }
            }
            if (deviceId is null) return;
        }

        var buffer = args.Report.Data;
        int length = (int)buffer.Length;
        try
        {
            var reader = DataReader.FromBuffer(buffer);
            var bytes = new byte[length]; // exact-size read (≤64 B reports)
            reader.ReadBytes(bytes);

            lock (_gate)
            {
                if (!_cache.TryGetValue(deviceId, out var cache)) return;
                if (!_infos.TryGetValue(deviceId, out var info)) return;

                bool bluetooth = info.Connection == ConnectionType.Bluetooth;
                if (GamepadReportParser.TryParse(bytes, info.VendorId, info.ProductId,
                                                  bluetooth, cache.Latest))
                {
                    // Timestamp + sequence assigned here (parser fills controls only).
                    cache.Latest.Sequence = ++cache.Sequence;
                    cache.Latest.TimestampTicks = System.Diagnostics.Stopwatch.GetTimestamp();
                }
            }
        }
        catch (Exception)
        {
            // Malformed report: drop it, keep the device alive.
        }
    }

    /// <summary>
    /// Thread-safe read of the latest cached report.
    /// deviceGone = true when the device was removed mid-session.
    /// </summary>
    internal bool TryGetLatest(string deviceId, ControllerState state, out bool deviceGone)
    {
        lock (_gate)
        {
            if (!_cache.TryGetValue(deviceId, out var cache))
            {
                deviceGone = true;
                return false;
            }
            state.CopyFrom(cache.Latest);
            deviceGone = false;
            return true;
        }
    }

    private static void ParseVidPid(string deviceId, out ushort vid, out ushort pid)
    {
        vid = 0;
        pid = 0;

        int v = deviceId.IndexOf("VID_", StringComparison.OrdinalIgnoreCase);
        int p = deviceId.IndexOf("PID_", StringComparison.OrdinalIgnoreCase);
        if (v >= 0 && v + 8 <= deviceId.Length)
            ushort.TryParse(deviceId.AsSpan(v + 4, 4), System.Globalization.NumberStyles.HexNumber, null, out vid);
        if (p >= 0 && p + 8 <= deviceId.Length)
            ushort.TryParse(deviceId.AsSpan(p + 4, 4), System.Globalization.NumberStyles.HexNumber, null, out pid);
    }

    public IControllerInputSource? Open(string deviceId)
    {
        lock (_gate)
        {
            return _open.TryGetValue(deviceId, out _) && _infos.ContainsKey(deviceId)
                ? new HidInputSource(this, deviceId)
                : null;
        }
    }

    public void Dispose()
    {
        foreach (var watcher in _watchers)
        {
            try { watcher.Stop(); } catch { }
        }
        _watchers.Clear();

        lock (_gate)
        {
            foreach (var device in _open.Values)
            {
                device.InputReportReceived -= OnInputReport;
                device.Dispose();
            }
            _open.Clear();
            _infos.Clear();
            _cache.Clear();
        }
    }

    /// <summary>Non-blocking read source: returns the latest cached report.</summary>
    private sealed class HidInputSource : IControllerInputSource
    {
        private readonly HidGamepadProvider _owner;
        private bool _alive = true;

        public string DeviceId { get; }

        public event EventHandler? DeviceLost;

        public HidInputSource(HidGamepadProvider owner, string deviceId)
        {
            _owner = owner;
            DeviceId = deviceId;
        }

        public bool TryReadState(ControllerState state)
        {
            if (_owner.TryGetLatest(DeviceId, state, out bool gone))
            {
                _alive = true;
                return true;
            }

            if (gone && _alive)
            {
                _alive = false;
                DeviceLost?.Invoke(this, EventArgs.Empty);
            }
            return false;
        }

        public void Dispose() { }
    }
}
