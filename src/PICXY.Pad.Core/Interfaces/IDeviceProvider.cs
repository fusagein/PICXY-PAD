namespace PICXY.Pad.Core.Interfaces;

using PICXY.Pad.Core.Models;

/// <summary>
/// A provider discovers and opens physical controllers and produces raw input snapshots.
/// Implementations: HID provider, simulated test provider.
/// </summary>
public interface IDeviceProvider : IDisposable
{
    /// <summary>Human-readable provider name ("HID", "Simulated", ...).</summary>
    string Name { get; }

    /// <summary>True when this provider serves simulated devices (test-only).</summary>
    bool IsSimulated { get; }

    /// <summary>Enumerate currently connected devices known to this provider.</summary>
    IReadOnlyList<ControllerDeviceInfo> Enumerate();

    /// <summary>
    /// Open a device for input. Returns null when the device cannot be opened
    /// (missing permission, unsupported descriptor, already gone).
    /// </summary>
    IControllerInputSource? Open(string deviceId);

    /// <summary>Raised when a device is attached or removed.</summary>
    event EventHandler<DevicesChangedEventArgs>? DevicesChanged;
}

public sealed class DevicesChangedEventArgs : EventArgs
{
    public required ControllerDeviceInfo Device { get; init; }
    public required DeviceChangeKind Kind { get; init; }
}

public enum DeviceChangeKind { Attached, Removed }

/// <summary>Reads input state from one opened device.</summary>
public interface IControllerInputSource : IDisposable
{
    string DeviceId { get; }

    /// <summary>
    /// Attempt to read the latest state. Returns false when no fresh data is available
    /// or the device has been lost. Implementations must never block indefinitely.
    /// </summary>
    bool TryReadState(ControllerState state);

    /// <summary>Raised when the device is lost (unplugged / radio dropped).</summary>
    event EventHandler? DeviceLost;
}
