namespace PICXY.Pad.Devices.Parsing;

using System.Buffers.Binary;
using PICXY.Pad.Core.Models;

/// <summary>
/// Pure, allocation-free gamepad report parsers. All conversions are unit-tested
/// against crafted byte arrays.
///
/// ⚠️ Honesty note: Sony layouts (DS4/DualSense) follow documented USB/BT report
/// layouts. Generic-layout and BT-offset accuracy on real hardware still requires
/// hardware verification (spec §36) — results must be labeled accordingly.
///
/// Axis convention (all providers): X right = +1, Y up = +1, triggers 0..1.
/// </summary>
public static class GamepadReportParser
{
    // Sony
    private const ushort SonyVendorId = 0x054C;
    // Microsoft — excluded from HID to avoid duplicate entries with XInput.
    private const ushort MicrosoftVendorId = 0x045E;

    /// <summary>Dispatch to the right parser for this device. False = unsupported layout.</summary>
    public static bool TryParse(ReadOnlySpan<byte> report, ushort vid, ushort pid, bool bluetooth, ControllerState state)
    {
        if (report.Length < 4) return false;

        if (vid == SonyVendorId)
        {
            ParseSony(report, bluetooth, state);
            return true;
        }

        // Xbox controllers are served by the XInput provider (no duplicate HID entry).
        if (vid == MicrosoftVendorId) return false;

        ParseGeneric(report, state);
        return true;
    }

    /// <summary>
    /// Sony DualShock 4 / DualSense family.
    /// USB: report id 0x01, offsets as below. BT: extra leading byte → +1 shift.
    /// Layout (USB): [0]=id [1]=LX [2]=LY [3]=RX [4]=RY [5]=hat+face
    /// [6]=shoulders [7]=PS/touch/mute [8]=counter [9]=L2 [10]=R2
    /// </summary>
    public static void ParseSony(ReadOnlySpan<byte> r, bool bluetooth, ControllerState state)
    {
        int o = bluetooth ? 1 : 0; // BT shift
        if (r.Length < 11 + o) return;

        state.LeftStickX = ToAxis(r[1 + o]);
        state.LeftStickY = -ToAxis(r[2 + o]);      // HID: 0 = up → +1 after negate
        state.RightStickX = ToAxis(r[3 + o]);
        state.RightStickY = -ToAxis(r[4 + o]);

        ulong buttons = 0;

        int hat = r[5 + o] & 0x0F;
        ApplyHat(hat, ref state.DPadX, ref state.DPadY, ref buttons);

        byte face = r[5 + o];
        if ((face & 0x10) != 0) buttons |= Buttons.Mask(ButtonId.West);    // Square
        if ((face & 0x20) != 0) buttons |= Buttons.Mask(ButtonId.South);   // Cross
        if ((face & 0x40) != 0) buttons |= Buttons.Mask(ButtonId.East);    // Circle
        if ((face & 0x80) != 0) buttons |= Buttons.Mask(ButtonId.North);   // Triangle

        byte shoulders = r[6 + o];
        if ((shoulders & 0x01) != 0) buttons |= Buttons.Mask(ButtonId.LeftShoulder);
        if ((shoulders & 0x02) != 0) buttons |= Buttons.Mask(ButtonId.RightShoulder);
        if ((shoulders & 0x04) != 0) buttons |= Buttons.Mask(ButtonId.LeftTrigger);
        if ((shoulders & 0x08) != 0) buttons |= Buttons.Mask(ButtonId.RightTrigger);
        if ((shoulders & 0x10) != 0) buttons |= Buttons.Mask(ButtonId.Back);   // Share
        if ((shoulders & 0x20) != 0) buttons |= Buttons.Mask(ButtonId.Start);  // Options
        if ((shoulders & 0x40) != 0) buttons |= Buttons.Mask(ButtonId.LeftStick);
        if ((shoulders & 0x80) != 0) buttons |= Buttons.Mask(ButtonId.RightStick);

        byte misc = r[7 + o];
        if ((misc & 0x01) != 0) buttons |= Buttons.Mask(ButtonId.Guide);   // PS
        if ((misc & 0x02) != 0) buttons |= Buttons.Mask(ButtonId.Touchpad);
        if ((misc & 0x04) != 0) buttons |= Buttons.Mask(ButtonId.Mute);    // DualSense

        state.Buttons = buttons;
        state.LeftTrigger = r[9 + o] / 255f;
        state.RightTrigger = r[10 + o] / 255f;
    }

