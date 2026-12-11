using System;
using System.Collections.Generic;

namespace Dailybolt.Core
{
    public enum ScheduleKind { Daily = 0, Weekdays = 1, Weekly = 2 }

    // A habit and its history. All dates are day keys (see Days.Key): plain local calendar
    // dates, so streak math never depends on clocks, time zones or DST.
    public sealed class Habit
    {
        public const int MaxNameLength = 60;

        public long Id;
        public string Name = "";
        public string Icon = "flame";
        public int Color;
        public ScheduleKind Kind = ScheduleKind.Daily;
        public int DaysMask = 0x7F;      // bit 0 = Monday ... bit 6 = Sunday (Weekdays only)
        public int TimesPerWeek = 3;     // Weekly only
        public int ReminderMinutes = -1; // minutes after midnight, -1 = no reminder
        public bool Archived;
        public DateTime Created;         // first day the habit counts
        public DateTime Settled;         // days before this have had their missed days resolved
        public long After;               // habit stacking: done right after this habit (0 = none)

        public readonly SortedSet<DateTime> Checks = new SortedSet<DateTime>();
        public readonly SortedSet<DateTime> Freezes = new SortedSet<DateTime>();
        public readonly HashSet<DateTime> Awards = new HashSet<DateTime>(); // days that earned a freeze

        public static int DayBit(DateTime day)
        {
            return ((int)day.DayOfWeek + 6) % 7; // Monday = 0
        }

        // Does this day need a check-in to keep the streak? (Weekly habits are judged per week.)
        public bool IsDue(DateTime day)
        {
            if (day < Created) return false;
            switch (Kind)
            {
                case ScheduleKind.Weekdays: return (DaysMask & (1 << DayBit(day))) != 0;
                case ScheduleKind.Weekly: return false;
                default: return true;
            }
        }

        public bool CountsInWeeks { get { return Kind == ScheduleKind.Weekly; } }
    }

    // Outcome of a check-in toggle, for the UI to react to.
    public struct CheckResult
    {
        public bool Changed, Checked, FreezeEarned, FreezeRefunded;
        public int Streak;    // current streak after the change
        public int Milestone; // the milestone just reached, or 0
    }

    public struct FreezeUse
    {
        public long HabitId;
        public DateTime Day;
        public int Saved; // the streak it protected
    }

    public static class HabitMath
    {
        public static readonly int[] Milestones = { 3, 7, 14, 30, 50, 100, 365 };
        public const int MinStreakToFreeze = 3, FreezeEvery = 7, MaxFreezes = 3, EditableDays = 366;

        public static DateTime WeekStart(DateTime day)
        {
            return day.AddDays(-Habit.DayBit(day));
        }

        public static int ChecksInWeek(Habit h, DateTime weekStart)
        {
            return h.Checks.GetViewBetween(weekStart, weekStart.AddDays(6)).Count;
        }

        // Current streak (days, or weeks for weekly habits). Today never breaks it: until it
        // ends, today is "pending" and the streak carries on from yesterday.
        public static int Current(Habit h, DateTime today)
        {
            if (h.CountsInWeeks)
            {
                int weeks = 0;
                var ws = WeekStart(today);
                if (ChecksInWeek(h, ws) >= h.TimesPerWeek) weeks++;
                for (ws = ws.AddDays(-7); ws.AddDays(6) >= h.Created; ws = ws.AddDays(-7))
                {
                    if (ChecksInWeek(h, ws) >= h.TimesPerWeek) weeks++;
                    else break;
                }
                return weeks;
            }
            int run = h.Checks.Contains(today) ? 1 : 0;
            return run + RunBefore(h, today);
        }

        // Strict run of kept days ending the day before `day`: checks count, freezes bridge,
        // days that weren't due are skipped, and the first missed due day stops it.
        public static int RunBefore(Habit h, DateTime day)
        {
            int run = 0;
            for (var d = day.AddDays(-1); d >= h.Created; d = d.AddDays(-1))
            {
                if (h.Checks.Contains(d)) run++;
                else if (!h.Freezes.Contains(d) && h.IsDue(d)) break;
            }
            return run;
        }

        public static int Best(Habit h, DateTime today)
        {
            int best = 0, run = 0;
            if (h.CountsInWeeks)
            {
                for (var ws = WeekStart(h.Created); ws <= today; ws = ws.AddDays(7))
                {
                    if (ChecksInWeek(h, ws) >= h.TimesPerWeek) best = Math.Max(best, ++run);
                    else if (ws != WeekStart(today)) run = 0; // the current week is still pending
                }
                return best;
            }
            for (var d = h.Created; d <= today; d = d.AddDays(1))
            {
                if (h.Checks.Contains(d)) best = Math.Max(best, ++run);
                else if (h.Freezes.Contains(d) || !h.IsDue(d) || d == today) continue;
                else run = 0;
            }
            return best;
        }

