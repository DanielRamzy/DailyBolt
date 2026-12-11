using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Win32;
using Dailybolt.Core;

namespace Dailybolt
{
    // The brain: owns state, both windows, the countdown tick, the alarm and persistence.
    sealed class Controller
    {
        const int HotkeyId = 0xB01D, AppHotkeyId = 0xB01E, CaptureHotkeyId = 0xB01F;
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public readonly AppState State;
        public readonly bool TestMode;
        readonly Storage storage;
        readonly Alarm alarm = new Alarm();
        readonly DispatcherTimer tick = new DispatcherTimer();
        readonly DispatcherTimer focusTick = new DispatcherTimer();     // once a second, only while focusing
        readonly DispatcherTimer saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        readonly DispatcherTimer topmostTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        readonly DispatcherTimer dayTimer = new DispatcherTimer();      // wakes at the 4 am day boundary
        readonly DispatcherTimer reminderTimer = new DispatcherTimer(); // wakes at the next habit reminder
        readonly Dictionary<long, DateTime> snoozedUntil = new Dictionary<long, DateTime>();
        readonly HashSet<string> remindedToday = new HashSet<string>();
        readonly List<string> notices = new List<string>();
        Toaster toaster;
        bool hotkeyRegistered, appHotkeyRegistered, captureHotkeyRegistered, fakeStartup, importing;
        CaptureWindow capture;

        public DotWindow Dot { get; private set; }
        public PanelWindow Panel { get; private set; }
        public DashboardWindow Dashboard { get; private set; }
        public bool IsExpanded { get; private set; }
        public bool IsAlarmRinging { get; private set; }
        public Edges Docked { get; private set; }
        public Edges Tucked { get; private set; }

        Settings S { get { return State.Settings; } }

        // Today's date as a day key (the day runs 4 am to 4 am).
        public DateTime Today { get { return Days.Key(DateTime.Now); } }
        public IList<string> Notices { get { return notices; } }
        internal Toaster Toasts { get { return toaster; } }
        internal static DateTime Now { get { return DateTime.UtcNow; } }

        public Controller(string dataDir, bool testMode)
        {
            TestMode = testMode;
            storage = new Storage(dataDir);
            // First run after the BoldList -> Dailybolt rename: copy the old save across.
            try { storage.AdoptLegacy(Path.Combine(Path.GetDirectoryName(dataDir) ?? "", "BoldList")); }
            catch (Exception ex) { App.Log(ex); }
            State = storage.Load(Now);
            State.Tasks.Changed += OnTasksChanged;
            State.Habits.Changed += OnHabitsChanged;
            State.Notes.Changed += OnNotesChanged;
            HabitRow.Lookup = id => State.Habits.Find(id);
            dayTimer.Tick += delegate { OnNewDay(); };
            reminderTimer.Tick += delegate { OnReminderTick(); };
            tick.Tick += OnTick;
            focusTick.Tick += delegate { OnFocusTick(); };
            saveTimer.Tick += delegate { SaveNow(); };
            topmostTimer.Tick += delegate { KeepOnTop(); };
        }

        public void Start()
        {
            ThemeManager.Init(Application.Current.Resources, S);
            Sfx.Enabled = S.Sfx;

            Dot = new DotWindow(this);
            Dot.SetDiameter(Settings.DotDiameter(S.DotSize));
            Dot.InitHandle();
            PlaceDotInitially();
            Dot.Show();
            UpdateDocked();
            Dot.PopIn(DotOpacityTarget());
            RefreshDot();

            if (!TestMode)
            {
                hotkeyRegistered = Native.RegisterHotKey(Dot.Handle, HotkeyId, Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_NOREPEAT, 0x42 /* B */);
                appHotkeyRegistered = Native.RegisterHotKey(Dot.Handle, AppHotkeyId, Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_NOREPEAT, 0x4F /* O */);
                captureHotkeyRegistered = Native.RegisterHotKey(Dot.Handle, CaptureHotkeyId, Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_NOREPEAT, 0x20 /* Space */);
                MigrateStartupEntry();
            }

            Reschedule();
            topmostTimer.Start();
            toaster = new Toaster(this);
            OnNewDay(); // settle any days missed while the app was closed, then arm the timers
            OnFocusTick(); // a focus block that ended while the app was closed is logged now
            // Build the list window while idle so the first click opens it instantly.
            Dot.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(PrewarmPanel));
        }

        // ---------- geometry ----------

        int Px(double dip) { return (int)Math.Round(dip * Dot.Scale); }
        int SnapThreshold { get { return Px(56); } }
        int EdgeMargin { get { return Px(8); } }

        void PlaceDotInitially()
        {
            int d = Dot.DotPx;
            RectI r;
            if (S.HasPosition)
            {
                r = new RectI(S.DotX, S.DotY, d, d);
            }
            else
            {
                var wa = Native.PrimaryWorkArea();
                r = new RectI(wa.Right - EdgeMargin - d, wa.Y + (int)(wa.H * 0.28), d, d);
            }
            r = Place(r);
            Dot.MoveDotTo(r.X, r.Y);
        }