    /// <summary>
    /// Generic HID gamepad layout:
    /// [0]=id [1..2]=X [3..4]=Y [5..6]=Z [7..8]=Rz (16-bit LE, center 0x8000)
    /// [9]=hat nibble [10..11]=buttons
    /// Button bits: 0=South 1=East 2=West 3=North 4=L1 5=R1 6=Back 7=Start;
    /// byte 11: 0=L3 1=R3.
    /// </summary>
    public static void ParseGeneric(ReadOnlySpan<byte> r, ControllerState state)
    {
        if (r.Length < 12) return;

        state.LeftStickX = ToAxis16(BinaryPrimitives.ReadUInt16LittleEndian(r.AsSpan(1)));
        state.LeftStickY = -ToAxis16(BinaryPrimitives.ReadUInt16LittleEndian(r.AsSpan(3)));
        state.RightStickX = ToAxis16(BinaryPrimitives.ReadUInt16LittleEndian(r.AsSpan(5)));
        state.RightStickY = -ToAxis16(BinaryPrimitives.ReadUInt16LittleEndian(r.AsSpan(7)));

        ulong buttons = 0;
        ApplyHat(r[9] & 0x0F, ref state.DPadX, ref state.DPadY, ref buttons);

        byte b0 = r[10];
        if ((b0 & 0x01) != 0) buttons |= Buttons.Mask(ButtonId.South);
        if ((b0 & 0x02) != 0) buttons |= Buttons.Mask(ButtonId.East);
        if ((b0 & 0x04) != 0) buttons |= Buttons.Mask(ButtonId.West);
        if ((b0 & 0x08) != 0) buttons |= Buttons.Mask(ButtonId.North);
        if ((b0 & 0x10) != 0) buttons |= Buttons.Mask(ButtonId.LeftShoulder);
        if ((b0 & 0x20) != 0) buttons |= Buttons.Mask(ButtonId.RightShoulder);
        if ((b0 & 0x40) != 0) buttons |= Buttons.Mask(ButtonId.Back);
        if ((b0 & 0x80) != 0) buttons |= Buttons.Mask(ButtonId.Start);

        byte b1 = r[11];
        if ((b1 & 0x01) != 0) buttons |= Buttons.Mask(ButtonId.LeftStick);
        if ((b1 & 0x02) != 0) buttons |= Buttons.Mask(ButtonId.RightStick);

        state.Buttons = buttons;
        // Generic triggers: no standard analog trigger fields — keep 0
        // (capability model must not fake trigger data we do not have).
        state.LeftTrigger = 0f;
        state.RightTrigger = 0f;
    }

