using System;
using System.Collections.Generic;
using System.IO;
using Dailybolt.Core;

namespace Dailybolt.Tests
{
    static class Program
    {
        static int passed, failed;
        static string current;

        static int Main()
        {
            var tests = new List<KeyValuePair<string, Action>>
            {
                T("Normalize collapses whitespace and trims", NormalizeWhitespace),
                T("Normalize caps length without splitting surrogates", NormalizeLength),
                T("Store add/toggle/rename/remove", StoreBasics),
                T("Store ignores blank input", StoreBlank),
                T("Store clear completed + remaining count", StoreClearCompleted),
                T("Store move clamps index", StoreMove),
                T("Store load drops duplicates and keeps ids increasing", StoreLoad),
                T("Store raises Changed only on real changes", StoreChanged),
                T("Timer counts down from wall clock", TimerCountdown),
                T("Timer pause/resume keeps remaining", TimerPause),
                T("Timer finishes exactly once", TimerFinishOnce),
                T("Timer add time while running/paused/finished", TimerAddTime),
                T("Timer caps max duration", TimerCap),
                T("Timer restore: running, overdue, stale, paused", TimerRestore),
                T("TimeFormat dot/clock/human", Formats),
                T("TimeFormat parts parse and clamp", Parts),
                T("Snap pulls to nearest edges within threshold", SnapEdges),
                T("Snap off only keeps on screen", SnapOff),
                T("Snap works on secondary monitor with negative coords", SnapNegative),
                T("Docked edges detection", Docked),
                T("Fling projects and caps distance", FlingTest),
                T("Panel opens toward roomier side with dot on corner", PanelPlacementCorners),
                T("Panel shrinks when there is little room", PanelSmallRoom),
                T("Easing endpoints", Easing),
                T("Escape/unescape roundtrip", EscapeRoundtrip),
                T("Serializer roundtrip", SerializerRoundtrip),
                T("Serializer tolerates garbage", SerializerGarbage),
                T("Serializer clamps out-of-range settings", SerializerClamp),
                T("Storage atomic save + backup fallback", StorageFiles),
                T("Palette accents valid", PaletteTest),
                T("Palette contrast in every accent and theme", PaletteContrastTest),
                T("Notes keep line breaks, drop control chars, cap length", NotesNormalize),
                T("SetNotes raises only on real changes", NotesSet),
                T("Completed list is newest-first and restorable", CompletedList),
                T("Serializer keeps notes, completion time, tuck setting", SerializerNotes),
                T("Serializer reads the older 4-field task lines", SerializerOldFormat),
                T("Tuck hides half the dot past the docked side", TuckGeometry),
                T("Tuck respects disallowed edges and floating dots", TuckBlocked),
                T("Compact time fits half a dot", CompactTime),
                T("Day boundary is 4 am local", DayBoundary),
                T("Day keys survive DST changes and time zones", DayKeysDst),
                T("Completions per day count the right days", CompletedPerDayTest),
                T("Greeting and nudge text", GreetingNudge),
                T("Old BoldList saves load (header + file adoption)", LegacyAdoption),
                T("Daily streak counts, today is pending, a miss breaks", StreakDaily),
                T("Weekday habits skip days off", StreakWeekdays),
                T("Weekly targets count weeks", StreakWeekly),
                T("Best streak and completion rate", StreakBestRate),
                T("Freezes save a 3+ streak on a missed day (once)", StreakFreezeSettle),
                T("Checking a frozen day refunds the freeze", StreakFreezeRefund),
                T("Freezes are earned every 7 days, once, max 3", StreakFreezeEarn),
                T("Milestones fire when crossed", StreakMilestones),
                T("Fixing past days rejoins and back-fills streaks", StreakEditPast),
                T("Habit store add / update / archive / move / remove", HabitStoreOps),
                T("Habits save and load", HabitSerializer),
                T("Reminders: next time and what's due", HabitReminders),
                T("Schedule text and needs-today", HabitScheduleText),
                T("Quick add reads #tags, !priority and @dates", QuickAddParse),
                T("Quick add leaves ordinary words alone", QuickAddPlainText),
                T("Due, priority and tags: set, clamp, normalise", TaskFields),
                T("Drag reorder puts a task beside another", TaskMoveNextTo),
                T("Views: today, overdue, upcoming, no date, completed", TaskViews),
                T("Search and tag filters", TaskSearch),
                T("Due labels and sorting by date", TaskDueLabels),
                T("Task fields save, load, and old lines still load", TaskSerializer),
                T("Overdue nudge", OverdueNudgeText),
                T("Notes: add, pinned first, newest first, search", NoteStoreOrder),
                T("Notes: trash, restore, delete, empty trash", NoteStoreTrash),
                T("Notes raise Changed only on real changes", NoteStoreChanged),
                T("Markdown-lite lines, bold spans, titles", NoteTextParse),
                T("Checkboxes toggle and count", NoteTextToggle),
                T("Notes save and load; older saves have none", NoteSerializer),
                T("Levels and ranks", GameLevels),
                T("First run on an old save pays history silently", GameFirstRun),
                T("Tasks pay once, undo takes it back, deleted keep theirs", GameTasks),
                T("Combo x1.25 at the 3rd, x1.5 at the 5th within 10 min", GameCombo),
                T("Check-ins, milestones and perfect days", GameHabits),
                T("Daily quests: three, stable, paid and taken back", GameQuests),
                T("Badges are earned once and kept", GameBadges),
                T("Buying a freeze spends XP but keeps the level", GameBuyFreeze),
                T("Game saves and loads", GameSerializer),
                T("Focus: a block logs, then the break runs and ends", FocusAdvance),
                T("Focus: stopping early logs whole minutes", FocusStopEarly),
                T("Focus pays 1 XP a minute, at most 120 a day", FocusXp),
                T("Journal keeps one mood and line per day", JournalSet),
                T("Stats count each day and find the best one", StatsRange),
                T("Weekly review: wins, streaks and a suggestion", ReviewWeek),
                T("Habit stacking nudges the next habit", StackingNudge),
                T("Extras save and load (focus, journal, stack, pomodoro)", ExtrasSerializer),
                T("Daily backups: one a day, the newest 14 kept", BackupsDaily),
                T("JSON export round-trips exactly", JsonRoundTrip),
                T("JSON import rejects other files", JsonReject),
                T("CSV export and import of tasks and habits", CsvRoundTrip),
            };

            foreach (var t in tests)
            {
                current = t.Key;
                try
                {
                    t.Value();
                    passed++;
                    Console.WriteLine("  PASS  " + t.Key);
                }
                catch (Exception ex)
                {
                    failed++;
                    Console.WriteLine("  FAIL  " + t.Key + "\n        " + ex.Message);
                }
            }
            Console.WriteLine();
            Console.WriteLine(passed + " passed, " + failed + " failed");
            return failed == 0 ? 0 : 1;
        }

        static KeyValuePair<string, Action> T(string name, Action a) { return new KeyValuePair<string, Action>(name, a); }

        static void Eq<TV>(TV expected, TV actual, string what)
        {
            if (!EqualityComparer<TV>.Default.Equals(expected, actual))
                throw new Exception(what + ": expected <" + expected + "> but got <" + actual + ">");
        }

        static void True(bool cond, string what)
        {
            if (!cond) throw new Exception("expected true: " + what);
        }

        static readonly DateTime T0 = new DateTime(2026, 10, 24, 12, 0, 0, DateTimeKind.Utc);

        // ---- store ----

        static void NormalizeWhitespace()
        {
            Eq("buy milk now", TodoStore.Normalize("  buy \t milk\r\n now  "), "normalized");
            Eq("", TodoStore.Normalize(null), "null");
            Eq("", TodoStore.Normalize(" \n\t "), "blank");
        }

        static void NormalizeLength()
        {
            string s = new string('a', TodoStore.MaxTextLength - 1) + "\U0001F600xyz";
            string n = TodoStore.Normalize(s);
            True(n.Length <= TodoStore.MaxTextLength, "length capped");
            True(!char.IsHighSurrogate(n[n.Length - 1]), "no dangling surrogate");
        }

        static void StoreBasics()
        {
            var s = new TodoStore();
            var a = s.Add("one");
            var b = s.Add("two");
            Eq(2, s.Count, "count");
            True(a.Id != b.Id, "unique ids");
            True(s.Toggle(a.Id), "toggle");
            True(s.Find(a.Id).Done, "done");
            True(s.Rename(b.Id, "  second "), "rename");
            Eq("second", s.Find(b.Id).Text, "renamed text");
            True(!s.Rename(b.Id, "   "), "blank rename rejected");
            True(s.Remove(a.Id), "remove");
            True(!s.Remove(a.Id), "remove twice");
            Eq(1, s.Count, "count after remove");
            var c = s.Add("three");
            True(c.Id > b.Id, "ids never reused");
        }

        static void StoreBlank()
        {
            var s = new TodoStore();
            True(s.Add("   ") == null, "blank add returns null");
            Eq(0, s.Count, "nothing added");
        }

        static void StoreClearCompleted()
        {
            var s = new TodoStore();
            var a = s.Add("a"); var b = s.Add("b"); var c = s.Add("c");
            s.SetDone(a.Id, true); s.SetDone(c.Id, true);
            Eq(1, s.RemainingCount, "remaining");
            var removed = s.ClearCompleted();
            Eq(2, removed.Count, "removed count");
            Eq(a.Id, removed[0], "removed order");
            Eq(1, s.Count, "left");
            Eq(b.Id, s[0].Id, "survivor");
        }

        static void StoreMove()
        {
            var s = new TodoStore();
            var a = s.Add("a"); s.Add("b"); var c = s.Add("c");
            True(s.Move(c.Id, -5), "move to top");
            Eq(c.Id, s[0].Id, "c first");
            True(s.Move(c.Id, 99), "move to bottom");
            Eq(c.Id, s[2].Id, "c last");
            True(!s.Move(a.Id, 0), "no-op move");
        }

        static void StoreLoad()
        {
            var s = new TodoStore();
            s.Load(new[] { new TodoItem(5, "x", false), new TodoItem(5, "dup", false), new TodoItem(-1, "bad", false), new TodoItem(2, "  ", true), new TodoItem(3, "y", true) });
            Eq(2, s.Count, "count");
            var n = s.Add("z");
            Eq(6L, n.Id, "next id");
        }

        static void StoreChanged()
        {
            var s = new TodoStore();
            int n = 0;
            s.Changed += () => n++;
            var a = s.Add("a");
            s.SetDone(a.Id, false);
            s.Rename(a.Id, "a");
            s.Add(" ");
            s.ClearCompleted();
            Eq(1, n, "only the add raised");
        }

        // ---- timer ----

        static void TimerCountdown()
        {
            var t = new CountdownTimer();
            t.Start(1, 5 * 60000, T0);
            Eq(TimerPhase.Running, t.Phase, "phase");
            Eq(300000L, t.RemainingMs(T0), "full");
            Eq(240000L, t.RemainingMs(T0.AddMinutes(1)), "after 1 min");
            True(Math.Abs(t.FractionRemaining(T0.AddMinutes(1)) - 0.8) < 1e-9, "fraction");
            Eq(0L, t.RemainingMs(T0.AddMinutes(9)), "never negative");
        }

        static void TimerPause()
        {
            var t = new CountdownTimer();
            t.Start(1, 60000, T0);
            True(t.Pause(T0.AddSeconds(20)), "pause");
            Eq(40000L, t.RemainingMs(T0.AddHours(3)), "frozen while paused");
            True(!t.Update(T0.AddHours(3)), "paused never finishes");
            True(t.Resume(T0.AddHours(3)), "resume");
            Eq(40000L, t.RemainingMs(T0.AddHours(3)), "resumes with remaining");
            True(!t.Resume(T0), "resume twice");
        }

