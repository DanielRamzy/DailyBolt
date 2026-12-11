using System;
using System.Runtime.InteropServices;
using Dailybolt.Core;

namespace Dailybolt
{
    static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct POINT { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public static readonly IntPtr HWND_BROADCAST = new IntPtr(0xffff);

        public const uint SWP_NOSIZE = 0x0001, SWP_NOMOVE = 0x0002, SWP_NOZORDER = 0x0004,
                          SWP_NOACTIVATE = 0x0010, SWP_NOOWNERZORDER = 0x0200;
        public const int GWL_EXSTYLE = -20, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;
        public const int WM_HOTKEY = 0x0312, WM_DISPLAYCHANGE = 0x007E, WM_SETTINGCHANGE = 0x001A,
                         WM_MOUSEACTIVATE = 0x0021, MA_NOACTIVATE = 3, SPI_SETWORKAREA = 0x002F;
        public const uint MOD_ALT = 0x1, MOD_CONTROL = 0x2, MOD_NOREPEAT = 0x4000;

        public static readonly uint ShowMeMessage = RegisterWindowMessage("Dailybolt.ShowMe.v1");

        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")]
        static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")]
        static extern bool GetWindowRect(IntPtr hWnd, out RECT r);
        [DllImport("user32.dll")]
        static extern IntPtr MonitorFromRect(ref RECT r, uint flags);
        [DllImport("user32.dll")]
        static extern IntPtr MonitorFromPoint(POINT p, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);
        [DllImport("user32.dll")]
        static extern int GetWindowLong(IntPtr hWnd, int index);
        [DllImport("user32.dll")]
        static extern int SetWindowLong(IntPtr hWnd, int index, int value);
        [DllImport("user32.dll")]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint modifiers, uint vk);
        [DllImport("user32.dll")]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern uint RegisterWindowMessage(string name);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr FindWindow(string className, string title);
        [DllImport("user32.dll")]
        public static extern bool AllowSetForegroundWindow(int processId);
        [DllImport("user32.dll")]
        static extern IntPtr GetWindow(IntPtr hWnd, uint cmd);
        [DllImport("user32.dll")]
        static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")]
        public static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        static extern bool SetForegroundWindow(IntPtr hWnd);

        // A hotkey press lets us take the foreground; this makes sure the box gets the keys.
        public static void ForceForeground(IntPtr hwnd) { SetForegroundWindow(hwnd); }

        public static POINT Cursor()
        {
            POINT p;
            GetCursorPos(out p);
            return p;
        }

        public static RectI WindowRect(IntPtr hwnd)
        {
            RECT r;
            GetWindowRect(hwnd, out r);
            return new RectI(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
        }

        public static void Move(IntPtr hwnd, int x, int y)
        {
            SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
        }

        public static void BringToTop(IntPtr hwnd)
        {
            SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
        }

        // True when some other visible always-on-top window sits above ours and overlaps it.
        // Lets the keep-on-top check skip the (compositor-syncing) SetWindowPos when not needed.
        public static bool IsCovered(IntPtr hwnd, IntPtr ignore)
        {
            const uint GW_HWNDPREV = 3;
            const int WS_EX_TOPMOST = 0x8;
            var me = WindowRect(hwnd);
            for (IntPtr h = GetWindow(hwnd, GW_HWNDPREV); h != IntPtr.Zero; h = GetWindow(h, GW_HWNDPREV))
            {
                if (h == ignore || !IsWindowVisible(h) || (GetWindowLong(h, GWL_EXSTYLE) & WS_EX_TOPMOST) == 0) continue;
                var r = WindowRect(h);
                if (r.X < me.Right && me.X < r.Right && r.Y < me.Bottom && me.Y < r.Bottom) return true;
            }
            return false;
        }

        public static void AddExStyle(IntPtr hwnd, int bits)
        {
            SetWindowLong(hwnd, GWL_EXSTYLE, GetWindowLong(hwnd, GWL_EXSTYLE) | bits);
        }

        // Work area (screen minus taskbar) of the monitor nearest to the rect, in physical px.
        public static RectI WorkAreaFor(RectI r)
        {
            var rc = new RECT { Left = r.X, Top = r.Y, Right = r.Right, Bottom = r.Bottom };
            return WorkArea(MonitorFromRect(ref rc, 2 /* MONITOR_DEFAULTTONEAREST */));
        }

        // Edges of the dot's work area that it may tuck half past: the work-area edge must be
        // the monitor's edge (not the taskbar) with no other monitor beyond it, otherwise the
        // "hidden" half would show up on the neighbouring screen or sit over the taskbar.
        public static Edges TuckableEdges(RectI dot)
        {
            var rc = new RECT { Left = dot.X, Top = dot.Y, Right = dot.Right, Bottom = dot.Bottom };
            IntPtr monitor = MonitorFromRect(ref rc, 2 /* MONITOR_DEFAULTTONEAREST */);
            var mi = new MONITORINFO();
            mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
            if (monitor == IntPtr.Zero || !GetMonitorInfo(monitor, ref mi)) return Edges.None;
            RECT m = mi.rcMonitor, w = mi.rcWork;
            int cx = (int)dot.CenterX, cy = (int)dot.CenterY;
            var e = Edges.None;
            if (w.Left == m.Left && Nothing(m.Left - 1, cy)) e |= Edges.Left;
            if (w.Right == m.Right && Nothing(m.Right, cy)) e |= Edges.Right;
            if (w.Top == m.Top && Nothing(cx, m.Top - 1)) e |= Edges.Top;
            if (w.Bottom == m.Bottom && Nothing(cx, m.Bottom)) e |= Edges.Bottom;
            return e;
        }

        static bool Nothing(int x, int y)
        {
            return MonitorFromPoint(new POINT { X = x, Y = y }, 0 /* MONITOR_DEFAULTTONULL */) == IntPtr.Zero;
        }

        public static RectI PrimaryWorkArea()
        {
            return WorkArea(MonitorFromPoint(new POINT(), 1 /* MONITOR_DEFAULTTOPRIMARY */));
        }

        static RectI WorkArea(IntPtr monitor)
        {
            var mi = new MONITORINFO();
            mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
            if (monitor == IntPtr.Zero || !GetMonitorInfo(monitor, ref mi))
                return new RectI(0, 0, 1280, 720);
            var w = mi.rcWork;
            return new RectI(w.Left, w.Top, w.Right - w.Left, w.Bottom - w.Top);
        }
    }
}
