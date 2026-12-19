namespace PICXY.Pad.Core.Models;

/// <summary>One macro step: wait <see cref="DelayMs"/>, then press or release a button.</summary>
public sealed class MacroStep
{
    /// <summary>Delay in milliseconds before this step applies (≥ 0).</summary>
    public int DelayMs { get; set; }

    public required ButtonId Button { get; set; }

    /// <summary>true = press, false = release.</summary>
    public bool Press { get; set; } = true;
}

/// <summary>
/// A named, deterministic macro: an ordered list of button transitions played
/// with exact delays. Playback is cancellable and always ends release-all.
/// </summary>
public sealed class MacroDefinition
{
    public required string Id { get; set; }
    public required string Name { get; set; }

    public List<MacroStep> Steps { get; set; } = [];

    public DateTimeOffset ModifiedUtc { get; set; }

    /// <summary>Total scheduled duration (sum of step delays), milliseconds.</summary>
    public int TotalDelayMs => Steps.Sum(s => Math.Max(0, s.DelayMs));
}
