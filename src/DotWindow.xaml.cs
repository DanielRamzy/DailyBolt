using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Dailybolt.Core;

namespace Dailybolt
{
    struct DotView
    {
        public bool Expanded, Alarm, TimerOn, Paused;
        public Edges Tuck;        // edge the dot is half-hidden past, if any
        public string TimerText;
        public double Fraction;
        public int Remaining;
    }

    public partial class DotWindow : Window
    {
        struct Sample { public double T; public int X, Y; }

        readonly Controller ctl;
        IntPtr hwnd;
        double scale = 1;
        int diameter = 44;

        // Dragging is done by hand with SetWindowPos so it tracks the cursor 1:1 with no layout work.
        bool pressed, dragging, hovering;
        Native.POINT pressCursor;
        RectI pressWindow;
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly List<Sample> samples = new List<Sample>();

        bool moving;
        RectI moveFrom;
        int moveToX, moveToY;
        double moveStart, moveMs;
        Action moveDone;

        string mode = "";
        string countText;
        double fadeTarget = -1, lastFraction = -1;
        bool alarmOn;

        internal DotWindow(Controller controller)
        {
            ThemeManager.Attach(Resources);
            InitializeComponent();
            ctl = controller;
            SourceInitialized += OnSourceInitialized;
            Dot.MouseLeftButtonDown += OnDown;
            Dot.MouseMove += OnMove;
            Dot.MouseLeftButtonUp += OnUp;
            Dot.LostMouseCapture += OnLostCapture;
            Dot.MouseEnter += delegate { SetHover(true); };
            Dot.MouseLeave += delegate { if (!pressed) SetHover(false); };
            Dot.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                ctl.ShowDotMenu(Dot);
            };
        }

        public IntPtr Handle { get { return hwnd; } }
        public double Scale { get { return scale; } }
        public bool IsDragging { get { return dragging; } }
        public bool IsHovering { get { return hovering; } }
        public int DotPx { get { return (int)Math.Round(diameter * scale); } }
        public string LabelText { get { return Label.Text; } }
        public double CurrentOpacity { get { return Root.Opacity; } }
        public double TargetOpacity { get { return fadeTarget; } }
        public Color BodyColor { get { return ((SolidColorBrush)Body.Fill).Color; } }
        public double FaceOffsetX { get { return FaceShift.X; } }

        public RectI DotRect
        {
            get
            {
                var w = Native.WindowRect(hwnd);
                int d = DotPx;
                return new RectI(w.X + (w.W - d) / 2, w.Y + (w.H - d) / 2, d, d);
            }
        }

        public void InitHandle()
        {
            new WindowInteropHelper(this).EnsureHandle();
        }

        void OnSourceInitialized(object sender, EventArgs e)
        {
            hwnd = new WindowInteropHelper(this).Handle;
            // Tool window: no taskbar/Alt+Tab entry. No-activate: clicking the dot never steals focus.
            Native.AddExStyle(hwnd, Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE);
            var source = HwndSource.FromHwnd(hwnd);
            scale = source.CompositionTarget.TransformToDevice.M11;
            // The dot is tiny and dragging only moves it, never repaints it, so the CPU renderer
            // is plenty, and it appears at launch without waiting for Direct3D to start up.
            if (Environment.GetEnvironmentVariable("DAILYBOLT_RENDER") != "hardware")
                source.CompositionTarget.RenderMode = RenderMode.SoftwareOnly;
            source.AddHook(WndProc);
        }

