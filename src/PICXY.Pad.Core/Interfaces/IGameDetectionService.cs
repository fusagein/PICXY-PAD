namespace PICXY.Pad.Core.Interfaces;

/// <summary>
/// Detects running games (process-based only — never injects, never reads game memory)
/// and raises events so profiles can switch automatically.
/// </summary>
public interface IGameDetectionService : IDisposable
{
    /// <summary>Process name or executable path currently considered the active game.</summary>
    string? ActiveGame { get; }

    /// <summary>Scan once for known game processes. Safe to call from a timer.</summary>
    Task ScanAsync(CancellationToken cancellationToken = default);

    event EventHandler<GameDetectedEventArgs>? GameStarted;
    event EventHandler<GameDetectedEventArgs>? GameExited;
}

public sealed class GameDetectedEventArgs : EventArgs
{
    public required string GameName { get; init; }
    public string? ExecutablePath { get; init; }
    public string? AssignedProfileId { get; init; }
}

/// <summary>Component/driver health as reported by the Driver & Components Center.</summary>
public enum ComponentState
{
    Installed,
    Missing,
    Outdated,
    Unsupported,
    RepairRequired,
    RequiresElevation,
    VerificationFailed,
}

public sealed record ComponentInfo
{
    public required string Name { get; init; }
    public required ComponentState State { get; init; }
    public string? Version { get; init; }
    public string? Publisher { get; init; }
    public string? Detail { get; init; }
}

/// <summary>Detects presence/health of virtual backend, filtering, and runtime components.</summary>
public interface IComponentDetector
{
    Task<IReadOnlyList<ComponentInfo>> DetectAsync(CancellationToken cancellationToken = default);
}
