namespace PICXY.Pad.App.Services;

using System.Runtime.InteropServices;

/// <summary>
/// Shell tray icon (spec §31 "tray lifecycle") on a dedicated message-loop
/// thread: Open activates the main window, Exit performs a real exit (it
/// bypasses close-to-tray). No NuGet, plain Win32 — the icon comes from the
/// executable's embedded icon (ApplicationIcon).
/// </summary>
public sealed class TrayIcon : IDisposable
{
    private const uint WM_RBUTTONUP = 0x0205;
    private const uint WM_LBUTTONDBLCLK = 0x0203;
    private const uint WM_CONTEXTMENU = 0x007B;
    private const uint WM_TRAYCALLBACK = 0x0400 + 42; // WM_APP+42

    private const uint NIM_ADD = 0x00000000;
    private const uint NIM_DELETE = 0x00000002;
    private const uint NIF_MESSAGE = 0x00000001;
    private const uint NIF_ICON = 0x00000002;
    private const uint NIF_TIP = 0x00000004;

    private const uint TPM_RIGHTBUTTON = 0x00000002;
    private const uint TPM_RETURNCMD = 0x0100;
    private const uint MF_STRING = 0x00000000;
    private const uint MF_SEPARATOR = 0x00000800;

    private const int CMD_OPEN = 100;
    private const int CMD_EXIT = 101;

    private readonly Action _onOpen;
    private readonly Action _onExit;
    private readonly Thread _thread;
    private volatile bool _disposed;

    private IntPtr _hwnd;
    private IntPtr _hIcon;
    private IntPtr _menu;
    private readonly uint _trayId = 1;

    public TrayIcon(Action onOpen, Action onExit)
    {
        _onOpen = onOpen;
        _onExit = onExit;
        _thread = new Thread(Run) { IsBackground = true, Name = "PICXY-Tray" };
        _thread.Start();
    }

    private void Run()
    {
        var wc = new WNDCLASS
        {
            lpfnWndProc = WndProc,
            hInstance = GetModuleHandle(null),
            lpszClassName = "PICXY_PAD_TrayWindow",
        };
        RegisterClassEx(ref wc);

        _hwnd = CreateWindowEx(
            0, wc.lpszClassName, "PICXY_PAD_Tray", 0,
            0, 0, 0, 0, HWND_MESSAGE, IntPtr.Zero, wc.hInstance, IntPtr.Zero);

        ExtractIconEx(Environment.ProcessPath ?? string.Empty, 0, out var large, out var small, 1);
        _hIcon = large != IntPtr.Zero ? large : small;
        if (_hIcon == IntPtr.Zero)
            _hIcon = LoadIcon(IntPtr.Zero, IDI_APPLICATION);

        var nid = new NOTIFYICONDATA
        {
            cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATA>(),
            hWnd = _hwnd,
            uID = _trayId,
            uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP,
            uCallbackMessage = WM_TRAYCALLBACK,
            hIcon = _hIcon,
            szTip = "PICXY PAD — your controller, your rules.",
        };
        Shell_NotifyIcon(NIM_ADD, ref nid);

        while (!_disposed && GetMessage(out var msg, IntPtr.Zero, 0, 0))
        {
            DispatchMessage(ref msg);
        }

        Shell_NotifyIcon(NIM_DELETE, ref nid);
        if (_menu != IntPtr.Zero) DestroyMenu(_menu);
        if (_hIcon != IntPtr.Zero) DestroyIcon(_hIcon);
    }

    private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == WM_TRAYCALLBACK)
        {
            uint ev = (uint)lParam & 0xFFFF;
            if (ev == WM_LBUTTONDBLCLK)
            {
                _onOpen();
            }
            else if (ev == WM_RBUTTONUP || ev == WM_CONTEXTMENU)
            {
                ShowMenu();
            }
            return IntPtr.Zero;
        }
        return DefWindowProc(hWnd, msg, wParam, lParam);
    }

    private void ShowMenu()
    {
        if (_menu != IntPtr.Zero) DestroyMenu(_menu);
        _menu = CreatePopupMenu();
        AppendMenu(_menu, MF_STRING, (UIntPtr)CMD_OPEN, "Open PICXY PAD");
        AppendMenu(_menu, MF_SEPARATOR, UIntPtr.Zero, string.Empty);
        AppendMenu(_menu, MF_STRING, (UIntPtr)CMD_EXIT, "Exit");

        GetCursorPos(out var pt);
        // Required so the menu dismisses correctly when clicking elsewhere.
        SetForegroundWindow(_hwnd);
        int cmd = (int)TrackPopupMenu(
            _menu, TPM_RIGHTBUTTON | TPM_RETURNCMD,
            pt.X, pt.Y, 0, _hwnd, IntPtr.Zero);
        PostMessage(_hwnd, 0x0000 /* WM_NULL */, IntPtr.Zero, IntPtr.Zero);

        if (cmd == CMD_OPEN) _onOpen();
        else if (cmd == CMD_EXIT) _onExit();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        // Wake the loop (it re-checks _disposed after any message).
        if (_hwnd != IntPtr.Zero)
            PostMessage(_hwnd, 0x0000 /* WM_NULL */, IntPtr.Zero, IntPtr.Zero);
    }

    // ===== Win32 surface =====

    private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WNDCLASS
    {
        public WndProcDelegate lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        public string lpszMenuName;
        public string lpszClassName;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATA
    {
        public uint cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szTip;
        public uint dwState;
        public uint dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string szInfo;
        public uint uTimeoutOrVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string szInfoTitle;
        public uint dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG
    {
        public IntPtr hwnd;
        public uint message;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public POINT pt;
    }

    private static readonly IntPtr HWND_MESSAGE = new(-3);
    private static readonly IntPtr IDI_APPLICATION = new(32512);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "RegisterClassExW")]
    private static extern ushort RegisterClassEx(ref WNDCLASS lpwcx);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "CreateWindowExW")]
    private static extern IntPtr CreateWindowEx(
        int dwExStyle, string lpClassName, string lpWindowName, int dwStyle,
        int x, int y, int nWidth, int nHeight,
        IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);

    [DllImport("user32.dll")]
    private static extern IntPtr DefWindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", EntryPoint = "GetMessageW")]
    private static extern bool GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [DllImport("user32.dll", EntryPoint = "DispatchMessageW")]
    private static extern IntPtr DispatchMessage(ref MSG lpMsg);

    [DllImport("user32.dll", EntryPoint = "PostMessageW")]
    private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll", EntryPoint = "CreatePopupMenu")]
    private static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "AppendMenuW")]
    private static extern bool AppendMenu(IntPtr hMenu, uint uFlags, UIntPtr uIDNewItem, string lpNewItem);

    [DllImport("user32.dll", EntryPoint = "TrackPopupMenu")]
    private static extern uint TrackPopupMenu(IntPtr hMenu, uint uFlags, int x, int y, int nReserved, IntPtr hWnd, IntPtr prcRect);

    [DllImport("user32.dll")]
    private static extern bool DestroyMenu(IntPtr hMenu);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "LoadIconW")]
    private static extern IntPtr LoadIcon(IntPtr hInstance, IntPtr lpIconName);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetModuleHandleW")]
    private static extern IntPtr GetModuleHandle(string lpModuleName);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "ExtractIconExW")]
    private static extern uint ExtractIconEx(string lpszFile, int nIconIndex, out IntPtr phiconLarge, out IntPtr phiconSmall, int nIcons);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "Shell_NotifyIconW")]
    private static extern bool Shell_NotifyIcon(uint dwMessage, ref NOTIFYICONDATA lpData);
}