        static void TimerFinishOnce()
        {
            var t = new CountdownTimer();
            t.Start(1, 1000, T0);
            True(!t.Update(T0.AddMilliseconds(999)), "not yet");
            True(t.Update(T0.AddMilliseconds(1000)), "finishes");
            True(!t.Update(T0.AddMilliseconds(5000)), "only once");
            Eq(TimerPhase.Finished, t.Phase, "finished");
            t.Stop();
            Eq(TimerPhase.Idle, t.Phase, "stopped");
            True(!t.IsActive, "inactive");
        }

        static void TimerAddTime()
        {
            var t = new CountdownTimer();
            t.Start(7, 60000, T0);
            True(t.AddTime(60000, T0.AddSeconds(30)), "add running");
            Eq(90000L, t.RemainingMs(T0.AddSeconds(30)), "remaining after add");
            Eq(120000L, t.DurationMs, "duration grows");
            t.Pause(T0.AddSeconds(30));
            t.AddTime(10000, T0.AddSeconds(30));
            Eq(100000L, t.RemainingMs(T0), "paused add");
            t.Resume(T0); t.Update(T0.AddHours(1));
            Eq(TimerPhase.Finished, t.Phase, "finished");
            True(t.AddTime(300000, T0.AddHours(1)), "snooze");
            Eq(TimerPhase.Running, t.Phase, "running again");
            Eq(7L, t.TaskId, "same task");
            Eq(300000L, t.RemainingMs(T0.AddHours(1)), "snooze length");
            var idle = new CountdownTimer();
            True(!idle.AddTime(1000, T0), "idle add rejected");
        }

        static void TimerCap()
        {
            var t = new CountdownTimer();
            t.Start(1, long.MaxValue / 2, T0);
            Eq(CountdownTimer.MaxDurationMs, t.RemainingMs(T0), "capped");
            True(!t.AddTime(1000, T0), "cannot exceed cap");
            bool threw = false;
            try { t.Start(1, 0, T0); } catch (ArgumentOutOfRangeException) { threw = true; }
            True(threw, "zero duration rejected");
        }

        static void TimerRestore()
        {
            var t = new CountdownTimer();
            t.Restore(3, 60000, T0.AddSeconds(30), false, 0, T0);
            Eq(TimerPhase.Running, t.Phase, "running restored");
            Eq(30000L, t.RemainingMs(T0), "remaining");

            t.Restore(3, 60000, T0.AddMinutes(-5), false, 0, T0);
            True(t.Update(T0), "overdue finishes on first update");

            t.Restore(3, 60000, T0.AddHours(-13), false, 0, T0);
            Eq(TimerPhase.Idle, t.Phase, "stale dropped");

            t.Restore(3, 60000, default(DateTime), true, 15000, T0);
            Eq(TimerPhase.Paused, t.Phase, "paused restored");
            Eq(15000L, t.RemainingMs(T0), "paused remaining");

            t.Restore(3, 60000, T0.AddDays(30), false, 0, T0);
            Eq(CountdownTimer.MaxDurationMs, t.RemainingMs(T0), "future clamp");

            t.Restore(0, 60000, T0, false, 0, T0);
            Eq(TimerPhase.Idle, t.Phase, "invalid task");
        }

        // ---- formatting ----

        static void Formats()
        {
            Eq("5:00", TimeFormat.Dot(300000), "dot 5m");
            Eq("4:59", TimeFormat.Dot(299000), "dot exact second");
            Eq("5:00", TimeFormat.Dot(299001), "dot ceil");
            Eq("0:01", TimeFormat.Dot(1), "dot last ms");
            Eq("0:00", TimeFormat.Dot(0), "dot zero");
            Eq("59:59", TimeFormat.Dot(3599000), "dot <1h");
            Eq("1h00", TimeFormat.Dot(3600000), "dot 1h");
            Eq("2h05", TimeFormat.Dot((2 * 3600 + 5 * 60) * 1000L), "dot 2h05");
            Eq("1:05:09", TimeFormat.Clock((3600 + 5 * 60 + 9) * 1000L), "clock");
            Eq("12:00", TimeFormat.Clock(720000), "clock <1h");
            Eq("5 min", TimeFormat.Human(300000), "human 5m");
            Eq("1 hr", TimeFormat.Human(3600000), "human 1h");
            Eq("1 hr 30 min", TimeFormat.Human(5400000), "human 1h30");
            Eq("45 sec", TimeFormat.Human(45000), "human sec");
            Eq("2 min 5 sec", TimeFormat.Human(125000), "human m s");
        }

        static void Parts()
        {
            Eq(5400000L, TimeFormat.FromParts(1, 30, 0), "1:30:00");
            Eq(TimeFormat.FromParts(23, 59, 59), TimeFormat.FromParts(99, 99, 99), "clamped");
            Eq(0L, TimeFormat.FromParts(-1, -1, -1), "negatives");
            Eq(42, TimeFormat.ParsePart("42", 59), "parse");
            Eq(59, TimeFormat.ParsePart("99999999999999", 59), "parse clamp");
            Eq(0, TimeFormat.ParsePart("4x", 59), "parse garbage");
            Eq(0, TimeFormat.ParsePart("", 59), "parse empty");
        }

        // ---- geometry ----

        static readonly RectI Work = new RectI(0, 0, 1920, 1040);

        static void SnapEdges()
        {
            var r = Geometry.Snap(new RectI(1850, 500, 44, 44), Work, 48, 8, true);
            Eq(1920 - 8 - 44, r.X, "snapped right");
            Eq(500, r.Y, "y unchanged");
            r = Geometry.Snap(new RectI(20, 1000, 44, 44), Work, 48, 8, true);
            Eq(8, r.X, "corner x");
            Eq(1040 - 8 - 44, r.Y, "corner y");
            r = Geometry.Snap(new RectI(900, 400, 44, 44), Work, 48, 8, true);
            Eq(900, r.X, "free x");
            Eq(400, r.Y, "free y");
            r = Geometry.Snap(new RectI(-300, -300, 44, 44), Work, 48, 8, true);
            Eq(8, r.X, "offscreen pulled back x");
            Eq(8, r.Y, "offscreen pulled back y");
        }

        static void SnapOff()
        {
            var r = Geometry.Snap(new RectI(1860, 500, 44, 44), Work, 48, 8, false);
            Eq(1860, r.X, "not snapped");
            r = Geometry.Snap(new RectI(5000, 500, 44, 44), Work, 48, 8, false);
            Eq(1920 - 44, r.X, "kept on screen");
        }

        static void SnapNegative()
        {
            var left = new RectI(-1280, 0, 1280, 984);
            var r = Geometry.Snap(new RectI(-1270, 300, 44, 44), left, 48, 8, true);
            Eq(-1272, r.X, "left monitor edge");
            Eq(Edges.Left, Geometry.DockedEdges(r, left, 8), "docked left");
        }

        static void Docked()
        {
            Eq(Edges.Right | Edges.Top, Geometry.DockedEdges(new RectI(1868, 8, 44, 44), Work, 8), "top-right");
            Eq(Edges.None, Geometry.DockedEdges(new RectI(900, 400, 44, 44), Work, 8), "floating");
        }

        static void FlingTest()
        {
            var r = Geometry.Fling(new RectI(100, 100, 44, 44), 1000, 0, 0.1, 400);
            Eq(200, r.X, "projected");
            r = Geometry.Fling(new RectI(100, 100, 44, 44), 100000, 0, 0.1, 400);
            Eq(500, r.X, "capped");
            r = Geometry.Fling(new RectI(100, 100, 44, 44), double.NaN, 0, 0.1, 400);
            Eq(100, r.X, "nan ignored");
        }

        static void PanelPlacementCorners()
        {
            // Dot in the top-right corner -> panel opens left and down.
            var dot = new RectI(1868, 8, 44, 44);
            var p = Geometry.PlacePanel(dot, Work, 340, 560, 20, 11, 220);
            True(p.OpensLeft && !p.OpensUp, "opens left/down");
            var card = new RectI(p.Window.X + 20, p.Window.Y + 20, p.Window.W - 40, p.Window.H - 40);
            True(card.Right <= Work.Right && card.Y >= Work.Y && card.Bottom <= Work.Bottom && card.X >= 0, "card on screen: " + card);
            Eq(dot.CenterX - 11, (double)card.Right, "card corner tucks under dot (x)");
            Eq(dot.CenterY + 11, (double)card.Y, "card corner tucks under dot (y)");
            Eq(dot.CenterX - p.Window.X, p.OriginX, "origin x");

            // Bottom-left -> right and up.
            dot = new RectI(8, 988, 44, 44);
            p = Geometry.PlacePanel(dot, Work, 340, 560, 20, 11, 220);
            True(!p.OpensLeft && p.OpensUp, "opens right/up");
            Eq(dot.CenterY - 11, (double)(p.Window.Bottom - 20), "card bottom at dot");
        }

        static void PanelSmallRoom()
        {
            var small = new RectI(0, 0, 800, 400);
            var p = Geometry.PlacePanel(new RectI(700, 150, 44, 44), small, 340, 560, 20, 11, 220);
            True(p.Window.H - 40 <= 400, "card fits small screen: " + p.Window);
            True(p.Window.Y + 20 >= 0 && p.Window.Bottom - 20 <= 400, "on screen");
        }

        static void Easing()
        {
            Eq(0.0, Geometry.EaseOutCubic(0), "cubic 0");
            Eq(1.0, Geometry.EaseOutCubic(1), "cubic 1");
            True(Math.Abs(Geometry.EaseOutBack(1, 1.2) - 1) < 1e-9, "back 1");
            True(Math.Abs(Geometry.EaseOutBack(0, 1.2)) < 1e-9, "back 0");
            True(Geometry.EaseOutBack(0.8, 1.2) > 1, "back overshoots");
        }

        // ---- serialization ----

        static void EscapeRoundtrip()
        {
            string s = "a\tb\\n\nc\r\\";
            Eq(s, StateSerializer.Unescape(StateSerializer.Escape(s)), "roundtrip");
            True(StateSerializer.Escape(s).IndexOfAny(new[] { '\t', '\n', '\r' }) < 0, "no raw separators");
        }

        static AppState Sample()
        {
            var st = new AppState();
            st.Settings.DockOpacity = DockOpacity.Transparent;
            st.Settings.FadeWhenFloating = true;
            st.Settings.Theme = ThemeMode.Light;
            st.Settings.Accent = 4;
            st.Settings.Window = 3;
            st.Settings.Sky = 4;
            st.Settings.Sfx = true;
            st.Settings.Crt = true;
            st.Settings.DotSize = 2;
            st.Settings.SnapToEdges = false;
            st.Settings.Sound = false;
            st.Settings.AutoCollapse = true;
            st.Settings.HasPosition = true;
            st.Settings.DotX = -1500;
            st.Settings.DotY = 321;
            st.Tasks.Add("Write\treport");
            var b = st.Tasks.Add("Call \\ Mom");
            st.Tasks.SetDone(b.Id, true);
            st.Tasks.Add("Ünïcødé ✓ 🎉");
            st.Timer.Start(b.Id, 600000, T0);
            return st;
        }

        static readonly TimeZoneInfo Utc = TimeZoneInfo.Utc;

        static GameOutcome Play(AppState s, DateTime now) { return GameRules.Reconcile(s, now, Utc, true); }

        static AppState Started()
        {
            var s = new AppState();
            GameRules.Reconcile(s, T0, Utc, true); // the first run, silent
            return s;
        }

        static void GameLevels()
        {
            Eq(100, GameRules.Cost(1), "level 1 costs 100");
            True(GameRules.Cost(20) > 2500 && GameRules.Cost(20) < 3000, "about 2,700 at level 20 (" + GameRules.Cost(20) + ")");
            int into, need;
            Eq(1, GameRules.LevelOf(99, out into, out need), "99 XP is still level 1");
            Eq(99, into, "into");
            Eq(100, need, "need");
            Eq(2, GameRules.LevelOf(100), "100 XP is level 2");
            Eq(3, GameRules.LevelOf(100 + GameRules.Cost(2)), "level 3");
            Eq("Novice", GameRules.Rank(4), "novice");
            Eq("Apprentice", GameRules.Rank(5), "apprentice");
            Eq("Pro", GameRules.Rank(29), "pro");
            Eq("Legend", GameRules.Rank(80), "legend");
        }

