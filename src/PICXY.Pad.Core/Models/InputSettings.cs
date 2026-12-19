namespace PICXY.Pad.Core.Models;

/// <summary>Deadzone shape used by stick processing.</summary>
public enum DeadzoneMode
{
    /// <summary>Distance-based circular deadzone with proportional rescaling (recommended).</summary>
    Radial = 0,

    /// <summary>Per-axis (square/box) deadzone.</summary>
    Square = 1,
}

/// <summary>A single point on a response curve. Both axes in [0, 1].</summary>
public sealed record CurvePoint
{
    public float X { get; init; }
    public float Y { get; init; }
}

/// <summary>Per-stick tuning parameters (stored inside profiles).</summary>
public sealed class StickSettings
{
    public DeadzoneMode DeadzoneMode { get; set; } = DeadzoneMode.Radial;

    /// <summary>Deadzone 0..1.</summary>
    public float Deadzone { get; set; } = 0.08f;

    /// <summary>Region inside the deadzone that is re-amplified to full output 0..1.</summary>
    public float AntiDeadzone { get; set; }

    /// <summary>Input magnitude at which output reaches 1.0 (0..1]. Default 1.</summary>
    public float MaxZone { get; set; } = 1f;

    /// <summary>Output multiplier applied after deadzone/max-zone processing.</summary>
    public float Sensitivity { get; set; } = 1f;

    public bool InvertX { get; set; }
    public bool InvertY { get; set; }

    /// <summary>Swap X/Y axes (left stick becomes right stick orientation etc.).</summary>
    public bool SwapAxes { get; set; }

    /// <summary>Optional response curve points (identity when null/empty).</summary>
    public List<CurvePoint>? Curve { get; set; }

    public StickSettings Clone() => (StickSettings)MemberwiseClone();
}

/// <summary>Per-trigger tuning parameters.</summary>
public sealed class TriggerSettings
{
    /// <summary>Deadzone 0..1.</summary>
    public float Deadzone { get; set; }

    /// <summary>Value at/above which the trigger reports full deflection.</summary>
    public float Threshold { get; set; } = 1f;

    public float Sensitivity { get; set; } = 1f;

    public bool Invert { get; set; }

    /// <summary>Optional response curve points (identity when null/empty).</summary>
    public List<CurvePoint>? Curve { get; set; }

    public TriggerSettings Clone() => (TriggerSettings)MemberwiseClone();
}

/// <summary>What the gyroscope drives (Phase 6).</summary>
public enum GyroMode
{
    Off = 0,

    /// <summary>Gyro adds to the right stick (yaw→X, pitch→Y). Axis mapping is
    /// fixture-verified but still pending real-hardware confirmation.</summary>
    ToRightStick = 1,
}

/// <summary>Gyroscope settings (stored inside profiles).</summary>
public sealed class MotionSettings
{
    public GyroMode Mode { get; set; } = GyroMode.Off;

    /// <summary>Output multiplier for gyro→stick (0.1..4).</summary>
    public float Sensitivity { get; set; } = 1f;

    public bool InvertY { get; set; }

    public MotionSettings Clone() => (MotionSettings)MemberwiseClone();
}

/// <summary>What the touchpad drives (Phase 6).</summary>
public enum TouchMode
{
    Off = 0,

    /// <summary>Finger movement → relative mouse cursor movement; tap → left click.</summary>
    ToMouse = 1,

    /// <summary>Finger position → right stick deflection.</summary>
    ToRightStick = 2,
}

/// <summary>Touchpad settings (stored inside profiles).</summary>
public sealed class TouchSettings
{
    public TouchMode Mode { get; set; } = TouchMode.Off;

    /// <summary>Output multiplier (0.1..4).</summary>
    public float Sensitivity { get; set; } = 1f;

    /// <summary>Quick taps (&lt;250 ms, minimal travel) emit a left click in ToMouse mode.</summary>
    public bool TapClicks { get; set; } = true;

    public TouchSettings Clone() => (TouchSettings)MemberwiseClone();
}
