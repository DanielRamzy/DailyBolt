using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Dailybolt.Core;

namespace Dailybolt
{
    // One habit in the party: sprite icon in a sunken tile, name and schedule, the last 14 days
    // as framed bevelled tiles (green done, ice freeze, red missed, empty rest; today framed gold),
    // the streak with a pixel flame, and the check-in box.
    sealed class HabitRow : Grid
    {
        // Sprites drawn for these icon keys; the rest use the line icon drawn with hard edges.
        static readonly string[,] spriteFor = { { "flame", "flame" }, { "book", "book" }, { "dumbbell", "dumbbell" }, { "droplet", "drop" },
                                                { "leaf", "leaf" }, { "coin", "coin" }, { "star", "star" }, { "bolt", "bolt" } };

        readonly PixelFrame hover, selection, tile;
        readonly Image sprite, flame;
        readonly TextBlock name, sub, streakText;
        readonly StackPanel days;
        readonly Grid check;
        readonly PixelCheck box;
        bool bound, isChecked, isSelected;

        public event Action<HabitRow> CheckRequested, Selected;

        // Finds a habit by id (for the "after Coffee" stacking note); set by the controller.
        internal static Func<long, Habit> Lookup;

        public HabitRow()
        {
            Margin = new Thickness(0);
            Background = Brushes.Transparent;
            Cursor = Cursors.Hand;

            hover = new PixelFrame { Steps = 0, Fill = new SolidColorBrush(Color.FromArgb(0x1F, 0xA8, 0xAE, 0xBC)), Visibility = Visibility.Hidden };
            selection = new PixelFrame { Steps = 1, Visibility = Visibility.Hidden };
            selection.Outline = (Brush)ThemeManager.Shared["Gold4"];
            selection.SetResourceReference(PixelFrame.FillProperty, "B.Hover");
            Children.Add(hover);
            Children.Add(selection);
            var rule = new Border { Height = 3, VerticalAlignment = VerticalAlignment.Bottom, IsHitTestVisible = false };
            rule.SetResourceReference(Border.BackgroundProperty, "B.Rule");
            Children.Add(rule);

            var content = new Grid { Margin = new Thickness(6, 8, 6, 9) };
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            content.ColumnDefinitions.Add(new ColumnDefinition());
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Children.Add(content);

            tile = new PixelFrame { Steps = 0, Width = 48, Height = 48, VerticalAlignment = VerticalAlignment.Center };
            tile.Light = (Brush)ThemeManager.Shared["Black"];
            tile.SetResourceReference(PixelFrame.FillProperty, "B.Surface");
            tile.SetResourceReference(PixelFrame.ShadeProperty, "B.Card");
            var tileInner = new Grid();
            sprite = new Image { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            tileInner.Children.Add(sprite);
            tile.Child = tileInner;
            content.Children.Add(tile);

            var text = new StackPanel { Margin = new Thickness(12, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            name = new TextBlock { FontSize = 16, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis };
            sub = new TextBlock { FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis };
            sub.Foreground = (Brush)ThemeManager.Shared["White1"];
            days = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
            text.Children.Add(name);
            TextShade.Add(name);
            text.Children.Add(sub);
            text.Children.Add(days);
            Grid.SetColumn(text, 1);
            text.SizeChanged += delegate { FitDays(); };
            content.Children.Add(text);

            var streak = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, ToolTip = "Current streak", MinWidth = 60 };
            flame = Sprites.Img("flame", 2);
            flame.VerticalAlignment = VerticalAlignment.Center;
            streakText = new TextBlock { FontFamily = (FontFamily)ThemeManager.Shared["Display"], FontSize = 32, Margin = new Thickness(5, 0, 0, 3), VerticalAlignment = VerticalAlignment.Center, Effect = (System.Windows.Media.Effects.Effect)ThemeManager.Shared["Hard"] };
            streak.Children.Add(flame);
            streak.Children.Add(streakText);
            Grid.SetColumn(streak, 2);
            content.Children.Add(streak);

            check = new Grid { Width = 30, Height = 30, Margin = new Thickness(10, 0, 3, 0), Background = Brushes.Transparent, VerticalAlignment = VerticalAlignment.Center };
            box = new PixelCheck(30, 3);
            check.Children.Add(box);
            Grid.SetColumn(check, 3);
            content.Children.Add(check);

            check.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                var h = CheckRequested;
                if (h != null) h(this);
            };
            check.MouseEnter += delegate { box.Hot = true; };
            check.MouseLeave += delegate { box.Hot = false; };
            MouseEnter += delegate { hover.Visibility = Visibility.Visible; };
            MouseLeave += delegate { hover.Visibility = Visibility.Hidden; };
            MouseLeftButtonUp += delegate
            {
                var h = Selected;
                if (h != null) h(this);
            };
        }

        public long Id { get; private set; }
        public bool IsChecked { get { return isChecked; } }
        public FrameworkElement CheckButton { get { return check; } }
        public string StreakLabel { get { return streakText.Text; } }
        public int DayTiles { get { return days.Children.Count; } }

        public bool IsSelected
        {
            get { return isSelected; }
            set
            {
                if (value == isSelected) return;
                isSelected = value;
                selection.Visibility = value ? Visibility.Visible : Visibility.Hidden;
            }
        }

        internal static string SpriteFor(string key)
        {
            for (int i = 0; i < spriteFor.GetLength(0); i++) if (spriteFor[i, 0] == key) return spriteFor[i, 1];
            return null;
        }

        public void Bind(Habit h, DateTime today)
        {
            Id = h.Id;
            HabitLook.Show(sprite, h.Icon, h.Color, 42);
            name.Text = h.Name;
            Opacity = h.Archived ? 0.55 : 1;

            int streak = HabitMath.Current(h, today);
            streakText.Text = streak.ToString(CultureInfo.InvariantCulture) + (h.CountsInWeeks ? "w" : "");
            Sprites.Set(flame, streak > 0 ? "flame" : "flameOut", 2);
            if (streak > 0) streakText.Foreground = (Brush)ThemeManager.Shared["Fire4"];
            else streakText.SetResourceReference(TextBlock.ForegroundProperty, "B.Muted");

            string schedule = HabitMath.ScheduleText(h);
            var anchor = h.After != 0 && Lookup != null ? Lookup(h.After) : null;
            if (anchor != null && !anchor.Archived) schedule += " · after " + anchor.Name;
            if (h.CountsInWeeks)
            {
                int done = HabitMath.ChecksInWeek(h, HabitMath.WeekStart(today));
                sub.Text = Math.Min(done, h.TimesPerWeek) + " of " + h.TimesPerWeek + " this week";
            }
            else if (!h.IsDue(today) && !h.Checks.Contains(today)) sub.Text = schedule + " · day off";
            else sub.Text = schedule;

            ShowDays(h, today);
            bool now = h.Checks.Contains(today);
            check.ToolTip = now ? "Done today (click to undo)" : "Check in for today";
            if (!bound || now != isChecked)
            {
                isChecked = now;
                box.SetOn(now, bound);
            }
            bound = true;
        }

        // The last 14 days, oldest first. Days before the habit existed are left out. Days before the habit existed are left out.
        void ShowDays(Habit h, DateTime today)
        {
            days.Children.Clear();
            for (int i = 13; i >= 0; i--)
            {
                var d = today.AddDays(-i);
                if (d < h.Created) continue;
                string kind, tip;
                if (h.Checks.Contains(d)) { kind = "d"; tip = "Done"; }
                else if (h.Freezes.Contains(d)) { kind = "f"; tip = "Freeze used"; }
                else if (i > 0 && !h.CountsInWeeks && h.IsDue(d)) { kind = "x"; tip = "Missed"; }
                else { kind = ""; tip = i == 0 ? "Not yet" : "Rest day"; }
                var t = new PixelFrame { Width = 16, Height = 16, Steps = 0, Margin = new Thickness(0, 0, 2, 0) };
                t.Outline = (Brush)ThemeManager.Shared[i == 0 ? "Gold4" : "Black"];
                if (kind == "d") { t.Fill = Brush("Leaf3"); t.Light = Brush("Leaf5"); t.Shade = Brush("Leaf2"); }
                else if (kind == "f") { t.Fill = Brush("Ice3"); t.Light = Brush("Ice5"); t.Shade = Brush("Ice2"); }
                else if (kind == "x") { t.Fill = Brush("Ruby2"); t.Light = Brush("Ruby3"); t.Shade = Brush("Ruby1"); }
                else { t.SetResourceReference(PixelFrame.FillProperty, "B.Deep"); t.SetResourceReference(PixelFrame.LightProperty, "B.Surface"); }
                t.ToolTip = (i == 0 ? "Today" : i == 1 ? "Yesterday" : i + " days ago") + ": " + tip;
                days.Children.Add(t);
            }
            FitDays();
        }

        // A narrow row drops the oldest days first, so today always shows.
        void FitDays()
        {
            int fit = Math.Max(1, (int)(days.Parent is FrameworkElement ? ((FrameworkElement)days.Parent).ActualWidth / 18 : 14));
            int n = days.Children.Count;
            for (int i = 0; i < n; i++) days.Children[i].Visibility = i >= n - fit ? Visibility.Visible : Visibility.Collapsed;
        }

        static Brush Brush(string key) { return (Brush)ThemeManager.Shared[key]; }
    }
}