        static void GameFirstRun()
        {
            var s = new AppState();
            var a = s.Tasks.Add("old");
            s.Tasks.Toggle(a.Id);
            var o = GameRules.Reconcile(s, T0, Utc, true);
            Eq(T0.Date, s.Game.StartDay, "start day");
            Eq(10, s.Game.Earned, "history pays");
            Eq(0, o.Gained.Count, "but nothing to celebrate");
            Eq(0, o.NewBadges.Count, "badges earned quietly");
            True(s.Game.Badges.ContainsKey("first-step"), "first step is on the shelf");
            Eq(2, s.Game.Daily[T0.Date].Length, "an empty list draws only the quests it can do");
            Eq(0, Play(s, T0).Gained.Count, "a second run pays nothing new");
            for (int i = 0; i < 5; i++) s.Tasks.Add("more " + i);
            Play(s, T0);
            Eq(3, s.Game.Daily[T0.Date].Length, "a short draw tops up to three when there's more to do");
        }

        static void GameTasks()
        {
            var s = Started();
            var a = s.Tasks.Add("a");
            var b = s.Tasks.Add("b");
            s.Tasks.SetPriority(b.Id, 3);
            s.Tasks.Toggle(a.Id);
            var o = Play(s, T0);
            Eq(1, o.Gained.Count, "one payment");
            Eq(10, o.Gained[0].Amount, "+10");
            s.Tasks.Toggle(b.Id);
            Eq(15, Play(s, T0).Gained[0].Amount, "high priority +15");
            int earned = s.Game.Earned;
            s.Tasks.Toggle(b.Id);
            Play(s, T0);
            Eq(earned - 15, s.Game.Earned, "undo takes exactly 15 back");
            s.Tasks.Toggle(b.Id);
            Play(s, T0);
            Eq(earned, s.Game.Earned, "redo pays again, no more");
            s.Tasks.Remove(a.Id);
            Play(s, T0);
            Eq(earned, s.Game.Earned, "deleting a done task keeps its XP");
            var c = s.Tasks.Add("c");
            s.Tasks.Toggle(c.Id);
            GameRules.Reconcile(s, T0, Utc, false);
            Eq(earned + 10, s.Game.Earned, "a later task pays even if its id was used before");
        }

        static void GameCombo()
        {
            var s = Started();
            var pays = new List<int>();
            for (int i = 0; i < 5; i++)
            {
                var t = s.Tasks.Add("t" + i);
                s.Tasks.Toggle(t.Id);
                t.CompletedUtc = T0.AddMinutes(i * 9);
                pays.Add(Play(s, T0.AddMinutes(i * 9)).Gained[0].Combo);
            }
            Eq("100,100,125,125,150", string.Join(",", pays), "combo steps");
            var late = s.Tasks.Add("late");
            s.Tasks.Toggle(late.Id);
            late.CompletedUtc = T0.AddMinutes(36 + 11);
            Eq(100, Play(s, T0.AddMinutes(47)).Gained[0].Combo, "a gap over 10 minutes resets it");
            var old = s.Tasks.Add("seeded");
            s.Tasks.Toggle(old.Id);
            old.CompletedUtc = T0.AddMinutes(48);
            Eq(100, GameRules.Reconcile(s, T0.AddMinutes(48), Utc, false).Gained[0].Combo, "only live actions combo");
        }

        static void GameHabits()
        {
            var s = Started();
            var day = T0.Date;
            var h = s.Habits.Add(new Habit { Name = "Read", Created = day.AddDays(-5) }, day);
            var g = s.Habits.Add(new Habit { Name = "Gym", Created = day.AddDays(-5) }, day);
            s.Habits.Toggle(h.Id, day.AddDays(-2), day);
            s.Habits.Toggle(h.Id, day.AddDays(-1), day);
            Play(s, T0);
            Eq(11 + 12, s.Game.Earned, "check-ins pay 10 + streak");
            s.Habits.Toggle(h.Id, day, day);
            var o = Play(s, T0);
            True(o.Gained.Exists(e => e.Kind == XpKind.Habit && e.Amount == 13), "third day +13");
            True(o.Gained.Exists(e => e.Kind == XpKind.Milestone && e.Amount == 25), "3-day milestone +25");
            True(s.Game.Find("p" + day.ToString("yyyyMMdd")) == null, "not perfect while Gym is open");
            s.Habits.Toggle(g.Id, day, day);
            o = Play(s, T0);
            True(o.Gained.Exists(e => e.Kind == XpKind.Perfect && e.Amount == 50), "perfect day +50");
            s.Habits.Toggle(h.Id, day, day);
            Play(s, T0);
            True(s.Game.Find("p" + day.ToString("yyyyMMdd")) == null && s.Game.Find("h" + h.Id + ":" + day.ToString("yyyyMMdd")) == null, "undo takes back the check-in and the perfect day");
            True(s.Game.Find("m" + h.Id + ":3") == null, "and the milestone it reached");
        }

        static void GameQuests()
        {
            var s = Started();
            var day = T0.Date;
            var again = Started();
            Eq(string.Join(",", s.Game.Daily[day]), string.Join(",", again.Game.Daily[day]), "the same draw for the same day");
            s.Game.Daily[day] = new[] { "clear3", "xp100", "note" };
            var ts = new List<TodoItem>();
            for (int i = 0; i < 3; i++) { var t = s.Tasks.Add("t" + i); s.Tasks.Toggle(t.Id); t.CompletedUtc = T0.AddHours(i); ts.Add(t); Play(s, T0.AddHours(i)); }
            var q = GameRules.DailyQuests(s, day, Utc);
            True(q[0].Done && q[0].Progress == 3, "three cleared");
            True(s.Game.Find("q" + day.ToString("yyyyMMdd") + ":clear3") != null, "clear3 paid");
            Eq(30, q[1].Progress, "xp100 counts earned XP");
            s.Notes.Add("hello", T0);
            Play(s, T0.AddHours(3));
            True(GameRules.DailyQuests(s, day, Utc)[2].Done, "a note today counts");
            s.Tasks.Toggle(ts[0].Id);
            Play(s, T0.AddHours(3));
            True(s.Game.Find("q" + day.ToString("yyyyMMdd") + ":clear3") == null, "undo takes the quest back");
            var picks = GameRules.PickDaily(new AppState(), day, 12);
            True(picks.Length >= 2 && Array.IndexOf(picks, "high") < 0, "an empty app gets only quests it can do (" + string.Join(",", picks) + ")");
            True(GameRules.WeeklyQuest(s, day, Utc) != null, "a weekly challenge too");
        }

        static void GameBadges()
        {
            var s = Started();
            var t = s.Tasks.Add("a");
            s.Tasks.Toggle(t.Id);
            t.CompletedUtc = T0;
            var o = Play(s, T0);
            True(o.NewBadges.Exists(b => b.Id == "first-step"), "first step");
            True(o.NewBadges.Exists(b => b.Id == "inbox-zero"), "inbox zero");
            s.Tasks.Toggle(t.Id);
            Play(s, T0);
            var all = GameRules.Badges(s, T0.Date, Utc);
            Eq(22, all.Count, "twenty-two badges");
            True(all.Find(b => b.Id == "first-step").IsEarned, "kept after undo");
            var slayer = all.Find(b => b.Id == "slayer-1");
            True(!slayer.IsEarned && slayer.Progress == 0 && slayer.Target == 10, "locked ones show progress");
        }

        static void GameBuyFreeze()
        {
            var s = Started();
            True(!GameRules.BuyFreeze(s, T0), "not enough XP");
            for (int i = 0; i < 35; i++) { var t = s.Tasks.Add("t" + i); s.Tasks.Toggle(t.Id); t.CompletedUtc = T0.AddDays(-1); }
            GameRules.Reconcile(s, T0, Utc, false);
            int earned = s.Game.Earned, level = GameRules.LevelOf(earned);
            True(GameRules.BuyFreeze(s, T0), "bought");
            Eq(1, s.Habits.Freezes, "a freeze");
            Eq(s.Game.Earned - 300, s.Game.Balance, "300 spent");
            Eq(level, GameRules.LevelOf(s.Game.Earned), "level unchanged");
            s.Habits.Freezes = HabitMath.MaxFreezes;
            True(!GameRules.BuyFreeze(s, T0), "no room");
        }

        static void GameSerializer()
        {
            var s = Started();
            var t = s.Tasks.Add("a");
            s.Tasks.SetPriority(t.Id, 3);
            s.Tasks.Toggle(t.Id);
            Play(s, T0);
            var b = new AppState();
            True(StateSerializer.Read(StateSerializer.Write(s), b, T0), "read ok");
            Eq(s.Game.Earned, b.Game.Earned, "xp");
            Eq(s.Game.StartDay, b.Game.StartDay, "start day");
            Eq(s.Game.Ledger.Count, b.Game.Ledger.Count, "ledger");
            Eq(1, b.Game.Find("t" + t.Id).Flags & 1, "flags");
            Eq(string.Join(",", s.Game.Daily[T0.Date]), string.Join(",", b.Game.Daily[T0.Date]), "quest draw");
            True(b.Game.Badges.ContainsKey("first-step"), "badges");
            Eq(0, GameRules.Reconcile(b, T0, Utc, true).Gained.Count, "nothing pays twice after loading");
            var old = new AppState();
            StateSerializer.Read("Dailybolt 2\ntask\t1\t1\tdone before\n", old, T0);
            True(old.Game.StartDay == DateTime.MinValue && old.Game.Ledger.Count == 0, "an older save starts with no game");
        }

        static void FocusAdvance()
        {
            var s = Started();
            var t = s.Tasks.Add("Write report");
            s.Pomo.Start(FocusMode.Focus, t.Id, 25, T0);
            Eq(FocusMode.Idle, FocusRules.Advance(s, T0.AddMinutes(24), 5), "still focusing");
            Eq(FocusMode.Focus, FocusRules.Advance(s, T0.AddMinutes(25).AddSeconds(1), 5), "the focus block ends");
            Eq(1, s.Focus.Count, "logged");
            Eq(25, s.Focus[0].Minutes, "a full block");
            Eq("Write report", s.Focus[0].TaskText, "with its task");
            Eq(FocusMode.Break, s.Pomo.Mode, "the break starts");
            Eq(FocusMode.Break, FocusRules.Advance(s, T0.AddMinutes(31), 5), "the break ends");
            Eq(FocusMode.Idle, s.Pomo.Mode, "then it rests");
            s.Pomo.Start(FocusMode.Focus, 0, 25, T0);
            FocusRules.Advance(s, T0.AddHours(3), 5);
            Eq(FocusMode.Idle, s.Pomo.Mode, "a break that ended while the app was closed is skipped");
            Eq(2, s.Focus.Count, "but the focus still counts");
        }

        static void FocusStopEarly()
        {
            var s = Started();
            s.Pomo.Start(FocusMode.Focus, 0, 25, T0);
            s.Pomo.Clock.Pause(T0.AddMinutes(10));
            Eq(10, s.Pomo.MinutesDone(T0.AddMinutes(40)), "paused time doesn't count");
            var f = FocusRules.Finish(s, T0.AddMinutes(40));
            Eq(10, f.Minutes, "10 minutes logged");
            s.Pomo.Start(FocusMode.Focus, 0, 25, T0);
            True(FocusRules.Finish(s, T0.AddSeconds(50)) == null, "under a minute logs nothing");
            Eq(1, s.Focus.Count, "one session");
        }

