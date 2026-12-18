namespace PICXY.Pad.Engine.Processing;

using PICXY.Pad.Core.Models;

/// <summary>
/// Stateless, allocation-free axis math: normalization, deadzones, max zone,
/// sensitivity, inversion, and response curves. All functions are pure and unit-tested.
/// </summary>
public static class AxisProcessor
{
    public const float Epsilon = 1e-6f;

    /// <summary>Clamp a raw value into [-1, 1].</summary>
    public static float ClampSigned(float value) =>
        value < -1f ? -1f : value > 1f ? 1f : value;

    /// <summary>Clamp a raw value into [0, 1].</summary>
    public static float Clamp01(float value) =>
        value < 0f ? 0f : value > 1f ? 1f : value;

    /// <summary>
    /// Radial (circular) deadzone with proportional rescaling:
    /// magnitude below DZ maps to 0, magnitude at/above DZ rescales so the output
    /// range stays continuous up to 1.0.
    /// </summary>
    public static (float X, float Y) ApplyRadialDeadzone(float x, float y, float deadzone)
    {
        deadzone = Clamp01(deadzone);
        if (deadzone <= Epsilon) return (ClampSigned(x), ClampSigned(y));

        float magnitude = MathF.Sqrt(x * x + y * y);
        if (magnitude <= deadzone) return (0f, 0f);

        float scale = (magnitude - deadzone) / (1f - deadzone) / magnitude;
        return (ClampSigned(x * scale), ClampSigned(y * scale));
    }

    /// <summary>Per-axis (square) deadzone: each axis treated independently.</summary>
    public static (float X, float Y) ApplySquareDeadzone(float x, float y, float deadzone)
    {
        deadzone = Clamp01(deadzone);
        return (ApplyLinearDeadzone(x, deadzone), ApplyLinearDeadzone(y, deadzone));
    }

    /// <summary>Single-axis deadzone with linear rescaling past the threshold.</summary>
    public static float ApplyLinearDeadzone(float value, float deadzone)
    {
        deadzone = Clamp01(deadzone);
        value = ClampSigned(value);
        float abs = MathF.Abs(value);
        if (abs <= deadzone) return 0f;
        float rescaled = (abs - deadzone) / (1f - deadzone);
        return MathF.CopySign(rescaled, value);
    }

    /// <summary>
    /// Anti-deadzone: amplify small outputs so motion starts immediately after
    /// the deadzone. amount in [0,1] — 0 disables.
    /// </summary>
    public static float ApplyAntiDeadzone(float value, float amount)
    {
        amount = Clamp01(amount);
        if (amount <= Epsilon) return value;
        float abs = MathF.Abs(value);
        if (abs <= Epsilon) return 0f;
        float boosted = amount + abs * (1f - amount);
        return MathF.CopySign(MathF.Min(boosted, 1f), value);
    }

    /// <summary>
    /// Max zone: input magnitude at which output reaches 1.0. Values below map
    /// proportionally; values above clamp to full output.
    /// </summary>
    public static float ApplyMaxZone(float value, float maxZone)
    {
        if (maxZone <= Epsilon || maxZone >= 1f - Epsilon) return value;
        float abs = MathF.Abs(value);
        float scaled = abs / maxZone;
        return MathF.CopySign(MathF.Min(scaled, 1f), value);
    }

    /// <summary>Evaluate a piecewise-linear response curve. Null/empty curve = identity.</summary>
    public static float EvaluateCurve(IReadOnlyList<CurvePoint>? curve, float t)
    {
        t = Clamp01(t);
        if (curve is null || curve.Count < 2) return t;

        // Points are expected sorted by X; find the segment containing t.
        float x0 = 0f, y0 = 0f;
        for (int i = 1; i < curve.Count; i++)
        {
            var p0 = curve[i - 1];
            var p1 = curve[i];
            if (t <= p1.X)
            {
                float span = p1.X - p0.X;
                if (span <= Epsilon) return Clamp01(p1.Y);
                float ratio = (t - p0.X) / span;
                return Clamp01(p0.Y + ratio * (p1.Y - p0.Y));
            }
            x0 = p1.X; y0 = p1.Y;
        }
        // t is past the last point.
        var last = curve[^1];
        return Clamp01(last.Y);
    }

    /// <summary>
    /// Full stick pipeline: clamp → deadzone → anti-deadzone → max zone →
    /// sensitivity → curve → inversion. Order is deterministic and documented.
    /// </summary>
    public static (float X, float Y) ProcessStick(
        float x, float y, StickSettings settings)
    {
        x = ClampSigned(x);
        y = ClampSigned(y);

        if (settings.SwapAxes) (x, y) = (y, x);

        (x, y) = settings.DeadzoneMode == DeadzoneMode.Square
            ? ApplySquareDeadzone(x, y, settings.Deadzone)
            : ApplyRadialDeadzone(x, y, settings.Deadzone);

        if (settings.AntiDeadzone > Epsilon)
        {
            x = ApplyAntiDeadzone(x, settings.AntiDeadzone);
            y = ApplyAntiDeadzone(y, settings.AntiDeadzone);
        }

        x = ApplyMaxZone(x, settings.MaxZone);
        y = ApplyMaxZone(y, settings.MaxZone);

        x *= settings.Sensitivity;
        y *= settings.Sensitivity;

        x = EvaluateCurve(settings.Curve, (x + 1f) * 0.5f) * 2f - 1f;
        y = EvaluateCurve(settings.Curve, (y + 1f) * 0.5f) * 2f - 1f;

        if (settings.InvertX) x = -x;
        if (settings.InvertY) y = -y;

        return (ClampSigned(x), ClampSigned(y));
    }

    /// <summary>Full trigger pipeline: clamp → deadzone → threshold → sensitivity → curve → invert.</summary>
    public static float ProcessTrigger(float value, TriggerSettings settings)
    {
        float v = Clamp01(value);

        // Deadzone: below → 0, above → rescaled to 0..1.
        if (settings.Deadzone > Epsilon)
        {
            v = v <= settings.Deadzone
                ? 0f
                : (v - settings.Deadzone) / (1f - settings.Deadzone);
        }

        // Threshold: value reaching threshold = full output.
        if (settings.Threshold > Epsilon && settings.Threshold < 1f - Epsilon)
        {
            v = MathF.Min(v / settings.Threshold, 1f);
        }

        v *= settings.Sensitivity;
        v = Clamp01(v);
        v = EvaluateCurve(settings.Curve, v);

        if (settings.Invert) v = 1f - v;

        return Clamp01(v);
    }
}
