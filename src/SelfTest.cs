using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Dailybolt.Core;

namespace Dailybolt
{
    // Dailybolt.exe --data <tmp> --selftest <outDir>
    // Drives the real windows through every feature, saves screenshots, writes results.txt,
    // and exits 0 when everything passed.
    sealed class SelfTest
    {
        readonly Controller c;
        readonly string outDir, dataDir;
        readonly StringBuilder log = new StringBuilder();
        int failures, checks;

        public SelfTest(Controller controller, string outDir, string dataDir)
        {
            c = controller;
            this.outDir = outDir;
            this.dataDir = dataDir;
            Directory.CreateDirectory(outDir);
        }

        public async void Run()
        {
            try
            {
                if (Environment.GetEnvironmentVariable("DAILYBOLT_PERF") == "1") await PerfOnly();
                else await Steps();
            }
            catch (Exception ex)
            {
                Fail("unexpected exception: " + ex);
            }
            Line("");
            Line(checks + " checks, " + (failures == 0 ? "ALL PASSED" : failures + " FAILED"));
            File.WriteAllText(Path.Combine(outDir, "results.txt"), log.ToString());
            Application.Current.Shutdown(failures == 0 ? 0 : 1);
        }

        async Task Steps()
        {
            Line("startup to dot shown: " + (DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds.ToString("0") + " ms");
            await Wait(800);

            Section("Dot");
            Check(c.Dot.IsVisible, "dot window is visible");
            Check(c.Dot.Topmost, "dot is always-on-top");
            Check(Near(c.Dot.CurrentOpacity, c.Dot.TargetOpacity, 0.01), "pop-in animation finished");
            Shot(c.Dot, "01-dot-empty");

            Section("Tasks");
            var a = c.AddTask("Finish the quarterly report");
            var b = c.AddTask("Call the dentist");
            var d = c.AddTask("Water the plants");
            var e = c.AddTask("Plan the weekend trip with friends and book the cabin before Friday");
            Check(c.AddTask("    ") == null, "blank task rejected");
            await Wait(500);
            Check(c.Dot.LabelText == "4", "dot shows remaining count (" + c.Dot.LabelText + ")");

            c.Expand(false);
            await Wait(650);
            Check(c.Panel.IsVisible && c.Panel.IsOpen, "panel opens on expand");
            Check(c.Panel.IsSettled, "bloom animation finished and live card swapped in");
            Check(c.Panel.RowCount == 4, "4 rows shown");
            Check(c.Panel.Topmost, "panel is always-on-top");
            CheckPanelTucksUnderDot();
            Shot(c.Panel, "02-panel");
            Screen("02-expanded-screen");

            c.ToggleTask(a.Id);
            await Wait(500);
            Check(c.State.Tasks.Find(a.Id).Done, "checkbox marks task done");
            Check(c.Panel.SubtitleText.StartsWith("3 to go"), "subtitle updates (" + c.Panel.SubtitleText + ")");
            Check(c.Panel.RowCount == 4, "checked task lingers a moment (tick animation, undo window)");
            Shot(c.Panel, "03-checked");
            await Wait(800);
            Check(c.Panel.RowCount == 3, "then it leaves the list for Completed");

            Section("Timer");
            c.Panel.OpenTimerSheet(b.Id);
            await Wait(550);
            Check(c.Panel.SheetName == "TimerSheet", "double-click opens the timer sheet");
            Shot(c.Panel, "04-timer-sheet");

            c.StartTimer(b.Id, 3200);
            c.Panel.CloseSheet();
            await Wait(650);
            Check(c.Panel.TimerBarShown, "timer bar visible while running");
            Shot(c.Panel, "05-timer-bar");

            c.Collapse();
            await Wait(550);
            Check(!c.Panel.IsVisible, "panel hides after collapse");
            Check(c.State.Timer.Phase == TimerPhase.Running, "timer keeps running when collapsed");
            // Full "0:02" form, or compact "2s" when the dot is tucked half into an edge.
            var countdowns = new[] { "0:03", "0:02", "0:01", "3s", "2s", "1s" };
            Check(Array.IndexOf(countdowns, c.Dot.LabelText) >= 0, "dot shows the countdown (" + c.Dot.LabelText + ")");
            Shot(c.Dot, "06-dot-countdown");
            Screen("06-dot-countdown-screen");

            var sw = Stopwatch.StartNew();
            while (!c.IsAlarmRinging && sw.ElapsedMilliseconds < 6000) await Wait(50);
            Check(c.IsAlarmRinging, "alarm rings when the timer ends");
            Check(c.State.Timer.Phase == TimerPhase.Finished, "timer is finished");
            await Wait(380);
            Check(c.Dot.CurrentOpacity > 0.99, "ringing dot is fully opaque (" + c.Dot.CurrentOpacity.ToString("0.00") + ")");
            Shot(c.Dot, "07-dot-alarm-pulse");

            Check(c.OnDotPressed(), "clicking the ringing dot acknowledges it");
            await Wait(650);
            Check(!c.IsAlarmRinging && c.IsExpanded, "alarm silenced and list opened");
            Check(c.Panel.AlarmBarShown, "time's-up banner shown");
            Shot(c.Panel, "08-times-up");

            c.CompleteTimerTask();
            await Wait(450);
            Check(c.State.Tasks.Find(b.Id).Done && !c.State.Timer.IsActive, "banner 'Mark done' completes the task");
            Check(!c.Panel.AlarmBarShown, "banner dismissed");

            c.StartTimer(d.Id, 60000);
            c.TogglePause();
            long frozen = c.State.Timer.RemainingMs(DateTime.UtcNow);
            await Wait(1100);
            Check(frozen == c.State.Timer.RemainingMs(DateTime.UtcNow), "pause freezes the countdown");
            c.TogglePause();
            c.AddTime(60000);
            Check(c.State.Timer.RemainingMs(DateTime.UtcNow) > 115000, "+1m adds time");
            c.RemoveTask(d.Id);
            await Wait(450);
            Check(!c.State.Timer.IsActive, "deleting a task stops its timer");
            Check(c.Panel.RowCount == 1, "completed and deleted tasks have left the list (" + c.Panel.RowCount + ")");

            c.RenameTask(e.Id, "Plan the weekend trip");
            Check(c.State.Tasks.Find(e.Id).Text == "Plan the weekend trip", "rename");

            Section("Completed");
            c.Panel.OpenCompleted();
            await Wait(550);
            Check(c.Panel.SheetName == "DoneSheet", "completed tasks open from the menu");
            Check(c.Panel.CompletedRowCount == 2, "both finished tasks are there (" + c.Panel.CompletedRowCount + ")");
            Shot(c.Panel, "09a-completed");
            c.RestoreTask(a.Id);
            await Wait(600);
            Check(!c.State.Tasks.Find(a.Id).Done, "restore makes the task active again");
            Check(c.Panel.CompletedRowCount == 1, "restored task leaves Completed");
            Check(c.Panel.RowCount == 2, "and comes back to the list");
            c.Panel.CloseSheet();
            await Wait(450);

            Section("Notes");
            var eRow = c.Panel.RowFor(e.Id);
            eRow.ToggleNotes();
            await Wait(350);
            Check(eRow.NotesOpen, "the arrow opens the notes box");
            eRow.TypeNotes("Book the cabin by Friday\nBring the board games");
            await Wait(200);
            Check(c.State.Tasks.Find(e.Id).Notes == "Book the cabin by Friday\nBring the board games", "typed notes are saved to the task");
            Shot(c.Panel, "09b-notes-open");
            eRow.ToggleNotes();
            await Wait(400);
            Check(!eRow.NotesOpen && eRow.NotesPreviewText.StartsWith("Book the cabin by Friday"), "closed notes show a one-line preview");
            Shot(c.Panel, "09c-notes-preview");

            Section("Window colour");
            Shot(c.Panel, "09-panel-slate");
            c.SetWindow(1);
            await Wait(650);
            Check(Same(c.Panel.CardColor, Palette.For(1).Card), "window colour reaches the panel");
            Check(Same(c.Dot.BodyColor, Palette.For(1).Surface), "window colour reaches the dot");
            Shot(c.Panel, "10-panel-blue");
            c.SetWindow(0);
            c.Collapse();
            await Wait(550);

            Section("Snapping & transparency");
            var work = Native.WorkAreaFor(c.Dot.DotRect);
            int dp = c.Dot.DotPx, margin = (int)Math.Round(8 * c.Dot.Scale);

            await Drop(new RectI(work.Right - dp - 30, work.Y + 220, dp, dp), 0, 0);
            var r = c.Dot.DotRect;
            if ((Native.TuckableEdges(r) & Edges.Right) != 0)
            {
                Check(Math.Abs(r.CenterX - work.Right) <= 1, "snaps half-hidden into the right edge (" + r + ", work " + work + ")");
                Check(c.Tucked == Edges.Right && c.Dot.FaceOffsetX < 0, "count shifts onto the visible half");
            }
            else
            {
                Check(r.Right == work.Right - margin, "right edge has a neighbouring screen: snaps fully visible (" + r + ")");
            }
            Check(c.Docked == Edges.Right, "reports docked right");
            Check(Near(c.Dot.CurrentOpacity, 0.6, 0.02), "semi-transparent when docked (" + c.Dot.CurrentOpacity.ToString("0.00") + ")");
            Screen("12-docked-right-screen");

            c.SetDockOpacity(DockOpacity.Transparent);
            await Wait(650);
            Check(Near(c.Dot.CurrentOpacity, 0.3, 0.02), "transparent level");
            c.SetDockOpacity(DockOpacity.Opaque);
            await Wait(400);
            Check(Near(c.Dot.CurrentOpacity, 1, 0.02), "opaque level");
            c.SetDockOpacity(DockOpacity.Semi);

            await Drop(new RectI(work.X + 25, work.Bottom - dp - 20, dp, dp), 0, 0);
            Check(c.Docked == (Edges.Left | Edges.Bottom), "snaps into the bottom-left corner (" + c.Docked + ")");
            r = c.Dot.DotRect;
            if ((Native.TuckableEdges(r) & Edges.Left) != 0)
            {
                Check(Math.Abs(r.CenterX - work.X) <= 1 && r.Bottom == work.Bottom - margin, "in the corner, half hides in the side, flush with the corner (" + r + ")");
                Check(c.Dot.FaceOffsetX > 0, "face moves onto the visible half");
                Screen("12b-corner-tucked-screen");
                c.SetTuck(false);
                await Wait(500);
                Check(c.Dot.DotRect.X == work.X + margin && c.Tucked == Edges.None, "turning tuck off brings the whole dot back");
                c.SetTuck(true);
                await Wait(500);
                Check(c.Tucked == Edges.Left, "turning it on tucks it again");
            }

            var mid = new RectI((int)work.CenterX - dp / 2, (int)work.CenterY - dp / 2, dp, dp);
            await Drop(mid, 0, 0);
            r = c.Dot.DotRect;
            Check(r.X == mid.X && r.Y == mid.Y && c.Docked == Edges.None, "stays put when dropped mid-screen");
            Check(Near(c.Dot.CurrentOpacity, 1, 0.02), "opaque while floating");

            await Drop(mid, -4000, 0);
            Check(c.Dot.DotRect.X < mid.X - 150, "a flick carries the dot (" + c.Dot.DotRect.X + " vs " + mid.X + ")");

            await Drop(new RectI(work.X + 25, work.Bottom - dp - 20, dp, dp), 0, 0);
            c.Expand(false);
            await Wait(650);
            var pr = Native.WindowRect(c.Panel.Handle);
            var dr = c.Dot.DotRect;
            Check(pr.Bottom <= dr.CenterY + Px(PanelWindow.Inset) + 2 && pr.X >= dr.CenterX - Px(PanelWindow.Inset) - 2, "from the bottom-left the list opens up and to the right");
            CheckPanelTucksUnderDot();
            Screen("13-corner-expanded-screen");
            c.Collapse();
            await Wait(500);

            c.SetDotSize(2);
            await Wait(450);
            Check(c.Dot.DotPx == Px(54), "large dot size applied");
            Check(c.Docked == (Edges.Left | Edges.Bottom), "still in the corner after resizing (" + c.Docked + ")");
            c.SetDotSize(0);
            await Wait(450);
            Check(c.Dot.DotPx == Px(36), "small dot size applied");
            Shot(c.Dot, "14-dot-small");
            c.SetDotSize(1);
            await Wait(450);

            Section("Smoothness (UI-thread frame gaps; 16.7 ms = 60 fps)");
            var meter = new FrameMeter();
            meter.Start();
            c.Expand(false);
            await Wait(450);
            meter.Stop();
            Report(meter, "bloom open");
            await Wait(200);

            meter.Start();
            c.Collapse();
            await Wait(350);
            meter.Stop();
            Report(meter, "fold closed");

            c.Expand(false);
            await Wait(450);
            meter.Start();
            var themeCost = Stopwatch.StartNew();
            c.SetWindow(1);
            themeCost.Stop();
            await Wait(400);
            meter.Stop();
            Report(meter, "theme cross-fade (switch took " + themeCost.Elapsed.TotalMilliseconds.ToString("0.0") + " ms)");
            Check(Same(c.Panel.CardColor, Palette.For(1).Card), "panel reached the new window colour");
            c.SetWindow(0);
            c.Collapse();
            await Wait(450);

            // Drag the dot 6px per frame for ~1 s through the same SetWindowPos path the mouse uses.
            var start = c.Dot.DotRect;
            int step = 0;
            var moveCost = new Stopwatch();
            EventHandler drag = delegate
            {
                step++;
                moveCost.Start();
                c.Dot.MoveDotTo(start.X - Math.Min(step, 60) * 6, start.Y - Math.Min(step, 60) * 3);
                moveCost.Stop();
            };
            int gcBefore = GC.CollectionCount(0);
            meter.Start();
            CompositionTarget.Rendering += drag;
            await Wait(1000);
            CompositionTarget.Rendering -= drag;
            meter.Stop();
            Report(meter, "drag (" + step + " moves, " + (moveCost.Elapsed.TotalMilliseconds / Math.Max(step, 1)).ToString("0.000") + " ms per move, " + (GC.CollectionCount(0) - gcBefore) + " GCs)");
            await Drop(c.Dot.DotRect, 0, 0);

            Section("Dashboard");
            c.Expand(false);
            await Wait(500);
            var openClock = Stopwatch.StartNew();
            c.Panel.PressLogo(); // the logo in the list's header
            await c.Dot.Dispatcher.InvokeAsync(delegate { }, System.Windows.Threading.DispatcherPriority.ContextIdle);
            double firstOpenMs = openClock.Elapsed.TotalMilliseconds;
            var dash = c.Dashboard;
            Check(dash != null && dash.IsVisible, "the logo opens the Dailybolt app (" + firstOpenMs.ToString("0") + " ms, first time)");
            Check(dash.ShowInTaskbar && !dash.Topmost, "it's a normal window with a taskbar entry");
            Check(!c.IsExpanded, "opening the app folds the dot's list");
            Check(dash.CurrentPage == "today", "it opens on Today");
            await Wait(600);
            int active = c.State.Tasks.RemainingCount;
            Check(dash.Today.TaskRowCount == active, "Today shows the dot's tasks (" + dash.Today.TaskRowCount + " of " + active + ")");
            Shot(dash, "15-dashboard-today");

            dash.Today.TypeAndEnter("Added from the dashboard");
            await Wait(400);
            Check(c.State.Tasks.RemainingCount == active + 1 && c.Panel.RowCount == active + 1, "a task added in the app appears in the dot's list");
            Check(c.Dot.LabelText == (active + 1).ToString() || c.Tucked != Edges.None, "and the dot's count updates");
            var added = c.State.Tasks[c.State.Tasks.Count - 1];
            c.ToggleTask(added.Id); // as if checked in the dot
            await Wait(1300);
            Check(dash.Today.TaskRowCount == active, "a task finished in the dot leaves the app's list too");
            Check(dash.Today.WeekTotalText.StartsWith("1 task") || dash.Today.WeekTotalText.Contains("tasks done"), "this week's chart counts it (" + dash.Today.WeekTotalText + ")");
            c.RemoveTask(added.Id);

            dash.Navigate("streaks");
            await Wait(400);
            Check(dash.CurrentPage == "streaks" && dash.HasPage("streaks"), "sidebar navigates (pages built on first visit)");
            Shot(dash, "16-dashboard-streaks");
            dash.Navigate("settings");
            await Wait(400);
            Check(dash.CurrentPage == "settings", "Settings page opens");
            Shot(dash, "16b-settings");
            dash.Navigate("streaks");
            await Wait(300);
            meter.Start();
            dash.Navigate("today");
            await Wait(400);
            meter.Stop();
            Report(meter, "page switch to Today", 1); // the swap is instant: only the intro line plays, so few frames

            dash.Close(); // the close button
            await Wait(200);
            Check(!dash.IsVisible && c.Dashboard == dash, "closing hides it; the dot keeps running");
            var reopenClock = Stopwatch.StartNew();
            c.OpenDashboard(); // what Ctrl+Alt+O and "Open Dailybolt" call
            await c.Dot.Dispatcher.InvokeAsync(delegate { }, System.Windows.Threading.DispatcherPriority.ContextIdle);
            double reopenMs = reopenClock.Elapsed.TotalMilliseconds;
            Check(c.Dashboard == dash && dash.IsVisible, "reopening brings back the same window (" + reopenMs.ToString("0") + " ms)");
            Check(reopenMs < 300, "reopen is fast (< 300 ms)");

            dash.WindowState = WindowState.Maximized;
            await Wait(400);
            var wr = Native.WindowRect(dash.Handle);
            var wa = Native.WorkAreaFor(wr);
            double sc = c.Dot.Scale;
            int contentLeft = wr.X + (int)Math.Round(dash.FrameMargin.Left * sc), contentTop = wr.Y + (int)Math.Round(dash.FrameMargin.Top * sc);
            Check(Math.Abs(contentLeft - wa.X) <= 1 && Math.Abs(contentTop - wa.Y) <= 1, "maximised, it fills the work area exactly (" + contentLeft + "," + contentTop + " vs " + wa.X + "," + wa.Y + ")");
            dash.WindowState = WindowState.Normal;
            await Wait(300);

            c.SetWindow(2);
            await Wait(500);
            Shot(dash, "17-dashboard-purple");
            c.SetWindow(0);
            dash.Close();
            await Wait(300);

            Section("Streaks");
            c.OpenDashboard();
            dash.Navigate("streaks");
            await Wait(500);
            var sp = dash.Streaks;
            var today = c.Today;
            Check(sp != null && dash.CurrentPage == "streaks", "Streaks page opens");
            Shot(dash, "18-streaks-empty");

            sp.OpenEditor(null);
            await Wait(400);
            Check(sp.EditorOpen, "New habit opens the editor");
            sp.FillAndSave("   ", 1, 4, ScheduleKind.Daily, 0x7F, 3, -1);
            await Wait(350);
            Check(sp.EditorOpen && sp.EditorErrorText.Contains("name"), "a habit needs a name (" + sp.EditorErrorText + ")");
            Shot(dash, "19-habit-editor");
            sp.FillAndSave("Read 20 minutes", 1, 4, ScheduleKind.Daily, 0x7F, 3, 21 * 60);
            var closing = Stopwatch.StartNew();
            while (sp.EditorOpen && closing.ElapsedMilliseconds < 1500) await Wait(50);
            Check(!sp.EditorOpen && c.State.Habits.Count == 1, "saving creates the habit (editor closed in " + closing.ElapsedMilliseconds + " ms, " + c.State.Habits.Count + " habit)");
            var read = c.State.Habits[0];
            Check(read.Icon == "book" && read.Color == 4 && read.ReminderMinutes == 21 * 60, "icon, colour and reminder saved");

            var gym = c.AddHabit(new Habit { Name = "Gym", Icon = "dumbbell", Color = 1, Kind = ScheduleKind.Weekdays, DaysMask = 0x15 });
            var water = c.AddHabit(new Habit { Name = "Drink water", Icon = "droplet", Color = 6 });
            var calm = c.AddHabit(new Habit { Name = "Meditate", Icon = "leaf", Color = 7, Kind = ScheduleKind.Weekly, TimesPerWeek = 3 });
            for (int back = 13; back >= 1; back--) c.ToggleHabit(read.Id, today.AddDays(-back), null); // back-fill 13 days
            for (int back = 30; back >= 16; back -= 2) c.ToggleHabit(read.Id, today.AddDays(-back), null); // older, patchy history
            Check(HabitMath.Current(read, today) == 13, "back-filled days build the streak (" + HabitMath.Current(read, today) + ")");
            Check(c.State.Habits.Freezes == 1, "a 7-day run earned a freeze");
            await Wait(300);

            var readRow = sp.RowFor(read.Id);
            var hit = c.ToggleHabit(read.Id, today, readRow.CheckButton); // the row's big check button
            Check(hit.Checked && hit.Streak == 14 && hit.Milestone == 14, "checking in today hits the 14-day milestone");
            Check(hit.FreezeEarned && c.State.Habits.Freezes == 2, "and earns a second freeze");
            await Wait(260);
            Check(dash.BannerCount >= 1 && dash.BannerVisible, "a milestone banner appears (and is visible)");
            Check(!SystemParameters.ClientAreaAnimation || dash.ParticleCount > 0, "particles burst from the check button");
            Shot(dash, "20-streak-milestone");
            await Wait(3200);
            Check(dash.StreakBadgeText == "14" && dash.FreezeBadgeText.StartsWith("2"), "player card shows best streak 14 and 2 freezes");

            // A missed yesterday after a 4-day run: settling at the day boundary spends a freeze.
            for (int back = 5; back >= 2; back--) c.ToggleHabit(water.Id, today.AddDays(-back), null);
            water.Settled = today.AddDays(-2);
            c.OnNewDay();
            Check(water.Freezes.Contains(today.AddDays(-1)) && c.State.Habits.Freezes == 1, "a freeze saved Drink water's streak");
            Check(HabitMath.Current(water, today) == 4 && c.Notices.Count == 1, "streak kept and the user is told");

            c.ToggleHabit(calm.Id, today, null);
            sp.Select(read.Id);
            await Wait(500);
            Check(sp.HeatmapWeeks >= 8, "heatmap shows " + sp.HeatmapWeeks + " weeks");
            Shot(dash, "21-streaks-detail");

            dash.Navigate("today");
            await Wait(600);
            int dueToday = 0;
            foreach (var h in c.State.Habits.Active()) if (h.IsDue(today) || h.CountsInWeeks || h.Checks.Contains(today)) dueToday++;
            Check(dash.Today.HabitRowCount == dueToday, "Today lists today's habits (" + dash.Today.HabitRowCount + " of " + dueToday + ")");
            Check(dash.Today.NudgeLine.Contains("habit"), "the nudge points at habits (" + dash.Today.NudgeLine + ")");
            Shot(dash, "22-today-habits");

            var nowLocal = DateTime.Now;
            water.ReminderMinutes = (int)Math.Max(0, nowLocal.TimeOfDay.TotalMinutes - 1);
            c.UpdateHabit(water);
            c.RunRemindersNow();
            await Wait(700);
            Check(c.Toasts.IsShowing && c.Toasts.Current.Key == water.Id, "the reminder card appears by the dot");
            Check(c.Dot.IsNudging, "and the dot pulses gently");
            Shot(c.Toasts.Window, "23-reminder-card");
            c.ToggleHabit(water.Id, today, null); // as if "Done" was clicked
            await Wait(500);
            Check(!c.Toasts.IsShowing && !c.Dot.IsNudging, "checking in clears the reminder and the pulse");

            c.SetHabitArchived(gym.Id, true);
            c.DeleteHabit(calm.Id);
            await Wait(300);
            Check(c.State.Habits.Active().Count == 2 && c.State.Habits.Count == 3, "archive hides, delete removes");
            dash.Close();
            await Wait(300);

            await TasksPageChecks(dash, today);
            await NotesPageChecks(dash);
            await GameChecks(dash);
            await ExtrasChecks(dash);

            Section("Lifecycle");
            c.Toggle();
            await Wait(600);
            Check(c.IsExpanded && c.Panel.IsVisible, "click toggles open");
            c.Toggle();
            await Wait(600);
            Check(!c.IsExpanded && !c.Panel.IsVisible, "click toggles closed");

            c.ClearCompleted();
            await Wait(450);
            Check(c.State.Tasks.Count == 2 && c.State.Tasks.RemainingCount == 2, "delete all completed");

            c.SaveNow();
            var loaded = new Storage(dataDir).Load(DateTime.UtcNow);
            var le = loaded.Tasks.Find(e.Id);
            Check(loaded.Tasks.Count == 2 && le != null && le.Text == "Plan the weekend trip", "tasks persisted to disk");
            Check(le != null && le.Notes == "Book the cabin by Friday\nBring the board games", "notes persisted to disk");
            Check(loaded.Settings.HasPosition && loaded.Settings.DotX == c.Dot.DotRect.X, "dot position persisted");
            Check(loaded.Settings.HasDash && loaded.Settings.DashW >= 900, "dashboard size and position persisted");
            var savedRead = loaded.Habits.Find(read.Id);
            Check(loaded.Habits.Count == 3 && savedRead != null && savedRead.Checks.Count == read.Checks.Count && loaded.Habits.Freezes == c.State.Habits.Freezes,
                  "habits, check-ins and freezes persisted");

            GC.Collect();
            GC.WaitForPendingFinalizers();
            var proc = Process.GetCurrentProcess();
            Line("");
            Line("working set: " + (proc.WorkingSet64 / 1048576.0).ToString("0.0") + " MB, private: " + (proc.PrivateMemorySize64 / 1048576.0).ToString("0.0") + " MB, managed heap: " + (GC.GetTotalMemory(false) / 1048576.0).ToString("0.0") + " MB");
        }

        // Repeats each animation and reports median frame times (this machine is noisy).
        async Task PerfOnly()
        {
            await Wait(800);
            for (int i = 0; i < 6; i++) c.AddTask("Benchmark task number " + (i + 1) + " with a little text");
            var opens = new System.Collections.Generic.List<double>();
            var folds = new System.Collections.Generic.List<double>();
            var themes = new System.Collections.Generic.List<double>();
            var m = new FrameMeter();
            for (int i = 0; i < 7; i++)
            {
                m.Start(); c.Expand(false); await Wait(450); m.Stop(); opens.Add(m.Average);
                m.Start(); c.SetWindow(i % 2 == 0 ? 1 : 0); await Wait(400); m.Stop(); themes.Add(m.Average);
                m.Start(); c.Collapse(); await Wait(350); m.Stop(); folds.Add(m.Average);
                await Wait(150);
            }
            Line("median avg frame ms  open " + Median(opens).ToString("0.0") + "  fold " + Median(folds).ToString("0.0") + "  theme " + Median(themes).ToString("0.0"));

            // Floor: something tiny animating in the open panel.
            c.Expand(false);
            await Wait(500);
            var tiny = new System.Collections.Generic.List<double>();
            for (int i = 0; i < 5; i++)
            {
                m.Start();
                c.Panel.PulseHintForBenchmark();
                await Wait(400);
                m.Stop();
                tiny.Add(m.Average);
            }
            Line("median avg frame ms  tiny-in-open-panel " + Median(tiny).ToString("0.0"));
        }

        static double Median(System.Collections.Generic.List<double> xs)
        {
            xs.Sort();
            return xs[xs.Count / 2];
        }

        async Task Drop(RectI at, double vx, double vy)
        {
            c.Dot.MoveDotTo(at.X, at.Y);
            c.OnDragEnded(at, vx, vy);
            await Wait(750);
        }

        void CheckPanelTucksUnderDot()
        {
            int inset = Px(PanelWindow.Inset);
            var w = Native.WindowRect(c.Panel.Handle);
            var dot = c.Dot.DotRect;
            double best = double.MaxValue;
            foreach (var x in new[] { w.X + inset, w.Right - inset })
                foreach (var y in new[] { w.Y + inset, w.Bottom - inset })
                    best = Math.Min(best, Math.Sqrt(Math.Pow(x - dot.CenterX, 2) + Math.Pow(y - dot.CenterY, 2)));
            Check(best <= dot.W * 0.5, "list corner tucks under the dot (" + best.ToString("0") + "px)");
        }

        int Px(double dip) { return (int)Math.Round(dip * c.Dot.Scale); }

        // Sustained rate must stay >= 40 fps with no real hitch. A single slow frame can come
        // from other processes on a busy machine, so the worst frame is reported, not gated tightly.
        void Report(FrameMeter m, string what)
        {
            Report(m, what, 6);
        }

        void Report(FrameMeter m, string what, int minFrames)
        {
            Check(m.Frames >= minFrames && m.Average <= 25 && m.Worst < 100,
                  what + ": " + m.Frames + " frames, avg " + m.Average.ToString("0.0") + " ms, worst " + m.Worst.ToString("0.0") + " ms");
        }

        sealed class FrameMeter
        {
            readonly Stopwatch clock = Stopwatch.StartNew();
            double last, first;
            public int Frames;
            public double Worst;
            public double Average { get { return Frames > 1 ? (last - first) / (Frames - 1) : 0; } }

            public void Start()
            {
                Frames = 0;
                Worst = 0;
                last = first = 0;
                CompositionTarget.Rendering += OnFrame;
            }

            public void Stop()
            {
                CompositionTarget.Rendering -= OnFrame;
            }

            void OnFrame(object sender, EventArgs e)
            {
                double now = clock.Elapsed.TotalMilliseconds;
                if (Frames == 0) first = now;
                else Worst = Math.Max(Worst, now - last);
                last = now;
                Frames++;
            }
        }

        static bool Near(double a, double b, double tol) { return Math.Abs(a - b) <= tol; }

        // Animated colours carry scRGB floats, so compare the 8-bit channels.
        static bool Same(Color a, uint argb)
        {
            var b = ThemeManager.C(argb);
            return a.A == b.A && a.R == b.R && a.G == b.G && a.B == b.B;
        }

        static Task Wait(int ms) { return Task.Delay(ms); }

        async Task GameChecks(DashboardWindow dash)
        {
            Section("Game layer");
            c.OpenDashboard();
            dash.Navigate("today");
            await Wait(500);
            var g = c.State.Game;
            Check(g.StartDay != DateTime.MinValue, "the game started on this save");
            Check(dash.LevelLine.StartsWith("LV " + GameRules.LevelOf(g.Earned) + " "), "level window shows the real level (" + dash.LevelLine + ")");
            Check(dash.BountiesShown && dash.BountyText.Contains("pays"), "bounties under the menu: " + dash.BountyText);

            int xp0 = g.Earned, floats = dash.LastFloatCount;
            var t = c.AddTask("Earn some XP");
            c.ToggleTask(t.Id);
            await Wait(400);
            var paid = g.Find("t" + t.Id);
            Check(paid != null && g.Earned >= xp0 + 10, "clearing a task pays XP (+" + (g.Earned - xp0) + ")");
            Check(dash.LastFloatCount > floats, "+XP floats off the bar");
            c.ToggleTask(t.Id);
            await Wait(300);
            Check(g.Find("t" + t.Id) == null && g.Earned <= xp0 + 40, "undo takes the task's XP back");

            // Nudge the bar to the edge of a level, then clear a task: level up.
            int into, need;
            int level = GameRules.LevelOf(g.Earned, out into, out need);
            var boost = new XpEvent { Utc = DateTime.UtcNow.AddDays(-1), Amount = need - into - 5, Kind = XpKind.Quest, Source = "selftest-boost" };
            g.Add(boost);
            c.ToggleTask(t.Id);
            await Wait(500);
            Check(GameRules.LevelOf(g.Earned) == level + 1 && dash.LevelLine.StartsWith("LV " + (level + 1) + " "), "a level-up shows in the level window (" + dash.LevelLine + ")");
            Check(dash.BannerVisible || ctl_EffectsOff(), "and a banner announces it");
            Shot(dash, "34-level-up");
            await Wait(2800);
            int ups = dash.LevelUps;
            c.ToggleTask(t.Id);
            c.ToggleTask(t.Id);
            await Wait(300);
            Check(GameRules.LevelOf(g.Earned) == level + 1 && dash.LevelUps == ups, "dropping a level and earning it back doesn't celebrate twice");

            dash.Navigate("trophies");
            await Wait(500);
            var tp = dash.Trophies;
            Check(tp != null && tp.BadgeCount == 22, "the shelf has 22 trophies");
            Check(tp.EarnedCount >= 1 && tp.SummaryText.Contains("trophies"), "summary: " + tp.SummaryText);
            Check(tp.QuestCount >= 2, "today's bounties are listed (" + tp.QuestCount + ")");
            Shot(dash, "35-trophies");
            int freezes = c.State.Habits.Freezes, balance = g.Balance;
            if (tp.CanBuy)
            {
                tp.ClickBuy();
                await Wait(300);
                Check(c.State.Habits.Freezes == freezes + 1 && g.Balance == balance - Game.FreezePrice, "BUY spends 300 XP on a freeze");
            }
            else Check(freezes >= HabitMath.MaxFreezes || balance < Game.FreezePrice, "BUY is off only when full or short of XP");

            var back = new AppState();
            StateSerializer.Read(StateSerializer.Write(c.State), back, DateTime.UtcNow);
            Check(back.Game.Earned == g.Earned && back.Game.Badges.Count == g.Badges.Count, "XP and trophies are saved");
            c.RemoveTask(t.Id);
            dash.Close();
            await Wait(300);
        }

        async Task ExtrasChecks(DashboardWindow dash)
        {
            Section("Focus");
            c.OpenDashboard();
            dash.Navigate("focus");
            await Wait(400);
            var fp = dash.FocusView;
            Check(fp != null && fp.ModeText == "READY" && fp.ClockText == "25:00", "Focus page waits at 25:00 (" + (fp == null ? "" : fp.ModeText + " " + fp.ClockText) + ")");
            var t = c.AddTask("Deep work on the report");
            await Wait(200);
            Check(fp.PickCount >= 2, "open tasks to pick from (" + fp.PickCount + ")");
            fp.Pick(t.Id);
            fp.Press("START FOCUS");
            await Wait(1300);
            Check(c.State.Pomo.Active && c.State.Pomo.TaskId == t.Id && fp.ModeText == "FOCUS", "START FOCUS runs a block on the picked task");
            Check(fp.ClockText == "24:59" || fp.ClockText == "24:58", "the clock counts down (" + fp.ClockText + ")");
            Shot(dash, "36-focus");
            int logged = c.State.Focus.Count, xp = c.State.Game.Earned;
            c.State.Pomo.Start(FocusMode.Focus, t.Id, 1, DateTime.UtcNow.AddSeconds(-61));
            c.OnFocusTick();
            await Wait(300);
            Check(c.State.Focus.Count == logged + 1 && c.State.Focus[c.State.Focus.Count - 1].TaskText == t.Text, "a finished block is logged with its task");
            Check(c.State.Game.Earned > xp, "and pays XP (+" + (c.State.Game.Earned - xp) + ")");
            Check(c.State.Pomo.Mode == FocusMode.Break && fp.ModeText == "BREAK", "then the break starts");
            fp.Press("SKIP BREAK");
            await Wait(200);
            Check(!c.State.Pomo.Active && fp.ModeText == "READY", "SKIP BREAK ends it");
            c.State.Pomo.Start(FocusMode.Focus, 0, 25, DateTime.UtcNow.AddMinutes(-3).AddSeconds(-5));
            c.OnFocusTick();
            fp.Refresh();
            fp.Press("STOP");
            await Wait(200);
            Check(c.State.Focus[c.State.Focus.Count - 1].Minutes == 3, "STOP early logs the minutes done");
            Check(fp.LogCount >= 2, "the log lists them");
            await Wait(2800); // let the banners clear

            Section("Stats and journal");
            dash.Navigate("stats");
            await Wait(400);
            var sp = dash.Stats;
            Check(sp != null && sp.BarCount == 7, "a bar per day of the week");
            Check(sp.TileText(0).StartsWith("TASKS DONE") && sp.TileText(2).StartsWith("FOCUS"), "totals: " + sp.TileText(0) + ", " + sp.TileText(2));
            sp.PickMood(4);
            sp.TypeLine("Shipped the extras");
            JournalEntry je;
            Check(c.State.Journal.TryGetValue(c.Today, out je) && je.Mood == 4 && je.Line == "Shipped the extras", "mood and journal line saved");
            Check(sp.BestText.Length > 0, "best day: " + sp.BestText);
            Check(sp.ReviewText.Length > 0, "weekly review: " + sp.ReviewText);
            Check(sp.ChainRows == c.State.Habits.Active().Count, "a chain row per habit (" + sp.ChainRows + ")");
            Check(c.State.ReviewSeen == HabitMath.WeekStart(c.Today), "opening Stats marks the review read");
            await Wait(300);
            Shot(dash, "37-stats");
            sp.ScrollTo(560);
            await Wait(200);
            Shot(dash, "38-stats-review");
            sp.ScrollTo(5000);
            await Wait(200);
            Shot(dash, "38b-stats-chain");
            sp.ScrollTo(0);
            sp.SetRange(1);
            Check(sp.BarCount == 30, "MONTH shows 30 days");
            sp.SetMetric(2);
            sp.SetRange(0);
            sp.SetMetric(0);

            Section("Habit stacking");
            var coffee = c.AddHabit(new Habit { Name = "Morning coffee", Icon = "coffee", Color = 1 });
            var stretch = c.AddHabit(new Habit { Name = "Stretch", Icon = "run", Color = 6 });
            stretch.After = coffee.Id;
            c.UpdateHabit(stretch);
            c.ToggleHabit(coffee.Id, c.Today, null);
            dash.Navigate("today");
            await Wait(600);
            Check(Stacking.Nudge(c.State, c.Today) == "Morning coffee done. Stretch is next in your stack.", "stacking nudge: " + Stacking.Nudge(c.State, c.Today));
            Check(dash.Today.NudgeLine.Contains("next in your stack") || dash.Today.ShowsReview, "Volt says it on Today: " + dash.Today.NudgeLine);

            Section("Quick capture");
            c.ShowCapture();
            await Wait(400);
            var cw = c.Capture;
            Check(cw != null && cw.IsVisible, "Ctrl+Alt+Space box opens");
            Shot(cw, "39-capture");
            cw.Text = "Buy oat milk #home @tomorrow";
            cw.Submit();
            var added = c.State.Tasks.Snapshot().Find(x => x.Text == "Buy oat milk");
            Check(added != null && added.Tags.Contains("home") && added.Due == c.Today.AddDays(1), "a task with tag and date");
            int notes = c.State.Notes.Count;
            c.ShowCapture();
            cw.Text = "n: Idea from anywhere";
            cw.Submit();
            Check(c.State.Notes.Count == notes + 1, "n: saves a note");
            c.ShowCapture();
            cw.Text = "h: stret";
            cw.Submit();
            Check(stretch.Checks.Contains(c.Today) && cw.HintText.StartsWith("Checked in Stretch"), "h: checks in a habit by part of its name (" + cw.HintText + ")");
            cw.Text = "h: juggling";
            cw.Submit();
            Check(cw.HintText.Contains("No habit"), "an unknown habit says so: " + cw.HintText);
            cw.Hide();

            Section("Backups, export, import");
            string file = c.BackupNow();
            Check(File.Exists(file) && Backups.List(c.DataFolder).Count >= 1, "BACK UP NOW writes " + Path.GetFileName(file));
            string json = Path.Combine(dataDir, "selftest-export.json");
            c.ExportJson(json);
            var back = c.ReadImport(json);
            Check(back != null && back.Tasks.Count == c.State.Tasks.Count && back.Habits.Count == c.State.Habits.Count && back.Game.Earned == c.State.Game.Earned, "the JSON export reads back whole");
            var csv = c.ExportCsv(Path.Combine(dataDir, "selftest.csv"));
            Check(File.Exists(csv[0]) && File.Exists(csv[1]), "CSV export writes tasks and habits files");
            dash.Navigate("settings");
            await Wait(300);
            int tasks = c.State.Tasks.Count, habits = c.State.Habits.Count;
            dash.Import(json);
            Check(dash.ImportPending, "importing JSON asks first");
            await Wait(300);
            Shot(dash, "40-settings-import");
            dash.ConfirmImport();
            await Wait(400);
            Check(c.State.Tasks.Count == tasks && c.State.Habits.Count == habits && dash.DataMessage.StartsWith("Imported"), "REPLACE ALL brings the same data back: " + dash.DataMessage);
            Check(Directory.GetFiles(Backups.Folder(c.DataFolder), "dailybolt-before-import-*.dat").Length >= 1, "and keeps a before-import backup");
            dash.Import(csv[0]);
            Check(dash.DataMessage.StartsWith("Added 0 tasks"), "a CSV of the same tasks adds nothing twice: " + dash.DataMessage);
            Section("Dot menu: New note");
            int before = c.State.Notes.Count;
            c.NewNote();
            await Wait(500);
            Check(dash.Notes != null && dash.Notes.IsVisible && dash.Notes.OpenId != 0 && c.State.Notes.Count == before + 1, "opens Notes with a fresh note ready to type");
            Shot(dash, "41-new-note");
            dash.Notes.FinishEdit();
            Check(c.State.Notes.Count == before, "left empty, it isn't kept");

            // Leave the data as the later checks expect it.
            c.RemoveTask(t.Id);
            c.RemoveTask(added.Id);
            c.DeleteHabit(coffee.Id);
            c.DeleteHabit(stretch.Id);
            dash.Navigate("today");
            await Wait(300);
            dash.Close();
            await Wait(300);
        }

        bool ctl_EffectsOff() { return c.State.Settings.Effects == 2; }

        async Task NotesPageChecks(DashboardWindow dash)
        {
            Section("Notes page");
            c.OpenDashboard();
            dash.Navigate("notes");
            await Wait(500);
            var np = dash.Notes;
            Check(np != null && dash.CurrentPage == "notes", "Notes page opens");
            Check(np.EmptyTitleText == "NO NOTES YET", "empty list says so (" + np.EmptyTitleText + ")");
            Shot(dash, "30-notes-empty");

            var store = c.State.Notes;
            np.NewNote();
            await Wait(200);
            Check(np.Editing && np.OpenId != 0, "NEW NOTE opens an empty note to type in");
            np.FinishEdit();
            await Wait(200);
            Check(store.Count == 0 && np.OpenId == 0, "leaving it empty throws it away");

            np.NewNote();
            np.TypeInEditor("# Weekend trip\n- [ ] Book the cabin");
            np.PressInEditor(Key.Enter);
            Check(np.EditorText.EndsWith("\n- [ ] "), "Enter on a checkbox starts the next one");
            np.PressInEditor(Key.Enter);
            Check(np.EditorText.EndsWith("Book the cabin\n"), "Enter on an empty one ends the list");
            np.TypeInEditor(np.EditorText + "- [x] Ask **Sam** about the car\n\nPack light. **Boots**, not shoes.\n- snacks\n- map");
            await Wait(600);
            var trip = store.Find(np.OpenId);
            Check(trip != null && trip.Title == "Weekend trip", "typing saves itself (" + (trip == null ? "none" : trip.Title) + ")");
            np.FinishEdit();
            await Wait(200);
            Check(np.RenderedShape() == "HCX_TBB", "markdown-lite renders heading, boxes, text, bullets (" + np.RenderedShape() + ")");
            np.ClickCheckbox(1);
            await Wait(200);
            Check(trip.Body.Contains("- [x] Book the cabin") && np.RenderedShape() == "HXX_TBB", "clicking a box ticks it in the text");

            var a = store.Add("Gift ideas\n- a good pen\n- **tea**", Controller.Now.AddMinutes(-90));
            var b = store.Add("Standup notes\nShip the report by Friday", Controller.Now.AddMinutes(-30));
            await Wait(200);
            np.Open(a.Id);
            np.ClickPin();
            await Wait(200);
            var order = np.ShownOrder();
            Check(order.Count == 3 && order[0] == a.Id && order[1] == trip.Id, "pinned first, then newest");
            Check(np.SummaryText.StartsWith("3 notes") && np.SummaryText.Contains("1 pinned"), "summary: " + np.SummaryText);
            np.Open(trip.Id);
            await Wait(250);
            Shot(dash, "31-notes");
            np.BeginEdit(1);
            await Wait(250);
            Shot(dash, "32-notes-editing");
            np.FinishEdit();

            np.SetSearch("report friday");
            await Wait(200);
            Check(np.RowCount == 1 && np.ShownOrder()[0] == b.Id, "search needs every word");
            np.SetSearch("");
            np.Open(b.Id);
            np.ClickTrash();
            await Wait(200);
            Check(store.Find(b.Id).Trashed && np.RowCount == 2 && np.OpenId == 0, "TRASH bins the note");
            np.ShowTrashView(true);
            await Wait(200);
            Check(np.InTrash && np.RowCount == 1, "the trash lists it");
            np.Open(b.Id);
            await Wait(200);
            Shot(dash, "33-notes-trash");
            np.ClickRestore();
            await Wait(200);
            Check(!store.Find(b.Id).Trashed && np.RowCount == 0 && np.EmptyTitleText == "TRASH IS EMPTY", "RESTORE brings it back");
            np.ShowTrashView(false);

            var back = new AppState();
            StateSerializer.Read(StateSerializer.Write(c.State), back, DateTime.UtcNow);
            Check(back.Notes.Count == 3 && back.Notes.Find(a.Id).Pinned && back.Notes.Find(trip.Id).Body == trip.Body, "notes are saved");
            dash.Close();
            await Wait(300);
            foreach (var n in store.Snapshot()) store.Delete(n.Id);
        }

        async Task TasksPageChecks(DashboardWindow dash, DateTime today)
        {
            Section("Tasks page");
            c.OpenDashboard();
            dash.Navigate("tasks");
            await Wait(500);
            var tp = dash.Tasks;
            Check(tp != null && dash.CurrentPage == "tasks", "Tasks page opens");

            tp.TypeAndEnter("Ship the report @tomorrow #work !!!");
            await Wait(350);
            var ship = c.State.Tasks[c.State.Tasks.Count - 1];
            Check(ship.Text == "Ship the report" && ship.Due == today.AddDays(1) && ship.Priority == 3 && TaskQuery.HasTag(ship, "work"),
                  "quick add reads the date, tag and priority (" + ship.Text + ")");
            var shipRow = tp.RowFor(ship.Id);
            Check(shipRow != null && shipRow.DueLabel == "Tomorrow" && shipRow.TagCount == 1, "the row shows 'Tomorrow' and #work");
            Check(shipRow != null && shipRow.CheckRingBrush == TaskRow.PriorityBrush(3), "high priority colours the check ring");
            Check(c.Panel != null && c.Panel.RowFor(ship.Id) != null, "the dot's list has it too, live");

            var fm = new FrameMeter();
            fm.Start();
            var sw = Stopwatch.StartNew();
            var rent = c.AddTask("Pay rent @today #home");
            var bank = c.AddTask("Call the bank #home");
            var old = c.AddTask("Return the library book");
            c.SetTaskDue(old.Id, today.AddDays(-3));
            sw.Stop();
            await Wait(350);
            fm.Stop();
            Line("  info  4 edits took " + sw.Elapsed.TotalMilliseconds.ToString("0.0") + " ms on the UI thread; next 350 ms: " + fm.Frames + " frames, worst gap " + fm.Worst.ToString("0") + " ms");
            Check(tp.SummaryText.Contains("due today") && tp.SummaryText.Contains("1 overdue"), "summary: " + tp.SummaryText);
            var shown = true;
            var why = "";
            foreach (var t in new[] { rent, bank, old })
            {
                var r = tp.RowFor(t.Id);
                bool ok = r != null && r.Opacity > 0.99 && r.RowGrow.ScaleY > 0.99 && r.ActualHeight > 20;
                shown &= ok;
                if (r != null) why += " " + r.Opacity.ToString("0.00") + "/" + r.RowGrow.ScaleY.ToString("0.00") + "/" + r.ActualHeight.ToString("0") + "/" + r.IsVisible;
                else why += " missing";
            }
            Check(shown, "new rows finished their entrance (opacity/scale/height/visible:" + why + ")");
            Check(tp.RowFor(old.Id).DueLabel == today.AddDays(-3).ToString("ddd") || tp.RowFor(old.Id).DueLabel.Length > 0, "overdue task shows its date");
            Shot(dash, "24-tasks-all");
            CaptureScreen(Native.WindowRect(dash.Handle), Path.Combine(outDir, "24b-tasks-all-real-screen.png"));

            int want;
            tp.SetView(TaskView.Today);
            await Wait(300);
            want = c.State.Tasks.Snapshot().FindAll(t => TaskQuery.InView(t, TaskView.Today, today)).Count;
            Check(tp.RowCount == want && tp.RowFor(old.Id) != null && tp.RowFor(rent.Id) != null, "Today view: due today plus overdue (" + tp.RowCount + ")");
            tp.SetView(TaskView.Upcoming);
            await Wait(300);
            Check(tp.RowCount == 1 && tp.RowFor(ship.Id) != null, "Upcoming view: dated later");
            tp.SetView(TaskView.All);
            await Wait(300);

            tp.SetTagFilter("home");
            await Wait(300);
            Check(tp.RowCount == 2 && tp.RowFor(bank.Id) != null, "#home filter shows 2");
            tp.TypeAndEnter("Buy light bulbs");
            await Wait(300);
            var bulbs = c.State.Tasks[c.State.Tasks.Count - 1];
            Check(TaskQuery.HasTag(bulbs, "home") && tp.RowFor(bulbs.Id) != null, "adding while #home is on tags the task #home");
            Shot(dash, "25-tasks-tag-filter");
            tp.SetTagFilter(null);
            tp.SetSearch("bank");
            await Wait(300);
            Check(tp.RowCount == 1 && tp.RowFor(bank.Id) != null, "search finds 'bank'");
            tp.SetSearch("zzqx");
            await Wait(300);
            Check(tp.RowCount == 0 && tp.EmptyTitleText == "No matches", "no matches says so");
            tp.SetSearch("");
            await Wait(300);

            tp.Select(ship.Id);
            await Wait(400);
            Check(tp.DetailOpen && tp.RowFor(ship.Id).Selected, "clicking a task opens its details");
            tp.Prio1.IsChecked = true;
            tp.DueToday.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            tp.NotesBox.Text = "Charts on page 2";
            tp.TagInput.Text = "q4";
            tp.TagInput.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(tp.TagInput), 0, Key.Enter) { RoutedEvent = Keyboard.KeyDownEvent });
            await Wait(350);
            Check(ship.Priority == 1 && ship.Due == today && ship.Notes == "Charts on page 2" && TaskQuery.HasTag(ship, "q4"),
                  "details set priority, due date, notes and a tag");
            Check(c.Panel.RowFor(ship.Id).NotesPreviewText == "Charts on page 2" && c.Panel.RowFor(ship.Id).DueLabel == "Today",
                  "the dot's row follows the edits");
            Shot(dash, "26-task-detail");
            tp.Select(0);
            await Wait(300);
            Check(!tp.DetailOpen, "closing the details");

