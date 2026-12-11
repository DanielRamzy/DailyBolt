using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Dailybolt.Core;

namespace Dailybolt
{
    // A two-digit number field with up/down arrows, wheel and arrow-key support. Wraps around.
    sealed class Stepper : StackPanel
    {
        readonly TextBox box;
        readonly ScaleTransform bump = new ScaleTransform();
        readonly int max;
        int value;
        bool syncing;

        public event Action Changed;
        public event Action Submitted;

        public Stepper(string unit, int max, int initial)
        {
            this.max = max;
            var arrowStyle = ThemeManager.Style("IconButton");

            var up = new Button { Style = arrowStyle, Content = "", Width = 48, Height = 20, FontSize = 9 };
            up.Click += delegate { Step(1); };

            box = new TextBox
            {
                Style = ThemeManager.Style("Field"),
                Width = 48,
                Height = 38,
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                TextAlignment = TextAlignment.Center,
                MaxLength = 2,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = bump,
            };
            box.SetResourceReference(Control.BackgroundProperty, "B.Surface");
            InputMethod.SetIsInputMethodEnabled(box, false);
            box.PreviewTextInput += delegate(object s, TextCompositionEventArgs e)
            {
                foreach (char c in e.Text) if (c < '0' || c > '9') { e.Handled = true; break; }
            };
            DataObject.AddPastingHandler(box, delegate(object s, DataObjectPastingEventArgs e) { e.CancelCommand(); });
            box.TextChanged += delegate
            {
                if (syncing) return;
                value = TimeFormat.ParsePart(box.Text, max);
                Raise(Changed);
            };
            box.GotKeyboardFocus += delegate { box.SelectAll(); };
            box.LostKeyboardFocus += delegate { Sync(); };
            box.PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Up) { Step(1); e.Handled = true; }
                else if (e.Key == Key.Down) { Step(-1); e.Handled = true; }
                else if (e.Key == Key.Enter) { Sync(); Raise(Submitted); e.Handled = true; }
            };

            var down = new Button { Style = arrowStyle, Content = "", Width = 48, Height = 20, FontSize = 9 };
            down.Click += delegate { Step(-1); };

            var label = new TextBlock { Text = unit, FontSize = 10.5, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 1, 0, 0) };
            label.SetResourceReference(TextBlock.ForegroundProperty, "B.Muted");

            Children.Add(up);
            Children.Add(box);
            Children.Add(down);
            Children.Add(label);
            Background = Brushes.Transparent;
            MouseWheel += delegate(object s, MouseWheelEventArgs e)
            {
                Step(e.Delta > 0 ? 1 : -1);
                e.Handled = true;
            };

            Value = initial;
        }

        public int Value
        {
            get { return value; }
            set
            {
                this.value = TimeFormat.ClampPart(value, max);
                Sync();
            }
        }

        void Step(int delta)
        {
            value = ((value + delta) % (max + 1) + max + 1) % (max + 1);
            Sync();
            Anim.FromTo(bump, ScaleTransform.ScaleXProperty, 1.12, 1, 260, Anim.Spring, 0);
            Anim.FromTo(bump, ScaleTransform.ScaleYProperty, 1.12, 1, 260, Anim.Spring, 0);
            Raise(Changed);
        }

        void Sync()
        {
            syncing = true;
            box.Text = value.ToString("00", CultureInfo.InvariantCulture);
            syncing = false;
        }

        void Raise(Action a)
        {
            if (a != null) a();
        }
    }
}