        IntPtr WndProc(IntPtr h, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == 0x0218 /* WM_POWERBROADCAST */ && wParam.ToInt64() == 0x12 /* PBT_APMRESUMEAUTOMATIC */)
            {
                ctl.OnNewDay(); // the PC slept: the day may have rolled over meanwhile
                return IntPtr.Zero;
            }
            if (msg == Native.WM_MOUSEACTIVATE)
            {
                handled = true;
                return new IntPtr(Native.MA_NOACTIVATE);
            }
            if (msg == Native.WM_HOTKEY)
            {
                handled = true;
                ctl.OnHotkey(wParam.ToInt32());
            }
            else if (msg == Native.WM_DISPLAYCHANGE || (msg == Native.WM_SETTINGCHANGE && wParam.ToInt64() == Native.SPI_SETWORKAREA))
            {
                ctl.OnDisplayChanged();
            }
            else if ((uint)msg == Native.ShowMeMessage)
            {
                handled = true;
                ctl.OpenDashboard(); // launching Dailybolt again opens the full app
            }
            return IntPtr.Zero;
        }

        // A filled pixel circle n art pixels across, inset by some pixels, as a hard-edged mask.
        static ImageBrush CircleMask(int n, int inset)
        {
            var px = new uint[n * n];
            double c = n / 2.0, r = c - inset;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    double dx = x + 0.5 - c, dy = y + 0.5 - c;
                    if (dx * dx + dy * dy <= r * r + 0.5) px[y * n + x] = 0xFF000000;
                }
            var bmp = System.Windows.Media.Imaging.BitmapSource.Create(n, n, 96, 96, PixelFormats.Bgra32, null, px, n * 4);
            bmp.Freeze();
            var b = new ImageBrush(bmp) { Stretch = Stretch.Fill };
            RenderOptions.SetBitmapScalingMode(b, BitmapScalingMode.NearestNeighbor);
            b.Freeze();
            return b;
        }

        public void SetDiameter(int d)
        {
            diameter = d;
            int pad = (int)Math.Ceiling(d * 0.35) + 4;
            Width = Height = d + 2 * pad;
            Dot.Width = Dot.Height = d;
            Ripple.Width = Ripple.Height = d;
            Glyph.FontSize = Math.Round(d * 0.33);
            int n = Math.Max(8, (int)Math.Round(d / 3.0)); // one art pixel = 3 px, like the rest of the app
            ShadeLayer.OpacityMask = OutlineLayer.OpacityMask = CircleMask(n, 0);
            RimLayer.OpacityMask = CircleMask(n, 1);
            Body.OpacityMask = CircleMask(n, 2);
            lastFraction = -1;
            mode = "";
            faceTuck = (Edges)(-1);
        }

        public void MoveDotTo(int x, int y)
        {
            var w = Native.WindowRect(hwnd);
            int d = DotPx;
            Native.Move(hwnd, x - (w.W - d) / 2, y - (w.H - d) / 2);
        }

        // ---------- input ----------

        void OnDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            if (e.ClickCount > 1) return; // a double-click shouldn't open and instantly close
            if (ctl.OnDotPressed()) return;
            CompleteMove();
            pressed = true;
            dragging = false;
            // Where the button actually went down (from the message), not where the cursor is by
            // the time we handle it, so a press-and-flick never makes the dot slip off the cursor.
            var down = PointToScreen(e.GetPosition(this));
            pressCursor = new Native.POINT { X = (int)Math.Round(down.X), Y = (int)Math.Round(down.Y) };
            pressWindow = Native.WindowRect(hwnd);
            samples.Clear();
            Dot.CaptureMouse();
            Anim.Scale(DotScale, 0.9, 90, Anim.Out);
        }

        void OnMove(object sender, MouseEventArgs e)
        {
            if (!pressed) return;
            if (!dragging)
            {
                var p = Native.Cursor();
                int dx = p.X - pressCursor.X, dy = p.Y - pressCursor.Y;
                int threshold = (int)Math.Ceiling(4 * scale);
                if (dx * dx + dy * dy < threshold * threshold) return;
                dragging = true;
                ctl.OnDragStarted();
                Anim.Scale(DotScale, 1.12, 160, Anim.Spring);
                CompositionTarget.Rendering += OnDragFrame;
            }
            FollowCursor();
        }

        // Also polled once per frame while dragging, so the dot can't lag behind even if
        // Windows coalesces or drops mouse-move messages.
        void OnDragFrame(object sender, EventArgs e)
        {
            if (dragging) FollowCursor();
        }

        void FollowCursor()
        {
            var p = Native.Cursor();
            int x = pressWindow.X + p.X - pressCursor.X, y = pressWindow.Y + p.Y - pressCursor.Y;
            if (samples.Count > 0)
            {
                var last = samples[samples.Count - 1];
                if (last.X == x && last.Y == y) return;
            }
            Native.Move(hwnd, x, y);
            samples.Add(new Sample { T = clock.Elapsed.TotalMilliseconds, X = x, Y = y });
            if (samples.Count > 16) samples.RemoveAt(0);
        }

        void EndDragTracking()
        {
            CompositionTarget.Rendering -= OnDragFrame;
        }

        void OnUp(object sender, MouseButtonEventArgs e)
        {
            if (!pressed) return;
            e.Handled = true;
            bool wasDragging = dragging;
            if (wasDragging) FollowCursor(); // land exactly where the button came up
            EndDragTracking();
            pressed = dragging = false;
            Dot.ReleaseMouseCapture();
            Anim.Scale(DotScale, hovering ? 1.07 : 1, 380, Anim.Spring);
            if (wasDragging)
            {
                double vx, vy;
                Velocity(out vx, out vy);
                ctl.OnDragEnded(DotRect, vx, vy);
            }
            else
            {
                ctl.Toggle();
            }
        }

        void OnLostCapture(object sender, MouseEventArgs e)
        {
            if (!pressed) return; // normal release already handled
            bool wasDragging = dragging;
            EndDragTracking();
            pressed = dragging = false;
            Anim.Scale(DotScale, 1, 300, Anim.Spring);
            if (wasDragging) ctl.OnDragEnded(DotRect, 0, 0);
        }

        void SetHover(bool on)
        {
            if (hovering == on) return;
            hovering = on;
            if (!pressed && !dragging) Anim.Scale(DotScale, on ? 1.07 : 1, on ? 160 : 240, Anim.Out);
            ctl.RefreshDotOpacity();
        }

        public void RecheckHover()
        {
            var p = Native.Cursor();
            var r = DotRect;
            SetHover(p.X >= r.X && p.X < r.Right && p.Y >= r.Y && p.Y < r.Bottom);
        }

        // Release velocity from the last ~90 ms of samples (px/s). Zero if the pointer had stopped.
        void Velocity(out double vx, out double vy)
        {
            vx = vy = 0;
            if (samples.Count < 2) return;
            var last = samples[samples.Count - 1];
            if (clock.Elapsed.TotalMilliseconds - last.T > 70) return;
            var first = last;
            for (int i = samples.Count - 2; i >= 0; i--)
            {
                if (last.T - samples[i].T > 90) break;
                first = samples[i];
            }
            double dt = (last.T - first.T) / 1000.0;
            if (dt < 0.012) return;
            vx = (last.X - first.X) / dt;
            vy = (last.Y - first.Y) / dt;
        }

        // ---------- motion ----------

        internal void AnimateDotTo(int x, int y, double ms, Action done)
        {
            var w = Native.WindowRect(hwnd);
            int d = DotPx;
            moveFrom = w;
            moveToX = x - (w.W - d) / 2;
            moveToY = y - (w.H - d) / 2;
            moveDone = done;
            if (moveFrom.X == moveToX && moveFrom.Y == moveToY)
            {
                CompleteMove();
                return;
            }
            moveStart = clock.Elapsed.TotalMilliseconds;
            moveMs = ms;
            if (!moving)
            {
                moving = true;
                CompositionTarget.Rendering += OnMoveFrame;
            }
        }

        void OnMoveFrame(object sender, EventArgs e)
        {
            double t = (clock.Elapsed.TotalMilliseconds - moveStart) / moveMs;
            if (t >= 1)
            {
                CompleteMove();
                return;
            }
            int frames = (int)Math.Max(3, Math.Round(moveMs / 33)); // hard frames, no overshoot
            t = Math.Ceiling(t * frames) / frames;
            double k = 1 - Math.Pow(1 - t, 3);
            Native.Move(hwnd, (int)Math.Round(moveFrom.X + (moveToX - moveFrom.X) * k),
                              (int)Math.Round(moveFrom.Y + (moveToY - moveFrom.Y) * k));
        }

        // Jumps a running snap animation to its end (e.g. when grabbed mid-flight).
        void CompleteMove()
        {
            if (moving)
            {
                moving = false;
                CompositionTarget.Rendering -= OnMoveFrame;
                Native.Move(hwnd, moveToX, moveToY);
            }
            var done = moveDone;
            moveDone = null;
            if (done != null) done();
        }

        // ---------- visuals ----------

        public void PopIn(double opacity)
        {
            Anim.FromTo(RootScale, ScaleTransform.ScaleXProperty, 0.2, 1, 520, Anim.Spring, 40);
            Anim.FromTo(RootScale, ScaleTransform.ScaleYProperty, 0.2, 1, 520, Anim.Spring, 40);
            fadeTarget = opacity;
            Anim.To(Root, UIElement.OpacityProperty, opacity, 260, Anim.Out, 40, null);
        }

        public void FadeTo(double target)
        {
            if (Math.Abs(target - fadeTarget) < 0.001) return;
            fadeTarget = target;
            Anim.To(Root, UIElement.OpacityProperty, target, target < 1 ? 450 : 160, Anim.Out);
        }

        internal void Render(DotView v)
        {
            string next = v.Alarm ? "alarm" : v.Expanded ? "close" : v.TimerOn ? "timer" : v.Remaining > 0 ? "count" : "done";
            bool changed = next != mode;
            mode = next;

            bool ringVisible = v.TimerOn && !v.Alarm;
            Anim.Fade(RingTrack, v.TimerOn || v.Alarm ? 0.28 : 0, 200);
            Anim.Fade(Ring, ringVisible ? (v.Paused ? 0.5 : 1) : 0, 200);
            if (v.TimerOn) UpdateRing(v.Fraction);
            ShiftFace(v.Tuck);
            bool half = v.Tuck != Edges.None;

            switch (next)
            {
                case "timer":
                    double timerSize = half ? (v.TimerText.Length > 2 ? 0.24 : 0.28) : (v.TimerText.Length > 4 ? 0.25 : 0.285);
                    ShowLabel(v.TimerText, Math.Round(diameter * timerSize, 1), v.Paused ? 0.55 : 1, changed);
                    break;
                case "count":
                    string text = v.Remaining > 99 ? "99+" : v.Remaining.ToString(CultureInfo.InvariantCulture);
                    bool bump = !changed && text != countText;
                    countText = text;
                    double countSize = text.Length > 2 ? (half ? 0.22 : 0.27) : (half && text.Length > 1 ? 0.3 : 0.37);
                    ShowLabel(text, Math.Round(diameter * countSize, 1), 1, changed);
                    if (bump)
                    {
                        Anim.FromTo(LabelScale, ScaleTransform.ScaleXProperty, 1.35, 1, 360, Anim.Spring, 0);
                        Anim.FromTo(LabelScale, ScaleTransform.ScaleYProperty, 1.35, 1, 360, Anim.Spring, 0);
                    }
                    break;
                case "close": ShowGlyph("", -90, changed); break;
                case "alarm": ShowGlyph("", 0, changed); break;
                default: ShowGlyph("", -30, changed); break;
            }
            if (next != "count") countText = null;
            SetAlarm(v.Alarm);
        }

        Edges faceTuck = (Edges)(-1);

        // Centres the label/icon on the half of the dot that's still on screen.
        void ShiftFace(Edges tuck)
        {
            if (tuck == faceTuck) return;
            faceTuck = tuck;
            double q = diameter / 4.0;
            double x = tuck == Edges.Left ? q : tuck == Edges.Right ? -q : 0;
            double y = tuck == Edges.Top ? q : tuck == Edges.Bottom ? -q : 0;
            Anim.To(FaceShift, TranslateTransform.XProperty, x, 380, Anim.Spring);
            Anim.To(FaceShift, TranslateTransform.YProperty, y, 380, Anim.Spring);
        }

        void ShowLabel(string text, double size, double opacity, bool animate)
        {
            Label.Text = text;
            Label.FontSize = Math.Round(size * 1.5); // the pixel face is small for its size
            Anim.Fade(Label, opacity, 160);
            if (animate)
            {
                Anim.FromTo(LabelScale, ScaleTransform.ScaleXProperty, 0.4, 1, 380, Anim.Spring, 30);
                Anim.FromTo(LabelScale, ScaleTransform.ScaleYProperty, 0.4, 1, 380, Anim.Spring, 30);
                Anim.Fade(Glyph, 0, 120);
                Anim.Scale(GlyphScale, 0.4, 140, Anim.In);
            }
        }

        void ShowGlyph(string glyph, double fromAngle, bool animate)
        {
            if (!animate) return;
            Glyph.Glyph = glyph;
            Anim.Fade(Glyph, 1, 160);
            Anim.FromTo(GlyphScale, ScaleTransform.ScaleXProperty, 0.3, 1, 400, Anim.Spring, 30);
            Anim.FromTo(GlyphScale, ScaleTransform.ScaleYProperty, 0.3, 1, 400, Anim.Spring, 30);
            if (fromAngle != 0) Anim.FromTo(GlyphRotate, RotateTransform.AngleProperty, fromAngle, 0, 400, Anim.Spring, 30);
            Anim.Fade(Label, 0, 110);
            Anim.Scale(LabelScale, 0.4, 140, Anim.In);
        }

        void UpdateRing(double fraction)
        {
            if (Math.Abs(fraction - lastFraction) < 0.0004) return;
            lastFraction = fraction;
            double c = diameter / 2.0, r = c - 4.25;
            if (fraction >= 0.9996)
            {
                Ring.Data = new EllipseGeometry(new Point(c, c), r, r);
                return;
            }
            if (fraction <= 0.0004)
            {
                Ring.Data = null;
                return;
            }
            double a = fraction * 2 * Math.PI;
            var figure = new PathFigure { StartPoint = new Point(c, c - r) };
            figure.Segments.Add(new ArcSegment(new Point(c + r * Math.Sin(a), c - r * Math.Cos(a)), new Size(r, r), 0, a > Math.PI, SweepDirection.Clockwise, true));
            var g = new PathGeometry();
            g.Figures.Add(figure);
            g.Freeze();
            Ring.Data = g;
        }

        // Ripple + heartbeat + bell wiggle until acknowledged.
        void SetAlarm(bool on)
        {
            if (on == alarmOn) return;
            alarmOn = on;
            if (on)
            {
                var period = TimeSpan.FromMilliseconds(1200);
                var rippleScale = Repeating(1, 1.75, 1100, period);
                RippleScale.BeginAnimation(ScaleTransform.ScaleXProperty, rippleScale);
                RippleScale.BeginAnimation(ScaleTransform.ScaleYProperty, rippleScale);
                Ripple.BeginAnimation(UIElement.OpacityProperty, Repeating(0.55, 0, 1100, period));

                var beat = new DoubleAnimationUsingKeyFrames { Duration = period, RepeatBehavior = RepeatBehavior.Forever };
                double[] beats = { 1, 1.08, 1.14, 1.06, 1 };
                for (int i = 0; i < beats.Length; i++)
                    beat.KeyFrames.Add(new DiscreteDoubleKeyFrame(beats[i], KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(i * 90))));
                RootScale.BeginAnimation(ScaleTransform.ScaleXProperty, beat);
                RootScale.BeginAnimation(ScaleTransform.ScaleYProperty, beat);

                var wiggle = new DoubleAnimationUsingKeyFrames { Duration = period, RepeatBehavior = RepeatBehavior.Forever };
                double[] angles = { 0, -15, 15, -15, 15, 0 };
                for (int i = 0; i < angles.Length; i++)
                    wiggle.KeyFrames.Add(new DiscreteDoubleKeyFrame(angles[i], KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(i * 90))));
                GlyphRotate.BeginAnimation(RotateTransform.AngleProperty, wiggle);
            }
            else
            {
                RippleScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                RippleScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                Ripple.BeginAnimation(UIElement.OpacityProperty, null);
                Ripple.Opacity = 0;
                Anim.Scale(RootScale, 1, 300, Anim.Out);
                Anim.To(GlyphRotate, RotateTransform.AngleProperty, 0, 200, Anim.Out);
            }
        }

        bool nudging;

        // A one-shot "you did it" ripple in the given colour (milestones while the app is closed).
        public void Flash(Color color)
        {
            if (alarmOn) return;
            Ripple.Fill = new SolidColorBrush(color);
            Anim.FromTo(RippleScale, ScaleTransform.ScaleXProperty, 1, 1.9, 700, Anim.Out, 0);
            Anim.FromTo(RippleScale, ScaleTransform.ScaleYProperty, 1, 1.9, 700, Anim.Out, 0);
            Anim.Set(Ripple, UIElement.OpacityProperty, 0.7);
            Anim.To(Ripple, UIElement.OpacityProperty, 0, 700, Anim.Out, 0, delegate { if (!nudging && !alarmOn) Ripple.SetResourceReference(Shape.FillProperty, "B.Brand"); });
            Anim.FromTo(RootScale, ScaleTransform.ScaleXProperty, 1.18, 1, 500, Anim.Spring, 0);
            Anim.FromTo(RootScale, ScaleTransform.ScaleYProperty, 1.18, 1, 500, Anim.Spring, 0);
        }

        // A gentle repeating ripple while a habit reminder waits beside the dot.
        public void SetNudge(bool on)
        {
            if (on == nudging) return;
            nudging = on;
            if (alarmOn) return;
            if (on)
            {
                Ripple.SetResourceReference(Shape.FillProperty, "B.Streak");
                var period = TimeSpan.FromMilliseconds(2200);
                var grow = Repeating(1, 1.6, 1400, period);
                RippleScale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
                RippleScale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
                Ripple.BeginAnimation(UIElement.OpacityProperty, Repeating(0.45, 0, 1400, period));
                FadeTo(1);
            }
            else
            {
                RippleScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                RippleScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                Ripple.BeginAnimation(UIElement.OpacityProperty, null);
                Ripple.Opacity = 0;
                Ripple.SetResourceReference(Shape.FillProperty, "B.Brand");
                ctl.RefreshDotOpacity();
            }
        }

        public bool IsNudging { get { return nudging; } }

        // from -> to over ms, then holds until the period ends, forever.
        static AnimationTimeline Repeating(double from, double to, double ms, TimeSpan period)
        {
            var k = new DoubleAnimationUsingKeyFrames { Duration = period, RepeatBehavior = RepeatBehavior.Forever };
            int n = (int)Math.Max(2, Math.Round(ms / Anim.FrameMs));
            for (int i = 0; i < n; i++)
            {
                double q = 1 - Math.Pow(1 - i / (double)n, 3);
                k.KeyFrames.Add(new DiscreteDoubleKeyFrame(from + (to - from) * q, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms * i / n))));
            }
            k.KeyFrames.Add(new DiscreteDoubleKeyFrame(to, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms))));
            k.KeyFrames.Add(new DiscreteDoubleKeyFrame(to, KeyTime.FromTimeSpan(period)));
            return k;
        }
    }
}
