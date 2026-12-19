namespace PICXY.Pad.Profiles.Calibration;

using System.Text.Json;
using PICXY.Pad.Core.Interfaces;

/// <summary>
/// Computes stick rest-state calibration from real samples and persists a
/// per-device bundle (atomic temp-file + rename). Measurement only.
/// </summary>
public sealed class CalibrationService : ICalibrationService
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly string _directory;

    public CalibrationService(string directory)
    {
        _directory = directory;
        Directory.CreateDirectory(_directory);
    }

    public StickCalibration Compute(string deviceId, IReadOnlyList<(float X, float Y)> restSamples)
    {
        if (string.IsNullOrWhiteSpace(deviceId))
            throw new ArgumentException("Device id required.", nameof(deviceId));
        if (restSamples is null || restSamples.Count == 0)
            throw new ArgumentException("At least one rest sample is required.", nameof(restSamples));

        // Mean rest position = captured center (sticks are not always exactly 0 at rest).
        double cx = 0, cy = 0;
        foreach (var (x, y) in restSamples)
        {
            cx += x;
            cy += y;
        }
        cx /= restSamples.Count;
        cy /= restSamples.Count;

        // Drift is measured from the IDEAL center (0,0): a resting stick that
        // reads away from zero must be covered by the deadzone.
        double peak = 0, sumSq = 0;
        foreach (var (x, y) in restSamples)
        {
            double d = Math.Sqrt((double)x * x + (double)y * y);
            if (d > peak) peak = d;
            sumSq += d * d;
        }

        // Recommendation: clear the measured peak with 50% margin, clamped to sane bounds.
        double recommended = Math.Clamp(peak * 1.5 + 0.02, 0.02, 0.30);

        return new StickCalibration
        {
            CenterX = (float)cx,
            CenterY = (float)cy,
            DriftPeak = (float)peak,
            DriftRms = (float)Math.Sqrt(sumSq / restSamples.Count),
            SampleCount = restSamples.Count,
            RecommendedDeadzone = (float)Math.Round(recommended, 3),
        };
    }

    public async Task SaveAsync(DeviceCalibration calibration, CancellationToken ct = default)
    {
        var path = PathFor(calibration.DeviceId);
        var tmp = path + ".tmp";
        await File.WriteAllTextAsync(tmp, JsonSerializer.Serialize(calibration, JsonOpts), ct)
            .ConfigureAwait(false);
        File.Move(tmp, path, overwrite: true);
    }

    public async Task<DeviceCalibration?> LoadAsync(string deviceId, CancellationToken ct = default)
    {
        var path = PathFor(deviceId);
        if (!File.Exists(path)) return null;
        try
        {
            var json = await File.ReadAllTextAsync(path, ct).ConfigureAwait(false);
            return JsonSerializer.Deserialize<DeviceCalibration>(json, JsonOpts);
        }
        catch (JsonException)
        {
            return null; // corrupt → treat as missing, never crash
        }
    }

    public Task DeleteAsync(string deviceId, CancellationToken ct = default)
    {
        var path = PathFor(deviceId);
        if (File.Exists(path)) File.Delete(path);
        return Task.CompletedTask;
    }

    private string PathFor(string deviceId)
    {
        var safe = string.Concat(deviceId.Where(c => char.IsLetterOrDigit(c) || c is '-' or '_'));
        if (safe.Length == 0) safe = "unknown-device";
        return Path.Combine(_directory, safe + ".json");
    }
}
