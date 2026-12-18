namespace PICXY.Pad.Core.Models;

/// <summary>How a controller is physically connected.</summary>
public enum ConnectionType
{
    Unknown = 0,
    Usb = 1,
    Bluetooth = 2,
    Virtual = 3,
}

/// <summary>
/// Honest capability model: a capability is reported only when the device/provider
/// genuinely exposes it. Unsupported features must be hidden, never faked.
/// </summary>
[Flags]
public enum DeviceCapability
{
    None = 0,
    StandardInput = 1 << 0,
    AnalogSticks = 1 << 1,
    Triggers = 1 << 2,
    BatteryReporting = 1 << 3,
    Vibration = 1 << 4,
    Gyroscope = 1 << 5,
    Accelerometer = 1 << 6,
    Touchpad = 1 << 7,
    Lighting = 1 << 8,
    AdaptiveTriggers = 1 << 9,
    PlayerLeds = 1 << 10,
    Audio = 1 << 11,
}

/// <summary>Result of device enumeration for one physical (or virtual) controller.</summary>
public sealed record ControllerDeviceInfo
{
    /// <summary>Stable runtime identifier for this session.</summary>
    public required string DeviceId { get; init; }

    public required string DisplayName { get; init; }

    /// <summary>Optional user-defined alias.</summary>
    public string? UserAlias { get; init; }

    public ushort VendorId { get; init; }
    public ushort ProductId { get; init; }

    /// <summary>Raw hardware ID string (e.g. HID\VID_054C&amp;PID_0CE6...).</summary>
    public string? HardwareId { get; init; }

    public ConnectionType Connection { get; init; } = ConnectionType.Unknown;

    /// <summary>True for devices created by PICXY PAD itself (never re-ingested as input).</summary>
    public bool IsVirtual { get; init; }

    public DeviceCapability Capabilities { get; init; } = DeviceCapability.None;

    /// <summary>Provider that produced this descriptor (e.g. "Hid", "Simulated").</summary>
    public required string Provider { get; init; }

    /// <summary>True when the descriptor comes from a simulated test provider — never real hardware.</summary>
    public bool IsSimulated { get; init; }

    public bool Supports(DeviceCapability capability) => (Capabilities & capability) == capability;
}
