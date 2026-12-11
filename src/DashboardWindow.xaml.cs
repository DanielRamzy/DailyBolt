using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using Dailybolt.Core;

namespace Dailybolt
{
    // The full Dailybolt app. Created the first time it's opened; closing it only hides it,
    // so the dot keeps running and reopening is instant. Pages are built on first visit.
    public partial class DashboardWindow : Window
    {
        static readonly string[] Keys = { "today", "streaks", "tasks", "notes", "focus", "stats", "trophies", "settings" };

        readonly Controller ctl;
        readonly Dictionary<string, RadioButton> navs = new Dictionary<string, RadioButton>();
        readonly Dictionary<string, FrameworkElement> pages = new Dictionary<string, FrameworkElement>();
        IntPtr hwnd;
        string current;

        internal DashboardWindow(Controller controller)
        {
            ThemeManager.Attach(Resources);
            InitializeComponent();
            ctl = controller;

            var buttons = new[] { NavToday, NavStreaks, NavTasks, NavNotes, NavFocus, NavStats, NavTrophies, NavSettings };
            for (int i = 0; i < Keys.Length; i++)
            {
                string key = Keys[i];
                navs[key] = buttons[i];
                buttons[i].Checked += delegate { ShowPage(key); };
            }

            // Ctrl+1..8 switch sections; Ctrl+N adds a task from anywhere in the app.
            var go = new RoutedCommand();
            CommandBindings.Add(new CommandBinding(go, (s, e) => Navigate(Keys[(int)e.Parameter])));
            for (int i = 0; i < Keys.Length; i++)
            {
                InputBindings.Add(new KeyBinding(go, Key.D1 + i, ModifierKeys.Control) { CommandParameter = i });
                InputBindings.Add(new KeyBinding(go, Key.NumPad1 + i, ModifierKeys.Control) { CommandParameter = i });
            }
            var add = new RoutedCommand();
            CommandBindings.Add(new CommandBinding(add, delegate
            {
                if (current == "streaks") { Streaks.OpenEditor(null); return; }
                if (current == "tasks") { Tasks.FocusAdd(); return; }
                if (current == "notes") { Notes.NewNote(); return; }
                Navigate("today");
                Today.FocusAdd();
            }));
            InputBindings.Add(new KeyBinding(add, Key.N, ModifierKeys.Control));
            var find = new RoutedCommand();
            CommandBindings.Add(new CommandBinding(find, delegate
            {
                if (current == "notes") { Notes.FocusSearch(); return; }
                Navigate("tasks");
                Tasks.FocusSearch();
            }));
            InputBindings.Add(new KeyBinding(find, Key.F, ModifierKeys.Control));

            MinBtn.Click += delegate { WindowState = WindowState.Minimized; };
            MaxBtn.Click += delegate { WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; };
            CloseBtn.Click += delegate { Close(); };
            CloseBtn.MouseEnter += delegate { CloseBtn.Foreground = Brushes.White; };
            CloseBtn.MouseLeave += delegate { CloseBtn.ClearValue(ForegroundProperty); };
            SourceInitialized += delegate { hwnd = new WindowInteropHelper(this).Handle; };
            StateChanged += delegate { FitMaximised(); };
            Activated += delegate // the date may have rolled over
            {
                if (Today != null) { Today.Refresh(); Today.UpdateLive(); }
                if (Tasks != null) Tasks.Refresh();
            };
            Deactivated += delegate { if (Today != null) Today.UpdateLive(); };
            PreviewMouseMove += delegate { if (Today != null) Today.Wake(); };
            PreviewKeyDown += delegate { if (Today != null) Today.Wake(); };
            OnLookChanged();

            ((FrameworkElement)XpFill.Parent).SizeChanged += delegate { UpdateXp(false); };
            MenuCard.SizeChanged += delegate { FitBounties(); };
            BountyBox.MouseLeftButtonUp += delegate { Navigate("trophies"); };
            ApplySavedBounds(ctl.State.Settings);
            Navigate("today");
            UpdatePlayerCard();
        }

        public TodayPage Today { get; private set; }
        public StreaksPage Streaks { get; private set; }
        public TasksPage Tasks { get; private set; }
        public NotesPage Notes { get; private set; }
        public TrophiesPage Trophies { get; private set; }
        public FocusPage FocusView { get; private set; }
        public StatsPage Stats { get; private set; }

        internal void OnFocusChanged()
        {
            if (FocusView != null) { if (FocusView.IsVisible) FocusView.Refresh(); else FocusView.Stale = true; }
            if (Stats != null) Stats.Stale = true;
        }

        internal void OnFocusTick()
        {
            if (FocusView != null && FocusView.IsVisible) FocusView.ShowClock();
        }

        // A banner from outside (focus done, break over).
        internal void Announce(string sprite, string title, string body) { Banner(sprite, title, body, false); }

        // After an import every page is rebuilt from the new data.
        internal void ReloadPages()
        {
            string keep = current ?? "today";
            foreach (var p in pages.Values) PageHost.Children.Remove(p);
            pages.Clear();
            Today = null; Streaks = null; Tasks = null; Notes = null; Trophies = null; FocusView = null; Stats = null;
            current = null;
            ShowPage(keep);
            UpdatePlayerCard();
        }
        public int BannerCount { get { return BannerHost.Children.Count; } }
        public bool BannerVisible
        {
            get
            {
                foreach (UIElement b in BannerHost.Children) if (b.Opacity > 0.9) return true;
                return false;
            }
        }
        public int ParticleCount { get { return Fx.Children.Count; } }
        public string StreakBadgeText { get { return StreakText.Text; } }
        public string FreezeBadgeText { get { return FreezeText.Text; } }
        public string CurrentPage { get { return current; } }
        public bool HasPage(string key) { return pages.ContainsKey(key); }
        public Thickness FrameMargin { get { return Frame.Margin; } }
        public IntPtr Handle { get { return hwnd; } }

        public void Navigate(string key)
        {
            navs[key].IsChecked = true; // Checked -> ShowPage
            ShowPage(key);
        }

        internal void Present()
        {
            if (!IsVisible)
            {
                Show();
                if (ctl.State.Settings.DashMax) WindowState = WindowState.Maximized;
            }
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
            if (Today != null) Today.Refresh();
        }

