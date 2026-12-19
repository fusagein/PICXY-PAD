namespace PICXY.Pad.Core.Interfaces;

using PICXY.Pad.Core.Models;

/// <summary>Status of a virtual-controller backend as reported by the backend itself.</summary>
public enum BackendStatus
{
    /// <summary>Backend not installed / not detected on this machine.</summary>
    NotInstalled = 0,

    /// <summary>Installed but the required driver component is unhealthy.</summary>
    Unhealthy = 1,

    /// <summary>Ready to create virtual devices.</summary>
    Ready = 2,

    /// <summary>Initialized and actively serving virtual devices.</summary>
    Running = 3,

    /// <summary>Installed version is no longer supported on this OS/arch.</summary>
    Unsupported = 4,

    /// <summary>Backend reported an unexpected error; details in Message.</summary>
    Error = 5,
}

public sealed record BackendStatusInfo
{
    public required BackendStatus Status { get; init; }
    public string? Message { get; init; }
    public string? Version { get; init; }
    public bool RequiresElevation { get; init; }
    public bool RequiresReboot { get; init; }
}

public sealed record VirtualControllerConfiguration
{
    /// <summary>Requested output identity/type (e.g. "DualShock4", "Xbox360").</summary>
    public required string OutputType { get; init; }

    /// <summary>Physical source device this virtual controller mirrors.</summary>
    public required string SourceDeviceId { get; init; }

    /// <summary>Slot index for multi-controller setups (0-based).</summary>
    public int SlotIndex { get; init; }
}

/// <summary>A created virtual controller instance.</summary>
public interface IVirtualController : IDisposable
{
    Guid Id { get; }
    string OutputType { get; }
    int SlotIndex { get; }

    /// <summary>Submit one output frame. Must not block.</summary>
    void Submit(ReadOnlySpan<byte> outputReport);

    /// <summary>
    /// Submit a processed controller state; the controller encodes it to its
    /// own wire format. Must not block.
    /// </summary>
    void SubmitState(ControllerState state);

    /// <summary>Release all buttons/triggers/sticks (safe neutral frame).</summary>
    void ReleaseAll();

    /// <summary>Raised when the virtual device is removed by the OS/backend.</summary>
    event EventHandler? Removed;
}

/// <summary>
/// Replaceable virtual-controller backend abstraction. The application must stay
/// independent of any single vendor SDK; concrete backends live in PICXY.Pad.Virtual.
/// </summary>
public interface IVirtualControllerBackend
{
    string Name { get; }

    Task<BackendStatusInfo> GetStatusAsync(CancellationToken cancellationToken);

    Task InitializeAsync(CancellationToken cancellationToken);

    Task<IVirtualController> CreateAsync(
        VirtualControllerConfiguration configuration,
        CancellationToken cancellationToken);

    Task RemoveAsync(Guid controllerId, CancellationToken cancellationToken);

    Task ShutdownAsync(CancellationToken cancellationToken);
}
