using System;
using System.Collections.Generic;
using System.Globalization;

namespace Dailybolt.Core
{
    public enum XpKind { Task = 0, Habit = 1, Milestone = 2, Perfect = 3, Quest = 4, Weekly = 5, Spend = 6, Focus = 7 }

    // One line of the XP ledger. Source is unique ("t12" = task 12, "h3:20261210" = a check-in),
    // so undoing the thing that paid removes exactly what it paid.
    public sealed class XpEvent
    {
        public DateTime Utc;
        public int Amount;
        public XpKind Kind;
        public string Source;
        public int Flags;        // tasks: 1 high priority, 2 overdue, 4 tagged
        public int Combo = 100;  // multiplier in percent
    }

    public sealed class Quest
    {
        public string Kind, Text;
        public int Target, Xp, Progress;
        public bool Done { get { return Progress >= Target; } }
    }

    public sealed class Badge
    {
        public string Id, Name, Text, Icon;
        public int Color, Target, Progress;
        public DateTime Earned; // MinValue = locked
        public bool IsEarned { get { return Earned != DateTime.MinValue; } }
    }

    // What a reconcile changed, for the app to celebrate.
    public sealed class GameOutcome
    {
        public readonly List<XpEvent> Gained = new List<XpEvent>();
        public readonly List<Badge> NewBadges = new List<Badge>();
        public readonly List<Quest> QuestsDone = new List<Quest>();
        public Quest WeeklyDone;
        public int LevelBefore, LevelAfter;
        public bool Changed;
    }

    public sealed class Game
    {
        public const int FreezePrice = 300;

        readonly List<XpEvent> ledger = new List<XpEvent>();
        readonly Dictionary<string, XpEvent> bySource = new Dictionary<string, XpEvent>();
        public readonly Dictionary<DateTime, string[]> Daily = new Dictionary<DateTime, string[]>(); // day -> quest kinds
        public readonly Dictionary<DateTime, string> Weekly = new Dictionary<DateTime, string>();    // week start -> kind
        public readonly Dictionary<string, DateTime> Badges = new Dictionary<string, DateTime>();   // id -> earned (UTC)
        public DateTime StartDay = DateTime.MinValue; // the day the game layer first ran

        public IList<XpEvent> Ledger { get { return ledger.AsReadOnly(); } }

        public XpEvent Find(string source)
        {
            XpEvent e;
            return source != null && bySource.TryGetValue(source, out e) ? e : null;
        }

        // XP that counts toward levels (spending never lowers a level).
        public int Earned
        {
            get
            {
                int n = 0;
                foreach (var e in ledger) if (e.Amount > 0) n += e.Amount;
                return n;
            }
        }

        // What's left to spend.
        public int Balance
        {
            get
            {
                int n = 0;
                foreach (var e in ledger) n += e.Amount;
                return n;
            }
        }

        public void Load(IEnumerable<XpEvent> events)
        {
            ledger.Clear();
            bySource.Clear();
            foreach (var e in events) Add(e);
        }

        internal bool Add(XpEvent e)
        {
            if (string.IsNullOrEmpty(e.Source) || bySource.ContainsKey(e.Source)) return false;
            ledger.Add(e);
            bySource[e.Source] = e;
            return true;
        }

        internal void Remove(XpEvent e)
        {
            ledger.Remove(e);
            bySource.Remove(e.Source);
        }

        // Keeps the XP of a deleted task or habit, under a key nothing new can reuse.
        internal void Archive(XpEvent e)
        {
            bySource.Remove(e.Source);
            e.Source = "x" + e.Source + "@" + e.Utc.Ticks.ToString(CultureInfo.InvariantCulture);
            bySource[e.Source] = e;
        }
    }

    public static class GameRules
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static readonly TimeSpan ComboGap = TimeSpan.FromMinutes(10);
        static readonly int[] MilestoneXp = { 25, 50, 100, 200, 300, 500, 1000 }; // for HabitMath.Milestones

        // ---------- levels ----------

        // XP to go from `level` to the next: 100 x L^1.1 (100 at level 1, about 2,700 at level 20,
        // so a steady 100-200 XP day levels every few days early on and every couple of weeks later).
        public static int Cost(int level) { return (int)Math.Round(100 * Math.Pow(Math.Max(1, level), 1.1)); }

        public static int LevelOf(int xp)
        {
            int into, need;
            return LevelOf(xp, out into, out need);
        }

