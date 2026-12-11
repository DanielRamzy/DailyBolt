using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Dailybolt
{
    // A 16-bit window frame: black outline with pixel-stepped corners, an optional white line,
    // then a flat fill with a bevel lit from the top-left. Drawn as a few rectangles, so it's
    // cheap in the CPU-rendered panel too. Everything sits on the Unit grid (3 px).
    public class PixelFrame : Decorator
    {
        public static readonly DependencyProperty FillProperty = Reg("Fill", typeof(Brush), null);
        public static readonly DependencyProperty LightProperty = Reg("Light", typeof(Brush), null);
        public static readonly DependencyProperty ShadeProperty = Reg("Shade", typeof(Brush), null);
        public static readonly DependencyProperty OutlineProperty = Reg("Outline", typeof(Brush), null);
        public static readonly DependencyProperty LineProperty = Reg("Line", typeof(Brush), null);
        public static readonly DependencyProperty ShadowProperty = Reg("Shadow", typeof(Brush), null);
        public static readonly DependencyProperty SunkenProperty = Reg("Sunken", typeof(bool), false);
        public static readonly DependencyProperty StepsProperty = Reg("Steps", typeof(int), 2);
        public static readonly DependencyProperty UnitProperty = Reg("Unit", typeof(double), 3.0);
        public static readonly DependencyProperty PaddingProperty = DependencyProperty.Register("Padding", typeof(Thickness), typeof(PixelFrame),
            new FrameworkPropertyMetadata(new Thickness(0), FrameworkPropertyMetadataOptions.AffectsMeasure));

        static DependencyProperty Reg(string name, Type t, object def)
        {
            // Like Border: a brush colour animating (theme fades) is handled by the renderer, not by redrawing us every tick.
            var o = FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.SubPropertiesDoNotAffectRender;
            if (name == "Line" || name == "Unit" || name == "Outline") o |= FrameworkPropertyMetadataOptions.AffectsMeasure;
            return DependencyProperty.Register(name, t, typeof(PixelFrame), new FrameworkPropertyMetadata(def, o));
        }

        public Brush Fill { get { return (Brush)GetValue(FillProperty); } set { SetValue(FillProperty, value); } }
        public Brush Light { get { return (Brush)GetValue(LightProperty); } set { SetValue(LightProperty, value); } }
        public Brush Shade { get { return (Brush)GetValue(ShadeProperty); } set { SetValue(ShadeProperty, value); } }
        public Brush Outline { get { return (Brush)GetValue(OutlineProperty); } set { SetValue(OutlineProperty, value); } }
        public Brush Line { get { return (Brush)GetValue(LineProperty); } set { SetValue(LineProperty, value); } }
        public Brush Shadow { get { return (Brush)GetValue(ShadowProperty); } set { SetValue(ShadowProperty, value); } }
        public bool Sunken { get { return (bool)GetValue(SunkenProperty); } set { SetValue(SunkenProperty, value); } }
        public int Steps { get { return (int)GetValue(StepsProperty); } set { SetValue(StepsProperty, value); } }
        public double Unit { get { return (double)GetValue(UnitProperty); } set { SetValue(UnitProperty, value); } }
        public Thickness Padding { get { return (Thickness)GetValue(PaddingProperty); } set { SetValue(PaddingProperty, value); } }

        // Outline + line + bevel: the band the content sits inside.
        double Band { get { return Unit * ((Outline != null ? 1 : 0) + (Line != null ? 1 : 0) + 1); } }

        protected override Size MeasureOverride(Size constraint)
        {
            double b = Band;
            var p = Padding;
            double ex = 2 * b + p.Left + p.Right, ey = 2 * b + p.Top + p.Bottom;
            var child = Child;
            if (child == null) return new Size(ex, ey);
            child.Measure(new Size(Math.Max(0, constraint.Width - ex), Math.Max(0, constraint.Height - ey)));
            return new Size(child.DesiredSize.Width + ex, child.DesiredSize.Height + ey);
        }

        protected override Size ArrangeOverride(Size size)
        {
            var child = Child;
            if (child != null)
            {
                double b = Band;
                var p = Padding;
                child.Arrange(new Rect(b + p.Left, b + p.Top, Math.Max(0, size.Width - 2 * b - p.Left - p.Right), Math.Max(0, size.Height - 2 * b - p.Top - p.Bottom)));
            }
            return size;
        }

        protected override void OnRender(DrawingContext dc)
        {
            double u = Unit, w = Math.Round(ActualWidth), h = Math.Round(ActualHeight);
            if (w <= 0 || h <= 0) return;
            int steps = Steps;
            var outer = new Rect(0, 0, w, h);
            var r = outer;
            if (Outline != null) r.Inflate(-u, -u);
            var lineIn = r;
            if (Line != null) lineIn.Inflate(-u, -u);

            // Each band is drawn as a ring (outer shape minus inner shape), so nothing is painted twice.
            // That matters in the CPU-drawn windows (dot list, toasts), where every covered pixel costs.
            if (Shadow != null) Ring(dc, Shadow, new Rect(2 * u, 2 * u, w, h), steps, outer, steps, u);
            if (Outline != null) Ring(dc, Outline, outer, steps, r, Math.Max(0, steps - 1), u);
            if (Line != null && r.Width > 0 && r.Height > 0) Ring(dc, Line, r, Math.Max(0, steps - 1), lineIn, 0, u);
            r = lineIn;
            if (r.Width <= 0 || r.Height <= 0) return;
            if (Fill != null) dc.DrawRectangle(Fill, null, r);
            if (r.Width <= 2 * u || r.Height <= 2 * u) return;
            // Bevel strips on top of the fill (they may be translucent): light top and left, shade bottom and right.
            Brush light = Sunken ? Shade : Light, shade = Sunken ? Light : Shade;
            if (light != null)
            {
                dc.DrawRectangle(light, null, new Rect(r.X, r.Y, r.Width - u, u));
                dc.DrawRectangle(light, null, new Rect(r.X, r.Y + u, u, r.Height - 2 * u));
            }
            if (shade != null)
            {
                dc.DrawRectangle(shade, null, new Rect(r.X + u, r.Bottom - u, r.Width - u, u));
                dc.DrawRectangle(shade, null, new Rect(r.Right - u, r.Y, u, r.Height - u));
            }
        }

        // Fills the stepped shape a minus the stepped shape b (even-odd), b usually inside a.
        static void Ring(DrawingContext dc, Brush brush, Rect a, int sa, Rect b, int sb, double u)
        {
            var g = new StreamGeometry { FillRule = FillRule.EvenOdd };
            using (var c = g.Open())
            {
                Stepped(c, a, u, sa);
                if (b.Width > 0 && b.Height > 0) Stepped(c, b, u, sb);
            }
            g.Freeze();
            dc.DrawGeometry(brush, null, g);
        }

        // A rectangle whose corners step in by one unit per step (a pixel-art rounded corner), as one outline.
        static void Stepped(StreamGeometryContext c, Rect r, double u, int s)
        {
            double L = r.Left, T = r.Top, R = r.Right, B = r.Bottom;
            var pts = new List<Point>();
            for (int k = 0; k <= s; k++) { pts.Add(new Point(R - (s - k) * u, T + k * u)); if (k < s) pts.Add(new Point(R - (s - k) * u, T + (k + 1) * u)); }
            for (int k = 0; k <= s; k++) { pts.Add(new Point(R - k * u, B - (s - k) * u)); if (k < s) pts.Add(new Point(R - (k + 1) * u, B - (s - k) * u)); }
            for (int k = 0; k <= s; k++) { pts.Add(new Point(L + (s - k) * u, B - k * u)); if (k < s) pts.Add(new Point(L + (s - k) * u, B - (k + 1) * u)); }
            for (int k = 0; k <= s; k++) { pts.Add(new Point(L + k * u, T + (s - k) * u)); if (k < s) pts.Add(new Point(L + (k + 1) * u, T + (s - k) * u)); }
            c.BeginFigure(new Point(L + s * u, T), true, true);
            c.PolyLineTo(pts, false, false);
        }
    }

    // Pixel lettering: a hard dark copy of the text 2px down-right, under it. Plain TextBlocks, no Effects,
    // so it's safe in the CPU-drawn windows too. The copy follows the text, size, opacity and visibility.
    // Install() does this for every light TextBlock on its first layout (and makes DotGothic text Bold), so new
    // text can't come out thin. Opt a subtree out with TextShade.Off (moving labels, outlined lettering).
    static class TextShade
    {
        public static readonly DependencyProperty OffProperty = DependencyProperty.RegisterAttached("Off", typeof(bool), typeof(TextShade),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));
        public static void SetOff(DependencyObject d, bool value) { d.SetValue(OffProperty, value); }
        public static bool GetOff(DependencyObject d) { return (bool)d.GetValue(OffProperty); }

        static readonly DependencyProperty DoneProperty = DependencyProperty.RegisterAttached("Done", typeof(bool), typeof(TextShade), new PropertyMetadata(false));

        public static void Install()
        {
            // SizeChanged, not Loaded: WPF only sends Loaded to elements with a handler of their own,
            // but every TextBlock gets SizeChanged on its first layout.
            EventManager.RegisterClassHandler(typeof(TextBlock), FrameworkElement.SizeChangedEvent, new SizeChangedEventHandler(OnFirstLayout));
            EventManager.RegisterClassHandler(typeof(TextBox), ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(OnFieldScroll));
        }

        // A Field's shade copy scrolls with the text it sits behind.
        static void OnFieldScroll(object sender, ScrollChangedEventArgs e)
        {
            var box = (TextBox)sender;
            var host = e.OriginalSource as ScrollViewer;
            if (host == null || host.Name != "PART_ContentHost" || box.Template == null) return;
            var shade = box.Template.FindName("ShadeHost", box) as ScrollViewer;
            if (shade == null) return;
            shade.ScrollToHorizontalOffset(e.HorizontalOffset);
            shade.ScrollToVerticalOffset(e.VerticalOffset);
        }

        static void OnFirstLayout(object sender, SizeChangedEventArgs e)
        {
            var tb = (TextBlock)sender;
            if ((bool)tb.GetValue(DoneProperty) || !Wanted(tb)) return;
            tb.SetValue(DoneProperty, true);
            // Not inside the layout pass itself.
            tb.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Send, new Action(delegate
            {
                if (tb.Parent == null) return;
                if (tb.FontFamily != null && tb.FontFamily.Source.Contains("DotGothic")) tb.FontWeight = FontWeights.Bold;
                if (tb.Inlines.Count <= 1) Add(tb); // mixed runs can't be copied by binding Text; they get the weight only
            }));
        }

        // Light text on screen under root that should have been thickened but wasn't (for the self-test).
        public static List<string> Thin(DependencyObject root)
        {
            var found = new List<string>();
            var stack = new Stack<DependencyObject>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                var d = stack.Pop();
                var tb = d as TextBlock;
                if (tb != null && Wanted(tb) && tb.IsVisible && !string.IsNullOrEmpty(tb.Text) && tb.Inlines.Count <= 1 && !Shaded(tb))
                    found.Add(tb.Text.Length > 24 ? tb.Text.Substring(0, 24) + "…" : tb.Text);
                var box = d as TextBox;
                if (box != null && box.IsVisible && box.Text.Length > 0 && !ShadedField(box))
                    found.Add("typed: " + (box.Text.Length > 24 ? box.Text.Substring(0, 24) + "…" : box.Text));
                if (d is Visual)
                    for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++) stack.Push(VisualTreeHelper.GetChild(d, i));
            }
            return found;
        }

        // A box you type into: bold, with the Field template's dark copy showing the same text.
        static bool ShadedField(TextBox box)
        {
            if (box.FontWeight.ToOpenTypeWeight() < FontWeights.Bold.ToOpenTypeWeight() || box.Template == null) return false;
            var sh = box.Template.FindName("Shade", box) as TextBlock;
            return sh != null && sh.IsVisible && sh.Text == box.Text;
        }

        // Sits in a shade wrapper: a Grid whose first child is the dark copy.
        static bool Shaded(TextBlock tb)
        {
            var g = tb.Parent as Grid;
            if (g == null || g.Children.Count != 2 || g.Children[1] != tb) return false;
            var sh = g.Children[0] as TextBlock;
            return sh != null && sh.RenderTransform is TranslateTransform && sh.IsVisible;
        }

        static bool Wanted(TextBlock tb)
        {
            if (GetOff(tb) || tb.Effect != null) return false;
            var parent = tb.Parent as Panel;
            if ((parent == null || parent.IsItemsHost) && !(tb.Parent is Decorator)) return false;
            var fill = tb.Foreground as SolidColorBrush;
            if (fill == null) return false;
            var c = fill.Color;
            return c.A >= 128 && 0.299 * c.R + 0.587 * c.G + 0.114 * c.B >= 90; // dark text on a light key: no shade
        }

        public static void Add(TextBlock tb)
        {
            var parent = tb.Parent as Panel;
            var dec = tb.Parent as Decorator;
            if (parent == null && dec == null) return;
            tb.SetValue(DoneProperty, true);
            int i = 0;
            if (parent != null) { i = parent.Children.IndexOf(tb); parent.Children.RemoveAt(i); }
            else dec.Child = null;
            var g = new Grid { Margin = tb.Margin, HorizontalAlignment = tb.HorizontalAlignment, VerticalAlignment = tb.VerticalAlignment };
            Grid.SetRow(g, Grid.GetRow(tb)); Grid.SetColumn(g, Grid.GetColumn(tb));
            Grid.SetRowSpan(g, Grid.GetRowSpan(tb)); Grid.SetColumnSpan(g, Grid.GetColumnSpan(tb));
            DockPanel.SetDock(g, DockPanel.GetDock(tb));
            Canvas.SetLeft(g, Canvas.GetLeft(tb)); Canvas.SetTop(g, Canvas.GetTop(tb));
            Canvas.SetRight(g, Canvas.GetRight(tb)); Canvas.SetBottom(g, Canvas.GetBottom(tb));
            Panel.SetZIndex(g, Panel.GetZIndex(tb));
            tb.Margin = new Thickness(0);
            var sh = new TextBlock { RenderTransform = new TranslateTransform(2, 2), IsHitTestVisible = false };
            sh.SetValue(DoneProperty, true);
            foreach (var dp in new[] { TextBlock.TextProperty, TextBlock.FontSizeProperty, TextBlock.FontFamilyProperty, TextBlock.FontWeightProperty,
                                       TextBlock.TextWrappingProperty, TextBlock.TextTrimmingProperty, TextBlock.TextAlignmentProperty, TextBlock.LineHeightProperty,
                                       UIElement.OpacityProperty, UIElement.VisibilityProperty, FrameworkElement.MaxWidthProperty, FrameworkElement.MinHeightProperty,
                                       FrameworkElement.WidthProperty })
                sh.SetBinding(dp, new Binding(dp.Name) { Source = tb });
            sh.SetResourceReference(TextBlock.ForegroundProperty, "B.N0");
            g.Children.Add(sh);
            g.Children.Add(tb);
            if (parent != null) parent.Children.Insert(i, g);
            else dec.Child = g;
        }
    }

    // A one-colour pixel icon drawn in the text colour with a hard shade, replacing the old system
    // glyphs. Glyph is a mask name or a Segoe MDL2 code (so existing call sites map straight over).
    // One art pixel = FontSize / 7 screen px, at least 2.
    sealed class PixelGlyph : FrameworkElement
    {
        public static readonly DependencyProperty GlyphProperty = DependencyProperty.Register("Glyph", typeof(string), typeof(PixelGlyph),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty ForegroundProperty = TextElement.ForegroundProperty.AddOwner(typeof(PixelGlyph),
            new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsRender
                                                         | FrameworkPropertyMetadataOptions.SubPropertiesDoNotAffectRender));
        public static readonly DependencyProperty FontSizeProperty = TextElement.FontSizeProperty.AddOwner(typeof(PixelGlyph),
            new FrameworkPropertyMetadata(12.0, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsMeasure));

        public string Glyph { get { return (string)GetValue(GlyphProperty); } set { SetValue(GlyphProperty, value); } }
        public Brush Foreground { get { return (Brush)GetValue(ForegroundProperty); } set { SetValue(ForegroundProperty, value); } }
        public double FontSize { get { return (double)GetValue(FontSizeProperty); } set { SetValue(FontSizeProperty, value); } }

        static readonly Dictionary<string, string[]> masks = new Dictionary<string, string[]>();
        static readonly Dictionary<string, string> codes = new Dictionary<string, string>();
        static readonly Dictionary<string, Geometry> geos = new Dictionary<string, Geometry>();

        static void M(string name, string mdl2, params string[] rows)
        {
            masks[name] = rows;
            if (mdl2 != null) foreach (var ch in mdl2) codes[ch.ToString()] = name;
        }

        static PixelGlyph()
        {
            M("x", "\uE8BB\uE711", "#.....#", ".#...#.", "..#.#..", "...#...", "..#.#..", ".#...#.", "#.....#");
            M("check", "\uE73E", "......#", ".....##", "#...##.", "##.##..", ".###...", "..#....");
            M("min", "\uE921", ".......", ".......", ".......", "#######", ".......", ".......", ".......");
            M("max", "\uE922", "#######", "#######", "#.....#", "#.....#", "#.....#", "#.....#", "#######");
            M("restore", "\uE923", "..#####", "..#...#", "#####.#", "#...#.#", "#...###", "#...#..", "#####..");
            M("more", "\uE712", "##.##.##", "##.##.##");
            M("open", "\uE8A7", "...####", ".....##", "....#.#", "#..#..#", "#.#....", "#......", "######.");
            M("pause", "\uE769", "##.##", "##.##", "##.##", "##.##", "##.##", "##.##", "##.##");
            M("play", "\uE768", "#....", "##...", "###..", "####.", "###..", "##...", "#....");
            M("stop", "\uE71A", "######", "######", "######", "######", "######", "######");
            M("back", "\uE72B", "...#...", "..#....", ".#.....", "#######", ".#.....", "..#....", "...#...");
            M("left", "\uE76B", "...#", "..#.", ".#..", "#...", ".#..", "..#.", "...#");
            M("right", "\uE76C", "#...", ".#..", "..#.", "...#", "..#.", ".#..", "#...");
            M("up", "\uE70E\uE74A", "...#...", "..#.#..", ".#...#.", "#.....#");
            M("down", "\uE70D\uE74B", "#.....#", ".#...#.", "..#.#..", "...#...");
            M("cal", "\uE787", ".#...#.", "#######", "#######", "#.....#", "#.#.#.#", "#.....#", "#######");
            M("timer", "\uE916", "..###..", "...#...", ".#####.", "#..#..#", "#..##.#", "#.....#", ".#####.");
            M("trash", "\uE74D", "..###..", "#######", ".#...#.", ".#.#.#.", ".#.#.#.", ".#...#.", "..###..");
            M("search", "\uE721", ".###...", "#...#..", "#...#..", "#...#..", ".####..", "....##.", ".....##");
            M("bell", "\uEA8F", "...#...", "..###..", ".#####.", ".#####.", ".#####.", "#######", "...#...");
            M("flag", "\uE7C1", "######.", "#######", "######.", "#......", "#......", "#......", "#......");
            M("gear", "\uE713", "..#.#..", ".#####.", "##...##", ".#...#.", "##...##", ".#####.", "..#.#..");
            M("power", "\uE7E8", "...#...", ".#.#.#.", "#..#..#", "#.....#", "#.....#", ".#...#.", "..###..");
            M("plus", "\uE710", "...#...", "...#...", "...#...", "#######", "...#...", "...#...", "...#...");
            M("pen", "\uE70F", ".....##", "....###", "...###.", "..###..", ".###...", "##.....", "#......");
            M("box", "\uE7B8", "#######", "#######", ".#...#.", ".#.#.#.", ".#...#.", ".#####.");
            M("undo", "\uE7A7", "..#....", ".#.....", "######.", ".#....#", "..#...#", "......#", "..####.");
            M("list", "\uE8FD", "##.####", ".......", "##.####", ".......", "##.####");
            M("pin", "\uE718", ".#####.", "..###..", "..###..", ".#####.", "#######", "...#...", "...#...");
            M("snow", null, "#..#..#", ".#.#.#.", "..###..", "#######", "..###..", ".#.#.#.", "#..#..#");
        }

        public static bool Has(string glyph) { return glyph != null && (masks.ContainsKey(glyph) || codes.ContainsKey(glyph)); }

        static Geometry Geo(string glyph, out int w, out int h)
        {
            string name;
            if (!codes.TryGetValue(glyph, out name)) name = glyph;
            var rows = masks[name];
            h = rows.Length; w = 0;
            foreach (var r in rows) w = Math.Max(w, r.Length);
            Geometry g;
            if (geos.TryGetValue(name, out g)) return g;
            var sg = new StreamGeometry();
            using (var c = sg.Open())
                for (int y = 0; y < rows.Length; y++)
                    for (int x = 0; x < rows[y].Length; x++)
                    {
                        if (rows[y][x] != '#') continue;
                        int x1 = x;
                        while (x1 + 1 < rows[y].Length && rows[y][x1 + 1] == '#') x1++;
                        c.BeginFigure(new Point(x, y), true, true);
                        c.PolyLineTo(new[] { new Point(x1 + 1, y), new Point(x1 + 1, y + 1), new Point(x, y + 1) }, false, false);
                        x = x1;
                    }
            sg.Freeze();
            geos[name] = sg;
            return sg;
        }

        double K { get { return Math.Max(2, Math.Round(FontSize / 7)); } }

        protected override Size MeasureOverride(Size available)
        {
            if (!Has(Glyph)) return new Size(0, 0);
            int w, h;
            Geo(Glyph, out w, out h);
            return new Size(w * K + 2, h * K + 2);
        }

        protected override void OnRender(DrawingContext dc)
        {
            if (!Has(Glyph)) return;
            int w, h;
            var g = Geo(Glyph, out w, out h);
            double k = K;
            var fill = Foreground;
            var sc = fill as SolidColorBrush;
            bool light = sc == null || 0.299 * sc.Color.R + 0.587 * sc.Color.G + 0.114 * sc.Color.B >= 90;
            if (light)
            {
                var shade = TryFindResource("B.N0") as Brush ?? Brushes.Black;
                dc.PushTransform(new MatrixTransform(k, 0, 0, k, 2, 2));
                dc.DrawGeometry(shade, null, g);
                dc.Pop();
            }
            dc.PushTransform(new ScaleTransform(k, k));
            dc.DrawGeometry(fill, null, g);
            dc.Pop();
        }

        public PixelGlyph()
        {
            RenderOptions.SetEdgeMode(this, EdgeMode.Aliased);
            SnapsToDevicePixels = true;
            UseLayoutRounding = true;
        }
    }

    // Button content: a glyph code becomes a PixelGlyph; anything else passes through.
    sealed class GlyphContent : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            var s = value as string;
            if (PixelGlyph.Has(s)) return new PixelGlyph { Glyph = s };
            if (s != null && (parameter as string) == "caps") return s.ToUpperInvariant(); // Jersey labels are all caps
            return value;
        }

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }

    // Sprites are drawn from character maps (one letter per colour, '.' is clear), built once
    // into small frozen bitmaps and shown scaled with nearest-neighbour sampling.
    static class Sprites
    {
        sealed class Def
        {
            public string[] Rows;
            public Dictionary<char, uint> Map;
        }

        static readonly Dictionary<string, Def> defs = new Dictionary<string, Def>();
        static readonly Dictionary<string, BitmapSource> cache = new Dictionary<string, BitmapSource>();

        static void Add(string name, string map, params string[] rows)
        {
            var m = new Dictionary<char, uint>();
            foreach (var part in map.Split(' '))
                if (part.Length == 8) m[part[0]] = 0xFF000000u | Convert.ToUInt32(part.Substring(2), 16);
            defs[name] = new Def { Rows = rows, Map = m };
        }

        static Sprites()
        {
            const string Guy = "O#1A1030 H#262230 h#4E4860 S#F8CDA8 s#D89A78 K#1A1030 M#C4604E B#22222E b#40405A W#F4F4FF J#3A6CC8 j#24489A E#3CC24A e#1F7A2E";
            string[] guy = { "..O.OO.OO.O.", ".OhOhhOhhOhO", "OhHhHHhHHhHO", "OHhHhHhHhHhO", "OhHSSSSSShHO", "OhSShSShSShO", "OHSSKSSKSSHO", "OSSSKSSKSSSO",
                             ".OSSSSsSSSO.", ".OSSSMMSSSO.", "..OsSSSSsO..", ".OOBBBBBBOO.", "OBbBBWBWBBbO", "OBbBBWBWBBbO", "OBbBBBBBBBbO", "OBbBbbbbBBbO",
                             "OSOBBBBBBOSO", ".OOJJJJJJOO.", "..OJjJJjJO..", "..OJJOOJJO..", "..OJjOOjJO..", "..OJjOOjJO..", ".OeEEOOEEeO.", ".OWWWOOWWWO." };
            Add("guy", Guy, guy);
            var blink = (string[])guy.Clone();
            blink[6] = "OHSSSSSSSSHO";
            Add("guyBlink", Guy, blink);
            var step = new List<string>(guy).GetRange(0, 19);
            step.AddRange(new[] { "..OJJOOJJO..", "..OJjO.OjJO.", ".OeEEO.OEEeO", ".OWWWO.OWWWO", "............" });
            Add("guyStep", Guy, step.ToArray());
            Add("bust", Guy, new List<string>(guy).GetRange(0, 16).ToArray());
            Add("bustBlink", Guy, new List<string>(blink).GetRange(0, 16).ToArray());

            Add("bolt", "O#3A1E00 H#FFF6B0 Y#FFC020 D#D89000",
                ".....OOOOOO.", "....OHYYYYO.", "....OHYYYO..", "...OHYYYO...", "...OHYYO....", "..OHYYYOOOOO", "..OHYYYYYYYO",
                ".OOOOOYYYYO.", ".....OYYYO..", "....OYYDO...", "....OYDO....", "...OYDO.....", "...ODO......", "...OO.......");
            Add("flame", "O#5A0A00 R#E04000 F#FF7A10 Y#FFB830 W#FFF080",
                "......O.....", ".....OYO....", ".....ORO..O.", "....ORRO.OO.", "...ORRRO.ORO", "..ORRFRRORRO", "..ORFFRRRRO.", ".ORFFYFRRRO.",
                ".ORFYYFFRRO.", "ORFYYWYFFRO.", "ORFYWWYYFRRO", "ORFYWWWYYFRO", "ORFFYWWYYFRO", ".ORFFYYYFFO.", "..OORRRRRO..", "....OOOOO...");
            Add("flameOut", "O#1A1A22 R#3A3A48 F#50506A Y#6A6A84 W#8A8AA8",
                "......O.....", ".....OYO....", ".....ORO..O.", "....ORRO.OO.", "...ORRRO.ORO", "..ORRFRRORRO", "..ORFFRRRRO.", ".ORFFYFRRRO.",
                ".ORFYYFFRRO.", "ORFYYWYFFRO.", "ORFYWWYYFRRO", "ORFYWWWYYFRO", "ORFFYWWYYFRO", ".ORFFYYYFFO.", "..OORRRRRO..", "....OOOOO...");
            const string Gem = "...OOOO...|..OWLLBO..|.OWLLLBBO.|OWLLLLBBBO|OLLLLBBBDO|OLLLBBBBDO|.OLBBBBDO.|..OBBBDO..|...OBDO...|....OO....";
            Add("gem", "O#0B2A4B W#FFFFFF L#9AE4FF B#3EB0F0 D#1C70B8", Gem.Split('|'));
            Add("gemEmpty", "O#0A0B0E W#50506A L#3A3A52 B#2A2C38 D#1E2028", Gem.Split('|'));
            Add("coin", "O#5A3200 Y#FFC020 H#FFE680 W#FFFBD0 D#D89000",
                "..OOOOOO..", ".OYYHYYDO.", "OYYHWYYYDO", "OYHWYYYYDO", "OYHYYYYYDO", "OYYYYYYYDO", "OYYYYYYDDO", "OYYYYYDDDO", ".ODDDDDDO.", "..OOOOOO..");
            Add("glove", "O#1A1030 W#F4F4FF G#A8A8C8",
                ".......OOOOOO.", "OOOOOOOWWWWWWO", "OWWWWWWWWWWWWO", "OOOOOOOWWWWWGO", "......OWWWWWGO", "......OWWWWWGO", "......OWWWWGGO", ".......OGGGGO.", "........OOOO..");
            Add("book", "O#2A0A3A L#C89AF0 P#8E3FB8 D#5A1F80 W#FFF6E0",
                ".OOOOOOOOOO.", "OLLLPPPPPPDO", "OLPPPPPPPPDO", "OLPWWWWWWPDO", "OLPPPPPPPPDO", "OLPPWWWWPPDO", "OLPPPPPPPPDO", "OLPPPPPPPPDO",
                "OLPPPPPPPPDO", "OLPPPPPPPPDO", "ODDDDDDDDDDO", "OWWWWWWWWWWO", "ODDDDDDDDDDO", ".OOOOOOOOOO.");
            Add("page", "O#0A0B0E W#FFF6E0 L#B8A888 F#D8C8A8",
                "OOOOOOOOO...", "OWWWWWWWOO..", "OWWWWWWWOFO.", "OWLLLLLWOFFO", "OWWWWWWWOOOO", "OWLLLLLLLLWO", "OWWWWWWWWWWO",
                "OWLLLLLLLLWO", "OWWWWWWWWWWO", "OWLLLLLLLLWO", "OWWWWWWWWWWO", "OWLLLLLWWWWO", "OWWWWWWWWWWO", "OOOOOOOOOOOO");
            Add("drop", "O#0B2A4B L#9AE4FF B#3EB0F0 D#1C70B8 W#FFFFFF",
                "....OO....", "...OLLO...", "...OLBO...", "..OLLBBO..", "..OLBBBO..", ".OLLBBBBO.", ".OWLBBBBO.", "OWLLBBBBDO", "OWLBBBBBDO", "OLLBBBBBDO", "OLBBBBBDDO", ".OBBBBDDO.", "..ODDDDO..", "...OOOO...");
            Add("leaf", "O#0A3A1E L#B8F070 G#5CD65C D#1FA040",
                ".........OOOO.", ".......OOLLLGO", ".....OOLLLGGGO", "....OLLLGGGGGO", "...OLLGGGGGGDO", "..OLLGGGGGGDO.", "..OLGGGGGGDDO.", ".OLGGGGGDDDO..",
                ".OLGGGGDDOO...", ".OGGGDDOO.....", "OGDDOOO.......", "OOO...........");
            Add("dumbbell", "O#1A1A2A L#FFB070 M#E0620E D#9A3A00 H#F4F4FF B#8A8AA8",
                "................", "................", "................", ".OOO........OOO.", "OLMDO......OLMDO", "OLMDOOOOOOOOLMDO", "OLMDHHHHHHHHLMDO", "OLMDBBBBBBBBLMDO",
                "OLMDOOOOOOOOLMDO", "OLMDO......OLMDO", ".OOO........OOO.");
            Add("flag", "O#1A1030 P#C8C8E0 Y#FFC020 H#FFF6B0 D#D89000",
                "OO..........", "OPOOOOOOO...", "OPYYYYYYYO..", "OPYHHYYYYYO.", "OPYHYYYYYYYO", "OPYYYYYYYYO.", "OPYYYYYDDO..", "OPODDDOO....",
                "OPO.........", "OPO.........", "OPO.........", "OPO.........", "OPO.........", "OPO.........", "OPO.........", "OOO.........");
            Add("stone", "O#1A1030 L#C8C8E0 M#8A8AA8 D#50506A",
                "..OOOOOO..", ".OLLLLMMO.", "OLLMMMMMDO", "OLMMMMMMDO", "OMMMMMMDDO", ".ODDDDDDO.", "..OOOOOO..");
            Add("bang", "O#3A0008 R#F03848 W#FFFFFF",
                ".OOOOOOO.", "ORRRWRRRO", "ORRRWRRRO", "ORRRWRRRO", "ORRRRRRRO", "ORRRWRRRO", ".OOOOOOO.", "...ORO...", "....O....");
            Add("spark", "W#FFFFFF Y#FFF080", "..Y..", "..W..", "YWWWY", "..W..", "..Y..");
            Add("star", "O#5A3200 H#FFF6B0 Y#FFC020 D#D89000",
                ".....O.....", "....OHO....", "....OHO....", "OOOOOHYOOOO", "OHHHHYYYYDO", ".OYYYYYYDO.", "..OYYYYYO..", "..OYYOYYO..", ".OYYO.OYDO.", ".OYO...ODO.", ".OO.....OO.");
            Add("gear", "O#0A0B0E L#F4F4FF M#C8C8E0 D#8A8AA8",
                "....OOOO....", ".OO.OLMO.OO.", ".OLOOLMOOMO.", "..OLLLMMMO..", "OOOLMOOMDOOO", "OLLMO..ODDDO", "OLMMO..ODDDO", "OOOMDOODDOOO",
                "..OMMDDDDO..", ".OMOODDOODO.", ".OO.OMDO.OO.", "....OOOO....");
            Add("tick", "O#0A0B0E W#FFFFFF",
                ".........OOO", "........OWWO", ".......OWWO.", "......OWWO..", ".OO..OWWO...", "OWWOOWWO....", "OWWWWWO.....", ".OWWWO......", "..OWO.......", "...O........");
            Add("down", "W#A8AEBC", "WWWWW", ".WWW.", "..W..");

            // Mood faces for the journal: 1 awful ... 5 great.
            string[][] mouths = { new[] { "OFFFMMFFDO", "OFFMFFMFDO" }, new[] { "OFFFFFMFDO", "OFFMMMFFDO" }, new[] { "OFFFFFFFDO", "OFFMMMMFDO" },
                                  new[] { "OFFMFFMFDO", "OFFFMMFFDO" }, new[] { "OFMFFFFMDO", "OFFMMMMFDO" } };
            string[] moodColors = { "F#F03848 D#A01830", "F#FF8A30 D#C05A10", "F#FFC020 D#D89000", "F#8AD84A D#4A9A20", "F#3CD8A0 D#1A9A6A" };
            for (int m = 0; m < 5; m++)
                Add("mood" + (m + 1), "O#1A1030 E#1A1030 M#1A1030 " + moodColors[m],
                    "..OOOOOO..", ".OFFFFFFO.", "OFFFFFFFDO", "OFFEFFEFDO", "OFFEFFEFDO", "OFFFFFFFDO", mouths[m][0], mouths[m][1], ".ODDDDDDO.", "..OOOOOO..");
            Add("cross", "O#0A0B0E W#F4F4FF", "OO...OO", "OWO.OWO", ".OWOWO.", "..OWO..", ".OWOWO.", "OWO.OWO", "OO...OO");
            Add("plus", "O#0A3A1E W#FFFFFF",
                "..OOO..", "..OWO..", "OOOWOOO", "OWWWWWO", "OOOWOOO", "..OWO..", "..OOO..");
        }

        public static BitmapSource Glove { get { return Get("glove"); } }
        public static BitmapSource Down { get { return Get("down"); } }
        public static BitmapSource Cross { get { return Get("cross"); } }
        public static BitmapSource Tick { get { return Get("tick"); } }
        public static BitmapSource Bolt { get { return Get("bolt"); } }
        public static BitmapSource Flame { get { return Get("flame"); } }
        public static BitmapSource Gear { get { return Get("gear"); } }
        public static BitmapSource Coin { get { return Get("coin"); } }
        public static BitmapSource Plus { get { return Get("plus"); } }

        public static bool Has(string name) { return defs.ContainsKey(name); }

        public static BitmapSource Get(string name)
        {
            BitmapSource b;
            if (cache.TryGetValue(name, out b)) return b;
            var d = defs[name];
            int h = d.Rows.Length, w = 0;
            foreach (var r in d.Rows) w = Math.Max(w, r.Length);
            var px = new uint[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < d.Rows[y].Length; x++)
                {
                    uint c;
                    if (d.Map.TryGetValue(d.Rows[y][x], out c)) px[y * w + x] = c;
                }
            b = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, w * 4);
            b.Freeze();
            cache[name] = b;
            return b;
        }

        // An Image showing the sprite at k screen pixels per art pixel.
        public static Image Img(string name, double k)
        {
            var src = Get(name);
            var img = new Image { Source = src, Width = src.PixelWidth * k, Height = src.PixelHeight * k, Stretch = Stretch.Fill, SnapsToDevicePixels = true };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
            return img;
        }

        public static void Set(Image img, string name, double k)
        {
            var src = Get(name);
            img.Source = src;
            img.Width = src.PixelWidth * k;
            img.Height = src.PixelHeight * k;
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
        }

        // Paints a sprite into a 32-bit pixel buffer (for the scene renderer).
        public static void Blit(uint[] dst, int dw, int dh, string name, int x0, int y0, bool flip)
        {
            var d = defs[name];
            int w = 0;
            foreach (var r in d.Rows) w = Math.Max(w, r.Length);
            for (int y = 0; y < d.Rows.Length; y++)
            {
                int ty = y0 + y;
                if (ty < 0 || ty >= dh) continue;
                var row = d.Rows[y];
                for (int x = 0; x < row.Length; x++)
                {
                    uint c;
                    if (!d.Map.TryGetValue(row[x], out c)) continue;
                    int tx = x0 + (flip ? w - 1 - x : x);
                    if (tx < 0 || tx >= dw) continue;
                    dst[ty * dw + tx] = c;
                }
            }
        }
    }
}