        static void FocusXp()
        {
            var s = Started();
            int before = s.Game.Earned;
            s.Focus.Add(new FocusSession { StartUtc = T0.AddHours(-3), Minutes = 50 });
            s.Focus.Add(new FocusSession { StartUtc = T0.AddHours(-2), Minutes = 50 });
            s.Focus.Add(new FocusSession { StartUtc = T0.AddHours(-1), Minutes = 50 });
            Play(s, T0);
            int focusXp = 0;
            foreach (var e in s.Game.Ledger) if (e.Kind == XpKind.Focus) focusXp += e.Amount;
            Eq(120, focusXp, "150 minutes pay the 120 cap");
            Eq(0, Play(s, T0).Gained.Count, "nothing pays twice");
            var b = GameRules.Badges(s, T0.Date, Utc).Find(x => x.Id == "deep-focus");
            True(b.IsEarned, "a 50-minute block earns Deep Focus");
            Eq(22, GameRules.Badges(s, T0.Date, Utc).Count, "22 trophies");
        }

        static void JournalSet()
        {
            var s = new AppState();
            var d = T0.Date;
            True(Journal.Set(s, d, 4, "  Good   day "), "set");
            Eq("Good day", s.Journal[d].Line, "line tidied");
            True(!Journal.Set(s, d, 4, "Good day"), "same again is no change");
            True(Journal.Set(s, d, 9, "x"), "mood clamps");
            Eq(5, s.Journal[d].Mood, "to 5");
            True(Journal.Set(s, d, 0, ""), "clearing");
            True(!s.Journal.ContainsKey(d), "removes the entry");
        }

        static void StatsRange()
        {
            var s = Started();
            var a = s.Tasks.Add("a");
            s.Tasks.Toggle(a.Id);
            a.CompletedUtc = T0.AddDays(-1);
            var b = s.Tasks.Add("b");
            s.Tasks.Toggle(b.Id);
            b.CompletedUtc = T0;
            var c = s.Tasks.Add("c");
            s.Tasks.Toggle(c.Id);
            c.CompletedUtc = T0;
            s.Focus.Add(new FocusSession { StartUtc = T0, Minutes = 30 });
            Journal.Set(s, T0.Date, 4, "");
            Play(s, T0);
            var days = Stats.Range(s, T0.Date.AddDays(-6), T0.Date, Utc);
            Eq(7, days.Count, "a week of days");
            Eq(1, days[5].Tasks, "yesterday");
            Eq(2, days[6].Tasks, "today");
            Eq(30, days[6].Focus, "focus");
            Eq(4, days[6].Mood, "mood");
            Eq(3, Stats.Sum(days).Tasks, "sum");
            Eq(T0.Date, Stats.BestDay(s, Utc).Day, "today is the best day");
            s.Tasks.Remove(b.Id);
            Play(s, T0);
            Eq(2, Stats.Range(s, T0.Date, T0.Date, Utc)[0].Tasks, "a deleted task still counts");
        }

        static void ReviewWeek()
        {
            var s = Started();
            var today = T0.Date; // a Saturday
            var ws = HabitMath.WeekStart(today);
            var read = s.Habits.Add(new Habit { Name = "Read", Created = ws.AddDays(-7) }, today);
            var gym = s.Habits.Add(new Habit { Name = "Gym", Created = ws.AddDays(-7) }, today);
            for (var d = ws.AddDays(-7); d <= today; d = d.AddDays(1)) read.Checks.Add(d);
            gym.Checks.Add(ws);
            gym.Checks.Add(ws.AddDays(2));
            var t = s.Tasks.Add("a");
            s.Tasks.Toggle(t.Id);
            t.CompletedUtc = T0;
            Play(s, T0);
            var r = Review.For(s, ws, today, Utc);
            Eq(1, r.Week.Tasks, "tasks this week");
            Eq(8, r.Week.Checks, "check-ins this week");
            True(r.Streaks.Count >= 1 && r.Streaks[0].Key.Name == "Read" && r.Streaks[0].Value == 13, "Read is the longest streak (" + (r.Streaks.Count > 0 ? r.Streaks[0].Value : 0) + ")");
            True(r.Wins.Exists(w => w.Contains("Read streak")), "a win names it");
            True(r.Suggestion.StartsWith("Gym: 2 of 5"), "suggests the weakest habit: " + r.Suggestion);
            True(r.Suggestion.Contains("after Read"), "stacked on the strongest");
        }

        static void StackingNudge()
        {
            var s = new AppState();
            var day = T0.Date;
            var coffee = s.Habits.Add(new Habit { Name = "Coffee" }, day);
            var read = s.Habits.Add(new Habit { Name = "Read", After = coffee.Id }, day);
            True(Stacking.Nudge(s, day) == null, "nothing before the anchor is done");
            coffee.Checks.Add(day);
            Eq("Coffee done. Read is next in your stack.", Stacking.Nudge(s, day), "nudge");
            Eq("after Coffee", Stacking.AfterText(s, read), "schedule line");
            read.Checks.Add(day);
            True(Stacking.Nudge(s, day) == null, "quiet once both are done");
        }

        static void ExtrasSerializer()
        {
            var s = Started();
            var a = s.Habits.Add(new Habit { Name = "A" }, T0.Date);
            s.Habits.Add(new Habit { Name = "B", After = a.Id }, T0.Date);
            s.Focus.Add(new FocusSession { StartUtc = T0, Minutes = 25, TaskId = 3, TaskText = "tab\there" });
            Journal.Set(s, T0.Date, 3, "fine, really");
            s.ReviewSeen = HabitMath.WeekStart(T0.Date);
            s.Settings.FocusMinutes = 50;
            s.Settings.BreakMinutes = 10;
            s.Pomo.Start(FocusMode.Focus, 7, 25, T0);
            var b = new AppState();
            True(StateSerializer.Read(StateSerializer.Write(s), b, T0.AddMinutes(5)), "read");
            Eq(a.Id, b.Habits.Snapshot()[1].After, "stack");
            Eq("tab\there", b.Focus[0].TaskText, "focus text");
            Eq("fine, really", b.Journal[T0.Date].Line, "journal");
            Eq(s.ReviewSeen, b.ReviewSeen, "review seen");
            Eq(50, b.Settings.FocusMinutes, "focus length");
            Eq(10, b.Settings.BreakMinutes, "break length");
            Eq(FocusMode.Focus, b.Pomo.Mode, "pomodoro restored");
            Eq(7L, b.Pomo.TaskId, "its task");
            Eq(20 * 60000L, b.Pomo.Clock.RemainingMs(T0.AddMinutes(5)), "its time left");
            var c = new AppState();
            StateSerializer.Read("Dailybolt 2\nopt\tfocusMin\t33\nhabit\t1\t0\t127\t3\t-1\t0\t0\t20261001\t20261001\tflame\tOld\n", c, T0);
            Eq(25, c.Settings.FocusMinutes, "an odd length falls back to 25");
            Eq(0L, c.Habits.Snapshot()[0].After, "an older habit line has no stack");
        }

        static void BackupsDaily()
        {
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "dailybolt-test-" + Guid.NewGuid().ToString("N"));
            try
            {
                True(Backups.Daily(dir, "one", T0.Date, false) != null, "first of the day");
                True(Backups.Daily(dir, "two", T0.Date, false) == null, "once a day");
                Eq("one", System.IO.File.ReadAllText(Backups.List(dir)[0]), "kept the first");
                Backups.Daily(dir, "three", T0.Date, true);
                Eq("three", System.IO.File.ReadAllText(Backups.List(dir)[0]), "forced copy replaces it");
                for (int i = 1; i <= 20; i++) Backups.Daily(dir, "d" + i, T0.Date.AddDays(i), false);
                var all = Backups.List(dir);
                Eq(14, all.Count, "14 kept");
                True(all[0].EndsWith(T0.Date.AddDays(20).ToString("yyyy-MM-dd") + ".dat"), "newest first");
                Backups.Tagged(dir, "x", "before-import", T0);
                Eq(14, Backups.List(dir).Count, "a tagged copy sits outside the rotation");
            }
            finally { try { System.IO.Directory.Delete(dir, true); } catch (System.IO.IOException) { } }
        }

        static AppState Rich()
        {
            var s = Started();
            var t = s.Tasks.Add("Call \"Bob\", then\teat");
            s.Tasks.SetTags(t.Id, new[] { "home", "calls" });
            s.Tasks.SetPriority(t.Id, 3);
            s.Tasks.SetDue(t.Id, T0.Date.AddDays(2));
            s.Tasks.SetNotes(t.Id, "line 1\nline 2 \\ backslash");
            var d = s.Tasks.Add("done one");
            s.Tasks.Toggle(d.Id);
            d.CompletedUtc = T0;
            var h = s.Habits.Add(new Habit { Name = "Run", Icon = "run", Color = 3, Kind = ScheduleKind.Weekdays, DaysMask = 5, ReminderMinutes = 450, Created = T0.Date.AddDays(-5) }, T0.Date);
            h.Checks.Add(T0.Date.AddDays(-4));
            h.Checks.Add(T0.Date.AddDays(-2));
            s.Notes.Add("# Ideas\n- [ ] one", T0);
            s.Focus.Add(new FocusSession { StartUtc = T0, Minutes = 25, TaskId = t.Id, TaskText = t.Text });
            Journal.Set(s, T0.Date, 5, "Great \u00e9t\u00e9 \ud83d\ude00");
            Play(s, T0);
            return s;
        }

        static void JsonRoundTrip()
        {
            var s = Rich();
            string json = Transfer.ToJson(s, T0);
            True(json.Contains("\"app\": \"Dailybolt\"") && json.Contains("\"due\": \"2026-10-26\""), "readable JSON");
            var b = new AppState();
            True(Transfer.FromJson(json, b, T0), "imports");
            Eq(StateSerializer.Write(s), StateSerializer.Write(b), "same save after the round trip");
        }

        static void JsonReject()
        {
            var b = new AppState();
            True(!Transfer.FromJson("{\"app\": \"Other\"}", b, T0), "another app");
            True(!Transfer.FromJson("{ broken", b, T0), "broken JSON");
            True(!Transfer.FromJson("", b, T0), "empty");
        }

        static void CsvRoundTrip()
        {
            var s = Rich();
            string tasks = Transfer.TasksCsv(s), habits = Transfer.HabitsCsv(s);
            True(tasks.StartsWith("text,done,completed,due,priority,tags,notes"), "tasks header");
            var rows = Transfer.ParseCsv(tasks);
            Eq("Call \"Bob\", then eat", rows[1][0], "quotes and commas survive");
            Eq("line 1\nline 2 \\ backslash", rows[1][6], "multi-line notes survive");
            var b = new AppState();
            Eq("Added 2 tasks.", Transfer.ImportCsv(tasks, b, T0.Date), "tasks in");
            var t = b.Tasks.Snapshot()[0];
            Eq(3, t.Priority, "priority");
            Eq(T0.Date.AddDays(2), t.Due, "due");
            Eq("home,calls", string.Join(",", t.Tags), "tags");
            True(b.Tasks.Snapshot()[1].Done, "done");
            Eq("Added 0 tasks (2 already there).", Transfer.ImportCsv(tasks, b, T0.Date), "not doubled");
            Eq("Added 1 habit.", Transfer.ImportCsv(habits, b, T0.Date), "habits in");
            var h = b.Habits.Snapshot()[0];
            Eq("Run|run|3|Weekdays|5|450", h.Name + "|" + h.Icon + "|" + h.Color + "|" + h.Kind + "|" + h.DaysMask + "|" + h.ReminderMinutes, "habit fields");
            Eq(2, h.Checks.Count, "check-ins");
            h.Checks.Clear();
            Eq("Added 0 habits, merged check-ins into 1.", Transfer.ImportCsv(habits, b, T0.Date), "same name merges");
            Eq(2, h.Checks.Count, "check-ins merged back");
            True(Transfer.ImportCsv("a,b\n1,2", b, T0.Date) == null, "an unknown CSV is refused");
        }

