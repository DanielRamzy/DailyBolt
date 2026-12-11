using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Dailybolt.Core;

namespace Dailybolt
{
    // Your habits on the left; the selected one's stats, history heatmap and milestones on
    // the right; an editor sheet for creating and changing habits.
    public partial class StreaksPage : UserControl
    {
        static readonly string[] DayNames = { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };

        readonly Controller ctl;
        readonly Dictionary<long, HabitRow> rows = new Dictionary<long, HabitRow>();
        readonly Heatmap heat = new Heatmap();
        readonly List<RadioButton> iconTiles = new List<RadioButton>(), swatches = new List<RadioButton>(), times = new List<RadioButton>();
        readonly List<CheckBox> dayChips = new List<CheckBox>();
        readonly DispatcherTimer disarm = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        Stepper remHour, remMinute;
        long selectedId;
        Habit editing;
        bool deleteArmed;
        Border legendDone;

        internal StreaksPage(Controller controller)
        {
            ThemeManager.Attach(Resources);
            InitializeComponent();
            ctl = controller;

            HeatHost.Children.Add(heat);
            heat.DayClicked += day => { if (selectedId != 0) ctl.ToggleHabit(selectedId, day, null); };
            BuildLegend();
            BuildEditor();

            NewBtn.Click += delegate { OpenEditor(null); };
            FirstHabitBtn.Click += delegate { OpenEditor(null); };
            ShowArchived.Checked += delegate { Refresh(); };
            ShowArchived.Unchecked += delegate { Refresh(); };
            EditBtn.Click += delegate { var h = Selected(); if (h != null) OpenEditor(h); };
            ArchiveBtn.Click += delegate { var h = Selected(); if (h != null) ctl.SetHabitArchived(h.Id, !h.Archived); };
            DeleteBtn.Click += delegate { DeleteSelected(); };
            disarm.Tick += delegate { Disarm(); };
            Refresh();
        }

        public long SelectedId { get { return selectedId; } }
        public bool EditorOpen { get { return EditorLayer.Visibility == Visibility.Visible; } }
        public int RowCount { get { return rows.Count; } }
        public int HeatmapWeeks { get { return heat.Weeks; } }
        internal HabitRow RowFor(long id) { HabitRow r; return rows.TryGetValue(id, out r) ? r : null; }

        Habit Selected() { return ctl.State.Habits.Find(selectedId); }

        public void Select(long id)
        {
            selectedId = id;
            Refresh();
        }

        // ---------- list + detail ----------

        internal void Refresh()
        {
            var today = ctl.Today;
            var all = ctl.State.Habits.Snapshot();
            bool showArchived = ShowArchived.IsChecked == true;
            var shown = all.FindAll(h => showArchived || !h.Archived);

            var keep = new HashSet<long>();
            foreach (var h in shown) keep.Add(h.Id);
            foreach (var id in new List<long>(rows.Keys))
            {
                if (keep.Contains(id)) continue;
                HabitList.Children.Remove(rows[id]);
                rows.Remove(id);
            }
            for (int i = 0; i < shown.Count; i++)
            {
                var h = shown[i];
                HabitRow row;
                if (!rows.TryGetValue(h.Id, out row))
                {
                    row = NewRow();
                    rows[h.Id] = row;
                }
                if (HabitList.Children.IndexOf(row) != i)
                {
                    HabitList.Children.Remove(row);
                    HabitList.Children.Insert(i, row);
                }
                row.Bind(h, today);
            }

            if (!keep.Contains(selectedId)) selectedId = shown.Count > 0 ? shown[0].Id : 0;
            foreach (var kv in rows) kv.Value.IsSelected = kv.Key == selectedId;

            EmptyList.Visibility = shown.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            ListScroll.Visibility = shown.Count == 0 ? Visibility.Collapsed : Visibility.Visible;

            var active = ctl.State.Habits.Active();
            int longest = 0;
            foreach (var h in active) if (!h.CountsInWeeks) longest = Math.Max(longest, HabitMath.Current(h, today));
            int freezes = ctl.State.Habits.Freezes;
            Summary.Text = active.Count == 0 ? "Build habits and keep them alive."
                : active.Count + (active.Count == 1 ? " habit" : " habits") + " · longest streak " + longest + (longest == 1 ? " day" : " days")
                  + " · " + freezes + (freezes == 1 ? " freeze" : " freezes") + " ready";

            var sel = Selected();
            Detail.Visibility = sel == null ? Visibility.Collapsed : Visibility.Visible;
            if (sel != null) ShowDetail(sel, today);
        }

