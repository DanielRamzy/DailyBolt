using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Dailybolt.Core;

namespace Dailybolt
{
    // The dot's list with room to plan: views, search, tags, details, drag to reorder.
    // Everything goes through the controller, so the dot and Today update live too.
    public partial class TasksPage : UserControl
    {
        static readonly TaskView[] Views = { TaskView.All, TaskView.Today, TaskView.Upcoming, TaskView.NoDate, TaskView.Completed };
        static readonly string[] ViewNames = { "All", "Today", "Upcoming", "No date", "Completed" };

        readonly Controller ctl;
        readonly TaskRowList rows;
        readonly MiniCalendar calendar = new MiniCalendar();
        readonly RadioButton[] viewButtons = new RadioButton[5];
        readonly TextBlock[] viewCounts = new TextBlock[5];
        readonly RadioButton[] prio;
        readonly DispatcherTimer deleteArm = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };

        TaskView view = TaskView.All;
        string tag, search = "", tagBarKey;
        long selectedId;
        bool syncing, deleteArmed;

        // Drag state.
        TaskRow dragRow;
        Point dragStart;
        bool dragging;
        List<TaskRow> dragOthers;
        int dragFrom, dragTarget;

        internal TasksPage(Controller controller)
        {
            ThemeManager.Attach(Resources);
            InitializeComponent();
            ctl = controller;
            prio = new[] { Prio0, Prio1, Prio2, Prio3 };
            rows = new TaskRowList(TaskHost, MakeRow);
            rows.LingerEnded += Refresh;
            CalHost.Child = calendar;

            BuildViewBar();
            WireList();
            WireDetail();
            WireDrag();

            PreviewKeyDown += OnKey;
            IsVisibleChanged += delegate { if (IsVisible && Stale) Refresh(); };
            viewButtons[0].IsChecked = true;
            Refresh();
        }

        // ---------- for the dashboard and the self-test ----------

        public TaskView View { get { return view; } }
        public string TagFilter { get { return tag; } }
        public long SelectedId { get { return selectedId; } }
        public bool DetailOpen { get { return DetailCard.Visibility == Visibility.Visible; } }
        public int RowCount { get { return rows.Count; } }
        public string SummaryText { get { return Summary.Text; } }
        public string EmptyTitleText { get { return Empty.Visibility == Visibility.Visible ? EmptyTitle.Text : ""; } }
        public int TagChipCount { get { return TagBar.Children.Count; } }
        public string ViewCount(TaskView v) { return viewCounts[Array.IndexOf(Views, v)].Text; }
        public int CalendarMonth { get { return calendar.Month.Month; } }
        internal TaskRow RowFor(long id) { return rows.RowFor(id); }

        // Rows in the order they're shown (rows leaving the list are skipped).
        internal List<long> ShownOrder()
        {
            var list = new List<long>();
            foreach (var r in LiveRows()) list.Add(r.Id);
            return list;
        }

        public void FocusAdd()
        {
            if (view == TaskView.Completed) SetView(TaskView.All);
            AddInput.Focus();
        }

