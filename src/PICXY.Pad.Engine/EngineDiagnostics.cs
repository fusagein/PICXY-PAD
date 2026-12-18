namespace PICXY.Pad.Engine;

/// <summary>
/// Honest engine diagnostics — every value is measured, never estimated
/// (spec §10, §25).
/// </summary>
public sealed record EngineDiagnosticsSnapshot(
    bool Active,
    string? DeviceId,
    long Cycles,
    long MissedCycles,
    double LastDurationUs,
    double AvgDurationUs,
    double MaxDurationUs,
    double MeasuredHz,
    long KeysHeld,
    long MouseButtonsHeld)
{
    public static readonly EngineDiagnosticsSnapshot Idle = new(
        false, null, 0, 0, 0, 0, 0, 0, 0, 0);
}
