using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;

namespace SimpleNotes;

/// <summary>Hidden window that owns the notification-area icon and the global shortcuts.</summary>
public sealed class Native : IDisposable
{
    public event Action? TrayClick, TrayMenu;
    public event Action<int>? HotKey;

    const int TrayMessage = 0x8001;
    readonly HwndSource _wnd;
    readonly uint _taskbarCreated = RegisterWindowMessage("TaskbarCreated");
    NotifyIconData _icon;

    public Native()
    {
        _wnd = new HwndSource(new HwndSourceParameters("SimpleNotes.Hidden") { WindowStyle = 0, Width = 0, Height = 0 });
        _wnd.AddHook(Hook);
        _icon = new NotifyIconData
        {
            cbSize = Marshal.SizeOf<NotifyIconData>(), hWnd = _wnd.Handle, uID = 1, uFlags = 1 | 2 | 4, uCallbackMessage = TrayMessage,
            hIcon = AppIcon(),
            szTip = "SimpleNotes", szInfo = "", szInfoTitle = ""
        };
    }

    static IntPtr AppIcon()
    {
        IntPtr From(IntPtr module) => LoadImage(module, 32512, 1, GetSystemMetrics(49), GetSystemMetrics(50), 0);
        var icon = From(GetModuleHandle(null));
        // Started as "dotnet SimpleNotes.dll" (VS Code does it): the icon is in the dll, not in dotnet.exe.
        return icon != IntPtr.Zero ? icon : From(LoadLibraryEx(System.IO.Path.Combine(AppContext.BaseDirectory, "SimpleNotes.dll"), IntPtr.Zero, 2));
    }

    /// <summary>Colours of a title bar; Windows 10 ignores them.</summary>
    public static void Caption(IntPtr window, System.Windows.Media.Color back, System.Windows.Media.Color text)
    {
        if (window == IntPtr.Zero) return;
        int b = back.R | back.G << 8 | back.B << 16, t = text.R | text.G << 8 | text.B << 16;
        DwmSetWindowAttribute(window, 35, ref b, 4);
        DwmSetWindowAttribute(window, 36, ref t, 4);
    }

    public void ShowTray() => Shell_NotifyIcon(0, ref _icon);

    public void Focus() => SetForegroundWindow(_wnd.Handle);

    IntPtr Hook(IntPtr hwnd, int msg, IntPtr w, IntPtr l, ref bool handled)
    {
        if (msg == TrayMessage)
        {
            if ((int)l == 0x202) TrayClick?.Invoke();
            else if ((int)l == 0x205) TrayMenu?.Invoke();
        }
        else if (msg == 0x312) HotKey?.Invoke((int)w);
        else if (msg == _taskbarCreated) ShowTray(); // Explorer restarted
        return IntPtr.Zero;
    }

    /// <summary>Registers e.g. "Ctrl+Alt+N". Returns false when invalid or taken by another program.</summary>
    public bool Register(int id, string gesture)
    {
        UnregisterHotKey(_wnd.Handle, id);
        if (gesture == "") return true;
        uint mod = 0x4000; // no auto-repeat
        Key key = Key.None;
        foreach (var part in gesture.Split('+'))
            switch (part)
            {
                case "Alt": mod |= 1; break;
                case "Ctrl": mod |= 2; break;
                case "Shift": mod |= 4; break;
                case "Win": mod |= 8; break;
                default: Enum.TryParse(part, out key); break;
            }
        return key != Key.None && RegisterHotKey(_wnd.Handle, id, mod, (uint)KeyInterop.VirtualKeyFromKey(key));
    }

    public void Dispose()
    {
        Shell_NotifyIcon(2, ref _icon);
        _wnd.Dispose();
    }

    public static void Recycle(string file)
    {
        var op = new FileOp { wFunc = 3, pFrom = file + "\0\0", fFlags = 0x40 | 0x10 | 0x4 | 0x400 };
        SHFileOperation(ref op);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct NotifyIconData
    {
        public int cbSize; public IntPtr hWnd; public int uID, uFlags, uCallbackMessage; public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
        public int dwState, dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
        public int uVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
        public int dwInfoFlags; public Guid guidItem; public IntPtr hBalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct FileOp
    {
        public IntPtr hwnd; public uint wFunc; [MarshalAs(UnmanagedType.LPWStr)] public string pFrom; [MarshalAs(UnmanagedType.LPWStr)] public string? pTo;
        public ushort fFlags; public int fAnyOperationsAborted; public IntPtr hNameMappings; [MarshalAs(UnmanagedType.LPWStr)] public string? lpszProgressTitle;
    }

    [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(IntPtr h, int attribute, ref int value, int size);
    [DllImport("shell32", CharSet = CharSet.Unicode)] static extern bool Shell_NotifyIcon(int msg, ref NotifyIconData data);
    [DllImport("shell32", CharSet = CharSet.Unicode)] static extern int SHFileOperation(ref FileOp op);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessage(string s);
    [DllImport("user32")] static extern bool RegisterHotKey(IntPtr hwnd, int id, uint mod, uint vk);
    [DllImport("user32")] static extern bool UnregisterHotKey(IntPtr hwnd, int id);
    [DllImport("user32")] public static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32")] static extern int GetSystemMetrics(int i);
    [DllImport("user32", EntryPoint = "LoadImageW")] static extern IntPtr LoadImage(IntPtr inst, nint name, uint type, int cx, int cy, uint flags);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern IntPtr LoadLibraryEx(string file, IntPtr reserved, uint flags);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string? name);
}