        static void NoteStoreOrder()
        {
            var s = new NoteStore();
            var a = s.Add("# Groceries\n- milk", T0);
            var b = s.Add("Call mum", T0.AddMinutes(1));
            var c = s.Add("Ideas\n**big** one", T0.AddMinutes(2));
            Eq("c,b,a", Ids(s.Query(false, ""), a, b, c), "newest first");
            s.SetPinned(a.Id, true);
            Eq("a,c,b", Ids(s.Query(false, ""), a, b, c), "pinned first");
            s.SetBody(b.Id, "Call mum today", T0.AddMinutes(5));
            Eq("a,b,c", Ids(s.Query(false, ""), a, b, c), "edit moves up");
            Eq("a", Ids(s.Query(false, "MILK groc"), a, b, c), "every word, any case");
            Eq("", Ids(s.Query(false, "milk bread"), a, b, c), "all words must match");
            Eq(3, s.CountWhere(false), "live count");
            Eq(4L, s.Add("x", T0).Id, "ids keep rising");
        }

        static string Ids(List<Note> list, Note a, Note b, Note c)
        {
            var names = new List<string>();
            foreach (var n in list) names.Add(n.Id == a.Id ? "a" : n.Id == b.Id ? "b" : n.Id == c.Id ? "c" : "?");
            return string.Join(",", names);
        }

        static void NoteStoreTrash()
        {
            var s = new NoteStore();
            var a = s.Add("one", T0);
            var b = s.Add("two", T0);
            s.SetPinned(a.Id, true);
            True(s.SetTrashed(a.Id, true, T0.AddHours(1)), "binned");
            Eq(1, s.Query(false, "").Count, "gone from notes");
            Eq(1, s.Query(true, "").Count, "in the trash");
            True(s.Query(true, "")[0].Pinned, "keeps its pin for when it comes back");
            True(s.SetTrashed(a.Id, false, T0.AddHours(2)), "restored");
            Eq(a.Id, s.Query(false, "")[0].Id, "back on top");
            s.SetTrashed(a.Id, true, T0);
            s.SetTrashed(b.Id, true, T0);
            s.Add("three", T0);
            Eq(2, s.EmptyTrash(), "emptied");
            Eq(1, s.Count, "the live note stays");
            Eq(0, s.EmptyTrash(), "nothing left to empty");
            True(s.Delete(s.Snapshot()[0].Id) && s.Count == 0, "delete for good");
        }

        static void NoteStoreChanged()
        {
            var s = new NoteStore();
            int n = 0;
            s.Changed += () => n++;
            var a = s.Add("hi", T0);
            True(!s.SetBody(a.Id, "hi\r\n  ", T0.AddMinutes(1)), "trailing space is no change");
            True(!s.SetPinned(a.Id, false), "already unpinned");
            True(!s.SetTrashed(a.Id, false, T0), "already live");
            True(!s.SetBody(99, "x", T0), "unknown id");
            Eq(1, n, "only the add raised");
            Eq(T0, a.UpdatedUtc, "no-op keeps the time");
            s.SetBody(a.Id, "a\r\nb\u0001", T0);
            Eq("a\nb", a.Body, "CRLF to LF, control chars dropped");
            Eq(NoteStore.MaxLength, s.Add(new string('x', NoteStore.MaxLength + 50), T0).Body.Length, "capped");
        }

        static void NoteTextParse()
        {
            Eq(LineKind.Heading, NoteText.Parse("# Plan").Kind, "heading");
            Eq("Plan", NoteText.Parse("## Plan").Text, "heading text");
            Eq(LineKind.Text, NoteText.Parse("#hashtag").Kind, "no space, no heading");
            Eq(LineKind.Bullet, NoteText.Parse("- milk").Kind, "dash bullet");
            Eq(LineKind.Bullet, NoteText.Parse("* milk").Kind, "star bullet");
            Eq(1, NoteText.Parse("  - eggs").Indent, "indent");
            Eq(LineKind.Todo, NoteText.Parse("- [ ] call").Kind, "todo");
            Eq("call", NoteText.Parse("- [ ] call").Text, "todo text");
            Eq(LineKind.Done, NoteText.Parse("- [X] call").Kind, "done, any case");
            Eq(LineKind.Text, NoteText.Parse("-not a bullet").Kind, "needs the space");
            Eq("a|b|c", string.Join("|", NoteText.Spans("a**b**c")), "bold span");
            Eq("|b|", string.Join("|", NoteText.Spans("**b**")), "only bold");
            Eq("a **b", string.Join("|", NoteText.Spans("a **b")), "unpaired stays");
            Eq("x|y|z|w|", string.Join("|", NoteText.Spans("x**y**z**w**")), "two spans");
            var n = new Note { Body = "\n# Groceries\n\n- [ ] milk\n- eggs" };
            Eq("Groceries", n.Title, "title skips blanks and marks");
            Eq("milk", n.Preview, "preview is the next line");
            Eq("", new Note().Title, "empty note");
        }

        static void NoteTextToggle()
        {
            string body = "# List\n- [ ] milk\n  - [x] eggs\nplain";
            string once = NoteText.Toggle(body, 1);
            Eq("# List\n- [x] milk\n  - [x] eggs\nplain", once, "tick");
            Eq("# List\n- [x] milk\n  - [ ] eggs\nplain", NoteText.Toggle(once, 2), "untick keeps indent");
            Eq(body, NoteText.Toggle(body, 0), "heading isn't a checkbox");
            Eq(body, NoteText.Toggle(body, 9), "out of range");
            Eq("1 / 2", NoteText.Progress(body), "progress");
            Eq("", NoteText.Progress("no boxes"), "no progress without boxes");
        }

        static void NoteSerializer()
        {
            var a = new AppState();
            var n1 = a.Notes.Add("# Title\n\ttab and \\ slash\n- [ ] box", T0);
            var n2 = a.Notes.Add("binned", T0.AddDays(1));
            a.Notes.SetPinned(n1.Id, true);
            a.Notes.SetTrashed(n2.Id, true, T0.AddDays(2));
            var b = new AppState();
            True(StateSerializer.Read(StateSerializer.Write(a), b, T0), "read ok");
            Eq(2, b.Notes.Count, "count");
            var r1 = b.Notes.Find(n1.Id);
            Eq(n1.Body, r1.Body, "body with tabs, slashes and lines");
            True(r1.Pinned && !r1.Trashed, "pinned");
            Eq(T0, r1.UpdatedUtc, "edit time");
            True(b.Notes.Find(n2.Id).Trashed, "trashed");
            Eq(T0.AddDays(2), b.Notes.Find(n2.Id).UpdatedUtc, "binned time");
            Eq(3L, b.Notes.Add("next", T0).Id, "ids continue");

            var old = new AppState();
            True(StateSerializer.Read("Dailybolt 2\ntask\t1\t0\tBuy milk\n", old, T0), "older save reads");
            Eq(0, old.Notes.Count, "no notes in an older save");
            Eq(1, old.Tasks.Count, "its task is kept");
            var bad = new AppState();
            StateSerializer.Read("Dailybolt 2\nnote\tx\t0\t0\t0\tbad id\nnote\t5\t1\n", bad, T0);
            Eq(0, bad.Notes.Count, "broken note lines are skipped");
        }

        static void SerializerRoundtrip()
        {
            var a = Sample();
            string text = StateSerializer.Write(a);
            var b = new AppState();
            True(StateSerializer.Read(text, b, T0.AddMinutes(1)), "read ok");
            Eq(a.Tasks.Count, b.Tasks.Count, "task count");
            for (int i = 0; i < a.Tasks.Count; i++)
            {
                Eq(a.Tasks[i].Id, b.Tasks[i].Id, "id " + i);
                Eq(a.Tasks[i].Text, b.Tasks[i].Text, "text " + i);
                Eq(a.Tasks[i].Done, b.Tasks[i].Done, "done " + i);
            }
            var s = b.Settings;
            Eq(DockOpacity.Transparent, s.DockOpacity, "dock");
            True(s.FadeWhenFloating && !s.SnapToEdges && !s.Sound && s.AutoCollapse, "bools");
            Eq(ThemeMode.Light, s.Theme, "theme");
            Eq(4, s.Accent, "accent");
            Eq(3, s.Window, "window colour");
            Eq(4, s.Sky, "sky");
            True(s.Sfx && s.Crt, "sound effects and scan lines");
            Eq(2, s.DotSize, "size");
            True(s.HasPosition, "has pos");
            Eq(-1500, s.DotX, "x");
            Eq(321, s.DotY, "y");
            Eq(TimerPhase.Running, b.Timer.Phase, "timer phase");
            Eq(a.Timer.TaskId, b.Timer.TaskId, "timer task");
            Eq(540000L, b.Timer.RemainingMs(T0.AddMinutes(1)), "timer remaining");

            a.Timer.Pause(T0.AddMinutes(2));
            var c = new AppState();
            StateSerializer.Read(StateSerializer.Write(a), c, T0.AddDays(1));
            Eq(TimerPhase.Paused, c.Timer.Phase, "paused survives");
            Eq(480000L, c.Timer.RemainingMs(T0.AddDays(1)), "paused remaining");
        }

        static void SerializerGarbage()
        {
            var st = new AppState();
            True(!StateSerializer.Read("not a dailybolt file", st, T0), "bad header rejected");
            string text = StateSerializer.Header + "\nopt\tdock\tbanana\ntask\tx\t0\tbad id\ntask\t4\t1\tok\ntask\t9\nzzz\ttimer\ntimer\t99\t1\t2\t0\t0\n\n";
            True(StateSerializer.Read(text, st, T0), "lenient read");
            Eq(1, st.Tasks.Count, "only valid task");
            Eq("ok", st.Tasks[0].Text, "task text");
            Eq(TimerPhase.Idle, st.Timer.Phase, "timer for missing task dropped");
            Eq(DockOpacity.Semi, st.Settings.DockOpacity, "bad opt falls back");
        }

        static void SerializerClamp()
        {
            var st = new AppState();
            StateSerializer.Read(StateSerializer.Header + "\nopt\tdock\t9\nopt\taccent\t77\nopt\tdotSize\t-3\nopt\ttheme\t5\nopt\twindow\t40\nopt\tsky\t-2\n", st, T0);
            Eq(DockOpacity.Semi, st.Settings.DockOpacity, "dock");
            Eq(0, st.Settings.Accent, "accent");
            Eq(1, st.Settings.DotSize, "size");
            Eq(ThemeMode.Dark, st.Settings.Theme, "theme");
            Eq(0, st.Settings.Window, "window colour");
            Eq(0, st.Settings.Sky, "sky");
        }

        static void StorageFiles()
        {
            string dir = Path.Combine(Path.GetTempPath(), "dailybolt-test-" + Guid.NewGuid().ToString("N"));
            try
            {
                var storage = new Storage(dir);
                var empty = storage.Load(T0);
                Eq(0, empty.Tasks.Count, "fresh load empty");

                var a = Sample();
                storage.Save(a);
                a.Tasks.Add("fourth");
                storage.Save(a);
                True(File.Exists(storage.BackupPath), "backup kept");
                True(!File.Exists(storage.Path + ".tmp"), "temp cleaned");
                Eq(4, storage.Load(T0).Tasks.Count, "latest loaded");

                File.WriteAllText(storage.Path, "corrupted!!");
                Eq(3, storage.Load(T0).Tasks.Count, "backup used when main corrupt");
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch (IOException) { }
            }
        }

        static void NotesNormalize()
        {
            Eq("line one\nline two\n\tindented", TodoStore.NormalizeNotes("line one\r\nline two\r\tindented  \n \n"), "normalized");
            Eq("ab", TodoStore.NormalizeNotes("a\u0001b"), "control removed");
            Eq("", TodoStore.NormalizeNotes(null), "null");
            True(TodoStore.NormalizeNotes(new string('x', 9000)).Length == TodoStore.MaxNotesLength, "capped");
        }