        // Share of the last 30 days (or 13 weeks) that were kept. Today only counts once done.
        public static double Rate(Habit h, DateTime today)
        {
            int kept = 0, due = 0;
            if (h.CountsInWeeks)
            {
                var current = WeekStart(today);
                for (var ws = current.AddDays(-7 * 12); ws <= current; ws = ws.AddDays(7))
                {
                    if (ws.AddDays(6) < h.Created) continue;
                    bool met = ChecksInWeek(h, ws) >= h.TimesPerWeek;
                    if (ws == current && !met) continue;
                    due++;
                    if (met) kept++;
                }
            }
            else
            {
                for (var d = today.AddDays(-29); d <= today; d = d.AddDays(1))
                {
                    bool done = h.Checks.Contains(d);
                    if (!h.IsDue(d) && !done) continue;
                    if (d == today && !done) continue;
                    due++;
                    if (done || h.Freezes.Contains(d)) kept++;
                }
            }
            return due == 0 ? 0 : kept / (double)due;
        }

        // Due today and not yet done? Weekly habits are "due" while the week's target is unmet.
        public static bool NeedsToday(Habit h, DateTime today)
        {
            if (h.Archived || h.Checks.Contains(today)) return false;
            if (h.CountsInWeeks) return today >= h.Created && ChecksInWeek(h, WeekStart(today)) < h.TimesPerWeek;
            return h.IsDue(today);
        }

        public static string ScheduleText(Habit h)
        {
            switch (h.Kind)
            {
                case ScheduleKind.Weekly:
                    return h.TimesPerWeek + (h.TimesPerWeek == 1 ? " time a week" : " times a week");
                case ScheduleKind.Weekdays:
                    if (h.DaysMask == 0x1F) return "Weekdays";
                    if (h.DaysMask == 0x60) return "Weekends";
                    if (h.DaysMask == 0x7F) return "Every day";
                    var names = new List<string>();
                    string[] shortNames = { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };
                    for (int i = 0; i < 7; i++) if ((h.DaysMask & (1 << i)) != 0) names.Add(shortNames[i]);
                    return string.Join(" ", names.ToArray());
                default:
                    return "Every day";
            }
        }
    }

    public sealed class HabitStore
    {
        readonly List<Habit> habits = new List<Habit>();
        long nextId = 1;

        public int Freezes; // shared inventory of streak freezes
        public event Action Changed;

        public int Count { get { return habits.Count; } }
        public Habit this[int index] { get { return habits[index]; } }
        public List<Habit> Snapshot() { return new List<Habit>(habits); }

        public List<Habit> Active()
        {
            return habits.FindAll(h => !h.Archived);
        }

        // A freeze from outside the streak rules (bought with XP).
        public bool AddFreeze()
        {
            if (Freezes >= HabitMath.MaxFreezes) return false;
            Freezes++;
            Raise();
            return true;
        }

        public Habit Find(long id)
        {
            return habits.Find(h => h.Id == id);
        }

        public static string NormalizeName(string name)
        {
            string s = TodoStore.Normalize(name);
            return s.Length > Habit.MaxNameLength ? s.Substring(0, Habit.MaxNameLength).TrimEnd() : s;
        }

        public Habit Add(Habit h, DateTime today)
        {
            h.Name = NormalizeName(h.Name);
            if (h.Name.Length == 0) return null;
            h.Id = nextId++;
            if (h.Created == default(DateTime)) h.Created = today;
            h.Settled = today;
            Clamp(h);
            habits.Add(h);
            Raise();
            return h;
        }

        // Apply edits made to a habit's fields (name, icon, colour, schedule, reminder).
        public bool Update(Habit h)
        {
            if (!habits.Contains(h)) return false;
            string name = NormalizeName(h.Name);
            if (name.Length == 0) return false;
            h.Name = name;
            Clamp(h);
            Raise();
            return true;
        }

        static void Clamp(Habit h)
        {
            h.DaysMask &= 0x7F;
            if (h.Kind == ScheduleKind.Weekdays && h.DaysMask == 0) h.DaysMask = 0x7F;
            h.TimesPerWeek = Math.Max(1, Math.Min(7, h.TimesPerWeek));
            if (h.ReminderMinutes >= 24 * 60) h.ReminderMinutes = -1;
            if (h.Icon == null) h.Icon = "flame";
            if (h.After == h.Id || h.After < 0) h.After = 0;
        }

        public bool SetArchived(long id, bool archived)
        {
            var h = Find(id);
            if (h == null || h.Archived == archived) return false;
            h.Archived = archived;
            Raise();
            return true;
        }

        public bool Remove(long id)
        {
            int n = habits.RemoveAll(h => h.Id == id);
            if (n > 0) Raise();
            return n > 0;
        }

        public bool Move(long id, int newIndex)
        {
            int i = habits.FindIndex(x => x.Id == id);
            if (i < 0) return false;
            newIndex = Math.Max(0, Math.Min(habits.Count - 1, newIndex));
            if (i == newIndex) return false;
            var h = habits[i];
            habits.RemoveAt(i);
            habits.Insert(newIndex, h);
            Raise();
            return true;
        }

