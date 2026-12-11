using System;
using System.Globalization;

namespace Dailybolt.Core
{
    public static class TimeFormat
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static long CeilSeconds(long ms)
        {
            return ms <= 0 ? 0 : (ms + 999) / 1000;
        }

        // Compact label that fits inside the dot: "4:59", "59:59", "1h05".
        public static string Dot(long ms)
        {
            long s = CeilSeconds(ms);
            if (s < 3600) return (s / 60).ToString(Inv) + ":" + (s % 60).ToString("00", Inv);
            return (s / 3600).ToString(Inv) + "h" + ((s % 3600) / 60).ToString("00", Inv);
        }

        // Fits in half a dot: "45s", "5m", "2h" (rounded up so it never reads 0 early).
        public static string Compact(long ms)
        {
            long s = CeilSeconds(ms);
            if (s < 60) return s.ToString(Inv) + "s";
            if (s < 3600) return ((s + 59) / 60).ToString(Inv) + "m";
            return ((s + 3599) / 3600).ToString(Inv) + "h";
        }

        // Full clock: "4:59" or "1:05:09".
        public static string Clock(long ms)
        {
            long s = CeilSeconds(ms);
            if (s < 3600) return (s / 60).ToString(Inv) + ":" + (s % 60).ToString("00", Inv);
            return (s / 3600).ToString(Inv) + ":" + ((s % 3600) / 60).ToString("00", Inv) + ":" + (s % 60).ToString("00", Inv);
        }

        // Human label: "45 sec", "5 min", "1 hr", "1 hr 30 min".
        public static string Human(long ms)
        {
            long s = CeilSeconds(ms);
            long h = s / 3600, m = (s % 3600) / 60, sec = s % 60;
            if (h == 0 && m == 0) return sec.ToString(Inv) + " sec";
            string r = "";
            if (h > 0) r = h.ToString(Inv) + " hr";
            if (m > 0) r += (r.Length > 0 ? " " : "") + m.ToString(Inv) + " min";
            if (h == 0 && sec > 0) r += " " + sec.ToString(Inv) + " sec";
            return r;
        }

        public static int ClampPart(int value, int max)
        {
            return value < 0 ? 0 : (value > max ? max : value);
        }

        public static long FromParts(int hours, int minutes, int seconds)
        {
            return ((long)ClampPart(hours, 23) * 3600 + ClampPart(minutes, 59) * 60 + ClampPart(seconds, 59)) * 1000;
        }

        // Parses a non-negative integer field; empty or garbage yields 0, huge values clamp.
        public static int ParsePart(string text, int max)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            long v = 0;
            foreach (char c in text.Trim())
            {
                if (c < '0' || c > '9') return 0;
                v = v * 10 + (c - '0');
                if (v > max) return max;
            }
            return (int)v;
        }
    }
}