        static void NotesSet()
        {
            var s = new TodoStore();
            var a = s.Add("a");
            int n = 0;
            s.Changed += () => n++;
            True(s.SetNotes(a.Id, "remember the milk  "), "set");
            Eq("remember the milk", a.Notes, "trimmed");
            True(!s.SetNotes(a.Id, "remember the milk"), "same text is a no-op");
            True(!s.SetNotes(999, "x"), "unknown id");
            Eq(1, n, "one change");
        }

        static void CompletedList()
        {
            var s = new TodoStore();
            var a = s.Add("a"); var b = s.Add("b"); var c = s.Add("c");
            s.SetDone(a.Id, true);
            System.Threading.Thread.Sleep(15);
            s.Toggle(c.Id);
            var done = s.Completed();
            Eq(2, done.Count, "two done");
            Eq(c.Id, done[0].Id, "newest first");
            True(s.SetDone(c.Id, false), "restore");
            Eq(1, s.Completed().Count, "one left in completed");
            Eq(c.Id, s[2].Id, "restored task keeps its place");
            Eq(2, s.RemainingCount, "restored counts as remaining");
        }

        static void SerializerNotes()
        {
            var a = new AppState();
            var t = a.Tasks.Add("Write\treport");
            a.Tasks.SetNotes(t.Id, "Section 1\nSection 2 \\ tab\there");
            a.Tasks.SetDone(t.Id, true);
            a.Settings.TuckIntoEdges = false;
            var b = new AppState();
            True(StateSerializer.Read(StateSerializer.Write(a), b, T0), "read");
            Eq(a.Tasks[0].Notes, b.Tasks[0].Notes, "notes");
            Eq(a.Tasks[0].CompletedUtc, b.Tasks[0].CompletedUtc, "completed time");
            True(!b.Settings.TuckIntoEdges, "tuck setting");
        }

        static void SerializerOldFormat()
        {
            var st = new AppState();
            True(StateSerializer.Read(StateSerializer.Header + "\ntask\t3\t1\tOld task\n", st, T0), "read");
            Eq("Old task", st.Tasks[0].Text, "text");
            Eq("", st.Tasks[0].Notes, "no notes");
            True(st.Tasks[0].Done, "done");
            True(st.Settings.TuckIntoEdges, "tuck defaults on");
        }

        static void TuckGeometry()
        {
            Edges tucked;
            var right = Geometry.Tuck(new RectI(1868, 400, 44, 44), Work, 8, Edges.Left | Edges.Right | Edges.Top | Edges.Bottom, out tucked);
            Eq(Edges.Right, tucked, "right");
            Eq(1920.0, right.CenterX, "centre on the right edge");
            Eq(400, right.Y, "y kept");
            Eq(Edges.Right, Geometry.TuckedEdge(right, Work), "detected");
            True(Geometry.DockedEdges(right, Work, 8).HasFlag(Edges.Right), "still counts as docked");

            var corner = Geometry.Tuck(new RectI(8, 988, 44, 44), Work, 8, Edges.Left | Edges.Bottom, out tucked);
            Eq(Edges.Left, tucked, "corner prefers the side");
            Eq(0.0, corner.CenterX, "half hidden in the left side");
            Eq(988, corner.Y, "flush with the bottom corner");

            var top = Geometry.Tuck(new RectI(900, 8, 44, 44), Work, 8, Edges.Top, out tucked);
            Eq(Edges.Top, tucked, "top");
            Eq(0.0, top.CenterY, "centre on the top edge");

            // Re-snapping a tucked dot brings it back in, then it tucks again.
            var back = Geometry.Snap(right, Work, 48, 8, true);
            Eq(1920 - 8 - 44, back.X, "snap pulls a tucked dot fully on screen");
        }

        static void TuckBlocked()
        {
            Edges tucked;
            var r = Geometry.Tuck(new RectI(1868, 400, 44, 44), Work, 8, Edges.Left, out tucked);
            Eq(Edges.None, tucked, "right edge not allowed");
            Eq(1868, r.X, "unchanged");
            r = Geometry.Tuck(new RectI(900, 400, 44, 44), Work, 8, Edges.Left | Edges.Right | Edges.Top | Edges.Bottom, out tucked);
            Eq(Edges.None, tucked, "floating dot never tucks");
            Eq(Edges.None, Geometry.TuckedEdge(r, Work), "nothing poking out");
        }

        static void CompactTime()
        {
            Eq("45s", TimeFormat.Compact(45000), "seconds");
            Eq("1s", TimeFormat.Compact(1), "last second");
            Eq("5m", TimeFormat.Compact(4 * 60000 + 1000), "rounds minutes up");
            Eq("60m", TimeFormat.Compact(3599000), "under an hour");
            Eq("2h", TimeFormat.Compact(3600000 + 1000), "rounds hours up");
        }

        static void DayBoundary()
        {
            var d = new DateTime(2026, 12, 9);
            Eq(d.AddDays(-1), Days.Key(d.AddHours(3).AddMinutes(59)), "03:59 counts as yesterday");
            Eq(d, Days.Key(d.AddHours(4)), "04:00 starts today");
            Eq(d, Days.Key(d.AddHours(23).AddMinutes(59)), "late evening is today");
            Eq(d, Days.Key(d.AddDays(1).AddHours(1)), "1 am next morning still today");
        }

        static TimeZoneInfo Zone(string id)
        {
            return TimeZoneInfo.FindSystemTimeZoneById(id);
        }

        static void DayKeysDst()
        {
            var ny = Zone("Eastern Standard Time");
            // US DST starts 2026-03-08 02:00 local (clocks jump to 03:00). 10:00 local on both sides.
            var before = new DateTime(2026, 3, 7, 15, 0, 0, DateTimeKind.Utc); // 10:00 EST
            var after = new DateTime(2026, 3, 8, 14, 0, 0, DateTimeKind.Utc);  // 10:00 EDT
            Eq(new DateTime(2026, 3, 7), Days.KeyUtc(before, ny), "day before DST");
            Eq(new DateTime(2026, 3, 8), Days.KeyUtc(after, ny), "DST day");
            Eq(1.0, (Days.KeyUtc(after, ny) - Days.KeyUtc(before, ny)).TotalDays, "exactly one day apart (a 23h day)");
            // DST ends 2026-11-01: 1:30 am happens twice, both count as Oct 31 (before 4 am).
            Eq(new DateTime(2026, 10, 31), Days.KeyUtc(new DateTime(2026, 11, 1, 5, 30, 0, DateTimeKind.Utc), ny), "first 1:30");
            Eq(new DateTime(2026, 10, 31), Days.KeyUtc(new DateTime(2026, 11, 1, 6, 30, 0, DateTimeKind.Utc), ny), "second 1:30");
            // Same instant, different zones, different local days.
            var instant = new DateTime(2026, 12, 9, 23, 0, 0, DateTimeKind.Utc);
            Eq(new DateTime(2026, 12, 9), Days.KeyUtc(instant, Zone("GMT Standard Time")), "London 23:00");
            Eq(new DateTime(2026, 12, 10), Days.KeyUtc(instant, Zone("Tokyo Standard Time")), "Tokyo is already 08:00 on the 10th");
        }

        static void CompletedPerDayTest()
        {
            var utc = TimeZoneInfo.Utc;
            var now = new DateTime(2026, 12, 9, 12, 0, 0, DateTimeKind.Utc);
            var items = new List<TodoItem>
            {
                new TodoItem(1, "a", true) { CompletedUtc = now.AddHours(-1) },              // today
                new TodoItem(2, "b", true) { CompletedUtc = new DateTime(2026, 12, 9, 3, 0, 0, DateTimeKind.Utc) }, // 3am -> yesterday
                new TodoItem(3, "c", true) { CompletedUtc = now.AddDays(-6) },               // oldest slot
                new TodoItem(4, "d", true) { CompletedUtc = now.AddDays(-7) },               // out of range
                new TodoItem(5, "e", false),                                                  // active
                new TodoItem(6, "f", true),                                                   // no time (old save)
            };
            var counts = Days.CompletedPerDay(items, now, utc, 7);
            Eq(1, counts[6], "today");
            Eq(1, counts[5], "yesterday (before 4 am)");
            Eq(1, counts[0], "six days ago");
            int sum = 0; foreach (var c in counts) sum += c;
            Eq(3, sum, "nothing else counted");
        }

        static void GreetingNudge()
        {
            Eq("Good morning", Days.Greeting(new DateTime(2026, 1, 1, 7, 0, 0)), "morning");
            Eq("Good evening", Days.Greeting(new DateTime(2026, 1, 1, 19, 0, 0)), "evening");
            Eq("Late shift", Days.Greeting(new DateTime(2026, 1, 1, 2, 0, 0)), "night");
            True(Days.Nudge(3, 0).StartsWith("3 tasks waiting"), "waiting");
            True(Days.Nudge(1, 0).StartsWith("1 task waiting"), "singular");
            True(Days.Nudge(2, 4).StartsWith("4 done today, 2 to go"), "momentum");
            True(Days.Nudge(0, 2).StartsWith("2 tasks done and nothing left"), "all done");
        }

        static void LegacyAdoption()
        {
            string root = Path.Combine(Path.GetTempPath(), "dailybolt-legacy-" + Guid.NewGuid().ToString("N"));
            try
            {
                string oldDir = Path.Combine(root, "BoldList"), newDir = Path.Combine(root, "Dailybolt");
                Directory.CreateDirectory(oldDir);
                File.WriteAllText(Path.Combine(oldDir, Storage.LegacyFileName), StateSerializer.LegacyHeader + "\ntask\t1\t0\tFrom BoldList\tnotes\n".Replace("\tnotes", ""));
                File.WriteAllText(Path.Combine(oldDir, Storage.LegacyFileName + ".bak"), StateSerializer.LegacyHeader + "\n");
                var storage = new Storage(newDir);
                True(storage.AdoptLegacy(oldDir), "adopted");
                Eq("From BoldList", storage.Load(T0).Tasks[0].Text, "old task loads");
                True(File.Exists(Path.Combine(oldDir, Storage.LegacyFileName)), "old file kept as backup");
                True(!storage.AdoptLegacy(oldDir), "never twice / never over new data");
                storage.Save(storage.Load(T0));
                True(File.ReadAllText(storage.Path).StartsWith(StateSerializer.Header + "\n"), "saves with the new header");
            }
            finally
            {
                try { Directory.Delete(root, true); } catch (IOException) { }
            }
        }

        // ---- habits ----

        static readonly DateTime Mon = new DateTime(2026, 11, 30); // a Monday

        static HabitStore StoreWith(out Habit h, ScheduleKind kind = ScheduleKind.Daily, int mask = 0x7F, int times = 3)
        {
            var s = new HabitStore();
            h = s.Add(new Habit { Name = "Read", Kind = kind, DaysMask = mask, TimesPerWeek = times }, Mon);
            return s;
        }

        static void CheckDays(Habit h, DateTime from, int count)
        {
            for (int i = 0; i < count; i++) h.Checks.Add(from.AddDays(i));
        }

        static void StreakDaily()
        {
            Habit h; StoreWith(out h);
            CheckDays(h, Mon, 5);
            Eq(5, HabitMath.Current(h, Mon.AddDays(4)), "five in a row");
            Eq(5, HabitMath.Current(h, Mon.AddDays(5)), "today not done yet: still 5 (pending)");
            Eq(0, HabitMath.Current(h, Mon.AddDays(6)), "yesterday missed: broken");
            Eq(0, HabitMath.Current(new Habit { Name = "x", Created = Mon }, Mon), "new habit is 0");
        }