        HabitRow NewRow()
        {
            var row = new HabitRow();
            row.CheckRequested += r => ctl.ToggleHabit(r.Id, ctl.Today, r.CheckButton);
            row.Selected += r => Select(r.Id);
            row.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                var h = ctl.State.Habits.Find(row.Id);
                if (h == null) return;
                int index = ctl.State.Habits.Snapshot().IndexOf(h);
                MiniMenu.Show(row,
                    new MenuEntry("", "Edit", () => OpenEditor(h)),
                    new MenuEntry("", "Move up", () => ctl.MoveHabit(h.Id, index - 1)),
                    new MenuEntry("", "Move down", () => ctl.MoveHabit(h.Id, index + 1)),
                    new MenuEntry("", h.Archived ? "Restore" : "Archive", () => ctl.SetHabitArchived(h.Id, !h.Archived)),
                    MenuEntry.Separator,
                    new MenuEntry("", "Delete", () => { Select(h.Id); DeleteSelected(); }) { Danger = true });
            };
            return row;
        }

        void ShowDetail(Habit h, DateTime today)
        {
            DetailBadge.Background = HabitLook.Soft(h.Color);
            HabitLook.Show(DetailIcon, h.Icon, h.Color, 48);
            DetailName.Text = h.Name;
            string reminder = h.ReminderMinutes < 0 ? "" : " · reminder " + DateTime.Today.AddMinutes(h.ReminderMinutes).ToString("t", CultureInfo.CurrentCulture);
            DetailSchedule.Text = HabitMath.ScheduleText(h) + reminder + (h.Archived ? " · archived" : "");
            ArchiveBtn.Content = h.Archived ? "Restore" : "Archive";
            if (!deleteArmed) DeleteBtn.Content = "Delete";

            int current = HabitMath.Current(h, today), best = HabitMath.Best(h, today);
            string unit = h.CountsInWeeks ? "weeks" : "days";
            Tiles.Children.Clear();
            Tiles.Children.Add(Tile(current.ToString(CultureInfo.InvariantCulture), "current streak, " + unit, current > 0 ? "B.Streak" : "B.Text", true));
            Tiles.Children.Add(Tile(best.ToString(CultureInfo.InvariantCulture), "best streak, " + unit, "B.Text", false));
            Tiles.Children.Add(Tile(Math.Round(HabitMath.Rate(h, today) * 100) + "%", h.CountsInWeeks ? "weeks kept, 3 months" : "kept, last 30 days", "B.Progress", false));
            Tiles.Children.Add(Tile(h.Checks.Count.ToString(CultureInfo.InvariantCulture), "check-ins in total", "B.Text", false));

            legendDone.Background = (Brush)ThemeManager.Shared["Leaf3"]; // done days are green on the heatmap
            heat.Show(h, today);
            HeatTitle.Text = "LAST " + heat.Weeks + " WEEKS";
            ShowMilestones(h, current, best);
        }

