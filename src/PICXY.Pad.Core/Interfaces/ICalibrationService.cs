namespace PICXY.Pad.Core.Interfaces;

/// <summary>Stick rest-state calibration captured from real samples (one stick).</summary>
public sealed class StickCalibration
{
    /// <summary>Mean rest position on X (raw, typically near 0).</summary>
    public float CenterX { get; set; }

    /// <summary>Mean rest position on Y (raw, typically near 0).</summary>
    public float CenterY { get; set; }

    /// <summary>Peak distance from the ideal center (0,0) observed at rest — worst-case drift.</summary>
    public float DriftPeak { get; set; }

    /// <summary>RMS distance from the ideal center at rest.</summary>
    public float DriftRms { get; set; }

    public int SampleCount { get; set; }

    /// <summary>Data-driven deadzone recommendation from the measured drift.</summary>
    public float RecommendedDeadzone { get; set; }

    /// <summary>Notable drift: rest deflection beyond 5% of full range.</summary>
    public bool HasDrift => DriftPeak > 0.05f;
}

/// <summary>Per-device calibration bundle (both sticks captured together).</summary>
public sealed class DeviceCalibration
{
    public required string DeviceId { get; set; }
    public StickCalibration? LeftStick { get; set; }
    public StickCalibration? RightStick { get; set; }
    public DateTimeOffset CapturedUtc { get; set; }
}

/// <summary>
/// Computes, stores and loads per-device stick calibration.
/// Calibration is measurement-only: it never fabricates values.
/// </summary>
public interface ICalibrationService
{
    /// <summary>Compute calibration from rest samples (stick untouched).</summary>
    StickCalibration Compute(string deviceId, IReadOnlyList<(float X, float Y)> restSamples);

    Task SaveAsync(DeviceCalibration calibration, CancellationToken cancellationToken = default);
    Task<DeviceCalibration?> LoadAsync(string deviceId, CancellationToken cancellationToken = default);
    Task DeleteAsync(string deviceId, CancellationToken cancellationToken = default);
}
