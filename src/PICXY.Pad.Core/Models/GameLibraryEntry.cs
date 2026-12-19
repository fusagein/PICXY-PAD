namespace PICXY.Pad.Core.Models;

/// <summary>
/// One game-library entry. Detection is process-list based only —
/// never injection, never memory reads, never anti-cheat bypass (TD-012).
/// </summary>
public sealed class GameLibraryEntry
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    public required string Name { get; set; }

    /// <summary>Process name without extension (e.g. "eldenring").</summary>
    public required string ProcessName { get; set; }

    /// <summary>Profile to activate while this game runs (null = keep current).</summary>
    public string? ProfileId { get; set; }

    /// <summary>Whether the detector should watch this entry at all.</summary>
    public bool AutoSwitch { get; set; } = true;

    public DateTimeOffset AddedUtc { get; set; } = DateTimeOffset.UtcNow;
}
