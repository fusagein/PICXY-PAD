namespace PICXY.Pad.UnitTests;

using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Profiles.Calibration;
using Xunit;

public class CalibrationServiceTests : IDisposable
{
    private readonly string _dir =
        Path.Combine(Path.GetTempPath(), "picxy-cal-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch { /* best effort */ }
    }

    [Fact]
    public void Compute_NoSamples_Throws()
    {
        var service = new CalibrationService(_dir);
        Assert.Throws<ArgumentException>(() =>
            service.Compute("dev-1", Array.Empty<(float, float)>()));
    }

    [Fact]
    public void Compute_ReportsMeanCenter_AndPeakFromOrigin()
    {
        var service = new CalibrationService(_dir);
        (float X, float Y)[] samples = [(0.02f, -0.01f), (0.04f, 0.01f), (0.03f, 0.00f)];

        var result = service.Compute("dev-1", samples);

        Assert.Equal(3, result.SampleCount);
        Assert.Equal(0.03, result.CenterX, 3);
        Assert.Equal(0.0, result.CenterY, 3);

        // Peak distance from the IDEAL center (0,0) = sqrt(0.04² + 0.01²).
        Assert.Equal(0.0412, result.DriftPeak, 3);

        // Recommended = clamp(peak * 1.5 + 0.02, 0.02, 0.30).
        Assert.Equal(0.082, result.RecommendedDeadzone, 3);
        Assert.False(result.HasDrift); // 4.1% < 5% threshold
    }

    [Fact]
    public void Compute_LargeRestDeflection_FlagsDrift()
    {
        var service = new CalibrationService(_dir);
        (float X, float Y)[] samples = [(0.12f, 0.05f)];

        var result = service.Compute("dev-1", samples);

        Assert.True(result.HasDrift);
        Assert.True(result.RecommendedDeadzone >= 0.2f);
        Assert.True(result.RecommendedDeadzone <= 0.30f); // clamp respected
    }

    [Fact]
    public async Task SaveLoadDelete_RoundTrip()
    {
        var service = new CalibrationService(_dir);
        var bundle = new DeviceCalibration
        {
            DeviceId = "hid-device_42",
            LeftStick = service.Compute("hid-device_42", [(0.01f, 0.0f)]),
            RightStick = service.Compute("hid-device_42", [(-0.02f, 0.01f)]),
            CapturedUtc = DateTimeOffset.UtcNow,
        };

        await service.SaveAsync(bundle);
        var loaded = await service.LoadAsync("hid-device_42");

        Assert.NotNull(loaded);
        Assert.Equal("hid-device_42", loaded!.DeviceId);
        Assert.NotNull(loaded.LeftStick);
        Assert.NotNull(loaded.RightStick);
        Assert.Equal(bundle.LeftStick!.DriftPeak, loaded.LeftStick!.DriftPeak, 5);
        Assert.Equal(bundle.RightStick!.RecommendedDeadzone,
            loaded.RightStick!.RecommendedDeadzone, 5);

        await service.DeleteAsync("hid-device_42");
        Assert.Null(await service.LoadAsync("hid-device_42"));
    }

    [Fact]
    public async Task Load_MissingDevice_ReturnsNull()
    {
        var service = new CalibrationService(_dir);
        Assert.Null(await service.LoadAsync("never-saved"));
    }
}
