namespace PICXY.Pad.EngineTests;

using PICXY.Pad.Core.Models;
using PICXY.Pad.Engine.Processing;
using Xunit;

public class AxisProcessorTests
{
    // ---- Deadzone ----

    [Fact]
    public void RadialDeadzone_InsideDeadzone_IsZero()
    {
        var (x, y) = AxisProcessor.ApplyRadialDeadzone(0.05f, 0.03f, 0.1f);
        Assert.Equal(0f, x);
        Assert.Equal(0f, y);
    }

    [Fact]
    public void RadialDeadzone_Outside_RescalesToFullRange()
    {
        // Magnitude 1.0 at full deflection must remain 1.0 after rescaling.
        var (x, _) = AxisProcessor.ApplyRadialDeadzone(1f, 0f, 0.2f);
        Assert.Equal(1f, x, 3);
    }

    [Fact]
    public void RadialDeadzone_JustPastEdge_IsContinuous()
    {
        // Just outside the deadzone the output should start near zero (no jump).
        var (x, y) = AxisProcessor.ApplyRadialDeadzone(0.11f, 0f, 0.1f);
        var magnitude = MathF.Sqrt(x * x + y * y);
        Assert.True(magnitude < 0.05f, $"Expected small output near edge, got {magnitude}");
    }

    [Fact]
    public void RadialDeadzone_ZeroDeadzone_IsIdentity()
    {
        var (x, y) = AxisProcessor.ApplyRadialDeadzone(0.42f, -0.37f, 0f);
        Assert.Equal(0.42f, x, 3);
        Assert.Equal(-0.37f, y, 3);
    }

    [Fact]
    public void SquareDeadzone_TreatsAxesIndependently()
    {
        // X inside deadzone → 0, Y outside → kept.
        var (x, y) = AxisProcessor.ApplySquareDeadzone(0.05f, 0.5f, 0.1f);
        Assert.Equal(0f, x);
        Assert.True(y > 0.4f);
    }

    [Theory]
    [InlineData(1.5f)]   // beyond range
    [InlineData(-1.5f)]
    public void ClampSigned_AlwaysWithinRange(float input)
    {
        var result = AxisProcessor.ClampSigned(input);
        Assert.InRange(result, -1f, 1f);
    }

    // ---- Anti-deadzone ----

    [Fact]
    public void AntiDeadzone_AmplifiesSmallValues()
    {
        var boosted = AxisProcessor.ApplyAntiDeadzone(0.1f, 0.3f);
        Assert.True(boosted > 0.1f);
        Assert.True(boosted <= 1f);
    }

    [Fact]
    public void AntiDeadzone_ZeroAmount_IsIdentity()
    {
        Assert.Equal(0.25f, AxisProcessor.ApplyAntiDeadzone(0.25f, 0f));
    }

    // ---- Max zone ----

    [Fact]
    public void MaxZone_ScalesInputUp()
    {
        // maxZone 0.5: input 0.5 → full output 1.0
        Assert.Equal(1f, AxisProcessor.ApplyMaxZone(0.5f, 0.5f), 3);
        Assert.Equal(0.5f, AxisProcessor.ApplyMaxZone(0.25f, 0.5f), 3);
    }

    // ---- Curves ----

    [Fact]
    public void NullCurve_IsIdentity()
    {
        Assert.Equal(0.42f, AxisProcessor.EvaluateCurve(null, 0.42f));
    }

    [Fact]
    public void LinearCurve_MapsCorrectly()
    {
        var curve = new List<CurvePoint>
        {
            new() { X = 0f, Y = 0f },
            new() { X = 1f, Y = 1f },
        };
        Assert.Equal(0.7f, AxisProcessor.EvaluateCurve(curve, 0.7f), 2);
    }

    [Fact]
    public void ExaggeratedCurve_AmplifiesMidRange()
    {
        // Curve that outputs 0.8 at input 0.5 (aggressive response).
        var curve = new List<CurvePoint>
        {
            new() { X = 0f, Y = 0f },
            new() { X = 0.5f, Y = 0.8f },
            new() { X = 1f, Y = 1f },
        };
        Assert.Equal(0.8f, AxisProcessor.EvaluateCurve(curve, 0.5f), 2);
    }

    // ---- Full stick pipeline ----

    [Fact]
    public void ProcessStick_NeutralInput_StaysNeutral()
    {
        var (x, y) = AxisProcessor.ProcessStick(0f, 0f, new StickSettings());
        Assert.Equal(0f, x);
        Assert.Equal(0f, y);
    }

    [Fact]
    public void ProcessStick_Inversion_FlipsAxis()
    {
        var settings = new StickSettings { InvertX = true, Deadzone = 0f };
        var (x, _) = AxisProcessor.ProcessStick(0.5f, 0f, settings);
        Assert.True(x < 0);
    }

    // ---- Trigger pipeline ----

    [Fact]
    public void ProcessTrigger_BelowDeadzone_IsZero()
    {
        var settings = new TriggerSettings { Deadzone = 0.2f };
        Assert.Equal(0f, AxisProcessor.ProcessTrigger(0.1f, settings));
    }

    [Fact]
    public void ProcessTrigger_FullPull_IsOne()
    {
        var (x) = AxisProcessor.ProcessTrigger(1f, new TriggerSettings());
        Assert.Equal(1f, x, 3);
    }

    [Fact]
    public void ProcessTrigger_Invert_Flips()
    {
        var settings = new TriggerSettings { Invert = true };
        Assert.Equal(0f, AxisProcessor.ProcessTrigger(1f, settings), 3);
        Assert.Equal(1f, AxisProcessor.ProcessTrigger(0f, settings), 3);
    }
}
