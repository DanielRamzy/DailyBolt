using System;
using System.Collections.Generic;
using System.Text;

namespace Dailybolt.Core
{
    public sealed class Note
    {
        public long Id;
        public string Body = "";
        public bool Pinned;
        public bool Trashed;
        public DateTime UpdatedUtc;

        // The first non-empty line without its "# " or "- " marks.
        public string Title
        {
            get
            {
                foreach (var line in Body.Split('\n'))
                {
                    string t = NoteText.Parse(line).Text.Trim();
                    if (t.Length > 0) return t;
                }
                return "";
            }
        }

        // The next non-empty line after the title, for the list.
        public string Preview
        {
            get
            {
                bool title = false;
                foreach (var line in Body.Split('\n'))
                {
                    string t = NoteText.Parse(line).Text.Trim();
                    if (t.Length == 0) continue;
                    if (title) return t;
                    title = true;
                }
                return "";
            }
        }
    }

    // Pinned first, then newest edit first. Trashed notes stay until restored or deleted.
    public sealed class NoteStore
    {
        public const int MaxLength = 20000;

        readonly List<Note> items = new List<Note>();
        long nextId = 1;

        public event Action Changed;

        public int Count { get { return items.Count; } }

        public List<Note> Snapshot() { return new List<Note>(items); }

        public Note Find(long id)
        {
            foreach (var n in items) if (n.Id == id) return n;
            return null;
        }

        public void Load(IEnumerable<Note> notes)
        {
            items.Clear();
            nextId = 1;
            var seen = new HashSet<long>();
            foreach (var n in notes)
            {
                if (n.Id <= 0 || !seen.Add(n.Id)) continue;
                n.Body = Clean(n.Body);
                items.Add(n);
                if (n.Id >= nextId) nextId = n.Id + 1;
            }
        }

        public Note Add(string body, DateTime nowUtc)
        {
            var n = new Note { Id = nextId++, Body = Clean(body), UpdatedUtc = nowUtc };
            items.Add(n);
            Raise();
            return n;
        }

        public bool SetBody(long id, string body, DateTime nowUtc)
        {
            var n = Find(id);
            body = Clean(body);
            if (n == null || n.Body == body) return false;
            n.Body = body;
            n.UpdatedUtc = nowUtc;
            Raise();
            return true;
        }

        public bool SetPinned(long id, bool pinned)
        {
            var n = Find(id);
            if (n == null || n.Pinned == pinned) return false;
            n.Pinned = pinned;
            Raise();
            return true;
        }

        public bool SetTrashed(long id, bool trashed, DateTime nowUtc)
        {
            var n = Find(id);
            if (n == null || n.Trashed == trashed) return false;
            n.Trashed = trashed;
            n.UpdatedUtc = nowUtc; // restored notes come back on top; the trash lists newest-binned first
            Raise();
            return true;
        }

        public bool Delete(long id)
        {
            var n = Find(id);
            if (n == null) return false;
            items.Remove(n);
            Raise();
            return true;
        }

        public int EmptyTrash()
        {
            int removed = items.RemoveAll(n => n.Trashed);
            if (removed > 0) Raise();
            return removed;
        }

        public int CountWhere(bool trashed)
        {
            int c = 0;
            foreach (var n in items) if (n.Trashed == trashed) c++;
            return c;
        }

        // Every search word must appear somewhere in the note, any case.
        public List<Note> Query(bool trash, string search)
        {
            var words = (search ?? "").ToLowerInvariant().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            var list = new List<Note>();
            foreach (var n in items)
            {
                if (n.Trashed != trash) continue;
                string body = n.Body.ToLowerInvariant();
                bool all = true;
                foreach (var w in words) if (body.IndexOf(w, StringComparison.Ordinal) < 0) { all = false; break; }
                if (all) list.Add(n);
            }
            list.Sort((a, b) =>
            {
                if (!trash && a.Pinned != b.Pinned) return a.Pinned ? -1 : 1;
                int c = b.UpdatedUtc.CompareTo(a.UpdatedUtc);
                return c != 0 ? c : b.Id.CompareTo(a.Id);
            });
            return list;
        }

