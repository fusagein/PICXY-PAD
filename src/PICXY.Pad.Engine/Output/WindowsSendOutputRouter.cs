namespace PICXY.Pad.Engine.Output;

using System.Runtime.InteropServices;
using PICXY.Pad.Core.Interfaces;

/// <summary>
/// Keyboard/mouse output router using Win32 SendInput.
/// Sends only down/up transitions (the frame expresses desired state).
/// On dispose, every held key/button is released so nothing can stick.
/// The optional sender switch lets tests verify transition logic without
/// injecting real input into the machine.
/// </summary>
public sealed class WindowsSendOutputRouter : IOutputRouter
{
    public string Name => "SendInput";

    private readonly HashSet<string> _keys = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _mouse = new(StringComparer.OrdinalIgnoreCase);
    private readonly bool _sendInputEnabled;

    public WindowsSendOutputRouter(bool sendInputEnabled = true)
    {
        _sendInputEnabled = sendInputEnabled;
    }

    /// <summary>Currently held keys (for tests and diagnostics).</summary>
    public IReadOnlyCollection<string> ActiveKeys => _keys;

    /// <summary>Currently held mouse buttons (for tests and diagnostics).</summary>
    public IReadOnlyCollection<string> ActiveMouseButtons => _mouse;

    public void Apply(OutputFrame frame)
    {
        // Keys: press new ones, release missing ones.
        foreach (var key in frame.KeysDown)
        {
            if (_keys.Add(key))
                SendKey(key, up: false);
        }
        if (_keys.Count > 0)
        {
            foreach (var key in _keys.Where(k => !frame.KeysDown.Contains(k)).ToList())
            {
                SendKey(key, up: true);
                _keys.Remove(key);
            }
        }

        // Mouse buttons.
        foreach (var button in frame.MouseDown)
        {
            if (_mouse.Add(button))
                SendMouseButton(button, up: false);
        }
        if (_mouse.Count > 0)
        {
            foreach (var button in _mouse.Where(b => !frame.MouseDown.Contains(b)).ToList())
            {
                SendMouseButton(button, up: true);
                _mouse.Remove(button);
            }
        }

        // Relative mouse movement (Phase 6): fractional deltas accumulate so
        // small per-tick values are not lost.
        ApplyMouseMove(frame);
    }

    /// <summary>Measured: relative mouse moves actually submitted (tests/diagnostics).</summary>
    public long MoveCount { get; private set; }

    private float _moveAccumX;
    private float _moveAccumY;

    private void ApplyMouseMove(OutputFrame frame)
    {
        _moveAccumX += frame.MouseDeltaX;
        _moveAccumY += frame.MouseDeltaY;
        int dx = (int)Math.Truncate(_moveAccumX);
        int dy = (int)Math.Truncate(_moveAccumY);
        if (dx == 0 && dy == 0) return;

        _moveAccumX -= dx;
        _moveAccumY -= dy;
        MoveCount++;

        if (!_sendInputEnabled) return;

        var input = new INPUT
        {
            Type = 1, // INPUT_MOUSE
            U = new InputUnion
            {
                Mi = new MOUSEINPUT { Dx = dx, Dy = dy, DwFlags = 0x0001 }, // MOUSEEVENTF_MOVE
            },
        };
        SendInput(1, [input], Marshal.SizeOf<INPUT>());
    }

    public void ReleaseAll()
    {
        foreach (var key in _keys) SendKey(key, up: true);
        _keys.Clear();
        foreach (var button in _mouse) SendMouseButton(button, up: true);
        _mouse.Clear();
    }

    public void Dispose() => ReleaseAll();

    // ===== Key name → virtual-key resolution =====

