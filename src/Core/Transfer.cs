using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Dailybolt.Core
{
    // Export and import. JSON mirrors the save file record by record (with readable names and
    // ISO dates), so an import goes back through the same tested reader and round-trips exactly.
    // CSV covers tasks and habits for spreadsheets; importing CSV adds to what's there.
    public static class Transfer
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        // Field names and types per save-file line. n number, b 0/1, s text, t UTC ticks,
        // d day (yyyyMMdd), l comma list, D comma list of days.
        static readonly string[][] Schema =
        {
            new[] { "task", "tasks", "id:n", "done:b", "text:s", "completed:t", "notes:s", "due:d", "priority:n", "tags:l" },
            new[] { "habit", "habits", "id:n", "schedule:n", "days:n", "perWeek:n", "reminder:n", "archived:b", "color:n", "created:d", "settled:d", "icon:s", "name:s", "after:n" },
            new[] { "checks", "checks", "habit:n", "days:D" },
            new[] { "freezes", "freezes", "habit:n", "days:D" },
            new[] { "awards", "awards", "habit:n", "days:D" },
            new[] { "note", "notes", "id:n", "pinned:b", "trashed:b", "updated:t", "body:s" },
            new[] { "focus", "focus", "start:t", "minutes:n", "task:n", "taskText:s" },
            new[] { "journal", "journal", "day:d", "mood:n", "line:s" },
            new[] { "game", "game", "start:d" },
            new[] { "xp", "xp", "time:t", "amount:n", "kind:n", "flags:n", "combo:n", "source:s" },
            new[] { "quests", "quests", "day:d", "kinds:l" },
            new[] { "weekly", "weekly", "week:d", "kind:s" },
            new[] { "badge", "badges", "id:s", "earned:t" },
            new[] { "review", "review", "week:d" },
        };
        static readonly HashSet<string> Single = new HashSet<string> { "game", "review" };

        // ---------- JSON ----------

        public static string ToJson(AppState state, DateTime nowUtc)
        {
            var groups = new Dictionary<string, List<string[]>>();
            foreach (var raw in StateSerializer.Write(state).Split('\n'))
            {
                if (raw.Length == 0 || raw == StateSerializer.Header) continue;
                var f = raw.Split('\t');
                List<string[]> list;
                if (!groups.TryGetValue(f[0], out list)) groups[f[0]] = list = new List<string[]>();
                list.Add(f);
            }
            var sb = new StringBuilder();
            sb.Append("{\n  \"app\": \"Dailybolt\",\n  \"format\": 2,\n  \"exported\": ").Append(Str(nowUtc.ToString("o", Inv)));
            Keyed(sb, "settings", groups, "opt");
            Keyed(sb, "player", groups, "player");
            foreach (var sch in Schema)
            {
                List<string[]> list;
                if (!groups.TryGetValue(sch[0], out list)) continue;
                sb.Append(",\n  ").Append(Str(sch[1])).Append(": ");
                if (Single.Contains(sch[0])) { Record(sb, sch, list[0]); continue; }
                sb.Append("[");
                for (int i = 0; i < list.Count; i++)
                {
                    sb.Append(i == 0 ? "\n    " : ",\n    ");
                    Record(sb, sch, list[i]);
                }
                sb.Append("\n  ]");
            }
            sb.Append("\n}\n");
            return sb.ToString();
        }

        // "opt\tdock\t1" lines become { "dock": 1 }; several numbers become a list.
        static void Keyed(StringBuilder sb, string name, Dictionary<string, List<string[]>> groups, string kind)
        {
            List<string[]> list;
            if (!groups.TryGetValue(kind, out list)) return;
            sb.Append(",\n  ").Append(Str(name)).Append(": {");
            for (int i = 0; i < list.Count; i++)
            {
                var f = list[i];
                sb.Append(i == 0 ? " " : ", ").Append(Str(f[1])).Append(": ");
                if (f.Length == 3) sb.Append(Num(f[2]));
                else
                {
                    sb.Append("[");
                    for (int k = 2; k < f.Length; k++) sb.Append(k > 2 ? ", " : "").Append(Num(f[k]));
                    sb.Append("]");
                }
            }
            sb.Append(" }");
        }

        static void Record(StringBuilder sb, string[] sch, string[] f)
        {
            sb.Append("{ ");
            for (int i = 2; i < sch.Length; i++)
            {
                string name = sch[i].Substring(0, sch[i].Length - 2);
                char type = sch[i][sch[i].Length - 1];
                string v = i - 1 < f.Length ? f[i - 1] : "";
                sb.Append(i > 2 ? ", " : "").Append(Str(name)).Append(": ");
                switch (type)
                {
                    case 'n': sb.Append(Num(v)); break;
                    case 'b': sb.Append(v == "1" ? "true" : "false"); break;
                    case 's': sb.Append(Str(StateSerializer.Unescape(v))); break;
                    case 't':
                        long ticks;
                        if (long.TryParse(v, NumberStyles.Integer, Inv, out ticks) && ticks > 0 && ticks <= DateTime.MaxValue.Ticks)
                            sb.Append(Str(new DateTime(ticks, DateTimeKind.Utc).ToString("o", Inv)));
                        else sb.Append("null");
                        break;
                    case 'd': sb.Append(v.Length == 8 ? Str(Day(v)) : "null"); break;
                    case 'l':
                    case 'D':
                        sb.Append("[");
                        var parts = StateSerializer.Unescape(v).Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                        for (int k = 0; k < parts.Length; k++) sb.Append(k > 0 ? ", " : "").Append(Str(type == 'D' ? Day(parts[k]) : parts[k]));
                        sb.Append("]");
                        break;
                }
            }
            sb.Append(" }");
        }

        static string Day(string yyyymmdd) { return yyyymmdd.Length == 8 ? yyyymmdd.Substring(0, 4) + "-" + yyyymmdd.Substring(4, 2) + "-" + yyyymmdd.Substring(6, 2) : yyyymmdd; }

        static string Num(string v)
        {
            long n;
            return long.TryParse(v, NumberStyles.Integer, Inv, out n) ? n.ToString(Inv) : "0";
        }

        static string Str(string s)
        {
            var sb = new StringBuilder(s.Length + 2);
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4", Inv));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.Append('"').ToString();
        }

        // Reads an export back into `into` (replacing its data). False if it isn't a Dailybolt export.
        public static bool FromJson(string json, AppState into, DateTime nowUtc)
        {
            object root;
            try { root = new JsonReader(json).Read(); }
            catch (FormatException) { return false; }
            var o = root as Dictionary<string, object>;
            if (o == null || !"Dailybolt".Equals(Get(o, "app"))) return false;

            var sb = new StringBuilder(StateSerializer.Header).Append('\n');
            Unkeyed(sb, o, "settings", "opt");
            Unkeyed(sb, o, "player", "player");
            foreach (var sch in Schema)
            {
                object v;
                if (!o.TryGetValue(sch[1], out v) || v == null) continue;
                var list = v as List<object>;
                if (list == null) list = new List<object> { v };
                foreach (var item in list)
                {
                    var rec = item as Dictionary<string, object>;
                    if (rec == null) continue;
                    sb.Append(sch[0]);
                    for (int i = 2; i < sch.Length; i++)
                    {
                        string name = sch[i].Substring(0, sch[i].Length - 2);
                        sb.Append('\t').Append(Field(sch[i][sch[i].Length - 1], Get(rec, name)));
                    }
                    sb.Append('\n');
                }
            }
            return StateSerializer.Read(sb.ToString(), into, nowUtc);
        }

        static void Unkeyed(StringBuilder sb, Dictionary<string, object> o, string name, string kind)
        {
            var map = Get(o, name) as Dictionary<string, object>;
            if (map == null) return;
            foreach (var kv in map)
            {
                sb.Append(kind).Append('\t').Append(kv.Key.Replace("\t", ""));
                var list = kv.Value as List<object>;
                if (list == null) list = new List<object> { kv.Value };
                foreach (var x in list) sb.Append('\t').Append(Field('n', x));
                sb.Append('\n');
            }
        }

        static object Get(Dictionary<string, object> o, string key)
        {
            object v;
            return o.TryGetValue(key, out v) ? v : null;
        }

        static string Field(char type, object v)
        {
            switch (type)
            {
                case 'n': return v is long ? ((long)v).ToString(Inv) : v is double ? ((long)(double)v).ToString(Inv) : v is bool ? ((bool)v ? "1" : "0") : "0";
                case 'b': return v is bool && (bool)v || v is long && (long)v != 0 ? "1" : "0";
                case 's': return StateSerializer.Escape(v as string ?? "");
                case 't':
                    DateTime t;
                    var ts = v as string;
                    if (ts != null && DateTime.TryParse(ts, Inv, DateTimeStyles.RoundtripKind, out t)) return t.ToUniversalTime().Ticks.ToString(Inv);
                    return "0";
                case 'd': return DayKey(v as string);
                default: // l, D
                    var parts = new List<string>();
                    var list = v as List<object>;
                    if (list != null)
                        foreach (var x in list)
                        {
                            var p = x as string;
                            if (p == null) continue;
                            p = type == 'D' ? DayKey(p) : p.Replace(",", "");
                            if (p.Length > 0) parts.Add(p);
                        }
                    return StateSerializer.Escape(string.Join(",", parts));
            }
        }

        static string DayKey(string s)
        {
            DateTime d;
            if (s != null && DateTime.TryParseExact(s, "yyyy-MM-dd", Inv, DateTimeStyles.None, out d)) return d.ToString("yyyyMMdd", Inv);
            return "";
        }

        // ---------- CSV ----------

        static readonly string[] PriorityNames = { "", "low", "medium", "high" };
        static readonly string[] ScheduleNames = { "daily", "days", "weekly" };
        static readonly string[] DayNames = { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };

        public static string TasksCsv(AppState s)
        {
            var sb = new StringBuilder("text,done,completed,due,priority,tags,notes\r\n");
            foreach (var t in s.Tasks.Snapshot())
            {
                Row(sb, t.Text, t.Done ? "yes" : "no",
                    t.CompletedUtc.Ticks > 0 && t.Done ? t.CompletedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm", Inv) : "",
                    t.HasDue ? t.Due.ToString("yyyy-MM-dd", Inv) : "", PriorityNames[Math.Max(0, Math.Min(3, t.Priority))],
                    string.Join(" ", t.Tags), t.Notes);
            }
            return sb.ToString();
        }

        public static string HabitsCsv(AppState s)
        {
            var sb = new StringBuilder("name,icon,color,schedule,days,times_per_week,reminder,archived,created,checks\r\n");
            foreach (var h in s.Habits.Snapshot())
            {
                var days = new List<string>();
                for (int i = 0; i < 7; i++) if ((h.DaysMask & (1 << i)) != 0) days.Add(DayNames[i]);
                var checks = new List<string>();
                foreach (var d in h.Checks) checks.Add(d.ToString("yyyy-MM-dd", Inv));
                Row(sb, h.Name, h.Icon, h.Color.ToString(Inv), ScheduleNames[(int)h.Kind], h.Kind == ScheduleKind.Weekdays ? string.Join(" ", days) : "",
                    h.Kind == ScheduleKind.Weekly ? h.TimesPerWeek.ToString(Inv) : "",
                    h.ReminderMinutes >= 0 ? (h.ReminderMinutes / 60).ToString("00", Inv) + ":" + (h.ReminderMinutes % 60).ToString("00", Inv) : "",
                    h.Archived ? "yes" : "no", h.Created.ToString("yyyy-MM-dd", Inv), string.Join(" ", checks));
            }
            return sb.ToString();
        }

        static void Row(StringBuilder sb, params string[] cells)
        {
            for (int i = 0; i < cells.Length; i++)
            {
                string c = cells[i] ?? "";
                if (i > 0) sb.Append(',');
                if (c.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0) sb.Append('"').Append(c.Replace("\"", "\"\"")).Append('"');
                else sb.Append(c);
            }
            sb.Append("\r\n");
        }

        public static List<string[]> ParseCsv(string text)
        {
            var rows = new List<string[]>();
            var row = new List<string>();
            var cell = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (quoted)
                {
                    if (c == '"' && i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                    else if (c == '"') quoted = false;
                    else cell.Append(c);
                }
                else if (c == '"') quoted = true;
                else if (c == ',') { row.Add(cell.ToString()); cell.Clear(); }
                else if (c == '\n' || c == '\r')
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                    row.Add(cell.ToString()); cell.Clear();
                    if (row.Count > 1 || row[0].Length > 0) rows.Add(row.ToArray());
                    row = new List<string>();
                }
                else cell.Append(c);
            }
            row.Add(cell.ToString());
            if (row.Count > 1 || row[0].Length > 0) rows.Add(row.ToArray());
            return rows;
        }

        // Adds the tasks or habits in a CSV (ours, or any with a "text"/"name" column).
        // Tasks already on the list and habits with the same name aren't doubled; a habit's
        // check-ins merge in. Returns a line saying what happened, or null if it isn't usable.
        public static string ImportCsv(string text, AppState s, DateTime today)
        {
            var rows = ParseCsv(text.TrimStart('﻿'));
            if (rows.Count == 0) return null;
            var col = new Dictionary<string, int>();
            for (int i = 0; i < rows[0].Length; i++) col[rows[0][i].Trim().ToLowerInvariant()] = i;
            Func<string[], string, string> cell = (r, name) =>
            {
                int i;
                return col.TryGetValue(name, out i) && i < r.Length ? r[i].Trim() : "";
            };
            if (col.ContainsKey("schedule") || (col.ContainsKey("name") && !col.ContainsKey("text"))) return ImportHabits(rows, cell, s, today);
            if (!col.ContainsKey("text")) return null;

            var list = s.Tasks.Snapshot();
            var have = new HashSet<string>();
            long id = 1;
            foreach (var t in list) { have.Add(t.Text + "|" + t.Done); id = Math.Max(id, t.Id + 1); }
            int added = 0, skipped = 0;
            for (int i = 1; i < rows.Count; i++)
            {
                var r = rows[i];
                string name = TodoStore.Normalize(cell(r, "text"));
                if (name.Length == 0) continue;
                string done = cell(r, "done").ToLowerInvariant();
                var t = new TodoItem(id, name, done == "yes" || done == "true" || done == "1" || done == "x");
                if (!have.Add(t.Text + "|" + t.Done)) { skipped++; continue; }
                DateTime when;
                if (t.Done && DateTime.TryParse(cell(r, "completed"), Inv, DateTimeStyles.AssumeLocal, out when)) t.CompletedUtc = when.ToUniversalTime();
                if (DateTime.TryParseExact(cell(r, "due"), "yyyy-MM-dd", Inv, DateTimeStyles.None, out when)) t.Due = when;
                t.Priority = Math.Max(0, Array.IndexOf(PriorityNames, cell(r, "priority").ToLowerInvariant()));
                t.Tags = new List<string>(cell(r, "tags").Split(new[] { ' ', ';' }, StringSplitOptions.RemoveEmptyEntries));
                t.Notes = cell(r, "notes");
                list.Add(t);
                id++;
                added++;
            }
            if (added > 0) s.Tasks.Load(list);
            return "Added " + added + (added == 1 ? " task" : " tasks") + (skipped > 0 ? " (" + skipped + " already there)." : ".");
        }

        static string ImportHabits(List<string[]> rows, Func<string[], string, string> cell, AppState s, DateTime today)
        {
            var list = s.Habits.Snapshot();
            long id = 1;
            foreach (var h in list) id = Math.Max(id, h.Id + 1);
            int added = 0, merged = 0;
            for (int i = 1; i < rows.Count; i++)
            {
                var r = rows[i];
                string name = HabitStore.NormalizeName(cell(r, "name"));
                if (name.Length == 0) continue;
                var h = list.Find(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
                bool fresh = h == null;
                if (fresh)
                {
                    h = new Habit { Id = id++, Name = name, Created = today, Settled = today };
                    string icon = cell(r, "icon");
                    if (Array.IndexOf(HabitIcons, icon) >= 0) h.Icon = icon;
                    int color;
                    if (int.TryParse(cell(r, "color"), NumberStyles.Integer, Inv, out color)) h.Color = Math.Max(0, Math.Min(7, color));
                    int kind = Array.IndexOf(ScheduleNames, cell(r, "schedule").ToLowerInvariant());
                    h.Kind = kind < 0 ? ScheduleKind.Daily : (ScheduleKind)kind;
                    int mask = 0;
                    foreach (var d in cell(r, "days").Split(' ')) { int k = Array.IndexOf(DayNames, d); if (k >= 0) mask |= 1 << k; }
                    h.DaysMask = h.Kind == ScheduleKind.Weekdays && mask != 0 ? mask : 0x7F;
                    int per;
                    if (int.TryParse(cell(r, "times_per_week"), NumberStyles.Integer, Inv, out per)) h.TimesPerWeek = per;
                    TimeSpan rem;
                    if (TimeSpan.TryParseExact(cell(r, "reminder"), "hh\\:mm", Inv, out rem)) h.ReminderMinutes = (int)rem.TotalMinutes;
                    string arch = cell(r, "archived").ToLowerInvariant();
                    h.Archived = arch == "yes" || arch == "true" || arch == "1";
                    DateTime created;
                    if (DateTime.TryParseExact(cell(r, "created"), "yyyy-MM-dd", Inv, DateTimeStyles.None, out created) && created <= today) h.Created = created;
                    list.Add(h);
                    added++;
                }
                else merged++;
                foreach (var d in cell(r, "checks").Split(new[] { ' ', ';' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    DateTime day;
                    if (DateTime.TryParseExact(d, "yyyy-MM-dd", Inv, DateTimeStyles.None, out day) && day <= today)
                    {
                        h.Checks.Add(day);
                        if (day < h.Created) h.Created = day;
                    }
                }
            }
            if (added + merged > 0) s.Habits.Load(list, s.Habits.Freezes);
            return "Added " + added + (added == 1 ? " habit" : " habits") + (merged > 0 ? ", merged check-ins into " + merged + "." : ".");
        }

        static readonly string[] HabitIcons = { "flame", "book", "dumbbell", "run", "bike", "droplet", "apple", "coffee", "moon", "bed", "sun", "leaf", "heart", "smile", "bulb", "code", "pen", "music", "globe", "coin", "target", "star", "bolt", "check" };
    }

    // A small JSON reader: objects become Dictionary<string, object>, arrays List<object>,
    // whole numbers long, other numbers double.
    sealed class JsonReader
    {
        readonly string s;
        int i;

        public JsonReader(string text) { s = text ?? ""; }

        public object Read()
        {
            var v = Value();
            Space();
            if (i != s.Length) throw new FormatException("trailing text");
            return v;
        }

        void Space() { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

        char Peek() { Space(); if (i >= s.Length) throw new FormatException("end"); return s[i]; }

        void Expect(char c) { if (Peek() != c) throw new FormatException("expected " + c); i++; }

        object Value()
        {
            char c = Peek();
            if (c == '{')
            {
                i++;
                var o = new Dictionary<string, object>();
                if (Peek() == '}') { i++; return o; }
                while (true)
                {
                    string k = String();
                    Expect(':');
                    o[k] = Value();
                    if (Peek() == ',') { i++; continue; }
                    Expect('}');
                    return o;
                }
            }
            if (c == '[')
            {
                i++;
                var a = new List<object>();
                if (Peek() == ']') { i++; return a; }
                while (true)
                {
                    a.Add(Value());
                    if (Peek() == ',') { i++; continue; }
                    Expect(']');
                    return a;
                }
            }
            if (c == '"') return String();
            if (Word("true")) return true;
            if (Word("false")) return false;
            if (Word("null")) return null;
            int start = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            string num = s.Substring(start, i - start);
            long n;
            if (long.TryParse(num, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) return n;
            double d;
            if (double.TryParse(num, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return d;
            throw new FormatException("bad value");
        }

        bool Word(string w)
        {
            if (string.CompareOrdinal(s, i, w, 0, w.Length) != 0) return false;
            i += w.Length;
            return true;
        }

        string String()
        {
            Expect('"');
            var sb = new StringBuilder();
            while (true)
            {
                if (i >= s.Length) throw new FormatException("open string");
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                if (i >= s.Length) throw new FormatException("bad escape");
                char e = s[i++];
                switch (e)
                {
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u':
                        if (i + 4 > s.Length) throw new FormatException("bad escape");
                        sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        i += 4;
                        break;
                    default: sb.Append(e); break;
                }
            }
        }
    }
}
