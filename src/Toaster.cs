using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Dailybolt.Core;

namespace Dailybolt
{
    sealed class CardSpec
    {
        public string Title, Body, Icon = "flame", Primary, Secondary;
        public Brush Color, Soft;
        public int ColorIndex;
        public Action OnPrimary, OnSecondary;
        public int AutoCloseSeconds; // 0 = stays until acted on
        public long Key;             // e.g. the habit id, so a reminder isn't queued twice
    }

    // Small cards that slide in beside the dot (habit reminders, freeze notices), one at a time.
    sealed class Toaster
    {
        readonly Controller ctl;
        readonly Queue<CardSpec> queue = new Queue<CardSpec>();
        readonly DispatcherTimer autoClose = new DispatcherTimer();
        Window window;
        PixelFrame card;
        TranslateTransform slide;
        CardSpec current;

        public Toaster(Controller controller)
        {
            ctl = controller;
            autoClose.Tick += delegate { Close(); };
        }

        public bool IsShowing { get { return current != null; } }
        public CardSpec Current { get { return current; } }
        public int Pending { get { return queue.Count; } }
        public Window Window { get { return window; } }

        public void Show(CardSpec spec)
        {
            if (current != null && current.Key != 0 && current.Key == spec.Key) return;
            foreach (var q in queue) if (q.Key != 0 && q.Key == spec.Key) return;
            queue.Enqueue(spec);
            if (current == null) Next();
        }

        // Drops a reminder that no longer applies (e.g. the habit was checked in elsewhere).
        public void Withdraw(long key)
        {
            if (key == 0) return;
            var keep = new List<CardSpec>(queue);
            queue.Clear();
            foreach (var q in keep) if (q.Key != key) queue.Enqueue(q);
            if (current != null && current.Key == key) Close();
        }

        void Next()
        {
            if (queue.Count == 0) { current = null; ctl.OnToastsIdle(); return; }
            current = queue.Dequeue();
            Ensure();
            card.Child = Build(current);
            Place();
            window.Show();
            Native.BringToTop(new WindowInteropHelper(window).Handle);
            Anim.FromTo(card, UIElement.OpacityProperty, 0, 1, 180, Anim.Out, 0);
            Anim.FromTo(slide, TranslateTransform.XProperty, slide.X >= 0 ? 18 : -18, 0, 380, Anim.SoftSpring, 0);
            autoClose.Stop();
            if (current.AutoCloseSeconds > 0)
            {
                autoClose.Interval = TimeSpan.FromSeconds(current.AutoCloseSeconds);
                autoClose.Start();
            }
        }

        void Close()
        {
            autoClose.Stop();
            var spec = current;
            if (spec == null) return;
            Anim.To(card, UIElement.OpacityProperty, 0, 150, Anim.Out, 0, delegate
            {
                if (current != spec) return;
                window.Hide();
                current = null;
                Next();
            });
        }

        void Ensure()
        {
            if (window != null) return;
            window = new Window
            {
                WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = null, Topmost = true,
                ShowInTaskbar = false, ShowActivated = false, ResizeMode = ResizeMode.NoResize,
                SizeToContent = SizeToContent.WidthAndHeight, FontSize = 14, FontWeight = FontWeights.Bold,
                Title = "Dailybolt",
            };
            ThemeManager.Attach(window.Resources);
            window.FontFamily = (FontFamily)ThemeManager.Shared["Body"];
            window.SetResourceReference(Control.ForegroundProperty, "B.Text");
            TextOptions.SetTextRenderingMode(window, TextRenderingMode.Grayscale);
            window.SourceInitialized += delegate
            {
                var src = HwndSource.FromHwnd(new WindowInteropHelper(window).Handle);
                Native.AddExStyle(src.Handle, Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE);
                src.CompositionTarget.RenderMode = RenderMode.SoftwareOnly; // small layered window, like the dot
            };
            slide = new TranslateTransform();
            // The same slate window as the dashboard's banners (outline, white line, bevel, hard drop shadow).
            card = new PixelFrame { Style = ThemeManager.Style("Card"), Width = 336, Padding = new Thickness(12, 10, 8, 12), Margin = new Thickness(8, 8, 14, 14), RenderTransform = slide };
            var root = new Grid();
            root.Children.Add(card);
            window.Content = root;
        }

        FrameworkElement Build(CardSpec spec)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var badge = new PixelFrame { Style = ThemeManager.Style("Well"), Width = 48, Height = 48, Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Top };
            badge.Child = HabitLook.Img(spec.Icon, spec.ColorIndex, 42);
            g.Children.Add(badge);

            var text = new StackPanel { Margin = new Thickness(12, 1, 4, 0) };
            text.Children.Add(new TextBlock { Text = (spec.Title ?? "").ToUpperInvariant(), FontFamily = (FontFamily)ThemeManager.Shared["Display"], FontWeight = FontWeights.Normal,
                                              FontSize = 25, Foreground = (Brush)ThemeManager.Shared["Gold4"], TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, -4, 0, 0) });
            var body = new TextBlock { Text = spec.Body, FontSize = 13, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) };
            body.SetResourceReference(TextBlock.ForegroundProperty, "B.Text");
            text.Children.Add(body);
            TextShade.Add(body);
            if (spec.Primary != null || spec.Secondary != null)
            {
                var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
                if (spec.Primary != null)
                {
                    var p = new Button { Content = spec.Primary.ToUpperInvariant(), Style = ThemeManager.Style("PillButton"), Height = 30, Padding = new Thickness(12, 0, 12, 0), Margin = new Thickness(0, 0, 6, 0) };
                    p.Click += delegate { if (spec.OnPrimary != null) spec.OnPrimary(); Close(); };
                    buttons.Children.Add(p);
                }
                if (spec.Secondary != null)
                {
                    var s = new Button { Content = spec.Secondary.ToUpperInvariant(), Style = ThemeManager.Style("ChipButton"), Height = 30, Padding = new Thickness(12, 0, 12, 0) };
                    s.Click += delegate { if (spec.OnSecondary != null) spec.OnSecondary(); Close(); };
                    buttons.Children.Add(s);
                }
                text.Children.Add(buttons);
            }
            Grid.SetColumn(text, 1);
            g.Children.Add(text);

            var x = new Button { Style = ThemeManager.Style("IconButton"), Content = Sprites.Img("cross", 2), Width = 30, Height = 30, VerticalAlignment = VerticalAlignment.Top, ToolTip = "Dismiss" };
            x.Click += delegate { Close(); };
            Grid.SetColumn(x, 2);
            g.Children.Add(x);
            return g;
        }

        // Beside the dot, on the side facing the middle of the screen, kept on screen.
        void Place()
        {
            window.UpdateLayout();
            var dot = ctl.Dot.DotRect;
            var work = Native.WorkAreaFor(dot);
            double s = ctl.Dot.Scale;
            int w = (int)Math.Ceiling(window.ActualWidth * s), h = (int)Math.Ceiling(window.ActualHeight * s);
            if (w <= 0) { window.Show(); window.UpdateLayout(); w = (int)Math.Ceiling(window.ActualWidth * s); h = (int)Math.Ceiling(window.ActualHeight * s); }
            bool left = dot.CenterX > work.CenterX;
            int x = left ? dot.X - w + (int)(6 * s) : dot.Right - (int)(6 * s);
            int y = (int)(dot.CenterY - h / 2.0);
            var r = Core.Geometry.KeepInside(new RectI(x, y, w, h), work, 0);
            window.Left = r.X / s;
            window.Top = r.Y / s;
            slide.X = left ? 1 : -1; // remembers the side for the entrance
        }
    }
}
