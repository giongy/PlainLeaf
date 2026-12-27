using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

/// <summary>Real mouse and keyboard input. Every action first checks that the target is a window of this process.</summary>
static class Input
{
    public class Interrupted(string m) : Exception(m);

    static bool Mine(IntPtr h) { GetWindowThreadProcessId(h, out int pid); return pid == Environment.ProcessId; }
    static void Guard() { if (!Mine(GetForegroundWindow())) throw new Interrupted("in primo piano c'è " + Who(GetForegroundWindow())); }
    static string Who(IntPtr h)
    {
        GetWindowThreadProcessId(h, out int pid);
        try { return System.Diagnostics.Process.GetProcessById(pid).ProcessName; } catch (ArgumentException) { return "nessuna finestra"; }
    }

    /// <summary>Waits until a point of the window is really visible, bringing the window back on top.</summary>
    public static async Task Surface(Window w, Point p)
    {
        for (int i = 0; i < 12; i++)
        {
            var s = Screen(w, p.X, p.Y);
            if (Mine(WindowFromPoint(new POINT { x = (int)s.X, y = (int)s.Y }))) return;
            w.Topmost = false;
            w.Topmost = true;
            await UiTests.Idle(250);
        }
    }

    public static uint IdleMs()
    {
        var i = new LastInput { cb = 8 };
        GetLastInputInfo(ref i);
        return (uint)Environment.TickCount - i.time;
    }

    public static Point Screen(FrameworkElement e, double x, double y) => e.PointToScreen(new Point(x, y));

    static void Send(params INPUT[] i) => SendInput(i.Length, i, Marshal.SizeOf<INPUT>());
    static INPUT Mouse(uint flags) => new() { type = 0, mi = new MOUSEINPUT { dwFlags = flags } };
    static INPUT Keyb(ushort vk, ushort scan, uint flags) => new() { type = 1, ki = new KEYBDINPUT { wVk = vk, wScan = scan, dwFlags = flags } };

    public static async Task Move(Point p)
    {
        SetCursorPos((int)p.X, (int)p.Y);
        Send(Mouse(1)); // a zero move, so that Windows notices the new position
        await UiTests.Idle(40);
        StillAt(p);
        var there = WindowFromPoint(new POINT { x = (int)p.X, y = (int)p.Y });
        if (!Mine(there)) throw new Interrupted($"il punto da cliccare ({(int)p.X},{(int)p.Y}) è coperto da {Who(there)}");
    }

    /// <summary>Stops when somebody else is moving the mouse: the click would land elsewhere and look like a bug.</summary>
    static void StillAt(Point p)
    {
        GetCursorPos(out var now);
        if (Math.Abs(now.x - (int)p.X) > 2 || Math.Abs(now.y - (int)p.Y) > 2) throw new Interrupted($"il mouse è stato spostato durante la prova ({(int)p.X},{(int)p.Y} → {now.x},{now.y})");
    }

    /// <summary>Clicks an element; x and y are relative positions (0..1) inside it.</summary>
    public static async Task Click(FrameworkElement e, double x = .5, double y = .5, bool right = false, int times = 1)
    {
        await Move(Screen(e, e.ActualWidth * x, e.ActualHeight * y));
        await Press(right, times);
    }

    public static async Task ClickAt(FrameworkElement e, Point p) { await Move(Screen(e, p.X, p.Y)); await Press(false, 1); }

    public static async Task Press(bool right, int times)
    {
        for (int i = 0; i < times; i++) Send(Mouse(right ? 8u : 2u), Mouse(right ? 16u : 4u));
        await UiTests.Idle(120);
    }

    public static async Task CtrlClickAt(FrameworkElement e, Point p)
    {
        await Move(Screen(e, p.X, p.Y));
        Guard();
        Send(Keyb(0x11, 0, 0));
        try { await UiTests.Idle(40); await Press(false, 1); }
        finally { Send(Keyb(0x11, 0, 2)); }
    }