        // Only the page on screen keeps up live; a hidden page catches up when it's shown.
        internal void OnTasksChanged()
        {
            UpdateCounts();
            if (Today != null) { if (Today.IsVisible) Today.Refresh(); else Today.Stale = true; }
            if (Tasks != null) { if (Tasks.IsVisible) Tasks.Refresh(); else Tasks.Stale = true; }
            if (FocusView != null) { if (FocusView.IsVisible) FocusView.Refresh(); else FocusView.Stale = true; }
        }

        internal void OnHabitsChanged()
        {
            if (Today != null) Today.Refresh();
            if (Streaks != null) Streaks.Refresh();
            if (Stats != null) { if (Stats.IsVisible) Stats.Refresh(); else Stats.Stale = true; }
            UpdatePlayerCard();
        }

        // Best live day-streak across habits, the freeze gems, and the menu's counts.
        void UpdatePlayerCard()
        {
            var today = ctl.Today;
            int best = 0;
            foreach (var h in ctl.State.Habits.Active())
                if (!h.CountsInWeeks) best = Math.Max(best, HabitMath.Current(h, today));
            StreakText.Text = best.ToString(System.Globalization.CultureInfo.InvariantCulture);
            Sprites.Set(StreakFlame, best > 0 ? "flame" : "flameOut", 2);
            int freezes = ctl.State.Habits.Freezes;
            FreezeText.Text = freezes + " / " + HabitMath.MaxFreezes;
            Gems.Children.Clear();
            for (int i = 0; i < HabitMath.MaxFreezes; i++)
            {
                var g = Sprites.Img(i < freezes ? "gem" : "gemEmpty", 3);
                g.Margin = new Thickness(4, 0, 0, 0);
                Gems.Children.Add(g);
            }
            Gems.ToolTip = "Streak freezes: " + freezes + " of " + HabitMath.MaxFreezes + ". One saves a streak on a missed day.";
            UpdateXp(false);
            UpdateBounties();
            UpdateCounts();
        }

        // ---------- the game: level window, bounties, rewards ----------

        int shownXp = -1;

        // LV, rank and the bar; with `step`, the bar climbs to the new value in frames.
        void UpdateXp(bool step)
        {
            int xp = ctl.State.Game.Earned, into, need;
            int level = GameRules.LevelOf(xp, out into, out need);
            LevelText.Text = level.ToString(System.Globalization.CultureInfo.InvariantCulture);
            RankText.Text = GameRules.Rank(level).ToUpperInvariant();
            XpText.Text = into.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " / " + need.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " XP";
            XpLeft.Text = (need - into).ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " TO GO";
            PlayerCard.ToolTip = xp.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " XP earned in all";
            var host = XpFill.Parent as FrameworkElement;
            double full = host != null ? host.ActualWidth : 0;
            if (full <= 0) { XpFill.Width = 0; shownXp = xp; return; }
            double to = Math.Round(full * into / need / 3) * 3;
            double from = double.IsNaN(XpFill.Width) ? 0 : XpFill.Width;
            XpFill.BeginAnimation(WidthProperty, null);
            XpFill.Width = to;
            if (step && !Calm && to > from) Steps(XpFill, WidthProperty, from, to, 6, 360);
            shownXp = xp;
        }

        // Three quests and the weekly challenge, under the menu.
        void UpdateBounties()
        {
            var today = ctl.Today;
            var quests = GameRules.DailyQuests(ctl.State, today, TimeZoneInfo.Local);
            var week = GameRules.WeeklyQuest(ctl.State, today, TimeZoneInfo.Local);
            if (week != null) quests.Add(week);
            BountyRows.Children.Clear();
            int done = 0, daily = 0;
            foreach (var q in quests)
            {
                bool weekly = q == week;
                if (!weekly) { daily++; if (q.Done) done++; }
                BountyRows.Children.Add(BountyRow(q, weekly));
            }
            BountyCount.Text = done + " / " + daily;
            FitBounties();
        }

