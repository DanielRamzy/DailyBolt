using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Dailybolt.Core;

namespace Dailybolt
{
    // Quick notes: a list on the left, the open note on the right. The note reads as
    // markdown-lite; click it to edit the plain text, Esc or click away to read it again.
    // Typing saves itself; empty notes vanish when you leave them.
    public partial class NotesPage : UserControl
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        readonly Controller ctl;
        readonly NoteStore store;
        readonly DispatcherTimer saveSoon = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        readonly DispatcherTimer arm = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        Button armed;
        bool trash, editing;
        long openId;
        string search = "";

        internal bool Stale; // notes changed while this page was hidden

        internal NotesPage(Controller controller)
        {
            ThemeManager.Attach(Resources);
            InitializeComponent();
            ctl = controller;
            store = ctl.State.Notes;

            Sprites.Set(NoneArt, "page", 6);
            Hint.Text = "# heading    **bold**    - list    - [ ] checkbox    Esc done";

            NewBtn.Click += delegate { NewNote(); };
            ShowNotes.Checked += delegate { SetTrash(false); };
            ShowTrash.Checked += delegate { SetTrash(true); };
            SearchBox.TextChanged += delegate
            {
                search = SearchBox.Text.Trim();
                SearchPlaceholder.Visibility = SearchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden;
                SearchClear.Visibility = SearchBox.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
                RefreshList();
            };
            SearchBox.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape) { SearchBox.Text = ""; e.Handled = true; } };
            SearchClear.Click += delegate { SearchBox.Text = ""; };

            PinBtn.Click += delegate
            {
                var n = store.Find(openId);
                if (n == null) return;
                FinishEdit();
                if (store.SetPinned(n.Id, !n.Pinned)) Sfx.Play(Sfx.Move);
            };
            TrashBtn.Click += delegate
            {
                FinishEdit();
                if (store.SetTrashed(openId, true, Controller.Now)) { openId = 0; Sfx.Play(Sfx.Undo); Refresh(); }
            };
            RestoreBtn.Click += delegate
            {
                if (store.SetTrashed(openId, false, Controller.Now)) { openId = 0; Sfx.Play(Sfx.Confirm); Refresh(); }
            };
            DeleteBtn.Click += delegate { if (Armed(DeleteBtn)) { store.Delete(openId); openId = 0; Refresh(); } };
            EmptyTrashBtn.Click += delegate { if (Armed(EmptyTrashBtn)) { store.EmptyTrash(); openId = 0; Refresh(); } };
            arm.Tick += delegate { Disarm(); };

            ViewScroll.MouseLeftButtonUp += (s, e) => BeginEdit(LineAt(e.OriginalSource as DependencyObject));
            EditBox.TextChanged += delegate { if (editing) { saveSoon.Stop(); saveSoon.Start(); } };
            EditBox.PreviewKeyDown += OnEditKey;
            EditBox.LostKeyboardFocus += (s, e) => { if (e.NewFocus != null) FinishEdit(); }; // not when the window loses focus
            saveSoon.Tick += delegate { saveSoon.Stop(); Save(); };

            IsVisibleChanged += delegate
            {
                if (!IsVisible) FinishEdit();
                else if (Stale) Refresh();
            };
            Refresh();
        }

        // ---------- for the dashboard and the self-test ----------

        public long OpenId { get { return openId; } }
        public bool Editing { get { return editing; } }
        public bool InTrash { get { return trash; } }
        public int RowCount { get { return ListRows().Count; } }
        public string SummaryText { get { return Summary.Text; } }
        public string EditedLabel { get { return EditedText.Text; } }
        public string EmptyTitleText { get { return Empty.Visibility == Visibility.Visible ? EmptyTitle.Text : ""; } }

        // Ids in the order the list shows them.
        public List<long> ShownOrder()
        {
            var ids = new List<long>();
            foreach (var r in ListRows()) ids.Add((long)r.Tag);
            return ids;
        }

        // How the open note is drawn, one letter per line: H heading, T text, B bullet, C checkbox, X ticked, _ blank.
        public string RenderedShape()
        {
            var sb = new System.Text.StringBuilder();
            foreach (FrameworkElement el in ViewHost.Children) sb.Append(el.Uid);
            return sb.ToString();
        }

        public void FocusSearch()
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
        }

        public void SetSearch(string text) { SearchBox.Text = text; }

        public void ShowTrashView(bool on) { (on ? ShowTrash : ShowNotes).IsChecked = true; }

        public void Open(long id)
        {
            FinishEdit();
            openId = id;
            Refresh();
        }

        internal void TypeInEditor(string text) { EditBox.Text = text; EditBox.CaretIndex = text.Length; }
        internal void PressInEditor(Key key)
        {
            var args = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(EditBox), 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
            EditBox.RaiseEvent(args);
        }
        internal string EditorText { get { return EditBox.Text; } }
        internal void ClickCheckbox(int line) { Toggle(line); }
        internal void ClickPin() { PinBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
        internal void ClickTrash() { TrashBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
        internal void ClickRestore() { RestoreBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }

        // ---------- notes ----------

        public void NewNote()
        {
            FinishEdit();
            if (trash) ShowNotes.IsChecked = true;
            if (search.Length > 0) SearchBox.Text = "";
            openId = store.Add("", Controller.Now).Id; // raises Changed -> Refresh
            Sfx.Play(Sfx.Confirm);
            Refresh();
            BeginEdit(-1);
        }

        void SetTrash(bool on)
        {
            if (!IsInitialized || trash == on) return;
            FinishEdit();
            trash = on;
            openId = 0;
            Disarm();
            Refresh();
            ListScroll.ScrollToTop();
        }

        void Save()
        {
            if (openId != 0) store.SetBody(openId, EditBox.Text, Controller.Now);
        }

        // Puts the caret at the end of the clicked line (or the end of the note).
        public void BeginEdit(int line)
        {
            var n = store.Find(openId);
            if (n == null || trash) return;
            Disarm();
            editing = true;
            EditBox.Text = n.Body;
            int pos = n.Body.Length;
            if (line >= 0)
            {
                pos = 0;
                var lines = n.Body.Split('\n');
                for (int i = 0; i <= line && i < lines.Length; i++) pos += lines[i].Length + (i < line ? 1 : 0);
                pos = Math.Min(pos, n.Body.Length);
            }
            ViewScroll.Visibility = Visibility.Collapsed;
            EditBox.Visibility = Visibility.Visible;
            EditBox.Focus();
            EditBox.CaretIndex = pos;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
            {
                if (editing) EditBox.ScrollToLine(Math.Max(0, EditBox.GetLineIndexFromCharacterIndex(EditBox.CaretIndex)));
            }));
        }

        public void FinishEdit()
        {
            if (!editing) return;
            editing = false;
            saveSoon.Stop();
            Save();
            EditBox.Visibility = Visibility.Collapsed;
            ViewScroll.Visibility = Visibility.Visible;
            var n = store.Find(openId);
            if (n != null && n.Body.Length == 0) { store.Delete(n.Id); openId = 0; } // nothing written: no note
            Refresh();
        }

        void Toggle(int line)
        {
            var n = store.Find(openId);
            if (n == null || trash) return;
            string body = NoteText.Toggle(n.Body, line);
            if (body == n.Body) return;
            bool ticked = NoteText.Parse(body.Split('\n')[line]).Kind == LineKind.Done;
            store.SetBody(n.Id, body, Controller.Now);
            Sfx.Play(ticked ? Sfx.Tick : Sfx.Undo);
        }

        // Enter keeps a list going; Enter on an empty item ends it. Esc or Ctrl+Enter finishes.
        void OnEditKey(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape || (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control))
            {
                e.Handled = true;
                FinishEdit();
                return;
            }
            if (e.Key != Key.Enter || Keyboard.Modifiers != ModifierKeys.None || EditBox.SelectionLength > 0) return;
            string text = EditBox.Text;
            int caret = EditBox.CaretIndex;
            int start = caret == 0 ? 0 : text.LastIndexOf('\n', caret - 1) + 1;
            string line = text.Substring(start, caret - start);
            var p = NoteText.Parse(line);
            if (p.Kind != LineKind.Bullet && p.Kind != LineKind.Todo && p.Kind != LineKind.Done) return;
            e.Handled = true;
            if (p.Text.Trim().Length == 0)
            {
                EditBox.Select(start, caret - start);
                EditBox.SelectedText = "";
                EditBox.CaretIndex = start;
                return;
            }
            string trimmed = line.TrimStart(' ');
            string ins = "\n" + line.Substring(0, line.Length - trimmed.Length) + trimmed.Substring(0, 2) + (p.Kind == LineKind.Bullet ? "" : "[ ] ");
            EditBox.SelectedText = ins;
            EditBox.CaretIndex = caret + ins.Length;
        }

        bool Armed(Button b)
        {
            if (armed == b) { Disarm(); return true; }
            Disarm();
            armed = b;
            b.Tag = b.Content;
            b.Content = "SURE? CLICK AGAIN";
            arm.Start();
            return false;
        }

        void Disarm()
        {
            arm.Stop();
            if (armed != null) armed.Content = armed.Tag;
            armed = null;
        }

        // ---------- refresh ----------

        internal void OnNotesChanged()
        {
            if (!IsVisible) { Stale = true; return; }
            if (editing) { RefreshList(); return; } // the editor is the source while typing
            Refresh();
        }

        internal void Refresh()
        {
            Stale = false;
            RefreshList();
            RenderOpen();
        }

        void RefreshList()
        {
            int live = store.CountWhere(false), binned = store.CountWhere(true);
            NotesCount.Text = live.ToString(Inv);
            TrashCount.Text = binned.ToString(Inv);
            int pinned = 0;
            foreach (var n in store.Query(false, "")) if (n.Pinned) pinned++;
            Summary.Text = live == 0 ? "Jot things down. They save as you type."
                : Plural(live, "note") + (pinned > 0 ? " · " + pinned + " pinned" : "") + (binned > 0 ? " · " + binned + " in the trash" : "");
            EmptyTrashBtn.Visibility = trash && binned > 0 ? Visibility.Visible : Visibility.Collapsed;

            var list = store.Query(trash, search);
            ListHost.Children.Clear();
            bool anyPinned = false;
            foreach (var n in list) if (n.Pinned && !trash) anyPinned = true;
            bool headed = false;
            foreach (var n in list)
            {
                bool pin = n.Pinned && !trash;
                if (anyPinned && (pin ? !headed : headed))
                {
                    ListHost.Children.Add(Label(pin ? "PINNED" : "OTHERS", ListHost.Children.Count == 0));
                    headed = !headed;
                }
                ListHost.Children.Add(Row(n));
            }

            bool empty = list.Count == 0;
            Empty.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            if (empty)
            {
                EmptyTitle.Text = search.Length > 0 ? "NO MATCHES" : trash ? "TRASH IS EMPTY" : "NO NOTES YET";
                EmptyText.Text = search.Length > 0 ? "No note has every word of \"" + search + "\"."
                    : trash ? "Notes you bin wait here. You can restore them or delete them for good."
                    : "Click NEW NOTE or press Ctrl+N. Use # for a heading and - [ ] for a checkbox.";
            }
        }

        static string Plural(int n, string word) { return n + " " + word + (n == 1 ? "" : "s"); }

        List<FrameworkElement> ListRows()
        {
            var rows = new List<FrameworkElement>();
            foreach (FrameworkElement el in ListHost.Children) if (el.Tag is long) rows.Add(el);
            return rows;
        }

        FrameworkElement Label(string text, bool first)
        {
            var t = new TextBlock { Text = text, FontSize = 20, Margin = new Thickness(12, first ? 2 : 12, 0, 4) };
            t.SetResourceReference(TextBlock.FontFamilyProperty, "Display");
            t.SetResourceReference(TextBlock.ForegroundProperty, "Gold4");
            return t;
        }

        FrameworkElement Row(Note n)
        {
            bool open = n.Id == openId;
            var box = new StackPanel();
            string title = n.Title;
            var head = new TextBlock { Text = title.Length > 0 ? title : "Empty note", FontSize = 15, TextTrimming = TextTrimming.CharacterEllipsis };
            head.SetResourceReference(TextBlock.ForegroundProperty, title.Length > 0 ? (open ? "Gold4" : "White0") : "B.Muted");
            box.Children.Add(head);
            string preview = n.Preview;
            if (preview.Length > 0)
            {
                var p = new TextBlock { Text = preview, FontSize = 13, Margin = new Thickness(0, 3, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
                p.SetResourceReference(TextBlock.ForegroundProperty, "White1");
                box.Children.Add(p);
            }
            var meta = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 5, 0, 0) };
            meta.Children.Add(Meta((trash ? "BINNED " : "") + When(n.UpdatedUtc), "B.Muted"));
            string progress = NoteText.Progress(n.Body);
            if (progress.Length > 0)
            {
                var g = new PixelGlyph { Glyph = "check", FontSize = 11, Margin = new Thickness(12, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center };
                g.SetResourceReference(PixelGlyph.ForegroundProperty, "Leaf3");
                meta.Children.Add(g);
                meta.Children.Add(Meta(progress, "White1"));
            }
            if (n.Pinned && !trash)
            {
                var g = new PixelGlyph { Glyph = "pin", FontSize = 11, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                g.SetResourceReference(PixelGlyph.ForegroundProperty, "Gold4");
                meta.Children.Add(g);
            }
            box.Children.Add(meta);

            var row = new Border
            {
                Child = box,
                Tag = n.Id,
                Padding = new Thickness(12, 9, 10, 10),
                Margin = new Thickness(0, 0, 0, 3),
                BorderThickness = new Thickness(3, 0, 0, 0),
                Cursor = Cursors.Hand,
                Background = Brushes.Transparent,
                BorderBrush = Brushes.Transparent,
            };
            if (open)
            {
                row.SetResourceReference(Border.BackgroundProperty, "B.Surface");
                row.SetResourceReference(Border.BorderBrushProperty, "Gold4");
            }
            else
            {
                row.MouseEnter += delegate { row.SetResourceReference(Border.BackgroundProperty, "B.Hover"); };
                row.MouseLeave += delegate { row.Background = Brushes.Transparent; };
            }
            row.MouseLeftButtonUp += delegate { if (openId != n.Id) { Open(n.Id); Sfx.Play(Sfx.Move); } };
            return row;
        }

        TextBlock Meta(string text, string brush)
        {
            var t = new TextBlock { Text = text, FontSize = 17, VerticalAlignment = VerticalAlignment.Center };
            t.SetResourceReference(TextBlock.FontFamilyProperty, "Display");
            t.SetResourceReference(TextBlock.ForegroundProperty, brush);
            return t;
        }

        // "3:42 PM" today, "YESTERDAY", "7 DEC", "7 DEC 2025".
        static string When(DateTime utc)
        {
            if (utc.Ticks == 0) return "";
            var local = utc.ToLocalTime();
            var today = DateTime.Now.Date;
            if (local.Date == today) return local.ToString("h:mm tt", Inv);
            if (local.Date == today.AddDays(-1)) return "YESTERDAY";
            return local.ToString(local.Year == today.Year ? "d MMM" : "d MMM yyyy", Inv).ToUpperInvariant();
        }

        // ---------- the open note ----------

        void RenderOpen()
        {
            var n = store.Find(openId);
            if (n == null || n.Trashed != trash) openId = 0;
            if (openId == 0)
            {
                Editor.Visibility = Visibility.Collapsed;
                NoneOpen.Visibility = Visibility.Visible;
                NoneText.Text = trash ? "Pick a binned note to restore or delete it." : "Pick a note on the left, or start a new one.";
                return;
            }
            Editor.Visibility = Visibility.Visible;
            NoneOpen.Visibility = Visibility.Collapsed;
            PinBtn.Visibility = TrashBtn.Visibility = trash ? Visibility.Collapsed : Visibility.Visible;
            RestoreBtn.Visibility = DeleteBtn.Visibility = trash ? Visibility.Visible : Visibility.Collapsed;
            Hint.Visibility = trash ? Visibility.Collapsed : Visibility.Visible;
            ViewScroll.Cursor = trash ? null : Cursors.IBeam;
            PinText.Text = n.Pinned ? "PINNED" : "PIN";
            if (n.Pinned) PinBtn.SetResourceReference(ForegroundProperty, "Gold4"); else PinBtn.ClearValue(ForegroundProperty);
            EditedText.Text = (trash ? "BINNED " : "EDITED ") + When(n.UpdatedUtc);
            if (editing) return;

            ViewHost.Children.Clear();
            if (n.Body.Length == 0)
            {
                var hint = new TextBlock { Text = "Empty note. Click here to write.", FontSize = 15, Uid = "_" };
                hint.SetResourceReference(TextBlock.ForegroundProperty, "B.Muted");
                ViewHost.Children.Add(hint);
                return;
            }
            var lines = n.Body.Split('\n');
            for (int i = 0; i < lines.Length; i++) ViewHost.Children.Add(LineView(lines[i], i));
        }

        static int LineOf(FrameworkElement el) { return el.Tag is int ? (int)el.Tag : -1; }

        int LineAt(DependencyObject hit)
        {
            while (hit != null && hit != ViewHost)
            {
                var el = hit as FrameworkElement;
                if (el != null && VisualTreeHelper.GetParent(el) == ViewHost) return LineOf(el);
                hit = hit is Visual ? VisualTreeHelper.GetParent(hit) : LogicalTreeHelper.GetParent(hit);
            }
            return -1;
        }

        FrameworkElement LineView(string raw, int index)
        {
            var p = NoteText.Parse(raw);
            FrameworkElement el;
            string shape;
            double indent = p.Indent * 20;
            switch (p.Kind)
            {
                case LineKind.Heading:
                    el = Ink(p.Text, true, 30, "Gold4", false);
                    el.Margin = new Thickness(0, index == 0 ? 0 : 12, 0, 4);
                    shape = "H";
                    break;
                case LineKind.Bullet:
                {
                    var g = Pair(new Rectangle { Width = 6, Height = 6, Margin = new Thickness(3, 8, 13, 0), VerticalAlignment = VerticalAlignment.Top },
                                 Ink(p.Text, false, 15, "White0", false));
                    ((Rectangle)g.Children[0]).SetResourceReference(Shape.FillProperty, "Gold4");
                    el = g;
                    el.Margin = new Thickness(indent, 3, 0, 3);
                    shape = "B";
                    break;
                }
                case LineKind.Todo:
                case LineKind.Done:
                {
                    bool done = p.Kind == LineKind.Done;
                    var check = new Border { Width = 21, Height = 21, BorderThickness = new Thickness(3), Margin = new Thickness(0, 0, 11, 0), VerticalAlignment = VerticalAlignment.Top };
                    check.SetResourceReference(Border.BorderBrushProperty, done ? "Leaf3" : "White1");
                    check.SetResourceReference(Border.BackgroundProperty, done ? "Leaf3" : "B.N0");
                    if (done) check.Child = new PixelGlyph { Glyph = "check", FontSize = 10, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                    if (!trash)
                    {
                        check.Cursor = Cursors.Hand;
                        check.MouseLeftButtonDown += (s, e) => e.Handled = true;
                        check.MouseLeftButtonUp += (s, e) => { e.Handled = true; Toggle(index); };
                    }
                    el = Pair(check, Ink(p.Text, false, 15, done ? "B.Muted" : "White0", done));
                    el.Margin = new Thickness(indent, 4, 0, 4);
                    shape = done ? "X" : "C";
                    break;
                }
                default:
                    if (p.Text.Trim().Length == 0) { el = new Border { Height = 12, Background = Brushes.Transparent }; shape = "_"; }
                    else { el = Ink(p.Text, false, 15, "White0", false); el.Margin = new Thickness(indent, 2, 0, 2); shape = "T"; }
                    break;
            }
            el.Tag = index;
            el.Uid = shape;
            return el;
        }

        static Grid Pair(FrameworkElement left, FrameworkElement right)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            Grid.SetColumn(right, 1);
            g.Children.Add(left);
            g.Children.Add(right);
            return g;
        }

        // Text with its own hard shade (TextShade skips multi-run text), **bold** spans in gold.
        static FrameworkElement Ink(string text, bool display, double size, string brush, bool strike)
        {
            var g = new Grid();
            TextShade.SetOff(g, true);
            g.Children.Add(Runs(text, display, size, "B.N0", strike, true));
            g.Children.Add(Runs(text, display, size, brush, strike, false));
            return g;
        }

        static TextBlock Runs(string text, bool display, double size, string brush, bool strike, bool shade)
        {
            var tb = new TextBlock { FontSize = size, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap };
            tb.SetResourceReference(TextBlock.FontFamilyProperty, display ? "Display" : "Body");
            tb.SetResourceReference(TextBlock.ForegroundProperty, brush);
            var spans = NoteText.Spans(text);
            for (int i = 0; i < spans.Count; i++)
            {
                if (spans[i].Length == 0) continue;
                var r = new Run(spans[i]);
                if (i % 2 == 1 && !shade && !strike) r.SetResourceReference(TextElement.ForegroundProperty, "Gold4");
                tb.Inlines.Add(r);
            }
            if (strike) tb.TextDecorations = TextDecorations.Strikethrough;
            if (shade) { tb.RenderTransform = new TranslateTransform(2, 2); tb.IsHitTestVisible = false; }
            return tb;
        }
    }
}