    public static async Task Drag(FrameworkElement from, FrameworkElement to, double toY = .5)
    {
        Point a = Screen(from, from.ActualWidth / 2, from.ActualHeight / 2), b = Screen(to, to.ActualWidth / 2, to.ActualHeight * toY);
        await Move(a);
        // The drop loop is modal: the moves must come from another thread.
        await Task.Run(async () =>
        {
            Send(Mouse(2));
            try
            {
                Point at = a;
                for (int i = 1; i <= 12; i++)
                {
                    await Task.Delay(25);
                    StillAt(at);
                    at = new Point((int)(a.X + (b.X - a.X) * i / 12), (int)(a.Y + (b.Y - a.Y) * i / 12));
                    SetCursorPos((int)at.X, (int)at.Y);
                    Send(Mouse(1));
                }
                await Task.Delay(80);
                StillAt(at);
            }
            finally { Send(Mouse(4)); } // never leave the button down
        });
        await UiTests.Idle(200);
    }

    public static async Task Key(Key key, ModifierKeys mod = ModifierKeys.None, bool anyWindow = false)
    {
        // Function keys may be global shortcuts of other programs (sleep, shutdown...): never send them.
        if (key is >= System.Windows.Input.Key.F1 and <= System.Windows.Input.Key.F24) throw new Interrupted("tasto funzione vietato nel collaudo: " + key);
        if (!anyWindow) Guard();
        var mods = new List<ushort>();
        if (mod.HasFlag(ModifierKeys.Control)) mods.Add(0x11);
        if (mod.HasFlag(ModifierKeys.Alt)) mods.Add(0x12);
        if (mod.HasFlag(ModifierKeys.Shift)) mods.Add(0x10);
        ushort vk = (ushort)KeyInterop.VirtualKeyFromKey(key);
        uint ext = key is >= System.Windows.Input.Key.PageUp and <= System.Windows.Input.Key.Down or System.Windows.Input.Key.Delete ? 1u : 0;
        Send([.. mods.Select(m => Keyb(m, 0, 0)), Keyb(vk, 0, ext), Keyb(vk, 0, ext | 2), .. Enumerable.Reverse(mods).Select(m => Keyb(m, 0, 2))]);
        await UiTests.Idle(90);
    }

    public static async Task Type(string s)
    {
        foreach (char c in s)
        {
            if (c == '\n') { await Key(System.Windows.Input.Key.Enter); continue; }
            Guard();
            // Press the real key, as a keyboard does: injecting the character directly hides bugs in KeyDown handling.
            short k = VkKeyScan(c);
            int shift = k >> 8;
            if (char.IsAsciiLetter(c) && Keyboard.IsKeyToggled(System.Windows.Input.Key.CapsLock)) shift ^= 1; // left on by who uses this PC
            if (k == -1 || shift > 7) Send(Keyb(0, c, 4), Keyb(0, c, 4 | 2));
            else
            {
                var mods = new[] { (1, 0x10), (2, 0x11), (4, 0x12) }.Where(m => (shift & m.Item1) != 0).Select(m => (ushort)m.Item2).ToArray();
                ushort vk = (ushort)(k & 0xFF);
                Send([.. mods.Select(m => Keyb(m, 0, 0)), Keyb(vk, (ushort)MapVirtualKey(vk, 0), 0), Keyb(vk, (ushort)MapVirtualKey(vk, 0), 2), .. Enumerable.Reverse(mods).Select(m => Keyb(m, 0, 2))]);
            }
            await UiTests.Idle(12);
        }
        await UiTests.Idle(60);
    }

    [StructLayout(LayoutKind.Sequential)] struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr extra; }
    [StructLayout(LayoutKind.Sequential)] struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr extra; }
    [StructLayout(LayoutKind.Explicit)] struct INPUT { [FieldOffset(0)] public int type; [FieldOffset(8)] public MOUSEINPUT mi; [FieldOffset(8)] public KEYBDINPUT ki; }
    [StructLayout(LayoutKind.Sequential)] struct POINT { public int x, y; }
    [StructLayout(LayoutKind.Sequential)] struct LastInput { public uint cb, time; }
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern short VkKeyScan(char c);
    [DllImport("user32")] static extern uint MapVirtualKey(uint code, uint type);
    [DllImport("user32")] static extern uint SendInput(int n, INPUT[] i, int size);
    [DllImport("user32")] static extern bool GetCursorPos(out POINT p);
    [DllImport("user32")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32")] static extern IntPtr WindowFromPoint(POINT p);
    [DllImport("user32")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("user32")] static extern bool GetLastInputInfo(ref LastInput i);
    [DllImport("user32")] public static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string? c, string t);
}
