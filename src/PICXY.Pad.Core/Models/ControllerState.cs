namespace PICXY.Pad.Core.Models;

/// <summary>
/// Raw-to-normalized input snapshot for one controller at one point in time.
/// Reference type so the engine can pool/reuse instances and avoid per-tick allocations.
/// Button state is a bitmask of <see cref="ButtonId"/>; all axes are normalized to [-1, 1]
/// (triggers to [0, 1]) by the provider before the pipeline sees them.
/// </summary>
public sealed class ControllerState
{
    /// <summary>Bitmask of pressed buttons (see <see cref="Buttons"/>).</summary>
    public ulong Buttons;

    public float LeftStickX;
    public float LeftStickY;
    public float RightStickX;
    public float RightStickY;

    public float LeftTrigger;
    public float RightTrigger;

    /// <summary>D-pad as aPOV-style vector: -1..1 on each axis.</summary>
    public float DPadX;
    public float DPadY;

    /// <summary>Battery percentage 0..100 when reported; null when unsupported.</summary>
    public int? BatteryPercent;

    public bool IsCharging;

    // ===== Motion (raw sensor counts as parsed; 0 = no sensor data) =====
    // Scales (documented, hardware verification pending — spec §36):
    // DS4 ≈16.384 counts per °/s (±2000 °/s) and 8192 counts/g;
    // DualSense = 1024 counts per °/s and 8192 counts/g (hid-playstation).
    public short GyroRawX;
    public short GyroRawY;
    public short GyroRawZ;
    public short AccelRawX;
    public short AccelRawY;
    public short AccelRawZ;

    // ===== Touchpad finger 1 (normalized 0..1 over the pad) =====
    public bool TouchPressed;
    public float TouchX;
    public float TouchY;

    /// <summary>Monotonic sequence number assigned by the provider.</summary>
    public long Sequence;

    /// <summary>Timestamp (Stopwatch ticks) when the state was captured.</summary>
    public long TimestampTicks;

    public bool IsPressed(ButtonId button) =>
        PICXY.Pad.Core.Models.Buttons.IsPressed(Buttons, button);

    /// <summary>
    /// Resets everything to the neutral/released state. Used by release-all guarantees
    /// on cancellation, disconnect, and shutdown so no virtual button stays stuck.
    /// </summary>
    public void ReleaseAll()
    {
        Buttons = 0;
        LeftStickX = LeftStickY = RightStickX = RightStickY = 0f;
        LeftTrigger = RightTrigger = 0f;
        DPadX = DPadY = 0f;
        TouchPressed = false;
        TouchX = TouchY = 0f;
        GyroRawX = GyroRawY = GyroRawZ = 0;
        AccelRawX = AccelRawY = AccelRawZ = 0;
        // Battery / sequence / timestamp intentionally preserved.
    }

    public void CopyFrom(ControllerState other)
    {
        Buttons = other.Buttons;
        LeftStickX = other.LeftStickX;
        LeftStickY = other.LeftStickY;
        RightStickX = other.RightStickX;
        RightStickY = other.RightStickY;
        LeftTrigger = other.LeftTrigger;
        RightTrigger = other.RightTrigger;
        DPadX = other.DPadX;
        DPadY = other.DPadY;
        BatteryPercent = other.BatteryPercent;
        IsCharging = other.IsCharging;
        Sequence = other.Sequence;
        TimestampTicks = other.TimestampTicks;
        GyroRawX = other.GyroRawX;
        GyroRawY = other.GyroRawY;
        GyroRawZ = other.GyroRawZ;
        AccelRawX = other.AccelRawX;
        AccelRawY = other.AccelRawY;
        AccelRawZ = other.AccelRawZ;
        TouchPressed = other.TouchPressed;
        TouchX = other.TouchX;
        TouchY = other.TouchY;
    }

    public ControllerState Clone()
    {
        var copy = new ControllerState();
        copy.CopyFrom(this);
        return copy;
    }
}
