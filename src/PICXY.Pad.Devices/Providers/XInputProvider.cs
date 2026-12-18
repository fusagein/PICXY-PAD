namespace PICXY.Pad.Devices.Providers;

using System.Runtime.InteropServices;
using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Core.Models;
using PICXY.Pad.Devices.Parsing;

/// <summary>
/// Real XInput provider for Xbox One / Series / Elite controllers (USB + Bluetooth).
/// XInput has no device-change notification — a light 2 s poll detects
/// attach/detach (never in the input loop). Up to 4 slots.
/// </summary>
public sealed class XInputProvider : IDeviceProvider
{
    public string Name => "XInput";
    public bool IsSimulated => false;

    public event EventHandler<DevicesChangedEventArgs>? DevicesChanged;

    private const int PollIntervalMs = 2000;
    private const uint ErrorSuccess = 0;
    private const uint ErrorDeviceNotConnected = 1167;

    private readonly object _gate = new();
    private readonly Dictionary<string, ControllerDeviceInfo> _infos = [];
    private readonly Dictionary<string, long> _lastPacket = [];
    private readonly bool[] _connected = new bool[4];
    private Timer? _pollTimer;
    private bool _started;
    private bool _supported = true;

    public IReadOnlyList<ControllerDeviceInfo> Enumerate()
    {
        EnsureStarted();
        lock (_gate) return _infos.Values.ToList();
    }

    private void EnsureStarted()
    {
        if (_started) return;
        _started = true;

        // Probe once: xinput1_4.dll ships with Windows 10/11.
        // Returns 1167 (device not connected) when the DLL exists — that is fine.
        try
        {
            XInputGetState(0, out _);
            _supported = true;
        }
        catch (DllNotFoundException) { _supported = false; }
        catch (EntryPointNotFoundException) { _supported = false; }

        PollOnce();
        if (_supported)
            _pollTimer = new Timer(_ =>
            {
                try { PollOnce(); }
                catch { /* a poll failure must never kill the process */ }
            }, null, PollIntervalMs, PollIntervalMs);
    }

    private void PollOnce()
    {
        if (!_supported) return;

        for (uint slot = 0; slot < 4; slot++)
        {
            uint result = XInputGetState(slot, out var state);
            bool connected = result == ErrorSuccess;
            bool wasConnected = _connected[slot];
            if (connected == wasConnected) continue;

            _connected[slot] = connected;
            string deviceId = $"xinput-{slot}";

            if (connected)
            {
                var info = new ControllerDeviceInfo
                {
                    DeviceId = deviceId,
                    DisplayName = $"Xbox Controller (Slot {slot + 1})",
                    VendorId = 0x045E,
                    Provider = Name,
                    // XInput cannot report connection transport — stay honest.
                    Connection = ConnectionType.Unknown,
                    Capabilities = DeviceCapability.StandardInput |
                                  DeviceCapability.AnalogSticks |
                                  DeviceCapability.Triggers |
                                  DeviceCapability.Vibration,
                };
                lock (_gate) _infos[deviceId] = info;
                DevicesChanged?.Invoke(this, new DevicesChangedEventArgs
                {
                    Device = info,
                    Kind = DeviceChangeKind.Attached,
                });
            }
            else
            {
                ControllerDeviceInfo? removed = null;
                lock (_gate) _infos.Remove(deviceId, out removed);
                if (removed is not null)
                {
                    DevicesChanged?.Invoke(this, new DevicesChangedEventArgs
                    {
                        Device = removed,
                        Kind = DeviceChangeKind.Removed,
                    });
                }
            }
        }
    }

    public IControllerInputSource? Open(string deviceId)
    {
        if (!deviceId.StartsWith("xinput-", StringComparison.Ordinal)) return null;
        if (!int.TryParse(deviceId.AsSpan(7), out int slot) || slot is < 0 or > 3) return null;

        lock (_gate)
        {
            if (!_infos.ContainsKey(deviceId)) return null;
        }
        return new XInputSource(this, (uint)slot, deviceId);
    }

    public void Dispose()
    {
        _pollTimer?.Dispose();
        _pollTimer = null;
        lock (_gate) _infos.Clear();
    }

    private sealed class XInputSource : IControllerInputSource
    {
        private readonly XInputProvider _owner;
        private readonly uint _slot;
        private long _sequence;
        private bool _wasConnected = true;

        public string DeviceId { get; }
        public event EventHandler? DeviceLost;

        public XInputSource(XInputProvider owner, uint slot, string deviceId)
        {
            _owner = owner;
            _slot = slot;
            DeviceId = deviceId;
        }

        public bool TryReadState(ControllerState state)
        {
            uint result;
            XInputState s;
            try
            {
                result = XInputGetState(_slot, out s);
            }
            catch (DllNotFoundException)
            {
                return false;
            }

            if (result != ErrorSuccess)
            {
                // Distinguish "still connected, no new packet" from "gone".
                if (_wasConnected)
                {
                    _wasConnected = false;
                    DeviceLost?.Invoke(this, EventArgs.Empty);
                }
                return false;
            }

            _wasConnected = true;
            GamepadReportParser.ApplyXInput(
                s.Gamepad.wButtons,
                s.Gamepad.bLeftTrigger,
                s.Gamepad.bRightTrigger,
                s.Gamepad.sThumbLX,
                s.Gamepad.sThumbLY,
                s.Gamepad.sThumbRX,
                s.Gamepad.sThumbRY,
                state);

            state.Sequence = ++_sequence;
            state.TimestampTicks = System.Diagnostics.Stopwatch.GetTimestamp();
            return true;
        }

        public void Dispose() { }
    }

    // ===== XInput native surface (documented, stable since Windows 8) =====

    [StructLayout(LayoutKind.Sequential)]
    private struct XInputGamepad
    {
        public ushort wButtons;
        public byte bLeftTrigger;
        public byte bRightTrigger;
        public short sThumbLX;
        public short sThumbLY;
        public short sThumbRX;
        public short sThumbRY;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct XInputState
    {
        public uint dwPacketNumber;
        public XInputGamepad Gamepad;
    }

    [DllImport("xinput1_4.dll", SetLastError = false, EntryPoint = "XInputGetState")]
    private static extern uint XInputGetState(uint dwUserIndex, out XInputState pState);
}
