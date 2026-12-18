namespace PICXY.Pad.DeviceTests;

using PICXY.Pad.Core.Models;
using PICXY.Pad.Devices.Parsing;
using Xunit;

/// <summary>
/// Parser tests against crafted byte arrays. These verify OUR conversion logic;
/// they are not hardware verification (spec §36 honesty rule).
/// </summary>
public class GamepadReportParserTests
{
    private static ControllerState NewState() => new();

    // ===== Axis conversions =====

    [Theory]
    [InlineData(128, 0f)]
    [InlineData(0, -1f)]
    [InlineData(255, 1f)]
    public void ToAxis_MapsEightBit(byte input, float expected)
    {
        Assert.Equal(expected, GamepadReportParser.ToAxis(input), 2);
    }

    [Fact]
    public void ToAxis16_Center_IsZero()
    {
        Assert.Equal(0f, GamepadReportParser.ToAxis16(32768), 4);
    }

    // ===== Hat =====

    [Fact]
    public void Hat_North_SetsUpVectorAndButton()
    {
        float x = 0, y = 0;
        ulong buttons = 0;
        GamepadReportParser.ApplyHat(0, ref x, ref y, ref buttons);
        Assert.Equal(0f, x);
        Assert.Equal(1f, y);
        Assert.True(Buttons.IsPressed(buttons, ButtonId.DPadUp));
    }

    [Fact]
    public void Hat_East_SetsRightVectorAndButton()
    {
        float x = 0, y = 0;
        ulong buttons = 0;
        GamepadReportParser.ApplyHat(2, ref x, ref y, ref buttons);
        Assert.Equal(1f, x);
        Assert.Equal(0f, y);
        Assert.True(Buttons.IsPressed(buttons, ButtonId.DPadRight));
    }

    [Fact]
    public void Hat_Released_ClearsAllDpadBits()
    {
        float x = 9, y = 9;
        // Start with every dpad direction pressed — released hat must clear them.
        ulong buttons = Buttons.Mask(ButtonId.DPadUp) | Buttons.Mask(ButtonId.DPadDown) |
                        Buttons.Mask(ButtonId.DPadLeft) | Buttons.Mask(ButtonId.DPadRight);
        GamepadReportParser.ApplyHat(8, ref x, ref y, ref buttons);
        Assert.Equal(0f, x);
        Assert.Equal(0f, y);
        Assert.Equal(0ul, buttons);
    }

    // ===== Sony (DS4/DualSense) =====

    [Fact]
    public void SonyUsb_NeutralReport_IsNeutral()
    {
        var r = new byte[64];
        r[0] = 0x01;
        r[1] = 128; r[2] = 128; r[3] = 128; r[4] = 128; // stick centers
        r[5] = 0x08; // hat released
        var s = NewState();

        GamepadReportParser.ParseSony(r, bluetooth: false, s);

        Assert.Equal(0f, s.LeftStickX);
        Assert.Equal(0f, s.LeftStickY);
        Assert.Equal(0ul, s.Buttons);
        Assert.Equal(0f, s.LeftTrigger);
    }

    [Fact]
    public void SonyUsb_CrossPressed_IsSouth()
    {
        var r = new byte[64];
        r[5] = 0x08 | 0x20; // hat released + Cross bit
        var s = NewState();

        GamepadReportParser.ParseSony(r, bluetooth: false, s);

        Assert.True(s.IsPressed(ButtonId.South));
        Assert.False(s.IsPressed(ButtonId.East));
    }

    [Fact]
    public void SonyUsb_DpadUp_Works()
    {
        var r = new byte[64];
        r[5] = 0x00; // hat = 0 (North)
        var s = NewState();

        GamepadReportParser.ParseSony(r, bluetooth: false, s);

        Assert.True(s.IsPressed(ButtonId.DPadUp));
        Assert.Equal(1f, s.DPadY);
    }

    [Fact]
    public void SonyUsb_ShouldersAndSystemButtons_Map()
    {
        var r = new byte[64];
        r[5] = 0x08;
        r[6] = 0x01 | 0x10 | 0x20; // L1 + Share + Options
        r[7] = 0x01 | 0x02;        // PS + Touchpad
        var s = NewState();

        GamepadReportParser.ParseSony(r, bluetooth: false, s);

        Assert.True(s.IsPressed(ButtonId.LeftShoulder));
        Assert.True(s.IsPressed(ButtonId.Back));
        Assert.True(s.IsPressed(ButtonId.Start));
        Assert.True(s.IsPressed(ButtonId.Guide));
        Assert.True(s.IsPressed(ButtonId.Touchpad));
    }

    [Fact]
    public void SonyUsb_TriggerAnalogs_Scaled()
    {
        var r = new byte[64];
        r[9] = 255;
        r[10] = 128;
        var s = NewState();

        GamepadReportParser.ParseSony(r, bluetooth: false, s);

        Assert.Equal(1f, s.LeftTrigger, 2);
        Assert.Equal(128 / 255f, s.RightTrigger, 2);
    }

