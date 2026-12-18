namespace PICXY.Pad.Core.Models;

/// <summary>
/// Standard controller buttons. Values map to bit positions in <see cref="ControllerState.Buttons"/>.
/// Keep values below 64 so the bitmask stays a single ulong.
/// </summary>
public enum ButtonId
{
    South = 0,       // A / Cross
    East = 1,        // B / Circle
    West = 2,        // X / Square
    North = 3,       // Y / Triangle
    LeftShoulder = 4,
    RightShoulder = 5,
    LeftStick = 6,   // L3
    RightStick = 7,  // R3
    Start = 8,
    Back = 9,
    Guide = 10,      // Home / PS
    DPadUp = 11,
    DPadDown = 12,
    DPadLeft = 13,
    DPadRight = 14,
    Touchpad = 15,   // DS4/DualSense touchpad click
    Mute = 16,       // DualSense mute
    Paddle1 = 17,
    Paddle2 = 18,
    Paddle3 = 19,
    Paddle4 = 20,
    LeftTrigger = 21,  // Digital L2 press (analog value lives in ControllerState)
    RightTrigger = 22, // Digital R2 press
}

/// <summary>Helpers for button bitmasks.</summary>
public static class Buttons
{
    public static ulong Mask(ButtonId button) => 1UL << (int)button;

    public static bool IsPressed(ulong mask, ButtonId button) => (mask & Mask(button)) != 0;

    public static ulong With(ulong mask, ButtonId button, bool pressed) =>
        pressed ? mask | Mask(button) : mask & ~Mask(button);

    public static readonly ulong All = (1UL << 23) - 1;
}