        public static int LevelOf(int xp, out int into, out int need)
        {
            int level = 1;
            into = Math.Max(0, xp);
            while (into >= Cost(level)) { into -= Cost(level); level++; }
            need = Cost(level);
            return level;
        }

        static readonly int[] RankFrom = { 1, 5, 10, 15, 20, 30, 40, 50 };
        static readonly string[] RankNames = { "Novice", "Apprentice", "Maker", "Achiever", "Pro", "Elite", "Master", "Legend" };

        public static int RankCount { get { return RankNames.Length; } }
        public static string RankName(int index) { return RankNames[index]; }
        public static int RankStart(int index) { return RankFrom[index]; }

        public static int RankIndex(int level)
        {
            int r = 0;
            for (int i = 0; i < RankFrom.Length; i++) if (level >= RankFrom[i]) r = i;
            return r;
        }

        public static string Rank(int level) { return RankNames[RankIndex(level)]; }

        // When each level was reached, replaying the ledger in time order.
        public static List<KeyValuePair<int, DateTime>> LevelHistory(Game g)
        {
            var events = new List<XpEvent>(g.Ledger);
            events.Sort((a, b) => a.Utc.CompareTo(b.Utc));
            var list = new List<KeyValuePair<int, DateTime>>();
            int xp = 0, level = 1;
            foreach (var e in events)
            {
                if (e.Amount <= 0) continue;
                xp += e.Amount;
                int now = LevelOf(xp);
                for (int l = level + 1; l <= now; l++) list.Add(new KeyValuePair<int, DateTime>(l, e.Utc));
                level = now;
            }
            return list;
        }

        // ---------- combo ----------

        // 3rd item within 10 minutes of the one before: x1.25; 5th or more: x1.5.
        public static int ChainAt(Game g, DateTime utc)
        {
            var times = new List<DateTime>();
            foreach (var e in g.Ledger)
                if ((e.Kind == XpKind.Task || e.Kind == XpKind.Habit) && e.Utc <= utc && e.Utc > utc - TimeSpan.FromHours(12)) times.Add(e.Utc);
            times.Sort((a, b) => b.CompareTo(a));
            int n = 1;
            var last = utc;
            foreach (var t in times)
            {
                if (last - t > ComboGap) break;
                n++;
                last = t;
            }
            return n;
        }

        public static int ComboPercent(int chain) { return chain >= 5 ? 150 : chain >= 3 ? 125 : 100; }

        // ---------- quests ----------

        static readonly string[] QuestKinds = { "clear3", "clear5", "high", "morning", "overdue", "tagged", "habits2", "allhabits", "early", "combo", "note", "xp100", "focus25" };

        public static Quest MakeQuest(string kind)
        {
            switch (kind)
            {
                case "clear3": return Q(kind, "Clear 3 tasks", 3, 20);
                case "clear5": return Q(kind, "Clear 5 tasks", 5, 35);
                case "high": return Q(kind, "Finish a high-priority task", 1, 25);
                case "morning": return Q(kind, "Clear 2 tasks before noon", 2, 30);
                case "overdue": return Q(kind, "Clear an overdue task", 1, 25);
                case "tagged": return Q(kind, "Clear a tagged task", 1, 20);
                case "habits2": return Q(kind, "Check in 2 habits", 2, 20);
                case "allhabits": return Q(kind, "Check in every habit due today", 1, 40);
                case "early": return Q(kind, "Check in a habit before 9 am", 1, 25);
                case "combo": return Q(kind, "Chain a x1.25 combo", 1, 30);
                case "note": return Q(kind, "Write a note", 1, 20);
                case "xp100": return Q(kind, "Earn 100 XP today", 100, 30);
                case "focus25": return Q(kind, "Focus for 25 minutes", 25, 25);
                case "w-tasks": return Q(kind, "20 tasks this week", 20, 150);
                case "w-perfect": return Q(kind, "3 perfect days this week", 3, 150);
                case "w-xp": return Q(kind, "600 XP this week", 600, 150);
                case "w-habits": return Q(kind, "15 check-ins this week", 15, 150);
            }
            return null;
        }

        static Quest Q(string kind, string text, int target, int xp) { return new Quest { Kind = kind, Text = text, Target = target, Xp = xp }; }