        static void StreakWeekdays()
        {
            Habit h; StoreWith(out h, ScheduleKind.Weekdays, 0x1F); // Mon-Fri
            CheckDays(h, Mon, 5);              // Mon..Fri
            h.Checks.Add(Mon.AddDays(7));      // next Monday
            Eq(6, HabitMath.Current(h, Mon.AddDays(8)), "weekend skipped, Tuesday pending");
            True(!h.IsDue(Mon.AddDays(5)), "Saturday off");
            h.Checks.Add(Mon.AddDays(5));      // a bonus Saturday check counts
            Eq(7, HabitMath.Current(h, Mon.AddDays(8)), "bonus day counts");
        }

        static void StreakWeekly()
        {
            Habit h; StoreWith(out h, ScheduleKind.Weekly, 0x7F, 3);
            CheckDays(h, Mon, 3);                       // week 1 met
            h.Checks.Add(Mon.AddDays(8)); h.Checks.Add(Mon.AddDays(10)); h.Checks.Add(Mon.AddDays(13)); // week 2 met
            h.Checks.Add(Mon.AddDays(14));              // week 3: 1 of 3 so far
            Eq(2, HabitMath.Current(h, Mon.AddDays(16)), "two weeks met, current week pending");
            h.Checks.Add(Mon.AddDays(15)); h.Checks.Add(Mon.AddDays(16));
            Eq(3, HabitMath.Current(h, Mon.AddDays(16)), "third week met");
            Eq(0, HabitMath.Current(h, Mon.AddDays(28)), "a failed week breaks it");
            True(HabitMath.NeedsToday(h, Mon.AddDays(21)) , "needs check-ins while the week's target is unmet");
        }

        static void StreakBestRate()
        {
            Habit h; StoreWith(out h);
            CheckDays(h, Mon, 5);
            CheckDays(h, Mon.AddDays(6), 3); // a miss on day 5
            var today = Mon.AddDays(8);
            Eq(5, HabitMath.Best(h, today), "best run");
            Eq(3, HabitMath.Current(h, today), "current run");
            // 9 days since creation: 8 done, 1 missed -> today done too, 8/9.
            True(Math.Abs(HabitMath.Rate(h, today) - 8 / 9.0) < 1e-9, "rate " + HabitMath.Rate(h, today));
        }

        static void StreakFreezeSettle()
        {
            Habit h; var s = StoreWith(out h);
            s.Freezes = 1;
            CheckDays(h, Mon, 4);                  // Mon-Thu, Friday missed
            var used = s.Settle(Mon.AddDays(5));   // Saturday: settle Friday
            Eq(1, used.Count, "one freeze used");
            Eq(Mon.AddDays(4), used[0].Day, "on Friday");
            Eq(4, used[0].Saved, "saved a 4-day streak");
            Eq(0, s.Freezes, "inventory spent");
            Eq(4, HabitMath.Current(h, Mon.AddDays(5)), "streak survives the miss");
            True(s.Settle(Mon.AddDays(5)).Count == 0, "settling again changes nothing");

            Habit g; var t = StoreWith(out g);
            t.Freezes = 2;
            CheckDays(g, Mon, 2);                  // only a 2-day streak, then a miss
            Eq(0, t.Settle(Mon.AddDays(3)).Count, "streaks under 3 aren't worth a freeze");
            Eq(2, t.Freezes, "kept");
        }

        static void StreakFreezeRefund()
        {
            Habit h; var s = StoreWith(out h);
            s.Freezes = 1;
            CheckDays(h, Mon, 4);
            s.Settle(Mon.AddDays(5));
            var r = s.Toggle(h.Id, Mon.AddDays(4), Mon.AddDays(5)); // actually did it Friday
            True(r.Checked && r.FreezeRefunded, "refunded");
            Eq(1, s.Freezes, "back in the inventory");
            True(!h.Freezes.Contains(Mon.AddDays(4)), "day is a real check now");
        }

        static void StreakFreezeEarn()
        {
            Habit h; var s = StoreWith(out h);
            CheckDays(h, Mon, 6);
            var today = Mon.AddDays(6);
            var r = s.Toggle(h.Id, today, today);
            True(r.FreezeEarned && s.Freezes == 1, "earned at 7");
            s.Toggle(h.Id, today, today);           // undo
            r = s.Toggle(h.Id, today, today);       // redo
            True(!r.FreezeEarned && s.Freezes == 1, "not twice for the same day");
            // Back-filling oldest-first jumps the streak 0 -> 13 when the gap closes: still earns one.
            Habit g; var t = StoreWith(out g);
            var day13 = Mon.AddDays(13);
            for (int d = 0; d < 12; d++) t.Toggle(g.Id, Mon.AddDays(d), day13);
            Eq(0, t.Freezes, "nothing while the run doesn't reach today");
            r = t.Toggle(g.Id, Mon.AddDays(12), day13);
            True(r.FreezeEarned && t.Freezes == 1 && r.Streak == 13, "crossing 7 earns one");

            s.Freezes = HabitMath.MaxFreezes;
            CheckDays(h, Mon.AddDays(7), 6);
            r = s.Toggle(h.Id, Mon.AddDays(13), Mon.AddDays(13));
            True(!r.FreezeEarned && s.Freezes == HabitMath.MaxFreezes, "capped at 3");
        }

        static void StreakMilestones()
        {
            Habit h; var s = StoreWith(out h);
            CheckDays(h, Mon, 2);
            Eq(3, s.Toggle(h.Id, Mon.AddDays(2), Mon.AddDays(2)).Milestone, "3 days");
            CheckDays(h, Mon.AddDays(3), 3);
            Eq(7, s.Toggle(h.Id, Mon.AddDays(6), Mon.AddDays(6)).Milestone, "7 days");
            s.Toggle(h.Id, Mon.AddDays(6), Mon.AddDays(6)); // undo
            Eq(0, s.Toggle(h.Id, Mon.AddDays(5), Mon.AddDays(6)).Milestone, "unchecking isn't a milestone");
        }

        static void StreakEditPast()
        {
            Habit h; var s = StoreWith(out h);
            CheckDays(h, Mon, 3);
            CheckDays(h, Mon.AddDays(4), 2);      // Thursday missed
            var today = Mon.AddDays(5);
            Eq(2, HabitMath.Current(h, today), "broken by the miss");
            var r = s.Toggle(h.Id, Mon.AddDays(3), today); // fix Thursday
            Eq(6, r.Streak, "rejoined");
            Eq(7, s.Toggle(h.Id, Mon.AddDays(-1), today).Streak, "back-filling before the start extends it");
            Eq(Mon.AddDays(-1), h.Created, "created moves back");
            True(!s.Toggle(h.Id, today.AddDays(1), today).Changed, "future days are locked");
            True(!s.Toggle(h.Id, today.AddDays(-400), today).Changed, "more than a year back is locked");
        }

        static void HabitStoreOps()
        {
            var s = new HabitStore();
            True(s.Add(new Habit { Name = "   " }, Mon) == null, "blank rejected");
            var a = s.Add(new Habit { Name = "  Gym  ", Kind = ScheduleKind.Weekdays, DaysMask = 0 }, Mon);
            var b = s.Add(new Habit { Name = new string('x', 90), TimesPerWeek = 40 }, Mon);
            Eq("Gym", a.Name, "trimmed");
            Eq(0x7F, a.DaysMask, "empty weekday set becomes every day");
            Eq(Habit.MaxNameLength, b.Name.Length, "name capped");
            Eq(7, b.TimesPerWeek, "times capped");
            a.Name = "Gym session";
            True(s.Update(a), "update");
            True(s.SetArchived(a.Id, true) && s.Active().Count == 1, "archived hides it");
            True(s.Move(b.Id, 0) && s[0].Id == b.Id, "moved");
            True(s.Remove(a.Id) && s.Count == 1, "removed");
        }

        static void HabitSerializer()
        {
            var a = new AppState();
            var h = a.Habits.Add(new Habit { Name = "Read\t20 min", Icon = "book", Color = 3, Kind = ScheduleKind.Weekdays, DaysMask = 0x15, ReminderMinutes = 20 * 60 + 30 }, Mon);
            var w = a.Habits.Add(new Habit { Name = "Gym", Kind = ScheduleKind.Weekly, TimesPerWeek = 4 }, Mon);
            CheckDays(h, Mon, 3);
            h.Freezes.Add(Mon.AddDays(3));
            h.Awards.Add(Mon.AddDays(2));
            a.Habits.SetArchived(w.Id, true);
            a.Habits.Freezes = 2;
            var b = new AppState();
            True(StateSerializer.Read(StateSerializer.Write(a), b, T0), "read");
            Eq(2, b.Habits.Count, "count");
            Eq(2, b.Habits.Freezes, "freezes");
            var r = b.Habits[0];
            Eq("Read 20 min", r.Name, "name (tab normalised)");
            Eq("book", r.Icon, "icon");
            Eq(3, r.Color, "colour");
            Eq(ScheduleKind.Weekdays, r.Kind, "kind");
            Eq(0x15, r.DaysMask, "mask");
            Eq(20 * 60 + 30, r.ReminderMinutes, "reminder");
            Eq(Mon, r.Created, "created");
            Eq(3, r.Checks.Count, "checks");
            True(r.Freezes.Contains(Mon.AddDays(3)) && r.Awards.Contains(Mon.AddDays(2)), "freezes + awards");
            True(b.Habits[1].Archived && b.Habits[1].TimesPerWeek == 4, "weekly + archived");
        }

        static void HabitReminders()
        {
            Habit h; var s = StoreWith(out h);
            h.ReminderMinutes = 20 * 60;
            var morning = Mon.AddHours(9);
            Eq(Mon.AddHours(20), Reminders.Next(s.Snapshot(), morning).Value, "tonight at 8");
            Eq(0, Reminders.Due(s.Snapshot(), morning).Count, "not yet");
            Eq(1, Reminders.Due(s.Snapshot(), Mon.AddHours(21)).Count, "due after 8 pm");
            h.Checks.Add(Mon);
            Eq(Mon.AddDays(1).AddHours(20), Reminders.Next(s.Snapshot(), morning).Value, "done today: tomorrow");
            Eq(0, Reminders.Due(s.Snapshot(), Mon.AddHours(21)).Count, "nothing due once done");
            h.ReminderMinutes = 60; // 1 am belongs to the night after the day
            h.Checks.Clear();
            Eq(Mon.AddDays(1).AddHours(1), Reminders.Next(s.Snapshot(), Mon.AddHours(23)).Value, "1 am is the end of today");
            h.ReminderMinutes = -1;
            True(Reminders.Next(s.Snapshot(), morning) == null, "no reminder set");
        }

        static void HabitScheduleText()
        {
            Eq("Every day", HabitMath.ScheduleText(new Habit()), "daily");
            Eq("Weekdays", HabitMath.ScheduleText(new Habit { Kind = ScheduleKind.Weekdays, DaysMask = 0x1F }), "weekdays");
            Eq("Mon Wed Fri", HabitMath.ScheduleText(new Habit { Kind = ScheduleKind.Weekdays, DaysMask = 0x15 }), "custom days");
            Eq("1 time a week", HabitMath.ScheduleText(new Habit { Kind = ScheduleKind.Weekly, TimesPerWeek = 1 }), "weekly 1");
            var h = new Habit { Created = Mon, Archived = true };
            True(!HabitMath.NeedsToday(h, Mon), "archived never needs today");
        }

        // ---- tasks page ----