    [Fact]
    public void SonyUsb_StickUp_IsPositiveY()
    {
        var r = new byte[64];
        r[2] = 0; // Y byte 0 = physically up
        var s = NewState();

        GamepadReportParser.ParseSony(r, bluetooth: false, s);

        Assert.True(s.LeftStickY > 0.9f, "Up must be +1 (unified convention)");
    }

    [Fact]
    public void SonyBt_UsesShiftedOffsets()
    {
        var r = new byte[78];
        r[0] = 0x11;
        r[1] = 0x80;            // BT filler byte
        r[2] = 255;             // LX at offset 2 when BT
        r[6] = 0x08 | 0x20;     // hat released + Cross share offset 6 in BT
        var s = NewState();

        GamepadReportParser.ParseSony(r, bluetooth: true, s);

        Assert.Equal(1f, s.LeftStickX, 2);
        Assert.True(s.IsPressed(ButtonId.South));
    }

    // ===== Generic HID =====

    [Fact]
    public void Generic_FullDeflectionAxes_Map()
    {
        var r = new byte[16];
        // X = 0xFFFF (max right), Y = 0x0000 (up after negate), Z/Rz center
        r[1] = 0xFF; r[2] = 0xFF;
        r[3] = 0x00; r[4] = 0x00;
        r[5] = 0x00; r[6] = 0x80;
        r[7] = 0x00; r[8] = 0x80;
        r[9] = 0x08; // hat released
        var s = NewState();

        GamepadReportParser.ParseGeneric(r, s);

        Assert.Equal(1f, s.LeftStickX, 2);
        Assert.Equal(1f, s.LeftStickY, 2); // up = +1
        Assert.Equal(0f, s.RightStickX, 2);
    }

    [Fact]
    public void Generic_Buttons_Map()
    {
        var r = new byte[16];
        r[9] = 0x08;
        r[10] = 0x01 | 0x80; // South + Start
        r[11] = 0x02;        // R3
        var s = NewState();

        GamepadReportParser.ParseGeneric(r, s);

        Assert.True(s.IsPressed(ButtonId.South));
        Assert.True(s.IsPressed(ButtonId.Start));
        Assert.True(s.IsPressed(ButtonId.RightStick));
        // Generic layout has no analog trigger fields — must stay 0 (never fake).
        Assert.Equal(0f, s.LeftTrigger);
    }

    // ===== XInput =====

    [Fact]
    public void XInput_ButtonsAndTriggers_Map()
    {
        var s = NewState();
        GamepadReportParser.ApplyXInput(
            wButtons: 0x1000 | 0x0010 | 0x0001, // A + Start + DPadUp
            lt: 255, rt: 0,
            thumbLX: 0, thumbLY: 0, thumbRX: 0, thumbRY: 0,
            state: s);

        Assert.True(s.IsPressed(ButtonId.South));
        Assert.True(s.IsPressed(ButtonId.Start));
        Assert.True(s.IsPressed(ButtonId.DPadUp));
        Assert.Equal(1f, s.LeftTrigger, 2);
        Assert.Equal(0f, s.RightTrigger);
    }

    [Fact]
    public void XInput_Thumbsticks_RespectUpConvention()
    {
        var s = NewState();
        GamepadReportParser.ApplyXInput(
            0, 0, 0,
            thumbLX: 32767, thumbLY: 32767,  // full right + full up
            thumbRX: -32768, thumbRY: -32768,
            state: s);

        Assert.Equal(1f, s.LeftStickX, 2);
        Assert.Equal(1f, s.LeftStickY, 2);   // XInput +Y = up = our +1
        Assert.Equal(-1f, s.RightStickX, 2);
        Assert.Equal(-1f, s.RightStickY, 2);
    }

    // ===== Dispatch =====

    [Fact]
    public void TryParse_SonyVendor_RoutesToSony()
    {
        var r = new byte[64];
        r[5] = 0x08 | 0x40; // Circle → East
        var s = NewState();

        bool ok = GamepadReportParser.TryParse(r, 0x054C, 0x09CC, false, s);

        Assert.True(ok);
        Assert.True(s.IsPressed(ButtonId.East));
    }

    [Fact]
    public void TryParse_MicrosoftVendor_IsRejected_XInputOwnsIt()
    {
        var r = new byte[16];
        var s = NewState();

        // Xbox devices must NOT be double-listed by the HID path.
        bool ok = GamepadReportParser.TryParse(r, 0x045E, 0x0B13, false, s);

        Assert.False(ok);
    }

    [Fact]
    public void TryParse_TooShortReport_Fails()
    {
        var s = NewState();
        Assert.False(GamepadReportParser.TryParse(new byte[2], 0x1234, 0x5678, false, s));
    }
}
