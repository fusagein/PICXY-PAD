namespace PICXY.Pad.Core.Interfaces;

using PICXY.Pad.Core.Models;

/// <summary>
/// Aggregates all device providers (HID, XInput, simulated) into one
/// device registry with aliases, priorities, slot assignment and
/// attach/detach notifications (Phase 2).
/// </summary>
public interface IDeviceManager : IDisposable
{
    /// <summary>Currently known devices, ordered by priority (then name).</summary>
    IReadOnlyList<ControllerDeviceInfo> Devices { get; }

    /// <summary>Raised (on a background thread) when any provider attaches or removes a device.</summary>
    event EventHandler<DevicesChangedEventArgs>? DeviceChanged;

    /// <summary>Re-enumerate all providers and merge results.</summary>
    Task RefreshAsync(CancellationToken cancellationToken = default);

    /// <summary>Open an input source for a known device (null when unknown/unavailable).</summary>
    IControllerInputSource? Open(string deviceId);

    ControllerDeviceInfo? GetDevice(string deviceId);

    /// <summary>Set or clear the user-defined alias (persisted).</summary>
    void SetAlias(string deviceId, string? alias);

    /// <summary>Device priority for "primary controller" selection (persisted).</summary>
    void SetPriority(string deviceId, int priority);

    /// <summary>Virtual output slot assignment; -1 = automatic (persisted).</summary>
    void SetSlot(string deviceId, int slot);
}