            var order = tp.ShownOrder();
            var first = tp.RowFor(order[0]);
            // Rows differ in height (only some have a second line), so drag past the next two rows exactly.
            double dragDistance = tp.RowFor(order[1]).ActualHeight + tp.RowFor(order[2]).ActualHeight + first.ActualHeight * 0.2;
            Check(tp.BeginDrag(first), "a drag starts on a row");
            for (int step = 1; step <= 10; step++)
            {
                tp.DragBy(dragDistance * step / 10);
                await Wait(20);
            }
            await Wait(200);
            tp.EndDrag();
            await Wait(450);
            var after = tp.ShownOrder();
            Check(after[2] == order[0] && after[0] == order[1] && after[1] == order[2], "dragging the top row down two places reorders the list (" + string.Join(",", order) + " -> " + string.Join(",", after) + ", h=" + first.ActualHeight.ToString("0") + ")");
            Check(c.State.Tasks.IndexOf(order[0]) > c.State.Tasks.IndexOf(order[2]), "and the shared store keeps the new order");
            tp.Select(after[2]);
            tp.MoveSelected(-1);
            await Wait(300);
            Check(tp.ShownOrder()[1] == order[0], "Alt+Up moves the selected task up");
            tp.Select(0);

            c.ToggleTask(bank.Id);
            await Wait(1400);
            Check(tp.RowFor(bank.Id) == null, "a finished task leaves the list after a beat");
            tp.SetView(TaskView.Completed);
            await Wait(350);
            Check(tp.RowFor(bank.Id) != null && tp.RowFor(bank.Id).IsDone, "and appears in Completed");
            Shot(dash, "27-tasks-completed");
            c.ToggleTask(bank.Id);
            await Wait(500);
            Check(tp.RowFor(bank.Id) == null && !bank.Done, "un-checking it there restores it");
            tp.SetView(TaskView.All);
            await Wait(300);

