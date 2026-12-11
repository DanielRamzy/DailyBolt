using System;
using System.Collections.Generic;
using System.Text;

namespace Dailybolt.Core
{
    public sealed class TodoStore
    {
        public const int MaxTextLength = 300;
        public const int MaxNotesLength = 4000;
        public const int MaxTagLength = 24;
        public const int MaxTags = 8;
        public const int MaxPriority = 3;

        readonly List<TodoItem> items = new List<TodoItem>();
        long nextId = 1;

        public event Action Changed;

        public int Count { get { return items.Count; } }

        public TodoItem this[int index] { get { return items[index]; } }

        public int RemainingCount
        {
            get
            {
                int n = 0;
                foreach (var t in items) if (!t.Done) n++;
                return n;
            }
        }

        public List<TodoItem> Snapshot()
        {
            return new List<TodoItem>(items);
        }

        // Collapses whitespace/control characters to single spaces, trims, and caps the length.
        public static string Normalize(string text)
        {
            if (text == null) return "";
            var sb = new StringBuilder(text.Length);
            bool pendingSpace = false;
            foreach (char c in text)
            {
                if (char.IsWhiteSpace(c) || char.IsControl(c))
                {
                    pendingSpace = true;
                    continue;
                }
                if (pendingSpace && sb.Length > 0) sb.Append(' ');
                pendingSpace = false;
                sb.Append(c);
            }
            if (sb.Length > MaxTextLength)
            {
                int len = MaxTextLength;
                if (char.IsHighSurrogate(sb[len - 1])) len--;
                return sb.ToString(0, len).TrimEnd();
            }
            return sb.ToString();
        }

        // Notes keep their line breaks; other control characters go, trailing space is trimmed.
        public static string NormalizeNotes(string notes) { return NormalizeNotes(notes, MaxNotesLength); }

        public static string NormalizeNotes(string notes, int max)
        {
            if (string.IsNullOrEmpty(notes)) return "";
            var sb = new StringBuilder(notes.Length);
            for (int i = 0; i < notes.Length; i++)
            {
                char c = notes[i];
                if (c == '\r')
                {
                    sb.Append('\n');
                    if (i + 1 < notes.Length && notes[i + 1] == '\n') i++;
                }
                else if (c == '\n' || c == '\t' || !char.IsControl(c)) sb.Append(c);
            }
            string s = sb.ToString().TrimEnd();
            if (s.Length > max)
            {
                int len = max;
                if (char.IsHighSurrogate(s[len - 1])) len--;
                s = s.Substring(0, len);
            }
            return s;
        }

        // Completed tasks, most recently finished first.
        public List<TodoItem> Completed()
        {
            var list = new List<TodoItem>();
            foreach (var t in items) if (t.Done) list.Add(t);
            list.Sort((a, b) => b.CompletedUtc.CompareTo(a.CompletedUtc));
            return list;
        }

        public bool SetNotes(long id, string notes)
        {
            var item = Find(id);
            notes = NormalizeNotes(notes);
            if (item == null || notes == item.Notes) return false;
            item.Notes = notes;
            Raise();
            return true;
        }

        public TodoItem Add(string text)
        {
            return Add(text, DateTime.MinValue, 0, null);
        }

        public TodoItem Add(string text, DateTime due, int priority, IEnumerable<string> tags)
        {
            text = Normalize(text);
            if (text.Length == 0) return null;
            var item = new TodoItem(nextId++, text, false)
            {
                Due = due == DateTime.MinValue ? due : due.Date,
                Priority = ClampPriority(priority),
                Tags = NormalizeTags(tags)
            };
            items.Add(item);
            Raise();
            return item;
        }

        // Tags: letters, digits, '-' and '_' only (no '#', no spaces), short, unique ignoring case.
        public static string NormalizeTag(string tag)
        {
            if (tag == null) return "";
            var sb = new StringBuilder();
            foreach (char c in tag.Trim().TrimStart('#'))
            {
                if (char.IsLetterOrDigit(c) || c == '-' || c == '_') sb.Append(c);
                else if (char.IsWhiteSpace(c) && sb.Length > 0 && sb[sb.Length - 1] != '-') sb.Append('-');
                if (sb.Length >= MaxTagLength) break;
            }
            return sb.ToString().Trim('-');
        }

        public static List<string> NormalizeTags(IEnumerable<string> tags)
        {
            var list = new List<string>();
            if (tags == null) return list;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var t in tags)
            {
                string n = NormalizeTag(t);
                if (n.Length > 0 && list.Count < MaxTags && seen.Add(n)) list.Add(n);
            }
            return list;
        }