        // Where a dot dropped at r should end up: on screen, snapped to nearby edges and, if
        // enabled, tucked half past the edge it's docked to.
        RectI Place(RectI r)
        {
            var work = Native.WorkAreaFor(r);
            var target = Geometry.Snap(r, work, SnapThreshold, EdgeMargin, S.SnapToEdges);
            if (S.SnapToEdges && S.TuckIntoEdges)
            {
                Edges tucked;
                target = Geometry.Tuck(target, work, EdgeMargin, Native.TuckableEdges(target), out tucked);
            }
            return target;
        }

        void UpdateDocked()
        {
            var r = Dot.DotRect;
            var work = Native.WorkAreaFor(r);
            Docked = Geometry.DockedEdges(r, work, EdgeMargin);
            var tucked = Geometry.TuckedEdge(r, work);
            if (tucked != Tucked)
            {
                Tucked = tucked;
                RefreshDot();
            }
            RefreshDotOpacity();
        }

        void SavePosition(RectI r)
        {
            S.HasPosition = true;
            S.DotX = r.X;
            S.DotY = r.Y;
            ScheduleSave();
        }

        // Re-snaps the dot where it is (after a size change, display change or snap toggle).
        void Resnap(bool animate)
        {
            var r = Dot.DotRect;
            var target = Place(r);
            Action done = delegate
            {
                UpdateDocked();
                SavePosition(target);
            };
            if (animate) Dot.AnimateDotTo(target.X, target.Y, 260, done);
            else
            {
                Dot.MoveDotTo(target.X, target.Y);
                done();
            }
        }

        internal void OnDragStarted()
        {
            MiniMenu.Close();
            if (IsExpanded) Collapse();
            if (Tucked != Edges.None)
            {
                Tucked = Edges.None; // picked up: recentre the face while it's being carried
                RefreshDot();
            }
            RefreshDotOpacity();
        }

        internal void OnDragEnded(RectI dot, double vx, double vy)
        {
            var flung = Geometry.Fling(dot, vx, vy, 0.09, Px(420));
            var target = Place(flung);
            double dx = target.X - dot.X, dy = target.Y - dot.Y;
            double dist = Math.Sqrt(dx * dx + dy * dy);
            Docked = Edges.None;
            RefreshDotOpacity();
            Dot.AnimateDotTo(target.X, target.Y, 200 + Math.Min(dist, 800) * 0.2, delegate
            {
                SavePosition(target);
                Dot.RecheckHover();
                UpdateDocked();
            });
        }

