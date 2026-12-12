using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Dailybolt.Core;

namespace Dailybolt
{
    public partial class PanelWindow : Window
    {
        // Sizes in DIPs. The window keeps a transparent Inset around the card for its shadow.
        public const double WindowWidth = 340, Inset = 20, MaxWindowHeight = 600, MinCardHeight = 260;


        static readonly int[] PresetMinutes = { 5, 10, 15, 30, 60, 120 };

        readonly Controller ctl;
        IntPtr hwnd;
        readonly TaskRowList taskRows;
        readonly DispatcherTimer hideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        readonly RectangleGeometry clip = new RectangleGeometry { RadiusX = 0, RadiusY = 0 };

        Stepper hours, minutes, seconds;

        enum Phase { Hidden, Opening, Open, Closing }

        Phase phase = Phase.Hidden;
        bool open, adding, timerBarShown, alarmBarShown;
        double originX, originY, scale = 1;
        FrameworkElement sheet;
        long sheetTaskId;

        double scrollTarget;
        bool scrolling;

        internal PanelWindow(Controller controller)
        {
            ThemeManager.Attach(Resources);
            InitializeComponent();
            ctl = controller;
            taskRows = new TaskRowList(ListHost, NewRow);
            taskRows.LingerEnded += SyncTasks;

            SourceInitialized += delegate
            {
                hwnd = new WindowInteropHelper(this).Handle;
                Native.AddExStyle(hwnd, Native.WS_EX_TOOLWINDOW);
            };
            hideTimer.Tick += delegate
            {
                hideTimer.Stop();
                if (!open) Hide();
            };
            Body.SizeChanged += delegate(object s, SizeChangedEventArgs e) { clip.Rect = new Rect(e.NewSize); };
            BuildTimerSheet();

            WireMain();

            PreviewKeyDown += OnKey;
            ListScroll.PreviewMouseWheel += OnWheel;
            ThemeManager.Changed += delegate
            {
                foreach (var row in taskRows.Rows) row.RefreshStrike();
            };

            SyncTasks();
            RefreshTimer();
        }

        public IntPtr Handle { get { return hwnd; } }
        public bool IsOpen { get { return open; } }
        public bool IsSettled { get { return phase == Phase.Open && Card.Opacity > 0.999 && Card.Clip == null; } }
        public bool TimerBarShown { get { return timerBarShown; } }
        public bool AlarmBarShown { get { return alarmBarShown; } }
        public string SheetName { get { return sheet == null ? null : sheet.Name; } }
        public int RowCount { get { return taskRows.Count; } }
        public string SubtitleText { get { return Subtitle.Text; } }
        public Color CardColor { get { return ((SolidColorBrush)CardBg.Fill).Color; } }

        public void InitHandle()
        {
            new WindowInteropHelper(this).EnsureHandle();
        }

        // ---------- open / close ----------

        // The card blooms out of the dot as an iris: a circular clip centred on the dot grows to
        // cover the card. Clipping never re-rasterises text at a new scale, so every frame is
        // cheap and there's nothing to prepare before the first one. Interruptions reverse.
        internal void OpenAt(PanelPlacement p, double dpiScale, bool activate)
        {
            open = true;
            hideTimer.Stop();
            if (!IsVisible || phase == Phase.Hidden)
            {
                scale = dpiScale;
                Left = p.Window.X / scale;
                Top = p.Window.Y / scale;
                Width = p.Window.W / scale;
                Height = p.Window.H / scale;
                originX = p.OriginX / scale - Inset;
                originY = p.OriginY / scale - Inset;
                Card.VerticalAlignment = p.OpensUp ? VerticalAlignment.Bottom : VerticalAlignment.Top;
                Card.MaxHeight = Height - 2 * Inset;
                Anim.Set(Card, OpacityProperty, 0);
                Anim.Set(iris, EllipseGeometry.RadiusXProperty, IrisStart);
                Anim.Set(iris, EllipseGeometry.RadiusYProperty, IrisStart);
                Card.Clip = iris;
                if (!IsVisible) Show();
            }
            if (activate) Activate();
            RefreshTimer();
            if (phase == Phase.Open || phase == Phase.Opening) return;

            phase = Phase.Opening;
            Card.Clip = iris;
            double r = AimIris();
            Anim.To(iris, EllipseGeometry.RadiusXProperty, r, 380, Anim.Out);
            Anim.To(iris, EllipseGeometry.RadiusYProperty, r, 380, Anim.Out, 0, delegate
            {
                if (phase != Phase.Opening) return;
                phase = Phase.Open;
                Card.Clip = null; // nothing to clip once fully open
            });
            Anim.To(Card, OpacityProperty, 1, 140, Anim.Out);
        }

