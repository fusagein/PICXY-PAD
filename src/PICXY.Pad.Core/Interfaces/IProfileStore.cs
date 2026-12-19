namespace PICXY.Pad.Core.Interfaces;

using PICXY.Pad.Core.Models;

/// <summary>Versioned, validated profile document (JSON-backed).</summary>
public sealed class ProfileDocument
{
    public const int CurrentVersion = 1;

    public int SchemaVersion { get; set; } = CurrentVersion;
    public required string Id { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }

    public StickSettings LeftStick { get; set; } = new();
    public StickSettings RightStick { get; set; } = new();
    public TriggerSettings LeftTrigger { get; set; } = new();
    public TriggerSettings RightTrigger { get; set; } = new();

    /// <summary>Phase 6: gyroscope behaviour.</summary>
    public MotionSettings Motion { get; set; } = new();

    /// <summary>Phase 6: touchpad behaviour.</summary>
    public TouchSettings Touch { get; set; } = new();

    public List<ButtonMappingRule> ButtonMaps { get; set; } = [];

    /// <summary>Virtual output type requested by this profile (null = backend default).</summary>
    public string? VirtualOutputType { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }
    public DateTimeOffset ModifiedUtc { get; set; }
}

public interface IProfileStore
{
    Task<IReadOnlyList<ProfileDocument>> LoadAllAsync(CancellationToken cancellationToken = default);
    Task<ProfileDocument?> GetAsync(string id, CancellationToken cancellationToken = default);
    Task SaveAsync(ProfileDocument profile, CancellationToken cancellationToken = default);
    Task DeleteAsync(string id, CancellationToken cancellationToken = default);

    Task ExportAsync(string id, string filePath, CancellationToken cancellationToken = default);
    Task<ProfileDocument> ImportAsync(string filePath, CancellationToken cancellationToken = default);
}

/// <summary>Resolves which profile is currently active (manual / per-game / default).</summary>
public interface IProfileResolver
{
    ProfileDocument? ActiveProfile { get; }

    Task SetActiveAsync(string profileId, CancellationToken cancellationToken = default);
    Task SetDefaultAsync(string profileId, CancellationToken cancellationToken = default);

    /// <summary>Activate a profile because its game started (reason = "game").</summary>
    Task SetActiveForGameAsync(string profileId, CancellationToken cancellationToken = default);

    /// <summary>Return to the default profile (e.g. the game exited).</summary>
    Task RevertToDefaultAsync(CancellationToken cancellationToken = default);

    event EventHandler<ProfileChangedEventArgs>? ActiveProfileChanged;
}

public sealed class ProfileChangedEventArgs : EventArgs
{
    public ProfileDocument? Profile { get; init; }
    public string Reason { get; init; } = string.Empty;
}