        public void FocusSearch()
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
        }

        public void SetView(TaskView v)
        {
            viewButtons[Array.IndexOf(Views, v)].IsChecked = true; // Checked -> ApplyView
        }

        public void SetTagFilter(string t)
        {
            tag = string.IsNullOrEmpty(t) ? null : t;
            tagBarKey = null; // repaint the chips
            Refresh();
        }

        public void SetSearch(string text) { SearchBox.Text = text; }

        internal void TypeAndEnter(string text)
        {
            AddInput.Text = text;
            Add();
        }

        // ---------- building ----------

        TaskRow MakeRow()
        {
            var row = ctl.MakeTaskRow(ctl.OpenTimerFor);
            row.Clicked += r => Select(r.Id == selectedId ? 0 : r.Id);
            return row;
        }

        void BuildViewBar()
        {
            TextShade.SetOff(ViewBar, true); // Jersey labels whose colour flips when picked, like every other key
            for (int i = 0; i < Views.Length; i++)
            {
                var v = Views[i];
                var count = new TextBlock { Margin = new Thickness(7, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Opacity = 0.75 };
                var content = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 0, 6, 0) };
                content.Children.Add(new TextBlock { Text = ViewNames[i].ToUpperInvariant(), VerticalAlignment = VerticalAlignment.Center });
                content.Children.Add(count);
                var b = new RadioButton { Content = content, GroupName = "taskview", Height = 30 };
                b.SetResourceReference(StyleProperty, "Segment");
                b.ToolTip = i == 1 ? "Due today, and anything overdue" : i == 2 ? "Due after today, soonest first" : null;
                b.Checked += delegate { ApplyView(v); };
                viewButtons[i] = b;
                viewCounts[i] = count;
                ViewBar.Children.Add(b);
            }
        }

        void ApplyView(TaskView v)
        {
            if (v == view && IsLoaded) return;
            view = v;
            bool done = v == TaskView.Completed;
            AddBox.Visibility = done ? Visibility.Collapsed : Visibility.Visible;
            CompletedBar.Visibility = done ? Visibility.Visible : Visibility.Collapsed;
            // A different kind of list: rebuild without the slide-out of every row.
            rows.Sync(new List<TodoItem>(), false, null);
            Refresh();
            ListScroll.ScrollToTop();
        }

        void WireList()
        {
            AddInput.TextChanged += delegate { AddPlaceholder.Visibility = AddInput.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden; };
            AddInput.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter) { e.Handled = true; Add(); }
                else if (e.Key == Key.Escape && AddInput.Text.Length > 0) { e.Handled = true; AddInput.Text = ""; }
            };
            SearchBox.TextChanged += delegate
            {
                search = SearchBox.Text.Trim();
                SearchPlaceholder.Visibility = SearchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden;
                SearchClear.Visibility = SearchBox.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
                Refresh();
            };
            SearchClear.Click += delegate { SearchBox.Text = ""; };
            ClearAllBtn.Click += delegate { ctl.ClearCompleted(); };
        }

        // New tasks land in the view you're looking at: Today gets today's date, a tag filter adds its tag.
        void Add()
        {
            string text = AddInput.Text;
            if (TodoStore.Normalize(text).Length == 0) return;
            if (view == TaskView.Today) text = "@today " + text; // a typed @date later in the line wins
            if (tag != null) text += " #" + tag;
            if (ctl.AddTask(text) != null) AddInput.Text = "";
            else Shake(AddBox);
        }

        static void Shake(FrameworkElement el)
        {
            var t = new TranslateTransform();
            el.RenderTransform = t;
            var a = new System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(320) };
            foreach (var x in new[] { -6.0, 6, -4, 4, 0 }) a.KeyFrames.Add(new System.Windows.Media.Animation.EasingDoubleKeyFrame(x));
            t.BeginAnimation(TranslateTransform.XProperty, a);
        }

        // ---------- refresh ----------

        internal bool Stale; // tasks changed while this page was hidden

        internal void Refresh()
        {
            if (dragging) return; // the drop refreshes
            Stale = false;
            var today = ctl.Today;
            var all = ctl.State.Tasks.Snapshot();

            int open = 0, dueToday = 0, overdue = 0;
            var counts = new int[5];
            foreach (var t in all)
            {
                for (int i = 0; i < Views.Length; i++) if (TaskQuery.InView(t, Views[i], today)) counts[i]++;
                if (t.Done) continue;
                open++;
                int st = TaskQuery.DueState(t, today);
                if (st == 0) dueToday++;
                else if (st == -1) overdue++;
            }
            for (int i = 0; i < 5; i++) viewCounts[i].Text = counts[i].ToString(CultureInfo.InvariantCulture);
            var parts = new List<string> { open == 0 ? "Nothing open" : open + " open" };
            if (dueToday > 0) parts.Add(dueToday + " due today");
            if (overdue > 0) parts.Add(overdue + " overdue");
            Summary.Text = string.Join(" · ", parts);

            ShowTagBar(TaskQuery.TagCounts(all));

            bool doneView = view == TaskView.Completed;
            List<TodoItem> ordered = doneView ? ctl.State.Tasks.Completed() : view == TaskView.Upcoming ? TaskQuery.SortByDue(all) : all;
            var added = rows.Sync(ordered, IsVisible, t => FitsView(t, today) && TaskQuery.Matches(t, search, tag), doneView);
            if (added != null) added.BringIntoView();

            foreach (var r in rows.Rows) r.Selected = r.Id == selectedId;
            CompletedText.Text = counts[4] == 1 ? "1 finished task" : counts[4] + " finished tasks";
            ClearAllBtn.Visibility = counts[4] > 0 ? Visibility.Visible : Visibility.Collapsed;
            ShowEmpty();

            var sel = selectedId == 0 ? null : ctl.State.Tasks.Find(selectedId);
            if (selectedId != 0 && sel == null) Select(0);
            else if (sel != null) FillDetail(sel);
        }

        // The view's rule, ignoring "done" for open views so a just-checked task can linger.
        bool FitsView(TodoItem t, DateTime today)
        {
            switch (view)
            {
                case TaskView.Today: return t.HasDue && t.Due <= today;
                case TaskView.Upcoming: return t.HasDue && t.Due > today;
                case TaskView.NoDate: return !t.HasDue;
                case TaskView.Completed: return t.Done;
                default: return true;
            }
        }

        void ShowEmpty()
        {
            bool empty = rows.Count == 0;
            Empty.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            if (!empty) return;
            if (search.Length > 0 || tag != null)
            {
                EmptyTitle.Text = "No matches";
                EmptyText.Text = "Nothing here matches " + (search.Length > 0 ? "“" + search + "”" : "#" + tag) + ". Try another word or view.";
                return;
            }
            switch (view)
            {
                case TaskView.Today:
                    EmptyTitle.Text = "Today is clear";
                    EmptyText.Text = "Nothing due today. Add one thing worth doing, or enjoy the space.";
                    break;
                case TaskView.Upcoming:
                    EmptyTitle.Text = "Nothing scheduled";
                    EmptyText.Text = "Give a task a date with @tomorrow or @fri, or pick one in its details.";
                    break;
                case TaskView.NoDate:
                    EmptyTitle.Text = "Everything has a date";
                    EmptyText.Text = "Tasks without a due date show up here.";
                    break;
                case TaskView.Completed:
                    EmptyTitle.Text = "Nothing finished yet";
                    EmptyText.Text = "Tasks you check off land here. Un-check one to bring it back.";
                    break;
                default:
                    EmptyTitle.Text = "A clean slate";
                    EmptyText.Text = "Add your first task above. Try “Call the dentist @tomorrow !!”.";
                    break;
            }
        }

        void ShowTagBar(List<KeyValuePair<string, int>> tags)
        {
            if (tag != null && !tags.Exists(kv => string.Equals(kv.Key, tag, StringComparison.OrdinalIgnoreCase)) && view != TaskView.Completed)
                tag = null; // the last task with that tag is gone
            var key = new System.Text.StringBuilder(tag ?? "");
            foreach (var kv in tags) key.Append('|').Append(kv.Key).Append(':').Append(kv.Value);
            if (key.ToString() == tagBarKey) return;
            tagBarKey = key.ToString();

            TagBar.Children.Clear();
            TagBar.Visibility = tags.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            foreach (var kv in tags)
            {
                string name = kv.Key;
                bool on = string.Equals(name, tag, StringComparison.OrdinalIgnoreCase);
                var label = new TextBlock();
                label.Inlines.Add(new System.Windows.Documents.Run("#" + name.ToUpperInvariant()));
                label.Inlines.Add(new System.Windows.Documents.Run("  " + kv.Value));
                var chip = new Button { Content = label, Height = 28, Margin = new Thickness(0, 0, 6, 6), ToolTip = on ? "Show all tags" : "Only #" + name };
                chip.SetResourceReference(StyleProperty, on ? "PillButton" : "ChipButton");
                chip.Click += delegate { SetTagFilter(on ? null : name); };
                TagBar.Children.Add(chip);
            }
        }

        IEnumerable<TaskRow> LiveRows()
        {
            foreach (var child in TaskHost.Children)
            {
                var r = child as TaskRow;
                if (r != null && rows.RowFor(r.Id) == r) yield return r;
            }
        }

        // ---------- details ----------

        internal void Select(long id)
        {
            bool wasOpen = selectedId != 0;
            selectedId = id;
            foreach (var r in rows.Rows) r.Selected = r.Id == id;
            DisarmDelete();
            if (id == 0)
            {
                if (!wasOpen) return;
                Anim.To(DetailShift, TranslateTransform.XProperty, 24, 160, Anim.In);
                Anim.To(DetailCard, OpacityProperty, 0, 160, Anim.In, 0, delegate { if (selectedId == 0) DetailCard.Visibility = Visibility.Collapsed; });
                return;
            }
            var item = ctl.State.Tasks.Find(id);
            if (item == null) { Select(0); return; }
            DetailCard.Visibility = Visibility.Visible;
            if (!wasOpen)
            {
                Anim.FromTo(DetailShift, TranslateTransform.XProperty, 24, 0, 300, Anim.Out, 0);
                Anim.FromTo(DetailCard, OpacityProperty, 0, 1, 200, Anim.Out, 0);
            }
            FillDetail(item);
            var row = rows.RowFor(id);
            if (row != null) row.BringIntoView();
        }

        void FillDetail(TodoItem item)
        {
            syncing = true;
            var today = ctl.Today;
            if (!TitleBox.IsKeyboardFocused) TitleBox.Text = item.Text;
            calendar.Show(item.HasDue ? item.Due : DateTime.MinValue, today);
            prio[item.Priority].IsChecked = true;
            ShowDetailTags(item);
            if (!NotesBox.IsKeyboardFocused && NotesBox.Text != item.Notes) NotesBox.Text = item.Notes;
            NotesPlaceholder.Visibility = NotesBox.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden;
            DoneBtn.Content = item.Done ? "Restore" : "Mark done";
            TimerBtn.Visibility = item.Done ? Visibility.Collapsed : Visibility.Visible;
            syncing = false;
        }

        void ShowDetailTags(TodoItem item)
        {
            for (int i = DetailTags.Children.Count - 1; i >= 0; i--)
                if (DetailTags.Children[i] != TagInputBox) DetailTags.Children.RemoveAt(i);
            int at = 0;
            foreach (var g in item.Tags)
            {
                string name = g;
                var chip = new Button { Height = 30, Margin = new Thickness(0, 0, 6, 6), ToolTip = "Remove #" + name };
                var content = new StackPanel { Orientation = Orientation.Horizontal };
                content.Children.Add(new TextBlock { Text = "#" + name, VerticalAlignment = VerticalAlignment.Center });
                var x = new PixelGlyph { Glyph = "x", FontSize = 11, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Opacity = 0.8 };
                content.Children.Add(x);
                chip.Content = content;
                chip.SetResourceReference(StyleProperty, "ChipButton");
                chip.Click += delegate
                {
                    var t = ctl.State.Tasks.Find(selectedId);
                    if (t == null) return;
                    var list = new List<string>(t.Tags);
                    list.RemoveAll(s => s == name);
                    ctl.SetTaskTags(selectedId, list);
                };
                DetailTags.Children.Insert(at++, chip);
            }
            TagInputBox.Visibility = item.Tags.Count >= TodoStore.MaxTags ? Visibility.Collapsed : Visibility.Visible;
        }

        void WireDetail()
        {
            DetailClose.Click += delegate { Select(0); };
            TitleBox.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter) { e.Handled = true; CommitTitle(); Keyboard.ClearFocus(); }
                else if (e.Key == Key.Escape)
                {
                    e.Handled = true;
                    var t = ctl.State.Tasks.Find(selectedId);
                    if (t != null) TitleBox.Text = t.Text;
                    Keyboard.ClearFocus();
                }
            };
            TitleBox.LostKeyboardFocus += delegate { CommitTitle(); };

            var today = (Func<DateTime>)(() => ctl.Today);
            DueToday.Click += delegate { ctl.SetTaskDue(selectedId, today()); };
            DueTomorrow.Click += delegate { ctl.SetTaskDue(selectedId, today().AddDays(1)); };
            DueNextWeek.Click += delegate
            {
                var d = today();
                ctl.SetTaskDue(selectedId, d.AddDays(7 - ((int)d.DayOfWeek + 6) % 7)); // next Monday
            };
            DueClear.Click += delegate { ctl.SetTaskDue(selectedId, DateTime.MinValue); };
            calendar.Picked += d =>
            {
                var t = ctl.State.Tasks.Find(selectedId);
                ctl.SetTaskDue(selectedId, t != null && t.Due == d ? DateTime.MinValue : d); // clicking the date again clears it
            };

            for (int i = 0; i < prio.Length; i++)
            {
                int p = i;
                prio[i].Checked += delegate { if (!syncing) ctl.SetTaskPriority(selectedId, p); };
            }

            TagInput.TextChanged += delegate { TagPlaceholder.Visibility = TagInput.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden; };
            TagInput.KeyDown += delegate(object s, KeyEventArgs e)
            {
                var t = ctl.State.Tasks.Find(selectedId);
                if (t == null) return;
                if (e.Key == Key.Enter || e.Key == Key.Space || e.Key == Key.OemComma)
                {
                    e.Handled = true;
                    string name = TodoStore.NormalizeTag(TagInput.Text);
                    if (name.Length == 0) return;
                    var list = new List<string>(t.Tags) { name };
                    ctl.SetTaskTags(selectedId, list);
                    TagInput.Text = "";
                }
                else if (e.Key == Key.Back && TagInput.Text.Length == 0 && t.Tags.Count > 0)
                {
                    e.Handled = true;
                    var list = new List<string>(t.Tags);
                    list.RemoveAt(list.Count - 1);
                    ctl.SetTaskTags(selectedId, list);
                }
            };

            NotesBox.TextChanged += delegate
            {
                NotesPlaceholder.Visibility = NotesBox.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden;
                if (!syncing) ctl.SetNotes(selectedId, NotesBox.Text); // saved as you type
            };

            DoneBtn.Click += delegate { ctl.ToggleTask(selectedId); };
            TimerBtn.Click += delegate { ctl.OpenTimerFor(selectedId); };
            deleteArm.Tick += delegate { DisarmDelete(); };
            DeleteBtn.Click += delegate
            {
                if (!deleteArmed)
                {
                    deleteArmed = true;
                    DeleteBtn.Content = "Click to confirm";
                    deleteArm.Start();
                    return;
                }
                long id = selectedId;
                DisarmDelete();
                Select(0);
                ctl.RemoveTask(id);
            };
        }

        void DisarmDelete()
        {
            deleteArm.Stop();
            deleteArmed = false;
            DeleteBtn.Content = "Delete";
        }

        void CommitTitle()
        {
            var t = ctl.State.Tasks.Find(selectedId);
            if (t == null) return;
            if (TodoStore.Normalize(TitleBox.Text).Length == 0) TitleBox.Text = t.Text; // a task needs a name
            else ctl.RenameTask(selectedId, TitleBox.Text);
        }

        // ---------- keyboard ----------

        void OnKey(object sender, KeyEventArgs e)
        {
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key == Key.Escape)
            {
                if (SearchBox.IsKeyboardFocused && SearchBox.Text.Length > 0) { SearchBox.Text = ""; e.Handled = true; }
                else if (selectedId != 0 && !(Keyboard.FocusedElement is TextBox)) { Select(0); e.Handled = true; }
                return;
            }
            // Alt+Up / Alt+Down move the selected task (keyboard twin of dragging).
            if (Keyboard.Modifiers == ModifierKeys.Alt && (key == Key.Up || key == Key.Down) && selectedId != 0)
            {
                e.Handled = true;
                MoveSelected(key == Key.Down ? 1 : -1);
            }
        }

        internal bool CanReorder { get { return view != TaskView.Upcoming && view != TaskView.Completed; } }

        internal void MoveSelected(int step)
        {
            if (!CanReorder) return;
            var order = ShownOrder();
            int i = order.IndexOf(selectedId), j = i + step;
            if (i < 0 || j < 0 || j >= order.Count) return;
            ctl.MoveTask(selectedId, order[j], step > 0);
        }

        // ---------- drag to reorder ----------
        // The row lifts and follows the mouse; the others slide aside to show where it will land.

        void WireDrag()
        {
            TaskHost.PreviewMouseLeftButtonDown += (s, e) =>
            {
                dragRow = null;
                if (!CanReorder) return;
                var src = e.OriginalSource as DependencyObject;
                var row = FindRow(src);
                if (row == null || row.IsDone || !row.IsGrip(src)) return;
                dragRow = row;
                dragStart = e.GetPosition(TaskHost);
            };
            TaskHost.PreviewMouseMove += (s, e) =>
            {
                if (dragRow == null) return;
                if (dragging && !TaskHost.IsMouseCaptured) return; // not a mouse drag (keyboard/self-test): ignore stray moves
                if (e.LeftButton != MouseButtonState.Pressed) { CancelDrag(); return; }
                double dy = e.GetPosition(TaskHost).Y - dragStart.Y;
                if (!dragging)
                {
                    if (Math.Abs(dy) < 6) return;
                    if (!BeginDrag(dragRow)) { dragRow = null; return; }
                    TaskHost.CaptureMouse();
                }
                DragBy(dy);
            };
            TaskHost.PreviewMouseLeftButtonUp += (s, e) =>
            {
                if (!dragging) { dragRow = null; return; }
                e.Handled = true;
                EndDrag();
            };
            TaskHost.LostMouseCapture += delegate { if (dragging) EndDrag(); };
        }

        static TaskRow FindRow(DependencyObject d)
        {
            while (d != null)
            {
                var r = d as TaskRow;
                if (r != null) return r;
                d = VisualTreeHelper.GetParent(d) ?? LogicalTreeHelper.GetParent(d);
            }
            return null;
        }

        internal bool BeginDrag(TaskRow row)
        {
            dragOthers = new List<TaskRow>(LiveRows());
            dragFrom = dragOthers.IndexOf(row);
            if (dragFrom < 0 || dragOthers.Count < 2) return false;
            dragRow = row;
            dragging = true;
            dragTarget = dragFrom;
            row.CancelPress();
            Panel.SetZIndex(row, 10);
            Anim.To(row, OpacityProperty, 0.9, 120, Anim.Out);
            return true;
        }

        internal void DragBy(double dy)
        {
            if (!dragging) return;
            Anim.Set(dragRow.Shift, TranslateTransform.YProperty, dy);
            double h = dragRow.ActualHeight;
            // Where the lifted row's middle is, measured against the others' resting middles.
            double mid = Top(dragFrom) + dy + h / 2;
            int target = dragFrom;
            for (int i = 0; i < dragOthers.Count; i++)
            {
                if (i == dragFrom) continue;
                double center = Top(i) + dragOthers[i].ActualHeight / 2;
                if (i < dragFrom && mid < center) { target = i; break; }
                if (i > dragFrom && mid > center) target = i;
            }
            if (target == dragTarget) return;
            dragTarget = target;
            for (int i = 0; i < dragOthers.Count; i++)
            {
                if (i == dragFrom) continue;
                double shift = (i >= target && i < dragFrom) ? h : (i <= target && i > dragFrom) ? -h : 0;
                Anim.To(dragOthers[i].Shift, TranslateTransform.YProperty, shift, 170, Anim.Out);
            }
        }

        // Resting top of a row. The slide offset lives on an inner grid, so layout ignores it.
        double Top(int i)
        {
            return dragOthers[i].TranslatePoint(new Point(0, 0), TaskHost).Y;
        }

        internal void EndDrag()
        {
            if (!dragging) return;
            dragging = false;
            if (TaskHost.IsMouseCaptured) TaskHost.ReleaseMouseCapture();
            var row = dragRow;
            dragRow = null;
            double dy = row.Shift.Y;
            int from = dragFrom, target = dragTarget;
            double moved = 0;
            if (target > from) for (int i = from + 1; i <= target; i++) moved += dragOthers[i].ActualHeight;
            else for (int i = target; i < from; i++) moved -= dragOthers[i].ActualHeight;
            foreach (var r in dragOthers) Anim.Set(r.Shift, TranslateTransform.YProperty, 0);
            Panel.SetZIndex(row, 0);
            Anim.To(row, OpacityProperty, 1, 150, Anim.Out);

            if (target != from) ctl.MoveTask(row.Id, dragOthers[target].Id, target > from); // -> Refresh puts the row in its new slot
            else Refresh();
            // Settle: start from where it was dropped and spring into the slot.
            Anim.Set(row.Shift, TranslateTransform.YProperty, dy - moved);
            Anim.To(row.Shift, TranslateTransform.YProperty, 0, 280, Anim.SoftSpring);
            dragOthers = null;
        }

        void CancelDrag()
        {
            if (dragging) EndDrag();
            dragRow = null;
        }
    }
}
