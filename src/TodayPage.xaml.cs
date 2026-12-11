using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Dailybolt.Core;

namespace Dailybolt
{
    // The screen that pulls you back every day: greeting, one nudge, today's habits and
    // tasks (the dot's own list, live), this week's real progress and the day's quests.
    public partial class TodayPage : UserControl
    {
        readonly Controller ctl;
        readonly TaskRowList rows;
        readonly Dictionary<long, HabitRow> habitRows = new Dictionary<long, HabitRow>();

        internal TodayPage(Controller controller)
        {
            ThemeManager.Attach(Resources); // created before it joins the window's tree
            InitializeComponent();
            ctl = controller;
            rows = new TaskRowList(TaskHost, () =>
            {
                var row = ctl.MakeTaskRow(ctl.OpenTimerFor);
                row.Clicked += r => OpenInTasks(r.Id, TaskView.All);
                return row;
            });
            rows.LingerEnded += Refresh;
            LaterLink.MouseLeftButtonUp += delegate { OpenInTasks(0, TaskView.Upcoming); };
            QuestScroll.ScrollChanged += delegate { UpdateMore(); };
            MoreCue.MouseLeftButtonUp += delegate { QuestScroll.PageDown(); };
            IsVisibleChanged += delegate { if (IsVisible && Stale) Refresh(); }; // catches up on edits made elsewhere

            AddInput.TextChanged += delegate
            {
                AddPlaceholder.Visibility = AddInput.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden;
            };
            AddInput.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key != Key.Enter) return;
                e.Handled = true;
                if (ctl.AddTask(AddInput.Text) != null) AddInput.Text = "";
            };
            FirstHabitBtn.Click += delegate
            {
                ctl.Dashboard.Navigate("streaks");
                ctl.Dashboard.Streaks.OpenEditor(null);
            };
            BuildTodayExtras();
            Refresh();
        }

        public int TaskRowCount { get { return rows.Count; } }
        public string NudgeLine { get { return said; } }
        public string WeekTotalText { get { return WeekTotal.Text; } }

        internal TaskRow RowFor(long id) { return rows.RowFor(id); }
        internal HabitRow HabitRowFor(long id) { HabitRow r; return habitRows.TryGetValue(id, out r) ? r : null; }
        public int HabitRowCount { get { return habitRows.Count; } }

        public string LaterText { get { return LaterLink.Visibility == Visibility.Visible ? LaterLink.Text : ""; } }

        void OpenInTasks(long id, TaskView view)
        {
            ctl.Dashboard.Navigate("tasks");
            ctl.Dashboard.Tasks.SetView(view);
            if (id != 0) ctl.Dashboard.Tasks.Select(id);
        }

        public void FocusAdd()
        {
            AddInput.Focus();
        }

        // For the self-test: types into the add box and presses Enter, like a person would.
        internal void TypeAndEnter(string text)
        {
            AddInput.Text = text;
            var enter = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(AddInput), 0, Key.Enter) { RoutedEvent = Keyboard.KeyDownEvent };
            AddInput.RaiseEvent(enter);
        }

        internal bool Stale; // tasks changed while this page was hidden

        internal void Refresh()
        {
            Stale = false;
            var now = DateTime.Now;
            Greeting.Text = Days.Greeting(now).ToUpperInvariant();
            DateLine.Text = Days.Key(now).ToString("dddd, d MMMM", CultureInfo.CurrentCulture).ToUpperInvariant();

            // Today's list: what's due today or overdue, plus anything without a date.
            var today = Days.Key(now);
            var items = ctl.State.Tasks.Snapshot();
            rows.Sync(items, IsVisible, t => !t.HasDue || t.Due <= today);
            int remaining = 0, later = 0, overdue = 0;
            foreach (var t in items)
            {
                if (t.Done) continue;
                if (t.HasDue && t.Due > today) { later++; continue; }
                remaining++;
                if (TaskQuery.DueState(t, today) == -1) overdue++;
            }
            var week = Days.CompletedPerDay(items, DateTime.UtcNow, TimeZoneInfo.Local, 7);

            TaskCount.Text = remaining == 0 ? "All clear" : remaining + " to go";
            NoTasks.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            LaterLink.Text = later == 1 ? "+ 1 task scheduled later  ›" : "+ " + later + " tasks scheduled later  ›";
            LaterLink.Visibility = later > 0 ? Visibility.Visible : Visibility.Collapsed;
            int habitsLeft, atRisk;
            stops.Clear();
            ShowHabits(today, out habitsLeft, out atRisk);
            var todayUtcKey = Days.Key(now);
            foreach (var t in items)
            {
                if (t.Done)
                {
                    if (t.CompletedUtc != default(DateTime) && Days.Key(t.CompletedUtc.ToLocalTime()) == todayUtcKey) stops.Add(new Stop(t.Text, true, false));
                }
                else if (!t.HasDue || t.Due <= today) stops.Add(new Stop(t.Text, false, TaskQuery.DueState(t, today) == -1));
            }
            ShowLine();
            ShowNotices();
            reviewing = SundayReview(today);
            Say(Talk(reviewing ?? Stacking.Nudge(ctl.State, today) ?? Days.HabitNudge(habitsLeft, atRisk) ?? Days.OverdueNudge(overdue) ?? Days.Nudge(remaining, week[6])));
            VoltCard.Cursor = reviewing != null ? System.Windows.Input.Cursors.Hand : null;
            VoltCard.ToolTip = reviewing != null ? "Open the weekly review on Stats" : null;
            ShowWeek(week, Days.Key(now));
        }

        // Habits that matter today (due, or done today), in the user's order.
        void ShowHabits(DateTime today, out int left, out int atRisk)
        {
            left = 0;
            atRisk = 0;
            var active = ctl.State.Habits.Active();
            var shown = active.FindAll(h => h.IsDue(today) || h.CountsInWeeks || h.Checks.Contains(today));
            var keep = new HashSet<long>();
            foreach (var h in shown) keep.Add(h.Id);
            foreach (var id in new List<long>(habitRows.Keys))
            {
                if (keep.Contains(id)) continue;
                HabitHost.Children.Remove(habitRows[id]);
                habitRows.Remove(id);
            }
            int done = 0;
            for (int i = 0; i < shown.Count; i++)
            {
                var h = shown[i];
                HabitRow row;
                if (!habitRows.TryGetValue(h.Id, out row))
                {
                    row = new HabitRow();
                    row.CheckRequested += r => ctl.ToggleHabit(r.Id, ctl.Today, r.CheckButton);
                    row.Selected += r => { ctl.Dashboard.Navigate("streaks"); ctl.Dashboard.Streaks.Select(r.Id); };
                    habitRows[h.Id] = row;
                }
                if (HabitHost.Children.IndexOf(row) != i)
                {
                    HabitHost.Children.Remove(row);
                    HabitHost.Children.Insert(i, row);
                }
                row.Bind(h, today);
                stops.Add(new Stop(h.Name, !HabitMath.NeedsToday(h, today), false));
                if (HabitMath.NeedsToday(h, today))
                {
                    left++;
                    if (!h.CountsInWeeks) atRisk = Math.Max(atRisk, HabitMath.Current(h, today));
                }
                else done++;
            }
            HabitCount.Text = shown.Count == 0 ? "None today" : done + " of " + shown.Count + " today";
            NoHabits.Visibility = active.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            HabitsAllDone.Text = shown.Count == 0 ? "No habits due today. Enjoy the day off." : "Every habit done for today. Your streaks are safe.";
            HabitsAllDone.Visibility = active.Count > 0 && left == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        void ShowNotices()
        {
            NoticeHost.Children.Clear();
            foreach (var text in ctl.Notices)
            {
                string notice = text;
                var g = new Grid { Margin = new Thickness(14, 10, 8, 10) };
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition());
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var ico = new PixelGlyph { Glyph = "snow", FontSize = 16, VerticalAlignment = VerticalAlignment.Center };
                ico.SetResourceReference(PixelGlyph.ForegroundProperty, "B.Freeze");
                g.Children.Add(ico);
                var t = new TextBlock { Text = notice, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(12, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(t, 1);
                g.Children.Add(t);
                var x = new Button { Style = ThemeManager.Style("IconButton"), Content = "\uE8BB", Width = 26, Height = 26, FontSize = 10, ToolTip = "Dismiss" };
                x.Click += delegate { ctl.DismissNotice(notice); Refresh(); };
                Grid.SetColumn(x, 2);
                g.Children.Add(x);
                NoticeHost.Children.Add(new PixelFrame { Steps = 1, Outline = (Brush)ThemeManager.Shared["Ice3"], Fill = new SolidColorBrush(Color.FromArgb(0x40, 0x3E, 0xB0, 0xF0)), Margin = new Thickness(0, 0, 0, 9), Child = g });
            }
        }

        struct Stop
        {
            public readonly string Name;
            public readonly bool Done, Late;
            public Stop(string name, bool done, bool late) { Name = name; Done = done; Late = late; }
        }

        readonly List<Stop> stops = new List<Stop>();
        string lineShape;

        // The scene's path: finished stops first (distance travelled), then what's left.
        void ShowLine()
        {
            var ordered = stops.FindAll(x => x.Done);
            ordered.AddRange(stops.FindAll(x => !x.Done));
            stops.Clear();
            stops.AddRange(ordered);
            int done = 0;
            foreach (var st in stops) if (st.Done) done++;
            LineText.Text = stops.Count == 0 ? "NOTHING PLANNED" : done + " / " + stops.Count + " CLEARED";

            var sb = new System.Text.StringBuilder();
            foreach (var st in stops) sb.Append(st.Done ? '1' : '0').Append(st.Late ? '!' : '-').Append(st.Name).Append('\n');
            string shape = sb.ToString();
            if (shape == lineShape) return;
            lineShape = shape;
            var list = new List<SceneStop>();
            foreach (var st in stops) list.Add(new SceneStop(Short(st.Name), st.Done, st.Late));
            Scene.SetStops(list);
            PlaceLabels();
        }

        // A stop's sign: the first word, in capitals, at most nine letters.
        static string Short(string name)
        {
            var w = (name ?? "").Trim().Split(' ')[0].ToUpperInvariant();
            return w.Length > 9 ? w.Substring(0, 8) + "." : w;
        }

        void PlaceLabels()
        {
            Labels.Children.Clear();
            int n = Scene.VisibleStops;
            double w = Scene.ActualWidth;
            if (w <= 0) return;
            double last = double.MinValue;
            for (int i = 0; i < n; i++)
            {
                var st = stops[i];
                var t = new TextBlock
                {
                    Text = Short(st.Name), FontFamily = (FontFamily)ThemeManager.Shared["Display"], FontSize = 20, FontWeight = FontWeights.Normal,
                    Foreground = (Brush)ThemeManager.Shared[st.Done ? "Gold5" : st.Late ? "Ruby4" : "White0"],
                    Effect = (System.Windows.Media.Effects.Effect)ThemeManager.Shared["Hard"],
                };
                t.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                double x = Math.Round(Scene.StopShare(i, n) * w - t.DesiredSize.Width / 2);
                if (x < last + 6) continue; // too crowded: the flag still shows, the sign doesn't
                last = x + t.DesiredSize.Width;
                Canvas.SetLeft(t, x);
                Canvas.SetTop(t, 2);
                Labels.Children.Add(t);
            }
        }

        // How many quests sit below the visible edge of the log.
        void UpdateMore()
        {
            int hidden = 0;
            double bottom = QuestScroll.ViewportHeight;
            foreach (UIElement c in TaskHost.Children)
            {
                var fe = c as FrameworkElement;
                if (fe == null || fe.Visibility != Visibility.Visible || !fe.IsArrangeValid) continue;
                if (fe.TranslatePoint(new Point(0, fe.ActualHeight / 2), QuestScroll).Y > bottom) hidden++;
            }
            MoreCue.Visibility = hidden > 0 ? Visibility.Visible : Visibility.Collapsed;
            MoreText.Text = hidden + " MORE";
        }

        public string MoreCueText { get { return MoreCue.Visibility == Visibility.Visible ? MoreText.Text : ""; } }

        // Seven-day count, shown under the quest log.
        void ShowWeek(int[] counts, DateTime today)
        {
            int sum = 0;
            foreach (var c in counts) sum += c;
            WeekTotal.Text = sum + (sum == 1 ? " task done" : " tasks done") + " this week";
        }

        // Landing on Today: the player says the line again.
        public void PlayIntro()
        {
            string line = said;
            said = null;
            if (line != null) Say(line);
            UpdateLive();
        }

        // ---------- the scene, the dialogue, the rewards ----------

        string said;
        int typed;
        System.Windows.Threading.DispatcherTimer typer;

        string reviewing;

        // On Sundays, until it's been opened, Volt points at the week in review.
        string SundayReview(DateTime today)
        {
            if (today.DayOfWeek != DayOfWeek.Sunday || ctl.State.ReviewSeen == HabitMath.WeekStart(today)) return null;
            var r = Review.For(ctl.State, HabitMath.WeekStart(today), today, TimeZoneInfo.Local);
            return "Sunday review: " + r.Week.Tasks + (r.Week.Tasks == 1 ? " task, " : " tasks, ") + r.Week.Checks + (r.Week.Checks == 1 ? " check-in" : " check-ins")
                 + " and " + Review.Minutes(r.Week.Focus) + " of focus this week. Click here to see how it went.";
        }

        public bool ShowsReview { get { return reviewing != null; } }

        // Volt's voice: plain facts, a little game flavour.
        static string Talk(string nudge)
        {
            return nudge;
        }

        // Types the line out one letter at a time (instantly when Windows animations are off).
        void Say(string text)
        {
            if (text == said) return;
            said = text;
            if (!SystemParameters.ClientAreaAnimation || !IsVisible) { NudgeText.Text = text; return; }
            typed = 0;
            NudgeText.Text = "";
            if (typer == null)
            {
                typer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(28) };
                typer.Tick += delegate
                {
                    typed++;
                    if (typed >= said.Length) { NudgeText.Text = said; typer.Stop(); return; }
                    NudgeText.Text = said.Substring(0, typed);
                };
            }
            typer.Start();
        }

        string shownFace = "bust";

        void BuildTodayExtras()
        {
            Sprites.Set(Portrait, "bust", 4);
            TextShade.Add(NudgeText);
            Scene.Ticked += delegate
            {
                int t = Scene.Tick;
                string face = t % 30 > 27 ? "bustBlink" : "bust";
                if (face != shownFace) { shownFace = face; Sprites.Set(Portrait, face, 4); }
                var more = t % 8 < 4 ? Visibility.Visible : Visibility.Hidden;
                if (More.Visibility != more) More.Visibility = more;
            };
            Scene.SizeChanged += delegate { PlaceLabels(); };
            NewQuestBtn.Click += delegate { FocusAdd(); };
            VoltCard.MouseLeftButtonUp += delegate { if (reviewing != null) ctl.Dashboard.Navigate("stats"); };
            GearBtn.Click += delegate { ctl.Dashboard.Navigate("settings"); };
            GearBtn.MouseEnter += delegate
            {
                if (!SystemParameters.ClientAreaAnimation) return;
                var a = new System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(500) };
                for (int i = 0; i <= 4; i++) a.KeyFrames.Add(new System.Windows.Media.Animation.DiscreteDoubleKeyFrame(i * 90 % 360, TimeSpan.FromMilliseconds(i * 125)));
                GearTurn.BeginAnimation(RotateTransform.AngleProperty, a);
            };
            IsVisibleChanged += delegate { UpdateLive(); };
            Scene.Mode = ctl.State.Settings.Sky;

            // The key under the party: what each day tile means.
            string[,] key = { { "Leaf3", "Leaf5", "Leaf2", "Done" }, { "Ice3", "Ice5", "Ice2", "Freeze" }, { "Ruby2", "Ruby3", "Ruby1", "Missed" }, { "", "", "", "Rest" } };
            for (int i = 0; i < key.GetLength(0); i++)
            {
                var tile = new PixelFrame { Width = 12, Height = 12, Steps = 0, Outline = (Brush)ThemeManager.Shared["Black"], VerticalAlignment = VerticalAlignment.Center };
                if (key[i, 0] != "") { tile.Fill = (Brush)ThemeManager.Shared[key[i, 0]]; }
                else tile.SetResourceReference(PixelFrame.FillProperty, "B.Deep");
                KeyRow.Children.Add(tile);
                KeyRow.Children.Add(new TextBlock { Text = key[i, 3], FontSize = 13, FontWeight = FontWeights.Normal, Foreground = (Brush)ThemeManager.Shared["White1"], Margin = new Thickness(5, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center });
            }
            var today = new PixelFrame { Width = 12, Height = 12, Steps = 0, Outline = (Brush)ThemeManager.Shared["Gold4"], VerticalAlignment = VerticalAlignment.Center };
            today.SetResourceReference(PixelFrame.FillProperty, "B.Deep");
            KeyRow.Children.Add(today);
            KeyRow.Children.Add(new TextBlock { Text = "Today", FontSize = 13, FontWeight = FontWeights.Normal, Foreground = (Brush)ThemeManager.Shared["White1"], Margin = new Thickness(5, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
        }

        // The scene plays only while you can see it: Today on screen, the window in front.
        internal void UpdateLive()
        {
            var w = Window.GetWindow(this);
            Scene.Playing = IsVisible && w != null && w.IsActive && w.WindowState != WindowState.Minimized;
        }

        internal void Wake() { Scene.Wake(); }
        internal void Cheer() { Scene.Cheer(); }
        internal void SetSky(int mode) { Scene.Mode = mode; }
        internal FrameworkElement ClearedPill { get { return ClearedBox; } }
        public bool ScenePlaying { get { return Scene.IsPlaying; } }
        public int SceneStops { get { return Scene.VisibleStops; } }
        public string ClearedText { get { return LineText.Text; } }

        // The coin lands: the counter's frame flashes gold.
        internal void FlashCleared()
        {
            ClearedBox.BorderBrush = (Brush)ThemeManager.Shared["Gold4"];
            var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(260) };
            t.Tick += delegate { t.Stop(); ClearedBox.BorderBrush = (Brush)ThemeManager.Shared["White0"]; };
            t.Start();
        }
    }
}
