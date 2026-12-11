using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Dailybolt
{
    // Small builders shared by the code-built pages (Focus, Stats): windows, titles and the two
    // type roles, with theme brushes bound live so a window-colour change repaints them.
    static class PageKit
    {
        public static PixelFrame Card(UIElement content)
        {
            return new PixelFrame { Style = ThemeManager.Style("Card"), Child = content, Padding = new Thickness(20, 14, 20, 16), VerticalAlignment = VerticalAlignment.Top };
        }

        public static FrameworkElement Title(string text, string meta)
        {
            var g = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            g.Children.Add(new TextBlock { Text = text, Style = ThemeManager.Style("CardTitle") });
            if (meta != null) g.Children.Add(new TextBlock { Text = meta, Style = ThemeManager.Style("SectionMeta"), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center });
            return g;
        }

        public static TextBlock Section(string text)
        {
            return new TextBlock { Text = text, Style = ThemeManager.Style("SectionLabel") };
        }

        // Jersey 10: numbers, labels, keys.
        public static TextBlock Jersey(string text, double size, string brush)
        {
            var t = new TextBlock { Text = text, FontFamily = (FontFamily)ThemeManager.Shared["Display"], FontSize = size, FontWeight = FontWeights.Normal };
            Paint(t, TextBlock.ForegroundProperty, brush);
            return t;
        }

        // DotGothic16 Bold: sentences.
        public static TextBlock Body(string text, double size, string brush)
        {
            var t = new TextBlock { Text = text, FontSize = size, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap };
            Paint(t, TextBlock.ForegroundProperty, brush);
            return t;
        }

        public static void Paint(DependencyObject d, DependencyProperty p, string key)
        {
            if (key.StartsWith("B.")) ((FrameworkElement)d).SetResourceReference(p, key);
            else d.SetValue(p, ThemeManager.Shared[key]);
        }

        public static Border Box(string fill)
        {
            var b = new Border();
            Paint(b, Border.BackgroundProperty, fill);
            return b;
        }

        public static Button Key(string text, string style, Action click)
        {
            var b = new Button { Content = text, Style = ThemeManager.Style(style), Height = 36, Padding = new Thickness(14, 0, 14, 0), Margin = new Thickness(0, 0, 8, 0) };
            b.Click += delegate { click(); };
            return b;
        }

        // A row of segment keys; `on` gets the index picked.
        public static FrameworkElement Segments(string group, string[] names, int selected, Action<int> on)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            for (int i = 0; i < names.Length; i++)
            {
                int v = i;
                var rb = new RadioButton { Style = ThemeManager.Style("Segment"), GroupName = group, Content = names[i], Margin = new Thickness(0, 0, 3, 0), IsChecked = i == selected };
                rb.Checked += delegate { Sfx.Play(Sfx.Confirm); on(v); };
                row.Children.Add(rb);
            }
            return row;
        }

        public static Grid Columns(params double[] widths)
        {
            var g = new Grid();
            foreach (var w in widths)
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = w < 0 ? GridLength.Auto : w == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(w) });
            return g;
        }

        public static T At<T>(T e, int column) where T : UIElement
        {
            Grid.SetColumn(e, column);
            return e;
        }

        // The header every page shares: a big title and a muted line under it.
        public static Grid Page(string title, TextBlock summary, FrameworkElement right, UIElement body)
        {
            var head = new Grid();
            var left = new StackPanel();
            var t = new TextBlock { Text = title, Style = ThemeManager.Style("CardTitle"), FontSize = 54 };
            t.SetValue(TextBlock.ForegroundProperty, ThemeManager.Shared["White0"]);
            left.Children.Add(t);
            summary.Margin = new Thickness(1, 2, 0, 0);
            left.Children.Add(summary);
            head.Children.Add(left);
            if (right != null) { right.HorizontalAlignment = HorizontalAlignment.Right; right.VerticalAlignment = VerticalAlignment.Bottom; head.Children.Add(right); }

            var scroll = new ScrollViewer { Style = ThemeManager.Style("ThinScroll"), Content = body, Margin = new Thickness(0, 20, 0, 0) };
            var root = new Grid { Margin = new Thickness(36, 0, 36, 24) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition());
            Grid.SetRow(scroll, 1);
            root.Children.Add(head);
            root.Children.Add(scroll);
            return root;
        }
    }
}