        internal static FrameworkElement BountyRow(Quest q, bool weekly)
        {
            var g = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var box = new Border { Width = 12, Height = 12, BorderThickness = new Thickness(3), Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            box.BorderBrush = Res(q.Done ? "Leaf3" : "White1");
            box.Background = q.Done ? Res("Leaf3") : Brushes.Transparent;
            var text = new TextBlock { Text = q.Text, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, Foreground = Res(q.Done ? "B.Muted" : "White0") };
            if (q.Done) text.TextDecorations = TextDecorations.Strikethrough;
            var count = new TextBlock { Text = q.Done ? "+" + q.Xp : q.Progress + "/" + q.Target, FontFamily = (FontFamily)ThemeManager.Shared["Display"], FontSize = 17, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Foreground = Res(q.Done ? "Leaf4" : "Gold4") };
            Grid.SetColumn(text, 1);
            Grid.SetColumn(count, 2);
            g.Children.Add(box);
            g.Children.Add(text);
            g.Children.Add(count);
            g.ToolTip = q.Text + " · " + q.Progress + " of " + q.Target + " · pays " + q.Xp + " XP";
            return g;
        }

        // The bounties only show when the menu has room for them under its entries.
        void FitBounties()
        {
            if (MenuCard.ActualHeight <= 0) return;
            BountyBox.Visibility = Visibility.Visible;
            BountyBox.Measure(new Size(Math.Max(0, MenuCard.ActualWidth - 30), double.PositiveInfinity));
            bool room = MenuCard.ActualHeight - 30 - Nav.ActualHeight >= BountyBox.DesiredSize.Height + 6;
            BountyBox.Visibility = room ? Visibility.Visible : Visibility.Hidden;
        }

        public string BountyText
        {
            get
            {
                var sb = new System.Text.StringBuilder(BountyCount.Text);
                foreach (FrameworkElement row in BountyRows.Children) sb.Append(" | ").Append(row.ToolTip);
                return sb.ToString();
            }
        }
        public bool BountiesShown { get { return BountyBox.Visibility == Visibility.Visible; } }
        public string LevelLine { get { return "LV " + LevelText.Text + " " + RankText.Text + " " + XpText.Text; } }

        // After every change to the ledger: the bar, a "+15 XP" rising off it, then banners
        // for a level-up, finished bounties and new trophies.
        internal void OnGameChanged(GameOutcome o)
        {
            int before = shownXp;
            UpdateXp(o.LevelAfter == o.LevelBefore);
            UpdateBounties();
            if (Trophies != null) { if (Trophies.IsVisible) Trophies.Refresh(); else Trophies.Stale = true; }
            if (Stats != null) { if (Stats.IsVisible) Stats.Refresh(); else Stats.Stale = true; }
            if (!IsVisible) return;
            int gained = 0;
            foreach (var e in o.Gained) gained += e.Amount;
            foreach (var q in o.QuestsDone) gained += q.Xp;
            if (o.WeeklyDone != null) gained += o.WeeklyDone.Xp;
            if (gained > 0 && before >= 0) FloatXp("+" + gained + " XP");
            foreach (var q in o.QuestsDone) Banner("coin", "BOUNTY DONE!", q.Text + ". +" + q.Xp + " XP", false);
            if (o.WeeklyDone != null) Banner("coin", "WEEKLY CHALLENGE!", o.WeeklyDone.Text + ". +" + o.WeeklyDone.Xp + " XP", true);
            foreach (var b in o.NewBadges) Banner(HabitLook.Img(b.Icon, b.Color, 42), "TROPHY!", b.Name + ": " + b.Text + ".", true);
            // Losing a bonus (say, adding a habit undoes a perfect day) can drop a level;
            // earning it back shouldn't celebrate the same level twice.
            if (topLevel < 0) topLevel = o.LevelBefore;
            bool higher = o.LevelAfter > topLevel;
            topLevel = Math.Max(topLevel, o.LevelAfter);
            if (o.LevelAfter > o.LevelBefore && higher)
            {
                LevelUps++;
                bool newRank = GameRules.RankIndex(o.LevelAfter) > GameRules.RankIndex(o.LevelBefore);
                Banner("star", "LEVEL UP! LV " + o.LevelAfter,
                       newRank ? "New rank: " + GameRules.Rank(o.LevelAfter) + "." : "Next level in " + GameRules.Cost(o.LevelAfter).ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " XP.", true);
                LevelFlash();
            }
        }

        int topLevel = -1;
        public int LevelUps { get; private set; }

        public int LastFloatCount { get; private set; }

        // "+15 XP" rises off the bar's end in frames.
        void FloatXp(string text)
        {
            LastFloatCount++;
            if (Calm) return;
            Point at;
            try { at = XpFill.TranslatePoint(new Point(XpFill.ActualWidth, 0), Fx); }
            catch (InvalidOperationException) { return; }
            var w = Word(text, 27, "Gold5");
            var rise = new TranslateTransform();
            w.RenderTransform = rise;
            // Between the level number and the rank, rising off the bar.
            Point left;
            try { left = PlayerCard.TranslatePoint(new Point(0, 0), Fx); }
            catch (InvalidOperationException) { return; }
            Place(w, left.X + 84, at.Y - 22);
            Steps(rise, TranslateTransform.YProperty, 0, -30, 6, 720);
            Steps(w, OpacityProperty, 1, 0, 3, 240, delegate { Fx.Children.Remove(w); }, 720);
        }

        // The whole level window blinks gold a few frames, with a burst off the level number.
        void LevelFlash()
        {
            var gold = Res("Gold4");
            int n = 0;
            var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
            t.Tick += delegate
            {
                n++;
                if (n % 2 == 1 && n < 6) PlayerCard.Outline = gold; else PlayerCard.ClearValue(PixelFrame.OutlineProperty);
                if (n >= 6) t.Stop();
            };
            t.Start();
            Sfx.Play(Sfx.Fanfare);
            if (!Calm) Reward(LevelText, "", null, false);
        }

        // Gold numbers in the menu: what's left today, and open tasks.
        void UpdateCounts()
        {
            var today = ctl.Today;
            int left = 0, open = 0;
            foreach (var t in ctl.State.Tasks.Snapshot())
            {
                if (t.Done) continue;
                open++;
                if (!t.HasDue || t.Due <= today) left++;
            }
            foreach (var h in ctl.State.Habits.Active()) if (HabitMath.NeedsToday(h, today)) left++;
            NavToday.Tag = left > 0 ? left.ToString(System.Globalization.CultureInfo.InvariantCulture) : null;
            NavTasks.Tag = open > 0 ? open.ToString(System.Globalization.CultureInfo.InvariantCulture) : null;
        }

        // Settings that change how the app looks right away (sky, old-TV lines).
        internal void OnLookChanged()
        {
            var st = ctl.State.Settings;
            Crt.Visibility = st.Crt ? Visibility.Visible : Visibility.Collapsed;
            if (Today != null) Today.SetSky(st.Sky);
        }

        // ---------- celebrations ----------

        // Windows "show animations" is off, or Effects is set to Calm or Off.
        bool Calm { get { return !SystemParameters.ClientAreaAnimation || ctl.State.Settings.Effects >= 1; } }
        bool NoBanners { get { return ctl.State.Settings.Effects >= 2; } }

        // A check-in: the reward burst, then milestone and freeze banners.
        internal void Celebrate(Habit h, CheckResult r, FrameworkElement anchor)
        {
            int streak = HabitMath.Current(h, ctl.Today);
            Reward(anchor, streak > 1 ? (h.CountsInWeeks ? "WEEK " : "STREAK ") + streak + "!" : "NICE!",
                   ctl.State.Game.Find("h" + h.Id + ":" + ctl.Today.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture)));
            if (r.Milestone > 0)
                Banner("flame", r.Milestone + (h.CountsInWeeks ? "-WEEK" : "-DAY") + " STREAK!", h.Name + " reached a milestone.", true);
            if (r.FreezeEarned)
                Banner("gem", "FREEZE EARNED", "You have " + ctl.State.Habits.Freezes + " of " + HabitMath.MaxFreezes + ". One saves a streak on a missed day.", false);
        }