    private static readonly Dictionary<string, ushort> NamedKeys =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["Space"] = 0x20,
            ["Enter"] = 0x0D,
            ["Escape"] = 0x1B,
            ["Esc"] = 0x1B,
            ["Tab"] = 0x09,
            ["Backspace"] = 0x08,
            ["Shift"] = 0x10,
            ["LShift"] = 0xA0,
            ["RShift"] = 0xA1,
            ["Ctrl"] = 0x11,
            ["LCtrl"] = 0xA2,
            ["RCtrl"] = 0xA3,
            ["Alt"] = 0x12,
            ["LAlt"] = 0xA4,
            ["RAlt"] = 0xA5,
            ["Up"] = 0x26,
            ["Down"] = 0x28,
            ["Left"] = 0x25,
            ["Right"] = 0x27,
            ["Home"] = 0x24,
            ["End"] = 0x23,
            ["PageUp"] = 0x21,
            ["PageDown"] = 0x22,
            ["Insert"] = 0x2D,
            ["Delete"] = 0x2E,
            ["PrintScreen"] = 0x2C,
            ["Pause"] = 0x13,
            ["CapsLock"] = 0x14,
            ["NumLock"] = 0x90,
            ["ScrollLock"] = 0x91,
            ["Minus"] = 0xBD,
            ["Equals"] = 0xBB,
            ["LBracket"] = 0xDB,
            ["RBracket"] = 0xDD,
            ["Semicolon"] = 0xBA,
            ["Quote"] = 0xDE,
            ["Comma"] = 0xBC,
            ["Period"] = 0xBE,
            ["Slash"] = 0xBF,
            ["Backslash"] = 0xDC,
            ["Grave"] = 0xC0,
        };

    /// <summary>
    /// Resolve a key name to a virtual-key code.
    /// Supported: A–Z, 0–9, F1–F12 and the named keys above.
    /// Unknown names are ignored (never guessed).
    /// </summary>
    public static bool TryResolveVk(string key, out ushort vk)
    {
        vk = 0;
        if (string.IsNullOrWhiteSpace(key)) return false;

        if (NamedKeys.TryGetValue(key, out vk)) return true;

        if (key.Length == 1)
        {
            char c = key[0];
            if (c is >= 'A' and <= 'Z') { vk = c; return true; }
            if (c is >= 'a' and <= 'z') { vk = char.ToUpperInvariant(c); return true; }
            if (c is >= '0' and <= '9') { vk = c; return true; }
        }

        if (key.Length is >= 2 and <= 3 &&
            (key[0] is 'F' or 'f') &&
            int.TryParse(key[1..], out int fn) &&
            fn is >= 1 and <= 12)
        {
            vk = (ushort)(0x70 + fn - 1);
            return true;
        }

        return false;
    }

    private void SendKey(string key, bool up)
    {
        if (!TryResolveVk(key, out ushort vk)) return;
        if (!_sendInputEnabled) return;

        var input = new INPUT
        {
            Type = 0, // INPUT_KEYBOARD
            U = new InputUnion
            {
                Ki = new KEYBDINPUT
                {
                    WVk = vk,
                    DwFlags = up ? 0x0002u : 0u, // KEYEVENTF_KEYUP
                },
            },
        };
        SendInput(1, [input], Marshal.SizeOf<INPUT>());
    }

    private void SendMouseButton(string button, bool up)
    {
        uint flags = button.ToLowerInvariant() switch
        {
            "left" => up ? 0x0004u : 0x0002u,     // LEFTUP / LEFTDOWN
            "right" => up ? 0x0010u : 0x0008u,    // RIGHTUP / RIGHTDOWN
            "middle" => up ? 0x0040u : 0x0020u,   // MIDDLEUP / MIDDLEDOWN
            _ => 0,
        };
        if (flags == 0 || !_sendInputEnabled) return;

        var input = new INPUT
        {
            Type = 1, // INPUT_MOUSE
            U = new InputUnion { Mi = new MOUSEINPUT { DwFlags = flags } },
        };
        SendInput(1, [input], Marshal.SizeOf<INPUT>());
    }

    // ===== Win32 surface =====

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort WVk;
        public ushort WScan;
        public uint DwFlags;
        public uint Time;
        public IntPtr DwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int Dx;
        public int Dy;
        public uint MouseData;
        public uint DwFlags;
        public uint Time;
        public IntPtr DwExtraInfo;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public KEYBDINPUT Ki;
        [FieldOffset(0)] public MOUSEINPUT Mi;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint Type;
        public InputUnion U;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);
}

/// <summary>No-op router for tests and backend-less sessions.</summary>
public sealed class NullOutputRouter : IOutputRouter
{
    public string Name => "Null";
    public void Apply(OutputFrame frame) { }
    public void ReleaseAll() { }
    public void Dispose() { }
}