namespace Dailybolt
{
    // The quest check box: a sunken socket with a pale ring; ticked, it becomes a green
    // bevelled box with a white pixel tick that overshoots the box, and bumps in three
    // frames (big, small, settled).
    sealed class PixelCheck : Grid
    {
        readonly PixelFrame socket;
        readonly Image tick;
        readonly ScaleTransform bump = new ScaleTransform();
        Brush ring;
        bool on, hot;

        public PixelCheck(double size, double tickScale)
        {
            Width = size;
            Height = size;
            ClipToBounds = false;
            RenderTransformOrigin = new Point(0.5, 0.5);
            RenderTransform = bump;
            socket = new PixelFrame { Steps = 0 };
            Children.Add(socket);
            tick = Sprites.Img("tick", tickScale);
            tick.HorizontalAlignment = HorizontalAlignment.Center;
            tick.VerticalAlignment = VerticalAlignment.Center;
            tick.Margin = new Thickness(0, -tickScale * 3, -tickScale, tickScale * 3); // sits high and right, like a hand-drawn tick
            tick.Visibility = Visibility.Hidden;
            tick.IsHitTestVisible = false;
            Children.Add(tick);
            Apply();
        }

        public bool IsOn { get { return on; } }
        public Brush SocketFill { get { return socket.Fill; } }

