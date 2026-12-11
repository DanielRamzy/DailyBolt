using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace Dailybolt
{
    sealed class MenuEntry
    {
        public string Glyph;
        public string Text;
        public Action Act;
        public bool Danger;

        public MenuEntry(string glyph, string text, Action act)
        {
            Glyph = glyph;
            Text = text;
            Act = act;
        }

        public static readonly MenuEntry Separator = new MenuEntry(null, null, null);
    }

    // A rounded, animated popup menu (WPF's ContextMenu can't do transparent corners reliably).
    static class MiniMenu
    {
        static Popup current;

        public static bool IsOpen { get { return current != null && current.IsOpen; } }

        public static void Show(UIElement target, params MenuEntry[] entries)
        {
            Close();
            var popup = new Popup
            {
                AllowsTransparency = true,
                StaysOpen = false,
                Placement = PlacementMode.MousePoint,
                PlacementTarget = target,
                PopupAnimation = PopupAnimation.None,
            };

            var list = new StackPanel();
            foreach (var entry in entries)
            {
                if (entry == MenuEntry.Separator)
                {
                    list.Children.Add(new Border { Height = 3, Margin = new Thickness(6, 4, 6, 4), Background = ThemeManager.Brush("B.N0") });
                    continue;
                }
                var row = new Grid();
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
                row.ColumnDefinitions.Add(new ColumnDefinition());
                var glyph = new PixelGlyph
                {
                    Glyph = entry.Glyph,
                    FontSize = 13,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = ThemeManager.Brush(entry.Danger ? "B.Danger" : "B.Muted"),
                };
                var text = new TextBlock { Text = entry.Text, VerticalAlignment = VerticalAlignment.Center };
                if (entry.Danger) text.Foreground = ThemeManager.Brush("B.Danger");
                Grid.SetColumn(text, 1);
                row.Children.Add(glyph);
                row.Children.Add(text);

                var button = new Button { Content = row, Style = ThemeManager.Style("MenuRow") };
                var act = entry.Act;
                button.Click += delegate
                {
                    popup.IsOpen = false;
                    if (act != null) button.Dispatcher.BeginInvoke(act);
                };
                list.Children.Add(button);
            }

            // A small pixel window; it opens in two hard frames (a squashed one, then full size).
            var card = new PixelFrame { Child = list, Margin = new Thickness(12), RenderTransformOrigin = new Point(0, 0) };
            ThemeManager.Attach(card.Resources); // popups have no window to inherit the live brushes from
            card.Style = ThemeManager.Style("Card");
            card.Padding = new Thickness(6);
            TextElement.SetFontFamily(card, (FontFamily)ThemeManager.Shared["Body"]);
            TextElement.SetFontWeight(card, FontWeights.Bold);
            TextOptions.SetTextRenderingMode(card, TextRenderingMode.Aliased);
            var scale = new ScaleTransform(1, 0.5);
            card.RenderTransform = scale;
            popup.Child = card;
            popup.HorizontalOffset = -12;
            popup.VerticalOffset = -12;
            popup.Closed += delegate { if (current == popup) current = null; };

            current = popup;
            popup.IsOpen = true;
            Anim.To(scale, ScaleTransform.ScaleYProperty, 1, 90, null);
        }

        public static void Close()
        {
            if (current != null) current.IsOpen = false;
            current = null;
        }
    }
}
