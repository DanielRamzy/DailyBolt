using System;
using System.Collections.Generic;

namespace Dailybolt.Core
{
    public sealed class TodoItem
    {
        public long Id;
        public string Text;
        public bool Done;
        public string Notes = "";
        public DateTime CompletedUtc; // when it was last checked off (orders the Completed list)
        public DateTime Due;          // day key (4 am boundary); DateTime.MinValue = no date
        public int Priority;          // 0 none, 1 low, 2 medium, 3 high
        public List<string> Tags = new List<string>();

        public bool HasDue { get { return Due != DateTime.MinValue; } }

        public TodoItem(long id, string text, bool done)
        {
            Id = id;
            Text = text;
            Done = done;
        }
    }

    public enum DockOpacity { Transparent = 0, Semi = 1, Opaque = 2 }

    public enum ThemeMode { Dark = 0, Light = 1 }

    public sealed class Settings
    {
        public DockOpacity DockOpacity = DockOpacity.Semi;
        public bool FadeWhenFloating;
        public ThemeMode Theme = ThemeMode.Dark;
        public int Accent;
        public int DotSize = 1;
        public bool SnapToEdges = true;
        public bool TuckIntoEdges = true; // docked dot hides half of itself past the screen edge

        // Dashboard window bounds in DIPs (restored on the next open).
        public bool HasDash, DashMax;
        public int DashX, DashY, DashW, DashH;
        public bool Sound = true;
        public bool AutoCollapse;
        public int Effects; // 0 full, 1 calm (no bursts or floating numbers), 2 off (no banners either)
        public int FocusMinutes = 25, BreakMinutes = 5;

        // The 16-bit look: window colour (Palette.WindowNames), the sky on Today
        // (0 follows the clock, then morning, day, dusk, night), tick sound effects, old-TV lines.
        public int Window;
        public int Sky;
        public bool Sfx;
        public bool Crt;

        // Saved top-left of the dot in physical pixels.
        public bool HasPosition;
        public int DotX;
        public int DotY;

        public static double OpacityFor(DockOpacity o)
        {
            switch (o)
            {
                case DockOpacity.Transparent: return 0.3;
                case DockOpacity.Semi: return 0.6;
                default: return 1.0;
            }
        }

        public static int DotDiameter(int size)
        {
            switch (size)
            {
                case 0: return 36;
                case 2: return 54;
                default: return 44;
            }
        }

        public void Normalize()
        {
            if (!Enum.IsDefined(typeof(DockOpacity), DockOpacity)) DockOpacity = DockOpacity.Semi;
            if (!Enum.IsDefined(typeof(ThemeMode), Theme)) Theme = ThemeMode.Dark;
            if (Accent < 0 || Accent >= Palette.AccentCount) Accent = 0;
            if (DotSize < 0 || DotSize > 2) DotSize = 1;
            if (Window < 0 || Window >= Palette.WindowCount) Window = 0;
            if (Sky < 0 || Sky > 4) Sky = 0;
            if (Effects < 0 || Effects > 2) Effects = 0;
            if (Array.IndexOf(FocusRules.Lengths, FocusMinutes) < 0) FocusMinutes = 25;
            if (Array.IndexOf(FocusRules.Breaks, BreakMinutes) < 0) BreakMinutes = 5;
        }
    }

    public sealed class AppState
    {
        public readonly TodoStore Tasks = new TodoStore();
        public readonly HabitStore Habits = new HabitStore();
        public readonly NoteStore Notes = new NoteStore();
        public readonly Game Game = new Game();
        public readonly CountdownTimer Timer = new CountdownTimer();
        public readonly FocusRun Pomo = new FocusRun();
        public readonly List<FocusSession> Focus = new List<FocusSession>();
        public readonly SortedDictionary<DateTime, JournalEntry> Journal = new SortedDictionary<DateTime, JournalEntry>();
        public DateTime ReviewSeen = DateTime.MinValue; // week start of the last weekly review opened
        public Settings Settings = new Settings();
    }
}