    /// <summary>
    /// Convert one XInput gamepad sample (documented, stable API layout).
    /// </summary>
    public static void ApplyXInput(
        ushort wButtons, byte lt, byte rt,
        short thumbLX, short thumbLY, short thumbRX, short thumbRY,
        ControllerState state)
    {
        ulong buttons = 0;
        if ((wButtons & 0x0001) != 0) buttons |= Buttons.Mask(ButtonId.DPadUp);
        if ((wButtons & 0x0002) != 0) buttons |= Buttons.Mask(ButtonId.DPadDown);
        if ((wButtons & 0x0004) != 0) buttons |= Buttons.Mask(ButtonId.DPadLeft);
        if ((wButtons & 0x0008) != 0) buttons |= Buttons.Mask(ButtonId.DPadRight);
        if ((wButtons & 0x0010) != 0) buttons |= Buttons.Mask(ButtonId.Start);
        if ((wButtons & 0x0020) != 0) buttons |= Buttons.Mask(ButtonId.Back);
        if ((wButtons & 0x0040) != 0) buttons |= Buttons.Mask(ButtonId.LeftStick);
        if ((wButtons & 0x0080) != 0) buttons |= Buttons.Mask(ButtonId.RightStick);
        if ((wButtons & 0x0100) != 0) buttons |= Buttons.Mask(ButtonId.LeftShoulder);
        if ((wButtons & 0x0200) != 0) buttons |= Buttons.Mask(ButtonId.RightShoulder);
        if ((wButtons & 0x1000) != 0) buttons |= Buttons.Mask(ButtonId.South); // A
        if ((wButtons & 0x2000) != 0) buttons |= Buttons.Mask(ButtonId.East);  // B
        if ((wButtons & 0x4000) != 0) buttons |= Buttons.Mask(ButtonId.West);  // X
        if ((wButtons & 0x8000) != 0) buttons |= Buttons.Mask(ButtonId.North); // Y

        state.Buttons = buttons;
        state.LeftTrigger = lt / 255f;
        state.RightTrigger = rt / 255f;
        state.LeftStickX = ToAxis16((ushort)(thumbLX + 32768));
        state.LeftStickY = thumbLY / 32767f;   // XInput: +Y = up (already our convention)
        state.RightStickX = ToAxis16((ushort)(thumbRX + 32768));
        state.RightStickY = thumbRY / 32767f;

        // Clamp in case of ±32767 overshoot.
        state.LeftStickX = Math.Clamp(state.LeftStickX, -1f, 1f);
        state.RightStickX = Math.Clamp(state.RightStickX, -1f, 1f);
        state.LeftStickY = Math.Clamp(state.LeftStickY, -1f, 1f);
        state.RightStickY = Math.Clamp(state.RightStickY, -1f, 1f);
    }

    /// <summary>
    /// D-pad hat nibble → vector + button masks.
    /// 0=N 1=NE 2=E 3=SE 4=S 5=SW 6=W 7=NW, 8+=released.
    /// </summary>
    public static void ApplyHat(int hat, ref float dpadX, ref float dpadY, ref ulong buttons)
    {
        const float d = 0.70710678f; // √2/2

        // D-pad state derives solely from the hat — clear previous dpad bits first.
        buttons &= ~(Buttons.Mask(ButtonId.DPadUp) | Buttons.Mask(ButtonId.DPadDown) |
                     Buttons.Mask(ButtonId.DPadLeft) | Buttons.Mask(ButtonId.DPadRight));

        (dpadX, dpadY) = hat switch
    {
            0 => (0f, 1f),
            1 => (d, d),
            2 => (1f, 0f),
            3 => (d, -d),
            4 => (0f, -1f),
            5 => (-d, -d),
            6 => (-1f, 0f),
            7 => (-d, d),
            _ => (0f, 0f),
        };

        if (hat == 0 || hat == 1 || hat == 7) buttons |= Buttons.Mask(ButtonId.DPadUp);
        if (hat == 3 || hat == 4 || hat == 5) buttons |= Buttons.Mask(ButtonId.DPadDown);
        if (hat == 5 || hat == 6 || hat == 7) buttons |= Buttons.Mask(ButtonId.DPadLeft);
        if (hat == 1 || hat == 2 || hat == 3) buttons |= Buttons.Mask(ButtonId.DPadRight);
    }

    /// <summary>8-bit axis → [-1, 1] (center 128).</summary>
    public static float ToAxis(byte value) => Math.Clamp((value - 128) / 127.5f, -1f, 1f);

    /// <summary>16-bit axis → [-1, 1] (center 0x8000).</summary>
    public static float ToAxis16(ushort value) => Math.Clamp((value - 32768) / 32767.5f, -1f, 1f);
}