        // Three a day, drawn from what you actually use; the same draw all day.
        public static string[] PickDaily(AppState s, DateTime today, int hourNow)
        {
            var open = s.Tasks.Snapshot().FindAll(t => !t.Done);
            int due = 0;
            foreach (var h in s.Habits.Active()) if (!h.CountsInWeeks && h.IsDue(today)) due++;
            var ok = new List<string>();
            foreach (var k in QuestKinds)
            {
                bool fits;
                switch (k)
                {
                    case "clear5": fits = open.Count >= 5; break;
                    case "high": fits = open.Exists(t => t.Priority >= 3); break;
                    case "morning": fits = open.Count >= 2 && hourNow < 10; break;
                    case "overdue": fits = open.Exists(t => t.HasDue && t.Due < today); break;
                    case "tagged": fits = open.Exists(t => t.Tags.Count > 0); break;
                    case "habits2": fits = due >= 2; break;
                    case "allhabits": fits = due >= 1; break;
                    case "early": fits = due >= 1 && hourNow < 8; break;
                    case "combo": fits = open.Count + due >= 3; break;
                    case "note": fits = s.Notes.Count > 0; break;
                    case "focus25": fits = s.Focus.Exists(f => f.StartUtc.ToLocalTime().Date >= today.AddDays(-14)); break;
                    default: fits = true; break; // clear3, xp100
                }
                if (fits) ok.Add(k);
            }
            var rng = new Random(today.Year * 1000 + today.DayOfYear);
            var picks = new List<string>();
            while (picks.Count < 3 && ok.Count > 0)
            {
                string k = ok[rng.Next(ok.Count)];
                ok.Remove(k);
                if ((k == "clear5" && picks.Contains("clear3")) || (k == "clear3" && picks.Contains("clear5"))) continue;
                if ((k == "allhabits" && picks.Contains("habits2")) || (k == "habits2" && picks.Contains("allhabits"))) continue;
                picks.Add(k);
            }
            return picks.ToArray();
        }

        static bool Clashes(string k, List<string> picks)
        {
            return (k == "clear5" && picks.Contains("clear3")) || (k == "clear3" && picks.Contains("clear5"))
                || (k == "allhabits" && picks.Contains("habits2")) || (k == "habits2" && picks.Contains("allhabits"));
        }

        public static string PickWeekly(AppState s, DateTime weekStart)
        {
            var pool = s.Habits.Active().Count > 0 ? new[] { "w-tasks", "w-perfect", "w-xp", "w-habits" } : new[] { "w-tasks", "w-xp" };
            return pool[new Random(weekStart.Year * 1000 + weekStart.DayOfYear).Next(pool.Length)];
        }

