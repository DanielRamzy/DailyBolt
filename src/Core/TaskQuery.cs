using System;
using System.Collections.Generic;
using System.Globalization;

namespace Dailybolt.Core
{
    public enum TaskView { All, Today, Upcoming, NoDate, Completed }

    // What a typed line means: "Call mom @tomorrow #home !!" -> text, due, priority, tags.
    public sealed class QuickAdd
    {
        public string Text = "";
        public DateTime Due = DateTime.MinValue;
        public int Priority;
        public List<string> Tags = new List<string>();
    }

    // Pure task logic shared by the dot and the dashboard: quick-add parsing, views, search
    // and the wording of due dates. "today" is always a day key (4 am boundary).
    public static class TaskQuery
    {
        static readonly string[] DayNames = { "mon", "tue", "wed", "thu", "fri", "sat", "sun" };

        // Recognised tokens anywhere in the line:
        //   #tag              a tag
        //   ! !! !!!          low / medium / high priority (also !low !med !medium !high !1 !2 !3)
        //   @today @tomorrow  @tmr, @mon..@sun (the next one, 1-7 days ahead), @nextweek (next Monday)
        // Anything else is part of the text, so "Fix bug #12" keeps "#12" as a tag but
        // "C#" or "AT&T" stay as written.
        public static QuickAdd Parse(string raw, DateTime today)
        {
            var q = new QuickAdd();
            if (string.IsNullOrEmpty(raw)) return q;
            var words = new List<string>();
            var tags = new List<string>();
            foreach (string token in raw.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (token.Length > 1 && token[0] == '#' && TodoStore.NormalizeTag(token).Length > 0)
                {
                    tags.Add(token);
                    continue;
                }
                int p = PriorityOf(token);
                if (p > 0)
                {
                    q.Priority = p;
                    continue;
                }
                DateTime due;
                if (token.Length > 1 && token[0] == '@' && TryDue(token.Substring(1), today, out due))
                {
                    q.Due = due;
                    continue;
                }
                words.Add(token);
            }
            q.Text = TodoStore.Normalize(string.Join(" ", words));
            q.Tags = TodoStore.NormalizeTags(tags);
            return q;
        }

        static int PriorityOf(string token)
        {
            switch (token.ToLowerInvariant())
            {
                case "!": case "!1": case "!low": return 1;
                case "!!": case "!2": case "!med": case "!medium": return 2;
                case "!!!": case "!3": case "!high": return 3;
                default: return 0;
            }
        }

        static bool TryDue(string word, DateTime today, out DateTime due)
        {
            today = today.Date;
            due = DateTime.MinValue;
            string w = word.ToLowerInvariant();
            if (w == "today" || w == "tod") { due = today; return true; }
            if (w == "tomorrow" || w == "tmr" || w == "tom") { due = today.AddDays(1); return true; }
            if (w == "nextweek" || w == "next-week") { due = today.AddDays(7 - Monday0(today)); return true; }
            for (int d = 0; d < 7; d++)
            {
                if (w.Length < 3 || !(DayNames[d] == w.Substring(0, 3)) || !IsDayWord(w, d)) continue;
                int ahead = (d - Monday0(today) + 7) % 7;
                due = today.AddDays(ahead == 0 ? 7 : ahead);
                return true;
            }
            return false;
        }

        static readonly string[] FullNames = { "monday", "tuesday", "wednesday", "thursday", "friday", "saturday", "sunday" };

        // "fri", "frid", "friday" all count; "fries" does not.
        static bool IsDayWord(string w, int d)
        {
            return FullNames[d].StartsWith(w, StringComparison.Ordinal) || (d == 1 && w == "tues") || (d == 3 && (w == "thur" || w == "thurs"));
        }

        static int Monday0(DateTime d) { return ((int)d.DayOfWeek + 6) % 7; }

        public static bool InView(TodoItem t, TaskView view, DateTime today)
        {
            switch (view)
            {
                case TaskView.Today: return !t.Done && t.HasDue && t.Due <= today;
                case TaskView.Upcoming: return !t.Done && t.HasDue && t.Due > today;
                case TaskView.NoDate: return !t.Done && !t.HasDue;
                case TaskView.Completed: return t.Done;
                default: return !t.Done;
            }
        }

        // Every word of the search must appear in the title, notes or tags (any case).
        public static bool Matches(TodoItem t, string search, string tag)
        {
            if (!string.IsNullOrEmpty(tag) && !HasTag(t, tag)) return false;
            if (string.IsNullOrEmpty(search)) return true;
            foreach (string word in search.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string w = word.TrimStart('#');
                if (w.Length == 0) continue;
                bool found = Contains(t.Text, w) || Contains(t.Notes, w);
                foreach (var g in t.Tags) found = found || Contains(g, w);
                if (!found) return false;
            }
            return true;
        }

        public static bool HasTag(TodoItem t, string tag)
        {
            foreach (var g in t.Tags) if (string.Equals(g, tag, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        static bool Contains(string hay, string needle)
        {
            return hay != null && hay.IndexOf(needle, StringComparison.CurrentCultureIgnoreCase) >= 0;
        }

        // Tags in use on open tasks, with counts, most used first.
        public static List<KeyValuePair<string, int>> TagCounts(IEnumerable<TodoItem> items)
        {
            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var order = new List<string>();
            foreach (var t in items)
            {
                if (t.Done) continue;
                foreach (var g in t.Tags)
                {
                    int n;
                    if (!counts.TryGetValue(g, out n)) order.Add(g);
                    counts[g] = n + 1;
                }
            }
            var list = new List<KeyValuePair<string, int>>();
            foreach (var g in order) list.Add(new KeyValuePair<string, int>(g, counts[g]));
            list.Sort((a, b) => a.Value != b.Value ? b.Value.CompareTo(a.Value) : string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase));
            return list;
        }

        // -1 overdue, 0 due today, 1 later (or no date).
        public static int DueState(TodoItem t, DateTime today)
        {
            if (!t.HasDue) return 1;
            return t.Due < today ? -1 : t.Due == today ? 0 : 1;
        }

        // "Today", "Tomorrow", "Yesterday", "Fri" (this week), "12 Dec", "12 Dec 2027".
        public static string DueLabel(DateTime due, DateTime today)
        {
            var c = CultureInfo.CurrentCulture;
            int days = (int)(due.Date - today.Date).TotalDays;
            if (days == 0) return "Today";
            if (days == 1) return "Tomorrow";
            if (days == -1) return "Yesterday";
            if (days > 1 && days < 7) return due.ToString("ddd", c);
            return due.Year == today.Year ? due.ToString("d MMM", c) : due.ToString("d MMM yyyy", c);
        }

        public static string PriorityName(int p)
        {
            switch (p)
            {
                case 1: return "Low priority";
                case 2: return "Medium priority";
                case 3: return "High priority";
                default: return "No priority";
            }
        }

        // Upcoming is read by date; within a day, higher priority first, then the user's order.
        public static List<TodoItem> SortByDue(List<TodoItem> items)
        {
            var order = new Dictionary<long, int>();
            for (int i = 0; i < items.Count; i++) order[items[i].Id] = i;
            var list = new List<TodoItem>(items);
            list.Sort((a, b) =>
            {
                if (a.HasDue != b.HasDue) return a.HasDue ? -1 : 1;
                int c = a.Due.CompareTo(b.Due);
                if (c != 0) return c;
                c = b.Priority.CompareTo(a.Priority);
                return c != 0 ? c : order[a.Id].CompareTo(order[b.Id]);
            });
            return list;
        }
    }
}
