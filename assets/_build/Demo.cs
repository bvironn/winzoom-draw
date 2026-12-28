// Plays the demo on the real app and captures the real screen. Compiled together with tests\Desktop.cs.
// Screen captures never contain the pointer, so it is painted into each frame where Windows shows it.
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

public static class Demo
{
    const int SW = 1920, SH = 1080, W = 960, H = 540, FrameMs = 66;
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowW(string c, string t);
    [DllImport("user32")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint flags);
    [DllImport("user32")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [StructLayout(LayoutKind.Sequential)] struct INFO { public int size, w, h; public short planes, bits; public int comp, image, px, py, used, important, colors; }
    [DllImport("gdi32")] static extern int StretchDIBits(IntPtr dc, int x, int y, int w, int h, int sx, int sy, int sw, int sh, byte[] bits, ref INFO i, uint usage, uint op);

    static Stream output;
    static int step;
    static readonly System.Collections.Generic.List<int> steps = new();
    static double x = 420, y = 760;

    static void Frame()
    {
        Thread.Sleep(FrameMs);
        float[] z = Desktop.Zoom();
        int[] px = Desktop.Capture(0, 0, SW, SH);
        Pointer(px, (x - z[1]) * z[0], (y - z[2]) * z[0], z[0]);
        var row = new byte[W * H * 3];
        for (int j = 0, o = 0; j < H; j++)
            for (int i = 0; i < W; i++)
                for (int s = 16; s >= 0; s -= 8)
                {
                    int a = j * 2 * SW + i * 2;
                    row[o++] = (byte)(((px[a] >> s & 255) + (px[a + 1] >> s & 255) + (px[a + SW] >> s & 255) + (px[a + SW + 1] >> s & 255)) / 4);
                }
        output.Write(row);
        steps.Add(step);
    }
    // An arrow while Win is up, a cross while it is held.
    static void Pointer(int[] px, double cx, double cy, double zoom)
    {
        void Dot(double dx, double dy, int c)
        {
            int a = (int)(cx + dx), b = (int)(cy + dy);
            if (a >= 0 && a < SW && b >= 0 && b < SH) px[b * SW + a] = c;
        }
        if (step == 0 || step == 4)
        {
            // The usual arrow, 1.6 times its normal size so that it survives the halving.
            double[] ax = { 0, 0, 4, 7, 10, 7, 12 }, ay = { 0, 17, 13, 20, 19, 12, 12 };
            bool Inside(double i, double j)
            {
                bool odd = false;
                for (int a = 0, b = 6; a < 7; b = a++)
                    if (ay[a] > j != ay[b] > j && i < (ax[b] - ax[a]) * (j - ay[a]) / (ay[b] - ay[a]) + ax[a]) odd = !odd;
                return odd;
            }
            for (int j = -3; j < 36; j++) for (int i = -3; i < 24; i++)
            {
                if (Inside(i / 1.6, j / 1.6)) { Dot(i, j, 0x0C0B0B); continue; }
                bool edge = false;
                for (int v = -2; v <= 2; v++) for (int u = -2; u <= 2; u++) edge |= Inside((i + u) / 1.6, (j + v) / 1.6);
                if (edge) Dot(i, j, 0xFFFFFF);
            }
            return;
        }
        int arm = (int)(11 * zoom), core = (int)Math.Max(1, zoom * 0.7);
        foreach (int halo in new[] { core + 2, core })
            for (int i = -arm; i <= arm; i++) for (int j = -halo; j <= halo; j++)
            { Dot(i, j, halo > core ? 0xFFFFFF : 0x0C0B0B); Dot(j, i, halo > core ? 0xFFFFFF : 0x0C0B0B); }
    }
    static void Go(double tx, double ty, int frames)
    {
        double fx = x, fy = y;
        for (int i = 1; i <= frames; i++)
        {
            double t = (double)i / frames; t = t * t * (3 - 2 * t);
            To(fx + (tx - fx) * t, fy + (ty - fy) * t);
            Frame();
        }
    }
    static void To(double nx, double ny) { x = nx; y = ny; Desktop.Move((int)Math.Round(x), (int)Math.Round(y)); }
    static void Hold(int frames) { for (int i = 0; i < frames; i++) Frame(); }

    // scene: 1920x1080 BGRA. Writes 960x540 RGB frames to raw and one step number per line to list.
    public static void Record(string scene, string raw, string list)
    {
        IntPtr h = FindWindowW("WzdTestBackdrop", null);
        SetWindowPos(h, new IntPtr(-1), 0, 0, SW, SH, 0x10);
        Thread.Sleep(300);
        var info = new INFO { size = 40, w = SW, h = -SH, planes = 1, bits = 32 };
        IntPtr dc = GetDC(h);
        StretchDIBits(dc, 0, 0, SW, SH, 0, 0, SW, SH, File.ReadAllBytes(scene), ref info, 0, 0xCC0020);
        ReleaseDC(h, dc);
        using (output = File.Create(raw))
        {
            To(x, y);
            Hold(8);
            Go(1330, 640, 12);
            step = 1; Desktop.Win(true); Hold(10);
            step = 2;
            for (int i = 0; i < 5; i++) { Desktop.Wheel(120); Hold(3); }
            Hold(6);
            step = 3;
            // A loop around the row the zoom has just reached, then a line under its last value.
            double cx = 1330, cy = 0;
            cy = RowY;
            Go(cx + 110, cy, 6);
            Desktop.Button("Left", true);
            for (int i = 1; i <= 22; i++)
            {
                double a = -i * 2 * Math.PI / 21;
                To(cx + (110 + i * 0.4) * Math.Cos(a), cy + (25 + i * 0.15) * Math.Sin(a));
                Frame();
            }
            Desktop.Button("Left", false);
            Hold(3);
            Go(1590, cy + 17, 7);
            Desktop.Button("Left", true);
            Go(1652, cy + 14, 7);
            Desktop.Button("Left", false);
            Hold(14);
            step = 4; Desktop.Win(false); Hold(20);
        }
        File.WriteAllLines(list, steps.ConvertAll(s => s.ToString()));
    }
    // The middle of the "5 notches" row in scene.html, measured by build.ts.
    public static double RowY;
}