        internal void Fold()
        {
            open = false;
            MiniMenu.Close();
            CommitEdits();
            if (phase == Phase.Hidden || phase == Phase.Closing) return;
            double r = AimIris();
            if (phase == Phase.Open)
            {
                Anim.Set(iris, EllipseGeometry.RadiusXProperty, r);
                Anim.Set(iris, EllipseGeometry.RadiusYProperty, r);
                Card.Clip = iris;
            }
            phase = Phase.Closing;
            Anim.To(iris, EllipseGeometry.RadiusXProperty, IrisStart, 230, Anim.In);
            Anim.To(iris, EllipseGeometry.RadiusYProperty, IrisStart, 230, Anim.In, 0, delegate
            {
                if (phase != Phase.Closing) return;
                phase = Phase.Hidden;
                hideTimer.Start();
            });
            Anim.To(Card, OpacityProperty, 0, 160, Anim.In, 70, null);
        }

        const double IrisStart = 14;
        readonly EllipseGeometry iris = new EllipseGeometry();

        // Centres the iris on the dot (in card coordinates) and returns the radius that
        // covers the whole card including its shadow.
        double AimIris()
        {
            Root.UpdateLayout();
            double cardTop = Card.VerticalAlignment == VerticalAlignment.Bottom ? Host.ActualHeight - Card.ActualHeight : 0;
            double cx = originX, cy = originY - cardTop;
            iris.Center = new Point(cx, cy);
            double w = Card.ActualWidth, h = Card.ActualHeight, far = 0;
            foreach (var x in new[] { -16.0, w + 16 })
                foreach (var y in new[] { -16.0, h + 16 })
                    far = Math.Max(far, Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)));
            return far;
        }

        // Renders once off-screen so the first real open has nothing left to build, then
        // renders an empty frame before hiding so the next Show() can't flash stale pixels.
        internal void Prewarm()
        {
            Left = -30000;
            Top = -30000;
            Anim.Set(Card, OpacityProperty, 1);
            Show();
            var blank = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) };
            blank.Tick += delegate
            {
                blank.Stop();
                if (phase != Phase.Hidden) return;
                Anim.Set(Card, OpacityProperty, 0);
                hideTimer.Start();
            };
            blank.Start();
        }

        void CommitEdits()
        {
            if (sheet != null) HideSheet(false);
            if (adding)
            {
                if (TodoStore.Normalize(AddInput.Text).Length > 0) ctl.AddTask(AddInput.Text);
                EndAdd();
            }
            Keyboard.ClearFocus();
        }

        // ---------- tasks ----------

        void WireMain()
        {
            LogoBtn.Click += delegate { ctl.OpenDashboard(); };
            MenuBtn.Click += delegate
            {
                int done = ctl.State.Tasks.Completed().Count;
                MiniMenu.Show(MenuBtn,
                    new MenuEntry("\uE73E", "Completed tasks" + (done > 0 ? " (" + done + ")" : ""), OpenCompleted),
                    new MenuEntry("\uE713", "Settings", ctl.OpenSettingsPage),
                    MenuEntry.Separator,
                    new MenuEntry("\uE7E8", "Quit Dailybolt", ctl.Quit) { Danger = true });
            };
            DoneBack.Click += delegate { HideSheet(true); };
            DeleteAllDoneBtn.Click += delegate { ctl.ClearCompleted(); };
            AddBtn.Click += delegate { BeginAdd(); };
            AddCommitBtn.Click += delegate { CommitAdd(); };
            AddInput.TextChanged += delegate
            {
                AddPlaceholder.Visibility = AddInput.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden;
            };
            AddInput.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key != Key.Enter) return;
                e.Handled = true;
                if (TodoStore.Normalize(AddInput.Text).Length == 0) EndAdd();
                else CommitAdd();
            };
            AddInput.LostKeyboardFocus += delegate
            {
                if (adding && AddInput.Text.Trim().Length == 0 && IsActive) EndAdd();
            };

            PlusBtn.Click += delegate { ctl.AddTime(60000); };
            PauseBtn.Click += delegate { ctl.TogglePause(); };
            StopBtn.Click += delegate { ctl.StopTimer(); };
            AlarmDoneBtn.Click += delegate { ctl.CompleteTimerTask(); };
            AlarmSnoozeBtn.Click += delegate { ctl.AddTime(5 * 60000); };
            AlarmDismissBtn.Click += delegate { ctl.StopTimer(); };
            Dim.MouseLeftButtonDown += delegate { HideSheet(true); };
        }

        TaskRow NewRow()
        {
            return ctl.MakeTaskRow(OpenTimerSheet);
        }

        // Shows the active tasks; a just-checked one lingers a beat before leaving for Completed.
        internal void SyncTasks()
        {
            var items = ctl.State.Tasks.Snapshot();
            bool animate = open && IsVisible;
            var added = taskRows.Sync(items, animate, null);

            int total = items.Count, remaining = 0;
            foreach (var item in items) if (!item.Done) remaining++;
            int done = total - remaining;
            Subtitle.Text = total == 0 ? "Nothing on your list"
                          : remaining == 0 ? "All done. Nice work!"
                          : remaining + " to go" + (done > 0 ? " · " + done + " done" : "");
            Anim.To(ProgressScale, ScaleTransform.ScaleXProperty, total == 0 ? 0 : done / (double)total, animate ? 500 : 0, Anim.Out);
            EmptyState.Visibility = taskRows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            UpdateHint();
            RefreshBadges();
            if (sheet == DoneSheet) RefreshDone();

            if (added != null)
            {
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate { SmoothScrollTo(ListScroll.ScrollableHeight); }));
            }
        }

        // ---------- completed ----------

        public void OpenCompleted()
        {
            RefreshDone();
            DoneScroll.ScrollToTop();
            ShowSheet(DoneSheet);
        }

        public int CompletedRowCount { get { return DoneHost.Children.Count; } }

        internal TaskRow RowFor(long id)
        {
            return taskRows.RowFor(id);
        }

        void RefreshDone()
        {
            var done = ctl.State.Tasks.Completed();
            DoneHost.Children.Clear();
            foreach (var item in done) DoneHost.Children.Add(DoneRow(item));
            DoneCount.Text = done.Count == 0 ? "None yet" : done.Count + (done.Count == 1 ? " task" : " tasks") + " · newest first";
            DoneEmpty.Visibility = done.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            DeleteAllDoneBtn.IsEnabled = done.Count > 0;
        }

        FrameworkElement DoneRow(TodoItem item)
        {
            long id = item.Id;
            var row = new Grid { Margin = new Thickness(8, 1, 8, 1), Background = Brushes.Transparent };
            var hover = new Border { CornerRadius = new CornerRadius(6), Opacity = 0 };
            hover.SetResourceReference(Border.BackgroundProperty, "B.Hover");
            row.Children.Add(hover);

            var content = new Grid { Margin = new Thickness(8, 6, 4, 6) };
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            content.ColumnDefinitions.Add(new ColumnDefinition());
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(content);

            // The filled check: clicking it un-checks the task, i.e. restores it.
            var check = new Grid { Width = 20, Height = 20, Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 1, 0, 0), ToolTip = "Restore to the list" };
            var disc = new PixelFrame { Steps = 0, Outline = (Brush)ThemeManager.Shared["White0"], Fill = (Brush)ThemeManager.Shared["Leaf3"],
                                        Light = (Brush)ThemeManager.Shared["Leaf5"], Shade = (Brush)ThemeManager.Shared["Leaf2"] };
            var tick = new PixelGlyph { Glyph = "check", FontSize = 11, Foreground = (Brush)ThemeManager.Shared["White0"], HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            check.Children.Add(disc);
            check.Children.Add(tick);
            content.Children.Add(check);

            var text = new TextBlock { Text = item.Text, TextWrapping = TextWrapping.Wrap, FontSize = 13, Margin = new Thickness(10, 2, 6, 0), TextDecorations = TextDecorations.Strikethrough };
            text.SetResourceReference(TextBlock.ForegroundProperty, "B.Muted");
            text.SetResourceReference(TextBlock.FontFamilyProperty, "Task");
            if (item.Notes.Length > 0) text.ToolTip = item.Notes;
            Grid.SetColumn(text, 1);
            content.Children.Add(text);

            var restore = new Button { Style = ThemeManager.Style("IconButton"), Content = "", Width = 26, Height = 26, FontSize = 12, ToolTip = "Restore to the list", Margin = new Thickness(0, -4, 0, -4), VerticalAlignment = VerticalAlignment.Top };
            Grid.SetColumn(restore, 2);
            content.Children.Add(restore);
            var delete = new Button { Style = ThemeManager.Style("IconButton"), Content = "", Width = 26, Height = 26, FontSize = 12, ToolTip = "Delete forever", Margin = new Thickness(0, -4, 0, -4), VerticalAlignment = VerticalAlignment.Top };
            Grid.SetColumn(delete, 3);
            content.Children.Add(delete);

            var shift = new TranslateTransform();
            row.RenderTransform = shift;
            Action<double, Action> leave = (dx, then) =>
            {
                row.IsHitTestVisible = false;
                Anim.To(shift, TranslateTransform.XProperty, dx, 180, Anim.In);
                Anim.To(row, OpacityProperty, 0, 160, Anim.Out, 0, then);
            };
            Action doRestore = () => leave(-40, () => ctl.RestoreTask(id));
            check.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e) { e.Handled = true; doRestore(); };
            restore.Click += delegate { doRestore(); };
            delete.Click += delegate { leave(40, () => ctl.RemoveTask(id)); };
            row.MouseEnter += delegate { Anim.Fade(hover, 1, 120); };
            row.MouseLeave += delegate { Anim.Fade(hover, 0, 200); };
            return row;
        }

        void UpdateHint()
        {
            bool show = taskRows.Count > 0 && !adding && !ctl.State.Timer.IsActive;
            Anim.Fade(Hint, show ? 0.8 : 0, 200);
        }

        // ---------- adding ----------

        public void BeginAdd()
        {
            if (sheet != null) HideSheet(true);
            if (!adding)
            {
                adding = true;
                AddBox.Visibility = Visibility.Visible;
                Anim.FromTo(AddBox, OpacityProperty, 0, 1, 160, Anim.Out, 0);
                Anim.FromTo(AddBoxScale, ScaleTransform.ScaleXProperty, 0.85, 1, 320, Anim.SoftSpring, 0);
                Anim.To(AddBtn, OpacityProperty, 0, 100, Anim.Out);
                AddBtn.IsHitTestVisible = false;
                Anim.FromTo(PlusRotate, RotateTransform.AngleProperty, 0, 90, 220, Anim.Out, 0);
                UpdateHint();
            }
            Activate();
            AddInput.Focus();
        }

        void EndAdd()
        {
            if (!adding) return;
            adding = false;
            AddInput.Text = "";
            Anim.To(AddBox, OpacityProperty, 0, 120, Anim.Out, 0, delegate
            {
                if (!adding) AddBox.Visibility = Visibility.Collapsed;
            });
            AddBtn.IsHitTestVisible = true;
            Anim.To(AddBtn, OpacityProperty, 1, 180, Anim.Out, 60, null);
            Anim.FromTo(PlusRotate, RotateTransform.AngleProperty, 90, 0, 360, Anim.Spring, 60);
            UpdateHint();
        }

        void CommitAdd()
        {
            var item = ctl.AddTask(AddInput.Text);
            if (item == null)
            {
                // Nothing to add: a quick shake says so.
                var shake = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(300) };
                double[] xs = { 0, -6, 6, -4, 3, 0 };
                for (int i = 0; i < xs.Length; i++)
                    shake.KeyFrames.Add(new LinearDoubleKeyFrame(xs[i], TimeSpan.FromMilliseconds(i * 60)));
                AddBoxShake.BeginAnimation(TranslateTransform.XProperty, shake);
                return;
            }
            AddInput.Text = "";
            AddInput.Focus();
        }

        // ---------- timer ----------

        void BuildTimerSheet()
        {
            foreach (int m in PresetMinutes)
            {
                int minutesCopy = m;
                var b = new Button
                {
                    Style = (Style)FindResource("ChipButton"),
                    Content = m < 60 ? m + " min" : (m / 60) + " hr",
                    Margin = new Thickness(3),
                    Height = 38,
                    FontSize = 13,
                };
                b.Click += delegate
                {
                    ctl.StartTimer(sheetTaskId, minutesCopy * 60000L);
                    HideSheet(true);
                };
                Presets.Children.Add(b);
            }

            hours = new Stepper("hr", 23, 0);
            minutes = new Stepper("min", 59, 25);
            seconds = new Stepper("sec", 59, 0);
            CustomHost.Children.Add(hours);
            CustomHost.Children.Add(Colon());
            CustomHost.Children.Add(minutes);
            CustomHost.Children.Add(Colon());
            CustomHost.Children.Add(seconds);
            Action changed = delegate { StartCustomBtn.IsEnabled = CustomMs() > 0; };
            Action submit = delegate { StartCustom(); };
            foreach (var s in new[] { hours, minutes, seconds })
            {
                s.Changed += changed;
                s.Submitted += submit;
            }
            StartCustomBtn.Click += delegate { StartCustom(); };
            TimerSheetClose.Click += delegate { HideSheet(true); };
        }

        static TextBlock Colon()
        {
            var t = new TextBlock { Text = ":", FontSize = 20, FontWeight = FontWeights.Bold, Margin = new Thickness(3, 0, 3, 16), VerticalAlignment = VerticalAlignment.Center };
            t.SetResourceReference(TextBlock.ForegroundProperty, "B.Muted");
            return t;
        }

        long CustomMs()
        {
            return TimeFormat.FromParts(hours.Value, minutes.Value, seconds.Value);
        }

        void StartCustom()
        {
            long ms = CustomMs();
            if (ms <= 0) return;
            ctl.StartTimer(sheetTaskId, ms);
            HideSheet(true);
        }

        public void OpenTimerSheet(long taskId)
        {
            var item = ctl.State.Tasks.Find(taskId);
            if (item == null) return;
            sheetTaskId = taskId;
            TimerSheetTask.Text = item.Text;
            var t = ctl.State.Timer;
            ReplaceNote.Visibility = t.IsActive && t.TaskId != taskId ? Visibility.Visible : Visibility.Collapsed;
            ShowSheet(TimerSheet);
        }

        internal void RefreshTimer()
        {
            var t = ctl.State.Timer;
            var now = DateTime.UtcNow;
            bool active = t.Phase == TimerPhase.Running || t.Phase == TimerPhase.Paused;
            bool finished = t.Phase == TimerPhase.Finished;
            var task = t.IsActive ? ctl.State.Tasks.Find(t.TaskId) : null;
            string taskText = task != null ? task.Text : "";

            if (active)
            {
                bool running = t.Phase == TimerPhase.Running;
                TimerTask.Text = taskText;
                TimerClock.Text = TimeFormat.Clock(t.RemainingMs(now));
                Anim.Fade(TimerClock, running ? 1 : 0.55, 150);
                PauseBtn.Content = running ? "" : "";
                PauseBtn.ToolTip = running ? "Pause" : "Resume";
                // Glide the bar toward where it will be at the next tick: continuous motion, 1 update/sec.
                if (running && open) Anim.To(TimerFillScale, ScaleTransform.ScaleXProperty, t.FractionRemaining(now.AddMilliseconds(1000)), 1000, null);
                else Anim.To(TimerFillScale, ScaleTransform.ScaleXProperty, t.FractionRemaining(now), open ? 200 : 0, Anim.Out);
            }
            if (finished) AlarmTask.Text = taskText;

            if (active != timerBarShown)
            {
                timerBarShown = active;
                Anim.Reveal(TimerBar, active, open ? 260 : 0);
            }
            if (finished != alarmBarShown)
            {
                alarmBarShown = finished;
                Anim.Reveal(AlarmBar, finished, open ? 260 : 0);
            }
            RefreshBadges();
            UpdateHint();
        }

        void RefreshBadges()
        {
            var t = ctl.State.Timer;
            bool active = t.Phase == TimerPhase.Running || t.Phase == TimerPhase.Paused;
            string text = active ? TimeFormat.Dot(t.RemainingMs(DateTime.UtcNow)) : null;
            foreach (var row in taskRows.Rows) row.SetTimer(active && row.Id == t.TaskId, text);
        }

        // ---------- sheets ----------

        internal void PulseHintForBenchmark()
        {
            Anim.FromTo(Hint, OpacityProperty, 0, 1, 380, Anim.Out, 0);
        }

        // For the self-test: clicks the logo exactly as a mouse click would.
        internal void PressLogo()
        {
            LogoBtn.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        }

        public void CloseSheet()
        {
            HideSheet(true);
        }

        // The options moved to the dashboard's Settings page.
        public void OpenSettings()
        {
            ctl.OpenSettingsPage();
        }

        void ShowSheet(FrameworkElement s)
        {
            if (sheet == s) return;
            if (sheet != null) HideSheet(false);
            if (adding) EndAdd();
            MiniMenu.Close();
            sheet = s;
            bool fromRight = s != TimerSheet;

            s.Visibility = Visibility.Visible;
            Dim.Visibility = Visibility.Visible;
            Body.Clip = clip; // round the sheets' corners; only clip while a sheet is up
            Anim.Fade(Dim, 1, 200);
            UpdateLayout();

            // Grow the card if the sheet needs more room than the list has.
            double need = s == DoneSheet ? Math.Max(300, 130 + (DoneEmpty.IsVisible ? DoneEmpty.ActualHeight : DoneHost.DesiredSize.Height))
                        : s.ActualHeight + 64;
            need = Math.Min(need, Card.MaxHeight);
            if (need > Card.ActualHeight)
                Anim.FromTo(Card, MinHeightProperty, Card.ActualHeight, need, 260, Anim.Out, 0);

            var tt = (TranslateTransform)s.RenderTransform;
            if (fromRight) Anim.FromTo(tt, TranslateTransform.XProperty, Card.ActualWidth, 0, 320, Anim.Out, 0);
            else Anim.FromTo(tt, TranslateTransform.YProperty, s.ActualHeight + 20, 0, 380, Anim.SoftSpring, 0);
        }

        void HideSheet(bool animate)
        {
            var s = sheet;
            if (s == null) return;
            sheet = null;
            var tt = (TranslateTransform)s.RenderTransform;
            if (animate)
            {
                Anim.To(Dim, OpacityProperty, 0, 180, Anim.Out, 0, delegate { if (sheet == null) Dim.Visibility = Visibility.Collapsed; });
                Action hide = delegate
                {
                    if (sheet == s) return;
                    s.Visibility = Visibility.Collapsed;
                    if (sheet == null) Body.Clip = null;
                };
                if (s != TimerSheet) Anim.To(tt, TranslateTransform.XProperty, Card.ActualWidth, 240, Anim.In, 0, hide);
                else Anim.To(tt, TranslateTransform.YProperty, s.ActualHeight + 20, 220, Anim.In, 0, hide);
                Anim.To(Card, MinHeightProperty, 0, 300, Anim.Out);
            }
            else
            {
                Anim.Set(Dim, OpacityProperty, 0);
                Dim.Visibility = Visibility.Collapsed;
                s.Visibility = Visibility.Collapsed;
                Body.Clip = null;
                Anim.Set(Card, MinHeightProperty, 0);
            }
        }

        // ---------- input ----------

        void OnKey(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                var focused = Keyboard.FocusedElement as DependencyObject;
                if (focused is TextBox && FindRow(focused) != null) return; // the row's own editor handles it
                e.Handled = true;
                if (MiniMenu.IsOpen) MiniMenu.Close();
                else if (sheet != null) HideSheet(true);
                else if (adding) EndAdd();
                else ctl.Collapse();
            }
            else if (e.Key == Key.N && Keyboard.Modifiers == ModifierKeys.Control)
            {
                e.Handled = true;
                BeginAdd();
            }
        }

        static TaskRow FindRow(DependencyObject d)
        {
            while (d != null)
            {
                var row = d as TaskRow;
                if (row != null) return row;
                d = VisualTreeHelper.GetParent(d);
            }
            return null;
        }

        // Eased wheel scrolling instead of WPF's 48px jumps.
        void OnWheel(object sender, MouseWheelEventArgs e)
        {
            e.Handled = true;
            if (ListScroll.ScrollableHeight <= 0) return;
            if (!scrolling) scrollTarget = ListScroll.VerticalOffset;
            SmoothScrollTo(scrollTarget - e.Delta * 0.6);
        }

        void SmoothScrollTo(double y)
        {
            scrollTarget = Math.Max(0, Math.Min(ListScroll.ScrollableHeight, y));
            if (scrolling) return;
            scrolling = true;
            CompositionTarget.Rendering += OnScrollFrame;
        }

        void OnScrollFrame(object sender, EventArgs e)
        {
            double cur = ListScroll.VerticalOffset, d = scrollTarget - cur;
            if (Math.Abs(d) < 0.5 || !IsVisible)
            {
                ListScroll.ScrollToVerticalOffset(scrollTarget);
                scrolling = false;
                CompositionTarget.Rendering -= OnScrollFrame;
                return;
            }
            ListScroll.ScrollToVerticalOffset(cur + d * 0.25);
        }
    }
}