        static void QuickAddParse()
        {
            var q = TaskQuery.Parse("Call mom @tomorrow #home !!", Mon);
            Eq("Call mom", q.Text, "text");
            Eq(Mon.AddDays(1), q.Due, "tomorrow");
            Eq(2, q.Priority, "!! is medium");
            Eq("home", string.Join(",", q.Tags), "tag");

            Eq(Mon.AddDays(4), TaskQuery.Parse("x @fri", Mon).Due, "@fri on a Monday is this Friday");
            Eq(Mon.AddDays(7), TaskQuery.Parse("x @mon", Mon).Due, "@mon on a Monday is next week");
            Eq(Mon.AddDays(1), TaskQuery.Parse("x @Tuesday", Mon).Due, "full names, any case");
            Eq(Mon.AddDays(3), TaskQuery.Parse("x @thurs", Mon).Due, "thurs");
            Eq(Mon.AddDays(7), TaskQuery.Parse("x @nextweek", Mon.AddDays(2)).Due, "next week is next Monday");
            Eq(Mon, TaskQuery.Parse("x @today", Mon).Due, "today");
            Eq(3, TaskQuery.Parse("x !high", Mon).Priority, "!high");
            Eq(1, TaskQuery.Parse("x !", Mon).Priority, "! alone is low");
            Eq(3, TaskQuery.Parse("!!! x", Mon).Priority, "anywhere in the line");

            var dupes = TaskQuery.Parse("Plan #Work #work #deep_focus", Mon);
            Eq("Work,deep_focus", string.Join(",", dupes.Tags), "one tag per name, ignoring case");
            Eq("", TaskQuery.Parse("#only #tags", Mon).Text, "no text left: nothing to add");
        }

        static void QuickAddPlainText()
        {
            var q = TaskQuery.Parse("Fix C# bug in AT&T app! @fries # @", Mon);
            Eq("Fix C# bug in AT&T app! @fries # @", q.Text, "kept as written");
            Eq(DateTime.MinValue, q.Due, "no date");
            Eq(0, q.Priority, "no priority");
            Eq(0, q.Tags.Count, "no tags");
            Eq("12", string.Join(",", TaskQuery.Parse("Close #12", Mon).Tags), "#12 is a tag");
        }

        static void TaskFields()
        {
            var s = new TodoStore();
            var a = s.Add("a");
            int raised = 0;
            s.Changed += () => raised++;
            True(s.SetDue(a.Id, Mon.AddHours(15)), "set due");
            Eq(Mon, a.Due, "due keeps the day only");
            True(!s.SetDue(a.Id, Mon), "same day: no change");
            True(s.SetPriority(a.Id, 9), "set priority");
            Eq(3, a.Priority, "clamped to high");
            True(s.SetTags(a.Id, new[] { "#Deep Work!", "deep-work", " ", "errands" }), "set tags");
            Eq("Deep-Work,errands", string.Join(",", a.Tags), "normalised and de-duplicated");
            True(!s.SetTags(a.Id, new[] { "Deep-Work", "errands" }), "same tags: no change");
            Eq(3, raised, "raised once per real change");
            True(s.SetDue(a.Id, DateTime.MinValue) && !a.HasDue, "clear the date");
            var many = new List<string>();
            for (int i = 0; i < 20; i++) many.Add("t" + i);
            s.SetTags(a.Id, many);
            Eq(TodoStore.MaxTags, a.Tags.Count, "tag count capped");
            Eq(TodoStore.MaxTagLength, TodoStore.NormalizeTag(new string('x', 60)).Length, "tag length capped");
        }

        static void TaskMoveNextTo()
        {
            var s = new TodoStore();
            var a = s.Add("a"); var b = s.Add("b"); var c = s.Add("c"); var d = s.Add("d");
            Func<string> order = () => { var x = ""; foreach (var t in s.Snapshot()) x += t.Text; return x; };
            True(s.MoveNextTo(a.Id, c.Id, true), "a after c");
            Eq("bcad", order(), "a after c");
            True(s.MoveNextTo(d.Id, b.Id, false), "d before b");
            Eq("dbca", order(), "d before b");
            True(!s.MoveNextTo(b.Id, d.Id, true), "already there");
            True(!s.MoveNextTo(b.Id, b.Id, true), "onto itself");
            True(!s.MoveNextTo(b.Id, 999, true), "unknown target");
            True(s.MoveNextTo(d.Id, a.Id, true), "first to last");
            Eq("bcad", order(), "first to last");
        }

        static void TaskViews()
        {
            var overdue = new TodoItem(1, "o", false) { Due = Mon.AddDays(-2) };
            var today = new TodoItem(2, "t", false) { Due = Mon };
            var later = new TodoItem(3, "l", false) { Due = Mon.AddDays(3) };
            var none = new TodoItem(4, "n", false);
            var done = new TodoItem(5, "d", true) { Due = Mon };
            Func<TaskView, string> show = v =>
            {
                var x = "";
                foreach (var t in new[] { overdue, today, later, none, done }) if (TaskQuery.InView(t, v, Mon)) x += t.Text;
                return x;
            };
            Eq("otln", show(TaskView.All), "all open");
            Eq("ot", show(TaskView.Today), "today includes overdue");
            Eq("l", show(TaskView.Upcoming), "upcoming");
            Eq("n", show(TaskView.NoDate), "no date");
            Eq("d", show(TaskView.Completed), "completed");
            Eq(-1, TaskQuery.DueState(overdue, Mon), "overdue");
            Eq(0, TaskQuery.DueState(today, Mon), "today");
            Eq(1, TaskQuery.DueState(none, Mon), "no date is not overdue");

            // At 1 am the day key is still yesterday: a task due "today" isn't overdue yet.
            var oneAm = Days.Key(Mon.AddDays(1).AddHours(1));
            Eq(0, TaskQuery.DueState(today, oneAm), "before 4 am it's still the same day");
        }

        static void TaskSearch()
        {
            var t = new TodoItem(1, "Book the cabin", false) { Notes = "Lake house, Friday", Tags = new List<string> { "Trip", "family" } };
            True(TaskQuery.Matches(t, "", null), "empty search");
            True(TaskQuery.Matches(t, "cabin", null), "title");
            True(TaskQuery.Matches(t, "LAKE", null), "notes, any case");
            True(TaskQuery.Matches(t, "#trip book", null), "tag word and title word");
            True(!TaskQuery.Matches(t, "cabin boat", null), "every word must match");
            True(TaskQuery.Matches(t, null, "trip"), "tag filter ignores case");
            True(!TaskQuery.Matches(t, null, "work"), "other tag");

            var items = new List<TodoItem>
            {
                new TodoItem(1, "a", false) { Tags = new List<string> { "work" } },
                new TodoItem(2, "b", false) { Tags = new List<string> { "home", "Work" } },
                new TodoItem(3, "c", false) { Tags = new List<string> { "home" } },
                new TodoItem(4, "d", false) { Tags = new List<string> { "errands" } },
                new TodoItem(5, "e", true) { Tags = new List<string> { "errands", "old" } },
            };
            var counts = TaskQuery.TagCounts(items);
            Eq("home:2,work:2,errands:1", string.Join(",", counts.ConvertAll(kv => kv.Key + ":" + kv.Value)), "open tasks only, most used first");
        }

        static void TaskDueLabels()
        {
            Eq("Today", TaskQuery.DueLabel(Mon, Mon), "today");
            Eq("Tomorrow", TaskQuery.DueLabel(Mon.AddDays(1), Mon), "tomorrow");
            Eq("Yesterday", TaskQuery.DueLabel(Mon.AddDays(-1), Mon), "yesterday");
            Eq(Mon.AddDays(4).ToString("ddd"), TaskQuery.DueLabel(Mon.AddDays(4), Mon), "this week: weekday");
            Eq(Mon.AddDays(10).ToString("d MMM"), TaskQuery.DueLabel(Mon.AddDays(10), Mon), "later: date");
            Eq(Mon.AddDays(60).ToString("d MMM yyyy"), TaskQuery.DueLabel(Mon.AddDays(60), Mon), "next year: with the year");

            var a = new TodoItem(1, "a", false) { Due = Mon.AddDays(2) };
            var b = new TodoItem(2, "b", false) { Due = Mon, Priority = 1 };
            var c = new TodoItem(3, "c", false) { Due = Mon, Priority = 3 };
            var d = new TodoItem(4, "d", false);
            var e = new TodoItem(5, "e", false) { Due = Mon };
            var sorted = TaskQuery.SortByDue(new List<TodoItem> { a, b, c, d, e });
            Eq("cbead", string.Join("", sorted.ConvertAll(t => t.Text)), "date, then priority, then the user's order; undated last");
        }

        static void TaskSerializer()
        {
            var st = new AppState();
            var t = st.Tasks.Add("Ship it", Mon.AddDays(3), 3, new[] { "work", "q4" });
            st.Tasks.Add("Plain");
            var back = new AppState();
            True(StateSerializer.Read(StateSerializer.Write(st), back, T0), "read back");
            var r = back.Tasks.Find(t.Id);
            Eq(Mon.AddDays(3), r.Due, "due");
            Eq(3, r.Priority, "priority");
            Eq("work,q4", string.Join(",", r.Tags), "tags");
            True(!back.Tasks[1].HasDue && back.Tasks[1].Priority == 0 && back.Tasks[1].Tags.Count == 0, "plain task stays plain");

            var old = new AppState(); // a Phase 2 line: 6 fields
            True(StateSerializer.Read(StateSerializer.Header + "\ntask\t4\t0\tOld\t0\tsome notes\n", old, T0), "read old");
            True(!old.Tasks[0].HasDue && old.Tasks[0].Priority == 0 && old.Tasks[0].Notes == "some notes", "old line loads with defaults");
            var bad = new AppState();
            True(StateSerializer.Read(StateSerializer.Header + "\ntask\t4\t0\tOdd\t0\t\tnotadate\t77\t#a,,b c\n", bad, T0), "read odd");
            Eq(false, bad.Tasks[0].HasDue, "bad date ignored");
            Eq(3, bad.Tasks[0].Priority, "priority clamped");
            Eq("a,b-c", string.Join(",", bad.Tasks[0].Tags), "tags cleaned");
        }

        static void OverdueNudgeText()
        {
            True(Days.OverdueNudge(0) == null, "nothing overdue");
            True(Days.OverdueNudge(1).StartsWith("1 task is overdue"), "one");
            True(Days.OverdueNudge(3).StartsWith("3 tasks are overdue"), "several");
        }

        static void PaletteTest()
        {
            Eq(Palette.AccentCount, Palette.AccentNames.Length, "names");
            for (int i = 0; i < Palette.AccentCount; i++)
                Eq(0xFFu, Palette.Accent(i) >> 24, "opaque accent " + i);
            Eq(Palette.Accent(0), Palette.Accent(99), "wraps invalid");
            Eq(0x80FF0000u, Palette.WithAlpha(0xFFFF0000, 0x80), "alpha");
        }

        // WCAG targets: 4.5:1 for text, 3:1 for fills, in every window colour.
        static void PaletteContrastTest()
        {
            Eq(Palette.WindowCount, Palette.WindowNames.Length, "window names");
            Eq(Palette.For(0).Card, Palette.For(99).Card, "invalid window falls back");
            for (int w = 0; w < Palette.WindowCount; w++)
            {
                var t = Palette.For(w);
                string m = " (" + Palette.WindowNames[w] + ")";
                Eq(7, t.Ramp.Length, "ramp" + m);
                foreach (var ground in new[] { t.Card, t.Surface })
                {
                    True(Palette.Contrast(t.Text, ground) >= 4.5, "text" + m);
                    True(Palette.Contrast(t.Muted, ground) >= 4.5, "muted text" + m);
                    True(Palette.Contrast(t.Danger, ground) >= 4.5, "danger text" + m);
                    True(Palette.Contrast(t.Progress, ground) >= 4.5, "progress text" + m);
                    True(Palette.Contrast(t.Streak, ground) >= 4.5, "streak text" + m);
                    True(Palette.Contrast(t.Freeze, ground) >= 4.5, "freeze text" + m);
                    True(Palette.Contrast(Palette.Signal, ground) >= 4.5, "gold titles" + m);
                }
                True(Palette.Contrast(0xFFFFFFFF, t.Ramp[1]) >= 7.0, "dot lettering" + m);
            }
            True(Palette.Contrast(Palette.SignalForeground, Palette.Signal) >= 4.5, "text on gold");
        }
    }
}
