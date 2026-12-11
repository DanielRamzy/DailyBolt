using System;

namespace Dailybolt.Core
{
    public sealed class ThemeColors
    {
        // The window ramp, darkest to lightest: N0 outline, N1 sunken, N3 window fill, N5 bevel light, N6 soft text.
        public uint[] Ramp;
        public uint Card, Surface, Hover, Text, Muted, Border, Dim, Danger;
        public uint App;
        // Fixed meanings: streaks (fire), progress and done (leaf), freezes (ice).
        public uint Streak, Progress, Freeze;
    }

    // The 16-bit world: flat slate windows (or another window colour) with a black outline,
    // a white line and a 3 px bevel lit from the top-left. Every colour belongs to a ramp.
    public static class Palette
    {
        // Kept so old save files keep their value; the 16-bit look has no accent picker.
        public const int AccentCount = 6;
        public static readonly string[] AccentNames = { "Enamel blue", "Signal red", "Forest", "Ochre", "Plum", "Graphite" };
        static readonly uint[] accents = { 0xFF2F5BE0, 0xFFD0342C, 0xFF1F7A4D, 0xFFE0A100, 0xFF8E3FB8, 0xFF3F4654 };
        public static uint Accent(int i) { return accents[i < 0 || i >= AccentCount ? 0 : i]; }

        public const int WindowCount = 7;
        public static readonly string[] WindowNames = { "Slate", "Blue", "Purple", "Forest", "Teal", "Crimson", "Wood" };
        static readonly uint[][] windows =
        {
            new uint[] { 0xFF0A0B0E, 0xFF131418, 0xFF1E2028, 0xFF2C2F3A, 0xFF40444F, 0xFF5E6370, 0xFFA8AEBC },
            new uint[] { 0xFF070A1C, 0xFF0B0E2A, 0xFF141B4D, 0xFF1F2C7A, 0xFF2E45B0, 0xFF4A6FE0, 0xFF8FB0FF },
            new uint[] { 0xFF0E0717, 0xFF170B26, 0xFF2A1446, 0xFF3F1F6E, 0xFF5A2FA0, 0xFF8150D0, 0xFFBFA0F8 },
            new uint[] { 0xFF04120C, 0xFF082016, 0xFF0F3424, 0xFF174D35, 0xFF22704A, 0xFF3A9C66, 0xFF8FD8A8 },
            new uint[] { 0xFF03121A, 0xFF06202A, 0xFF0C3742, 0xFF13525F, 0xFF1D7684, 0xFF33A0AE, 0xFF8FDCE4 },
            new uint[] { 0xFF16050A, 0xFF240812, 0xFF40101E, 0xFF661A2C, 0xFF922640, 0xFFC04058, 0xFFF098A8 },
            new uint[] { 0xFF120A04, 0xFF1E1208, 0xFF352010, 0xFF52331A, 0xFF764B26, 0xFFA06C3A, 0xFFE0B888 },
        };

        public static uint[] Window(int i) { return windows[i < 0 || i >= WindowCount ? 0 : i]; }

        // Fixed ramps (light to dark where it matters): gold = XP and wins, leaf = done, fire = streaks,
        // ice = freezes, ruby = overdue, white = lettering.
        public const uint Gold6 = 0xFFFFFBD0, Gold5 = 0xFFFFE680, Gold4 = 0xFFFFC020, Gold3 = 0xFFD89000, Gold2 = 0xFF9A5A00, Gold1 = 0xFF5A3200;
        public const uint Leaf5 = 0xFFB8F070, Leaf4 = 0xFF5CD65C, Leaf3 = 0xFF1FA040, Leaf2 = 0xFF116B2E, Leaf1 = 0xFF0A3A1E;
        public const uint Fire5 = 0xFFFFB830, Fire4 = 0xFFFF7A10, Fire3 = 0xFFE04000, Fire2 = 0xFFA01800, Fire1 = 0xFF5A0A00;
        public const uint Ice5 = 0xFFE8FBFF, Ice4 = 0xFF9AE4FF, Ice3 = 0xFF3EB0F0, Ice2 = 0xFF1C70B8, Ice1 = 0xFF0B2A4B;
        public const uint Ruby4 = 0xFFFF8890, Ruby3 = 0xFFF03848, Ruby2 = 0xFFB01828, Ruby1 = 0xFF3A0008;
        public const uint White0 = 0xFFF4F4FF, White1 = 0xFFC8C8E0, White2 = 0xFF8A8AA8;

        // Gold: XP, the bolt, finished stops, the selected option.
        public const uint Signal = Gold4;
        public const uint SignalForeground = 0xFF0A0B0E;
        const uint Ink = 0xFF0A0B0E;

        // White or ink, whichever reads better on this colour.
        public static uint ForegroundOn(uint argb)
        {
            return Contrast(argb, 0xFFFFFFFF) >= Contrast(argb, Ink) ? 0xFFFFFFFF : Ink;
        }

        public static double Luminance(uint argb)
        {
            return 0.2126 * Lin((argb >> 16) & 0xFF) + 0.7152 * Lin((argb >> 8) & 0xFF) + 0.0722 * Lin(argb & 0xFF);
        }

        static double Lin(uint c)
        {
            double v = c / 255.0;
            return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        }

        public static double Contrast(uint a, uint b)
        {
            double la = Luminance(a), lb = Luminance(b);
            return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
        }

        // Linear mix of two opaque colours; t = share of b.
        public static uint Mix(uint a, uint b, double t)
        {
            uint r = (uint)Math.Round(((a >> 16) & 0xFF) * (1 - t) + ((b >> 16) & 0xFF) * t);
            uint g = (uint)Math.Round(((a >> 8) & 0xFF) * (1 - t) + ((b >> 8) & 0xFF) * t);
            uint bl = (uint)Math.Round((a & 0xFF) * (1 - t) + (b & 0xFF) * t);
            return 0xFF000000 | (r << 16) | (g << 8) | bl;
        }

        public static uint WithAlpha(uint argb, byte alpha)
        {
            return (argb & 0x00FFFFFF) | ((uint)alpha << 24);
        }

        // Every text colour here keeps 4.5:1 on the window fill and the sunken fill.
        public static ThemeColors For(int window)
        {
            var r = Window(window);
            return new ThemeColors
            {
                Ramp = r,
                Card = r[3], Surface = r[1], Hover = r[4], Text = White0, Muted = r[6], Border = r[0],
                Dim = WithAlpha(r[0], 0xB0), Danger = Legible(Ruby4, 0xFFFFB0B8, r), App = r[0],
                Streak = Legible(Fire4, Fire5, r), Progress = Legible(Leaf4, Leaf5, r), Freeze = Legible(Ice3, Ice4, r),
            };
        }

        // The usual colour, or its lighter step on the lighter windows (Forest, Teal) where it would blur.
        static uint Legible(uint c, uint lighter, uint[] r)
        {
            return Contrast(c, r[3]) >= 4.5 && Contrast(c, r[1]) >= 4.5 ? c : lighter;
        }
    }
}
