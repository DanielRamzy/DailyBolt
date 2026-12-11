using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Dailybolt.Core
{
    // ---------- focus ----------

    // One finished focus block. TaskText keeps the name if the task is deleted later.
    public sealed class FocusSession
    {
        public DateTime StartUtc;
        public int Minutes;
        public long TaskId;
        public string TaskText = "";
    }

    public enum FocusMode { Idle = 0, Focus = 1, Break = 2 }

    // The Pomodoro in progress: a focus block, then a break. Wall-clock based like the dot's timer.
    public sealed class FocusRun
    {
        public FocusMode Mode;
        public long TaskId;
        public DateTime StartUtc; // when the current block began
        public readonly CountdownTimer Clock = new CountdownTimer();

        public bool Active { get { return Mode != FocusMode.Idle; } }
        public bool Running { get { return Mode != FocusMode.Idle && Clock.Phase == TimerPhase.Running; } }
        public bool Paused { get { return Mode != FocusMode.Idle && Clock.Phase == TimerPhase.Paused; } }

        public void Start(FocusMode mode, long taskId, int minutes, DateTime nowUtc)
        {
            Mode = mode;
            TaskId = taskId;
            StartUtc = nowUtc;
            Clock.Start(1, Math.Max(1, minutes) * 60000L, nowUtc);
        }

        public void Stop()
        {
            Mode = FocusMode.Idle;
            TaskId = 0;
            Clock.Stop();
        }

        // Whole minutes of focus so far (paused time doesn't count).
        public int MinutesDone(DateTime nowUtc)
        {
            if (Mode != FocusMode.Focus) return 0;
            return (int)((Clock.DurationMs - Clock.RemainingMs(nowUtc)) / 60000);
        }
    }

    public static class FocusRules
    {
        public const int DailyXpCap = 120; // 1 XP a minute, up to two hours a day
        public static readonly int[] Lengths = { 15, 25, 50 };
        public static readonly int[] Breaks = { 5, 10, 15 };

        public static int MinutesOn(AppState s, DateTime day, TimeZoneInfo zone)
        {
            int n = 0;
            foreach (var f in s.Focus) if (Days.KeyUtc(f.StartUtc, zone) == day) n += f.Minutes;
            return n;
        }

        public static int TotalMinutes(AppState s)
        {
            int n = 0;
            foreach (var f in s.Focus) n += f.Minutes;
            return n;
        }

        // Ends the focus block now and logs what was done (a minute or more). Returns the log line.
        public static FocusSession Finish(AppState s, DateTime nowUtc)
        {
            var run = s.Pomo;
            if (run.Mode != FocusMode.Focus) return null;
            int minutes = run.MinutesDone(nowUtc);
            if (run.Clock.Phase == TimerPhase.Finished) minutes = (int)(run.Clock.DurationMs / 60000);
            FocusSession done = null;
            if (minutes >= 1)
            {
                var task = s.Tasks.Find(run.TaskId);
                done = new FocusSession { StartUtc = run.StartUtc, Minutes = minutes, TaskId = task != null ? task.Id : 0, TaskText = task != null ? task.Text : "" };
                s.Focus.Add(done);
            }
            run.Stop();
            return done;
        }

        // When the clock runs out: a focus block is logged and the break starts; a break ends.
        // Returns the mode that just finished (Idle if nothing did).
        public static FocusMode Advance(AppState s, DateTime nowUtc, int breakMinutes)
        {
            var run = s.Pomo;
            if (!run.Active) return FocusMode.Idle;
            if (run.Clock.Phase == TimerPhase.Running) run.Clock.Update(nowUtc);
            if (run.Clock.Phase != TimerPhase.Finished) return FocusMode.Idle;
            var was = run.Mode;
            if (was == FocusMode.Focus)
            {
                long task = run.TaskId;
                var end = run.StartUtc.AddMilliseconds(run.Clock.DurationMs);
                Finish(s, nowUtc);
                // A break that would already be over (the app was closed) is skipped.
                if (nowUtc < end.AddMinutes(breakMinutes)) { run.Start(FocusMode.Break, task, breakMinutes, end); run.Clock.Update(nowUtc); }
            }
            else run.Stop();
            return was;
        }
    }

    // ---------- journal ----------

    // One line and a mood (1 awful ... 5 great, 0 none) for a day.
    public sealed class JournalEntry
    {
        public DateTime Day;
        public int Mood;
        public string Line = "";
    }

    public static class Journal
    {
        public const int MaxLine = 200;
        public static readonly string[] MoodNames = { "", "Awful", "Low", "Okay", "Good", "Great" };

        // Sets the day's mood and/or line; an entry with neither is removed. Returns true if it changed.
        public static bool Set(AppState s, DateTime day, int mood, string line)
        {
            line = TodoStore.Normalize(line ?? "");
            if (line.Length > MaxLine) line = line.Substring(0, MaxLine).TrimEnd();
            mood = Math.Max(0, Math.Min(5, mood));
            JournalEntry e;
            s.Journal.TryGetValue(day, out e);
            if (mood == 0 && line.Length == 0) return e != null && s.Journal.Remove(day);
            if (e != null && e.Mood == mood && e.Line == line) return false;
            s.Journal[day] = new JournalEntry { Day = day, Mood = mood, Line = line };
            return true;
        }
    }

    // ---------- stats ----------

    public sealed class DayStats
    {
        public DateTime Day;
        public int Tasks, Checks, Focus, Xp, Mood;
        public int Things { get { return Tasks + Checks; } }
    }

    public static class Stats
    {
        // Per-day counts for from..to, from the XP ledger (so deleted tasks still count),
        // the focus log and the journal.
        public static List<DayStats> Range(AppState s, DateTime from, DateTime to, TimeZoneInfo zone)
        {
            var list = new List<DayStats>();
            var at = new Dictionary<DateTime, DayStats>();
            for (var d = from; d <= to; d = d.AddDays(1))
            {
                var x = new DayStats { Day = d };
                JournalEntry j;
                if (s.Journal.TryGetValue(d, out j)) x.Mood = j.Mood;
                list.Add(x);
                at[d] = x;
            }
            foreach (var e in s.Game.Ledger)
            {
                if (e.Utc.Ticks == 0) continue;
                DayStats x;
                if (!at.TryGetValue(Days.KeyUtc(e.Utc, zone), out x)) continue;
                if (e.Kind == XpKind.Task) x.Tasks++;
                if (e.Kind == XpKind.Habit) x.Checks++;
                if (e.Amount > 0 && e.Kind != XpKind.Spend) x.Xp += e.Amount;
            }
            foreach (var f in s.Focus)
            {
                DayStats x;
                if (at.TryGetValue(Days.KeyUtc(f.StartUtc, zone), out x)) x.Focus += f.Minutes;
            }
            return list;
        }

        public static DayStats Sum(List<DayStats> days)
        {
            var t = new DayStats();
            int moods = 0, moodSum = 0;
            foreach (var d in days)
            {
                t.Tasks += d.Tasks; t.Checks += d.Checks; t.Focus += d.Focus; t.Xp += d.Xp;
                if (d.Mood > 0) { moods++; moodSum += d.Mood; }
            }
            t.Mood = moods == 0 ? 0 : (int)Math.Round(moodSum / (double)moods);
            return t;
        }

        // The day with the most XP earned (the latest one on a tie). Null before anything's done.
        public static DayStats BestDay(AppState s, TimeZoneInfo zone)
        {
            DateTime first = DateTime.MaxValue, last = DateTime.MinValue;
            foreach (var e in s.Game.Ledger)
            {
                if (e.Utc.Ticks == 0 || e.Amount <= 0) continue;
                var d = Days.KeyUtc(e.Utc, zone);
                if (d < first) first = d;
                if (d > last) last = d;
            }
            if (first == DateTime.MaxValue) return null;
            DayStats best = null;
            foreach (var d in Range(s, first, last, zone))
                if (d.Xp > 0 && (best == null || d.Xp >= best.Xp)) best = d;
            return best;
        }
    }

    // ---------- weekly review ----------

    public sealed class WeekReview
    {
        public DateTime Start;
        public DayStats Week, Last, Best;
        public int PerfectDays;
        public readonly List<string> Wins = new List<string>();
        public readonly List<KeyValuePair<Habit, int>> Streaks = new List<KeyValuePair<Habit, int>>();
        public string Suggestion = "";
    }

    public static class Review
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        // Monday to Sunday containing `weekStart`, judged up to `today` if the week isn't over.
        public static WeekReview For(AppState s, DateTime weekStart, DateTime today, TimeZoneInfo zone)
        {
            var r = new WeekReview { Start = weekStart };
            var end = weekStart.AddDays(6);
            var upTo = end < today ? end : today;
            var days = Stats.Range(s, weekStart, end, zone);
            r.Week = Stats.Sum(days);
            r.Last = Stats.Sum(Stats.Range(s, weekStart.AddDays(-7), weekStart.AddDays(-1), zone));
            foreach (var d in days) if (d.Xp > 0 && (r.Best == null || d.Xp > r.Best.Xp)) r.Best = d;
            foreach (var e in s.Game.Ledger)
                if (e.Kind == XpKind.Perfect && e.Source.Length == 9)
                {
                    var d = DateTime.ParseExact(e.Source.Substring(1), "yyyyMMdd", Inv);
                    if (d >= weekStart && d <= end) r.PerfectDays++;
                }

            // Streaks still alive at the end of the week, longest first.
            Habit weakest = null;
            double weakRate = 2;
            int weakDone = 0, weakDue = 0;
            foreach (var h in s.Habits.Active())
            {
                if (h.Created > upTo) continue;
                int cur = HabitMath.Current(h, upTo);
                if (cur >= 2) r.Streaks.Add(new KeyValuePair<Habit, int>(h, cur));
                int done = 0, due = 0;
                if (h.CountsInWeeks) { due = h.TimesPerWeek; done = Math.Min(due, HabitMath.ChecksInWeek(h, weekStart)); }
                else
                    for (var d = weekStart; d <= upTo; d = d.AddDays(1))
                    {
                        if (d < h.Created || !h.IsDue(d)) continue;
                        if (d == today && !h.Checks.Contains(d)) continue; // today isn't missed yet
                        due++;
                        if (h.Checks.Contains(d) || h.Freezes.Contains(d)) done++;
                    }
                if (due == 0) continue;
                double rate = done / (double)due;
                if (rate < weakRate) { weakRate = rate; weakest = h; weakDone = done; weakDue = due; }
            }
            r.Streaks.Sort((a, b) => b.Value.CompareTo(a.Value));

            // What went well, in plain words.
            var w = r.Week;
            if (w.Tasks > 0) r.Wins.Add("You cleared " + Count(w.Tasks, "task") + More(w.Tasks, r.Last.Tasks) + ".");
            if (w.Checks > 0) r.Wins.Add(Count(w.Checks, "habit check-in") + More(w.Checks, r.Last.Checks) + ".");
            if (r.PerfectDays > 0) r.Wins.Add(Count(r.PerfectDays, "perfect day") + ": every habit done.");
            if (w.Focus > 0) r.Wins.Add(Minutes(w.Focus) + " of focus" + More(w.Focus, r.Last.Focus, " min") + ".");
            if (r.Streaks.Count > 0) r.Wins.Add("Your " + r.Streaks[0].Key.Name + " streak is at " + r.Streaks[0].Value + (r.Streaks[0].Key.CountsInWeeks ? " weeks." : " days."));
            if (r.Wins.Count == 0) r.Wins.Add("A quiet week. Next week is a fresh start.");

            // One thing to aim at next week.
            int overdue = 0;
            foreach (var t in s.Tasks.Snapshot()) if (!t.Done && t.HasDue && t.Due < today) overdue++;
            if (weakest != null && weakRate < 1)
            {
                Habit anchor = null;
                foreach (var kv in r.Streaks) if (kv.Key != weakest && !kv.Key.CountsInWeeks) { anchor = kv.Key; break; }
                r.Suggestion = weakest.Name + ": " + weakDone + " of " + weakDue + " this week. "
                    + (anchor != null ? "Try doing it right after " + anchor.Name + "." : "Give it a set time each day.");
            }
            else if (overdue > 0) r.Suggestion = "Clear the " + Count(overdue, "overdue task") + " first thing Monday.";
            else if (s.Habits.Active().Count == 0) r.Suggestion = "Start one small habit. Two minutes a day is enough.";
            else r.Suggestion = "Everything held. Raise the bar: a longer focus block or one new habit.";
            return r;
        }

        static string Count(int n, string what) { return n.ToString("N0", Inv) + " " + what + (n == 1 ? "" : "s"); }

        static string More(int now, int before) { return More(now, before, ""); }

        static string More(int now, int before, string unit)
        {
            if (before <= 0 || now <= before) return "";
            return ", " + (now - before).ToString("N0", Inv) + unit + " more than last week";
        }

        public static string Minutes(int min)
        {
            if (min < 60) return min + " min";
            return (min / 60) + " h" + (min % 60 > 0 ? " " + (min % 60) + " min" : "");
        }
    }

    // ---------- habit stacking ----------

    public static class Stacking
    {
        // "Coffee done. Read 20 minutes is next in your stack." when a habit's anchor is done today.
        public static string Nudge(AppState s, DateTime today)
        {
            foreach (var h in s.Habits.Active())
            {
                if (h.After == 0 || !HabitMath.NeedsToday(h, today)) continue;
                var anchor = s.Habits.Find(h.After);
                if (anchor != null && !anchor.Archived && anchor.Checks.Contains(today))
                    return anchor.Name + " done. " + h.Name + " is next in your stack.";
            }
            return null;
        }

        public static string AfterText(AppState s, Habit h)
        {
            if (h.After == 0) return "";
            var a = s.Habits.Find(h.After);
            return a == null || a.Archived ? "" : "after " + a.Name;
        }
    }

    // ---------- backups ----------

    // A copy of the save per day in a "backups" folder beside it; the newest 14 are kept.
    public static class Backups
    {
        public const int Keep = 14;
        const string Prefix = "dailybolt-";

        public static string Folder(string dataDir) { return Path.Combine(dataDir, "backups"); }

        static string DailyName(DateTime day) { return Prefix + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".dat"; }

        // Writes today's copy if there isn't one yet (or always, with `force`). Returns its path, or null.
        public static string Daily(string dataDir, string content, DateTime day, bool force)
        {
            string dir = Folder(dataDir);
            string file = Path.Combine(dir, DailyName(day));
            if (!force && File.Exists(file)) return null;
            Write(dir, file, content);
            Prune(dir);
            return file;
        }

        // A one-off copy (before an import), outside the daily rotation.
        public static string Tagged(string dataDir, string content, string tag, DateTime nowLocal)
        {
            string dir = Folder(dataDir);
            string file = Path.Combine(dir, Prefix + tag + "-" + nowLocal.ToString("yyyy-MM-dd-HHmmss", CultureInfo.InvariantCulture) + ".dat");
            Write(dir, file, content);
            return file;
        }

        static void Write(string dir, string file, string content)
        {
            Directory.CreateDirectory(dir);
            string tmp = file + ".tmp";
            File.WriteAllText(tmp, content, new UTF8Encoding(false));
            if (File.Exists(file)) File.Delete(file);
            File.Move(tmp, file);
        }

        // Daily copies, newest first.
        public static List<string> List(string dataDir)
        {
            var list = new List<string>();
            string dir = Folder(dataDir);
            if (!Directory.Exists(dir)) return list;
            foreach (var f in Directory.GetFiles(dir, Prefix + "????-??-??.dat")) list.Add(f);
            list.Sort((a, b) => string.CompareOrdinal(b, a));
            return list;
        }

        static void Prune(string dir)
        {
            var all = List(Path.GetDirectoryName(dir));
            for (int i = Keep; i < all.Count; i++)
            {
                try { File.Delete(all[i]); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
