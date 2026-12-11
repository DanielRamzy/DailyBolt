using System;
using System.Collections.Generic;
using System.Windows.Controls;
using System.Windows.Threading;
using Dailybolt.Core;

namespace Dailybolt
{
    // Keeps a panel of TaskRows in step with the task store, for the dot's list and the
    // dashboard alike. Only real changes animate, and a task you check off stays a beat (so
    // the tick plays and a mis-click can be undone) before it slides away to Completed.
    sealed class TaskRowList
    {
        const int LingerMs = 900;

        readonly Panel host;
        readonly Func<TaskRow> make;
        readonly Dictionary<long, TaskRow> rows = new Dictionary<long, TaskRow>();
        readonly Dictionary<long, DispatcherTimer> lingering = new Dictionary<long, DispatcherTimer>();

        // Raised when a lingering row's beat is over; the owner re-syncs to let it leave.
        public event Action LingerEnded;

        public TaskRowList(Panel host, Func<TaskRow> make)
        {
            this.host = host;
            this.make = make;
        }

        public int Count { get { return rows.Count; } }
        public IEnumerable<TaskRow> Rows { get { return rows.Values; } }

        public TaskRow RowFor(long id)
        {
            TaskRow row;
            return rows.TryGetValue(id, out row) ? row : null;
        }

        // Shows the active tasks (plus lingering ones) that pass `include`. Returns the row
        // that was just added, if any, so the owner can scroll it into view.
        public TaskRow Sync(List<TodoItem> items, bool animate, Func<TodoItem, bool> include)
        {
            return Sync(items, animate, include, false);
        }

        // showDone: the Completed view. Rows are finished tasks; un-checking one lets it leave.
        public TaskRow Sync(List<TodoItem> items, bool animate, Func<TodoItem, bool> include, bool showDone)
        {
            var alive = new HashSet<long>();
            foreach (var item in items)
            {
                alive.Add(item.Id);
                TaskRow shown;
                if (showDone || !item.Done) CancelLinger(item.Id);
                else if (animate && rows.TryGetValue(item.Id, out shown) && !shown.IsDone && !lingering.ContainsKey(item.Id))
                    StartLinger(item.Id);
            }
            foreach (long id in new List<long>(lingering.Keys)) if (!alive.Contains(id)) CancelLinger(id);

            var visible = new HashSet<long>();
            foreach (var item in items)
            {
                bool state = showDone ? item.Done : (!item.Done || lingering.ContainsKey(item.Id));
                if (state && (include == null || include(item))) visible.Add(item.Id);
            }

            var gone = new List<long>();
            foreach (var kv in rows) if (!visible.Contains(kv.Key)) gone.Add(kv.Key);
            foreach (long id in gone)
            {
                var row = rows[id];
                rows.Remove(id);
                if (animate) row.AnimateOut(() => host.Children.Remove(row));
                else host.Children.Remove(row);
            }

            TaskRow prev = null, added = null;
            foreach (var item in items)
            {
                if (!visible.Contains(item.Id)) continue;
                TaskRow row;
                if (!rows.TryGetValue(item.Id, out row))
                {
                    row = make();
                    rows[item.Id] = row;
                    row.Bind(item, false);
                    host.Children.Insert(prev == null ? 0 : host.Children.IndexOf(prev) + 1, row);
                    if (animate)
                    {
                        row.AnimateIn();
                        added = row;
                    }
                }
                else
                {
                    row.Bind(item, animate);
                    // Keep the store's order (a drag moved it). Only rows that are out of order
                    // move, so a row you're typing in keeps its focus.
                    if (prev != null)
                    {
                        int at = host.Children.IndexOf(row), after = host.Children.IndexOf(prev);
                        if (at < after)
                        {
                            host.Children.RemoveAt(at);
                            host.Children.Insert(after, row); // `after` shifted down by one with the removal
                        }
                    }
                    else if (host.Children.IndexOf(row) != 0 && FirstLiveIndex() < host.Children.IndexOf(row))
                    {
                        host.Children.Remove(row);
                        host.Children.Insert(0, row);
                    }
                }
                prev = row;
            }
            return added;
        }

        int FirstLiveIndex()
        {
            for (int i = 0; i < host.Children.Count; i++)
            {
                var r = host.Children[i] as TaskRow;
                if (r != null && rows.ContainsKey(r.Id) && rows[r.Id] == r) return i;
            }
            return int.MaxValue;
        }

        void StartLinger(long id)
        {
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(LingerMs) };
            t.Tick += delegate
            {
                t.Stop();
                lingering.Remove(id);
                var h = LingerEnded;
                if (h != null) h();
            };
            lingering[id] = t;
            t.Start();
        }

        void CancelLinger(long id)
        {
            DispatcherTimer t;
            if (!lingering.TryGetValue(id, out t)) return;
            t.Stop();
            lingering.Remove(id);
        }
    }
}