        static Border Tile(string value, string label, string colorKey, bool flame)
        {
            var box = new StackPanel();
            var top = new StackPanel { Orientation = Orientation.Horizontal };
            if (flame)
            {
                var f = Sprites.Img("flame", 2);
                f.Margin = new Thickness(0, 0, 6, 0);
                f.VerticalAlignment = VerticalAlignment.Center;
                top.Children.Add(f);
            }
            var v = new TextBlock { Text = value, FontFamily = (FontFamily)ThemeManager.Shared["Display"], FontSize = 30, Effect = (System.Windows.Media.Effects.Effect)ThemeManager.Shared["Hard"] };
            v.SetResourceReference(TextBlock.ForegroundProperty, colorKey);
            top.Children.Add(v);
            box.Children.Add(top);
            var l = new TextBlock { Text = label, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) };
            l.SetResourceReference(TextBlock.ForegroundProperty, "B.Muted");
            box.Children.Add(l);
            // A stat in a row of stats: hairline on its left, no box.
            var tile = new Border { BorderThickness = new Thickness(flame ? 0 : 1, 0, 0, 0), Padding = new Thickness(flame ? 0 : 16, 2, 12, 2), Child = box };
            tile.SetResourceReference(Border.BorderBrushProperty, "B.Border");
            return tile;
        }

        void ShowMilestones(Habit h, int current, int best)
        {
            MilestoneRow.Children.Clear();
            int next = 0, prev = 0;
            foreach (int m in HabitMath.Milestones)
            {
                if (next == 0 && m > current) next = m;
                if (m <= current) prev = m;
                bool reached = best >= m;
                var g = new Grid { Width = 44, Height = 44, ToolTip = m + (h.CountsInWeeks ? "-week" : "-day") + " streak" + (reached ? " (reached)" : "") };
                // Milestones are enamel plates: reached ones in signal yellow, the next one outlined.
                var disc = new Border { CornerRadius = new CornerRadius(0) };
                if (reached) disc.SetResourceReference(Border.BackgroundProperty, "B.Signal");
                else disc.SetResourceReference(Border.BackgroundProperty, "B.Surface");
                if (m == next) { disc.SetResourceReference(Border.BorderBrushProperty, "B.Streak"); disc.BorderThickness = new Thickness(2); }
                g.Children.Add(disc);
                var t = new TextBlock { Text = m.ToString(CultureInfo.InvariantCulture), FontFamily = (FontFamily)ThemeManager.Shared["Display"], FontWeight = FontWeights.Bold, FontSize = m >= 100 ? 13 : 15, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                if (reached) t.SetResourceReference(TextBlock.ForegroundProperty, "B.SignalFg");
                else t.SetResourceReference(TextBlock.ForegroundProperty, "B.Muted");
                g.Children.Add(t);
                MilestoneRow.Children.Add(g);
            }
            string unit = h.CountsInWeeks ? " weeks" : " days";
            NextMilestone.Text = next == 0 ? "Every milestone reached. Legendary."
                : (next - current) + " more to " + next + unit;
            double fraction = next == 0 ? 1 : (current - prev) / (double)(next - prev);
            Anim.To(MilestoneScale, ScaleTransform.ScaleXProperty, Math.Max(0, Math.Min(1, fraction)), 500, Anim.Out);
        }

        void BuildLegend()
        {
            Action<string, Brush, string> add = (label, brush, key) =>
            {
                var sw = new Border { Width = 11, Height = 11, CornerRadius = new CornerRadius(0), Margin = new Thickness(12, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center };
                if (legendDone == null) legendDone = sw;
                if (brush != null) sw.Background = brush; else sw.SetResourceReference(Border.BackgroundProperty, key);
                var t = new TextBlock { Text = label, FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center };
                t.SetResourceReference(TextBlock.ForegroundProperty, "B.Muted");
                Legend.Children.Add(sw);
                Legend.Children.Add(t);
            };
            add("Done", (Brush)ThemeManager.Shared["Leaf3"], null);
            add("Freeze", null, "B.Freeze");
            add("Missed", null, "B.Surface");
        }

        void DeleteSelected()
        {
            var h = Selected();
            if (h == null) return;
            if (!deleteArmed)
            {
                deleteArmed = true;
                DeleteBtn.Content = "Click again to delete";
                disarm.Start();
                return;
            }
            Disarm();
            ctl.DeleteHabit(h.Id);
        }

        void Disarm()
        {
            disarm.Stop();
            deleteArmed = false;
            DeleteBtn.Content = "Delete";
        }

        // ---------- editor ----------

        void BuildEditor()
        {
            foreach (var key in HabitLook.IconKeys)
            {
                var tile = new RadioButton { Style = ThemeManager.Style("PickTile"), GroupName = "hicon", Tag = key, ToolTip = key };
                tile.Content = HabitLook.Img(key, 0, 36);
                iconTiles.Add(tile);
                IconPicker.Children.Add(tile);
            }
            for (int i = 0; i < HabitLook.ColorCount; i++)
            {
                var sw = new RadioButton { Style = ThemeManager.Style("Swatch"), GroupName = "hcolor", Background = HabitLook.Brush(i), Tag = i, Margin = new Thickness(3, 0, 3, 0), ToolTip = HabitLook.ColorNames[i] };
                swatches.Add(sw);
                ColorPicker.Children.Add(sw);
            }
            foreach (var d in DayNames)
            {
                var chip = new CheckBox { Style = ThemeManager.Style("ToggleChip"), Content = d };
                dayChips.Add(chip);
                DayChips.Children.Add(chip);
            }
            for (int n = 1; n <= 6; n++)
            {
                var rb = new RadioButton { Style = ThemeManager.Style("Segment"), GroupName = "htimes", Content = n.ToString(CultureInfo.InvariantCulture), Tag = n };
                times.Add(rb);
                TimesRow.Children.Add(rb);
            }
            remHour = new Stepper("hour", 23, 20);
            remMinute = new Stepper("min", 59, 0);
            ReminderTime.Children.Add(remHour);
            ReminderTime.Children.Add(new TextBlock { Text = ":", FontSize = 20, FontWeight = FontWeights.Bold, Margin = new Thickness(3, 0, 3, 16), VerticalAlignment = VerticalAlignment.Center });
            ReminderTime.Children.Add(remMinute);

            RoutedEventHandler sched = delegate { UpdateSchedulePanels(); };
            SchedDaily.Checked += sched;
            SchedDays.Checked += sched;
            SchedWeekly.Checked += sched;
            RoutedEventHandler rem = delegate { Anim.Reveal(ReminderPanel, ReminderSwitch.IsChecked == true, 200); };
            ReminderSwitch.Checked += rem;
            ReminderSwitch.Unchecked += rem;

            NameBox.TextChanged += delegate
            {
                NamePlaceholder.Visibility = NameBox.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden;
                EditorError.Text = "";
            };
            NameBox.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter) { e.Handled = true; Save(); } };
            EditorLayer.PreviewKeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape) { e.Handled = true; CloseEditor(); } };
            EditorDim.MouseLeftButtonDown += delegate { CloseEditor(); };
            CancelEdit.Click += delegate { CloseEditor(); };
            SaveEdit.Click += delegate { Save(); };
        }

        void UpdateSchedulePanels()
        {
            bool days = SchedDays.IsChecked == true, weekly = SchedWeekly.IsChecked == true;
            if ((DayChips.Visibility == Visibility.Visible) != days) Anim.Reveal(DayChips, days, 200);
            if ((WeeklyPanel.Visibility == Visibility.Visible) != weekly) Anim.Reveal(WeeklyPanel, weekly, 200);
        }

        public void OpenEditor(Habit h)
        {
            editing = h;
            int n = ctl.State.Habits.Count;
            EditorTitle.Text = h == null ? "NEW HABIT" : "EDIT HABIT";
            SaveEdit.Content = h == null ? "Create habit" : "Save changes";
            NameBox.Text = h == null ? "" : h.Name;
            string icon = h == null ? HabitLook.IconKeys[n % HabitLook.IconKeys.Length] : h.Icon;
            foreach (var t in iconTiles) t.IsChecked = (string)t.Tag == icon;
            int color = h == null ? n % HabitLook.ColorCount : h.Color;
            foreach (var s in swatches) s.IsChecked = (int)s.Tag == color;
            var kind = h == null ? ScheduleKind.Daily : h.Kind;
            SchedDaily.IsChecked = kind == ScheduleKind.Daily;
            SchedDays.IsChecked = kind == ScheduleKind.Weekdays;
            SchedWeekly.IsChecked = kind == ScheduleKind.Weekly;
            int mask = h == null || h.Kind != ScheduleKind.Weekdays ? 0x1F : h.DaysMask;
            for (int i = 0; i < 7; i++) dayChips[i].IsChecked = (mask & (1 << i)) != 0;
            int per = h == null ? 3 : Math.Min(6, h.TimesPerWeek);
            foreach (var t in times) t.IsChecked = (int)t.Tag == per;
            bool remind = h != null && h.ReminderMinutes >= 0;
            ReminderSwitch.IsChecked = remind;
            if (remind)
            {
                remHour.Value = h.ReminderMinutes / 60;
                remMinute.Value = h.ReminderMinutes % 60;
            }
            DayChips.Visibility = kind == ScheduleKind.Weekdays ? Visibility.Visible : Visibility.Collapsed;
            WeeklyPanel.Visibility = kind == ScheduleKind.Weekly ? Visibility.Visible : Visibility.Collapsed;
            ReminderPanel.Visibility = remind ? Visibility.Visible : Visibility.Collapsed;
            DayChips.LayoutTransform = WeeklyPanel.LayoutTransform = ReminderPanel.LayoutTransform = null;
            Anim.Set(DayChips, OpacityProperty, 1);
            Anim.Set(WeeklyPanel, OpacityProperty, 1);
            Anim.Set(ReminderPanel, OpacityProperty, 1);
            EditorError.Text = "";
            BuildStackPicker(h);

            EditorLayer.Visibility = Visibility.Visible;
            Anim.FromTo(EditorDim, OpacityProperty, 0, 1, 180, Anim.Out, 0);
            Anim.FromTo(EditorCard, OpacityProperty, 0, 1, 160, Anim.Out, 0);
            Anim.FromTo(EditorScale, ScaleTransform.ScaleXProperty, 0.92, 1, 340, Anim.SoftSpring, 0);
            Anim.FromTo(EditorScale, ScaleTransform.ScaleYProperty, 0.92, 1, 340, Anim.SoftSpring, 0);
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(delegate { NameBox.Focus(); NameBox.SelectAll(); }));
        }

        // Habit stacking: "after Coffee" ties this habit to one you already do.
        void BuildStackPicker(Habit h)
        {
            StackPicker.Children.Clear();
            long after = h == null ? 0 : h.After;
            Add(StackPicker, "Nothing", 0, after == 0);
            int n = 0;
            foreach (var other in ctl.State.Habits.Active())
            {
                if (h != null && other.Id == h.Id) continue;
                if (++n > 8) break;
                Add(StackPicker, other.Name, other.Id, after == other.Id);
            }
        }

        static void Add(Panel host, string text, long id, bool on)
        {
            host.Children.Add(new RadioButton { Style = ThemeManager.Style("Segment"), GroupName = "stack", Content = text, Tag = id, IsChecked = on, Margin = new Thickness(0, 0, 3, 3) });
        }

        internal void PickStack(long id)
        {
            foreach (RadioButton rb in StackPicker.Children) if ((long)rb.Tag == id) rb.IsChecked = true;
        }

        void CloseEditor()
        {
            if (!EditorOpen) return;
            Anim.To(EditorDim, OpacityProperty, 0, 150, Anim.Out);
            Anim.To(EditorCard, OpacityProperty, 0, 130, Anim.Out, 0, delegate { EditorLayer.Visibility = Visibility.Collapsed; });
            Anim.To(EditorScale, ScaleTransform.ScaleXProperty, 0.96, 150, Anim.In);
            Anim.To(EditorScale, ScaleTransform.ScaleYProperty, 0.96, 150, Anim.In);
        }

        // For the self-test: fill the editor the way a person would and press Save.
        internal void FillAndSave(string name, int iconIndex, int colorIndex, ScheduleKind kind, int mask, int perWeek, int reminderMinutes)
        {
            NameBox.Text = name;
            iconTiles[iconIndex].IsChecked = true;
            swatches[colorIndex].IsChecked = true;
            (kind == ScheduleKind.Daily ? SchedDaily : kind == ScheduleKind.Weekdays ? SchedDays : SchedWeekly).IsChecked = true;
            for (int i = 0; i < 7; i++) dayChips[i].IsChecked = (mask & (1 << i)) != 0;
            foreach (var t in times) t.IsChecked = (int)t.Tag == perWeek;
            ReminderSwitch.IsChecked = reminderMinutes >= 0;
            if (reminderMinutes >= 0) { remHour.Value = reminderMinutes / 60; remMinute.Value = reminderMinutes % 60; }
            Save();
        }

        public string EditorErrorText { get { return EditorError.Text; } }

        void Save()
        {
            string name = HabitStore.NormalizeName(NameBox.Text);
            int mask = 0;
            for (int i = 0; i < 7; i++) if (dayChips[i].IsChecked == true) mask |= 1 << i;
            if (name.Length == 0) { Reject("Give your habit a name."); return; }
            if (SchedDays.IsChecked == true && mask == 0) { Reject("Pick at least one day."); return; }

            var h = editing ?? new Habit();
            h.Name = name;
            foreach (var t in iconTiles) if (t.IsChecked == true) h.Icon = (string)t.Tag;
            foreach (var s in swatches) if (s.IsChecked == true) h.Color = (int)s.Tag;
            h.Kind = SchedWeekly.IsChecked == true ? ScheduleKind.Weekly : SchedDays.IsChecked == true ? ScheduleKind.Weekdays : ScheduleKind.Daily;
            h.DaysMask = h.Kind == ScheduleKind.Weekdays ? mask : 0x7F;
            foreach (var t in times) if (t.IsChecked == true) h.TimesPerWeek = (int)t.Tag;
            h.ReminderMinutes = ReminderSwitch.IsChecked == true ? remHour.Value * 60 + remMinute.Value : -1;
            foreach (RadioButton rb in StackPicker.Children) if (rb.IsChecked == true) h.After = (long)rb.Tag;

            if (editing == null)
            {
                var added = ctl.AddHabit(h);
                if (added != null) selectedId = added.Id;
            }
            else
            {
                ctl.UpdateHabit(h);
            }
            CloseEditor();
            Refresh();
        }

        void Reject(string message)
        {
            EditorError.Text = message;
            var shake = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(300) };
            double[] xs = { 0, -8, 8, -5, 3, 0 };
            for (int i = 0; i < xs.Length; i++) shake.KeyFrames.Add(new LinearDoubleKeyFrame(xs[i], TimeSpan.FromMilliseconds(i * 60)));
            EditorShake.BeginAnimation(TranslateTransform.XProperty, shake);
            NameBox.Focus();
        }
    }
}
