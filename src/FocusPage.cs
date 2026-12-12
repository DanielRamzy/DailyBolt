using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Dailybolt.Core;
using K = Dailybolt.PageKit;

namespace Dailybolt
{
    // A Pomodoro: focus for 25 minutes on one task (or none), then a 5-minute break. The
    // countdown also shows on the dot. Each focused minute pays 1 XP, up to 120 a day.
    public sealed class FocusPage : UserControl
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        readonly Controller ctl;
        readonly TextBlock summary = K.Body("", 14, "B.Muted");
        readonly TextBlock mode = K.Jersey("", 30, "Gold4");
        readonly TextBlock clock = K.Jersey("25:00", 150, "White0");
        readonly TextBlock taskLine = K.Body("", 15, "White1");
        readonly TextBlock help = K.Body("", 12, "B.Muted");
        readonly Border fill = K.Box("Gold4");
        readonly Grid barHost = new Grid { Height = 27, Margin = new Thickness(0, 6, 0, 14) };
        readonly StackPanel keys = new StackPanel { Orientation = Orientation.Horizontal };
        readonly StackPanel picker = new StackPanel(), log = new StackPanel();
        long picked;

        internal bool Stale;

        internal FocusPage(Controller controller)
        {
            ctl = controller;
            ThemeManager.Attach(Resources);

            // The timer window.
            clock.Effect = (System.Windows.Media.Effects.Effect)ThemeManager.Shared["Hard"];
            clock.Margin = new Thickness(0, -14, 0, -14);
            clock.HorizontalAlignment = HorizontalAlignment.Center;
            mode.HorizontalAlignment = HorizontalAlignment.Center;
            taskLine.SetResourceReference(TextBlock.FontFamilyProperty, "Task");
            taskLine.HorizontalAlignment = HorizontalAlignment.Center;
            taskLine.TextAlignment = TextAlignment.Center;
            keys.HorizontalAlignment = HorizontalAlignment.Center;
            keys.Margin = new Thickness(0, 16, 0, 12);
            help.HorizontalAlignment = HorizontalAlignment.Center;
            help.TextAlignment = TextAlignment.Center;
            barHost.Children.Add(new PixelFrame { Steps = 0, Outline = (Brush)ThemeManager.Shared["White1"] });
            ((PixelFrame)barHost.Children[0]).SetResourceReference(PixelFrame.FillProperty, "B.N0");
            var clip = new Grid { Margin = new Thickness(6), ClipToBounds = true };
            fill.HorizontalAlignment = HorizontalAlignment.Left;
            clip.Children.Add(fill);
            barHost.Children.Add(clip);
            barHost.SizeChanged += delegate { ShowClock(); };
            var timer = new StackPanel();
            timer.Children.Add(K.Title("TIMER", null));
            timer.Children.Add(mode);
            timer.Children.Add(clock);
            timer.Children.Add(barHost);
            timer.Children.Add(taskLine);
            timer.Children.Add(keys);
            timer.Children.Add(help);

            var right = new StackPanel();
            right.Children.Add(K.Title("PICK A TASK", "Today's first"));
            right.Children.Add(picker);
            var logCard = new StackPanel();
            logCard.Children.Add(K.Title("FOCUS LOG", null));
            logCard.Children.Add(log);

            var cols = K.Columns(0, 20, 380);
            cols.Children.Add(K.Card(timer));
            var side = new StackPanel();
            side.Children.Add(K.Card(right));
            var logFrame = K.Card(logCard);
            logFrame.Margin = new Thickness(0, 20, 0, 0);
            side.Children.Add(logFrame);
            cols.Children.Add(K.At(side, 2));
            cols.Margin = new Thickness(0, 0, 6, 6);

            Content = K.Page("FOCUS", summary, null, cols);
            IsVisibleChanged += delegate { if (IsVisible && Stale) Refresh(); };
            Refresh();
        }

        // ---------- for the self-test ----------

