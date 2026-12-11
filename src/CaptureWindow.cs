using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using K = Dailybolt.PageKit;

namespace Dailybolt
{
    // Ctrl+Alt+Space from anywhere: a small box near the mouse. Enter adds a task (with the
    // usual #tag !prio @date), "n: ..." saves a note, "h: name" checks in a habit. Esc or
    // clicking away closes it.
    sealed class CaptureWindow : Window
    {
        const string Hint = "Task   ·   n: note   ·   h: habit check-in   ·   Esc";
        readonly Controller ctl;
        readonly TextBox box = new TextBox();
        readonly TextBlock hint = K.Body(Hint, 12, "White1");
        readonly TextBlock placeholder = K.Body("Add a task, n: note or h: habit", 15, "B.Muted");
        readonly DispatcherTimer closeSoon = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };

        public CaptureWindow(Controller controller)
        {
            ctl = controller;
            ThemeManager.Attach(Resources);
            Title = "Dailybolt quick capture";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            SizeToContent = SizeToContent.Height;
            Width = 460;
            Background = Brushes.Transparent;
            AllowsTransparency = true;
            FontFamily = (FontFamily)ThemeManager.Shared["Body"];
            FontWeight = FontWeights.Bold;

            box.Style = ThemeManager.Style("Field");
            box.Height = 42;
            box.FontSize = 15;
            box.Padding = new Thickness(6, 0, 6, 0);
            box.VerticalContentAlignment = VerticalAlignment.Center;
            box.MaxLength = 500;
            box.SetResourceReference(TextBox.BackgroundProperty, "B.Surface");
            box.TextChanged += delegate
            {
                placeholder.Visibility = box.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
                if (hint.Text != Hint) { hint.Text = Hint; K.Paint(hint, TextBlock.ForegroundProperty, "White1"); }
            };
            box.PreviewKeyDown += OnKey;
            placeholder.Margin = new Thickness(12, 0, 0, 0);
            placeholder.VerticalAlignment = VerticalAlignment.Center;
            placeholder.IsHitTestVisible = false;
            var field = new Grid();
            field.Children.Add(box);
            field.Children.Add(placeholder);

            var title = K.Jersey("QUICK CAPTURE", 22, "Gold4");
            title.Margin = new Thickness(0, 0, 0, 6);
            hint.Margin = new Thickness(0, 8, 0, 0);
            var stack = new StackPanel();
            stack.Children.Add(title);
            stack.Children.Add(field);
            stack.Children.Add(hint);
            var frame = new PixelFrame { Style = ThemeManager.Style("Card"), Child = stack, Padding = new Thickness(16, 10, 16, 12), Margin = new Thickness(6) };
            Content = frame;

            Deactivated += delegate { if (IsVisible) Hide(); };
            closeSoon.Tick += delegate { closeSoon.Stop(); Hide(); };
        }

        public string HintText { get { return hint.Text; } }
        public string Text { get { return box.Text; } set { box.Text = value; } }

        // Shows beside the mouse, kept on the screen it's on.
        public void Popup()
        {
            closeSoon.Stop();
            box.Text = "";
            var p = Native.Cursor();
            var work = Native.WorkAreaFor(new Core.RectI(p.X, p.Y, 1, 1));
            if (PresentationSource.FromVisual(this) == null) { Left = -10000; Top = -10000; Show(); }
            double scale = PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11;
            double w = ActualWidth > 0 ? ActualWidth : Width, h = ActualHeight > 0 ? ActualHeight : 130;
            double x = p.X / scale + 12, y = p.Y / scale + 12;
            x = Math.Min(x, (work.X + work.W) / scale - w - 8);
            y = Math.Min(y, (work.Y + work.H) / scale - h - 8);
            Left = Math.Max(work.X / scale + 8, x);
            Top = Math.Max(work.Y / scale + 8, y);
            Show();
            Activate();
            Native.ForceForeground(new WindowInteropHelper(this).Handle);
            box.Focus();
            Keyboard.Focus(box);
        }

        void OnKey(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) { Hide(); e.Handled = true; return; }
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            Submit();
        }

        internal void Submit()
        {
            string result = ctl.CaptureText(box.Text);
            if (result == null) return;
            bool failed = result.StartsWith("!");
            hint.Text = failed ? result.Substring(1) : result;
            K.Paint(hint, TextBlock.ForegroundProperty, failed ? "Ruby3" : "Leaf4");
            if (failed) { Sfx.Play(Sfx.Confirm); return; }
            Sfx.Play(Sfx.Tick);
            box.Text = "";
            hint.Text = result; // the TextChanged reset above put the hint back
            K.Paint(hint, TextBlock.ForegroundProperty, "Leaf4");
            closeSoon.Start();
        }
    }
}
