using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Dailybolt
{
    // The icon set and colour set a habit can pick from. Icons are line drawings on a 24-unit
    // grid (same style as the rest of the app); colours stay readable in both themes.
    static class HabitLook
    {
        public static readonly string[] IconKeys =
        {
            "flame", "book", "dumbbell", "run", "bike", "droplet", "apple", "coffee",
            "moon", "bed", "sun", "leaf", "heart", "smile", "bulb", "code",
            "pen", "music", "globe", "coin", "target", "star", "bolt", "check",
        };

        static readonly Dictionary<string, string> data = new Dictionary<string, string>
        {
            { "flame", "M12,22 C8.1,22 5,19.2 5,15.4 C5,12.6 6.4,10.6 8,9 C8,11.2 9.2,12.6 10.6,12.6 C10.6,8.6 12,5.2 15,2 C15.4,5.6 19,8.6 19,14.4 C19,18.8 16,22 12,22 Z" },
            { "book", "M4,19.5 A2.5,2.5 0 0 1 6.5,17 L20,17 L20,2 L6.5,2 A2.5,2.5 0 0 0 4,4.5 Z M4,19.5 A2.5,2.5 0 0 0 6.5,22 L20,22 L20,17" },
            { "dumbbell", "M6.5,6.5 L17.5,17.5 M3,10 L10,3 M14,21 L21,14 M2,6 L6,2 M18,22 L22,18" },
            { "run", "M22,12 L18,12 L15,21 L9,3 L6,12 L2,12" },
            { "bike", "M5.5,14 A3.5,3.5 0 1 0 5.5,21 A3.5,3.5 0 1 0 5.5,14 Z M18.5,14 A3.5,3.5 0 1 0 18.5,21 A3.5,3.5 0 1 0 18.5,14 Z M12,17.5 L12,14 L9,11 L14,7 L16,10 L19,10 M15,4 L15.01,4" },
            { "droplet", "M12,22 A7,7 0 0 0 19,15 C19,13 18,11.1 16,9.5 C14,7.9 12.5,5.5 12,3 C11.5,5.5 10,7.9 8,9.5 C6,11.1 5,13 5,15 A7,7 0 0 0 12,22 Z" },
            { "apple", "M12,20.9 C13.5,20.9 14.5,22 16,22 C19,22 22,14 22,11 A4.5,4.5 0 0 0 17.5,6.5 C15.5,6.5 14,7.5 12,7.5 C10,7.5 8.5,6.5 6.5,6.5 A4.5,4.5 0 0 0 2,11 C2,14 5,22 8,22 C9.5,22 10.5,20.9 12,20.9 Z M10,2 C11,2.5 12,4 12,6" },
            { "coffee", "M17,8 L18,8 A4,4 0 0 1 18,16 L17,16 M3,8 L17,8 L17,17 A4,4 0 0 1 13,21 L7,21 A4,4 0 0 1 3,17 Z M6,2 L6,4 M10,2 L10,4 M14,2 L14,4" },
            { "moon", "M12,3 A6,6 0 0 0 21,12 A9,9 0 1 1 12,3 Z" },
            { "bed", "M2,4 L2,20 M2,8 L20,8 A2,2 0 0 1 22,10 L22,20 M2,17 L22,17 M6,8 L6,17" },
            { "sun", "M12,8 A4,4 0 1 0 12,16 A4,4 0 1 0 12,8 Z M12,2 L12,4 M12,20 L12,22 M4.9,4.9 L6.3,6.3 M17.7,17.7 L19.1,19.1 M2,12 L4,12 M20,12 L22,12 M6.3,17.7 L4.9,19.1 M19.1,4.9 L17.7,6.3" },
            { "leaf", "M11,20 A7,7 0 0 1 9.8,6.1 C15.5,5 17,4.5 19,2 C20,4 21,6.2 21,10 C21,15.5 16.2,20 11,20 Z M2,21 C2,18 3.9,15.6 7.1,15 C9.5,14.5 12,13 13,12" },
            { "heart", "M19,14 C20.5,12.5 22,10.8 22,8.5 A5.5,5.5 0 0 0 16.5,3 C14.7,3 13.5,3.5 12,5 C10.5,3.5 9.3,3 7.5,3 A5.5,5.5 0 0 0 2,8.5 C2,10.8 3.5,12.5 5,14 L12,21 Z" },
            { "smile", "M12,2 A10,10 0 1 0 12,22 A10,10 0 1 0 12,2 Z M8,14 C8,14 9.5,16 12,16 C14.5,16 16,14 16,14 M9,9 L9.01,9 M15,9 L15.01,9" },
            { "bulb", "M15,14 C15.2,13 15.7,12.3 16.5,11.5 C17.5,10.6 18,9.3 18,8 A6,6 0 0 0 6,8 C6,9 6.2,10.2 7.5,11.5 C8.2,12.2 8.8,13 9,14 M9,18 L15,18 M10,22 L14,22" },
            { "code", "M16,18 L22,12 L16,6 M8,6 L2,12 L8,18" },
            { "pen", "M12,20 L21,20 M16.5,3.5 A2.1,2.1 0 0 1 19.5,6.5 L7,19 L3,20 L4,16 Z" },
            { "music", "M9,18 L9,5 L21,3 L21,16 M6,15 A3,3 0 1 0 6,21 A3,3 0 1 0 6,15 Z M18,13 A3,3 0 1 0 18,19 A3,3 0 1 0 18,13 Z" },
            { "globe", "M12,2 A10,10 0 1 0 12,22 A10,10 0 1 0 12,2 Z M2,12 L22,12 M12,2 C14.5,4.7 16,8.2 16,12 C16,15.8 14.5,19.3 12,22 C9.5,19.3 8,15.8 8,12 C8,8.2 9.5,4.7 12,2 Z" },
            { "coin", "M12,2 A10,10 0 1 0 12,22 A10,10 0 1 0 12,2 Z M16,8 L10.5,8 A2.5,2.5 0 0 0 10.5,13 L13.5,13 A2.5,2.5 0 0 1 13.5,18 L8,18 M12,6 L12,8 M12,18 L12,20" },
            { "target", "M12,2 A10,10 0 1 0 12,22 A10,10 0 1 0 12,2 Z M12,6 A6,6 0 1 0 12,18 A6,6 0 1 0 12,6 Z M12,10 A2,2 0 1 0 12,14 A2,2 0 1 0 12,10 Z" },
            { "star", "M12,2 L15.1,8.3 L22,9.3 L17,14.1 L18.2,21 L12,17.8 L5.8,21 L7,14.1 L2,9.3 L8.9,8.3 Z" },
            { "bolt", "M13,2 L4,14 L11,14 L10,22 L20,9 L13,9 Z" },
            { "check", "M20,6 L9,17 L4,12" },
        };

        static readonly Dictionary<string, Geometry> cache = new Dictionary<string, Geometry>();

        public static Geometry Icon(string key)
        {
            Geometry g;
            if (key == null || !data.ContainsKey(key)) key = "flame";
            if (!cache.TryGetValue(key, out g))
            {
                g = Geometry.Parse(data[key]);
                g.Freeze();
                cache[key] = g;
            }
            return g;
        }

        // The icon as pixel art: the hand-made sprite when there is one, otherwise the line drawing
        // stamped onto a 16-px grid with hard edges in the habit's colour, inside a dark outline.
        public static BitmapSource Art(string key, int color)
        {
            string sp = HabitRow.SpriteFor(key ?? "flame");
            if (sp != null) return Sprites.Get(sp);
            if (key == null || !data.ContainsKey(key)) key = "flame";
            string id = key + "|" + color;
            BitmapSource b;
            if (art.TryGetValue(id, out b)) return b;
            const int n = 16, m = n + 2;
            // A cell is ink when its centre falls inside the stroked line (no off-screen render needed).
            var ink = Icon(key).GetWidenedPathGeometry(new Pen(Brushes.White, 3) { StartLineCap = PenLineCap.Square, EndLineCap = PenLineCap.Square });
            var a = new bool[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    a[y * n + x] = ink.FillContains(new Point((x + 0.5) * 24 / n, (y + 0.5) * 24 / n));
            var c = ColorOf(color);
            uint fill = 0xFF000000u | ((uint)c.R << 16) | ((uint)c.G << 8) | c.B;
            uint lit = 0xFF000000u | ((uint)Lift(c.R) << 16) | ((uint)Lift(c.G) << 8) | Lift(c.B);
            var px = new uint[m * m];
            for (int y = 0; y < m; y++)
                for (int x = 0; x < m; x++)
                {
                    if (On(a, n, x - 1, y - 1)) px[y * m + x] = On(a, n, x - 1, y - 2) && On(a, n, x - 2, y - 1) ? fill : lit; // lit top-left edge
                    else
                        for (int dy = -1; dy <= 1 && px[y * m + x] == 0; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                                if (On(a, n, x - 1 + dx, y - 1 + dy)) { px[y * m + x] = 0xFF0A0B0E; break; }
                }
            b = BitmapSource.Create(m, m, 96, 96, PixelFormats.Bgra32, null, px, m * 4);
            b.Freeze();
            art[id] = b;
            return b;
        }

        static byte Lift(byte v) { return (byte)(v + (255 - v) / 2); }

        static bool On(bool[] a, int n, int x, int y)
        {
            return x >= 0 && y >= 0 && x < n && y < n && a[y * n + x];
        }

        static readonly Dictionary<string, BitmapSource> art = new Dictionary<string, BitmapSource>();

        // An Image of Art at the largest whole-pixel scale that fits a box of the given size.
        public static Image Img(string key, int color, double box)
        {
            var img = new Image { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            Show(img, key, color, box);
            return img;
        }

        public static void Show(Image img, string key, int color, double box)
        {
            var src = Art(key, color);
            double k = Math.Max(1, Math.Floor(box / Math.Max(src.PixelWidth, src.PixelHeight)));
            img.Source = src;
            img.Width = src.PixelWidth * k;
            img.Height = src.PixelHeight * k;
            img.Stretch = Stretch.Fill;
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
        }

        // Enamel paint colours, in the same order as before so saved habits keep their hue.
        // Each reads at 3:1 or better on dark and light sheets.
        static readonly uint[] colors = { 0xFFC08A00, 0xFFE0620E, 0xFFD23A2E, 0xFFC2387A, 0xFF8E3FB8, 0xFF2F5BE0, 0xFF1287B8, 0xFF1E8A55 };
        public static readonly string[] ColorNames = { "Amber", "Orange", "Rose", "Pink", "Violet", "Blue", "Sky", "Green" };
        public static int ColorCount { get { return colors.Length; } }

        static readonly Dictionary<int, SolidColorBrush> solid = new Dictionary<int, SolidColorBrush>(), soft = new Dictionary<int, SolidColorBrush>();

        public static Color ColorOf(int i)
        {
            return ThemeManager.C(colors[i < 0 || i >= colors.Length ? 0 : i]);
        }

        public static SolidColorBrush Brush(int i)
        {
            return Cached(solid, i, 0xFF);
        }

        public static SolidColorBrush Soft(int i)
        {
            return Cached(soft, i, 0x30);
        }

        static SolidColorBrush Cached(Dictionary<int, SolidColorBrush> map, int i, byte alpha)
        {
            SolidColorBrush b;
            if (!map.TryGetValue(i, out b))
            {
                var c = ColorOf(i);
                b = new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B));
                b.Freeze();
                map[i] = b;
            }
            return b;
        }
    }
}