        // Check in (or undo) any day from a year ago up to today. Checking a day a freeze had
        // covered gives the freeze back. Reaching a multiple of 7 earns a freeze (once per day).
        public CheckResult Toggle(long id, DateTime day, DateTime today)
        {
            var r = new CheckResult();
            var h = Find(id);
            if (h == null || day > today || day < today.AddDays(-HabitMath.EditableDays)) return r;
            int before = HabitMath.Current(h, today);
            r.Changed = true;
            if (h.Checks.Remove(day))
            {
                r.Checked = false;
            }
            else
            {
                h.Checks.Add(day);
                r.Checked = true;
                if (day < h.Created) h.Created = day; // back-filling extends the habit's history
                if (h.Freezes.Remove(day) && Freezes < HabitMath.MaxFreezes)
                {
                    Freezes++;
                    r.FreezeRefunded = true;
                }
            }
            r.Streak = HabitMath.Current(h, today);
            if (r.Checked)
            {
                foreach (int m in HabitMath.Milestones)
                    if (before < m && r.Streak >= m) r.Milestone = m;
                // A freeze for every 7 days the streak crosses (a back-filled gap can jump 0 -> 13).
                // Weekly habits don't use freezes.
                if (!h.CountsInWeeks && r.Streak / HabitMath.FreezeEvery > before / HabitMath.FreezeEvery
                    && Freezes < HabitMath.MaxFreezes && h.Awards.Add(day))
                {
                    Freezes++;
                    r.FreezeEarned = true;
                }
            }
            Raise();
            return r;
        }

        // Resolve every missed due day before today, oldest first. A missed day uses a freeze
        // when one is available and the streak it would end is at least 3 long. Idempotent.
        public List<FreezeUse> Settle(DateTime today)
        {
            var used = new List<FreezeUse>();
            bool changed = false;
            foreach (var h in habits)
            {
                if (h.Settled >= today) continue;
                if (!h.Archived && !h.CountsInWeeks)
                {
                    var from = h.Settled < h.Created ? h.Created : h.Settled;
                    for (var d = from; d < today; d = d.AddDays(1))
                    {
                        if (!h.IsDue(d) || h.Checks.Contains(d) || h.Freezes.Contains(d)) continue;
                        int run = HabitMath.RunBefore(h, d);
                        if (run >= HabitMath.MinStreakToFreeze && Freezes > 0)
                        {
                            h.Freezes.Add(d);
                            Freezes--;
                            used.Add(new FreezeUse { HabitId = h.Id, Day = d, Saved = run });
                        }
                    }
                }
                h.Settled = today;
                changed = true;
            }
            if (changed) Raise();
            return used;
        }

        public void Load(IEnumerable<Habit> source, int freezes)
        {
            habits.Clear();
            nextId = 1;
            foreach (var h in source)
            {
                if (h == null || h.Id <= 0 || Find(h.Id) != null) continue;
                h.Name = NormalizeName(h.Name);
                if (h.Name.Length == 0) continue;
                Clamp(h);
                habits.Add(h);
                if (h.Id >= nextId) nextId = h.Id + 1;
            }
            Freezes = Math.Max(0, Math.Min(HabitMath.MaxFreezes, freezes));
            Raise();
        }

        void Raise()
        {
            var e = Changed;
            if (e != null) e();
        }
    }

    // When the next habit reminder is due, so a single timer can sleep until exactly then.
    public static class Reminders
    {
        public static DateTime? Next(IEnumerable<Habit> habits, DateTime nowLocal)
        {
            DateTime? best = null;
            var today = Days.Key(nowLocal);
            foreach (var h in habits)
            {
                if (h.Archived || h.ReminderMinutes < 0) continue;
                for (int ahead = 0; ahead < 8; ahead++)
                {
                    var day = today.AddDays(ahead);
                    var at = day.AddMinutes(h.ReminderMinutes);
                    if (h.ReminderMinutes < Days.BoundaryHour * 60) at = at.AddDays(1); // e.g. 1 am belongs to the night after
                    if (at <= nowLocal) continue;
                    if (ahead == 0 && !HabitMath.NeedsToday(h, day)) continue;
                    if (ahead > 0 && !h.CountsInWeeks && !h.IsDue(day)) continue;
                    if (best == null || at < best.Value) best = at;
                    break;
                }
            }
            return best;
        }

        // Habits whose reminder time has passed today and that still need doing.
        public static List<Habit> Due(IEnumerable<Habit> habits, DateTime nowLocal)
        {
            var list = new List<Habit>();
            var today = Days.Key(nowLocal);
            foreach (var h in habits)
            {
                if (h.Archived || h.ReminderMinutes < 0 || !HabitMath.NeedsToday(h, today)) continue;
                var at = today.AddMinutes(h.ReminderMinutes);
                if (h.ReminderMinutes < Days.BoundaryHour * 60) at = at.AddDays(1);
                if (at <= nowLocal) list.Add(h);
            }
            return list;
        }
    }
}
