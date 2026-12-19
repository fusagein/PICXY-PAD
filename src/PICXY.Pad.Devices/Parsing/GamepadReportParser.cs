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
            // DualSense family has its own report layout (Linux hid-playstation).
            if (pid is 0x0CE6 or 0x0DF2)
                ParseDualSense(report, bluetooth, state);
            else
                ParseSony(report, bluetooth, state);
            return true;
        }

        // Xbox controllers are served by the XInput provider (no duplicate HID entry).
        if (vid == MicrosoftVendorId) return false;

        ParseGeneric(report, state);
        return true;
    }

    /// <summary>
    /// DualShock 4 input report (all DS4 PIDs).
    /// USB: report id 0x01 at [0]. Bluetooth (0x11): 2-byte longer header → +2 shift.
    /// Layout (USB, id at 0): [1-4] sticks · [5] hat+face · [6] shoulders ·
    /// [7] PS/bit0 + touchpad-click/bit1 + counter in upper bits · [8] L2 · [9] R2 ·
    /// [10-11] sensor timestamp · [12] temperature · [13-18] gyro X/Y/Z i16 LE ·
    /// [19-24] accel X/Y/Z i16 LE · [35-39] touch finger 1 (contact byte MSB0=touching,
    /// then packed 12-bit x/y; pad space 1920×942).
    /// Sources: ds4drv (real hardware), Linux hid-sony/hid-playstation
    /// ("header is 2 bytes longer" on BT), ViGEmBus issue hex dump (gyro at 13),
    /// DsHidMini (contact = byte 35 MSB0). ⚠️ Conversion is fixture-tested;
    /// real-hardware verification is still pending (spec §36 honesty rule).
    /// </summary>
    public static void ParseSony(ReadOnlySpan<byte> r, bool bluetooth, ControllerState state)
    {
        int o = bluetooth ? 2 : 0;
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
        state.LeftTrigger = r[8 + o] / 255f;
        state.RightTrigger = r[9 + o] / 255f;

        // Motion (raw counts; documented scales in ControllerState).
        if (r.Length >= 25 + o)
        {
            state.GyroRawX = ReadI16(r, 13 + o);
            state.GyroRawY = ReadI16(r, 15 + o);
            state.GyroRawZ = ReadI16(r, 17 + o);
            state.AccelRawX = ReadI16(r, 19 + o);
            state.AccelRawY = ReadI16(r, 21 + o);
            state.AccelRawZ = ReadI16(r, 23 + o);
        }

        // Touchpad finger 1.
        if (r.Length >= 39 + o)
        {
            bool touching = (r[35 + o] & 0x80) == 0;
            if (touching)
            {
                int x = ((r[37 + o] & 0x0F) << 8) | r[36 + o];
                int y = (r[38 + o] << 4) | ((r[37 + o] & 0xF0) >> 4);
                state.TouchPressed = true;
                state.TouchX = Math.Clamp(x / 1920f, 0f, 1f);
                state.TouchY = Math.Clamp(y / 942f, 0f, 1f);
            }
            else
            {
                state.TouchPressed = false;
            }
        }
    }

    /// <summary>
    /// DualSense / DualSense Edge input report (PIDs 0x0CE6 / 0x0DF2).
    /// USB: id at [0]; Bluetooth (0x31): +1 header before the same body.
    /// Layout (USB, id at 0): [1-4] sticks · [5] L2 · [6] R2 · [7] sequence ·
    /// [8] hat+face · [9] shoulders · [10] PS/touch/mute · [11] reserved ·
    /// [16-21] gyro X/Y/Z i16 · [22-27] accel X/Y/Z i16 · [28-31] sensor timestamp ·
    /// [32] reserved · [33-36] touch finger 1 (4 bytes: contact/id, x lo, x-hi|y-lo, y-hi;
    /// pad space 1920×1080).
    /// Source: Linux drivers/hid/hid-playstation.c documentation. ⚠️ Fixture-tested;
    /// hardware verification pending (spec §36).
    /// </summary>
    public static void ParseDualSense(ReadOnlySpan<byte> r, bool bluetooth, ControllerState state)
    {
        int o = bluetooth ? 1 : 0;
        if (r.Length < 11 + o) return;

        state.LeftStickX = ToAxis(r[1 + o]);
        state.LeftStickY = -ToAxis(r[2 + o]);
        state.RightStickX = ToAxis(r[3 + o]);
        state.RightStickY = -ToAxis(r[4 + o]);

        state.LeftTrigger = r[5 + o] / 255f;
        state.RightTrigger = r[6 + o] / 255f;

        ulong buttons = 0;
        int hat = r[8 + o] & 0x0F;
        ApplyHat(hat, ref state.DPadX, ref state.DPadY, ref buttons);

        byte face = r[8 + o];
        if ((face & 0x10) != 0) buttons |= Buttons.Mask(ButtonId.West);    // Square
        if ((face & 0x20) != 0) buttons |= Buttons.Mask(ButtonId.South);   // Cross
        if ((face & 0x40) != 0) buttons |= Buttons.Mask(ButtonId.East);    // Circle
        if ((face & 0x80) != 0) buttons |= Buttons.Mask(ButtonId.North);   // Triangle

        byte shoulders = r[9 + o];
        if ((shoulders & 0x01) != 0) buttons |= Buttons.Mask(ButtonId.LeftShoulder);
        if ((shoulders & 0x02) != 0) buttons |= Buttons.Mask(ButtonId.RightShoulder);
        if ((shoulders & 0x04) != 0) buttons |= Buttons.Mask(ButtonId.LeftTrigger);
        if ((shoulders & 0x08) != 0) buttons |= Buttons.Mask(ButtonId.RightTrigger);
        if ((shoulders & 0x10) != 0) buttons |= Buttons.Mask(ButtonId.Back);   // Create
        if ((shoulders & 0x20) != 0) buttons |= Buttons.Mask(ButtonId.Start);  // Options
        if ((shoulders & 0x40) != 0) buttons |= Buttons.Mask(ButtonId.LeftStick);
        if ((shoulders & 0x80) != 0) buttons |= Buttons.Mask(ButtonId.RightStick);

        byte special = r[10 + o];
        if ((special & 0x01) != 0) buttons |= Buttons.Mask(ButtonId.Guide);   // PS
        if ((special & 0x02) != 0) buttons |= Buttons.Mask(ButtonId.Touchpad);
        if ((special & 0x04) != 0) buttons |= Buttons.Mask(ButtonId.Mute);

        state.Buttons = buttons;

        if (r.Length >= 28 + o)
        {
            state.GyroRawX = ReadI16(r, 16 + o);
            state.GyroRawY = ReadI16(r, 18 + o);
            state.GyroRawZ = ReadI16(r, 20 + o);
            state.AccelRawX = ReadI16(r, 22 + o);
            state.AccelRawY = ReadI16(r, 24 + o);
            state.AccelRawZ = ReadI16(r, 26 + o);
        }

        if (r.Length >= 37 + o)
        {
            bool touching = (r[33 + o] & 0x80) == 0;
            if (touching)
            {
                int x = r[34 + o] | ((r[35 + o] & 0x0F) << 8);
                int y = ((r[35 + o] & 0xF0) >> 4) | (r[36 + o] << 4);
                state.TouchPressed = true;
                state.TouchX = Math.Clamp(x / 1920f, 0f, 1f);
                state.TouchY = Math.Clamp(y / 1080f, 0f, 1f);
            }
            else
            {
                state.TouchPressed = false;
            }
        }
    }

    /// <summary>Little-endian int16 at <paramref name="index"/>.</summary>
    private static short ReadI16(ReadOnlySpan<byte> r, int index) =>
        (short)(r[index] | (r[index + 1] << 8));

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

        state.LeftStickX = ToAxis16(BinaryPrimitives.ReadUInt16LittleEndian(r.Slice(1)));
        state.LeftStickY = -ToAxis16(BinaryPrimitives.ReadUInt16LittleEndian(r.Slice(3)));
        state.RightStickX = ToAxis16(BinaryPrimitives.ReadUInt16LittleEndian(r.Slice(5)));
        state.RightStickY = -ToAxis16(BinaryPrimitives.ReadUInt16LittleEndian(r.Slice(7)));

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