        static int ClampPriority(int p) { return p < 0 ? 0 : p > MaxPriority ? MaxPriority : p; }

        public bool SetDue(long id, DateTime due)
        {
            var item = Find(id);
            if (due != DateTime.MinValue) due = due.Date;
            if (item == null || item.Due == due) return false;
            item.Due = due;
            Raise();
            return true;
        }

        public bool SetPriority(long id, int priority)
        {
            var item = Find(id);
            priority = ClampPriority(priority);
            if (item == null || item.Priority == priority) return false;
            item.Priority = priority;
            Raise();
            return true;
        }

        public bool SetTags(long id, IEnumerable<string> tags)
        {
            var item = Find(id);
            if (item == null) return false;
            var list = NormalizeTags(tags);
            if (string.Join(",", list) == string.Join(",", item.Tags)) return false;
            item.Tags = list;
            Raise();
            return true;
        }

        public TodoItem Find(long id)
        {
            int i = IndexOf(id);
            return i < 0 ? null : items[i];
        }

        public int IndexOf(long id)
        {
            for (int i = 0; i < items.Count; i++)
                if (items[i].Id == id) return i;
            return -1;
        }

        public bool SetDone(long id, bool done)
        {
            var item = Find(id);
            if (item == null || item.Done == done) return false;
            item.Done = done;
            if (done) item.CompletedUtc = DateTime.UtcNow;
            Raise();
            return true;
        }

        public bool Toggle(long id)
        {
            var item = Find(id);
            if (item == null) return false;
            item.Done = !item.Done;
            if (item.Done) item.CompletedUtc = DateTime.UtcNow;
            Raise();
            return true;
        }

        public bool Rename(long id, string text)
        {
            var item = Find(id);
            text = Normalize(text);
            if (item == null || text.Length == 0 || text == item.Text) return false;
            item.Text = text;
            Raise();
            return true;
        }

        public bool Remove(long id)
        {
            int i = IndexOf(id);
            if (i < 0) return false;
            items.RemoveAt(i);
            Raise();
            return true;
        }

        public List<long> ClearCompleted()
        {
            var removed = new List<long>();
            for (int i = items.Count - 1; i >= 0; i--)
            {
                if (!items[i].Done) continue;
                removed.Insert(0, items[i].Id);
                items.RemoveAt(i);
            }
            if (removed.Count > 0) Raise();
            return removed;
        }

        public bool Move(long id, int newIndex)
        {
            int i = IndexOf(id);
            if (i < 0) return false;
            if (newIndex < 0) newIndex = 0;
            if (newIndex >= items.Count) newIndex = items.Count - 1;
            if (newIndex == i) return false;
            var item = items[i];
            items.RemoveAt(i);
            items.Insert(newIndex, item);
            Raise();
            return true;
        }

        // Drag and drop in a filtered view: put `id` just before or after `targetId`.
        public bool MoveNextTo(long id, long targetId, bool after)
        {
            if (id == targetId) return false;
            int i = IndexOf(id), j = IndexOf(targetId);
            if (i < 0 || j < 0) return false;
            int want = after ? j + 1 : j;
            if (i < want) want--; // the item's own slot disappears first
            if (want == i) return false;
            var item = items[i];
            items.RemoveAt(i);
            items.Insert(want, item);
            Raise();
            return true;
        }

        // Replaces the contents (used when loading). Drops invalid and duplicate entries.
        public void Load(IEnumerable<TodoItem> source)
        {
            items.Clear();
            nextId = 1;
            var seen = new HashSet<long>();
            foreach (var t in source)
            {
                if (t == null || t.Id <= 0 || !seen.Add(t.Id)) continue;
                string text = Normalize(t.Text);
                if (text.Length == 0) continue;
                items.Add(new TodoItem(t.Id, text, t.Done)
                {
                    Notes = NormalizeNotes(t.Notes),
                    CompletedUtc = t.CompletedUtc,
                    Due = t.Due == DateTime.MinValue ? t.Due : t.Due.Date,
                    Priority = ClampPriority(t.Priority),
                    Tags = NormalizeTags(t.Tags)
                });
                if (t.Id >= nextId) nextId = t.Id + 1;
            }
            Raise();
        }

        void Raise()
        {
            var h = Changed;
            if (h != null) h();
        }
    }
}