            dash.Navigate("today");
            await Wait(600);
            c.SetTaskDue(bulbs.Id, today.AddDays(5));
            await Wait(300);
            Check(dash.Today.RowFor(bulbs.Id) == null && dash.Today.RowFor(rent.Id) != null, "Today shows today's tasks, not later ones");
            Check(dash.Today.LaterText.Contains("later"), "and links to the later ones (" + dash.Today.LaterText + ")");
            Shot(dash, "28-today-tasks");

            var back = new AppState();
            StateSerializer.Read(StateSerializer.Write(c.State), back, DateTime.UtcNow);
            var b2 = back.Tasks.Find(ship.Id);
            Check(b2 != null && b2.Priority == 1 && b2.Due == today && b2.Tags.Count == 2, "due date, priority and tags are saved");
            dash.Close();
            await Wait(300);

            c.Expand(false);
            await Wait(700);
            Screen("29-dot-list-with-dates");
            c.Collapse();
            await Wait(500);
            foreach (var t in new[] { ship, rent, bank, old, bulbs }) c.RemoveTask(t.Id); // leave the list as the later checks expect
            await Wait(300);
        }

        void Section(string name) { Line(""); Line("[" + name + "]"); }

        void Line(string s) { log.AppendLine(s); }

        void Check(bool ok, string what)
        {
            checks++;
            if (ok) Line("  PASS  " + what);
            else Fail(what);
        }

