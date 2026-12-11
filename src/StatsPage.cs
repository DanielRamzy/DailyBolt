using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Dailybolt.Core;
using K = Dailybolt.PageKit;

namespace Dailybolt
{
    // How the weeks are going: totals against the last period, a bar chart per day, the
    // journal (mood + one line), your best day, the weekly review and the habit chain.
    public sealed class StatsPage : UserControl
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static readonly string[] Metrics = { "TASKS", "HABITS", "FOCUS", "XP" };
        static readonly string[] MetricBrush = { "Gold4", "Leaf3", "Ice3", "Gold5" };

        readonly Controller ctl;
        readonly TextBlock summary = K.Body("", 14, "B.Muted");
        readonly UniformGrid tiles = new UniformGrid { Columns = 4, Margin = new Thickness(0, 0, 0, 20) };
        readonly StackPanel chart = new StackPanel(), journal = new StackPanel(), best = new StackPanel(), review = new StackPanel(), chain = new StackPanel();
        readonly TextBox line = new TextBox();
        readonly Grid field = new Grid();
        int range, metric, reviewWeek; // range 0 week / 1 month; reviewWeek 0 this / 1 last

        internal bool Stale;

        internal StatsPage(Controller controller)
        {
            ctl = controller;
            ThemeManager.Attach(Resources);

            var body = new StackPanel { Margin = new Thickness(0, 0, 6, 6) };
            body.Children.Add(tiles);
            body.Children.Add(K.Card(chart));
            var mid = K.Columns(0, 20, 0);
            mid.Margin = new Thickness(0, 20, 0, 0);
            mid.Children.Add(K.Card(journal));
            var right = new StackPanel();
            right.Children.Add(K.Card(best));
            var rev = K.Card(review);
            rev.Margin = new Thickness(0, 20, 0, 0);
            right.Children.Add(rev);
            mid.Children.Add(K.At(right, 2));
            body.Children.Add(mid);
            var chainCard = K.Card(chain);
            chainCard.Margin = new Thickness(0, 20, 0, 0);
            body.Children.Add(chainCard);

            var seg = K.Segments("stats-range", new[] { "WEEK", "MONTH" }, 0, v => { range = v; Refresh(); });
            Content = K.Page("STATS", summary, seg, body);

            line.Style = ThemeManager.Style("Field");
            line.Height = 40;
            line.FontSize = 14;
            line.Padding = new Thickness(6, 0, 6, 0);
            line.VerticalContentAlignment = VerticalAlignment.Center;
            line.MaxLength = Core.Journal.MaxLine;
            line.SetResourceReference(TextBox.BackgroundProperty, "B.Surface");
            line.LostKeyboardFocus += delegate { SaveLine(); };
            line.KeyDown += (s, e) => { if (e.Key == Key.Enter) { SaveLine(); Keyboard.ClearFocus(); e.Handled = true; } };
            var hint = K.Body("One line about today, then Enter", 14, "B.Muted");
            hint.Margin = new Thickness(10, 0, 0, 0);
            hint.VerticalAlignment = VerticalAlignment.Center;
            hint.IsHitTestVisible = false;
            line.TextChanged += delegate { hint.Visibility = line.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; };
            field.Children.Add(line);
            field.Children.Add(hint);

            IsVisibleChanged += delegate { if (IsVisible) { if (Stale) Refresh(); ctl.MarkReviewSeen(HabitMath.WeekStart(ctl.Today)); } };
            Refresh();
        }

        // ---------- for the self-test ----------

        public string SummaryText { get { return summary.Text; } }
        public string TileText(int i) { return ((FrameworkElement)tiles.Children[i]).Tag as string; }
        public int BarCount { get; private set; }
        public string BestText { get; private set; }
        public string ReviewText { get; private set; }
        public int ChainRows { get; private set; }
        internal void SetRange(int r) { range = r; Refresh(); }
        internal void ScrollTo(double y) { ((ScrollViewer)((Grid)Content).Children[1]).ScrollToVerticalOffset(y); }
        internal void SetMetric(int m) { metric = m; Refresh(); }
        internal void PickMood(int mood) { ctl.SetJournal(ctl.Today, mood, CurrentLine()); Refresh(); }
        internal void TypeLine(string text) { line.Text = text; SaveLine(); }

        // ---------- building ----------