        public string ClockText { get { return clock.Text; } }
        public string ModeText { get { return mode.Text; } }
        public string SummaryText { get { return summary.Text; } }
        public int PickCount { get { return picker.Children.Count; } }
        public int LogCount { get { return log.Children.Count; } }
        public long Picked { get { return picked; } }
        internal void Pick(long id) { picked = id; Refresh(); }
        internal void Press(string text)
        {
            foreach (Button b in keys.Children) if ((string)b.Content == text) { b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); return; }
            throw new InvalidOperationException("no key " + text);
        }

        // ---------- building ----------

        internal void Refresh()
        {
            Stale = false;
            var s = ctl.State;
            var run = s.Pomo;
            if (run.Active) picked = run.TaskId;
            if (picked != 0 && s.Tasks.Find(picked) == null) picked = 0;

            var today = ctl.Today;
            int mins = FocusRules.MinutesOn(s, today, TimeZoneInfo.Local), blocks = 0;
            foreach (var f in s.Focus) if (Days.KeyUtc(f.StartUtc, TimeZoneInfo.Local) == today) blocks++;
            summary.Text = "Today: " + Review.Minutes(mins) + " in " + blocks + (blocks == 1 ? " block" : " blocks") + " · +" + Math.Min(mins, FocusRules.DailyXpCap) + " XP · "
                         + Review.Minutes(FocusRules.TotalMinutes(s)) + " in all";

            keys.Children.Clear();
            if (!run.Active) keys.Children.Add(K.Key("START FOCUS", "PillButton", delegate { ctl.StartFocus(picked); }));
            else
            {
                keys.Children.Add(K.Key(run.Paused ? "RESUME" : "PAUSE", run.Paused ? "PillButton" : "ChipButton", ctl.PauseFocus));
                keys.Children.Add(K.Key(run.Mode == FocusMode.Focus ? "STOP" : "SKIP BREAK", "ChipButton", ctl.StopFocus));
            }
            help.Text = s.Settings.FocusMinutes + " min focus, then " + s.Settings.BreakMinutes + " min break (change in Settings). +1 XP a focused minute, up to "
                      + FocusRules.DailyXpCap + " a day. Stopping early still logs the minutes done.";

            BuildPicker(s, today);
            BuildLog(s);
            ShowClock();
        }

        // The countdown, the mode and the bar; called every second while a block runs.
        internal void ShowClock()
        {
            var s = ctl.State;
            var run = s.Pomo;
            long ms = run.Active ? run.Clock.RemainingMs(DateTime.UtcNow) : s.Settings.FocusMinutes * 60000L;
            long sec = (ms + 999) / 1000;
            clock.Text = (sec / 60).ToString("00", Inv) + ":" + (sec % 60).ToString("00", Inv);
            mode.Text = !run.Active ? "READY" : run.Paused ? "PAUSED" : run.Mode == FocusMode.Focus ? "FOCUS" : "BREAK";
            K.Paint(mode, TextBlock.ForegroundProperty, run.Mode == FocusMode.Break ? "Leaf4" : "Gold4");
            K.Paint(fill, Border.BackgroundProperty, run.Mode == FocusMode.Break ? "Leaf3" : "Gold4");
            var task = s.Tasks.Find(picked);
            taskLine.Text = run.Mode == FocusMode.Break ? "Stand up, stretch, look away from the screen."
                          : task != null ? "On: " + task.Text : "No task picked. Pick one on the right, or just focus.";
            double full = Math.Max(0, barHost.ActualWidth - 12);
            double frac = run.Active ? 1 - run.Clock.FractionRemaining(DateTime.UtcNow) : 0;
            fill.Width = Math.Round(full * frac / 3) * 3;
        }

        void BuildPicker(AppState s, DateTime today)
        {
            picker.Children.Clear();
            var open = s.Tasks.Snapshot().FindAll(t => !t.Done);
            // Today's (due, overdue or undated) first, then the rest; at most eight.
            open.Sort((a, b) => Later(a, today).CompareTo(Later(b, today)));
            picker.Children.Add(Row(0, "No task", null));
            for (int i = 0; i < open.Count && i < 8; i++) picker.Children.Add(Row(open[i].Id, open[i].Text, open[i].HasDue && open[i].Due < today ? "LATE" : null));
            if (open.Count == 0) picker.Children.Add(K.Body("Nothing open. Add a task, or focus on whatever's in front of you.", 12, "B.Muted"));
        }

        static int Later(TodoItem t, DateTime today) { return t.HasDue && t.Due > today ? 1 : 0; }

        FrameworkElement Row(long id, string text, string tag)
        {
            bool on = id == picked;
            bool locked = ctl.State.Pomo.Active;
            var g = K.Columns(-1, 0, -1);
            var box = new Border { Width = 15, Height = 15, BorderThickness = new Thickness(3), Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            K.Paint(box, Border.BorderBrushProperty, on ? "Gold4" : "White1");
            K.Paint(box, Border.BackgroundProperty, on ? "Gold4" : "B.N0");
            g.Children.Add(box);
            var t = K.Body(text, 14, on ? "Gold5" : "White0");
            t.SetResourceReference(TextBlock.FontFamilyProperty, "Task");
            t.TextWrapping = TextWrapping.NoWrap;
            t.TextTrimming = TextTrimming.CharacterEllipsis;
            t.VerticalAlignment = VerticalAlignment.Center;
            g.Children.Add(K.At(t, 1));
            if (tag != null) g.Children.Add(K.At(K.Jersey(tag, 17, "Fire4"), 2));
            var row = new Border { Child = g, Padding = new Thickness(8, 6, 8, 6), Margin = new Thickness(0, 1, 0, 1), Cursor = locked ? null : Cursors.Hand, Background = Brushes.Transparent };
            if (on) K.Paint(row, Border.BackgroundProperty, "B.N0");
            row.ToolTip = locked ? "Stop the block to switch tasks." : "Focus on this";
            row.MouseLeftButtonUp += delegate
            {
                if (ctl.State.Pomo.Active) return;
                picked = id;
                Sfx.Play(Sfx.Confirm);
                Refresh();
            };
            return row;
        }

        void BuildLog(AppState s)
        {
            log.Children.Clear();
            int shown = 0;
            for (int i = s.Focus.Count - 1; i >= 0 && shown < 7; i--, shown++)
            {
                var f = s.Focus[i];
                var local = f.StartUtc.ToLocalTime();
                var g = K.Columns(86, 62, 0);
                g.Margin = new Thickness(0, 2, 0, 2);
                string when = Days.Key(local) == ctl.Today ? local.ToString("HH:mm", Inv) : local.ToString("d MMM", Inv).ToUpperInvariant();
                g.Children.Add(K.Jersey(when, 19, "White1"));
                g.Children.Add(K.At(K.Jersey(f.Minutes + " MIN", 19, "Gold4"), 1));
                var t = K.Body(f.TaskText.Length > 0 ? f.TaskText : "Free focus", 13, f.TaskText.Length > 0 ? "White0" : "B.Muted");
                t.TextWrapping = TextWrapping.NoWrap;
                t.TextTrimming = TextTrimming.CharacterEllipsis;
                t.VerticalAlignment = VerticalAlignment.Center;
                g.Children.Add(K.At(t, 2));
                log.Children.Add(g);
            }
            if (shown == 0) log.Children.Add(K.Body("Finished blocks land here, and on the Stats page.", 12, "B.Muted"));
        }
    }
}
