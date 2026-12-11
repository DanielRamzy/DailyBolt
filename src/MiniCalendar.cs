using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Dailybolt
{
    // A compact month grid in the app's own style (weeks start on Monday, like the streaks).
    // The 42 day cells are built once and only relabelled when the month changes.
    sealed class MiniCalendar : StackPanel
    {
        const double Cell = 32;

        readonly TextBlock title;
        readonly Grid[] cells = new Grid[42];
        readonly DateTime[] dates = new DateTime[42];
        DateTime month, selected = DateTime.MinValue, today;

        public event Action<DateTime> Picked;

        public MiniCalendar()
        {
            TextShade.SetOff(this, true); // day numbers change colour (dark on the gold pick): Bold, no shade
            var head = new Grid { Margin = new Thickness(2, 0, 0, 4) };
            title = new TextBlock { FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center };
            head.Children.Add(title);
            var arrows = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            arrows.Children.Add(Arrow("", "Previous month", -1));
            arrows.Children.Add(Arrow("", "Next month", 1));
            head.Children.Add(arrows);
            Children.Add(head);

            var names = new UniformGrid { Columns = 7 };
            foreach (var n in new[] { "Mo", "Tu", "We", "Th", "Fr", "Sa", "Su" })
            {
                var t = new TextBlock { Text = n, FontSize = 11, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 4) };
                t.SetResourceReference(TextBlock.ForegroundProperty, "B.Muted");
                names.Children.Add(t);
            }
            Children.Add(names);

            var grid = new UniformGrid { Columns = 7, Rows = 6 };
            for (int i = 0; i < 42; i++)
            {
                int index = i;
                var cell = new Grid { Height = Cell, Background = Brushes.Transparent, Cursor = Cursors.Hand };
                var dot = new Rectangle { Width = Cell - 4, Height = Cell - 4, StrokeThickness = 3 };
                var label = new TextBlock { FontSize = 12.5, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                cell.Children.Add(dot);
                cell.Children.Add(label);
                cell.MouseEnter += delegate { if (dates[index] != selected) dot.SetResourceReference(Shape.FillProperty, "B.Hover"); };
                cell.MouseLeave += delegate { Paint(index); };
                cell.MouseLeftButtonUp += delegate
                {
                    var h = Picked;
                    if (h != null) h(dates[index]);
                };
                cells[i] = cell;
                grid.Children.Add(cell);
            }
            Children.Add(grid);
        }

        public DateTime Month { get { return month; } }

        public void Show(DateTime selectedDay, DateTime todayKey)
        {
            selected = selectedDay;
            today = todayKey;
            var anchor = selected == DateTime.MinValue ? today : selected;
            var first = new DateTime(anchor.Year, anchor.Month, 1);
            if (first != month) month = first;
            Build();
        }

        void Build()
        {
            title.Text = month.ToString("MMMM yyyy", CultureInfo.CurrentCulture);
            var start = month.AddDays(-(((int)month.DayOfWeek + 6) % 7));
            for (int i = 0; i < 42; i++)
            {
                dates[i] = start.AddDays(i);
                ((TextBlock)cells[i].Children[1]).Text = dates[i].Day.ToString(CultureInfo.CurrentCulture);
                cells[i].ToolTip = dates[i].ToString("dddd d MMMM", CultureInfo.CurrentCulture);
                Paint(i);
            }
        }

        // Selected: filled accent. Today: accent ring. Other months and past days are quieter.
        void Paint(int i)
        {
            var d = dates[i];
            var dot = (Rectangle)cells[i].Children[0];
            var label = (TextBlock)cells[i].Children[1];
            bool isSel = d == selected, isToday = d == today;
            if (isSel) dot.SetResourceReference(Shape.FillProperty, "B.Accent");
            else dot.Fill = Brushes.Transparent;
            if (isToday && !isSel) dot.SetResourceReference(Shape.StrokeProperty, "B.Accent");
            else dot.Stroke = null;
            label.SetResourceReference(TextBlock.ForegroundProperty, isSel ? "B.AccentFg" : d < today ? "B.Muted" : "B.Text");
            label.FontWeight = FontWeights.Bold;
            cells[i].Opacity = d.Month == month.Month ? 1 : 0.4;
        }

        Button Arrow(string glyph, string tip, int step)
        {
            var b = new Button { Content = glyph, ToolTip = tip, Width = 28, Height = 28, FontSize = 10 };
            b.SetResourceReference(StyleProperty, "IconButton");
            b.Click += delegate
            {
                month = month.AddMonths(step);
                Build();
            };
            return b;
        }
    }
}