        static string Clean(string body)
        {
            return TodoStore.NormalizeNotes(body, MaxLength);
        }

        void Raise()
        {
            var h = Changed;
            if (h != null) h();
        }
    }

    public enum LineKind { Text, Heading, Bullet, Todo, Done }

    public struct NoteLine
    {
        public LineKind Kind;
        public string Text;   // without the mark
        public int Indent;    // leading spaces / 2
    }

    // Markdown-lite: "# " heading, "- " or "* " bullet, "- [ ] " / "- [x] " checkbox, **bold** inline.
    public static class NoteText
    {
        public static NoteLine Parse(string line)
        {
            line = line ?? "";
            int sp = 0;
            while (sp < line.Length && line[sp] == ' ') sp++;
            string t = line.Substring(sp);
            var r = new NoteLine { Kind = LineKind.Text, Text = t, Indent = sp / 2 };
            if (t.StartsWith("#"))
            {
                int h = 0;
                while (h < t.Length && t[h] == '#') h++;
                if (h <= 3 && h < t.Length && t[h] == ' ') { r.Kind = LineKind.Heading; r.Text = t.Substring(h + 1); r.Indent = 0; }
            }
            else if (t.StartsWith("- ") || t.StartsWith("* "))
            {
                string rest = t.Substring(2);
                if (rest.StartsWith("[ ] ") || rest == "[ ]") { r.Kind = LineKind.Todo; r.Text = rest.Length > 3 ? rest.Substring(4) : ""; }
                else if (rest.StartsWith("[x] ", StringComparison.OrdinalIgnoreCase) || rest.Equals("[x]", StringComparison.OrdinalIgnoreCase))
                { r.Kind = LineKind.Done; r.Text = rest.Length > 3 ? rest.Substring(4) : ""; }
                else { r.Kind = LineKind.Bullet; r.Text = rest; }
            }
            return r;
        }

        // Splits text on ** pairs: even pieces plain, odd pieces bold. An unpaired ** stays as typed.
        public static List<string> Spans(string text)
        {
            var parts = new List<string>();
            var cur = new StringBuilder();
            int i = 0;
            while (i < text.Length)
            {
                if (i + 1 < text.Length && text[i] == '*' && text[i + 1] == '*')
                {
                    int close = text.IndexOf("**", i + 2, StringComparison.Ordinal);
                    if (close > i + 2)
                    {
                        parts.Add(cur.ToString());
                        cur.Clear();
                        parts.Add(text.Substring(i + 2, close - i - 2));
                        i = close + 2;
                        continue;
                    }
                }
                cur.Append(text[i]);
                i++;
            }
            parts.Add(cur.ToString());
            return parts;
        }

        // Flips the checkbox on line `index` of `body`; returns the body unchanged if it isn't one.
        public static string Toggle(string body, int index)
        {
            var lines = body.Split('\n');
            if (index < 0 || index >= lines.Length) return body;
            string line = lines[index];
            int at = line.IndexOf("[ ]", StringComparison.Ordinal);
            var p = Parse(line);
            if (p.Kind == LineKind.Todo && at >= 0) lines[index] = line.Substring(0, at) + "[x]" + line.Substring(at + 3);
            else if (p.Kind == LineKind.Done)
            {
                at = line.IndexOf("[x]", StringComparison.OrdinalIgnoreCase);
                lines[index] = line.Substring(0, at) + "[ ]" + line.Substring(at + 3);
            }
            else return body;
            return string.Join("\n", lines);
        }

        // "3 / 5" when the note has checkboxes, else "".
        public static string Progress(string body)
        {
            int all = 0, done = 0;
            foreach (var line in body.Split('\n'))
            {
                var k = Parse(line).Kind;
                if (k == LineKind.Todo || k == LineKind.Done) all++;
                if (k == LineKind.Done) done++;
            }
            return all == 0 ? "" : done + " / " + all;
        }
    }
}