        internal void Refresh()
        {
            Stale = false;
            var s = ctl.State;
            var today = ctl.Today;
            var zone = TimeZoneInfo.Local;
            DateTime from, to, pfrom, pto;
            if (range == 0) { from = HabitMath.WeekStart(today); to = from.AddDays(6); pfrom = from.AddDays(-7); pto = from.AddDays(-1); }
            else { to = today; from = today.AddDays(-29); pto = from.AddDays(-1); pfrom = from.AddDays(-30); }
            var days = Stats.Range(s, from, to, zone);
            var sum = Stats.Sum(days);
            var prev = Stats.Sum(Stats.Range(s, pfrom, pto, zone));
            string period = range == 0 ? "this week" : "the last 30 days";
            summary.Text = Count(sum.Tasks, "task") + ", " + Count(sum.Checks, "check-in") + " and " + Review.Minutes(sum.Focus) + " of focus " + period + ".";

            tiles.Children.Clear();
            string vs = range == 0 ? "last week" : "the 30 before";
            tiles.Children.Add(Tile("TASKS DONE", sum.Tasks.ToString("N0", Inv), sum.Tasks - prev.Tasks, vs, "Gold4", 0));
            tiles.Children.Add(Tile("CHECK-INS", sum.Checks.ToString("N0", Inv), sum.Checks - prev.Checks, vs, "Leaf3", 1));
            tiles.Children.Add(Tile("FOCUS", Review.Minutes(sum.Focus).ToUpperInvariant(), sum.Focus - prev.Focus, vs, "Ice3", 2));
            tiles.Children.Add(Tile("XP EARNED", sum.Xp.ToString("N0", Inv), sum.Xp - prev.Xp, vs, "Gold5", 3));

            BuildChart(days, today);
            BuildJournal(s, today);
            BuildBest(s, zone);
            BuildReview(s, today, zone);
            BuildChain(s, today);
        }

        static string Count(int n, string what) { return n.ToString("N0", Inv) + " " + what + (n == 1 ? "" : "s"); }

        FrameworkElement Tile(string label, string value, int delta, string vs, string brush, int column)
        {
            var box = new StackPanel();
            box.Children.Add(K.Jersey(label, 20, "White1"));
            var v = K.Jersey(value, 48, brush);
            v.Margin = new Thickness(0, -6, 0, -4);
            box.Children.Add(v);
            string d = delta == 0 ? "same as " + vs : (delta > 0 ? "+" : "") + delta.ToString("N0", Inv) + (column == 2 ? " min" : "") + " vs " + vs;
            box.Children.Add(K.Body(d, 12, delta > 0 ? "Leaf4" : "B.Muted"));
            var card = K.Card(box);
            card.Margin = new Thickness(column == 0 ? 0 : 10, 0, column == 3 ? 0 : 10, 0);
            card.Tag = label + " " + value;
            return card;
        }

        // ---------- the chart ----------

        void BuildChart(List<DayStats> days, DateTime today)
        {
            chart.Children.Clear();
            var head = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            head.Children.Add(new TextBlock { Text = range == 0 ? "THIS WEEK" : "LAST 30 DAYS", Style = ThemeManager.Style("CardTitle") });
            var seg = K.Segments("stats-metric", Metrics, metric, v => { metric = v; Refresh(); });
            seg.HorizontalAlignment = HorizontalAlignment.Right;
            head.Children.Add(seg);
            chart.Children.Add(head);

            const double H = 170;
            int max = 1;
            foreach (var d in days) max = Math.Max(max, Value(d));
            var bars = new Grid { Height = H + 24 };
            var labels = new Grid { Margin = new Thickness(0, 6, 0, 0) };
            var moods = new Grid { Margin = new Thickness(0, 4, 0, 0) };
            for (int i = 0; i < days.Count; i++)
            {
                bars.ColumnDefinitions.Add(new ColumnDefinition());
                labels.ColumnDefinitions.Add(new ColumnDefinition());
                moods.ColumnDefinitions.Add(new ColumnDefinition());
                var d = days[i];
                int v = Value(d);
                bool now = d.Day == today, future = d.Day > today;
                var col = new Grid();
                double h = v == 0 ? 3 : Math.Max(6, Math.Round(H * v / max / 3) * 3);
                var bar = K.Box(future ? "B.N0" : v == 0 ? "B.Hover" : now ? "Gold5" : MetricBrush[metric]);
                bar.Height = h;
                bar.VerticalAlignment = VerticalAlignment.Bottom;
                bar.Margin = new Thickness(range == 0 ? 14 : 3, 0, range == 0 ? 14 : 3, 0);
                col.Children.Add(bar);
                if (v > 0 && (range == 0 || v == max || now))
                {
                    var num = K.Jersey(Shown(v), range == 0 ? 22 : 17, "White0");
                    num.HorizontalAlignment = HorizontalAlignment.Center;
                    num.VerticalAlignment = VerticalAlignment.Bottom;
                    num.Margin = new Thickness(0, 0, 0, h + 2);
                    col.Children.Add(num);
                }
                col.Background = Brushes.Transparent;
                col.ToolTip = d.Day.ToString("ddd d MMM", CultureInfo.CurrentCulture) + ": " + Count(d.Tasks, "task") + ", " + Count(d.Checks, "check-in") + ", "
                            + Review.Minutes(d.Focus) + " focus, " + d.Xp.ToString("N0", Inv) + " XP" + (d.Mood > 0 ? ", " + Core.Journal.MoodNames[d.Mood].ToLowerInvariant() : "");
                bars.Children.Add(K.At(col, i));

                string text = range == 0 ? d.Day.ToString("ddd", Inv).ToUpperInvariant() : d.Day.Day == 1 || i % 5 == 0 || now ? d.Day.Day.ToString(Inv) : "";
                var label = K.Jersey(text, 18, now ? "Gold4" : "White1");
                label.HorizontalAlignment = HorizontalAlignment.Center;
                labels.Children.Add(K.At(label, i));
                if (range == 0 && d.Mood > 0)
                {
                    var face = Sprites.Img("mood" + d.Mood, 2);
                    face.HorizontalAlignment = HorizontalAlignment.Center;
                    moods.Children.Add(K.At(face, i));
                }
            }
            var floor = K.Box("B.N0");
            floor.Height = 3;
            floor.VerticalAlignment = VerticalAlignment.Bottom;
            Grid.SetColumnSpan(floor, Math.Max(1, days.Count));
            bars.Children.Insert(0, floor);
            BarCount = days.Count;
            chart.Children.Add(bars);
            chart.Children.Add(labels);
            if (range == 0) chart.Children.Add(moods);
        }

