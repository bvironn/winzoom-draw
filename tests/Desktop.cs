// What the end-to-end test needs from Windows: injected input, a backdrop window that records what
// reaches it, and ways to look at the screen, the zoom, the pointer, the tray and the Start menu.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

public static class Desktop
{
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] struct MOUSEINPUT { public int dx, dy; public uint data, flags, time; public IntPtr extra; }
    [StructLayout(LayoutKind.Sequential)] struct KEYBDINPUT { public ushort vk, scan; public uint flags, time; public IntPtr extra; }
    [StructLayout(LayoutKind.Explicit)] struct INPUT
    {
        [FieldOffset(0)] public uint type;
        [FieldOffset(8)] public MOUSEINPUT mi;
        [FieldOffset(8)] public KEYBDINPUT ki;
    }
    [StructLayout(LayoutKind.Sequential)] struct CURSORINFO { public int size, flags; public IntPtr cursor; public POINT pos; }
    [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr hwnd; public uint message; public IntPtr w, l; public uint time; public POINT p; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct WNDCLASS
    {
        public uint style; public WndProc proc; public int ce, we; public IntPtr instance, icon, cursor, background;
        public string menu, name;
    }
    [StructLayout(LayoutKind.Sequential)] struct NOTIFYICONIDENTIFIER { public int size; public IntPtr hwnd; public uint id; public Guid guid; }
    [StructLayout(LayoutKind.Sequential)] struct BITMAPINFO { public int size, w, h; public short planes, bits; public int comp, image, px, py, used, important, colors; }

    delegate IntPtr WndProc(IntPtr h, uint m, IntPtr w, IntPtr l);
    delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);

    [DllImport("user32", SetLastError = true)] static extern uint SendInput(uint n, INPUT[] i, int size);
    [StructLayout(LayoutKind.Sequential)] struct LASTINPUT { public int size; public uint time; }
    [DllImport("user32")] static extern bool GetLastInputInfo(ref LASTINPUT i);
    public static int IdleMs()
    {
        var i = new LASTINPUT { size = 8 };
        GetLastInputInfo(ref i);
        return unchecked(Environment.TickCount - (int)i.time);
    }
    [DllImport("user32")] static extern bool GetCursorPos(out POINT p);
    [DllImport("user32")] static extern bool GetCursorInfo(ref CURSORINFO i);
    [DllImport("user32")] static extern IntPtr LoadCursorW(IntPtr i, IntPtr id);
    [DllImport("user32")] static extern short GetAsyncKeyState(int vk);
    [DllImport("user32")] static extern int GetSystemMetrics(int i);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowW(string c, string t);
    [DllImport("user32")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32")] static extern bool PostMessageW(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32")] static extern IntPtr SendMessageW(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessageW(string s);
    [DllImport("user32")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern ushort RegisterClassW(ref WNDCLASS c);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr CreateWindowExW(uint ex, string c, string t, uint s, int x, int y, int w, int h, IntPtr p, IntPtr m, IntPtr i, IntPtr z);
    [DllImport("user32")] static extern IntPtr DefWindowProcW(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32")] static extern int GetMessageW(out MSG m, IntPtr h, uint a, uint b);
    [DllImport("user32")] static extern IntPtr DispatchMessageW(ref MSG m);
    [DllImport("user32")] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
    [DllImport("user32")] static extern IntPtr SetWindowsHookExW(int k, HookProc p, IntPtr m, uint t);
    [DllImport("user32")] static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32")] static extern IntPtr CallNextHookEx(IntPtr h, int c, IntPtr w, IntPtr l);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandleW(string n);
    [DllImport("user32")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("user32")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr c);
    [DllImport("gdi32")] static extern IntPtr CreateSolidBrush(uint c);
    [DllImport("gdi32")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32")] static extern IntPtr CreateDIBSection(IntPtr dc, ref BITMAPINFO i, uint u, out IntPtr bits, IntPtr s, uint o);
    [DllImport("gdi32")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32")] static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32")] static extern bool BitBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, uint op);
    [DllImport("shell32")] static extern int Shell_NotifyIconGetRect(ref NOTIFYICONIDENTIFIER i, out RECT r);
    [DllImport("shell32")] static extern bool Shell_NotifyIconW(uint m, byte[] data);
    [DllImport("magnification")] static extern bool MagInitialize();
    [DllImport("magnification")] static extern bool MagGetFullscreenTransform(out float z, out int x, out int y);
    [DllImport("magnification")] static extern bool MagSetFullscreenTransform(float z, int x, int y);

    public const int BackL = 360, BackT = 140, BackW = 1200, BackH = 800, BackRgb = 0x20A040;
    static int hotkeyVk; // the first of F13 to F24 that no program uses with Win

    static WndProc proc;
    static HookProc keyProc, mouseProc;
    static IntPtr backdrop, keyHook, mouseHook, foregroundBefore;
    static bool hideKeyUps;
    // Real input events seen, and kept from the system, while the test ran.
    public static int RealInput;
    static Timer deadline;
    public static int Wheels, Downs, Ups, Moves, Hotkeys;

    public static void ResetCounts() { Wheels = Downs = Ups = Moves = Hotkeys = 0; }

    // Shows the backdrop and starts keeping real input away. (BlockInput would also block what the app
    // itself injects.) If the test hangs, the deadline cleans up and ends the process.
    public static void Open(int seconds)
    {
        SetThreadDpiAwarenessContext(new IntPtr(-4));
        MagInitialize();
        foregroundBefore = GetForegroundWindow();
        deadline = new Timer(_ => { Clean(); Console.Error.WriteLine("The test took too long."); Environment.Exit(3); }, null, seconds * 1000, -1);
        var ready = new ManualResetEvent(false);
        var t = new Thread(() =>
        {
            SetThreadDpiAwarenessContext(new IntPtr(-4));
            proc = OnMessage;
            uint bgr = (uint)((BackRgb & 0xFF) << 16 | BackRgb & 0xFF00 | BackRgb >> 16);
            var c = new WNDCLASS { proc = proc, name = "WzdTestBackdrop", instance = GetModuleHandleW(null), background = CreateSolidBrush(bgr), cursor = LoadCursorW(IntPtr.Zero, new IntPtr(32512)) };
            RegisterClassW(ref c);
            // TOPMOST, TOOLWINDOW, NOACTIVATE; POPUP, VISIBLE
            backdrop = CreateWindowExW(0x08000088, c.name, "", 0x90000000, BackL, BackT, BackW, BackH, IntPtr.Zero, IntPtr.Zero, c.instance, IntPtr.Zero);
            for (hotkeyVk = 0x7C; hotkeyVk < 0x87 && !HotkeyOk; hotkeyVk++) if (HotkeyOk = RegisterHotKey(backdrop, 1, 8, (uint)hotkeyVk)) break;
            InstallHooks();
            ready.Set();
            while (GetMessageW(out MSG m, IntPtr.Zero, 0, 0) > 0) DispatchMessageW(ref m);
        });
        t.IsBackground = true;
        t.Start();
        ready.WaitOne();
    }

    public static bool HotkeyOk;

    static IntPtr OnMessage(IntPtr h, uint m, IntPtr w, IntPtr l)
    {
        switch (m)
        {
            case 0x200: Moves++; break;
            case 0x20A: case 0x20E: Wheels++; break;
            case 0x201: case 0x203: case 0x204: case 0x206: case 0x207: case 0x20B: Downs++; break;
            case 0x202: case 0x205: case 0x208: case 0x20C: Ups++; break;
            case 0x312: Hotkeys++; break;
            case 0x21: return new IntPtr(3); // don't activate on click
            case 0x8001: UnhookWindowsHookEx(keyHook); UnhookWindowsHookEx(mouseHook); InstallHooks(); return IntPtr.Zero;
        }
        return DefWindowProcW(h, m, w, l);
    }

    // The hook installed last runs first, so this also decides what the app gets to see.
    static void InstallHooks()
    {
        keyProc = (code, w, l) =>
        {
            int vk = Marshal.ReadInt32(l), flags = Marshal.ReadInt32(l, 8);
            if (code == 0 && (flags & 16) == 0) { RealInput++; return new IntPtr(1); }
            if (code == 0 && hideKeyUps && (vk == 0x5B || vk == 0x5C) && (flags & 128) != 0) return IntPtr.Zero;
            return CallNextHookEx(IntPtr.Zero, code, w, l);
        };
        mouseProc = (code, w, l) =>
        {
            if (code == 0 && (Marshal.ReadInt32(l, 12) & 1) == 0) { RealInput++; return new IntPtr(1); }
            return CallNextHookEx(IntPtr.Zero, code, w, l);
        };
        keyHook = SetWindowsHookExW(13, keyProc, GetModuleHandleW(null), 0);
        mouseHook = SetWindowsHookExW(14, mouseProc, GetModuleHandleW(null), 0);
    }

    // Hides Win key-ups from the app, which is what a missed key-up looks like to it.
    public static void HideKeyUps(bool on)
    {
        hideKeyUps = on;
        SendMessageW(backdrop, 0x8001, IntPtr.Zero, IntPtr.Zero);
    }

    static void Clean()
    {
        foreach (int vk in new[] { 0x5B, 0x5C, 0x1B, 0x10, hotkeyVk }) if (GetAsyncKeyState(vk) < 0) Key(vk, false);
        if (GetAsyncKeyState(1) < 0) Button("Left", false);
        if (GetAsyncKeyState(2) < 0) Button("Right", false);
        MagSetFullscreenTransform(1, 0, 0);
    }

    public static void Close()
    {
        Clean();
        PostMessageW(backdrop, 0x10, IntPtr.Zero, IntPtr.Zero);
        SetForegroundWindow(foregroundBefore);
        deadline.Dispose();
    }

    // --- Input ---

    static void Send(INPUT i)
    {
        if (SendInput(1, new[] { i }, Marshal.SizeOf<INPUT>()) != 1) throw new Exception("SendInput failed: " + Marshal.GetLastWin32Error());
    }
    public static void Key(int vk, bool down)
    {
        // The keys used here don't need more than the extended flag Win keys carry.
        uint flags = (down ? 0u : 2u) | (vk == 0x5B || vk == 0x5C ? 1u : 0u);
        Send(new INPUT { type = 1, ki = new KEYBDINPUT { vk = (ushort)vk, flags = flags } });
    }
    public static void Win(bool down) { Key(0x5B, down); }
    public static void Hotkey() { Key(hotkeyVk, true); Key(hotkeyVk, false); }
    static void Mouse(uint flags, int data, int x = 0, int y = 0)
    {
        Send(new INPUT { type = 0, mi = new MOUSEINPUT { dx = x, dy = y, data = unchecked((uint)data), flags = flags } });
    }
    public static void Wheel(int delta) { Mouse(0x800, delta); }
    public static void Button(string which, bool down)
    {
        uint f = which == "Left" ? 2u : which == "Right" ? 8u : 0x20u;
        Mouse(down ? f : f * 2, 0);
    }
    // Moves the pointer to a desktop pixel and reports where Windows put it.
    public static POINT Move(int x, int y)
    {
        int w = GetSystemMetrics(0), h = GetSystemMetrics(1);
        Mouse(0x8001, 0, (x * 65536 + w - 1) / w, (y * 65536 + h - 1) / h);
        return Pointer();
    }
    public static POINT Pointer() { GetCursorPos(out POINT p); return p; }
    // Average milliseconds per injected move.
    public static double MoveCost(int count)
    {
        var s = Stopwatch.StartNew();
        for (int i = 0; i < count; i++) Move(800 + i % 200, 500 + i % 100);
        return s.Elapsed.TotalMilliseconds / count;
    }

    // --- Observation ---

    public static float[] Zoom() { MagGetFullscreenTransform(out float z, out int x, out int y); return new[] { z, x, y }; }
    public static bool IsCross()
    {
        var i = new CURSORINFO { size = Marshal.SizeOf<CURSORINFO>() };
        GetCursorInfo(ref i);
        return i.cursor == LoadCursorW(IntPtr.Zero, new IntPtr(32515));
    }
    public static bool LayerVisible() { return IsWindowVisible(FindWindowW("WinZoomDraw.Layer", null)); }
    public static IntPtr App() { return FindWindowW("WinZoomDraw", null); }
    public static void Tell(uint message, long w, long l) { PostMessageW(App(), message, new IntPtr(w), new IntPtr(l)); }
    public static bool IsWinDown() { return GetAsyncKeyState(0x5B) < 0 || GetAsyncKeyState(0x5C) < 0; }

    // Screen pixels as 0xRRGGBB, row by row, in desktop coordinates.
    public static int[] Capture(int x, int y, int w, int h)
    {
        IntPtr screen = GetDC(IntPtr.Zero), dc = CreateCompatibleDC(screen);
        var info = new BITMAPINFO { size = 40, w = w, h = -h, planes = 1, bits = 32 };
        IntPtr bmp = CreateDIBSection(dc, ref info, 0, out IntPtr bits, IntPtr.Zero, 0), old = SelectObject(dc, bmp);
        BitBlt(dc, 0, 0, w, h, screen, x, y, 0x40CC0020); // SRCCOPY | CAPTUREBLT
        var px = new int[w * h];
        Marshal.Copy(bits, px, 0, px.Length);
        SelectObject(dc, old); DeleteObject(bmp); DeleteDC(dc); ReleaseDC(IntPtr.Zero, screen);
        for (int i = 0; i < px.Length; i++) px[i] &= 0xFFFFFF;
        return px;
    }

    // Pixels of the backdrop that show anything but the backdrop.
    public static int Marks()
    {
        int n = 0;
        foreach (int p in Capture(BackL, BackT, BackW, BackH)) if (!Near(p, BackRgb)) n++;
        return n;
    }
    // The empty layer is black at 1/255 opacity, which may move a channel by one.
    static bool Near(int a, int b)
    {
        for (int s = 0; s < 24; s += 8) if (Math.Abs((a >> s & 255) - (b >> s & 255)) > 1) return false;
        return true;
    }

    // Compares the screen with the exact stroke expected through these pointer positions, given in desktop pixels.
    // The capture shows the zoomed screen, so each screen pixel is traced back to the desktop pixel it shows.
    // Pixels well inside the stroke must be the ink colour, pixels clear of it the backdrop.
    // Returns the number of wrong pixels.
    public static int WrongInk(POINT[] path)
    {
        float[] zoom = Zoom();
        double z = zoom[0];
        int l = int.MaxValue, t = l, r = 0, b = 0;
        foreach (var p in path) { l = Math.Min(l, p.X); t = Math.Min(t, p.Y); r = Math.Max(r, p.X); b = Math.Max(b, p.Y); }
        int sl = (int)((l - 12 - zoom[1]) * z), st = (int)((t - 12 - zoom[2]) * z);
        int w = (int)((r - l + 24) * z), h = (int)((b - t + 24) * z), wrong = 0;
        var px = Capture(sl, st, w, h);
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                int c = px[j * w + i];
                bool ok = false;
                foreach (int y in Overlapped(st + j, zoom[2], z))
                    foreach (int x in Overlapped(sl + i, zoom[1], z))
                    {
                        double d = double.MaxValue;
                        for (int k = 1; k < path.Length; k++) d = Math.Min(d, Distance(x, y, path[k - 1], path[k]));
                        ok |= d <= 1.0 ? c == 0xFF3B30 : d < 2.0 || Near(c, BackRgb);
                    }
                if (!ok) wrong++;
            }
        return wrong;
    }
    // The desktop pixels that a screen pixel overlaps along one axis: one at whole zooms, up to two otherwise.
    // Windows shows one of them, unblended, but does not document which.
    static int[] Overlapped(int screen, double offset, double z)
    {
        int first = (int)Math.Floor(offset + screen / z + 1e-4), last = (int)Math.Floor(offset + (screen + 1) / z - 1e-4);
        return first == last ? new[] { first } : new[] { first, last };
    }
    static double Distance(double x, double y, POINT a, POINT b)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y, n = dx * dx + dy * dy;
        double t = n == 0 ? 0 : Math.Clamp(((x - a.X) * dx + (y - a.Y) * dy) / n, 0, 1);
        return Math.Sqrt(Math.Pow(x - a.X - t * dx, 2) + Math.Pow(y - a.Y - t * dy, 2));
    }

    public static string ForegroundProcess()
    {
        GetWindowThreadProcessId(GetForegroundWindow(), out uint pid);
        try { return Process.GetProcessById((int)pid).ProcessName; } catch { return ""; }
    }
    public static bool StartIsOpen()
    {
        string p = ForegroundProcess();
        return p == "StartMenuExperienceHost" || p == "SearchHost";
    }

    // The state a failed check is printed with.
    public static string Describe() { return "foreground " + ForegroundProcess() + ", zoom " + string.Join(" ", Zoom()) + ", pointer " + Pointer().X + "," + Pointer().Y; }

    // --- Tray ---

    public static bool HasTrayIcon()
    {
        var i = new NOTIFYICONIDENTIFIER { size = Marshal.SizeOf<NOTIFYICONIDENTIFIER>(), hwnd = App(), id = 1 };
        return Shell_NotifyIconGetRect(ref i, out _) == 0;
    }
    // Takes the app's icon away behind its back, as an Explorer restart does.
    public static void LoseTrayIcon()
    {
        var d = new byte[976];
        BitConverter.GetBytes(976).CopyTo(d, 0);
        BitConverter.GetBytes(App().ToInt64()).CopyTo(d, 8);
        BitConverter.GetBytes(1).CopyTo(d, 16);
        Shell_NotifyIconW(2, d);
    }
    public static void AnnounceTaskbar() { Tell(RegisterWindowMessageW("TaskbarCreated"), 0, 0); }
}
