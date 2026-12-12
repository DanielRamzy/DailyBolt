# Dailybolt

A habit, task and notes app for Windows that plays like a small 16-bit RPG of your day. An always-on-top dot on the edge of your screen opens your to-do list in one click. The full app adds streaks, XP and levels, trophies, a focus timer and stats.

![The Today page: the day's tasks, habits and a pixel sky that tracks your progress](docs/screenshots/today.png)

## Download and run

1. Download **Dailybolt.exe** from the [latest release](https://github.com/DanielRamzy/DailyBolt/releases/latest).
2. Run it. There's nothing to install: the whole app is one file of about 640 KB.
3. Windows may show **"Windows protected your PC"** because the app isn't code-signed. Click **More info**, then **Run anyway**.

It needs Windows 10 or 11 (it runs on the .NET Framework 4.8 that comes with Windows). Your data stays on your PC, in `%APPDATA%\Dailybolt`.

## Features

- **The dot:** always on top, snaps to any screen edge, and opens your task list with one click. `Ctrl+Alt+B` toggles it from anywhere.
- **Today:** the day's tasks and habits, a weekly chart, daily bounties, and Volt, who tells you what's next.
- **Streaks:** habits on a daily, weekday or times-a-week schedule, with streak freezes, milestones and a history heatmap.
- **Tasks:** due dates, priority, tags and quick-add (`Buy milk #home !! @fri`).
- **Notes:** pinned notes with simple markdown and clickable checkboxes.
- **The game layer:** XP for everything you finish, levels and ranks, combos, daily bounties and 22 trophies.
- **Focus:** a Pomodoro timer you can tie to a task; focused minutes earn XP.
- **Stats:** weekly and monthly charts, a one-line mood journal, a weekly review and a "don't break the chain" view.
- **Quick capture:** `Ctrl+Alt+Space` anywhere adds a task, a note or a habit check-in.
- **Your data:** daily backups, plus JSON and CSV export and import.

| Focus | Stats |
|---|---|
| ![The Focus page with a running timer](docs/screenshots/focus.png) | ![The Stats page with weekly totals and a chart](docs/screenshots/stats.png) |

| Tasks | The dot's list |
|---|---|
| ![The Tasks page with a task's details open](docs/screenshots/tasks.png) | <img src="docs/screenshots/dot-list.png" width="300" alt="The list that opens from the dot"> |

## Using it

| Do this | What happens |
|---|---|
| Launch `Dailybolt.exe` | A small dot pops in on the right edge of the screen. It shows how many tasks are left, or ✓ when there are none. |
| **Click** the dot | The list blooms out of the dot. Click the dot (now an ✕) to fold it back. |
| **Drag** the dot | It follows the cursor 1:1. Drop it near a side or corner and it snaps there. Flick it and it glides to the edge. |
| Dot docked on an edge | Half of it tucks past the screen edge and its number or icon moves onto the visible half. In a corner, it hides half into the side, flush with the corner. It also fades to the transparency you picked (*Transparent / Semi / Opaque*) and turns solid again when you hover over it. It never tucks toward a second monitor or over the taskbar. |
| **+ Add a task** (or `Ctrl+N`) | Type, press `Enter`, and keep typing for the next task. `Esc` closes the box. |
| Click a task's circle | Checks it off with an animated tick. After a moment the task slides away to **Completed**. Click the circle again before then to undo. |
| **⋯ → Completed tasks** | Everything you've finished, newest first. Click ↺ (or the filled circle) to bring a task back to the list, 🗑 to delete it for good, or **Delete all completed**. |
| The small **arrow under a task** | Unfolds a notes box for that task. Notes save as you type. When closed, the first line shows as a preview under the task. `Esc` or `Ctrl+Enter` closes it. |
| **Double-click** a task (or its ⏱ button) | Opens the timer: 5 min, 10 min, 15 min, 30 min, 1 hr, 2 hr, or a custom h:m:s. |
| While a timer runs | The dot shows the countdown with a progress ring, even when the list is folded. The list shows a timer bar with pause, +1 min and stop. |
| Timer ends | A chime plays and the dot pulses with a ringing bell. Click it to see **Time's up** with *Mark done*, *+5 min* or *Dismiss*. |
| Right-click a task | Start timer, Focus on this, Rename, Mark done, Delete. |
| Right-click the dot | Quick menu: **Open Dailybolt**, check in today's habits, open the list, new task, **new note** (opens Notes with a blank note), pause or stop the timer, Options, Quit. |
| `Ctrl+Alt+B` anywhere | Opens or closes the list. If an alarm is ringing, it acknowledges it. |
| `Ctrl+Alt+Space` anywhere | **Quick capture:** a small box by the cursor. Type a task (with the usual `#tag !high @tomorrow`), `n: text` for a note, or `h: name` to check in a habit (part of the name is enough). `Enter` saves, `Esc` closes. |
| Click the **Dailybolt logo** in the list's header, press `Ctrl+Alt+O`, or launch `Dailybolt.exe` again | Opens the Dailybolt app (the dashboard), or brings it to the front if it's already open. |
| `Esc` in the list | Closes the open sheet, then folds the list. |

### The Dailybolt app (dashboard)

A normal window with a taskbar entry. Closing it only hides it: the dot keeps running and reopening is instant. It remembers its size and position.

- **Sidebar:** your player card (level, rank, XP bar, best streak, freezes), the sections, and today's bounties when the window is tall enough (click them for Trophies). `Ctrl+1`…`Ctrl+8` switch between them, and `Ctrl+N` adds a task (a note on the Notes page).
- **Today:** a greeting, one nudge toward the next useful thing, today's habits, today's tasks, this week's completions chart, and daily quests.
- **Tasks on Today are the dot's own list.** A change in either place shows up in the other immediately.
- **A day runs from 4:00 am to 4:00 am,** so late-night work still counts for the day you were living.
- **Today's tasks** are the ones due today, the overdue ones, and anything without a date. A link underneath opens what's scheduled later, and clicking a task opens its details in Tasks.
- **Volt's nudge** points at the next useful thing. A habit you stack after another ("Stretch after Coffee") is suggested once the first is done. On Sundays, until you open it, Volt sums up the week; click the box to read the review on Stats.

### Focus

- A Pomodoro timer: 25 min of focus, then a 5 min break (15/25/50 and 5/10/15 in **Settings → Focus**).
- Pick a task for the block on the Focus page, or choose **Focus on this** from a task's right-click menu. The countdown also shows on the dot.
- Each focused minute pays 1 XP, up to 120 a day. Stopping early still logs the minutes done. A chime and a banner mark the end of a block and of the break.
- The last sessions are listed on the page. Two trophies: **Deep Focus** (one 50-minute block) and **Focus Marathon** (10 hours in all). A "Focus for 25 minutes" bounty appears once you've used focus.

### Stats, journal and weekly review

- **Week or month:** totals for tasks done, check-ins, focus time and XP against the period before, and a bar chart of any of the four. In week view, each day shows its mood.
- **Journal (optional):** a mood face and one line for today. It saves as you type and the last few entries are listed.
- **Best day:** the day you earned the most XP.
- **Week in review** (this week or last): what went well, the streaks still alive, and one suggestion for next week (your weakest habit, tied to your strongest one).
- **Don't break the chain:** every habit over the last 30 days: done, frozen, missed or a rest day.

### Your data

- A copy of your data is saved to a `backups` folder next to it once a day; the newest 14 are kept. **Settings → Your data** has Back up now and Open folder.
- **Export JSON** saves everything, and **Export CSV** saves two files (tasks and habits) for a spreadsheet.
- **Import** takes a JSON export, a backup `.dat` or a CSV. JSON and backups replace your data (settings stay) after you confirm. A CSV adds tasks or habits and skips ones you already have. Either way, a `before-import` backup is made first.

### XP and trophies

Everything you finish pays XP. Undo it and the XP goes back.

- **Pay:** a task 10 XP (15 if high priority); a habit check-in 10 + your streak (up to +10); a streak milestone 25 to 1,000; a perfect day (every task due today and every habit done) 50.
- **Combo:** the 3rd thing done within 10 minutes of the last pays x1.25, the 5th and on x1.5.
- **Levels** cost 100 x level^1.1 XP each (about 2,700 for level 20). Ranks: Novice, Apprentice (5), Maker (10), Achiever (15), Pro (20), Elite (30), Master (40), Legend (50).
- **Bounties:** three small quests a day (new at 4 am), picked from what you actually have, plus one weekly challenge worth 150 XP.
- **Trophies page:** your rank ladder with the day you reached each rank, the bounties, the shop, and 22 trophies; locked ones show how close you are.
- **Shop:** a streak freeze costs 300 XP. Spending never lowers your level.
- **Settings → Effects → Rewards:** Full, Calm (no bursts or floating XP) or Off (no banners either).
- An existing save starts at level 1 the first time: past work isn't paid back, so nothing jumps.

### Notes

Quick notes that save as you type.

- **New note:** the NEW NOTE button or `Ctrl+N` on this page. A note you leave empty disappears.
- **Writing:** click a note to edit its plain text; `Esc`, `Ctrl+Enter` or clicking elsewhere shows it formatted again. The first line is its title in the list.
- **Markdown-lite:** `# ` heading, `**bold**` (shown in gold), `- ` or `* ` bullet, `- [ ] ` checkbox (`- [x] ` ticked). Indent with two spaces. Enter continues a list; Enter on an empty item ends it.
- **Checkboxes** tick with a click while reading, no need to edit. The list shows how many are done ("2 / 5").
- **Pin** keeps a note at the top. Otherwise the newest edit comes first.
- **Search** (`Ctrl+F` on this page): every word you type must appear in the note.
- **Trash:** TRASH moves a note there. The Trash view can RESTORE it, DELETE FOREVER, or EMPTY TRASH (each asks twice). Binned notes stay until you do.

### Tasks

The dot's list, with room to plan. It's the same list everywhere: a change in the dot, on Today or in Tasks shows up in the others at once.

- **Quick add,** in any add box, including the dot's:
  - `#word` adds a tag;
  - `!`, `!!` or `!!!` sets low, medium or high priority (also `!low`, `!med`, `!high`);
  - `@today`, `@tomorrow`, `@fri` (the next Friday) or `@nextweek` (next Monday) sets the due date.

  So `Call the dentist @tomorrow #health !!` does it all in one line. Words like `C#` or `AT&T` are left alone.
- **Views:** All, Today (due today plus anything overdue), Upcoming (soonest first), No date, and Completed. Each shows its count.
- **Tags:** tags in use appear as chips; click one to show only those tasks, and click it again to clear. New tasks added while a tag is selected get that tag. In the Today view they're due today.
- **Search** (`Ctrl+F`) matches the title, notes and tags. Every word you type must match.
- **Rows** show the due date (green for today, red when overdue) and tags. The check ring takes the priority colour: blue for low, amber for medium, rose for high.
- **Details:** click a task to open its panel. You can:
  - rename it;
  - set the due date with Today / Tomorrow / Next week or the month calendar (click the date again to clear it);
  - set the priority;
  - add or remove tags (Backspace removes the last one);
  - write notes;
  - mark it done, start a timer, or delete it (Delete asks twice).
- **Reorder:** drag a task by its body to a new place. The others slide aside to show where it will land. `Alt+Up` and `Alt+Down` move the selected task. Upcoming is always sorted by date, so it can't be reordered.
- **Completed:** un-check a task to restore it, or use *Clear all*.
- **Right-click** any task, including in the dot, for Due today, Due tomorrow, Clear due date and High priority.

### Streaks (habits)

- **New habit** (or `Ctrl+N` on the Streaks page): name, one of 24 icons, a colour, and how often. The choices are every day, chosen weekdays, or a number of times a week. You can also set an optional reminder time, and **Do it right after** another habit (habit stacking): the row then reads "· after Coffee", and Volt suggests it once Coffee is checked in.
- **Check in** with the big round button on a habit, on Today or in Streaks. Undo with another click.
- **Streak rules:**
  - A day runs from 4:00 am to 4:00 am.
  - Today never breaks a streak until it's over.
  - Days off on a weekday schedule are skipped.
  - Weekly habits count weeks in which you hit the target.
- **Fix past days:** click any day on the heatmap, up to a year back. Back-filling a gap rejoins the streak.
- **Detail view:** current and best streak, the 30-day completion rate, total check-ins, a history heatmap (as many weeks as fit, up to a year), and the milestone track: 3, 7, 14, 30, 50, 100, 365.
- **Milestones** pop a banner with confetti. Every check-in gets a small burst. With Windows' "Show animations" off, the particles are skipped.
- **Streak freezes:**
  - You earn one for every 7 days a streak crosses. You can hold 3.
  - When you miss a day on a streak of 3 or more, a freeze is spent automatically at 4:00 am (or when the PC wakes) and the streak survives.
  - You're told by a card beside the dot and a note on Today. The day shows blue on the heatmap.
  - Checking in that day after all gives the freeze back.
- **Reminders:** at the set time, if the habit isn't done, a card slides in beside the dot with *Done* and *In 30 min*, and the dot pulses gently.
- **Quick check-ins** are also in the dot's right-click menu.
- **Archive** hides a habit but keeps its history. **Delete** asks twice. Right-click a habit to move it up or down.

### Options (the ⋯ button)

- **Dot transparency when docked:** Transparent, Semi or Opaque, plus *Fade when floating too*.
- **Dot size:** Small, Medium or Large.
- **Snap to edges and corners:** on or off.
- **Tuck half of the dot into the edge:** on by default.
- **Theme:** Dark or Light, with six accent colours (Enamel blue, Signal red, Forest, Ochre, Plum, Graphite). The accent also colours the dashboard's side rail. Changes cross-fade live. The visual system is written down in `DESIGN.md`.
- **Alarm sound:** on or off. ▶ previews the chime.
- **Collapse when I click away:** folds the list automatically.
- **Start with Windows:** adds a per-user Run entry, so no admin rights are needed.
- **Quit Dailybolt.**

Your tasks, settings, dot position and any running timer are saved to `%APPDATA%\Dailybolt\dailybolt.dat`. Saves are atomic and the previous version is kept as `dailybolt.dat.bak`. A timer keeps counting while the app is closed. If it finished in the meantime, you get the alarm on the next launch.

## Build

```powershell
.\build.ps1
```

This runs the unit tests, then builds `dist\Dailybolt.exe` with the MSBuild that ships inside Windows (`%WINDIR%\Microsoft.NET\Framework64\v4.0.30319`). No Visual Studio or SDK is needed. To regenerate the icon, run `python tools\make_icon.py` (standard library only).

## Tests

| Script | What it covers |
|---|---|
| `tests\run-tests.ps1` | 93 unit tests for the core logic: focus (the block and break cycle, stopping early, XP and its daily cap), the journal, stats ranges, the weekly review, habit stacking, daily backups, JSON export/import (round trip, rejecting other files), CSV export/import; XP (level curve, first run, task and habit pay, combos, quests, trophies, buying freezes, saving), notes (order, pins, search, trash, markdown-lite parsing, checkbox toggling, saving), streak math (schedules, freezes, milestones, back-filling, reminders), task store with due dates, priority, tags, quick-add parsing, views, search and drag reordering, notes, the Completed list, half-tucking, the 4 am day boundary across DST and time zones, migration of old BoldList saves, wall-clock timer (pause, snooze, restore after restart), time formatting, snapping and flick geometry including negative multi-monitor coordinates, panel placement, the save format (round trip, corrupt input, backup fallback). |
| `tests\run-selftest.ps1` | Starts the real app against a throwaway data folder and drives every feature through the actual windows, including the dashboard, Streaks, Tasks, Notes, Trophies, Focus, Stats, quick capture and import/export: 245 checks, including frame-time measurements. It saves screenshots of each state. |
| `tests\input-test.ps1` | Uses the **real mouse** (it takes over the cursor for a few seconds) for click open/close, 1:1 drag, drop, flick-to-edge, the right-click menu, both global shortcuts, and a second launch opening the dashboard. Before every press it checks that the window under the cursor is Dailybolt's dot. |
| `tests\measure.ps1` / `tests\perf.ps1` | Startup time and memory, and median animation frame times. |

## Performance notes

Measured on an i7-6820HQ laptop at 59 Hz:

- **Startup:** about 0.35–0.6 s from launch to dot on screen. That's faster than an empty WPF window on this machine, because the process starts CPU-rendered and the GPU is only enabled for the list window after the dot is showing.
- **Memory:** about 57 MB private with the dot, about 67 MB with the dashboard open.
- **Dashboard:** about 0.45 s to open the first time, about 20 ms to reopen, page switches at 60 fps.
- **Idle CPU:** 0 ms over 5 s with the dashboard closed. Nothing ticks unless a timer or focus block is running, and then only once per displayed second. The Today page's sky animates at 8 fps while it's on screen.
- **Animations:** open about 16–17 ms per frame (60 fps), fold and theme cross-fade about 18–21 ms per frame.
- **Dragging:** about 2 ms per mouse move. The dot is moved with `SetWindowPos` and never repainted.

Why it's built this way:

- Transparent topmost windows are "layered" windows, which are slow if every frame pays for a blur. So there are no `DropShadowEffect`s. The card's shadow is thin concentric rings and the dot's shadow is one radial gradient.
- The list opens with an *iris*: a circular clip that grows out of the dot. Unlike scaling, clipping never re-rasterises the text at a new size, so every frame stays cheap and there's nothing to prepare before the first one.
- Theme brushes carry a permanent zero-length animation. WPF can't freeze an animated brush, so a theme change just recolours the same brushes in place and the whole UI cross-fades, with no resource swapping.

## Licence

The code is © 2026 DanielRamzy, all rights reserved: you may read it, but not reuse or redistribute it without permission.

The bundled fonts, Jersey 10 and DotGothic16 (plus a heavier cut of it made for this app), are under the SIL Open Font License 1.1. Their copyright notices and the licence are in [`src/Fonts/OFL.txt`](src/Fonts/OFL.txt).
