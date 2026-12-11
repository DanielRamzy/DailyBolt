using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Dailybolt
{
    public struct SceneStop
    {
        public readonly string Label;
        public readonly bool Done, Late;
        public SceneStop(string label, bool done, bool late) { Label = label; Done = done; Late = late; }
    }

    // Today's sky: a side-scrolling strip drawn at 76 art pixels tall and shown 3x with
    // nearest-neighbour scaling. The sky follows the clock (or the Settings choice), every
    // stop of the day is a flag (done) or a stone (to do), and the player hops on the next one.
    // It ticks at 8 fps only while Playing; otherwise it costs nothing.
    sealed class SkyScene : Image
    {
        public const int H = 76, GY = 56, K = 3;

        sealed class Tod
        {
            public uint[] Sky;
            public uint Far, FarL, Near, Tree, Cloud, Sun0, Sun1;
            public double SunY, Shade;
            public bool HasSun;
        }

        static readonly Tod Dawn = new Tod { Sky = new uint[] { 0x2B2F77, 0x5B4CA3, 0xC0619E, 0xF59A7A, 0xFFD3A0 }, Far = 0x7A5EA8, FarL = 0x9C7EC4, Near = 0x3E3570, Tree = 0x2A2452, Cloud = 0xF8C6D8, HasSun = true, Sun0 = 0xFFF1B0, Sun1 = 0xFFB060, SunY = .78, Shade = .22 };
        static readonly Tod Day = new Tod { Sky = new uint[] { 0x2E6FE0, 0x3F85F0, 0x62A4FA, 0x98CCFF, 0xD6F0FF }, Far = 0x8EAEE0, FarL = 0xB8CFF0, Near = 0x3C8A52, Tree = 0x23603A, Cloud = 0xFFFFFF, HasSun = true, Sun0 = 0xFFFBD0, Sun1 = 0xFFE680, SunY = .18, Shade = 0 };
        static readonly Tod Dusk = new Tod { Sky = new uint[] { 0x1B1446, 0x4A2170, 0xA23A78, 0xF0644A, 0xFFB347 }, Far = 0x6A3466, FarL = 0x8E4A7A, Near = 0x341E46, Tree = 0x22132F, Cloud = 0xFF9A80, HasSun = true, Sun0 = 0xFFE680, Sun1 = 0xFF7A10, SunY = .86, Shade = .3 };
        static readonly Tod Night = new Tod { Sky = new uint[] { 0x03061A, 0x0A1034, 0x121B4A, 0x1D2A63, 0x2B3B7A }, Far = 0x1E2A5A, FarL = 0x2B3A72, Near = 0x0F1534, Tree = 0x080C22, Cloud = 0x2B3664, HasSun = false, Shade = .58 };
        static readonly int[,] Bayer = { { 0, 8, 2, 10 }, { 12, 4, 14, 6 }, { 3, 11, 1, 9 }, { 15, 7, 13, 5 } };

        readonly DispatcherTimer timer;
        readonly double[][] clouds = { new[] { 20, 8, 1.0 }, new[] { 140, 16, .6 }, new[] { 250, 6, .8 }, new[] { 330, 20, .5 } };
        List<SceneStop> stops = new List<SceneStop>();
        WriteableBitmap wb;
        uint[] bg, buf;
        int W, tick, cheerUntil, mode, phase = -1;
        bool playing;
        Tod T = Day;

        public SkyScene()
        {
            Stretch = Stretch.Fill;
            Height = H * K;
            SnapsToDevicePixels = true;
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
            timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(125) };
            timer.Tick += delegate
            {
                // Nobody's touched the app for a while: hold the last frame and stop ticking.
                if (Environment.TickCount - lastWake > 45000 && tick >= cheerUntil) { timer.Stop(); return; }
                tick++;
                Draw();
                var h = Ticked;
                if (h != null) h();
            };
            SizeChanged += delegate { Rebuild(); };
        }

        // An Image with no picture yet measures to nothing; the scene takes whatever width it's given.
        protected override Size MeasureOverride(Size constraint) { return new Size(0, H * K); }
        protected override Size ArrangeOverride(Size finalSize) { return finalSize; }

        static bool Calm { get { return !SystemParameters.ClientAreaAnimation; } }

        public int ArtWidth { get { return W; } }
        public int Tick { get { return tick; } }
        public bool IsPlaying { get { return timer.IsEnabled; } }

        // 0 follows the clock; 1 morning, 2 day, 3 dusk, 4 night.
        public int Mode
        {
            get { return mode; }
            set { if (value == mode) return; mode = value; Rebuild(); }
        }

        public bool Playing
        {
            get { return playing; }
            set
            {
                playing = value;
                if (value) lastWake = Environment.TickCount;
                if (value && !Calm && W > 0) timer.Start(); else timer.Stop();
                if (value && Phase() != phase) Rebuild(); // the hour may have moved on
            }
        }

        public void SetStops(List<SceneStop> list)
        {
            stops = list;
            Draw();
        }

        // The player jumps for joy for a moment and the scene plays even if it was paused.
        public void Cheer()
        {
            cheerUntil = tick + 12;
            Wake();
        }

        public event Action Ticked;
        int lastWake = Environment.TickCount;

        // Any input in the app keeps the scene alive.
        public void Wake()
        {
            lastWake = Environment.TickCount;
            if (playing && !Calm && W > 0 && !timer.IsEnabled) timer.Start();
        }

        public int Phase()
        {
            if (mode >= 1 && mode <= 4) return mode - 1;
            int h = DateTime.Now.Hour;
            return h >= 5 && h < 9 ? 0 : h >= 9 && h < 17 ? 1 : h >= 17 && h < 20 ? 2 : 3;
        }

        // Where stop i of n sits, as a share of the scene's width (for the labels under the ground).
        public double StopShare(int i, int n)
        {
            return W <= 0 ? 0 : (StopX(i, n) + 0.5) / W;
        }

        public int VisibleStops { get { return Math.Min(stops.Count, MaxStops); } }
        int MaxStops { get { return Math.Max(2, (W - 150) / 15 + 1); } }

        int StopX(int i, int n)
        {
            return (int)Math.Round(26 + i * ((W - 150) / (double)Math.Max(1, n - 1)));
        }

        void Rebuild()
        {
            int w = (int)Math.Round(ActualWidth / K);
            if (w < 60) return;
            phase = Phase();
            T = phase == 0 ? Dawn : phase == 1 ? Day : phase == 2 ? Dusk : Night;
            if (w != W || wb == null)
            {
                W = w;
                wb = new WriteableBitmap(W, H, 96, 96, PixelFormats.Bgra32, null);
                Source = wb;
                bg = new uint[W * H];
                buf = new uint[W * H];
            }
            BuildBackground();
            Draw();
            if (playing && !Calm) timer.Start();
        }

        static uint Mix(uint a, uint b, double t)
        {
            uint r = (uint)Math.Round(((a >> 16) & 0xFF) * (1 - t) + ((b >> 16) & 0xFF) * t);
            uint g = (uint)Math.Round(((a >> 8) & 0xFF) * (1 - t) + ((b >> 8) & 0xFF) * t);
            uint bl = (uint)Math.Round((a & 0xFF) * (1 - t) + (b & 0xFF) * t);
            return 0xFF000000 | (r << 16) | (g << 8) | bl;
        }

        static double Ridge(double x, double seed, double baseY, double amp)
        {
            return baseY - amp * (Math.Sin(x * .021 + seed) * .55 + Math.Sin(x * .057 + seed * 2.3) * .3 + Math.Sin(x * .13 + seed * 4.1) * .15);
        }

        void Px(uint[] a, int x, int y, uint c)
        {
            if (x < 0 || x >= W || y < 0 || y >= H) return;
            a[y * W + x] = 0xFF000000 | c;
        }

        void Fill(uint[] a, int x, int y, int w, int h, uint c)
        {
            for (int j = y; j < y + h; j++) for (int i = x; i < x + w; i++) Px(a, i, j, c);
        }

        void BuildBackground()
        {
            var b = bg;
            int n = T.Sky.Length;
            // Sky bands dithered with a Bayer matrix (no gradients).
            for (int j = 0; j < GY; j++)
            {
                double f = j / (double)(GY - 1) * (n - 1);
                int band = Math.Min(n - 2, (int)Math.Floor(f));
                double fr = f - band;
                for (int i = 0; i < W; i++) Px(b, i, j, fr * 16 > Bayer[j % 4, i % 4] ? T.Sky[band + 1] : T.Sky[band]);
            }
            int cx, cy;
            if (T.HasSun)
            {
                cx = (int)Math.Round(W * .78);
                cy = (int)Math.Round(GY * T.SunY);
                int r = phase == 2 ? 11 : 7;
                for (int j = -r - 2; j <= r + 2; j++)
                    for (int i = -r - 2; i <= r + 2; i++)
                    {
                        double d = Math.Sqrt(i * i + j * j);
                        int x = cx + i, y = cy + j;
                        if (x < 0 || x >= W || y < 0 || y >= H) continue;
                        if (d <= r) Px(b, x, y, d < r - 2 ? T.Sun0 : T.Sun1);
                        else if (d <= r + 2 && ((i + j) & 1) != 0) b[y * W + x] = Mix(b[y * W + x], T.Sun1, .5);
                    }
            }
            else
            {
                cx = (int)Math.Round(W * .8);
                cy = 12;
                for (int j = -6; j <= 6; j++)
                    for (int i = -6; i <= 6; i++)
                    {
                        double d = Math.Sqrt(i * i + j * j), dm = Math.Sqrt((i - 3) * (i - 3) + (j - 2) * (j - 2));
                        if (d <= 6 && dm > 5) Px(b, cx + i, cy + j, d > 4.6 ? 0xB8C4F0u : 0xF4F4FFu);
                    }
            }
            // Far hills with a lit rim, near hills, a row of pixel pines.
            for (int i = 0; i < W; i++)
            {
                int h = (int)Math.Round(Ridge(i, 1.7, GY - 14, 10));
                bool rising = Ridge(i + 1, 1.7, GY - 14, 10) > Ridge(i, 1.7, GY - 14, 10);
                for (int j = h; j < GY; j++) Px(b, i, j, j == h || (j == h + 1 && rising) ? T.FarL : T.Far);
            }
            for (int i = 0; i < W; i++)
            {
                int h = (int)Math.Round(Ridge(i, 4.2, GY - 4, 5));
                Fill(b, i, h, 1, GY - h, T.Near);
            }
            for (int i = 6; i < W; i += 9 + ((i * 7) % 5))
            {
                int h = (int)Math.Round(Ridge(i, 4.2, GY - 4, 5)), th = 6 + (i % 4);
                for (int j = 0; j < th; j++) { int w = j / 2; Fill(b, i - w, h - th + j, w * 2 + 1, 1, T.Tree); }
                Fill(b, i, h, 1, 2, T.Tree);
            }
            // Grass and the dirt path, darkened with the hour.
            const uint night = 0x0B1030;
            uint g1 = Mix(0x7CD05A, night, T.Shade), g2 = Mix(0x3CA03C, night, T.Shade), g3 = Mix(0x1F6B2E, night, T.Shade);
            uint d1 = Mix(0xB07A3E, night, T.Shade), d2 = Mix(0x8A5A2B, night, T.Shade), d3 = Mix(0x5E3A1A, night, T.Shade);
            for (int i = 0; i < W; i++)
            {
                Px(b, i, GY, g1); Fill(b, i, GY + 1, 1, 2, g2); Px(b, i, GY + 3, g3);
                if (i % 5 == 0) Px(b, i, GY - 1, g1);
                for (int j = GY + 4; j < GY + 12; j++) Px(b, i, j, j == GY + 4 || (i * 3 + j * 5) % 11 == 0 ? d1 : d2);
                for (int j = GY + 12; j < H; j++) Px(b, i, j, Bayer[j % 4, i % 4] > 9 ? d3 : d2);
            }
        }

        void Draw()
        {
            if (wb == null) return;
            Array.Copy(bg, buf, bg.Length);
            var b = buf;
            bool calm = Calm;
            if (phase == 3)
                for (int s = 0; s < 46; s++)
                    if ((tick + (s % 3) * 3) % 9 < 7) Px(b, (s * 97) % W, (s * 53) % 40, s % 3 != 0 ? 0xF4F4FFu : 0x9AE4FFu);
            foreach (var c in clouds)
            {
                if (!calm && timer.IsEnabled) c[0] = (c[0] + c[2] * .5) % (W + 20);
                int x = (int)Math.Round(c[0] - 20), y = (int)c[1];
                Fill(b, x, y + 2, 14, 3, T.Cloud); Fill(b, x + 3, y, 6, 2, T.Cloud); Fill(b, x + 8, y + 1, 4, 2, T.Cloud); Fill(b, x + 2, y + 5, 10, 1, T.Cloud);
            }
            if (phase == 1)
                for (int k = 0; k < 2; k++)
                {
                    int bx = (int)((tick * 1.2 + k * 60) % (W + 40)) - 20, by = 14 + k * 6 + ((tick >> 2) % 2);
                    Px(b, bx, by, 0x1F2C7A); Px(b, bx + 1, by + ((tick >> 1) % 2), 0x1F2C7A); Px(b, bx + 2, by, 0x1F2C7A);
                }
            if (phase >= 2)
                for (int f = 0; f < 7; f++)
                {
                    double fx = (f * 53 + Math.Sin((tick + f * 9) / 7.0) * 6 + W) % W, fy = GY - 6 - ((f * 7 + tick) % 5) / 2.0;
                    if ((tick + f) % 6 < 4) Px(b, (int)Math.Round(fx), (int)Math.Round(fy), 0xFFF080);
                }

            int n = Math.Min(stops.Count, MaxStops);
            uint dash = Mix(0xD8B070, 0x0B1030, T.Shade);
            if (n > 1) for (int i = StopX(0, n); i < StopX(n - 1, n); i += 4) Fill(b, i, GY + 7, 2, 1, dash);
            int next = -1;
            for (int i = 0; i < n; i++)
            {
                var st = stops[i];
                int cx = StopX(i, n);
                if (st.Done)
                {
                    Sprites.Blit(b, W, H, "flag", cx - 1, GY + 6 - 16, false);
                    if (!calm && (tick + i * 5) % 16 < 3) Sprites.Blit(b, W, H, "spark", cx + 5, GY + 6 - 20, false);
                }
                else
                {
                    Sprites.Blit(b, W, H, "stone", cx - 5, GY + 4, false);
                    if (next < 0) next = i;
                    if (st.Late) Sprites.Blit(b, W, H, "bang", cx - 4, GY - 12 - ((tick >> 2) % 2), false);
                }
            }
            // The player: a whole-body hop (bigger while cheering), legs apart in the air, a shadow that shrinks.
            int[] hop = tick < cheerUntil ? new[] { 0, 4, 7, 9, 10, 9, 7, 4, 0, 0 } : new[] { 0, 0, 0, 2, 4, 5, 5, 4, 2, 0 };
            int up = calm ? 0 : hop[tick % 10];
            bool blink = up == 0 && tick % 40 > 37;
            int px = n == 0 ? 40 : next >= 0 ? StopX(next, n) : StopX(n - 1, n) + 30;
            int sw = up > 3 ? 6 : up > 0 ? 8 : 10;
            for (int i = px - sw / 2; i < px + sw / 2; i++)
                if (i >= 0 && i < W) b[(GY + 5) * W + i] = Mix(b[(GY + 5) * W + i], 0x060608, .45);
            Sprites.Blit(b, W, H, up > 0 ? "guyStep" : blink ? "guyBlink" : "guy", px - 6, GY + 6 - 24 - up, false);

            wb.WritePixels(new Int32Rect(0, 0, W, H), b, W * 4, 0);
        }
    }
}