        // The pale ring around an empty socket (priority colours it).
        public Brush Ring
        {
            get { return ring; }
            set { ring = value; Apply(); }
        }

        public bool Hot
        {
            get { return hot; }
            set { if (hot == value) return; hot = value; Apply(); }
        }

        public void SetOn(bool value, bool animate)
        {
            on = value;
            Apply();
            if (animate && value && SystemParameters.ClientAreaAnimation)
            {
                var a = new System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(360) };
                a.KeyFrames.Add(new System.Windows.Media.Animation.DiscreteDoubleKeyFrame(1.5, TimeSpan.Zero));
                a.KeyFrames.Add(new System.Windows.Media.Animation.DiscreteDoubleKeyFrame(0.85, TimeSpan.FromMilliseconds(120)));
                a.KeyFrames.Add(new System.Windows.Media.Animation.DiscreteDoubleKeyFrame(1, TimeSpan.FromMilliseconds(240)));
                bump.BeginAnimation(ScaleTransform.ScaleXProperty, a);
                bump.BeginAnimation(ScaleTransform.ScaleYProperty, a);
            }
        }

        void Apply()
        {
            if (on)
            {
                socket.Outline = (Brush)ThemeManager.Shared["White0"];
                socket.SetResourceReference(PixelFrame.LineProperty, "B.N0");
                socket.Fill = (Brush)ThemeManager.Shared["Leaf3"];
                socket.Light = (Brush)ThemeManager.Shared["Leaf5"];
                socket.Shade = (Brush)ThemeManager.Shared["Leaf2"];
                tick.Visibility = Visibility.Visible;
            }
            else
            {
                if (ring != null) socket.Outline = ring;
                else socket.Outline = (Brush)ThemeManager.Shared[hot ? "White0" : "White2"];
                socket.SetResourceReference(PixelFrame.LineProperty, "B.N0");
                socket.SetResourceReference(PixelFrame.FillProperty, hot ? "B.Hover" : "B.Surface");
                socket.Light = (Brush)ThemeManager.Shared["Black"];
                socket.SetResourceReference(PixelFrame.ShadeProperty, "B.Card");
                tick.Visibility = Visibility.Hidden;
            }
        }
    }
}
