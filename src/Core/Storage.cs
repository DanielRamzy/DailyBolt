using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Dailybolt.Core
{
    // Tiny line-based format: fast to read/write, no serializer assemblies to load.
    public static class StateSerializer
    {
        public const string Header = "Dailybolt 2";
        public const string LegacyHeader = "BoldList 1"; // files saved before the rename load as-is
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static string Write(AppState state)
        {
            var s = state.Settings;
            var sb = new StringBuilder();
            sb.Append(Header).Append('\n');
            Opt(sb, "dock", (int)s.DockOpacity);
            Opt(sb, "fadeFloating", s.FadeWhenFloating ? 1 : 0);
            Opt(sb, "theme", (int)s.Theme);
            Opt(sb, "accent", s.Accent);
            Opt(sb, "dotSize", s.DotSize);
            Opt(sb, "snap", s.SnapToEdges ? 1 : 0);
            Opt(sb, "tuck", s.TuckIntoEdges ? 1 : 0);
            if (s.HasDash)
                sb.Append("opt\tdash\t").Append(s.DashX.ToString(Inv)).Append('\t').Append(s.DashY.ToString(Inv)).Append('\t')
                  .Append(s.DashW.ToString(Inv)).Append('\t').Append(s.DashH.ToString(Inv)).Append('\t').Append(s.DashMax ? '1' : '0').Append('\n');
            Opt(sb, "sound", s.Sound ? 1 : 0);
            Opt(sb, "autoCollapse", s.AutoCollapse ? 1 : 0);
            Opt(sb, "effects", s.Effects);
            Opt(sb, "focusMin", s.FocusMinutes);
            Opt(sb, "breakMin", s.BreakMinutes);
            Opt(sb, "window", s.Window);
            Opt(sb, "sky", s.Sky);
            Opt(sb, "sfx", s.Sfx ? 1 : 0);
            Opt(sb, "crt", s.Crt ? 1 : 0);
            if (s.HasPosition)
                sb.Append("opt\tpos\t").Append(s.DotX.ToString(Inv)).Append('\t').Append(s.DotY.ToString(Inv)).Append('\n');

            foreach (var t in state.Tasks.Snapshot())
            {
                sb.Append("task\t").Append(t.Id.ToString(Inv)).Append('\t').Append(t.Done ? '1' : '0')
                  .Append('\t').Append(Escape(t.Text))
                  .Append('\t').Append(t.CompletedUtc.Ticks.ToString(Inv))
                  .Append('\t').Append(Escape(t.Notes))
                  .Append('\t').Append(t.HasDue ? DayText(t.Due) : "")
                  .Append('\t').Append(t.Priority.ToString(Inv))
                  .Append('\t').Append(Escape(string.Join(",", t.Tags))).Append('\n');
            }

            // Habits: one line of fields, then one line per date set (yyyyMMdd, comma separated).
            sb.Append("player\tfreezes\t").Append(state.Habits.Freezes.ToString(Inv)).Append('\n');
            foreach (var h in state.Habits.Snapshot())
            {
                string id = h.Id.ToString(Inv);
                sb.Append("habit\t").Append(id).Append('\t').Append((int)h.Kind).Append('\t')
                  .Append(h.DaysMask.ToString(Inv)).Append('\t').Append(h.TimesPerWeek.ToString(Inv)).Append('\t')
                  .Append(h.ReminderMinutes.ToString(Inv)).Append('\t').Append(h.Archived ? '1' : '0').Append('\t')
                  .Append(h.Color.ToString(Inv)).Append('\t').Append(DayText(h.Created)).Append('\t')
                  .Append(DayText(h.Settled)).Append('\t').Append(Escape(h.Icon)).Append('\t').Append(Escape(h.Name)).Append('\t')
                  .Append(h.After.ToString(Inv)).Append('\n');
                DaySet(sb, "checks", id, h.Checks);
                DaySet(sb, "freezes", id, h.Freezes);
                DaySet(sb, "awards", id, h.Awards);
            }

            // Notes: id, pinned, trashed, last edit (UTC ticks), body. Older versions skip these lines.
            foreach (var n in state.Notes.Snapshot())
                sb.Append("note\t").Append(n.Id.ToString(Inv)).Append('\t').Append(n.Pinned ? '1' : '0').Append('\t')
                  .Append(n.Trashed ? '1' : '0').Append('\t').Append(n.UpdatedUtc.Ticks.ToString(Inv)).Append('\t')
                  .Append(Escape(n.Body)).Append('\n');

            // Game: start day, the XP ledger, quest draws and badges. Older versions skip these lines.
            var g = state.Game;
            if (g.StartDay != DateTime.MinValue) sb.Append("game\t").Append(DayText(g.StartDay)).Append('\n');
            foreach (var e in g.Ledger)
                sb.Append("xp\t").Append(e.Utc.Ticks.ToString(Inv)).Append('\t').Append(e.Amount.ToString(Inv)).Append('\t')
                  .Append(((int)e.Kind).ToString(Inv)).Append('\t').Append(e.Flags.ToString(Inv)).Append('\t')
                  .Append(e.Combo.ToString(Inv)).Append('\t').Append(Escape(e.Source)).Append('\n');
            foreach (var kv in g.Daily) sb.Append("quests\t").Append(DayText(kv.Key)).Append('\t').Append(string.Join(",", kv.Value)).Append('\n');
            foreach (var kv in g.Weekly) sb.Append("weekly\t").Append(DayText(kv.Key)).Append('\t').Append(kv.Value).Append('\n');
            foreach (var kv in g.Badges) sb.Append("badge\t").Append(kv.Key).Append('\t').Append(kv.Value.Ticks.ToString(Inv)).Append('\n');

            // Focus log, journal, the weekly review last opened, and a Pomodoro in progress.
            foreach (var f in state.Focus)
                sb.Append("focus\t").Append(f.StartUtc.Ticks.ToString(Inv)).Append('\t').Append(f.Minutes.ToString(Inv)).Append('\t')
                  .Append(f.TaskId.ToString(Inv)).Append('\t').Append(Escape(f.TaskText)).Append('\n');
            foreach (var j in state.Journal.Values)
                sb.Append("journal\t").Append(DayText(j.Day)).Append('\t').Append(j.Mood.ToString(Inv)).Append('\t').Append(Escape(j.Line)).Append('\n');
            if (state.ReviewSeen != DateTime.MinValue) sb.Append("review\t").Append(DayText(state.ReviewSeen)).Append('\n');
            var pomo = state.Pomo;
            if (pomo.Active)
                sb.Append("pomo\t").Append((int)pomo.Mode).Append('\t').Append(pomo.TaskId.ToString(Inv)).Append('\t')
                  .Append(pomo.StartUtc.Ticks.ToString(Inv)).Append('\t').Append(pomo.Clock.DurationMs.ToString(Inv)).Append('\t')
                  .Append(pomo.Clock.EndUtc.Ticks.ToString(Inv)).Append('\t').Append(pomo.Clock.Phase == TimerPhase.Paused ? '1' : '0').Append('\t')
                  .Append(pomo.Clock.PausedRemainingMs.ToString(Inv)).Append('\n');

            var tm = state.Timer;
            if (tm.Phase == TimerPhase.Running || tm.Phase == TimerPhase.Paused || tm.Phase == TimerPhase.Finished)
            {
                sb.Append("timer\t").Append(tm.TaskId.ToString(Inv)).Append('\t')
                  .Append(tm.DurationMs.ToString(Inv)).Append('\t')
                  .Append(tm.EndUtc.Ticks.ToString(Inv)).Append('\t')
                  .Append(tm.Phase == TimerPhase.Paused ? '1' : '0').Append('\t')
                  .Append(tm.PausedRemainingMs.ToString(Inv)).Append('\n');
            }
            return sb.ToString();
        }

        static string DayText(DateTime day)
        {
            return day.ToString("yyyyMMdd", Inv);
        }

        static DateTime ParseDay(string text)
        {
            return DateTime.ParseExact(text, "yyyyMMdd", Inv);
        }

        static void DaySet(StringBuilder sb, string kind, string id, IEnumerable<DateTime> days)
        {
            bool any = false;
            foreach (var d in days)
            {
                sb.Append(any ? "," : kind + "\t" + id + "\t").Append(DayText(d));
                any = true;
            }
            if (any) sb.Append('\n');
        }

        static void ReadDays(ICollection<DateTime> into, string text)
        {
            foreach (var part in text.Split(','))
            {
                DateTime d;
                if (DateTime.TryParseExact(part, "yyyyMMdd", Inv, DateTimeStyles.None, out d)) into.Add(d);
            }
        }

        static void Opt(StringBuilder sb, string key, int value)
        {
            sb.Append("opt\t").Append(key).Append('\t').Append(value.ToString(Inv)).Append('\n');
        }

        public static bool Read(string text, AppState into, DateTime nowUtc)
        {
            if (text == null) return false;
            string[] lines = text.Split('\n');
            if (lines.Length == 0) return false;
            string first = lines[0].TrimEnd('\r');
            if (first != Header && first != LegacyHeader) return false;

            var settings = new Settings();
            var tasks = new List<TodoItem>();
            var habits = new List<Habit>();
            var byId = new Dictionary<string, Habit>();
            var notes = new List<Note>();
            var ledger = new List<XpEvent>();
            var game = new Game();
            int freezes = 0;
            string[] timer = null, pomo = null;
            var focus = new List<FocusSession>();
            var journal = new List<JournalEntry>();
            DateTime reviewSeen = DateTime.MinValue;

            for (int i = 1; i < lines.Length; i++)
            {
                string line = lines[i].TrimEnd('\r');
                if (line.Length == 0) continue;
                string[] f = line.Split('\t');
                try
                {
                    switch (f[0])
                    {
                        case "opt": ReadOpt(settings, f); break;
                        case "task":
                            if (f.Length >= 4)
                            {
                                // Fields 5 (completed time) and 6 (notes) were added later; both optional.
                                var item = new TodoItem(long.Parse(f[1], Inv), Unescape(f[3]), f[2] == "1");
                                long ticks;
                                if (f.Length >= 5 && long.TryParse(f[4], NumberStyles.Integer, Inv, out ticks)
                                    && ticks >= 0 && ticks <= DateTime.MaxValue.Ticks)
                                    item.CompletedUtc = new DateTime(ticks, DateTimeKind.Utc);
                                if (f.Length >= 6) item.Notes = Unescape(f[5]);
                                // Fields 7-9 (due day, priority, tags) arrived with the Tasks page.
                                DateTime due;
                                if (f.Length >= 7 && DateTime.TryParseExact(f[6], "yyyyMMdd", Inv, DateTimeStyles.None, out due)) item.Due = due;
                                int prio;
                                if (f.Length >= 8 && int.TryParse(f[7], NumberStyles.Integer, Inv, out prio)) item.Priority = prio;
                                if (f.Length >= 9) item.Tags = new List<string>(Unescape(f[8]).Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
                                tasks.Add(item);
                            }
                            break;
                        case "note":
                            if (f.Length >= 6)
                            {
                                long ticks = long.Parse(f[4], Inv);
                                if (ticks < 0 || ticks > DateTime.MaxValue.Ticks) ticks = 0;
                                notes.Add(new Note
                                {
                                    Id = long.Parse(f[1], Inv),
                                    Pinned = f[2] == "1",
                                    Trashed = f[3] == "1",
                                    UpdatedUtc = new DateTime(ticks, DateTimeKind.Utc),
                                    Body = Unescape(f[5]),
                                });
                            }
                            break;
                        case "game":
                            if (f.Length >= 2) game.StartDay = ParseDay(f[1]);
                            break;
                        case "xp":
                            if (f.Length >= 7)
                            {
                                long ticks = long.Parse(f[1], Inv);
                                int kind = int.Parse(f[3], Inv);
                                if (ticks < 0 || ticks > DateTime.MaxValue.Ticks || !Enum.IsDefined(typeof(XpKind), kind) || f[6].Length == 0) break;
                                ledger.Add(new XpEvent
                                {
                                    Utc = new DateTime(ticks, DateTimeKind.Utc), Amount = int.Parse(f[2], Inv), Kind = (XpKind)kind,
                                    Flags = int.Parse(f[4], Inv), Combo = int.Parse(f[5], Inv), Source = Unescape(f[6]),
                                });
                            }
                            break;
                        case "quests":
                            if (f.Length >= 3) game.Daily[ParseDay(f[1])] = f[2].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                            break;
                        case "weekly":
                            if (f.Length >= 3) game.Weekly[ParseDay(f[1])] = f[2];
                            break;
                        case "badge":
                            if (f.Length >= 3)
                            {
                                long ticks = long.Parse(f[2], Inv);
                                if (ticks >= 0 && ticks <= DateTime.MaxValue.Ticks) game.Badges[f[1]] = new DateTime(ticks, DateTimeKind.Utc);
                            }
                            break;
                        case "timer":
                            if (f.Length >= 6) timer = f;
                            break;
                        case "pomo":
                            if (f.Length >= 8) pomo = f;
                            break;
                        case "focus":
                            if (f.Length >= 5)
                            {
                                long ticks = long.Parse(f[1], Inv);
                                int min = int.Parse(f[2], Inv);
                                if (ticks > 0 && ticks <= DateTime.MaxValue.Ticks && min > 0 && min <= 24 * 60)
                                    focus.Add(new FocusSession { StartUtc = new DateTime(ticks, DateTimeKind.Utc), Minutes = min, TaskId = long.Parse(f[3], Inv), TaskText = Unescape(f[4]) });
                            }
                            break;
                        case "journal":
                            if (f.Length >= 4)
                                journal.Add(new JournalEntry { Day = ParseDay(f[1]), Mood = Math.Max(0, Math.Min(5, int.Parse(f[2], Inv))), Line = Unescape(f[3]) });
                            break;
                        case "review":
                            if (f.Length >= 2) reviewSeen = ParseDay(f[1]);
                            break;
                        case "player":
                            if (f.Length >= 3 && f[1] == "freezes") freezes = int.Parse(f[2], Inv);
                            break;
                        case "habit":
                            if (f.Length >= 12)
                            {
                                var h = new Habit
                                {
                                    Id = long.Parse(f[1], Inv),
                                    Kind = (ScheduleKind)int.Parse(f[2], Inv),
                                    DaysMask = int.Parse(f[3], Inv),
                                    TimesPerWeek = int.Parse(f[4], Inv),
                                    ReminderMinutes = int.Parse(f[5], Inv),
                                    Archived = f[6] == "1",
                                    Color = int.Parse(f[7], Inv),
                                    Created = ParseDay(f[8]),
                                    Settled = ParseDay(f[9]),
                                    Icon = Unescape(f[10]),
                                    Name = Unescape(f[11]),
                                };
                                long after;
                                if (f.Length >= 13 && long.TryParse(f[12], NumberStyles.Integer, Inv, out after)) h.After = after;
                                if (!Enum.IsDefined(typeof(ScheduleKind), h.Kind)) h.Kind = ScheduleKind.Daily;
                                habits.Add(h);
                                byId[f[1]] = h;
                            }
                            break;
                        case "checks":
                        case "freezes":
                        case "awards":
                            Habit owner;
                            if (f.Length >= 3 && byId.TryGetValue(f[1], out owner))
                                ReadDays(f[0] == "checks" ? (ICollection<DateTime>)owner.Checks : f[0] == "freezes" ? owner.Freezes : (ICollection<DateTime>)owner.Awards, f[2]);
                            break;
                    }
                }
                catch (FormatException) { }
                catch (OverflowException) { }
            }

            settings.Normalize();
            into.Settings = settings;
            into.Tasks.Load(tasks);
            into.Habits.Load(habits, freezes);
            into.Notes.Load(notes);
            into.Game.Load(ledger);
            into.Game.StartDay = game.StartDay;
            into.Game.Daily.Clear();
            into.Game.Weekly.Clear();
            into.Game.Badges.Clear();
            foreach (var kv in game.Daily) into.Game.Daily[kv.Key] = kv.Value;
            foreach (var kv in game.Weekly) into.Game.Weekly[kv.Key] = kv.Value;
            foreach (var kv in game.Badges) into.Game.Badges[kv.Key] = kv.Value;
            into.Focus.Clear();
            into.Focus.AddRange(focus);
            into.Journal.Clear();
            foreach (var j in journal) into.Journal[j.Day] = j;
            into.ReviewSeen = reviewSeen;
            into.Pomo.Stop();
            if (pomo != null)
            {
                try
                {
                    int mode = int.Parse(pomo[1], Inv);
                    long start = long.Parse(pomo[3], Inv), end = long.Parse(pomo[5], Inv);
                    if ((mode == 1 || mode == 2) && start > 0 && start <= DateTime.MaxValue.Ticks && end > 0 && end <= DateTime.MaxValue.Ticks)
                    {
                        into.Pomo.Clock.Restore(1, long.Parse(pomo[4], Inv), new DateTime(end, DateTimeKind.Utc), pomo[6] == "1", long.Parse(pomo[7], Inv), nowUtc);
                        if (into.Pomo.Clock.IsActive)
                        {
                            into.Pomo.Mode = (FocusMode)mode;
                            into.Pomo.TaskId = long.Parse(pomo[2], Inv);
                            into.Pomo.StartUtc = new DateTime(start, DateTimeKind.Utc);
                        }
                    }
                }
                catch (FormatException) { }
                catch (OverflowException) { }
            }
            into.Timer.Stop();
            if (timer != null)
            {
                try
                {
                    long taskId = long.Parse(timer[1], Inv);
                    long ticks = long.Parse(timer[3], Inv);
                    if (into.Tasks.Find(taskId) != null && ticks >= DateTime.MinValue.Ticks && ticks <= DateTime.MaxValue.Ticks)
                    {
                        into.Timer.Restore(taskId, long.Parse(timer[2], Inv), new DateTime(ticks, DateTimeKind.Utc),
                            timer[4] == "1", long.Parse(timer[5], Inv), nowUtc);
                    }
                }
                catch (FormatException) { }
                catch (OverflowException) { }
                catch (ArgumentException) { }
            }
            return true;
        }

        static void ReadOpt(Settings s, string[] f)
        {
            if (f.Length < 3) return;
            int v = int.Parse(f[2], Inv);
            switch (f[1])
            {
                case "dock": s.DockOpacity = (DockOpacity)v; break;
                case "fadeFloating": s.FadeWhenFloating = v != 0; break;
                case "theme": s.Theme = (ThemeMode)v; break;
                case "accent": s.Accent = v; break;
                case "dotSize": s.DotSize = v; break;
                case "snap": s.SnapToEdges = v != 0; break;
                case "tuck": s.TuckIntoEdges = v != 0; break;
                case "dash":
                    if (f.Length >= 7)
                    {
                        s.DashX = v;
                        s.DashY = int.Parse(f[3], Inv);
                        s.DashW = int.Parse(f[4], Inv);
                        s.DashH = int.Parse(f[5], Inv);
                        s.DashMax = f[6] == "1";
                        s.HasDash = s.DashW > 0 && s.DashH > 0;
                    }
                    break;
                case "sound": s.Sound = v != 0; break;
                case "autoCollapse": s.AutoCollapse = v != 0; break;
                case "effects": s.Effects = v; break;
                case "focusMin": s.FocusMinutes = v; break;
                case "breakMin": s.BreakMinutes = v; break;
                case "window": s.Window = v; break;
                case "sky": s.Sky = v; break;
                case "sfx": s.Sfx = v != 0; break;
                case "crt": s.Crt = v != 0; break;
                case "pos":
                    if (f.Length >= 4)
                    {
                        s.DotX = v;
                        s.DotY = int.Parse(f[3], Inv);
                        s.HasPosition = true;
                    }
                    break;
            }
        }

        public static string Escape(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length + 8);
            foreach (char c in s)
            {
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '\t': sb.Append("\\t"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    default: sb.Append(c); break;
                }
            }
            return sb.ToString();
        }

        public static string Unescape(string s)
        {
            if (string.IsNullOrEmpty(s) || s.IndexOf('\\') < 0) return s ?? "";
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c != '\\' || i == s.Length - 1) { sb.Append(c); continue; }
                char n = s[++i];
                switch (n)
                {
                    case 't': sb.Append('\t'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    default: sb.Append(n); break;
                }
            }
            return sb.ToString();
        }
    }

    public sealed class Storage
    {
        static readonly Encoding Utf8 = new UTF8Encoding(false);
        public readonly string Path;

        public const string FileName = "dailybolt.dat";
        public const string LegacyFileName = "boldlist.dat";

        public Storage(string directory)
        {
            Directory.CreateDirectory(directory);
            Path = System.IO.Path.Combine(directory, FileName);
        }

        // Brings data saved under the old BoldList name into this folder, once: from an old
        // file next to it, else from the legacy folder. Copies only (the old files stay as a
        // backup) and never overwrites an existing Dailybolt file. Returns true if it copied.
        public bool AdoptLegacy(string legacyDirectory)
        {
            if (File.Exists(Path) || File.Exists(BackupPath)) return false;
            string here = System.IO.Path.GetDirectoryName(Path);
            foreach (var source in new[] { here, legacyDirectory })
            {
                if (string.IsNullOrEmpty(source)) continue;
                string old = System.IO.Path.Combine(source, LegacyFileName);
                if (!File.Exists(old) && !File.Exists(old + ".bak")) continue;
                if (File.Exists(old)) File.Copy(old, Path);
                if (File.Exists(old + ".bak")) File.Copy(old + ".bak", BackupPath);
                return true;
            }
            return false;
        }

        public string BackupPath { get { return Path + ".bak"; } }

        // Loads the main file, falling back to the backup if the main one is missing or corrupt.
        public AppState Load(DateTime nowUtc)
        {
            var state = new AppState();
            if (TryLoad(Path, state, nowUtc)) return state;
            if (TryLoad(BackupPath, state, nowUtc)) return state;
            return new AppState();
        }

        static bool TryLoad(string file, AppState state, DateTime nowUtc)
        {
            try
            {
                if (!File.Exists(file)) return false;
                return StateSerializer.Read(File.ReadAllText(file, Utf8), state, nowUtc);
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        // Atomic write: temp file, then swap in place keeping the previous version as a backup.
        public void Save(AppState state)
        {
            string tmp = Path + ".tmp";
            File.WriteAllText(tmp, StateSerializer.Write(state), Utf8);
            if (File.Exists(Path))
            {
                try
                {
                    File.Replace(tmp, Path, BackupPath, true);
                    return;
                }
                catch (IOException) { }
                catch (PlatformNotSupportedException) { }
                File.Copy(Path, BackupPath, true);
                File.Delete(Path);
            }
            File.Move(tmp, Path);
        }
    }
}
