using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Dailybolt
{
    // Small helpers so call sites read as "animate X to Y" instead of animation boilerplate.
    // Every helper animation moves in hard frames (about 22 a second), like a 16-bit sprite:
    // the ease still shapes where each frame lands, but nothing glides.
    static class Anim
    {
        public static readonly IEasingFunction Out = Frozen(new CubicEase { EasingMode = EasingMode.EaseOut });
        public static readonly IEasingFunction In = Frozen(new CubicEase { EasingMode = EasingMode.EaseIn });
        public static readonly IEasingFunction Spring = Frozen(new ExponentialEase { EasingMode = EasingMode.EaseOut, Exponent = 6 }); // fast settle, no overshoot
        public static readonly IEasingFunction SoftSpring = Frozen(new ExponentialEase { EasingMode = EasingMode.EaseOut, Exponent = 5 });
        public static readonly IEasingFunction InOut = Frozen(new SineEase { EasingMode = EasingMode.EaseInOut });

        public const double FrameMs = 45;

        // Snaps progress to n even frames, jumping straight to the first one.
        sealed class Stepped : IEasingFunction
        {
            readonly IEasingFunction inner;
            readonly int n;
            public Stepped(IEasingFunction inner, int n) { this.inner = inner; this.n = n; }
            public double Ease(double t)
            {
                double q = t >= 1 ? 1 : Math.Ceiling(t * n) / n;
                return inner == null ? q : inner.Ease(q);
            }
        }

        static IEasingFunction Frozen(EasingFunctionBase e)
        {
            e.Freeze();
            return e;
        }

        public static DoubleAnimation Make(double to, double ms, IEasingFunction ease, double delayMs)
        {
            var a = new DoubleAnimation(to, new Duration(TimeSpan.FromMilliseconds(ms)));
            a.EasingFunction = new Stepped(ease, (int)Math.Max(2, Math.Round(ms / FrameMs)));
            if (delayMs > 0) a.BeginTime = TimeSpan.FromMilliseconds(delayMs);
            return a;
        }

        public static void To(IAnimatable target, DependencyProperty prop, double to, double ms, IEasingFunction ease)
        {
            To(target, prop, to, ms, ease, 0, null);
        }

        public static void To(IAnimatable target, DependencyProperty prop, double to, double ms, IEasingFunction ease, double delayMs, Action done)
        {
            var a = Make(to, ms, ease, delayMs);
            if (done != null) a.Completed += delegate { done(); };
            target.BeginAnimation(prop, a);
        }

        public static void FromTo(IAnimatable target, DependencyProperty prop, double from, double to, double ms, IEasingFunction ease, double delayMs)
        {
            var a = Make(to, ms, ease, delayMs);
            a.From = from;
            // Pin the start value so nothing flashes during the BeginTime delay.
            target.BeginAnimation(prop, null);
            ((DependencyObject)target).SetValue(prop, from);
            target.BeginAnimation(prop, a);
        }

        public static void Scale(ScaleTransform st, double to, double ms, IEasingFunction ease)
        {
            To(st, ScaleTransform.ScaleXProperty, to, ms, ease);
            To(st, ScaleTransform.ScaleYProperty, to, ms, ease);
        }

        public static void Fade(UIElement el, double to, double ms)
        {
            To(el, UIElement.OpacityProperty, to, ms, Out);
        }

        // Stops any animation and pins the value.
        public static void Set(IAnimatable target, DependencyProperty prop, double value)
        {
            target.BeginAnimation(prop, null);
            ((DependencyObject)target).SetValue(prop, value);
        }

        // Grows/shrinks an element's height (via LayoutTransform) while fading it.
        public static void Reveal(FrameworkElement el, bool show, double ms)
        {
            var st = el.LayoutTransform as ScaleTransform;
            if (st == null || st.IsFrozen)
            {
                st = new ScaleTransform(1, show ? 0 : 1);
                el.LayoutTransform = st;
            }
            if (show)
            {
                if (el.Visibility != Visibility.Visible)
                {
                    Set(st, ScaleTransform.ScaleYProperty, 0);
                    Set(el, UIElement.OpacityProperty, 0);
                    el.Visibility = Visibility.Visible;
                }
                To(st, ScaleTransform.ScaleYProperty, 1, ms, Out);
                To(el, UIElement.OpacityProperty, 1, ms, Out, ms * 0.3, null);
            }
            else
            {
                if (el.Visibility != Visibility.Visible) return;
                To(el, UIElement.OpacityProperty, 0, ms * 0.6, Out);
                To(st, ScaleTransform.ScaleYProperty, 0, ms, Out, 0, delegate
                {
                    if (st.ScaleY < 0.01) el.Visibility = Visibility.Collapsed;
                });
            }
        }
    }
}
