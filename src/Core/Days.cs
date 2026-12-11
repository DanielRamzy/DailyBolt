using System;
using System.Collections.Generic;

namespace Dailybolt.Core
{
    // Calendar days as people live them: a day runs 4:00 am to 4:00 am local time, so a 1 am
    // check-in still counts for the night before. Everything is keyed by local calendar date,
    // never by elapsed hours, so time zones and DST shifts can't move a day.
    public static class Days
    {
        public const int BoundaryHour = 4;

        public static DateTime Key(DateTime local)
        {
            return local.AddHours(-BoundaryHour).Date;
        }

        public static DateTime KeyUtc(DateTime utc, TimeZoneInfo zone)
        {
            return Key(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zone));
        }

        // Tasks completed on each of the last `n` days, oldest first, the last entry being today.
        public static int[] CompletedPerDay(IEnumerable<TodoItem> items, DateTime nowUtc, TimeZoneInfo zone, int n)
        {
            var counts = new int[n];
            var today = KeyUtc(nowUtc, zone);
            foreach (var t in items)
            {
                if (!t.Done || t.CompletedUtc == default(DateTime)) continue;
                int index = (int)(KeyUtc(t.CompletedUtc, zone) - today).TotalDays + n - 1;
                if (index >= 0 && index < n) counts[index]++;
            }
            return counts;
        }

        public static string Greeting(DateTime local)
        {
            int h = local.Hour;
            if (h >= 5 && h < 12) return "Good morning";
            if (h >= 12 && h < 17) return "Good afternoon";
            if (h >= 17 && h < 22) return "Good evening";
            return "Late shift";
        }

        // Habits come first: a streak on the line beats a to-do. Null when no habit needs today.
        public static string HabitNudge(int habitsLeft, int longestAtRisk)
        {
            if (habitsLeft <= 0) return null;
            string habits = habitsLeft + (habitsLeft == 1 ? " habit" : " habits");
            if (longestAtRisk >= 2) return habits + " left to keep your " + longestAtRisk + "-day streak alive!";
            return habits + " to check in today. Every streak starts with day one.";
        }

        // Tasks that slipped past their day come next. Null when nothing is overdue.
        public static string OverdueNudge(int overdue)
        {
            if (overdue <= 0) return null;
            return overdue == 1 ? "1 task is overdue. Clear it first and the rest feels lighter."
                                : overdue + " tasks are overdue. Clear one first and the rest feels lighter.";
        }

        // One short, honest line that points at the next useful thing to do.
        public static string Nudge(int remaining, int doneToday)
        {
            if (remaining == 0 && doneToday == 0) return "A clean slate. Add one thing worth doing today.";
            if (remaining == 0) return doneToday + (doneToday == 1 ? " task" : " tasks") + " done and nothing left. Take the win.";
            if (doneToday == 0) return remaining + (remaining == 1 ? " task" : " tasks") + " waiting. Knock out the first one to get rolling.";
            return doneToday + " done today, " + remaining + " to go. Keep the momentum.";
        }
    }
}
