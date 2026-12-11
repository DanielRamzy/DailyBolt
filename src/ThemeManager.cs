using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Dailybolt.Core;

namespace Dailybolt
{
    // Owns the theme brushes, which live (with Theme.xaml's styles) in one Shared dictionary
    // merged into each window and popup; everything references them via DynamicResource.
    //
    // WPF freezes brushes it resolves through styles/templates, and a frozen brush can't be
    // recoloured. A brush that carries an animation can't be frozen, so each one is born with
    // a zero-length animation and stays live: a theme change then just animates the same
    // brushes in place (no resource swap, no tree-wide re-resolve) and the whole UI cross-fades.
    static class ThemeManager
    {
        static readonly Dictionary<string, SolidColorBrush> brushes = new Dictionary<string, SolidColorBrush>();
        static Dictionary<string, Color> targets;
        static ResourceDictionary appResources;

        public static ResourceDictionary Shared { get; private set; }

        // Raised after the target colours change (for the few visuals that need frozen copies).
        public static event Action Changed;

        public static void Init(ResourceDictionary app, Settings s)
        {
            appResources = app;
            targets = Targets(s);
            Shared = new ResourceDictionary();
            foreach (var kv in targets)
            {
                var b = new SolidColorBrush(kv.Value);
                b.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(kv.Value, new Duration(TimeSpan.Zero)));
                brushes[kv.Key] = b;
                Shared[kv.Key] = b;
            }
            Shared.MergedDictionaries.Add((ResourceDictionary)Application.LoadComponent(new Uri("/Dailybolt;component/Theme.xaml", UriKind.Relative)));
            WriteSnapshots();
        }

        // Call before InitializeComponent so the element resolves the live brushes from the start.
        public static void Attach(ResourceDictionary scope)
        {
            scope.MergedDictionaries.Add(Shared);
        }

        public static Style Style(string key)
        {
            return (Style)Shared[key];
        }

        // The colour a key is heading to (or sits at). Use this for anything WPF will freeze,
        // e.g. text decorations: never hand out the live brushes there.
        public static Color Target(string key)
        {
            return targets[key];
        }

        public static void Apply(Settings s, bool animate)
        {
            targets = Targets(s);
            var duration = new Duration(TimeSpan.FromMilliseconds(animate ? 280 : 0));
            foreach (var kv in targets)
            {
                // 16-bit palette swap: three hard steps from the current colour, no smooth fade.
                // Starts from the current (possibly mid-swap) colour; never clear the animation.
                var brush = brushes[kv.Key];
                if (!animate) { brush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(kv.Value, duration)); continue; }
                Color from = brush.Color, to = kv.Value;
                var a = new ColorAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(240) };
                a.KeyFrames.Add(new DiscreteColorKeyFrame(Lerp(from, to, 1 / 3.0), TimeSpan.Zero));
                a.KeyFrames.Add(new DiscreteColorKeyFrame(Lerp(from, to, 2 / 3.0), TimeSpan.FromMilliseconds(80)));
                a.KeyFrames.Add(new DiscreteColorKeyFrame(to, TimeSpan.FromMilliseconds(160)));
                brush.BeginAnimation(SolidColorBrush.ColorProperty, a);
            }
            WriteSnapshots();
            var h = Changed;
            if (h != null) h();
        }

        static Color Lerp(Color a, Color b, double t)
        {
            return Color.FromArgb((byte)(a.A + (b.A - a.A) * t), (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
        }

        static void WriteSnapshots()
        {
            foreach (var kv in targets)
            {
                var snapshot = new SolidColorBrush(kv.Value);
                snapshot.Freeze();
                appResources[kv.Key] = snapshot;
            }
        }

        public static SolidColorBrush Brush(string key)
        {
            return brushes[key];
        }

        public static Color C(uint argb)
        {
            return Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);
        }

        static Dictionary<string, Color> Targets(Settings s)
        {
            var t = Palette.For(s.Window);
            var r = t.Ramp;
            var d = new Dictionary<string, Color>
            {
                // The side windows use the same ramp as every other window.
                { "B.Rail", C(r[3]) },
                { "B.RailText", C(Palette.White0) },
                { "B.RailMuted", C(r[6]) },
                { "B.RailHover", C(r[4]) },
                { "B.RailSel", C(r[1]) },
                { "B.RailLine", C(r[0]) },
                { "B.Brand", C(r[1]) },
                { "B.BrandFg", C(Palette.White0) },
                { "B.Signal", C(Palette.Signal) },
                { "B.SignalFg", C(Palette.SignalForeground) },
                { "B.Card", C(t.Card) },
                { "B.Surface", C(t.Surface) },
                { "B.Hover", C(t.Hover) },
                { "B.Text", C(t.Text) },
                { "B.Muted", C(t.Muted) },
                { "B.Border", C(t.Border) },
                { "B.Dim", C(t.Dim) },
                { "B.Danger", C(t.Danger) },
                { "B.App", C(t.App) },
                { "B.Streak", C(t.Streak) },
                { "B.StreakSoft", C(Palette.WithAlpha(t.Streak, 0x2E)) },
                { "B.Progress", C(t.Progress) },
                { "B.ProgressSoft", C(Palette.WithAlpha(t.Progress, 0x2E)) },
                { "B.Freeze", C(t.Freeze) },
                // Gold is the "accent": primary buttons, the selected option, links.
                { "B.Accent", C(Palette.Gold4) },
                { "B.AccentText", C(Palette.Gold4) },
                { "B.AccentFg", C(Palette.SignalForeground) },
                { "B.AccentSoft", C(Palette.WithAlpha(Palette.Gold4, 0x2E)) },
                // Window bevel: light from the top-left, shade bottom-right, and the row divider.
                { "B.Light", C(r[5]) },
                { "B.Shade", C(r[1]) },
                { "B.Deep", C(r[2]) },
                { "B.Rule", C(Palette.WithAlpha(r[0], 0x5A)) },
            };
            for (int i = 0; i < 7; i++) d["B.N" + i] = C(r[i]);
            return d;
        }
    }
}