        // A task checked off anywhere in the app.
        internal void CelebrateTask(long id)
        {
            FrameworkElement anchor = null;
            if (Today != null && Today.IsVisible) { var row = Today.RowFor(id); if (row != null) anchor = row.CheckBox; }
            if (anchor == null && Tasks != null && Tasks.IsVisible) { var row = Tasks.RowFor(id); if (row != null) anchor = row.CheckBox; }
            Reward(anchor, "CLEAR!", ctl.State.Game.Find("t" + id.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }

        // The pay-out: a gold shock ring, 24 pixel bits flying out in 8 frames, a word rising,
        // a coin hopping into the day's CLEARED counter, the player cheering. A combo (the 3rd
        // thing done within 10 minutes of the last) shows its XP multiplier.
        void Reward(FrameworkElement anchor, string word, XpEvent paid, bool withCoin = true)
        {
            int combo = paid != null ? paid.Combo : 100;
            Sfx.Play(combo > 100 ? Sfx.Combo : Sfx.Tick);
            if (Today != null) Today.Cheer();
            if (Calm || anchor == null || !anchor.IsVisible) return;
            Point c;
            try { c = anchor.TranslatePoint(new Point(anchor.ActualWidth / 2, anchor.ActualHeight / 2), Fx); }
            catch (InvalidOperationException) { return; }

            var ring = new Border { Width = 30, Height = 30, BorderThickness = new Thickness(3), BorderBrush = Res("Gold4"), RenderTransformOrigin = new Point(0.5, 0.5) };
            var grow = new ScaleTransform();
            ring.RenderTransform = grow;
            Place(ring, c.X - 15, c.Y - 15);
            Steps(grow, ScaleTransform.ScaleXProperty, 1, 3, 5, 420);
            Steps(grow, ScaleTransform.ScaleYProperty, 1, 3, 5, 420);
            Steps(ring, OpacityProperty, 1, 0, 5, 420, delegate { Fx.Children.Remove(ring); });

            string[] colors = { "Gold5", "Gold4", "Leaf4", "Leaf5", "White0", "Fire4" };
            for (int i = 0; i < 24; i++)
            {
                double a = i / 24.0 * Math.PI * 2 + rng.NextDouble() * 0.3, d = 60 + rng.NextDouble() * 60;
                var bit = new Border { Width = 9, Height = 9, Background = Res(colors[i % colors.Length]), BorderBrush = new SolidColorBrush(Color.FromArgb(0x99, 10, 11, 14)), BorderThickness = new Thickness(0, 0, 3, 3) };
                var move = new TranslateTransform();
                bit.RenderTransform = move;
                Place(bit, c.X - 4, c.Y - 4);
                Steps(move, TranslateTransform.XProperty, 0, Math.Round(Math.Cos(a) * d / 3) * 3, 8, 680);
                Steps(move, TranslateTransform.YProperty, 0, Math.Round(Math.Sin(a) * d / 3) * 3, 8, 680);
                Steps(bit, OpacityProperty, 1, 0, 8, 680, delegate { Fx.Children.Remove(bit); });
            }

            var pop = Word(word, 34, "Gold5");
            var rise = new TranslateTransform();
            pop.RenderTransform = rise;
            Place(pop, c.X + 24, c.Y - 26);
            Steps(rise, TranslateTransform.YProperty, 0, -42, 9, 900);
            Steps(pop, OpacityProperty, 1, 0, 9, 900, delegate { Fx.Children.Remove(pop); });

            if (combo > 100)
            {
                var cb = Word(combo >= 150 ? "COMBO x1.5!" : "COMBO x1.25!", 54, "Fire5");
                var sc = new ScaleTransform();
                cb.RenderTransform = sc;
                Place(cb, c.X + 56, c.Y - 76);
                var k = new System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(1200) };
                k.KeyFrames.Add(new System.Windows.Media.Animation.DiscreteDoubleKeyFrame(0.6, TimeSpan.Zero));
                k.KeyFrames.Add(new System.Windows.Media.Animation.DiscreteDoubleKeyFrame(1.15, TimeSpan.FromMilliseconds(240)));
                k.KeyFrames.Add(new System.Windows.Media.Animation.DiscreteDoubleKeyFrame(1, TimeSpan.FromMilliseconds(400)));
                sc.BeginAnimation(ScaleTransform.ScaleXProperty, k);
                sc.BeginAnimation(ScaleTransform.ScaleYProperty, k);
                Steps(cb, OpacityProperty, 1, 0, 3, 300, delegate { Fx.Children.Remove(cb); }, 900);
            }

            // The coin: from the box to the day's CLEARED counter, along a stepped arc.
            var target = withCoin && Today != null && Today.IsVisible ? Today.ClearedPill : null;
            if (target == null) return;
            Point to;
            try { to = target.TranslatePoint(new Point(target.ActualWidth / 2, target.ActualHeight / 2), Fx); }
            catch (InvalidOperationException) { return; }
            var coin = Sprites.Img("coin", 3);
            var path = new TranslateTransform();
            coin.RenderTransform = path;
            Place(coin, c.X - 15, c.Y - 15);
            var xs = new System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(620), BeginTime = TimeSpan.FromMilliseconds(120) };
            var ys = new System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(620), BeginTime = TimeSpan.FromMilliseconds(120) };
            for (int i = 0; i <= 10; i++)
            {
                double u = i / 10.0, x = (to.X - c.X) * u, y = (to.Y - c.Y) * u - Math.Sin(u * Math.PI) * 140;
                var t = TimeSpan.FromMilliseconds(62 * i);
                xs.KeyFrames.Add(new System.Windows.Media.Animation.DiscreteDoubleKeyFrame(Math.Round(x / 3) * 3, t));
                ys.KeyFrames.Add(new System.Windows.Media.Animation.DiscreteDoubleKeyFrame(Math.Round(y / 3) * 3, t));
            }
            ys.Completed += delegate
            {
                Fx.Children.Remove(coin);
                Sfx.Play(Sfx.Coin);
                if (Today != null) Today.FlashCleared();
            };
            path.BeginAnimation(TranslateTransform.XProperty, xs);
            path.BeginAnimation(TranslateTransform.YProperty, ys);
        }

        static Brush Res(string key) { return (Brush)ThemeManager.Shared[key]; }

        void Place(UIElement e, double x, double y)
        {
            Canvas.SetLeft(e, x);
            Canvas.SetTop(e, y);
            Fx.Children.Add(e);
        }