        void Fail(string what)
        {
            failures++;
            Line("  FAIL  " + what);
        }

        // Renders a window's own pixels over a neutral backdrop (shows true transparency).
        void Shot(Window w, string name)
        {
            double s = c.Dot.Scale;
            int pw = (int)Math.Ceiling(w.ActualWidth * s), ph = (int)Math.Ceiling(w.ActualHeight * s);
            var rtb = new RenderTargetBitmap(pw, ph, 96 * s, 96 * s, PixelFormats.Pbgra32);
            var backdrop = new DrawingVisual();
            using (var dc = backdrop.RenderOpen())
            {
                dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(0x4B, 0x5D, 0x73), Color.FromRgb(0x2C, 0x36, 0x44), 45), null, new Rect(0, 0, w.ActualWidth, w.ActualHeight));
            }
            rtb.Render(backdrop);
            rtb.Render(w);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var f = File.Create(Path.Combine(outDir, name + ".png"))) enc.Save(f);
            var thin = TextShade.Thin(w);
            Check(thin.Count == 0, name + ": no thin text" + (thin.Count == 0 ? "" : " (" + string.Join(" | ", thin) + ")"));
        }

        // Real screen capture (includes layered windows) around the dot and panel.
        void Screen(string name)
        {
            var u = c.Dot.DotRect;
            int pad = Px(40);
            int x0 = u.X - pad, y0 = u.Y - pad, x1 = u.Right + pad, y1 = u.Bottom + pad;
            if (c.Panel != null && c.Panel.IsVisible)
            {
                var p = Native.WindowRect(c.Panel.Handle);
                x0 = Math.Min(x0, p.X); y0 = Math.Min(y0, p.Y);
                x1 = Math.Max(x1, p.Right); y1 = Math.Max(y1, p.Bottom);
            }
            CaptureScreen(new RectI(x0, y0, x1 - x0, y1 - y0), Path.Combine(outDir, name + ".png"));
        }

        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr dst, int x, int y, int w, int h, IntPtr src, int sx, int sy, int rop);

        [MethodImpl(MethodImplOptions.NoInlining)] // keeps System.Drawing out of normal runs
        static void CaptureScreen(RectI r, string path)
        {
            const int SRCCOPY = 0x00CC0020, CAPTUREBLT = 0x40000000; // CAPTUREBLT includes layered windows
            using (var bmp = new System.Drawing.Bitmap(r.W, r.H))
            {
                using (var g = System.Drawing.Graphics.FromImage(bmp))
                {
                    IntPtr screen = GetDC(IntPtr.Zero), dst = g.GetHdc();
                    BitBlt(dst, 0, 0, r.W, r.H, screen, r.X, r.Y, SRCCOPY | CAPTUREBLT);
                    g.ReleaseHdc(dst);
                    ReleaseDC(IntPtr.Zero, screen);
                }
                bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            }
        }
    }
}