        internal void OnDisplayChanged()
        {
            Dot.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate
            {
                if (IsExpanded) Collapse();
                Resnap(false);
            }));
        }

        // ---------- expand / collapse ----------

        public void Toggle()
        {
            if (IsExpanded) Collapse();
            else Expand(true);
        }

        internal void OnHotkey(int id)
        {
            if (id == AppHotkeyId) OpenDashboard();
            else if (id == CaptureHotkeyId) ShowCapture();
            else if (IsAlarmRinging) AcknowledgeAlarm();
            else Toggle();
        }

        // ---------- dashboard ----------

        // Opens the full app, or brings it to the front if it's already open.
        public void OpenDashboard()
        {
            if (IsExpanded) Collapse();
            if (Dashboard == null)
            {
                System.Windows.Media.RenderOptions.ProcessRenderMode = RenderMode.Default; // a normal window: GPU
                Dashboard = new DashboardWindow(this);
            }
            Dashboard.Present();
        }

        // A task's timer button in the dashboard opens the dot's timer picker for it.
        internal void OpenTimerFor(long taskId)
        {
            Expand(true);
            Panel.OpenTimerSheet(taskId);
        }

        public void Expand(bool activate)
        {
            EnsurePanel();
            if (IsExpanded)
            {
                if (activate) Panel.Activate();
                return;
            }
            IsExpanded = true;
            MiniMenu.Close();
            var dot = Dot.DotRect;
            var p = Geometry.PlacePanel(dot, Native.WorkAreaFor(dot), Px(PanelWindow.WindowWidth), Px(PanelWindow.MaxWindowHeight),
                                        Px(PanelWindow.Inset), (int)Math.Round(dot.W * 0.25), Px(PanelWindow.MinCardHeight));
            Panel.OpenAt(p, Dot.Scale, activate);
            Native.BringToTop(Dot.Handle);
            RefreshDot();
            RefreshDotOpacity();
        }

        public void Collapse()
        {
            if (!IsExpanded) return;
            IsExpanded = false;
            // A finished timer that was already acknowledged is done once the list closes.
            if (State.Timer.Phase == TimerPhase.Finished && !IsAlarmRinging) StopTimer();
            Panel.Fold();
            RefreshDot();
            RefreshDotOpacity();
        }

        void EnsurePanel()
        {
            if (Panel != null) return;
            // The process starts CPU-only so the dot shows instantly; the list gets the GPU for
            // its 60 fps animations (the dot keeps its per-window CPU mode).
            if (Environment.GetEnvironmentVariable("DAILYBOLT_RENDER") != "software")
                System.Windows.Media.RenderOptions.ProcessRenderMode = RenderMode.Default;
            Panel = new PanelWindow(this);
            Panel.InitHandle();
            Panel.Deactivated += delegate
            {
                if (S.AutoCollapse && IsExpanded && !MiniMenu.IsOpen && !Dot.IsDragging) Collapse();
            };
        }

        void PrewarmPanel()
        {
            EnsurePanel();
            if (!IsExpanded) Panel.Prewarm();
        }

        // Other always-on-top apps can climb above us; re-raise only when one actually overlaps.
        void KeepOnTop()
        {
            if (Dot.IsDragging || MiniMenu.IsOpen) return;
            bool panelUp = Panel != null && Panel.IsVisible;
            if (panelUp && Native.IsCovered(Panel.Handle, Dot.Handle)) Native.BringToTop(Panel.Handle);
            if (Native.IsCovered(Dot.Handle, IntPtr.Zero)) Native.BringToTop(Dot.Handle);
        }

        // ---------- dot state ----------

        public void RefreshDot()
        {
            if (Dot == null) return;
            var t = State.Timer;
            var now = Now;
            // A task timer wins the dot; otherwise a focus block or break shows there.
            if (!(t.Phase == TimerPhase.Running || t.Phase == TimerPhase.Paused) && State.Pomo.Active && !IsAlarmRinging) t = State.Pomo.Clock;
            Dot.Render(new DotView
            {
                Expanded = IsExpanded,
                Alarm = IsAlarmRinging,
                TimerOn = t.Phase == TimerPhase.Running || t.Phase == TimerPhase.Paused,
                Paused = t.Phase == TimerPhase.Paused,
                Tuck = Tucked,
                TimerText = Tucked != Edges.None ? TimeFormat.Compact(t.RemainingMs(now)) : TimeFormat.Dot(t.RemainingMs(now)),
                Fraction = t.FractionRemaining(now),
                Remaining = State.Tasks.RemainingCount,
            });
        }

        double DotOpacityTarget()
        {
            bool fade = (Docked != Edges.None || S.FadeWhenFloating)
                        && !Dot.IsHovering && !Dot.IsDragging && !IsExpanded && !IsAlarmRinging;
            return fade ? Settings.OpacityFor(S.DockOpacity) : 1.0;
        }

        public void RefreshDotOpacity()
        {
            if (Dot != null) Dot.FadeTo(DotOpacityTarget());
        }

        // From the dot's menu: open Notes with a fresh note ready to type in.
        public void NewNote()
        {
            OpenDashboard();
            Dashboard.Navigate("notes");
            Dashboard.Dispatcher.BeginInvoke(new Action(() => Dashboard.Notes.NewNote()), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        internal void ShowDotMenu(UIElement target)
        {
            var items = new List<MenuEntry>();
            items.Add(new MenuEntry("\uE8A7", "Open Dailybolt", OpenDashboard));
            int quick = 0;
            foreach (var h in State.Habits.Active())
            {
                if (quick == 4 || !HabitMath.NeedsToday(h, Today)) continue;
                long id = h.Id;
                if (quick++ == 0) items.Add(MenuEntry.Separator);
                items.Add(new MenuEntry("\uE73E", "Check in: " + h.Name, () => ToggleHabit(id, Today, null)));
            }
            items.Add(new MenuEntry(IsExpanded ? "" : "", IsExpanded ? "Close list" : "Open list", Toggle));
            items.Add(new MenuEntry("", "New task", delegate
            {
                Expand(true);
                Panel.BeginAdd();
            }));
            items.Add(new MenuEntry("\uE70B", "New note", NewNote));
            var phase = State.Timer.Phase;
            if (phase == TimerPhase.Running || phase == TimerPhase.Paused)
            {
                items.Add(MenuEntry.Separator);
                items.Add(new MenuEntry(phase == TimerPhase.Running ? "" : "", phase == TimerPhase.Running ? "Pause timer" : "Resume timer", TogglePause));
                items.Add(new MenuEntry("", "Stop timer", StopTimer));
            }
            items.Add(MenuEntry.Separator);
            items.Add(new MenuEntry("", "Completed tasks (" + State.Tasks.Completed().Count + ")", delegate
            {
                Expand(true);
                Panel.OpenCompleted();
            }));
            items.Add(new MenuEntry("", "Settings", OpenSettingsPage));
            items.Add(new MenuEntry("", "Quit Dailybolt", Quit) { Danger = true });
            MiniMenu.Show(target, items.ToArray());
        }

        // ---------- habits ----------

        void OnHabitsChanged()
        {
            ScheduleSave();
            PlayGame(true);
            if (Dashboard != null) Dashboard.OnHabitsChanged();
            RescheduleReminders();
        }

        public Habit AddHabit(Habit h) { return State.Habits.Add(h, Today); }
        public void UpdateHabit(Habit h) { State.Habits.Update(h); }
        public void SetHabitArchived(long id, bool archived) { State.Habits.SetArchived(id, archived); }
        public void MoveHabit(long id, int index) { State.Habits.Move(id, index); }

        public void DeleteHabit(long id)
        {
            if (toaster != null) toaster.Withdraw(id);
            State.Habits.Remove(id);
        }

        // Check in (or undo) a day. Celebrates in the dashboard when it's up, else on the dot.
        public CheckResult ToggleHabit(long id, DateTime day, FrameworkElement anchor)
        {
            var r = State.Habits.Toggle(id, day, Today);
            if (!r.Changed) return r;
            var h = State.Habits.Find(id);
            if (r.Checked && h != null)
            {
                if (day == Today && toaster != null) toaster.Withdraw(id);
                if (Dashboard != null && Dashboard.IsVisible && Dashboard.WindowState != WindowState.Minimized) Dashboard.Celebrate(h, r, anchor);
                else if (r.Milestone > 0 || r.FreezeEarned) Dot.Flash(HabitLook.ColorOf(h.Color));
            }
            return r;
        }

        // Runs at start-up, at 4 am and after the PC wakes: resolves missed days (spending
        // freezes where they save a streak), refreshes "today", re-arms the timers.
        internal void OnNewDay()
        {
            dayTimer.Stop();
            var today = Today;
            foreach (var use in State.Habits.Settle(today))
            {
                var h = State.Habits.Find(use.HabitId);
                if (h == null) continue;
                string text = "A freeze saved your " + use.Saved + "-day " + h.Name + " streak on " + use.Day.ToString("dddd", System.Globalization.CultureInfo.CurrentCulture) + ".";
                notices.Add(text);
                if (!TestMode && toaster != null)
                    toaster.Show(new CardSpec { Title = "Streak saved", Body = text, Icon = "flame", Color = ThemeManager.Brush("B.Freeze"), Soft = HabitLook.Soft(5), AutoCloseSeconds = 9 });
            }
            remindedToday.RemoveWhere(k => !k.EndsWith(today.ToString("yyyyMMdd")));
            try { Backups.Daily(DataFolder, StateSerializer.Write(State), today, false); }
            catch (Exception ex) { App.Log(ex); }
            PlayGame(false); // a new day draws new quests; an old save gets its history paid
            if (Dashboard != null) Dashboard.OnHabitsChanged();
            var next = today.AddDays(1).AddHours(Days.BoundaryHour).AddSeconds(2);
            dayTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(1000, Math.Min(int.MaxValue, (next - DateTime.Now).TotalMilliseconds)));
            dayTimer.Start();
            RescheduleReminders();
        }

        public void DismissNotice(string text) { notices.Remove(text); }

        // One timer, set to the next reminder (or snooze) time; nothing ticks in between.
        void RescheduleReminders()
        {
            reminderTimer.Stop();
            var now = DateTime.Now;
            var next = Reminders.Next(State.Habits.Active(), now);
            foreach (var t in snoozedUntil.Values) if (t > now && (next == null || t < next.Value)) next = t;
            if (next == null) return;
            reminderTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(200, Math.Min(int.MaxValue, (next.Value - now).TotalMilliseconds + 300)));
            reminderTimer.Start();
        }

        void OnReminderTick()
        {
            var now = DateTime.Now;
            string day = Today.ToString("yyyyMMdd");
            foreach (var kv in new List<KeyValuePair<long, DateTime>>(snoozedUntil))
            {
                if (kv.Value > now) continue;
                snoozedUntil.Remove(kv.Key);
                remindedToday.Remove(kv.Key + ":" + day); // a snooze that's up reminds again
            }
            foreach (var h in Reminders.Due(State.Habits.Active(), now))
            {
                if (snoozedUntil.ContainsKey(h.Id) || !remindedToday.Add(h.Id + ":" + day)) continue;
                ShowReminder(h);
            }
            RescheduleReminders();
        }

        void ShowReminder(Habit h)
        {
            int streak = HabitMath.Current(h, Today);
            long id = h.Id;
            toaster.Show(new CardSpec
            {
                Key = id,
                Title = "Time for " + h.Name,
                Body = streak > 0 ? "Keep your " + streak + (h.CountsInWeeks ? "-week" : "-day") + " streak alive." : "Check in to start a streak today.",
                Icon = h.Icon, ColorIndex = h.Color, Color = HabitLook.Brush(h.Color), Soft = HabitLook.Soft(h.Color),
                Primary = "Done", OnPrimary = () => ToggleHabit(id, Today, null),
                Secondary = "In 30 min", OnSecondary = () => { snoozedUntil[id] = DateTime.Now.AddMinutes(30); RescheduleReminders(); },
            });
            Dot.SetNudge(true);
        }

        internal void OnToastsIdle()
        {
            if (Dot != null) Dot.SetNudge(false);
        }

        // For the self-test: fire the reminder check as if its time had come.
        internal void RunRemindersNow() { OnReminderTick(); }

        // ---------- tasks ----------

        void OnNotesChanged()
        {
            ScheduleSave();
            PlayGame(true);
            if (Dashboard != null && Dashboard.Notes != null) Dashboard.Notes.OnNotesChanged();
        }

        void OnTasksChanged()
        {
            ScheduleSave();
            PlayGame(true);
            RefreshDot();
            if (Panel != null) Panel.SyncTasks();
            if (Dashboard != null) Dashboard.OnTasksChanged();
        }

        // One task row wired to the shared store; used by the dot's list and the dashboard.
        internal TaskRow MakeTaskRow(Action<long> openTimer)
        {
            var row = new TaskRow();
            row.ToggleRequested += r => ToggleTask(r.Id);
            row.DeleteRequested += r => RemoveTask(r.Id);
            row.TimerRequested += r => openTimer(r.Id);
            row.RenameCommitted += (r, text) => RenameTask(r.Id, text);
            row.NotesChanged += (r, text) => SetNotes(r.Id, text);
            row.MenuRequested += r =>
            {
                var item = State.Tasks.Find(r.Id);
                if (item == null) return;
                var today = Today;
                var entries = new List<MenuEntry>
                {
                    new MenuEntry("", "Start timer…", () => openTimer(r.Id)),
                    new MenuEntry("", "Focus on this", () => FocusOn(r.Id)),
                    new MenuEntry("", "Rename", r.BeginRename),
                    new MenuEntry("", r.IsDone ? "Mark as not done" : "Mark as done", () => ToggleTask(r.Id)),
                    MenuEntry.Separator,
                };
                if (!item.HasDue || item.Due != today) entries.Add(new MenuEntry("\uE787", "Due today", () => SetTaskDue(r.Id, today)));
                if (!item.HasDue || item.Due != today.AddDays(1)) entries.Add(new MenuEntry("\uE787", "Due tomorrow", () => SetTaskDue(r.Id, today.AddDays(1))));
                if (item.HasDue) entries.Add(new MenuEntry("", "Clear due date", () => SetTaskDue(r.Id, DateTime.MinValue)));
                entries.Add(item.Priority == 3 ? new MenuEntry("", "Remove priority", () => SetTaskPriority(r.Id, 0))
                                               : new MenuEntry("\uE7C1", "High priority", () => SetTaskPriority(r.Id, 3)));
                entries.Add(MenuEntry.Separator);
                entries.Add(new MenuEntry("", "Delete", () => RemoveTask(r.Id)) { Danger = true });
                MiniMenu.Show(r, entries.ToArray());
            };
            return row;
        }

        // Every add box understands "#tag", "!"/"!!"/"!!!" and "@today/@tomorrow/@fri".
        public TodoItem AddTask(string text)
        {
            var q = TaskQuery.Parse(text, Today);
            return State.Tasks.Add(q.Text, q.Due, q.Priority, q.Tags);
        }

        public void SetTaskDue(long id, DateTime due) { State.Tasks.SetDue(id, due); }
        public void SetTaskPriority(long id, int priority) { State.Tasks.SetPriority(id, priority); }
        public void SetTaskTags(long id, IEnumerable<string> tags) { State.Tasks.SetTags(id, tags); }
        public void MoveTask(long id, long targetId, bool after) { State.Tasks.MoveNextTo(id, targetId, after); }

        public void ToggleTask(long id)
        {
            var item = State.Tasks.Find(id);
            if (item == null) return;
            // Finishing a task ends its timer; it's heading to Completed.
            if (!item.Done && State.Timer.IsActive && State.Timer.TaskId == id) StopTimer();
            State.Tasks.Toggle(id);
            if (!item.Done) { Sfx.Play(Sfx.Undo); return; }
            if (Dashboard != null && Dashboard.IsVisible && Dashboard.WindowState != WindowState.Minimized) Dashboard.CelebrateTask(id);
            else Sfx.Play(Sfx.Tick);
        }

        // Every option lives on the dashboard's Settings page.
        public void OpenSettingsPage()
        {
            OpenDashboard();
            Dashboard.Navigate("settings");
        }

        // Brings a completed task back to the active list (it keeps its place and notes).
        public void RestoreTask(long id) { State.Tasks.SetDone(id, false); }

        public void SetNotes(long id, string notes) { State.Tasks.SetNotes(id, notes); }

        public void RenameTask(long id, string text) { State.Tasks.Rename(id, text); }

        public void RemoveTask(long id)
        {
            if (State.Timer.IsActive && State.Timer.TaskId == id) StopTimer();
            State.Tasks.Remove(id);
        }

        public void ClearCompleted()
        {
            var t = State.Timer;
            if (t.IsActive)
            {
                var item = State.Tasks.Find(t.TaskId);
                if (item != null && item.Done) StopTimer();
            }
            State.Tasks.ClearCompleted();
        }

        // ---------- timer ----------

        public void StartTimer(long taskId, long ms)
        {
            if (ms <= 0 || State.Tasks.Find(taskId) == null) return;
            Silence();
            State.Timer.Start(taskId, ms, Now);
            TimerChanged();
        }

        public void TogglePause()
        {
            var t = State.Timer;
            if (t.Phase == TimerPhase.Running) t.Pause(Now);
            else if (t.Phase == TimerPhase.Paused) t.Resume(Now);
            TimerChanged();
        }

        public void AddTime(long ms)
        {
            Silence();
            State.Timer.AddTime(ms, Now);
            TimerChanged();
        }

        public void StopTimer()
        {
            Silence();
            State.Timer.Stop();
            TimerChanged();
        }

        public void CompleteTimerTask()
        {
            long id = State.Timer.TaskId;
            StopTimer();
            State.Tasks.SetDone(id, true);
        }

        void TimerChanged()
        {
            ScheduleSave();
            Reschedule();
            RefreshDot();
            if (Panel != null) Panel.RefreshTimer();
        }

        // Ticks right after each displayed second changes, and not at all when nothing is running.
        void Reschedule()
        {
            tick.Stop();
            var t = State.Timer;
            if (t.Phase != TimerPhase.Running) return;
            long rem = t.RemainingMs(Now);
            long next = rem % 1000;
            if (next == 0) next = 1000;
            tick.Interval = TimeSpan.FromMilliseconds(next + 8);
            tick.Start();
        }

        void OnTick(object sender, EventArgs e)
        {
            tick.Stop();
            if (State.Timer.Update(Now))
            {
                OnTimerFinished();
                return;
            }
            RefreshDot();
            if (Panel != null) Panel.RefreshTimer();
            Reschedule();
        }

        void OnTimerFinished()
        {
            IsAlarmRinging = true;
            if (S.Sound) alarm.PlayLooping(TimeSpan.FromSeconds(45));
            KeepOnTop();
            RefreshDot();
            RefreshDotOpacity();
            if (Panel != null) Panel.RefreshTimer();
            ScheduleSave();
        }

        void Silence()
        {
            if (!IsAlarmRinging) return;
            IsAlarmRinging = false;
            alarm.Stop();
            RefreshDot();
            RefreshDotOpacity();
        }

        public void AcknowledgeAlarm()
        {
            Silence();
            Expand(true);
            if (Panel != null) Panel.RefreshTimer();
        }

        // Returns true when the press was used to silence the alarm.
        internal bool OnDotPressed()
        {
            if (!IsAlarmRinging) return false;
            AcknowledgeAlarm();
            return true;
        }

        // ---------- settings ----------

        public void SetDockOpacity(DockOpacity value)
        {
            S.DockOpacity = value;
            RefreshDotOpacity();
            ScheduleSave();
        }

        public void SetFadeFloating(bool on)
        {
            S.FadeWhenFloating = on;
            RefreshDotOpacity();
            ScheduleSave();
        }

        // Window colour (Palette.WindowNames): every window, the dot and the panel recolour together.
        public void SetWindow(int window)
        {
            S.Window = window;
            S.Normalize();
            ThemeManager.Apply(S, true);
            ScheduleSave();
        }

        public void SetSky(int sky)
        {
            S.Sky = sky;
            S.Normalize();
            if (Dashboard != null) Dashboard.OnLookChanged();
            ScheduleSave();
        }

        public void SetSfx(bool on)
        {
            S.Sfx = on;
            Sfx.Enabled = on;
            if (on) Sfx.Play(Sfx.Confirm);
            ScheduleSave();
        }

        public void SetCrt(bool on)
        {
            S.Crt = on;
            if (Dashboard != null) Dashboard.OnLookChanged();
            ScheduleSave();
        }

        public void SetDotSize(int size)
        {
            if (size == S.DotSize) return;
            S.DotSize = size;
            S.Normalize();
            var before = Dot.DotRect;
            Dot.SetDiameter(Settings.DotDiameter(S.DotSize));
            RefreshDot();
            // The window resizes during the next layout pass; re-centre once it has.
            Dot.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate
            {
                int d = Dot.DotPx;
                Dot.MoveDotTo((int)Math.Round(before.CenterX - d / 2.0), (int)Math.Round(before.CenterY - d / 2.0));
                Resnap(false);
            }));
        }

        public void SetSnap(bool on)
        {
            S.SnapToEdges = on;
            ScheduleSave();
            Resnap(true);
        }

        public void SetTuck(bool on)
        {
            S.TuckIntoEdges = on;
            ScheduleSave();
            Resnap(true);
        }

        public void SetSound(bool on)
        {
            S.Sound = on;
            if (!on) alarm.Stop();
            ScheduleSave();
        }

        public void SetEffects(int level)
        {
            S.Effects = level;
            ScheduleSave();
        }

        // Spends XP on a streak freeze (the habit store's Changed event saves and redraws).
        public bool BuyFreeze() { return GameRules.BuyFreeze(State, Now); }

        // The XP ledger follows every change; level-ups and trophies cheer in the dashboard
        // when it's up, else as a card beside the dot.
        void PlayGame(bool live)
        {
            if (importing) return;
            var o = GameRules.Reconcile(State, Now, TimeZoneInfo.Local, live);
            if (!o.Changed) return;
            ScheduleSave();
            if (Dashboard != null) Dashboard.OnGameChanged(o);
            bool shown = Dashboard != null && Dashboard.IsVisible && Dashboard.WindowState != WindowState.Minimized;
            if (shown || TestMode || toaster == null || S.Effects == 2) return;
            if (o.LevelAfter > o.LevelBefore)
                toaster.Show(new CardSpec { Title = "Level " + o.LevelAfter + "!", Body = "You're a level " + o.LevelAfter + " " + GameRules.Rank(o.LevelAfter) + " now.", Icon = "star", ColorIndex = 0, Color = HabitLook.Brush(0), Soft = HabitLook.Soft(0), AutoCloseSeconds = 7 });
            foreach (var b in o.NewBadges)
                toaster.Show(new CardSpec { Title = "Trophy: " + b.Name, Body = b.Text + ".", Icon = b.Icon, ColorIndex = b.Color, Color = HabitLook.Brush(b.Color), Soft = HabitLook.Soft(b.Color), AutoCloseSeconds = 7 });
        }

        public void SetFocusLength(int minutes) { S.FocusMinutes = minutes; ScheduleSave(); }
        public void SetBreakLength(int minutes) { S.BreakMinutes = minutes; ScheduleSave(); }

        // ---------- focus (Pomodoro) ----------

        public void StartFocus(long taskId)
        {
            State.Pomo.Start(FocusMode.Focus, State.Tasks.Find(taskId) != null ? taskId : 0, S.FocusMinutes, Now);
            Sfx.Play(Sfx.Confirm);
            FocusChanged();
        }

        // From a task's menu: start a focus block on it and show the Focus page.
        public void FocusOn(long taskId)
        {
            if (!State.Pomo.Active) StartFocus(taskId);
            OpenDashboard();
            Dashboard.Navigate("focus");
        }

        public void PauseFocus()
        {
            var c = State.Pomo.Clock;
            if (c.Phase == TimerPhase.Running) c.Pause(Now);
            else if (c.Phase == TimerPhase.Paused) c.Resume(Now);
            FocusChanged();
        }

        // Stops a focus block early (logging the minutes done) or skips the break.
        public void StopFocus()
        {
            if (State.Pomo.Mode == FocusMode.Focus) { if (FocusRules.Finish(State, Now) != null) PlayGame(true); }
            else State.Pomo.Stop();
            FocusChanged();
        }

        void FocusChanged()
        {
            ScheduleSave();
            RescheduleFocus();
            RefreshDot();
            if (Dashboard != null) Dashboard.OnFocusChanged();
        }

        void RescheduleFocus()
        {
            focusTick.Stop();
            var c = State.Pomo.Clock;
            if (!State.Pomo.Active || c.Phase != TimerPhase.Running) return;
            long next = c.RemainingMs(Now) % 1000;
            if (next == 0) next = 1000;
            focusTick.Interval = TimeSpan.FromMilliseconds(next + 8);
            focusTick.Start();
        }

        internal void OnFocusTick()
        {
            focusTick.Stop();
            var was = FocusRules.Advance(State, Now, S.BreakMinutes);
            if (was == FocusMode.Idle)
            {
                RefreshDot();
                if (Dashboard != null) Dashboard.OnFocusTick();
                RescheduleFocus();
                return;
            }
            string title, body;
            if (was == FocusMode.Focus)
            {
                PlayGame(true);
                var f = State.Focus[State.Focus.Count - 1];
                title = "Focus done!";
                body = f.Minutes + " minutes" + (f.TaskText.Length > 0 ? " on " + f.TaskText : "") + "." + (State.Pomo.Active ? " Take " + S.BreakMinutes + "." : "");
            }
            else { title = "Break's over"; body = "Ready for another focus block?"; }
            if (S.Sound && !TestMode) alarm.PlayOnce();
            bool shown = Dashboard != null && Dashboard.IsVisible && Dashboard.WindowState != WindowState.Minimized;
            if (shown) Dashboard.Announce(was == FocusMode.Focus ? "bolt" : "coin", title.ToUpperInvariant(), body);
            else if (!TestMode && toaster != null)
                toaster.Show(new CardSpec { Title = title, Body = body, Icon = "bulb", ColorIndex = 5, Color = HabitLook.Brush(5), Soft = HabitLook.Soft(5), AutoCloseSeconds = 8 });
            FocusChanged();
        }

        // ---------- journal and weekly review ----------

        public void SetJournal(DateTime day, int mood, string line)
        {
            if (Journal.Set(State, day, mood, line)) ScheduleSave();
        }

        public void MarkReviewSeen(DateTime weekStart)
        {
            if (State.ReviewSeen == weekStart) return;
            State.ReviewSeen = weekStart;
            ScheduleSave();
        }

        // ---------- backups, export, import ----------

        public string DataFolder { get { return Path.GetDirectoryName(storage.Path); } }

        public string BackupNow()
        {
            SaveNow();
            return Backups.Daily(DataFolder, StateSerializer.Write(State), Today, true);
        }

        public void ExportJson(string path)
        {
            File.WriteAllText(path, Transfer.ToJson(State, Now), new System.Text.UTF8Encoding(false));
        }

        // Writes name-tasks.csv and name-habits.csv (with a BOM, so Excel reads accents right).
        public string[] ExportCsv(string path)
        {
            string stem = Path.Combine(Path.GetDirectoryName(path), Path.GetFileNameWithoutExtension(path));
            var files = new[] { stem + "-tasks.csv", stem + "-habits.csv" };
            File.WriteAllText(files[0], Transfer.TasksCsv(State), new System.Text.UTF8Encoding(true));
            File.WriteAllText(files[1], Transfer.HabitsCsv(State), new System.Text.UTF8Encoding(true));
            return files;
        }

        // Reads a JSON export or a save/backup file without touching anything. Null if unreadable.
        public AppState ReadImport(string path)
        {
            string text = File.ReadAllText(path);
            var temp = new AppState();
            bool ok = path.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? Transfer.FromJson(text, temp, Now) : StateSerializer.Read(text, temp, Now);
            return ok ? temp : null;
        }

        // Replaces tasks, habits, notes, XP, focus and journal with an import; settings stay.
        // A copy of what was there goes to the backups folder first.
        public string ApplyImport(AppState from)
        {
            SaveNow();
            string backup = Backups.Tagged(DataFolder, StateSerializer.Write(State), "before-import", DateTime.Now);
            StopTimer();
            State.Pomo.Stop();
            importing = true;
            try
            {
                var g = State.Game;
                g.Load(from.Game.Ledger);
                g.StartDay = from.Game.StartDay;
                g.Daily.Clear(); g.Weekly.Clear(); g.Badges.Clear();
                foreach (var kv in from.Game.Daily) g.Daily[kv.Key] = kv.Value;
                foreach (var kv in from.Game.Weekly) g.Weekly[kv.Key] = kv.Value;
                foreach (var kv in from.Game.Badges) g.Badges[kv.Key] = kv.Value;
                State.Focus.Clear(); State.Focus.AddRange(from.Focus);
                State.Journal.Clear(); foreach (var kv in from.Journal) State.Journal[kv.Key] = kv.Value;
                State.ReviewSeen = from.ReviewSeen;
                State.Tasks.Load(from.Tasks.Snapshot());
                State.Notes.Load(from.Notes.Snapshot());
                State.Habits.Load(from.Habits.Snapshot(), from.Habits.Freezes);
            }
            finally { importing = false; }
            PlayGame(false);
            FocusChanged();
            SaveNow();
            if (Dashboard != null) Dashboard.ReloadPages();
            return backup;
        }

        // Adds the tasks or habits in a CSV. Returns what happened, or null if it isn't usable.
        public string ImportCsv(string path)
        {
            string text = File.ReadAllText(path);
            SaveNow();
            Backups.Tagged(DataFolder, StateSerializer.Write(State), "before-import", DateTime.Now);
            return Transfer.ImportCsv(text, State, Today);
        }

        // ---------- quick capture ----------

        public void ShowCapture()
        {
            if (capture == null)
            {
                System.Windows.Media.RenderOptions.ProcessRenderMode = RenderMode.Default;
                capture = new CaptureWindow(this);
            }
            capture.Popup();
        }

        internal CaptureWindow Capture { get { return capture; } }

        // "n: text" saves a note, "h: name" checks in a habit, anything else is a task (with the
        // usual #tag !prio @date). Returns what happened; "!" in front means it didn't work.
        public string CaptureText(string raw)
        {
            string text = (raw ?? "").Trim();
            if (text.Length == 0) return null;
            string head = text.Length >= 2 ? text.Substring(0, 2).ToLowerInvariant() : "";
            if (head == "n:")
            {
                string body = text.Substring(2).Trim();
                if (body.Length == 0) return "!Write the note after n:";
                State.Notes.Add(body, Now);
                return "Saved to Notes.";
            }
            if (head == "h:")
            {
                string name = text.Substring(2).Trim();
                if (name.Length == 0) return "!Type a habit after h:";
                var active = State.Habits.Active();
                var h = active.Find(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase))
                     ?? active.Find(x => x.Name.StartsWith(name, StringComparison.OrdinalIgnoreCase))
                     ?? active.Find(x => x.Name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0);
                if (h == null) return "!No habit called \u201C" + name + "\u201D.";
                if (h.Checks.Contains(Today)) return "!" + h.Name + " is already done today.";
                ToggleHabit(h.Id, Today, null);
                int streak = HabitMath.Current(h, Today);
                return "Checked in " + h.Name + (streak > 1 ? ". Streak " + streak + "!" : ".");
            }
            return AddTask(text) != null ? "Added to Tasks." : null;
        }

        public void SetAutoCollapse(bool on)
        {
            S.AutoCollapse = on;
            ScheduleSave();
        }

        public void TestSound()
        {
            alarm.PlayOnce();
        }

        public bool StartsWithWindows
        {
            get
            {
                if (TestMode) return fakeStartup;
                try
                {
                    using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
                    {
                        var value = key == null ? null : key.GetValue("Dailybolt") as string;
                        return value != null && value.IndexOf(ExePath, StringComparison.OrdinalIgnoreCase) >= 0;
                    }
                }
                catch (Exception ex)
                {
                    App.Log(ex);
                    return false;
                }
            }
            set
            {
                if (TestMode)
                {
                    fakeStartup = value;
                    return;
                }
                try
                {
                    using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
                    {
                        if (value) key.SetValue("Dailybolt", "\"" + ExePath + "\"");
                        else key.DeleteValue("Dailybolt", false);
                    }
                }
                catch (Exception ex)
                {
                    App.Log(ex);
                }
            }
        }

        static string ExePath { get { return Assembly.GetExecutingAssembly().Location; } }

        // Before the rename the startup entry was "BoldList" and pointed at BoldList.exe, which
        // no longer exists; carry the user's choice over to Dailybolt.
        void MigrateStartupEntry()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (key == null || key.GetValue("BoldList") == null) return;
                    key.DeleteValue("BoldList", false);
                    key.SetValue("Dailybolt", "\"" + ExePath + "\"");
                }
            }
            catch (Exception ex)
            {
                App.Log(ex);
            }
        }

        // ---------- lifetime ----------

        public void RequestSave()
        {
            ScheduleSave();
        }

        void ScheduleSave()
        {
            saveTimer.Stop();
            saveTimer.Start();
        }

        public void SaveNow()
        {
            saveTimer.Stop();
            try
            {
                storage.Save(State);
            }
            catch (Exception ex)
            {
                App.Log(ex);
            }
        }

        public void Quit()
        {
            App.ShuttingDown = true;
            Application.Current.Shutdown();
        }

        public void Shutdown()
        {
            dayTimer.Stop();
            reminderTimer.Stop();
            if (Dashboard != null) Dashboard.SaveBoundsNow();
            SaveNow();
            alarm.Stop();
            tick.Stop();
            focusTick.Stop();
            topmostTimer.Stop();
            if (hotkeyRegistered) Native.UnregisterHotKey(Dot.Handle, HotkeyId);
            if (captureHotkeyRegistered) Native.UnregisterHotKey(Dot.Handle, CaptureHotkeyId);
            if (appHotkeyRegistered) Native.UnregisterHotKey(Dot.Handle, AppHotkeyId);
        }
    }
}