        static TextBlock Word(string text, double size, string color)
        {
            return new TextBlock
            {
                Text = text, FontFamily = (FontFamily)ThemeManager.Shared["Display"], FontSize = size, FontWeight = FontWeights.Normal,
                Foreground = Res(color), Effect = (System.Windows.Media.Effects.Effect)ThemeManager.Shared["Hard"],
            };
        }

        // Frame-by-frame motion: the value jumps in n equal steps over ms (no easing between frames).
        static void Steps(System.Windows.Media.Animation.IAnimatable target, DependencyProperty dp, double from, double to, int n, double ms, Action done = null, double delay = 0)
        {
            var a = new System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(ms), BeginTime = TimeSpan.FromMilliseconds(delay) };
            for (int i = 0; i <= n; i++)
                a.KeyFrames.Add(new System.Windows.Media.Animation.DiscreteDoubleKeyFrame(from + (to - from) * i / n, TimeSpan.FromMilliseconds(ms * i / n)));
            if (done != null) a.Completed += delegate { done(); };
            target.BeginAnimation(dp, a);
        }

        // A milestone card: a small window with a sprite, a gold title and one line.
        void Banner(string sprite, string title, string body, bool confetti)
        {
            Banner(Sprites.Img(sprite, 3), title, body, confetti);
        }

        void Banner(Image art, string title, string body, bool confetti)
        {
            if (NoBanners) return;
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            art.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(art);
            var text = new StackPanel { Margin = new Thickness(14, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(Word(title, 36, "Gold4"));
            text.Children.Add(new TextBlock { Text = body, FontSize = 14, FontWeight = FontWeights.Bold, MaxWidth = 360, TextWrapping = TextWrapping.Wrap, Foreground = Res("White1") });
            row.Children.Add(text);
            var card = new PixelFrame { Style = ThemeManager.Style("Card"), Child = row, Padding = new Thickness(16, 12, 20, 12), Opacity = 0, Tag = confetti, RenderTransformOrigin = new Point(0.5, 0.5) };
            while (banners.Count >= 2) banners.Dequeue(); // a burst of edits shouldn't queue a parade
            banners.Enqueue(card);
            if (!bannerUp) NextBanner();
        }

        readonly Queue<PixelFrame> banners = new Queue<PixelFrame>();
        static readonly Random rng = new Random();
        bool bannerUp;

        void NextBanner()
        {
            if (banners.Count == 0) { bannerUp = false; return; }
            bannerUp = true;
            var card = banners.Dequeue();
            var drop = new TranslateTransform(0, -24);
            card.RenderTransform = drop;
            BannerHost.Children.Add(card);
            Sfx.Play(Sfx.Fanfare);
            card.Opacity = 1;
            Steps(drop, TranslateTransform.YProperty, -24, 0, 4, 160);
            Steps(card, OpacityProperty, 1, 0, 4, 240, delegate
            {
                BannerHost.Children.Remove(card);
                NextBanner();
            }, 2400);
        }

        void ShowPage(string key)
        {
            if (key == current) return;
            FrameworkElement page;
            if (!pages.TryGetValue(key, out page))
            {
                page = BuildPage(key);
                page.RenderTransform = new TranslateTransform();
                pages[key] = page;
                PageHost.Children.Add(page);
            }
            foreach (var p in pages.Values) if (p != page) p.Visibility = Visibility.Collapsed;
            page.Visibility = Visibility.Visible;
            current = key;

            // Pages swap like a console menu: instantly, with a blip.
            Sfx.Play(Sfx.Confirm);
            if (key == "today") Today.PlayIntro();
        }

        FrameworkElement BuildPage(string key)
        {
            switch (key)
            {
                case "today":
                    Today = new TodayPage(ctl);
                    return Today;
                case "streaks":
                    Streaks = new StreaksPage(ctl);
                    return Streaks;
                case "tasks":
                    Tasks = new TasksPage(ctl);
                    return Tasks;
                case "notes":
                    Notes = new NotesPage(ctl);
                    return Notes;
                case "focus":
                    FocusView = new FocusPage(ctl);
                    return FocusView;
                case "stats":
                    Stats = new StatsPage(ctl);
                    return Stats;
                case "trophies":
                    Trophies = new TrophiesPage(ctl);
                    return Trophies;
                default:
                    return SettingsPage();
            }
        }

        // A "what's coming" window for sections that land in later phases.
        FrameworkElement Upcoming(string icon, string color, string title, string when, string lead, string[] points)
        {
            var box = new StackPanel();
            var head = new Grid();
            head.Children.Add(new TextBlock { Text = title.ToUpperInvariant(), Style = ThemeManager.Style("CardTitle") });
            head.Children.Add(new TextBlock { Text = when, Style = ThemeManager.Style("SectionMeta"), HorizontalAlignment = HorizontalAlignment.Right });
            box.Children.Add(head);
            box.Children.Add(new TextBlock { Text = lead, FontSize = 16, Margin = new Thickness(0, 6, 0, 14), TextWrapping = TextWrapping.Wrap });
            foreach (var point in points)
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 4) };
                var star = Sprites.Img("spark", 3);
                star.VerticalAlignment = VerticalAlignment.Center;
                row.Children.Add(star);
                row.Children.Add(new TextBlock { Text = point, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Foreground = Res("White1") });
                box.Children.Add(row);
            }
            var win = new PixelFrame { Style = ThemeManager.Style("Card"), Child = box, MaxWidth = 620, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
            return new Grid { Children = { win } };
        }

        // ---------- settings ----------
        // Every option in one window, grouped, one short line each. Changes save on their own.

        bool syncing;
        readonly List<Action> syncs = new List<Action>();
        TextBlock savedNote;
        TextBlock windowName;

        FrameworkElement SettingsPage()
        {
            syncs.Clear();
            var s = ctl.State.Settings;
            var cols = new Grid();
            cols.ColumnDefinitions.Add(new ColumnDefinition());
            cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
            cols.ColumnDefinitions.Add(new ColumnDefinition());
            var left = new StackPanel();
            var right = new StackPanel();
            Grid.SetColumn(right, 2);
            cols.Children.Add(left);
            cols.Children.Add(right);

            // LOOK
            Section(left, "LOOK", true);
            Label(left, "Window colour");
            var swatches = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            for (int i = 0; i < Palette.WindowCount; i++)
            {
                int index = i;
                var ramp = Palette.Window(i);
                var sw = new RadioButton { Style = ThemeManager.Style("Swatch"), GroupName = "window", Margin = new Thickness(0, 0, 6, 6), ToolTip = Palette.WindowNames[i], Background = new SolidColorBrush(ThemeManager.C(ramp[3])) };
                sw.Checked += delegate { if (!syncing) { ctl.SetWindow(index); Saved(); } windowName.Text = Palette.WindowNames[index].ToUpperInvariant(); };
                syncs.Add(delegate { sw.IsChecked = ctl.State.Settings.Window == index; });
                swatches.Children.Add(sw);
            }
            left.Children.Add(swatches);
            windowName = new TextBlock { FontFamily = (FontFamily)Shared("Display"), FontSize = 20, FontWeight = FontWeights.Normal, Foreground = Res("Gold5"), Margin = new Thickness(0, 0, 0, 4) };
            left.Children.Add(windowName);
            Help(left, "Colours every window, the dot and its list.");
            Label(left, "Sky on Today");
            Choice(left, "sky", new[] { "AUTO", "MORNING", "DAY", "DUSK", "NIGHT" }, () => ctl.State.Settings.Sky, v => ctl.SetSky(v));
            Help(left, "Auto follows the clock.");

            // EFFECTS
            Section(left, "EFFECTS", false);
            Label(left, "Rewards");
            Choice(left, "effects", new[] { "FULL", "CALM", "OFF" }, () => ctl.State.Settings.Effects, v => ctl.SetEffects(v));
            Help(left, "Calm keeps banners but drops bursts and floating XP. Off shows just the numbers.");
            Toggle(left, "Sound effects", "Beeps when you tick, chain a combo or level up.", () => ctl.State.Settings.Sfx, ctl.SetSfx);
            Toggle(left, "Old-TV lines", "Faint scan lines over the app.", () => ctl.State.Settings.Crt, ctl.SetCrt);
            Toggle(left, "Alarm sound", "Rings when a timer or focus block ends.", () => ctl.State.Settings.Sound, ctl.SetSound);

            // FOCUS
            Section(left, "FOCUS", false);
            Label(left, "Focus block");
            Choice(left, "focus", new[] { "15 MIN", "25 MIN", "50 MIN" }, () => Array.IndexOf(FocusRules.Lengths, ctl.State.Settings.FocusMinutes), v => ctl.SetFocusLength(FocusRules.Lengths[v]));
            Label(left, "Break");
            Choice(left, "break", new[] { "5 MIN", "10 MIN", "15 MIN" }, () => Array.IndexOf(FocusRules.Breaks, ctl.State.Settings.BreakMinutes), v => ctl.SetBreakLength(FocusRules.Breaks[v]));
            Help(left, "Each focused minute pays 1 XP, up to 120 a day. The countdown shows on the dot.");

            // THE DOT
            Section(right, "THE DOT", true);
            Label(right, "Size");
            Choice(right, "size", new[] { "SMALL", "MEDIUM", "LARGE" }, () => ctl.State.Settings.DotSize, v => ctl.SetDotSize(v));
            Help(right, "How big the dot is on screen.");
            Label(right, "See-through when docked");
            Choice(right, "dock", new[] { "CLEAR", "HALF", "SOLID" }, () => (int)ctl.State.Settings.DockOpacity, v => ctl.SetDockOpacity((DockOpacity)v));
            Help(right, "How much shows through the dot while it sits at an edge.");
            Toggle(right, "Fade when floating too", "Also see-through away from the edges.", () => ctl.State.Settings.FadeWhenFloating, ctl.SetFadeFloating);
            Toggle(right, "Snap to edges and corners", "Drops into place when you let go near one.", () => ctl.State.Settings.SnapToEdges, ctl.SetSnap);
            Toggle(right, "Tuck half into the edge", "A docked dot hides half of itself off screen.", () => ctl.State.Settings.TuckIntoEdges, ctl.SetTuck);
            Toggle(right, "Close the list when I click away", "Folds the dot's list when you click outside it.", () => ctl.State.Settings.AutoCollapse, ctl.SetAutoCollapse);

            // APP
            Section(right, "APP", false);
            Toggle(right, "Start with Windows", "The dot appears when you sign in. Ctrl+Alt+O opens this window from anywhere; Ctrl+Alt+Space quick-adds a task, note or check-in.", () => ctl.StartsWithWindows, on => ctl.StartsWithWindows = on);
            var quit = new Button { Content = "QUIT DAILYBOLT", Style = ThemeManager.Style("DangerButton"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 9, 0, 0) };
            quit.Click += delegate { ctl.Quit(); };
            right.Children.Add(quit);
            Help(right, "Closing this window keeps the dot running. Quit stops both.");
            DataSection(right);

            var head = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            head.Children.Add(new TextBlock { Text = "SETTINGS", Style = ThemeManager.Style("CardTitle") });
            savedNote = new TextBlock { Text = "Changes save on their own.", Style = ThemeManager.Style("SectionMeta"), HorizontalAlignment = HorizontalAlignment.Right };
            head.Children.Add(savedNote);
            var body = new StackPanel();
            body.Children.Add(head);
            body.Children.Add(cols);
            var win = new PixelFrame { Style = ThemeManager.Style("Card"), Child = body, Padding = new Thickness(24, 14, 24, 20), VerticalAlignment = VerticalAlignment.Top };
            var scroll = new ScrollViewer { Style = ThemeManager.Style("ThinScroll"), Content = new Grid { Margin = new Thickness(0, 0, 6, 6), Children = { win } } };
            var page = new Grid { Children = { scroll } };
            page.IsVisibleChanged += delegate { if (page.IsVisible) SyncSettings(); };
            SyncSettings();
            return page;
        }

        // ---------- YOUR DATA: backups, export, import ----------

        TextBlock dataNote, dataResult, confirmText;
        FrameworkElement importConfirm;
        AppState pendingImport;
        string lastDataMessage = "";

        void DataSection(Panel host)
        {
            Section(host, "YOUR DATA", false);
            dataNote = new TextBlock { FontSize = 13, Foreground = Res("White1"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
            host.Children.Add(dataNote);
            var row = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            row.Children.Add(DataKey("BACK UP NOW", delegate
            {
                try { DataDone("Saved " + System.IO.Path.GetFileName(ctl.BackupNow()) + "."); }
                catch (Exception ex) { DataFail(ex.Message); }
            }));
            row.Children.Add(DataKey("OPEN FOLDER", delegate
            {
                string dir = Backups.Folder(ctl.DataFolder);
                System.IO.Directory.CreateDirectory(dir);
                System.Diagnostics.Process.Start("explorer.exe", "\"" + dir + "\"");
            }));
            host.Children.Add(row);
            Label(host, "Export and import");
            var row2 = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            row2.Children.Add(DataKey("EXPORT JSON", ExportJson));
            row2.Children.Add(DataKey("EXPORT CSV", ExportCsv));
            row2.Children.Add(DataKey("IMPORT", PickImport));
            host.Children.Add(row2);
            Help(host, "JSON keeps everything; CSV has tasks and habits for a spreadsheet. Importing JSON or a backup replaces your data (settings stay); a CSV adds to it. A backup is made first either way.");

            confirmText = new TextBlock { FontSize = 13, TextWrapping = TextWrapping.Wrap, Foreground = Res("Gold5") };
            var keys = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
            var replace = new Button { Content = "REPLACE ALL", Style = ThemeManager.Style("DangerButton"), Margin = new Thickness(0, 0, 8, 0) };
            replace.Click += delegate { ConfirmImport(); };
            var cancel = new Button { Content = "CANCEL", Style = ThemeManager.Style("ChipButton") };
            cancel.Click += delegate { pendingImport = null; importConfirm.Visibility = Visibility.Collapsed; };
            keys.Children.Add(replace);
            keys.Children.Add(cancel);
            var confirm = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
            confirm.Children.Add(confirmText);
            confirm.Children.Add(keys);
            importConfirm = new Border { Child = confirm, BorderThickness = new Thickness(3, 0, 0, 0), BorderBrush = Res("Gold4"), Padding = new Thickness(10, 0, 0, 0), Margin = new Thickness(0, 8, 0, 0), Visibility = Visibility.Collapsed };
            host.Children.Add(importConfirm);
            dataResult = new TextBlock { FontSize = 13, TextWrapping = TextWrapping.Wrap, Foreground = Res("Leaf4"), Margin = new Thickness(0, 8, 0, 0), Text = lastDataMessage };
            host.Children.Add(dataResult);
            syncs.Add(UpdateDataNote);
        }

        Button DataKey(string text, Action click)
        {
            var b = new Button { Content = text, Style = ThemeManager.Style("ChipButton"), Margin = new Thickness(0, 0, 6, 6) };
            b.Click += delegate { click(); };
            return b;
        }

        void UpdateDataNote()
        {
            var list = Backups.List(ctl.DataFolder);
            dataNote.Text = list.Count == 0 ? "A copy of your data is saved each day in a backups folder; the newest " + Backups.Keep + " are kept."
                : "A copy is saved each day; " + list.Count + " kept (up to " + Backups.Keep + "). Latest: " + System.IO.Path.GetFileNameWithoutExtension(list[0]).Substring(10) + ".";
        }

        void DataDone(string text)
        {
            lastDataMessage = text;
            dataResult.Text = text;
            dataResult.Foreground = Res("Leaf4");
            UpdateDataNote();
        }

        void DataFail(string text)
        {
            dataResult.Text = text;
            dataResult.Foreground = Res("Ruby3");
            Sfx.Play(Sfx.Confirm);
        }

        static string Stamp() { return DateTime.Now.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture); }

        void ExportJson()
        {
            var d = new Microsoft.Win32.SaveFileDialog { FileName = "dailybolt-" + Stamp() + ".json", Filter = "JSON (*.json)|*.json", DefaultExt = ".json" };
            if (d.ShowDialog(this) != true) return;
            try { ctl.ExportJson(d.FileName); DataDone("Exported to " + System.IO.Path.GetFileName(d.FileName) + "."); }
            catch (Exception ex) { DataFail(ex.Message); }
        }

        void ExportCsv()
        {
            var d = new Microsoft.Win32.SaveFileDialog { FileName = "dailybolt-" + Stamp() + ".csv", Filter = "CSV (*.csv)|*.csv", DefaultExt = ".csv", Title = "Save tasks and habits as two CSV files" };
            if (d.ShowDialog(this) != true) return;
            try
            {
                var files = ctl.ExportCsv(d.FileName);
                DataDone("Saved " + System.IO.Path.GetFileName(files[0]) + " and " + System.IO.Path.GetFileName(files[1]) + ".");
            }
            catch (Exception ex) { DataFail(ex.Message); }
        }

        void PickImport()
        {
            var d = new Microsoft.Win32.OpenFileDialog { Filter = "Dailybolt data (*.json;*.dat;*.csv)|*.json;*.dat;*.csv|All files|*.*", InitialDirectory = Backups.Folder(ctl.DataFolder) };
            if (d.ShowDialog(this) == true) Import(d.FileName);
        }

        // CSV adds straight away; a JSON export or backup asks before replacing everything.
        internal void Import(string path)
        {
            importConfirm.Visibility = Visibility.Collapsed;
            try
            {
                if (path.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
                {
                    string msg = ctl.ImportCsv(path);
                    if (msg == null) DataFail("That CSV has no \"text\" or \"name\" column.");
                    else DataDone(msg);
                    return;
                }
                var st = ctl.ReadImport(path);
                if (st == null) { DataFail("That isn't a Dailybolt export or backup."); return; }
                pendingImport = st;
                int open = st.Tasks.RemainingCount;
                confirmText.Text = "Replace everything with " + System.IO.Path.GetFileName(path) + "? It has " + st.Tasks.Count + " tasks (" + open + " open), "
                    + st.Habits.Count + (st.Habits.Count == 1 ? " habit, " : " habits, ") + st.Notes.Count + (st.Notes.Count == 1 ? " note and " : " notes and ") + st.Game.Earned.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " XP.";
                importConfirm.Visibility = Visibility.Visible;
                dataResult.Text = "";
                importConfirm.UpdateLayout();
                importConfirm.BringIntoView();
            }
            catch (Exception ex) { DataFail(ex.Message); }
        }

        internal bool ImportPending { get { return pendingImport != null; } }

        internal void ConfirmImport()
        {
            if (pendingImport == null) return;
            var from = pendingImport;
            pendingImport = null;
            lastDataMessage = "Imported. What was here before is in backups as " + System.IO.Path.GetFileName(ctl.ApplyImport(from)) + ".";
            if (dataResult != null) DataDone(lastDataMessage);
        }

        public string DataMessage { get { return lastDataMessage; } }

        void SyncSettings()
        {
            syncing = true;
            foreach (var a in syncs) a();
            syncing = false;
            windowName.Text = Palette.WindowNames[ctl.State.Settings.Window].ToUpperInvariant();
        }

        // "Saved." blinks in place of the note for a moment.
        void Saved()
        {
            if (savedNote == null) return;
            savedNote.Text = "Saved.";
            savedNote.Foreground = Res("Leaf4");
            var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1200) };
            t.Tick += delegate { t.Stop(); savedNote.Text = "Changes save on their own."; savedNote.Foreground = Res("White1"); };
            t.Start();
        }

        static void Section(Panel host, string title, bool first)
        {
            host.Children.Add(new TextBlock { Text = title, Style = ThemeManager.Style("SectionLabel"), Margin = new Thickness(0, first ? 12 : 24, 0, 4) });
        }

        static void Label(Panel host, string text)
        {
            host.Children.Add(new TextBlock { Text = text, FontSize = 15, Margin = new Thickness(0, 9, 0, 0) });
        }

        static void Help(Panel host, string text)
        {
            host.Children.Add(new TextBlock { Text = text, FontSize = 13, FontWeight = FontWeights.Normal, Foreground = Res("White1"), Margin = new Thickness(0, 3, 0, 0), TextWrapping = TextWrapping.Wrap });
        }

        void Choice(Panel host, string group, string[] names, Func<int> get, Action<int> set)
        {
            var row = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            for (int i = 0; i < names.Length; i++)
            {
                int v = i;
                var rb = new RadioButton { Style = ThemeManager.Style("Segment"), GroupName = "set-" + group, Content = names[i], Margin = new Thickness(0, 0, 3, 3) };
                rb.Checked += delegate { if (syncing) return; set(v); Sfx.Play(Sfx.Confirm); Saved(); };
                syncs.Add(delegate { rb.IsChecked = get() == v; });
                row.Children.Add(rb);
            }
            host.Children.Add(row);
        }

        void Toggle(Panel host, string text, string help, Func<bool> get, Action<bool> set)
        {
            var label = new StackPanel();
            label.Children.Add(new TextBlock { Text = text, FontSize = 15, TextWrapping = TextWrapping.Wrap });
            if (help != null) label.Children.Add(new TextBlock { Text = help, FontSize = 13, FontWeight = FontWeights.Normal, Foreground = Res("White1"), TextWrapping = TextWrapping.Wrap });
            var cb = new CheckBox { Style = ThemeManager.Style("Switch"), Content = label, Margin = new Thickness(0, 6, 0, 0) };
            RoutedEventHandler h = delegate { if (syncing) return; set(cb.IsChecked == true); Saved(); };
            cb.Checked += h;
            cb.Unchecked += h;
            syncs.Add(delegate { cb.IsChecked = get(); });
            host.Children.Add(cb);
        }

        static object Shared(string key)
        {
            return ThemeManager.Shared[key];
        }

        // ---------- window frame ----------

        protected override void OnClosing(CancelEventArgs e)
        {
            base.OnClosing(e);
            SaveBounds();
            if (App.ShuttingDown) return;
            e.Cancel = true; // the dot is the app; closing the dashboard just tucks it away
            Hide();
        }

        // A maximised custom-chrome window hangs past the screen by its resize border; pad it back.
        void FitMaximised()
        {
            MaxBtn.Content = WindowState == WindowState.Maximized ? "" : "";
            MaxBtn.ToolTip = WindowState == WindowState.Maximized ? "Restore" : "Maximise";
            if (WindowState != WindowState.Maximized || hwnd == IntPtr.Zero)
            {
                Frame.Margin = new Thickness(0);
                Frame.BorderThickness = new Thickness(1);
                return;
            }
            var r = Native.WindowRect(hwnd);
            var work = Native.WorkAreaFor(r);
            double s = PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11;
            Frame.Margin = new Thickness(Math.Max(0, work.X - r.X) / s, Math.Max(0, work.Y - r.Y) / s,
                                         Math.Max(0, r.Right - work.Right) / s, Math.Max(0, r.Bottom - work.Bottom) / s);
            Frame.BorderThickness = new Thickness(0);
        }

        void ApplySavedBounds(Settings s)
        {
            if (!s.HasDash) return;
            var saved = new Rect(s.DashX, s.DashY, s.DashW, s.DashH);
            var screen = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
                                  SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
            var visible = Rect.Intersect(saved, screen);
            if (visible.IsEmpty || visible.Width < 200 || visible.Height < 150) return; // that monitor is gone
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = s.DashX;
            Top = s.DashY;
            Width = Math.Max(MinWidth, s.DashW);
            Height = Math.Max(MinHeight, s.DashH);
        }

        void SaveBounds()
        {
            var s = ctl.State.Settings;
            var b = WindowState == WindowState.Normal ? new Rect(Left, Top, ActualWidth, ActualHeight) : RestoreBounds;
            if (b.IsEmpty || double.IsNaN(b.Left)) return;
            s.HasDash = true;
            s.DashX = (int)Math.Round(b.Left);
            s.DashY = (int)Math.Round(b.Top);
            s.DashW = (int)Math.Round(b.Width);
            s.DashH = (int)Math.Round(b.Height);
            s.DashMax = WindowState == WindowState.Maximized;
            ctl.RequestSave();
        }

        internal void SaveBoundsNow()
        {
            if (IsVisible) SaveBounds();
        }
    }
}