        int Value(DayStats d) { return metric == 0 ? d.Tasks : metric == 1 ? d.Checks : metric == 2 ? d.Focus : d.Xp; }

        string Shown(int v) { return metric == 2 && v >= 60 ? (v / 60) + "H" + (v % 60 > 0 ? (v % 60).ToString("00", Inv) : "") : v.ToString("N0", Inv); }

        // ---------- journal ----------

        string CurrentLine()
        {
            JournalEntry e;
            return ctl.State.Journal.TryGetValue(ctl.Today, out e) ? e.Line : "";
        }

        int CurrentMood()
        {
            JournalEntry e;
            return ctl.State.Journal.TryGetValue(ctl.Today, out e) ? e.Mood : 0;
        }

        void SaveLine()
        {
            if (line.Text == CurrentLine()) return;
            ctl.SetJournal(ctl.Today, CurrentMood(), line.Text);
            BuildJournalList();
        }

        StackPanel entries;

        void BuildJournal(AppState s, DateTime today)
        {
            journal.Children.Clear();
            journal.Children.Add(K.Title("JOURNAL", "Optional"));
            journal.Children.Add(K.Body("How was today?", 15, "White0"));
            var faces = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 10) };
            int mood = CurrentMood();
            for (int m = 1; m <= 5; m++)
            {
                int pick = m;
                var img = Sprites.Img("mood" + m, 3);
                if (mood != 0 && mood != m) img.Opacity = 0.35;
                var key = new Border { Child = img, Padding = new Thickness(6), Margin = new Thickness(0, 0, 8, 0), BorderThickness = new Thickness(3), Cursor = Cursors.Hand, ToolTip = Core.Journal.MoodNames[m] };
                K.Paint(key, Border.BorderBrushProperty, mood == m ? "Gold4" : "B.N0");
                K.Paint(key, Border.BackgroundProperty, "B.N0");
                key.MouseLeftButtonUp += delegate
                {
                    Sfx.Play(Sfx.Confirm);
                    ctl.SetJournal(ctl.Today, CurrentMood() == pick ? 0 : pick, line.Text);
                    BuildJournal(ctl.State, ctl.Today);
                    BuildChart(Stats.Range(ctl.State, range == 0 ? HabitMath.WeekStart(ctl.Today) : ctl.Today.AddDays(-29),
                                           range == 0 ? HabitMath.WeekStart(ctl.Today).AddDays(6) : ctl.Today, TimeZoneInfo.Local), ctl.Today);
                };
                faces.Children.Add(key);
            }
            journal.Children.Add(faces);
            if (!line.IsKeyboardFocused) line.Text = CurrentLine();
            if (field.Parent != null) ((Panel)field.Parent).Children.Remove(field);
            journal.Children.Add(field);
            journal.Children.Add(K.Section("RECENT"));
            entries = new StackPanel();
            journal.Children.Add(entries);
            BuildJournalList();
        }

        void BuildJournalList()
        {
            if (entries == null) return;
            entries.Children.Clear();
            var all = new List<JournalEntry>(ctl.State.Journal.Values);
            int shown = 0;
            for (int i = all.Count - 1; i >= 0 && shown < 6; i--, shown++)
            {
                var e = all[i];
                var g = K.Columns(80, 34, 0);
                g.Margin = new Thickness(0, 3, 0, 3);
                g.Children.Add(K.Jersey(e.Day == ctl.Today ? "TODAY" : e.Day.ToString("ddd d", Inv).ToUpperInvariant(), 19, "White1"));
                if (e.Mood > 0) g.Children.Add(K.At(Sprites.Img("mood" + e.Mood, 2), 1));
                var t = K.Body(e.Line.Length > 0 ? e.Line : Core.Journal.MoodNames[e.Mood], 13, e.Line.Length > 0 ? "White0" : "B.Muted");
                t.VerticalAlignment = VerticalAlignment.Center;
                g.Children.Add(K.At(t, 2));
                entries.Children.Add(g);
            }
            if (shown == 0) entries.Children.Add(K.Body("Pick a face to log your mood. It shows under this week's chart.", 12, "B.Muted"));
        }

        // ---------- best day ----------

        void BuildBest(AppState s, TimeZoneInfo zone)
        {
            best.Children.Clear();
            best.Children.Add(K.Title("BEST DAY", "Most XP in a day"));
            var b = Stats.BestDay(s, zone);
            if (b == null)
            {
                best.Children.Add(K.Body("Clear a task or check in a habit and your best day starts here.", 13, "B.Muted"));
                BestText = "";
                return;
            }
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(K.Jersey(b.Day.ToString("ddd d MMM yyyy", Inv).ToUpperInvariant(), 34, "Gold5"));
            var xp = K.Jersey(b.Xp.ToString("N0", Inv) + " XP", 34, "White0");
            xp.Margin = new Thickness(16, 0, 0, 0);
            row.Children.Add(xp);
            best.Children.Add(row);
            BestText = Count(b.Tasks, "task") + " · " + Count(b.Checks, "check-in") + " · " + Review.Minutes(b.Focus) + " focus";
            best.Children.Add(K.Body(BestText, 13, "White1"));
        }

        // ---------- weekly review ----------

        void BuildReview(AppState s, DateTime today, TimeZoneInfo zone)
        {
            review.Children.Clear();
            var head = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            head.Children.Add(new TextBlock { Text = "WEEK IN REVIEW", Style = ThemeManager.Style("CardTitle") });
            var seg = K.Segments("stats-review", new[] { "THIS WEEK", "LAST WEEK" }, reviewWeek, v => { reviewWeek = v; BuildReview(ctl.State, ctl.Today, TimeZoneInfo.Local); });
            seg.HorizontalAlignment = HorizontalAlignment.Right;
            head.Children.Add(seg);
            review.Children.Add(head);

            var ws = HabitMath.WeekStart(today).AddDays(-7 * reviewWeek);
            var r = Review.For(s, ws, today, zone);
            review.Children.Add(K.Body(ws.ToString("d MMM", Inv) + " to " + ws.AddDays(6).ToString("d MMM", Inv) + (reviewWeek == 0 && today.DayOfWeek != DayOfWeek.Sunday ? " · so far" : ""), 12, "B.Muted"));
            review.Children.Add(K.Section("WENT WELL"));
            foreach (var w in r.Wins)
            {
                var g = K.Columns(18, 0);
                var dot = K.Box("Leaf3");
                dot.Width = dot.Height = 6;
                dot.VerticalAlignment = VerticalAlignment.Top;
                dot.Margin = new Thickness(0, 7, 0, 0);
                g.Children.Add(dot);
                g.Children.Add(K.At(K.Body(w, 13, "White0"), 1));
                g.Margin = new Thickness(0, 2, 0, 2);
                review.Children.Add(g);
            }
            if (r.Streaks.Count > 0)
            {
                review.Children.Add(K.Section("STREAKS KEPT"));
                var wrap = new WrapPanel();
                foreach (var kv in r.Streaks)
                {
                    var chip = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 14, 6) };
                    var icon = HabitLook.Img(kv.Key.Icon, kv.Key.Color, 22);
                    icon.VerticalAlignment = VerticalAlignment.Center;
                    chip.Children.Add(icon);
                    var n = K.Jersey(kv.Key.Name.ToUpperInvariant() + " " + kv.Value, 19, "White0");
                    n.Margin = new Thickness(6, 0, 0, 0);
                    n.VerticalAlignment = VerticalAlignment.Center;
                    chip.Children.Add(n);
                    wrap.Children.Add(chip);
                }
                review.Children.Add(wrap);
            }
            review.Children.Add(K.Section("NEXT WEEK"));
            var tip = new Border { BorderThickness = new Thickness(3, 0, 0, 0), Padding = new Thickness(10, 4, 4, 4) };
            K.Paint(tip, Border.BorderBrushProperty, "Gold4");
            tip.Child = K.Body(r.Suggestion, 14, "Gold5");
            review.Children.Add(tip);
            ReviewText = string.Join(" | ", r.Wins) + " | " + r.Suggestion;
        }

        // ---------- don't break the chain ----------

        void BuildChain(AppState s, DateTime today)
        {
            chain.Children.Clear();
            chain.Children.Add(K.Title("DON'T BREAK THE CHAIN", "Last 30 days"));
            var habits = s.Habits.Active();
            ChainRows = habits.Count;
            if (habits.Count == 0) { chain.Children.Add(K.Body("Add a habit on the Streaks page and its chain grows here.", 13, "B.Muted")); return; }
            foreach (var h in habits)
            {
                var g = K.Columns(30, 170, 0, 70);
                g.Margin = new Thickness(0, 3, 0, 3);
                var icon = HabitLook.Img(h.Icon, h.Color, 22);
                icon.VerticalAlignment = VerticalAlignment.Center;
                g.Children.Add(icon);
                var name = K.Body(h.Name, 13, "White0");
                name.TextWrapping = TextWrapping.NoWrap;
                name.TextTrimming = TextTrimming.CharacterEllipsis;
                name.VerticalAlignment = VerticalAlignment.Center;
                g.Children.Add(K.At(name, 1));
                g.Children.Add(K.At(new ChainStrip(h, today), 2));
                int cur = HabitMath.Current(h, today);
                var n = K.Jersey(cur > 0 ? cur + (h.CountsInWeeks ? " WK" : " DAYS") : "-", 19, cur > 0 ? "Fire4" : "B.Muted");
                n.HorizontalAlignment = HorizontalAlignment.Right;
                n.VerticalAlignment = VerticalAlignment.Center;
                g.Children.Add(K.At(n, 3));
                chain.Children.Add(g);
            }
            var legend = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(200, 8, 0, 0) };
            foreach (var kv in new[] { new[] { "Leaf3", "Done" }, new[] { "B.Freeze", "Freeze" }, new[] { "Ruby2", "Missed" }, new[] { "B.N0", "Rest" } })
            {
                var sq = K.Box(kv[0]);
                sq.Width = sq.Height = 10;
                sq.Margin = new Thickness(0, 0, 6, 0);
                legend.Children.Add(sq);
                var t = K.Body(kv[1], 12, "White1");
                t.Margin = new Thickness(0, 0, 16, 0);
                legend.Children.Add(t);
            }
            chain.Children.Add(legend);
        }
    }

    // One habit's last 30 days as a strip of squares, drawn directly (no element per cell).
    sealed class ChainStrip : FrameworkElement
    {
        const int Days = 30;
        const double Cell = 12, Gap = 3;
        readonly Habit habit;
        readonly DateTime today;

        public ChainStrip(Habit h, DateTime todayKey)
        {
            habit = h;
            today = todayKey;
            Height = Cell;
            VerticalAlignment = VerticalAlignment.Center;
            ToolTip = h.Name + ": the last 30 days, today on the right";
        }

        protected override Size MeasureOverride(Size available) { return new Size(Days * (Cell + Gap), Cell); }

        Brush Res(string key) { return (TryFindResource(key) as Brush) ?? Brushes.Gray; }

        protected override void OnRender(DrawingContext dc)
        {
            var done = HabitLook.Brush(habit.Color);
            var freeze = Res("B.Freeze");
            var missed = Res("Ruby2");
            var rest = Res("B.N0");
            var ring = new Pen(Res("Gold4"), 2);
            for (int i = 0; i < Days; i++)
            {
                var d = today.AddDays(i - Days + 1);
                Brush b = rest;
                if (habit.Checks.Contains(d)) b = done;
                else if (habit.Freezes.Contains(d)) b = freeze;
                else if (!habit.CountsInWeeks && d < today && d >= habit.Created && habit.IsDue(d)) b = missed;
                var r = new Rect(i * (Cell + Gap), 0, Cell, Cell);
                dc.DrawRectangle(b, null, r);
                if (d == today) dc.DrawRectangle(null, ring, new Rect(r.X + 1, r.Y + 1, Cell - 2, Cell - 2));
            }
        }
    }
}