        static DateTime DayOf(DateTime utc, TimeZoneInfo zone) { return Days.KeyUtc(utc, zone); }
        static int HourOf(DateTime utc, TimeZoneInfo zone) { return TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zone).Hour; }
        static bool Earning(XpEvent e) { return e.Kind == XpKind.Task || e.Kind == XpKind.Habit || e.Kind == XpKind.Milestone || e.Kind == XpKind.Perfect || e.Kind == XpKind.Focus; }

        public static List<Quest> DailyQuests(AppState s, DateTime today, TimeZoneInfo zone)
        {
            var list = new List<Quest>();
            string[] kinds;
            if (!s.Game.Daily.TryGetValue(today, out kinds)) return list;
            foreach (var k in kinds)
            {
                var q = MakeQuest(k);
                if (q == null) continue;
                q.Progress = Math.Min(q.Target, Progress(s, k, today, today, zone));
                list.Add(q);
            }
            return list;
        }

        public static Quest WeeklyQuest(AppState s, DateTime today, TimeZoneInfo zone)
        {
            var ws = HabitMath.WeekStart(today);
            string k;
            if (!s.Game.Weekly.TryGetValue(ws, out k)) return null;
            var q = MakeQuest(k);
            if (q != null) q.Progress = Math.Min(q.Target, Progress(s, k, ws, today, zone));
            return q;
        }

        // Progress over the days from..to (one day for daily quests, the week so far for the weekly one).
        static int Progress(AppState s, string kind, DateTime from, DateTime to, TimeZoneInfo zone)
        {
            int n = 0;
            if (kind == "note")
            {
                foreach (var note in s.Notes.Snapshot())
                    if (!note.Trashed && note.Body.Length > 0 && note.UpdatedUtc.Ticks > 0 && DayOf(note.UpdatedUtc, zone) == to) n++;
                return n;
            }
            foreach (var e in s.Game.Ledger)
            {
                if (e.Utc.Ticks == 0) continue;
                var d = DayOf(e.Utc, zone);
                if (d < from || d > to) continue;
                int hour = HourOf(e.Utc, zone);
                switch (kind)
                {
                    case "clear3": case "clear5": case "w-tasks": if (e.Kind == XpKind.Task) n++; break;
                    case "high": if (e.Kind == XpKind.Task && (e.Flags & 1) != 0) n++; break;
                    case "morning": if (e.Kind == XpKind.Task && hour < 12 && hour >= Days.BoundaryHour) n++; break;
                    case "overdue": if (e.Kind == XpKind.Task && (e.Flags & 2) != 0) n++; break;
                    case "tagged": if (e.Kind == XpKind.Task && (e.Flags & 4) != 0) n++; break;
                    case "habits2": case "w-habits": if (e.Kind == XpKind.Habit) n++; break;
                    case "early": if (e.Kind == XpKind.Habit && hour < 9 && hour >= Days.BoundaryHour) n++; break;
                    case "allhabits": case "w-perfect": if (e.Kind == XpKind.Perfect) n++; break;
                    case "combo": if ((e.Kind == XpKind.Task || e.Kind == XpKind.Habit) && e.Combo > 100) n++; break;
                    case "xp100": case "w-xp": if (Earning(e)) n += e.Amount; break;
                    case "focus25": if (e.Kind == XpKind.Focus) n += e.Amount; break;
                }
            }
            return n;
        }

        // ---------- badges ----------

        static readonly object[][] BadgeDefs =
        {
            new object[] { "first-step", "First Step", "Clear your first task", "check", 7, 1 },
            new object[] { "habit-former", "Habit Former", "Start your first habit", "leaf", 7, 1 },
            new object[] { "week-warrior", "Week Warrior", "Reach a 7-day streak", "flame", 1, 7 },
            new object[] { "month-master", "Month Master", "Reach a 30-day streak", "flame", 2, 30 },
            new object[] { "centurion", "Centurion", "Reach a 100-day streak", "target", 0, 100 },
            new object[] { "unbreakable", "Unbreakable", "Reach a 365-day streak", "star", 4, 365 },
            new object[] { "perfect-day", "Perfect Day", "Check in every habit due in a day", "sun", 0, 1 },
            new object[] { "perfect-week", "Perfect Week", "7 perfect days in a row", "sun", 1, 7 },
            new object[] { "slayer-1", "Task Slayer I", "Clear 10 tasks", "bolt", 5, 10 },
            new object[] { "slayer-2", "Task Slayer II", "Clear 100 tasks", "bolt", 6, 100 },
            new object[] { "slayer-3", "Task Slayer III", "Clear 1,000 tasks", "bolt", 3, 1000 },
            new object[] { "inbox-zero", "Inbox Zero", "Clear every open task", "check", 6, 1 },
            new object[] { "early-bird", "Early Bird", "10 check-ins before 8 am", "coffee", 1, 10 },
            new object[] { "night-owl", "Night Owl", "10 check-ins after 10 pm", "moon", 5, 10 },
            new object[] { "note-taker", "Note Taker", "Keep 25 notes", "pen", 4, 25 },
            new object[] { "comeback", "Comeback", "Rebuild a 3-day streak after a break", "heart", 2, 1 },
            new object[] { "combo-king", "Combo King", "Reach a x1.5 combo", "coin", 0, 1 },
            new object[] { "deep-focus", "Deep Focus", "Finish a 50-minute focus block", "bulb", 5, 50 },
            new object[] { "focus-marathon", "Focus Marathon", "Focus for 10 hours in all", "target", 6, 600 },
            new object[] { "level-10", "Level 10", "Reach level 10", "star", 0, 10 },
            new object[] { "level-25", "Level 25", "Reach level 25", "star", 5, 25 },
            new object[] { "level-50", "Level 50", "Reach level 50", "star", 3, 50 },
        };

        public static List<Badge> Badges(AppState s, DateTime today, TimeZoneInfo zone)
        {
            var g = s.Game;
            int tasks = 0, early = 0, night = 0, comboMax = 100;
            var perfect = new SortedSet<DateTime>();
            foreach (var e in g.Ledger)
            {
                if (e.Kind == XpKind.Task) tasks++;
                if (e.Kind == XpKind.Habit && e.Utc.Ticks > 0)
                {
                    int h = HourOf(e.Utc, zone);
                    if (h >= Days.BoundaryHour && h < 8) early++;
                    if (h >= 22 || h < Days.BoundaryHour) night++;
                }
                if (e.Kind == XpKind.Perfect && e.Source.Length == 9) perfect.Add(DateTime.ParseExact(e.Source.Substring(1), "yyyyMMdd", Inv));
                if (e.Combo > comboMax) comboMax = e.Combo;
            }
            int run = 0, bestRun = 0;
            DateTime prev = DateTime.MinValue;
            foreach (var d in perfect)
            {
                run = prev != DateTime.MinValue && d == prev.AddDays(1) ? run + 1 : 1;
                bestRun = Math.Max(bestRun, run);
                prev = d;
            }
            int best = 0, comeback = 0;
            foreach (var h in s.Habits.Snapshot())
            {
                if (h.CountsInWeeks) continue;
                best = Math.Max(best, HabitMath.Best(h, today));
                int cur = HabitMath.Current(h, today);
                if (cur >= 3 && h.Checks.Count >= cur + 3) comeback = 1;
            }
            bool inboxZero = s.Tasks.Count > 0 && s.Tasks.RemainingCount == 0;
            if (inboxZero)
            {
                inboxZero = false;
                foreach (var e in g.Ledger) if (e.Kind == XpKind.Task && DayOf(e.Utc, zone) == today) { inboxZero = true; break; }
            }
            int level = LevelOf(g.Earned);

            var list = new List<Badge>();
            foreach (var d in BadgeDefs)
            {
                var b = new Badge { Id = (string)d[0], Name = (string)d[1], Text = (string)d[2], Icon = (string)d[3], Color = (int)d[4], Target = (int)d[5] };
                switch (b.Id)
                {
                    case "first-step": case "slayer-1": case "slayer-2": case "slayer-3": b.Progress = tasks; break;
                    case "habit-former": b.Progress = s.Habits.Count; break;
                    case "week-warrior": case "month-master": case "centurion": case "unbreakable": b.Progress = best; break;
                    case "perfect-day": b.Progress = perfect.Count; break;
                    case "perfect-week": b.Progress = bestRun; break;
                    case "inbox-zero": b.Progress = inboxZero ? 1 : 0; break;
                    case "early-bird": b.Progress = early; break;
                    case "night-owl": b.Progress = night; break;
                    case "note-taker": b.Progress = s.Notes.Count; break;
                    case "comeback": b.Progress = comeback; break;
                    case "combo-king": b.Progress = comboMax >= 150 ? 1 : 0; break;
                    case "deep-focus": foreach (var f in s.Focus) b.Progress = Math.Max(b.Progress, f.Minutes); break;
                    case "focus-marathon": b.Progress = FocusRules.TotalMinutes(s); break;
                    default: b.Progress = level; break; // level-n
                }
                b.Progress = Math.Min(b.Progress, b.Target);
                DateTime when;
                if (g.Badges.TryGetValue(b.Id, out when)) { b.Earned = when; b.Progress = b.Target; }
                list.Add(b);
            }
            return list;
        }

        // ---------- the ledger follows the state ----------

        // Brings the ledger in line with tasks, check-ins, streaks, perfect days and quests:
        // what's done pays once, what's undone takes its XP back, deleted things keep theirs.
        // `live` marks a user action (combos apply); the first run on an old save is silent.
        public static GameOutcome Reconcile(AppState s, DateTime nowUtc, TimeZoneInfo zone, bool live)
        {
            var g = s.Game;
            var o = new GameOutcome();
            var today = Days.KeyUtc(nowUtc, zone);
            int hourNow = HourOf(nowUtc, zone);
            o.LevelBefore = LevelOf(g.Earned);
            bool first = g.StartDay == DateTime.MinValue;
            if (first) { g.StartDay = today; o.Changed = true; live = false; }

            var tasks = new Dictionary<long, TodoItem>();
            foreach (var t in s.Tasks.Snapshot()) tasks[t.Id] = t;
            var habits = new Dictionary<long, Habit>();
            foreach (var h in s.Habits.Snapshot()) habits[h.Id] = h;

            // Undo and deletions.
            foreach (var e in new List<XpEvent>(g.Ledger))
            {
                if (e.Kind == XpKind.Task && e.Source[0] == 't')
                {
                    TodoItem t;
                    long id = long.Parse(e.Source.Substring(1), Inv);
                    if (!tasks.TryGetValue(id, out t)) { g.Archive(e); o.Changed = true; }
                    else if (!t.Done) { g.Remove(e); o.Changed = true; }
                }
                else if ((e.Kind == XpKind.Habit || e.Kind == XpKind.Milestone) && (e.Source[0] == 'h' || e.Source[0] == 'm'))
                {
                    int colon = e.Source.IndexOf(':');
                    long id = long.Parse(e.Source.Substring(1, colon - 1), Inv);
                    Habit h;
                    if (!habits.TryGetValue(id, out h)) { g.Archive(e); o.Changed = true; continue; }
                    if (e.Kind == XpKind.Habit && !h.Checks.Contains(DateTime.ParseExact(e.Source.Substring(colon + 1), "yyyyMMdd", Inv)))
                    { g.Remove(e); o.Changed = true; }
                }
            }

            // Tasks done.
            foreach (var t in tasks.Values)
            {
                if (!t.Done || g.Find("t" + t.Id.ToString(Inv)) != null) continue;
                var when = t.CompletedUtc.Ticks > 0 ? t.CompletedUtc : nowUtc;
                var day = DayOf(when, zone);
                var e = new XpEvent
                {
                    Utc = when, Kind = XpKind.Task, Source = "t" + t.Id.ToString(Inv),
                    Flags = (t.Priority >= 3 ? 1 : 0) | (t.HasDue && t.Due < day ? 2 : 0) | (t.Tags.Count > 0 ? 4 : 0),
                };
                Pay(g, e, t.Priority >= 3 ? 15 : 10, live && when > nowUtc.AddMinutes(-2), o);
            }

            // Check-ins: +10, plus 1 per streak day (up to +10 more).
            foreach (var h in habits.Values)
            {
                string id = h.Id.ToString(Inv);
                foreach (var day in h.Checks)
                {
                    string key = "h" + id + ":" + day.ToString("yyyyMMdd", Inv);
                    if (g.Find(key) != null) continue;
                    bool now = day == today;
                    var when = now ? nowUtc : TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(day.AddHours(12), DateTimeKind.Unspecified), zone);
                    int streak = h.CountsInWeeks ? 1 : 1 + HabitMath.RunBefore(h, day);
                    Pay(g, new XpEvent { Utc = when, Kind = XpKind.Habit, Source = key }, 10 + Math.Min(streak, 10), live && now, o);
                }
                // Milestones follow the best streak, so breaking a streak later keeps them.
                int best = HabitMath.Best(h, today);
                for (int i = 0; i < HabitMath.Milestones.Length; i++)
                {
                    string key = "m" + id + ":" + HabitMath.Milestones[i].ToString(Inv);
                    var e = g.Find(key);
                    if (best >= HabitMath.Milestones[i] && e == null) Pay(g, new XpEvent { Utc = nowUtc, Kind = XpKind.Milestone, Source = key }, MilestoneXp[i], false, o);
                    else if (best < HabitMath.Milestones[i] && e != null) { g.Remove(e); o.Changed = true; }
                }
            }

            // Focus: 1 XP a minute, at most 120 a day.
            var focusUsed = new Dictionary<DateTime, int>();
            var sessions = new List<FocusSession>(s.Focus);
            sessions.Sort((a, b) => a.StartUtc.CompareTo(b.StartUtc));
            foreach (var f in sessions)
            {
                var day = DayOf(f.StartUtc, zone);
                int used;
                focusUsed.TryGetValue(day, out used);
                int pay = Math.Min(f.Minutes, Math.Max(0, FocusRules.DailyXpCap - used));
                focusUsed[day] = used + pay;
                string key = "f" + f.StartUtc.Ticks.ToString(Inv);
                if (pay > 0 && g.Find(key) == null) Pay(g, new XpEvent { Utc = f.StartUtc.AddMinutes(f.Minutes), Kind = XpKind.Focus, Source = key }, pay, false, o);
            }

            // Perfect days since the game started (back-filling a past day can make it perfect).
            var from = g.StartDay > today.AddDays(-60) ? g.StartDay : today.AddDays(-60);
            for (var d = from; d <= today; d = d.AddDays(1))
            {
                int due = 0, done = 0;
                foreach (var h in habits.Values)
                {
                    if (h.Archived || h.CountsInWeeks || h.Created > d || !h.IsDue(d)) continue;
                    due++;
                    if (h.Checks.Contains(d)) done++;
                }
                string key = "p" + d.ToString("yyyyMMdd", Inv);
                var e = g.Find(key);
                bool perfect = due > 0 && done == due;
                if (perfect && e == null) Pay(g, new XpEvent { Utc = d == today ? nowUtc : TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(d.AddHours(12), DateTimeKind.Unspecified), zone), Kind = XpKind.Perfect, Source = key }, 50, false, o);
                else if (!perfect && e != null && d >= g.StartDay) { g.Remove(e); o.Changed = true; }
            }

            // Today's quests and this week's challenge: drawn once, paid while complete.
            // A short draw (an empty app at dawn) tops up once there's more to do; picks never change.
            string[] have;
            if (!g.Daily.TryGetValue(today, out have) || have.Length < 3)
            {
                var list = new List<string>(have ?? new string[0]);
                foreach (var k in PickDaily(s, today, hourNow))
                    if (list.Count < 3 && !list.Contains(k) && !Clashes(k, list)) list.Add(k);
                if (have == null || list.Count > have.Length) { g.Daily[today] = list.ToArray(); o.Changed = true; }
            }
            var ws = HabitMath.WeekStart(today);
            if (!g.Weekly.ContainsKey(ws)) { g.Weekly[ws] = PickWeekly(s, ws); o.Changed = true; }
            foreach (var old in new List<DateTime>(g.Daily.Keys)) if (old < today.AddDays(-30)) g.Daily.Remove(old);
            foreach (var old in new List<DateTime>(g.Weekly.Keys)) if (old < ws.AddDays(-35)) g.Weekly.Remove(old);
            foreach (var q in DailyQuests(s, today, zone))
                if (Settle(g, "q" + today.ToString("yyyyMMdd", Inv) + ":" + q.Kind, q, XpKind.Quest, nowUtc, o)) o.QuestsDone.Add(q);
            var wq = WeeklyQuest(s, today, zone);
            if (wq != null && Settle(g, "w" + ws.ToString("yyyyMMdd", Inv), wq, XpKind.Weekly, nowUtc, o)) o.WeeklyDone = wq;

            // Badges stay once earned.
            foreach (var b in Badges(s, today, zone))
            {
                if (b.IsEarned || b.Progress < b.Target) continue;
                g.Badges[b.Id] = nowUtc;
                b.Earned = nowUtc;
                o.Changed = true;
                if (!first) o.NewBadges.Add(b);
            }

            o.LevelAfter = LevelOf(g.Earned);
            if (first) { o.Gained.Clear(); o.QuestsDone.Clear(); o.WeeklyDone = null; o.LevelBefore = o.LevelAfter; }
            return o;
        }

        static void Pay(Game g, XpEvent e, int baseXp, bool combo, GameOutcome o)
        {
            if (combo) e.Combo = ComboPercent(ChainAt(g, e.Utc));
            e.Amount = (int)Math.Round(baseXp * e.Combo / 100.0);
            if (!g.Add(e)) return;
            o.Gained.Add(e);
            o.Changed = true;
        }

        // Pays a quest when it's complete, takes it back if an undo un-completes it.
        static bool Settle(Game g, string key, Quest q, XpKind kind, DateTime nowUtc, GameOutcome o)
        {
            var e = g.Find(key);
            if (q.Done && e == null)
            {
                g.Add(new XpEvent { Utc = nowUtc, Kind = kind, Source = key, Amount = q.Xp });
                o.Changed = true;
                return true;
            }
            if (!q.Done && e != null) { g.Remove(e); o.Changed = true; }
            return false;
        }

        // Spends XP on a streak freeze, when there's room for one and enough to spend.
        public static bool BuyFreeze(AppState s, DateTime nowUtc)
        {
            if (s.Game.Balance < Game.FreezePrice || s.Habits.Freezes >= HabitMath.MaxFreezes) return false;
            s.Game.Add(new XpEvent { Utc = nowUtc, Kind = XpKind.Spend, Amount = -Game.FreezePrice, Source = "s" + nowUtc.Ticks.ToString(Inv) });
            s.Habits.AddFreeze();
            return true;
        }
    }
}
