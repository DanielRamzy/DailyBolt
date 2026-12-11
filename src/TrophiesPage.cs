using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Dailybolt.Core;

namespace Dailybolt
{
    // The trophy room: your rank and how you got there, today's bounties and the weekly
    // challenge, the freeze shop, and the shelf of 20 trophies (locked ones show progress).
    public sealed class TrophiesPage : UserControl
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        readonly Controller ctl;
        readonly TextBlock summary = new TextBlock { FontSize = 14, Margin = new Thickness(1, 2, 0, 0) };
        readonly StackPanel rankBox = new StackPanel(), questBox = new StackPanel(), shelf = new StackPanel();
        Button buy;
        int earnedCount, badgeCount, questCount;

        internal bool Stale;

        internal TrophiesPage(Controller controller)
        {
            ctl = controller;
            ThemeManager.Attach(Resources);
            summary.SetResourceReference(TextBlock.ForegroundProperty, "B.Muted");

            var head = new StackPanel();
            head.Children.Add(new TextBlock { Text = "TROPHIES", Style = ThemeManager.Style("CardTitle"), FontSize = 54, Foreground = Res("White0") });
            head.Children.Add(summary);

            var top = new Grid { Margin = new Thickness(0, 20, 0, 20) };
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(380) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });
            top.ColumnDefinitions.Add(new ColumnDefinition { MinWidth = 360 });
            top.Children.Add(Card(rankBox, 0));
            top.Children.Add(Card(questBox, 2));

            var body = new StackPanel { Margin = new Thickness(0, 0, 6, 6) };
            body.Children.Add(top);
            body.Children.Add(Card(shelf, 0));
            var scroll = new ScrollViewer { Style = ThemeManager.Style("ThinScroll"), Content = body };

            var root = new Grid { Margin = new Thickness(36, 0, 36, 24) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition());
            Grid.SetRow(scroll, 1);
            root.Children.Add(head);
            root.Children.Add(scroll);
            Content = root;

            IsVisibleChanged += delegate { if (IsVisible && Stale) Refresh(); };
            Refresh();
        }

        // ---------- for the self-test ----------

        public int EarnedCount { get { return earnedCount; } }
        public int BadgeCount { get { return badgeCount; } }
        public int QuestCount { get { return questCount; } }
        public string SummaryText { get { return summary.Text; } }
        public bool CanBuy { get { return buy != null && buy.IsEnabled; } }
        internal void ClickBuy() { buy.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }

        // ---------- building ----------

        internal void Refresh()
        {
            Stale = false;
            var s = ctl.State;
            var g = s.Game;
            var today = ctl.Today;
            int xp = g.Earned, into, need;
            int level = GameRules.LevelOf(xp, out into, out need);
            var badges = GameRules.Badges(s, today, TimeZoneInfo.Local);
            earnedCount = badges.FindAll(b => b.IsEarned).Count;
            badgeCount = badges.Count;
            summary.Text = earnedCount + " of " + badgeCount + " trophies · level " + level + " " + GameRules.Rank(level) + " · " + N(xp) + " XP earned";

            BuildRank(level, into, need, xp, g);
            BuildQuests(s, today);
            BuildShelf(badges);
        }

        void BuildRank(int level, int into, int need, int xp, Game g)
        {
            rankBox.Children.Clear();
            rankBox.Children.Add(Title("RANK", null));
            var big = new Grid { Margin = new Thickness(0, 2, 0, 0) };
            var lv = new StackPanel { Orientation = Orientation.Horizontal };
            lv.Children.Add(Jersey("LV", 30, "Gold4", new Thickness(0, 0, 6, 6), VerticalAlignment.Bottom));
            lv.Children.Add(Big(level.ToString(Inv)));
            big.Children.Add(lv);
            var rank = Jersey(GameRules.Rank(level).ToUpperInvariant(), 34, "Gold5", new Thickness(0, 0, 0, 6), VerticalAlignment.Bottom);
            rank.HorizontalAlignment = HorizontalAlignment.Right;
            big.Children.Add(rank);
            rankBox.Children.Add(big);
            rankBox.Children.Add(Body(N(need - into) + " XP to level " + (level + 1) + ". " + N(g.Balance) + " XP to spend.", 13, "White1", new Thickness(0, 2, 0, 10)));

            // The ladder, with the day you reached each rank.
            var reached = new Dictionary<int, DateTime>();
            foreach (var kv in GameRules.LevelHistory(g)) reached[kv.Key] = kv.Value;
            int current = GameRules.RankIndex(level);
            for (int i = 0; i < GameRules.RankCount; i++)
            {
                int start = GameRules.RankStart(i);
                bool got = i <= current, now = i == current;
                var row = new Grid { Margin = new Thickness(0, 1, 0, 1) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });
                row.ColumnDefinitions.Add(new ColumnDefinition());
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                FrameworkElement mark;
                if (now) mark = Glyph("right", "Gold4");
                else if (got) mark = Glyph("check", "Leaf3");
                else mark = new Border { Width = 9, Height = 9, BorderThickness = new Thickness(3), BorderBrush = Res("B.Muted"), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
                row.Children.Add(mark);
                var name = Jersey(GameRules.RankName(i).ToUpperInvariant(), 22, now ? "Gold5" : got ? "White0" : "B.Muted", new Thickness(0), VerticalAlignment.Center);
                Grid.SetColumn(name, 1);
                row.Children.Add(name);
                DateTime when;
                string right = got && start > 1 && reached.TryGetValue(start, out when) ? When(when)
                    : got ? "LV " + start : "LV " + start;
                var r = Jersey(right, 18, got ? "White1" : "B.Muted", new Thickness(0), VerticalAlignment.Center);
                Grid.SetColumn(r, 2);
                row.Children.Add(r);
                rankBox.Children.Add(row);
            }
        }

        void BuildQuests(AppState s, DateTime today)
        {
            questBox.Children.Clear();
            questBox.Children.Add(Title("BOUNTIES", "New ones at 4 am"));
            var quests = GameRules.DailyQuests(s, today, TimeZoneInfo.Local);
            questCount = quests.Count;
            foreach (var q in quests) questBox.Children.Add(QuestRow(q));
            var week = GameRules.WeeklyQuest(s, today, TimeZoneInfo.Local);
            if (week != null)
            {
                questBox.Children.Add(Section("THIS WEEK"));
                questBox.Children.Add(QuestRow(week));
            }

            questBox.Children.Add(Section("SHOP"));
            var item = new Grid();
            item.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            item.ColumnDefinitions.Add(new ColumnDefinition());
            item.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var gem = Sprites.Img("gem", 3);
            gem.VerticalAlignment = VerticalAlignment.Center;
            item.Children.Add(gem);
            var text = new StackPanel { Margin = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(Jersey("STREAK FREEZE", 22, "White0", new Thickness(0), VerticalAlignment.Center));
            int have = s.Habits.Freezes;
            text.Children.Add(Body("Saves a 3+ day streak on a missed day. You hold " + have + " of " + HabitMath.MaxFreezes + ".", 12, "White1", new Thickness(0, 1, 0, 0)));
            Grid.SetColumn(text, 1);
            item.Children.Add(text);
            buy = new Button { Content = "BUY · " + Game.FreezePrice + " XP", Style = ThemeManager.Style("PillButton"), Height = 36, Padding = new Thickness(14, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
            bool full = have >= HabitMath.MaxFreezes, poor = s.Game.Balance < Game.FreezePrice;
            buy.IsEnabled = !full && !poor;
            ToolTipService.SetShowOnDisabled(buy, true);
            buy.ToolTip = full ? "You already hold the most freezes." : poor ? "You have " + N(s.Game.Balance) + " XP to spend." : "Spends XP; your level stays.";
            buy.Click += delegate
            {
                if (!ctl.BuyFreeze()) return;
                Sfx.Play(Sfx.Coin);
                Refresh();
            };
            Grid.SetColumn(buy, 2);
            item.Children.Add(buy);
            questBox.Children.Add(item);
        }

        FrameworkElement QuestRow(Quest q)
        {
            var row = new Grid { Margin = new Thickness(0, 4, 0, 6) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var box = new Border { Width = 21, Height = 21, BorderThickness = new Thickness(3), Margin = new Thickness(0, 2, 12, 0), VerticalAlignment = VerticalAlignment.Top };
            box.BorderBrush = Res(q.Done ? "Leaf3" : "White1");
            box.Background = Res(q.Done ? "Leaf3" : "B.N0");
            if (q.Done) box.Child = new PixelGlyph { Glyph = "check", FontSize = 10, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(box);

            var mid = new StackPanel();
            var text = Body(q.Text, 15, q.Done ? "B.Muted" : "White0", new Thickness(0));
            if (q.Done) text.TextDecorations = TextDecorations.Strikethrough;
            mid.Children.Add(text);
            var bar = new Grid { Height = 9, Margin = new Thickness(0, 5, 0, 0) };
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0, q.Progress), GridUnitType.Star) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0, q.Target - q.Progress), GridUnitType.Star) });
            bar.Background = Res("B.N0");
            var fill = new Border { Background = Res(q.Done ? "Leaf3" : "Gold4") };
            bar.Children.Add(fill);
            mid.Children.Add(bar);
            Grid.SetColumn(mid, 1);
            row.Children.Add(mid);

            var right = new StackPanel { Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Top };
            var pay = Jersey("+" + q.Xp + " XP", 22, q.Done ? "Leaf4" : "Gold4", new Thickness(0), VerticalAlignment.Top);
            pay.HorizontalAlignment = HorizontalAlignment.Right;
            right.Children.Add(pay);
            var count = Jersey(N(q.Progress) + " / " + N(q.Target), 17, "White1", new Thickness(0), VerticalAlignment.Top);
            count.HorizontalAlignment = HorizontalAlignment.Right;
            right.Children.Add(count);
            Grid.SetColumn(right, 2);
            row.Children.Add(right);
            return row;
        }

        void BuildShelf(List<Badge> badges)
        {
            shelf.Children.Clear();
            shelf.Children.Add(Title("TROPHY SHELF", earnedCount + " of " + badgeCount));
            var wrap = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            var order = new List<Badge>(badges.FindAll(b => b.IsEarned));
            order.AddRange(badges.FindAll(b => !b.IsEarned));
            foreach (var b in order) wrap.Children.Add(Tile(b));
            shelf.Children.Add(wrap);
        }

        FrameworkElement Tile(Badge b)
        {
            bool got = b.IsEarned;
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            var icon = HabitLook.Img(b.Icon, b.Color, 42);
            icon.VerticalAlignment = VerticalAlignment.Top;
            icon.Margin = new Thickness(0, 2, 12, 0);
            if (!got) icon.Opacity = 0.3;
            g.Children.Add(icon);
            var text = new StackPanel();
            text.Children.Add(Jersey(b.Name.ToUpperInvariant(), 22, got ? "Gold5" : "White1", new Thickness(0), VerticalAlignment.Top));
            text.Children.Add(Body(b.Text, 12, "White1", new Thickness(0, 1, 0, 4)));
            if (got) text.Children.Add(Jersey("EARNED " + When(b.Earned), 17, "Leaf4", new Thickness(0), VerticalAlignment.Top));
            else
            {
                var line = new Grid();
                line.ColumnDefinitions.Add(new ColumnDefinition());
                line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var bar = new Grid { Height = 9, VerticalAlignment = VerticalAlignment.Center, Background = Res("B.N0") };
                bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(b.Progress, GridUnitType.Star) });
                bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(b.Target - b.Progress, GridUnitType.Star) });
                bar.Children.Add(new Border { Background = Res("Gold3") });
                line.Children.Add(bar);
                var n = Jersey(N(b.Progress) + " / " + N(b.Target), 17, "White1", new Thickness(8, 0, 0, 0), VerticalAlignment.Center);
                Grid.SetColumn(n, 1);
                line.Children.Add(n);
                text.Children.Add(line);
            }
            Grid.SetColumn(text, 1);
            g.Children.Add(text);
            return new Border
            {
                Child = g, Width = 258, MinHeight = 96, Margin = new Thickness(0, 0, 12, 12), Padding = new Thickness(12, 10, 12, 10),
                Background = Res("B.Surface"), BorderThickness = new Thickness(3), BorderBrush = got ? Res("Gold3") : Brushes.Transparent,
                ToolTip = got ? b.Name + ", earned " + b.Earned.ToLocalTime().ToString("d MMMM yyyy", Inv) : b.Name + ": " + b.Progress + " of " + b.Target,
            };
        }

        // ---------- small parts ----------

        static PixelFrame Card(UIElement content, int column)
        {
            var f = new PixelFrame { Style = ThemeManager.Style("Card"), Child = content, Padding = new Thickness(20, 14, 20, 16), VerticalAlignment = VerticalAlignment.Top };
            Grid.SetColumn(f, column);
            return f;
        }

        static FrameworkElement Title(string text, string meta)
        {
            var g = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            g.Children.Add(new TextBlock { Text = text, Style = ThemeManager.Style("CardTitle") });
            if (meta != null) g.Children.Add(new TextBlock { Text = meta, Style = ThemeManager.Style("SectionMeta"), HorizontalAlignment = HorizontalAlignment.Right });
            return g;
        }

        static TextBlock Section(string text)
        {
            return new TextBlock { Text = text, Style = ThemeManager.Style("SectionLabel") };
        }

        static TextBlock Jersey(string text, double size, string brush, Thickness margin, VerticalAlignment v)
        {
            return new TextBlock { Text = text, FontFamily = (FontFamily)ThemeManager.Shared["Display"], FontSize = size, FontWeight = FontWeights.Normal, Foreground = Res(brush), Margin = margin, VerticalAlignment = v };
        }

        static TextBlock Big(string text)
        {
            var t = Jersey(text, 64, "White0", new Thickness(0, -10, 0, -6), VerticalAlignment.Bottom);
            t.Effect = (System.Windows.Media.Effects.Effect)ThemeManager.Shared["Hard"];
            return t;
        }

        static TextBlock Body(string text, double size, string brush, Thickness margin)
        {
            return new TextBlock { Text = text, FontSize = size, FontWeight = FontWeights.Bold, Foreground = Res(brush), Margin = margin, TextWrapping = TextWrapping.Wrap };
        }

        static PixelGlyph Glyph(string name, string brush)
        {
            return new PixelGlyph { Glyph = name, FontSize = 12, Foreground = Res(brush), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
        }

        static Brush Res(string key) { return (Brush)ThemeManager.Shared[key]; }
        static string N(int n) { return n.ToString("N0", Inv); }

        static string When(DateTime utc)
        {
            var local = utc.ToLocalTime();
            return local.ToString(local.Year == DateTime.Now.Year ? "d MMM" : "d MMM yyyy", Inv).ToUpperInvariant();
        }
    }
}
