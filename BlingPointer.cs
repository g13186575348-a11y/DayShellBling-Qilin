// DayShell Bling Pointer overlay — fully self-drawn vector shapes, no copied assets.
// Rounded iridescent arrow + starlight trail + click burst. WPF transparent
// click-through topmost window, GPU composition, vsync frame stats.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace DayShell.BlingPointer
{
    class Particle
    {
        public double X, Y, VX, VY, Life, MaxLife, Size, Hue, Spin, Rot;
        public bool Burst;
    }
    class Ring { public double X, Y, T; }

    class Overlay : Window
    {
        [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] static extern bool SetSystemCursor(IntPtr cur, uint id);
        [DllImport("user32.dll")] static extern IntPtr CreateCursor(IntPtr inst, int hx, int hy, int w, int h, byte[] andPlane, byte[] xorPlane);
        [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint a, uint b, IntPtr c, uint d);
        struct POINT { public int X, Y; }

        const int GWL_EXSTYLE = -20;
        const int WS_EX_TRANSPARENT = 0x20, WS_EX_LAYERED = 0x80000, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;

        readonly List<Particle> parts = new List<Particle>();
        readonly List<Ring> rings = new List<Ring>();
        readonly Random rnd = new Random(20261217);
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly List<double> frameMs = new List<double>();
        double lastT, lastSpawnX = -999, lastSpawnY = -999, px, py, prevPx, prevPy, hueBase;
        bool mouseDown, hideSystem, cursorHidden;
        public double DemoSeconds;      // >0: virtual pointer, scripted bursts
        public string StatsPath;
        public string ShotsDir;
        public double BaseHue; public double HueSpeed = 55; public bool Mono;
        double[] shotAt = { 3.0, 4.68, 7.18 };
        int shotIdx; bool skipSample;
        double[] burstAt = { 4.5, 7.0, 9.5 };
        int burstIdx;
        int frames;

        public Overlay(bool hide)
        {
            hideSystem = hide;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            Left = SystemParameters.VirtualScreenLeft;
            Top = SystemParameters.VirtualScreenTop;
            Width = SystemParameters.VirtualScreenWidth;
            Height = SystemParameters.VirtualScreenHeight;
            px = Width / 2; py = Height / 2; prevPx = px; prevPy = py;
            SourceInitialized += (s, e) =>
            {
                var hwnd = new WindowInteropHelper(this).Handle;
                int ex = GetWindowLong(hwnd, GWL_EXSTYLE);
                SetWindowLong(hwnd, GWL_EXSTYLE, ex | WS_EX_TRANSPARENT | WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
                if (hideSystem && DemoSeconds <= 0) HideSystemCursor();
            };
            CompositionTarget.Rendering += OnFrame;
            Closed += (s, e) => { RestoreCursor(); WriteStats(); };
        }

        void HideSystemCursor()
        {
            byte[] and = new byte[128]; for (int i = 0; i < and.Length; i++) and[i] = 0xFF;
            byte[] xor = new byte[128];
            uint[] ids = { 32512, 32513, 32514, 32515, 32649, 32650, 32651, 32644, 32645, 32646, 32648, 32643, 32642, 32640, 32641 };
            foreach (uint id in ids)
            {
                IntPtr c = CreateCursor(IntPtr.Zero, 0, 0, 32, 32, and, xor);
                if (c != IntPtr.Zero) SetSystemCursor(c, id);
            }
            cursorHidden = true;
        }
        void RestoreCursor()
        {
            if (cursorHidden) { SystemParametersInfo(0x0057, 0, IntPtr.Zero, 0); cursorHidden = false; }
        }

        static Color Hsv(double h, double s, double v, byte a)
        {
            h = ((h % 360) + 360) % 360;
            double c = v * s, x = c * (1 - Math.Abs((h / 60) % 2 - 1)), m = v - c;
            double r = 0, g = 0, b = 0;
            if (h < 60) { r = c; g = x; } else if (h < 120) { r = x; g = c; }
            else if (h < 180) { g = c; b = x; } else if (h < 240) { g = x; b = c; }
            else if (h < 300) { r = x; b = c; } else { r = c; b = x; }
            return Color.FromArgb(a, (byte)((r + m) * 255), (byte)((g + m) * 255), (byte)((b + m) * 255));
        }

        void SpawnTrail(double x, double y, double vx, double vy)
        {
            parts.Add(new Particle {
                X = x + 6 + (rnd.NextDouble() - .5) * 5, Y = y + 9 + (rnd.NextDouble() - .5) * 5,
                VX = -vx * 0.12 + (rnd.NextDouble() - .5) * 26, VY = -vy * 0.12 + 18 + rnd.NextDouble() * 30,
                Life = 0, MaxLife = 0.75 + rnd.NextDouble() * 0.65,
                Size = 2.2 + rnd.NextDouble() * 3.8, Hue = hueBase + rnd.NextDouble() * 90,
                Spin = (rnd.NextDouble() - .5) * 5, Rot = rnd.NextDouble() * Math.PI, Burst = false });
        }
        void Burst(double x, double y)
        {
            rings.Add(new Ring { X = x, Y = y, T = 0 });
            for (int i = 0; i < 34; i++)
            {
                double ang = i / 34.0 * Math.PI * 2 + rnd.NextDouble() * .25;
                double sp = 70 + rnd.NextDouble() * 180;
                parts.Add(new Particle {
                    X = x, Y = y, VX = Math.Cos(ang) * sp, VY = Math.Sin(ang) * sp - 40,
                    Life = 0, MaxLife = 0.55 + rnd.NextDouble() * 0.55,
                    Size = 1.8 + rnd.NextDouble() * 3.8, Hue = hueBase + i * 11,
                    Spin = (rnd.NextDouble() - .5) * 9, Rot = rnd.NextDouble() * Math.PI, Burst = true });
            }
        }

        void OnFrame(object sender, EventArgs e)
        {
            double t = clock.Elapsed.TotalSeconds;
            double dt = Math.Min(0.05, t - lastT);
            if (lastT > 0 && t > 0.5 && !skipSample) frameMs.Add((t - lastT) * 1000);
            skipSample = false;
            lastT = t; frames++;
            hueBase = (BaseHue + t * HueSpeed) % 360;

            prevPx = px; prevPy = py;
            if (DemoSeconds > 0)
            {
                // Virtual pointer: wide Lissajous sweep, pauses implied by easing bursts.
                double u = t;
                px = Width * (0.5 + 0.30 * Math.Sin(u * 0.85));
                py = Height * (0.48 + 0.26 * Math.Sin(u * 1.35 + 1.1));
                if (burstIdx < burstAt.Length && t >= burstAt[burstIdx]) { Burst(px, py); burstIdx++; }
                if (!string.IsNullOrEmpty(ShotsDir) && shotIdx < shotAt.Length && t >= shotAt[shotIdx]) { Capture(shotIdx + 1); shotIdx++; skipSample = true; }
                if (t >= DemoSeconds) { Close(); return; }
            }
            else
            {
                POINT p; GetCursorPos(out p);
                var src = PresentationSource.FromVisual(this);
                double sx = 1, sy = 1;
                if (src != null && src.CompositionTarget != null)
                { sx = src.CompositionTarget.TransformFromDevice.M11; sy = src.CompositionTarget.TransformFromDevice.M22; }
                px = (p.X - SystemParameters.VirtualScreenLeft) * sx;
                py = (p.Y - SystemParameters.VirtualScreenTop) * sy;
                bool down = (GetAsyncKeyState(0x01) & 0x8000) != 0;
                if (down && !mouseDown) Burst(px, py);
                mouseDown = down;
                // color hotkeys: 1 rainbow 2 cyan 3 violet 4 pink 5 amber 6 green 7 mono, [ ] hue shift
                if ((GetAsyncKeyState(0x31) & 0x8000) != 0) { Mono=false; HueSpeed=55; }
                if ((GetAsyncKeyState(0x32) & 0x8000) != 0) { Mono=false; HueSpeed=0; BaseHue=190; }
                if ((GetAsyncKeyState(0x33) & 0x8000) != 0) { Mono=false; HueSpeed=0; BaseHue=265; }
                if ((GetAsyncKeyState(0x34) & 0x8000) != 0) { Mono=false; HueSpeed=0; BaseHue=330; }
                if ((GetAsyncKeyState(0x35) & 0x8000) != 0) { Mono=false; HueSpeed=0; BaseHue=38; }
                if ((GetAsyncKeyState(0x36) & 0x8000) != 0) { Mono=false; HueSpeed=0; BaseHue=140; }
                if ((GetAsyncKeyState(0x37) & 0x8000) != 0) { Mono=true; HueSpeed=0; }
                if ((GetAsyncKeyState(0xDB) & 0x8000) != 0) { Mono=false; BaseHue=(BaseHue-2+360)%360; }
                if ((GetAsyncKeyState(0xDD) & 0x8000) != 0) { Mono=false; BaseHue=(BaseHue+2)%360; }
                if ((GetAsyncKeyState(0x11) & 0x8000) != 0 && (GetAsyncKeyState(0x12) & 0x8000) != 0 &&
                    (GetAsyncKeyState(0x10) & 0x8000) != 0 && (GetAsyncKeyState(0x51) & 0x8000) != 0) { Close(); return; }
            }

            double vx = dt > 0 ? (px - prevPx) / dt : 0, vy = dt > 0 ? (py - prevPy) / dt : 0;
            double dist = Math.Sqrt((px - lastSpawnX) * (px - lastSpawnX) + (py - lastSpawnY) * (py - lastSpawnY));
            int n = (int)Math.Min(9, dist / 5);
            for (int i = 0; i < n; i++)
            {
                double f = n == 0 ? 0 : (double)i / n;
                SpawnTrail(lastSpawnX + (px - lastSpawnX) * f, lastSpawnY + (py - lastSpawnY) * f, vx, vy);
            }
            if (dist > 6) { lastSpawnX = px; lastSpawnY = py; }
            if (frames % 6 == 0) SpawnTrail(px, py, 0, 0); // idle sparkle

            for (int i = parts.Count - 1; i >= 0; i--)
            {
                var q = parts[i]; q.Life += dt;
                if (q.Life >= q.MaxLife) { parts.RemoveAt(i); continue; }
                q.X += q.VX * dt; q.Y += q.VY * dt;
                q.VY += (q.Burst ? 260 : 55) * dt;
                q.VX *= 1 - 1.7 * dt; q.VY *= 1 - 0.7 * dt;
                q.Rot += q.Spin * dt;
            }
            for (int i = rings.Count - 1; i >= 0; i--) { rings[i].T += dt; if (rings[i].T > 0.55) rings.RemoveAt(i); }
            InvalidateVisual();
        }

        static StreamGeometry Sparkle(double cx, double cy, double r, double rot)
        {
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                for (int i = 0; i < 8; i++)
                {
                    double ang = rot + i * Math.PI / 4;
                    double rad = (i % 2 == 0) ? r : r * 0.22;
                    var pt = new Point(cx + Math.Cos(ang) * rad, cy + Math.Sin(ang) * rad);
                    if (i == 0) ctx.BeginFigure(pt, true, true);
                    else
                    {
                        double pang = rot + (i - 0.5) * Math.PI / 4;
                        var ctrl = new Point(cx + Math.Cos(pang) * r * 0.30, cy + Math.Sin(pang) * r * 0.30);
                        ctx.QuadraticBezierTo(ctrl, pt, true, false);
                    }
                }
            }
            g.Freeze(); return g;
        }

        static StreamGeometry ArrowGeo(double x, double y, double s)
        {
            // Rounded arrow, tip at (x,y). Self-drawn bezier outline.
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(new Point(x + 1.5 * s, y + 0.5 * s), true, true);
                ctx.QuadraticBezierTo(new Point(x + 2.5 * s, y + 13 * s), new Point(x + 6.5 * s, y + 21.5 * s), true, false);
                ctx.QuadraticBezierTo(new Point(x + 8.6 * s, y + 25.5 * s), new Point(x + 12.5 * s, y + 23.6 * s), true, false);
                ctx.QuadraticBezierTo(new Point(x + 15.2 * s, y + 22.2 * s), new Point(x + 16.6 * s, y + 19.4 * s), true, false);
                ctx.LineTo(new Point(x + 19.6 * s, y + 27.5 * s), true, false);
                ctx.QuadraticBezierTo(new Point(x + 20.8 * s, y + 30.6 * s), new Point(x + 24.4 * s, y + 29.2 * s), true, false);
                ctx.QuadraticBezierTo(new Point(x + 27.6 * s, y + 28.0 * s), new Point(x + 26.2 * s, y + 24.6 * s), true, false);
                ctx.LineTo(new Point(x + 23.2 * s, y + 16.9 * s), true, false);
                ctx.QuadraticBezierTo(new Point(x + 27.5 * s, y + 17.6 * s), new Point(x + 30.5 * s, y + 15.4 * s), true, false);
                ctx.QuadraticBezierTo(new Point(x + 33.5 * s, y + 13.2 * s), new Point(x + 30.8 * s, y + 10.2 * s), true, false);
                ctx.QuadraticBezierTo(new Point(x + 22 * s, y + 3.2 * s), new Point(x + 6 * s, y - 1.6 * s), true, false);
                ctx.QuadraticBezierTo(new Point(x + 2.8 * s, y - 2.4 * s), new Point(x + 1.5 * s, y + 0.5 * s), true, false);
            }
            g.Freeze(); return g;
        }

        protected override void OnRender(DrawingContext dc)
        {
            double t = clock.Elapsed.TotalSeconds;
            // trail + burst stars
            foreach (var q in parts)
            {
                double f = 1 - q.Life / q.MaxLife;
                double tw = 0.72 + 0.28 * Math.Sin(t * 14 + q.Rot * 7);
                byte a = (byte)(255 * Math.Pow(f, 0.75) * tw);
                var geo = Sparkle(q.X, q.Y, q.Size * (0.45 + 0.55 * f), q.Rot);
                dc.DrawGeometry(new SolidColorBrush(Hsv(q.Hue, 0.85, 0.98, a)), null, geo);
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(a, 255, 255, 255)), null,
                    new Point(q.X, q.Y), q.Size * 0.16 * f + 0.6, q.Size * 0.16 * f + 0.6);
            }
            // burst rings (iridescent double ring)
            foreach (var r in rings)
            {
                double f = r.T / 0.55, rad = 4 + 42 * (1 - Math.Pow(1 - f, 3));
                byte a = (byte)(220 * (1 - f));
                dc.DrawEllipse(null, new Pen(new SolidColorBrush(Hsv(hueBase + 40, 0.6, 1, a)), 1.6 * (1 - f) + 0.4),
                    new Point(r.X, r.Y), rad, rad);
                dc.DrawEllipse(null, new Pen(new SolidColorBrush(Hsv(hueBase + 190, 0.6, 1, (byte)(a * 0.7))), 1.0),
                    new Point(r.X, r.Y), rad * 0.72, rad * 0.72);
            }
            // arrow glow (layered strokes, no bitmap)
            var arrow = ArrowGeo(px, py, 0.60); // ~19x20px body, Codex CUA cursor bbox form
            for (int i = 3; i >= 1; i--)
                dc.DrawGeometry(null, new Pen(new SolidColorBrush(Hsv(hueBase + i * 45, 0.75, 1, (byte)(46 - i * 9))), 2.5 + i * 2.2), arrow);
            // iridescent fill: rotating diagonal gradient
            double ang = t * 0.9;
            var grad = new LinearGradientBrush();
            grad.StartPoint = new Point(0.5 - Math.Cos(ang) * 0.7, 0.5 - Math.Sin(ang) * 0.7);
            grad.EndPoint = new Point(0.5 + Math.Cos(ang) * 0.7, 0.5 + Math.Sin(ang) * 0.7);
            grad.GradientStops.Add(new GradientStop(Hsv(hueBase, 0.88, 1, 250), 0));
            grad.GradientStops.Add(new GradientStop(Hsv(hueBase + 90, 0.80, 1, 250), 0.38));
            grad.GradientStops.Add(new GradientStop(Color.FromArgb(250, 255, 244, 255), 0.55));
            grad.GradientStops.Add(new GradientStop(Hsv(hueBase + 210, 0.88, 1, 250), 0.78));
            grad.GradientStops.Add(new GradientStop(Hsv(hueBase + 300, 0.88, 1, 250), 1));
            if (Mono) { grad.GradientStops.Clear(); grad.GradientStops.Add(new GradientStop(Color.FromArgb(250,30,30,34),0)); grad.GradientStops.Add(new GradientStop(Color.FromArgb(250,0,0,0),1)); }
            dc.DrawGeometry(grad, new Pen(new SolidColorBrush(Hsv(hueBase + 270, 0.85, 0.5, 255)), 1.7), arrow);
            dc.DrawGeometry(null, new Pen(Brushes.White, 0.7), arrow);
            // glossy highlight + tip sparkle
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(150, 255, 255, 255)), null,
                new Point(px + 5, py + 4.5), 2.6, 1.5);
            double pulse = 3.2 + 1.1 * Math.Sin(t * 6);
            dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(235, 255, 255, 255)), null,
                Sparkle(px + 2, py + 1, pulse, t * 1.6));
            dc.DrawGeometry(new SolidColorBrush(Hsv(hueBase + 160, 0.5, 1, 220)), null,
                Sparkle(px + 17, py + 14, 2.8 + 0.9 * Math.Sin(t * 7 + 2), -t * 2.1));
        }

        void Capture(int idx)
        {
            try
            {
                Directory.CreateDirectory(ShotsDir);
                var b = System.Windows.Forms.Screen.PrimaryScreen.Bounds;
                using (var bmp = new System.Drawing.Bitmap(b.Width, b.Height))
                using (var g = System.Drawing.Graphics.FromImage(bmp))
                {
                    g.CopyFromScreen(b.X, b.Y, 0, 0, b.Size);
                    bmp.Save(Path.Combine(ShotsDir, "bling-shot" + idx + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                }
            }
            catch { }
        }
        void WriteStats()
        {
            if (string.IsNullOrEmpty(StatsPath)) return;
            frameMs.Sort();
            Func<double, double> pct = q => frameMs.Count == 0 ? 0 : frameMs[Math.Min(frameMs.Count - 1, (int)(q * frameMs.Count))];
            double sum = 0; foreach (var v in frameMs) sum += v;
            double avg = frameMs.Count == 0 ? 0 : sum / frameMs.Count;
            string js = string.Format(CultureInfo.InvariantCulture,
                "{{\"ok\":true,\"frames\":{0},\"sampled\":{1},\"avg_frame_ms\":{2:F2},\"fps\":{3:F1},\"p50_ms\":{4:F2},\"p95_ms\":{5:F2},\"p99_ms\":{6:F2},\"max_ms\":{7:F2},\"screen\":\"{8}x{9}\",\"demo_seconds\":{10}}}",
                frames, frameMs.Count, avg, avg > 0 ? 1000 / avg : 0, pct(0.50), pct(0.95), pct(0.99),
                frameMs.Count == 0 ? 0 : frameMs[frameMs.Count - 1],
                (int)Width, (int)Height, DemoSeconds);
            try { File.WriteAllText(StatsPath, js); } catch { }
            Console.WriteLine(js);
        }
    }

    static class Program
    {
        [DllImport("kernel32.dll")] static extern bool AttachConsole(int pid);
        [DllImport("kernel32.dll")] static extern bool AllocConsole();
        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length > 0 && !AttachConsole(-1)) AllocConsole();
            double demo = 0; bool hide = false; string stats = null, shots = null, color = "rainbow"; double hueSpeed = -1;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--help" || args[i] == "-h")
                {
                    Console.WriteLine("DayShell Bling Pointer (self-drawn overlay)");
                    Console.WriteLine("  (no args)        follow real cursor; click = burst; Ctrl+Alt+Shift+Q = quit");
                    Console.WriteLine("  --demo <sec>     virtual pointer sweep + scripted bursts, then exit");
                    Console.WriteLine("  --hide-system    blank the system cursor while running (restored on exit)");
                    Console.WriteLine("  --stats <path>   write frame stats JSON on exit");
                    Console.WriteLine("  --shots <dir>    demo: self-capture 3 PNGs (trail/burst/burst)");
                    Console.WriteLine("  --color <name>   rainbow|cyan|violet|pink|amber|green|mono|#RRGGBB (default rainbow)");
                    Console.WriteLine("  --hue-speed <n>  hue rotation deg/sec (rainbow default 55, solid default 0)");
                    Console.WriteLine("  keys 1-7 switch color live, [ ] shift hue");
                    Console.WriteLine("  --json           print status JSON and exit");
                    return 0;
                }
                if (args[i] == "--json")
                {
                    Console.WriteLine("{\"ok\":true,\"app\":\"DayShellBlingPointer\",\"version\":\"0.2.0-small-color\",\"assets\":\"self-drawn-vector\",\"body_px\":\"19x20\",\"colors\":[\"rainbow\",\"cyan\",\"violet\",\"pink\",\"amber\",\"green\",\"mono\",\"#RRGGBB\"]}");
                    return 0;
                }
                if (args[i] == "--demo" && i + 1 < args.Length) demo = double.Parse(args[++i], CultureInfo.InvariantCulture);
                else if (args[i] == "--hide-system") hide = true;
                else if (args[i] == "--stats" && i + 1 < args.Length) stats = args[++i];
                else if (args[i] == "--shots" && i + 1 < args.Length) shots = args[++i];
                else if (args[i] == "--color" && i + 1 < args.Length) color = args[++i].ToLowerInvariant();
                else if (args[i] == "--hue-speed" && i + 1 < args.Length) hueSpeed = double.Parse(args[++i], CultureInfo.InvariantCulture);
            }
            var app = new Application();
            var win = new Overlay(hide) { DemoSeconds = demo, StatsPath = stats, ShotsDir = shots };
            // color presets (adjustable): solid = fixed base hue, rainbow = rotating
            if (color == "cyan") { win.BaseHue = 190; win.HueSpeed = 0; }
            else if (color == "violet") { win.BaseHue = 265; win.HueSpeed = 0; }
            else if (color == "pink") { win.BaseHue = 330; win.HueSpeed = 0; }
            else if (color == "amber") { win.BaseHue = 38; win.HueSpeed = 0; }
            else if (color == "green") { win.BaseHue = 140; win.HueSpeed = 0; }
            else if (color == "mono") { win.Mono = true; win.HueSpeed = 0; }
            else if (color.StartsWith("#") && color.Length == 7)
            {
                int r = Convert.ToInt32(color.Substring(1,2),16), g = Convert.ToInt32(color.Substring(3,2),16), b = Convert.ToInt32(color.Substring(5,2),16);
                double mx = Math.Max(r, Math.Max(g,b)), mn = Math.Min(r, Math.Min(g,b)), d = mx - mn, h = 0;
                if (d > 0) { if (mx == r) h = 60 * (((g-b)/d) % 6); else if (mx == g) h = 60 * ((b-r)/d + 2); else h = 60 * ((r-g)/d + 4); }
                win.BaseHue = (h + 360) % 360; win.HueSpeed = 0;
            }
            if (hueSpeed >= 0) win.HueSpeed = hueSpeed;
            win.Show();
            return app.Run();
        }
    }
}
