using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Dailybolt.Core;

namespace Dailybolt
{
    public partial class TaskRow : UserControl
    {
        // WPF freezes text decorations, so the strike gets its own brush (rebuilt on theme change).
        static TextDecorationCollection strike;
        static Color strikeColor;

        bool bound, done, hasTimer, editing;
        string text;

        internal event Action<TaskRow> ToggleRequested, DeleteRequested, TimerRequested, MenuRequested, Clicked;
        internal event Action<TaskRow, string> RenameCommitted, NotesChanged;

        string notes = "";
        bool notesOpen, syncingNotes, pressed, selected;
        int priority = -1;
        string dueKey = "", tagKey;

        public TaskRow()
        {
            ThemeManager.Attach(Resources);
            InitializeComponent();
            TextShade.Add(Label);

            Check.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                Raise(ToggleRequested);
            };
            box = new PixelCheck(30, 3);
            Check.Children.Add(box);
            Check.MouseEnter += delegate { box.Hot = true; };
            Check.MouseLeave += delegate { box.Hot = false; };

            Root.MouseEnter += delegate
            {
                Anim.Fade(HoverBg, 1, 120);
                Anim.Fade(Actions, 1, 120);
                Anim.Fade(Chevron, ChevronRest, 120); // with no notes, the way into them shows on hover
            };
            Root.MouseLeave += delegate
            {
                Anim.Fade(HoverBg, 0, 220);
                Anim.Fade(Actions, 0, 220);
                Anim.Fade(Chevron, ChevronRest, 220);
            };
            Root.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                pressed = !editing; // the check, notes arrow and buttons handle their own presses
                if (e.ClickCount == 2 && !editing)
                {
                    e.Handled = true;
                    Raise(TimerRequested);
                }
            };
            Root.MouseLeftButtonUp += delegate
            {
                if (!pressed) return;
                pressed = false;
                Raise(Clicked);
            };
            Root.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (editing) return;
                e.Handled = true;
                Raise(MenuRequested);
            };
            TimerBtn.Click += delegate { Raise(TimerRequested); };
            DeleteBtn.Click += delegate { Raise(DeleteRequested); };

            Editor.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter) { e.Handled = true; CommitRename(); }
                else if (e.Key == Key.Escape) { e.Handled = true; EndRename(); }
            };
            Editor.LostKeyboardFocus += delegate { CommitRename(); };

            NotesToggle.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true; // also keeps a double-click here from opening the timer
                ToggleNotes();
            };
            NotesBtn.Click += delegate { ToggleNotes(); };
            NotesToggle.MouseEnter += delegate { Anim.Fade(Chevron, 1, 120); };
            NotesToggle.MouseLeave += delegate { Anim.Fade(Chevron, ChevronRest, 200); };
            NotesBox.TextChanged += delegate
            {
                NotesPlaceholder.Visibility = NotesBox.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden;
                if (syncingNotes) return;
                var h = NotesChanged;
                if (h != null) h(this, NotesBox.Text); // saved as you type
            };
            NotesBox.KeyDown += delegate(object s, KeyEventArgs e)
            {
                bool ctrlEnter = e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control;
                if (e.Key != Key.Escape && !ctrlEnter) return;
                e.Handled = true;
                if (notesOpen) ToggleNotes();
            };
            UpdateNotesPreview();
        }

        public bool NotesOpen { get { return notesOpen; } }
        public string NotesPreviewText { get { return NotesPreview.Text; } }

        double ChevronRest { get { return notes.Length == 0 ? (Root.IsMouseOver ? 0.6 : 0) : 0.9; } }

        internal void ToggleNotes()
        {
            notesOpen = !notesOpen;
            Anim.Reveal(NotesArea, notesOpen, 220);
            Anim.To(ChevronTurn, RotateTransform.AngleProperty, notesOpen ? 180 : 0, 320, Anim.Spring);
            Anim.Fade(NotesPreview, notesOpen ? 0 : 1, 150);
            UpdateMetaRow();
            if (notesOpen)
            {
                NotesBox.Focus();
                NotesBox.CaretIndex = NotesBox.Text.Length;
            }
            else if (NotesBox.IsKeyboardFocusWithin)
            {
                Keyboard.ClearFocus();
            }
        }

        // For the self-test: behaves exactly like typing into the notes box.
        internal void TypeNotes(string text)
        {
            NotesBox.Text = text;
        }

        void UpdateNotesPreview()
        {
            int nl = notes.IndexOf('\n');
            NotesPreview.Text = nl < 0 ? notes : notes.Substring(0, nl) + " …";
            Chevron.Opacity = NotesToggle.IsMouseOver ? 1 : ChevronRest;
            UpdateMetaRow();
        }

        // The line under the title only takes room when it has something to show
        // (notes, a due date, tags); otherwise notes open from the hover buttons.
        void UpdateMetaRow()
        {
            bool any = notes.Length > 0 || notesOpen || DueChip.Visibility == Visibility.Visible || TagHost.Children.Count > 0;
            MetaRow.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
            NotesBtn.Visibility = any ? Visibility.Collapsed : Visibility.Visible; // the arrow on that line does the job
        }

        // Pressed on the row's body, not on a control: a place a drag may start from.
        internal bool IsGrip(DependencyObject source)
        {
            for (var d = source; d != null && d != this; d = VisualTreeHelper.GetParent(d) ?? LogicalTreeHelper.GetParent(d))
                if (d == Check || d == NotesToggle || d == Actions || d == Editor || d == NotesArea) return false;
            return !editing;
        }

        internal void CancelPress() { pressed = false; }

        internal TranslateTransform Shift { get { return RowShift; } }

        internal bool Selected
        {
            get { return selected; }
            set
            {
                if (selected == value) return;
                selected = value;
                // Collapsed when unused: the dot's list draws on the CPU, so idle layers cost frames.
                if (value)
                {
                    SelRing.Visibility = Visibility.Visible;
                    Anim.Fade(SelRing, 1, 120);
                }
                else Anim.To(SelRing, OpacityProperty, 0, 200, Anim.Out, 0, delegate { if (!selected) SelRing.Visibility = Visibility.Collapsed; });
            }
        }

        public string DueLabel { get { return DueChip.Visibility == Visibility.Visible ? DueText.Text : ""; } }
        public int TagCount { get { return TagHost.Children.Count; } }
        public Brush CheckRingBrush { get { return box.Ring; } }
        public FrameworkElement CheckBox { get { return Check; } }
        readonly PixelCheck box;

        public long Id { get; private set; }
        public bool IsDone { get { return done; } }
        public bool IsEditing { get { return editing; } }
        public string Text { get { return text; } }

        internal void Bind(TodoItem item, bool animate)
        {
            Id = item.Id;
            if (text != item.Text)
            {
                text = item.Text;
                Label.Text = text;
            }
            if (notes != item.Notes)
            {
                notes = item.Notes;
                UpdateNotesPreview();
                // Never rewrite the box under the user's cursor; it's the source of the change.
                if (!NotesBox.IsKeyboardFocused)
                {
                    syncingNotes = true;
                    NotesBox.Text = notes;
                    syncingNotes = false;
                }
            }
            SetDone(item.Done, animate && bound);
            ShowMeta(item);
            bound = true;
        }

        // Priority colours the check ring; due date and tags sit under the title.
        void ShowMeta(TodoItem item)
        {
            if (item.Priority != priority)
            {
                priority = item.Priority;
                box.Ring = priority == 0 ? null : PriorityBrush(priority);
                Check.ToolTip = priority == 0 ? "Mark done" : "Mark done (" + TaskQuery.PriorityName(priority).ToLowerInvariant() + ")";
            }

            var today = Days.Key(DateTime.Now);
            int state = item.Done ? 2 : TaskQuery.DueState(item, today);
            string key = item.HasDue ? item.Due.Ticks + "|" + today.Ticks + "|" + state : "";
            if (key != dueKey)
            {
                dueKey = key;
                DueChip.Visibility = item.HasDue ? Visibility.Visible : Visibility.Collapsed;
                if (item.HasDue)
                {
                    DueText.Text = TaskQuery.DueLabel(item.Due, today);
                    string brush = state == -1 ? "B.Danger" : state == 0 ? "B.Progress" : "B.Muted";
                    DueText.SetResourceReference(TextBlock.ForegroundProperty, brush);
                    DueGlyph.SetResourceReference(TextBlock.ForegroundProperty, brush);
                    DueChip.ToolTip = (state == -1 ? "Overdue: " : "Due ") + item.Due.ToString("dddd d MMMM", System.Globalization.CultureInfo.CurrentCulture);
                }
            }

            string tags = string.Join(",", item.Tags);
            if (tags != tagKey)
            {
                tagKey = tags;
                TagHost.Children.Clear();
                foreach (var g in item.Tags)
                {
                    var tb = new TextBlock { Text = "#" + g, FontSize = 11.5, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
                    tb.SetResourceReference(TextBlock.ForegroundProperty, "B.AccentText");
                    TagHost.Children.Add(tb);
                }
            }
            UpdateMetaRow();
        }

        static readonly Brush[] priorityBrushes = new Brush[4];

        // Low blue, medium amber, high rose: the same in both themes, readable on either.
        internal static Brush PriorityBrush(int p)
        {
            if (priorityBrushes[p] == null)
            {
                var b = new SolidColorBrush(p == 3 ? Color.FromRgb(0xF0, 0x38, 0x48) : p == 2 ? Color.FromRgb(0xFF, 0x7A, 0x10) : Color.FromRgb(0x3E, 0xB0, 0xF0));
                b.Freeze();
                priorityBrushes[p] = b;
            }
            return priorityBrushes[p];
        }

        void SetDone(bool value, bool animate)
        {
            if (bound && value == done) return;
            done = value;
            double k = animate ? 1 : 0;
            if (done)
            {
                Label.TextDecorations = Strike();
                box.SetOn(true, animate);
                Anim.To(Label, UIElement.OpacityProperty, 0.45, 260 * k, Anim.Out);
            }
            else
            {
                Label.TextDecorations = null;
                box.SetOn(false, false);
                Anim.To(Label, UIElement.OpacityProperty, 1, 200 * k, Anim.Out);
            }
        }

        static TextDecorationCollection Strike()
        {
            var color = ThemeManager.Target("B.Muted");
            if (strike == null || color != strikeColor)
            {
                strikeColor = color;
                var pen = new Pen(new SolidColorBrush(color), 1.3);
                strike = new TextDecorationCollection { new TextDecoration(TextDecorationLocation.Strikethrough, pen, 0, TextDecorationUnit.FontRecommended, TextDecorationUnit.FontRecommended) };
                strike.Freeze();
            }
            return strike;
        }

        internal void RefreshStrike()
        {
            if (done) Label.TextDecorations = Strike();
        }

        internal void SetTimer(bool on, string remaining)
        {
            if (on != hasTimer)
            {
                hasTimer = on;
                Anim.Fade(TimerGlow, on ? 1 : 0, 220);
                if (on)
                {
                    Badge.Visibility = Visibility.Visible;
                    var st = new ScaleTransform(0.5, 0.5);
                    Badge.RenderTransformOrigin = new Point(0.5, 0.5);
                    Badge.RenderTransform = st;
                    Anim.Scale(st, 1, 380, Anim.Spring);
                }
                else
                {
                    Badge.Visibility = Visibility.Collapsed;
                }
            }
            if (on) BadgeText.Text = remaining;
        }

        // A freshly added row unfolds into place.
        internal void AnimateIn()
        {
            Anim.FromTo(RowGrow, ScaleTransform.ScaleYProperty, 0, 1, 220, Anim.Out, 0);
            Anim.FromTo(this, UIElement.OpacityProperty, 0, 1, 220, Anim.Out, 50);
            Anim.FromTo(RowShift, TranslateTransform.YProperty, -8, 0, 340, Anim.Spring, 0);
        }

        internal void AnimateOut(Action removed)
        {
            IsHitTestVisible = false;
            Anim.To(RowShift, TranslateTransform.XProperty, 40, 200, Anim.In);
            Anim.To(this, UIElement.OpacityProperty, 0, 170, Anim.Out);
            Anim.To(RowGrow, ScaleTransform.ScaleYProperty, 0, 210, Anim.Out, 90, removed);
        }

        internal void BeginRename()
        {
            if (editing) return;
            editing = true;
            Editor.Text = text;
            Label.Visibility = Visibility.Hidden;
            Editor.Visibility = Visibility.Visible;
            Anim.FromTo(Editor, UIElement.OpacityProperty, 0, 1, 150, Anim.Out, 0);
            Editor.Focus();
            Editor.SelectAll();
        }

        void CommitRename()
        {
            if (!editing) return;
            string value = Editor.Text;
            EndRename();
            var h = RenameCommitted;
            if (h != null) h(this, value);
        }

        void EndRename()
        {
            if (!editing) return;
            editing = false;
            Editor.Visibility = Visibility.Collapsed;
            Label.Visibility = Visibility.Visible;
        }

        void Raise(Action<TaskRow> handler)
        {
            if (handler != null) handler(this);
        }
    }
}
