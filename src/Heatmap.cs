using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Dailybolt.Core;

namespace Dailybolt
{
    // A GitHub-style calendar of one habit: one column per week (Monday on top), as many weeks
    // as fit. Done = habit colour, freeze = blue, missed = dim, today ringed. Click a past day
    // to fix it. Drawn directly (no element per cell), so it stays cheap at a year wide.
    sealed class Heatmap : FrameworkElement
    {
        const double Cell = 14, Gap = 3, Left = 26, Top = 18;
        static readonly string[] DayLabels = { "Mon", "", "Wed", "", "Fri", "", "" };

        readonly ToolTip tip = new ToolTip { Placement = System.Windows.Controls.Primitives.PlacementMode.Mouse };
        Habit habit;
        DateTime today, first;
        int weeks = 20;

        public event Action<DateTime> DayClicked;

        public Heatmap()
        {
            Height = Top + 7 * (Cell + Gap);
            Cursor = Cursors.Hand;
            ToolTip = tip;
            ToolTipService.SetInitialShowDelay(this, 0);
            ThemeManager.Changed += InvalidateVisual;
        }

        public int Weeks { get { return weeks; } }

        public void Show(Habit h, DateTime todayKey)
        {
            habit = h;
            today = todayKey;
            Layout();
            InvalidateVisual();
        }

        protected override Size MeasureOverride(Size available)
        {
            return new Size(double.IsInfinity(available.Width) ? Left + 20 * (Cell + Gap) : available.Width, Height);
        }

        protected override void OnRenderSizeChanged(SizeChangedInfo info)
        {
            base.OnRenderSizeChanged(info);
            Layout();
            InvalidateVisual();
        }

        void Layout()
        {
            weeks = Math.Max(8, Math.Min(53, (int)((ActualWidth - Left) / (Cell + Gap))));
            first = HabitMath.WeekStart(today).AddDays(-7 * (weeks - 1));
        }

        Brush Res(string key)
        {
            return (TryFindResource(key) as Brush) ?? Brushes.Gray;
        }

        protected override void OnRender(DrawingContext dc)
        {
            if (habit == null) return;
            var muted = Res("B.Muted");
            var surface = Res("B.Surface");
            var faint = Res("B.Hover");
            var freeze = Res("B.Freeze");
            var color = Res("Leaf3");
            var ring = new Pen(Res("Gold4"), 2);
            var typeface = new Typeface((FontFamily)ThemeManager.Shared["Body"], FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
            double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

            for (int r = 0; r < 7; r++)
            {
                if (DayLabels[r].Length == 0) continue;
                var t = new FormattedText(DayLabels[r], CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, 10, muted, dpi);
                dc.DrawText(t, new Point(0, Top + r * (Cell + Gap) + (Cell - t.Height) / 2));
            }

            int lastMonth = -1;
            for (int w = 0; w < weeks; w++)
            {
                var ws = first.AddDays(7 * w);
                if (ws.Month != lastMonth && ws.AddDays(6).Day >= 1)
                {
                    lastMonth = ws.Month;
                    if (w < weeks - 2)
                    {
                        var label = new FormattedText(ws.ToString("MMM", CultureInfo.CurrentCulture), CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, 10, muted, dpi);
                        dc.DrawText(label, new Point(Left + w * (Cell + Gap), 0));
                    }
                }
                for (int r = 0; r < 7; r++)
                {
                    var day = ws.AddDays(r);
                    if (day > today) continue;
                    var rect = new Rect(Left + w * (Cell + Gap), Top + r * (Cell + Gap), Cell, Cell);
                    Brush fill;
                    if (habit.Checks.Contains(day)) fill = color;
                    else if (habit.Freezes.Contains(day)) fill = freeze;
                    else if (day >= habit.Created && (habit.IsDue(day) || habit.CountsInWeeks) && day < today) fill = surface;
                    else fill = faint;
                    dc.DrawRectangle(fill, day == today ? ring : null, rect);
                }
            }
        }

        DateTime? DayAt(Point p)
        {
            int w = (int)Math.Floor((p.X - Left) / (Cell + Gap));
            int r = (int)Math.Floor((p.Y - Top) / (Cell + Gap));
            if (w < 0 || w >= weeks || r < 0 || r >= 7) return null;
            var day = first.AddDays(7 * w + r);
            return day <= today ? day : (DateTime?)null;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var day = DayAt(e.GetPosition(this));
            if (day == null || habit == null) { tip.IsOpen = false; return; }
            var d = day.Value;
            string state = habit.Checks.Contains(d) ? "Done" : habit.Freezes.Contains(d) ? "Saved by a freeze"
                         : d == today ? "Not yet" : d < habit.Created ? "Before this habit" : (habit.IsDue(d) || habit.CountsInWeeks) ? "Missed" : "Day off";
            tip.Content = d.ToString("ddd d MMM", CultureInfo.CurrentCulture) + "  ·  " + state + (d <= today ? "  (click to change)" : "");
            tip.IsOpen = true;
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            base.OnMouseLeave(e);
            tip.IsOpen = false;
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);
            var day = DayAt(e.GetPosition(this));
            var h = DayClicked;
            if (day != null && h != null) h(day.Value);
        }
    }
}
