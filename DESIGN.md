---
name: Dailybolt
description: A 16-bit console RPG of your day, as a native Windows tray dot, dot list and dashboard.
colors:
  slate-n0-outline: "#0A0B0E"
  slate-n1-sunken: "#131418"
  slate-n2-deep: "#1E2028"
  slate-n3-window: "#2C2F3A"
  slate-n4-hover: "#40444F"
  slate-n5-bevel-light: "#5E6370"
  slate-n6-soft-text: "#A8AEBC"
  gold-6: "#FFFBD0"
  gold-5: "#FFE680"
  gold-4: "#FFC020"
  gold-3: "#D89000"
  gold-2: "#9A5A00"
  gold-1: "#5A3200"
  leaf-5: "#B8F070"
  leaf-4: "#5CD65C"
  leaf-3: "#1FA040"
  leaf-2: "#116B2E"
  leaf-1: "#0A3A1E"
  fire-5: "#FFB830"
  fire-4: "#FF7A10"
  fire-3: "#E04000"
  ice-5: "#E8FBFF"
  ice-4: "#9AE4FF"
  ice-3: "#3EB0F0"
  ice-2: "#1C70B8"
  ruby-4: "#FF8890"
  ruby-3: "#F03848"
  ruby-2: "#B01828"
  ruby-1: "#3A0008"
  white-0: "#F4F4FF"
  white-1: "#C8C8E0"
  white-2: "#8A8AA8"
typography:
  display-hero:
    fontFamily: "Jersey 10"
    fontSize: "90px"
    fontWeight: 400
  display-number:
    fontFamily: "Jersey 10"
    fontSize: "64px"
    fontWeight: 400
  window-title:
    fontFamily: "Jersey 10"
    fontSize: "30px"
    fontWeight: 400
  nav:
    fontFamily: "Jersey 10"
    fontSize: "27px"
    fontWeight: 400
  section:
    fontFamily: "Jersey 10"
    fontSize: "24px"
    fontWeight: 400
  button:
    fontFamily: "Jersey 10"
    fontSize: "21px"
    fontWeight: 400
  label:
    fontFamily: "Jersey 10"
    fontSize: "19px"
    fontWeight: 400
  body:
    fontFamily: "DotGothic16"
    fontSize: "15px"
    fontWeight: 700
  body-small:
    fontFamily: "DotGothic16"
    fontSize: "13px"
    fontWeight: 400
rounded:
  none: "0px"
spacing:
  unit: "3px"
  row: "6px"
  inner: "9px"
  gutter: "21px"
  column-gap: "24px"
components:
  window:
    backgroundColor: "{colors.slate-n3-window}"
    textColor: "{colors.white-0}"
    rounded: "{rounded.none}"
    padding: "14px 17px"
  well:
    backgroundColor: "{colors.slate-n1-sunken}"
    textColor: "{colors.white-0}"
    padding: "3px 6px"
  button-chip:
    backgroundColor: "{colors.slate-n4-hover}"
    textColor: "{colors.white-0}"
    typography: "{typography.button}"
    height: "36px"
    padding: "0 12px"
  button-chip-hover:
    backgroundColor: "{colors.slate-n5-bevel-light}"
  button-primary:
    backgroundColor: "{colors.leaf-4}"
    textColor: "{colors.leaf-1}"
    typography: "{typography.button}"
    height: "36px"
    padding: "0 12px"
  button-primary-hover:
    backgroundColor: "{colors.leaf-5}"
  button-danger:
    backgroundColor: "{colors.ruby-2}"
    textColor: "{colors.white-0}"
    typography: "{typography.button}"
  button-danger-hover:
    backgroundColor: "{colors.ruby-3}"
  segment:
    backgroundColor: "{colors.slate-n1-sunken}"
    textColor: "{colors.white-0}"
    typography: "{typography.label}"
    height: "33px"
  segment-selected:
    backgroundColor: "{colors.gold-4}"
    textColor: "{colors.gold-1}"
  switch-on:
    backgroundColor: "{colors.leaf-3}"
    textColor: "{colors.white-0}"
    width: "60px"
    height: "27px"
  nav-item-selected:
    backgroundColor: "{colors.slate-n1-sunken}"
    textColor: "{colors.gold-5}"
    typography: "{typography.nav}"
    height: "36px"
---

# Design System: Dailybolt

## Overview

**Creative North Star: "The 16-Bit Quest Menu"**

Dailybolt is a 16-bit console RPG of your day. Every surface is a console menu window: a flat fill, a black outline, a white line, a bevel lit from the top-left, pixel-stepped corners and a hard drop shadow. Tasks are quests, habits are your party, and each tick pays out like a coin pickup. The world was chosen by the user (from 4-bit, then 8-bit, to 16-bit) and is recorded here as built.

Everything snaps to a 3 px art pixel. Sprites are drawn in code from character maps and scaled with nearest-neighbour sampling; nothing is antialiased on purpose. Colour comes from fixed ramps, never from gradients or blur. Motion is frame-by-frame: values jump in a few discrete steps and never ease.

The dashboard is dense but legible: chunky Jersey 10 lettering for anything you scan (titles, numbers, buttons, menu), DotGothic16 for anything you read (task names, messages, help lines).

**Key Characteristics:**
- Flat window fills from one 7-step ramp; seven window colours swap the whole ramp.
- Fixed meaning colours: gold, leaf, fire, ice, ruby.
- 3 px grid for borders, bevels, shadows, presses and motion steps.
- Hard shadows only: offset copies, no blur.
- Discrete keyframes; calm mode when Windows animations are off.

## Colors

Seven window ramps carry the chrome. Five fixed ramps carry meaning and never change with the window colour.

### Primary
- **Coin Gold** (gold-4, with gold-1..gold-6 as its ramp): energy and wins. Window titles, section labels, LV, the XP bar, the selected option (Segment, ToggleChip, Swatch frame, PickTile frame), the open menu entry (gold-5), menu hover text, links, the text caret, reward bursts and the shock ring. Text on gold is gold-1 or near-black, never white.

### Secondary
- **Leaf Green** (leaf ramp): done and go. The primary button ("+ NEW QUEST", leaf-4 on leaf-1 text), switch ON track (leaf-3), a ticked quest box (leaf-3 fill, leaf-5/leaf-2 bevel, white tick), "Saved.", "all done" lines.
- **Fire Orange** (fire ramp): streaks. The streak number (fire-4), the flame sprite, the combo word (fire-5).
- **Ice Blue** (ice ramp): streak freezes. Freeze gems, freeze legend tile.
- **Ruby Red** (ruby ramp): danger and overdue. DangerButton (ruby-2, hover ruby-3), the close button hover, the overdue "bang" sprite, `B.Danger` text (ruby-4 lifted to #FFB0B8 where needed).

### Neutral
- **Window ramp N0..N6** (Slate shown in the frontmatter; Blue, Purple, Forest, Teal, Crimson and Wood follow the same seven steps in `src/Core/Palette.cs`). N0 outline and app ground, N1 sunken wells and selected bars, N2 deep (ground dot grid), N3 window fill, N4 hover, N5 bevel light, N6 muted text.
- **Lettering Whites** (white-0 body text and the window line, white-1 secondary and help text, white-2 empty socket ring and dim sprite edges).
- **Translucent bevels** (`BevelLight` #59FFFFFF, `BevelShade` #73000000, `DropShade` #B3040406) so keys and chips bevel correctly on any fill.

### Named Rules
**The Fixed Meaning Rule.** Gold is energy, titles and selection; green is done; orange is streak; ice is freeze; red is danger and overdue. A meaning colour is never reused for decoration, and the window colour never takes over a meaning.

**The Legible Lift Rule.** Every text colour keeps 4.5:1 on the window fill (N3) and the sunken fill (N1). `Palette.Legible()` swaps streak, progress, freeze and danger to their lighter step on the lighter windows (Forest, Teal). Don't add a meaning colour without the same check.

**The Ramp-Only Rule.** Every colour belongs to a ramp. No gradients; the XP bar's "gradient" brush is four hard bands of the gold ramp.

## Typography

**Display Font:** Jersey 10 (embedded, OFL; Latin subset)
**Body Font:** DotGothic16 (embedded, OFL; Latin subset)
**Task Font:** DotGothic16 Heavy (key `Task`): the same letters with strokes one dot thicker, generated by `tools/make_heavy_font.py`
**Icons:** colour sprites (`Sprites.*`) and one-colour pixel masks in the text colour (`PixelGlyph`). Old Segoe MDL2 codes on `IconButton` / `WinButton` / menu entries map to masks automatically. Habit icons without a hand-made sprite are stamped onto a 16-px grid with a dark outline (`HabitLook.Art`).

**Character:** a tall scoreboard face for anything scanned, a 16-dot gothic for anything read. Body text is set Bold (WPF's synthetic bold doubles the dot strokes) with `TextFormattingMode="Display"`, so it never reads thin.

### Hierarchy
- **Hero** (Jersey 10, 90): "TODAY" on the sky, with a five-copy N0 outline and offset.
- **Big number** (Jersey 10, 54-64): the LV number, the streak (42), the panel timer (44).
- **Window title** (Jersey 10, 30, gold-4, hard shadow): QUEST LOG, PARTY · HABITS, SETTINGS. Banners use 36.
- **Menu** (Jersey 10, 27, white-0, hard shadow; selected gold-5).
- **Section label** (Jersey 10, 24, gold-4): groups inside a window (LOOK, EFFECTS, THE DOT, APP).
- **Button / count** (Jersey 10, 19-27): buttons 21 (hero actions 25), segments and chips 19, field labels 20 in muted, "1 / 3 CLEARED" 27.
- **Body** (DotGothic16 Bold, 15-16): task and habit names, setting names, the dialogue line (16). The dot list uses 14.
- **Small** (DotGothic16 Bold, 13; 11-12 in the dot list): help lines, metadata, week totals, hints. Colour white-1 or muted. HUD labels in the level window (rank, XP) use Jersey 20-22 instead.

### Named Rules
**The Scan / Read Rule.** Jersey 10 for titles, numbers, labels, buttons and menu entries (usually upper case). DotGothic16 for names, messages and help (sentence case). Never set a sentence in Jersey or a button in DotGothic.

**The Heavy Task Rule.** Everything about a task (title, notes, due date, tags, and the boxes they are typed in) uses the `Task` font on every surface. If task text needs to stand out more, make it heavier or brighter, never bigger. The notes preview is white-1, not muted.

**The Shaded Letter Rule.** All light text carries a hard N0 copy 2 px down-right, plain TextBlocks with no Effect, and DotGothic16 is always Bold. `TextShade.Install()` does this automatically for every light TextBlock on its first layout, so new text can't come out thin; big Jersey lettering on the dashboard uses the `Hard` effect instead. Opt a subtree out with `TextShade.Off` only where text moves or changes colour on a key (outlined TODAY, reward effects, the dot face, calendar days, view keys). The self-test fails any screenshot that shows unshaded light text.

**The Key Caps Rule.** Text on keys (ChipButton, Pill, Danger, Segment, ToggleChip) is upper-cased by the template (`GlyphContent` with `caps`), so a lower-case label in code still shows in caps.

## Layout

- **Grid:** one art pixel is 3 px. Borders, bevels, shadows (6 px offset = 2 units), presses (3 px) and motion steps all land on it. `UseLayoutRounding` and `SnapsToDevicePixels` are on.
- **Dashboard (1260 x 820, min 980 x 660):** a 33 px title strip, then a 279 px left column (level window above menu window, 21 px apart), a 24 px gap, and the page column. Outer margins 21. Windows inside a page sit 21 px apart.
- **Ground:** N0 with a 3 px N2 dot every 12 px, so windows float on a pixel grid.
- **Today:** the sky scene (76 art px tall, shown 3x) framed full width; QUEST LOG (1.1*) and PARTY · HABITS side by side; the dialogue box (portrait well + VOLT + one line) along the bottom.
- **Settings:** one window, two columns 36 px apart, each split into gold section labels.
- **Window padding:** 14-17 px (the `Card` default is 17,14); wells 6,3; rows 6-9 px apart.

## Elevation & Depth

Depth is pixel-art bevel plus one hard drop shadow; there is no blur anywhere.

### Shadow Vocabulary
- **Window drop** (`DropShade` #B3040406 at +6,+6, stepped like the window): every Card window, banner and toast.
- **Bevel** (light strip top/left in N5 or `BevelLight`, shade strip bottom/right in N1 or `BevelShade`, 3 px each): raised keys and windows. Swapped when `Sunken` (wells, pressed keys, the selected menu bar).
- **Hard letter shadow** (`DropShadowEffect` BlurRadius 0, depth 3, direction 315, #060608 at 0.9): big Jersey lettering on the GPU dashboard only.
- **TextShade** (N0 copy at +2,+2): body lettering anywhere, including CPU windows.

### Named Rules
**The Top-Left Sun Rule.** Light always comes from the top-left: bright edges top and left, shade bottom and right, shadows fall down-right.

**The No-Blur Rule.** Shadows are offset copies, never blurred. A soft shadow or glow is a bug.

## Shapes

No radius. Corners are stepped: `PixelFrame.Steps` cuts each corner in 3 px stairs (2 steps for windows, 1 for keys and chips, 0 for wells, bars and sockets). Each band (shadow, outline, white line) is drawn as a ring so no pixel is painted twice. The dot is the one round thing: a pixel circle built from a small mask scaled up with hard edges (shade, outline, rim, body), on the 3 px art grid.

## Components

### Window (`Card` style on `PixelFrame`)
- N0 outline, white-0 line, N3 flat fill, N5/N1 bevel, `DropShade`, 2-step corners, padding 17,14.
- Title row: gold `CardTitle` left, a white-1 `SectionMeta` count right ("2 to go").

### Well (`Well`)
- Sunken: N1 fill, black top-left, N4 bottom-right, square corners. Used for the add-quest field, the portrait, the badge in toasts.

### Buttons
- **ChipButton:** N4 key, 1-step corners, translucent bevel, Jersey 21, height 36. Hover swaps the fill to `Tag` (N5). Press sinks the bevel and shifts the whole key 3 px down-right.
- **PillButton (primary):** leaf-4 with leaf-1 text, hover leaf-5. One per view ("+ NEW QUEST", "+ NEW HABIT").
- **OnAccentButton:** gold-3 with gold-1 text, hover gold-5, height 33.
- **DangerButton:** ruby-2 with white text, hover ruby-3 ("QUIT DAILYBOLT").
- **IconButton:** 30x30; a bevelled N4 key appears on hover; press sinks and nudges the glyph 3 px.

### Choices
- **Segment / ToggleChip:** N1 keys, Jersey 19, height 33; chosen turns gold-4 with gold-1 text and gold-5/gold-3 bevel.
- **Switch:** 60x27 sunken track with OFF/ON lettering; ON is leaf-3 with white "ON"; the white knob jumps, it doesn't slide.
- **Swatch / PickTile:** 39x39 keys; hover white frame, chosen gold-4 frame (swatch adds the pixel tick).

### Quest check (`PixelCheck`)
- Empty: sunken N1 socket with a white-2 ring (white-0 when hot; priority may colour the ring).
- Ticked: white outline, leaf-3 box, leaf bevel, a white pixel tick that overshoots high and right. Bumps 1.5 > 0.85 > 1 in three frames (360 ms).

### Navigation (`NavItem`)
- Jersey 27, white-0, hard shadow. Hover shows the pointing glove sprite, poking 3 px every 0.3 s. Selected sits in a sunken N1 bar with gold-5 text. Keyboard focus draws a 3 px white frame. A gold count may sit on the right. Pages swap instantly with a blip sound.

### Fields
- `Field`: transparent DotGothic 15 inside a Well; gold-4 caret, gold-3 selection; a muted placeholder.

### Tooltip and scrollbar
- Tooltip: 1-step N1 window, DotGothic 13, no system shadow.
- Scrollbar: a 9 px N6 block with an N0 outline, shown only while hovering the list.

### Today sky scene (`SkyScene`)
- A side-scroller drawn into a 76 px tall bitmap, shown 3x, with Bayer dithering. The sky follows the clock (dawn, day, dusk, night) or the Settings choice. Done stops are flags, open stops are stones, labels below in Jersey; the player hops on the next stop and cheers on a tick.
- Ticks at 8 fps (125 ms) only while playing; holds the last frame after 45 s with no input, when hidden, and in calm mode.
- Overlays (TODAY, date box, cleared count, buttons, stop labels) are `BitmapCache`d so the scene never re-renders their lettering. Date and count sit in boxes of #B80A0B0E with a 3 px white-0 border.

### Level window
- LV (gold, 30) + level number (64), rank right; a segmented XP bar (four gold bands, a dark tick every tenth); "into / need XP" and "N TO GO"; flame + streak number in fire-4; freeze gems (ice, or empty slate). The bar climbs to a new value in 6 steps; on a level-up the window's outline blinks gold 3 times (120 ms) with a burst off the number.
- **Bounties** sit at the foot of the menu window: BOUNTIES (gold Jersey 20) and "done / total", then one row per quest: a 12 px box (leaf when done), DotGothic 12 text (struck through, muted when done), progress or "+XP" in Jersey 17. Hidden when the menu has no room.

### Trophies page
- Header TROPHIES + a muted summary line. Two windows side by side: RANK (LV, rank, XP to next and XP to spend, the 8-rank ladder with check / arrow / empty box and the date each rank was reached) and BOUNTIES (quest rows with a 9 px bar and "+XP", THIS WEEK, SHOP with the freeze key).
- TROPHY SHELF: 258 px tiles, earned first. Earned: gold-3 rim, Jersey name in gold-5, "EARNED 11 DEC" in leaf-4. Locked: no rim, icon at 30% opacity, a 9 px gold-3 bar and "x / target".

### Reward sequence (dashboard)
On every tick, in order: a sound (Tick, or Combo when the tick earned a combo), the player cheers, then, unless calm (Windows animations off, or Rewards set to Calm or Off):
1. A 30 px gold-4 shock ring scales 1 > 3 and fades in 5 steps over 420 ms.
2. 24 pixel bits (9 px, gold/leaf/white/fire, each with a hard shade edge) fly out on the 3 px grid in 8 steps over 680 ms.
3. The word ("NICE!", "STREAK n!", "CLEAR!") rises 42 px in gold-5 Jersey 34 over 9 steps / 900 ms.
4. When the XP paid a combo: "COMBO x1.25!" or "COMBO x1.5!" in fire-5 Jersey 54, scale 0.6 > 1.15 > 1, fades after 900 ms.
5. A coin sprite hops along a stepped arc (10 frames, 620 ms) into the CLEARED counter, which flashes; Coin sound.
6. Milestones and freezes queue a Banner: a small Card with a 3x sprite, gold Jersey 36 title and one white-1 line; drops 24 px in 4 steps, holds 2.4 s, fades in 4 steps; Fanfare sound. At most two wait in the queue. BOUNTY DONE!, WEEKLY CHALLENGE!, TROPHY! (with the trophy's icon) and LEVEL UP! use the same card (a level is celebrated only once, even if you drop below it and earn it back); Rewards: Off drops them.
7. "+N XP" in gold-5 Jersey 27 rises 30 px off the XP bar (between LV and the rank) in 6 steps, then fades in 3.

### Focus page
- Header FOCUS + "Today: n min in n blocks · +XP · total" summary. TIMER window: mode word (READY / FOCUS in gold / BREAK in leaf, Jersey 34), the countdown in white Jersey 150 with the `Hard` shade, a stepped progress bar, "On: task" line, keys (START FOCUS leaf; PAUSE/RESUME, STOP, SKIP BREAK chips), one help line.
- PICK A TASK: "No task" plus up to 8 open tasks (due today first) as rows with a 12 px box; the picked row is a dark well with gold text. FOCUS LOG: the last 7 blocks (time, minutes, task).

### Stats page
- Header STATS + a one-line week summary; WEEK / MONTH segment on the right.
- Four tiles (Card): label in white-1, value in Jersey 54 in its metric colour (tasks gold, check-ins leaf, focus ice, XP gold-5), "+n vs last week" in leaf or ruby.
- Chart window: TASKS / HABITS / FOCUS / XP segments; square bars in the metric colour on a dark baseline, value above, day labels below (today gold), the day's mood face under the label in week view.
- JOURNAL: five 10x10 mood faces as Well keys (red, orange, gold, leaf, teal; picked one gets a gold rim), a line field, RECENT entries. BEST DAY: date and XP in Jersey 40, the day's counts.
- WEEK IN REVIEW: THIS WEEK / LAST WEEK segment; WENT WELL (leaf squares), STREAKS KEPT (habit icon + Jersey name + days), NEXT WEEK (gold-5 line behind a 3 px gold bar).
- DON'T BREAK THE CHAIN: one row per habit, 30 square cells (habit colour done, ice freeze, ruby-2 missed, N0 rest, today with a gold ring), current streak in fire-4 Jersey, a legend.

### Quick capture
- A small topmost Card by the cursor: QUICK CAPTURE (gold Jersey), one Field, a hint row; the result line turns leaf (saved, closes after 700 ms) or ruby (error, stays open).

### App icon (`src/Dailybolt.ico`, from `tools/make_icon.py`)
- The dot as pixel art: an ink outline, a White0 rim and a slate (N2) coin with the gold bolt and its hard shade one art pixel down-right. Two hand-made grids scaled by whole numbers with hard edges: 16 art pixels for 16/32/64/128/256 px, 24 for 24/48 px.

### Dot, dot list and toasts
- **Dot:** a round pixel coin in the window colour (shade, outline, white rim, body masks), Jersey label at 1.5x size, aliased text.
- **Dot list (panel):** one Card window; DAILYBOLT in gold Jersey 29; a NEW QUEST leaf key; ALL CLEAR! empty state; timer in gold Jersey 44.
- **Toasts:** a Card window 336 wide beside the dot, a Well badge, Jersey upper-case title, shaded DotGothic body.

### Settings page
- One window titled SETTINGS with "Changes save on their own." (blinks "Saved." in leaf-4). Groups: LOOK (window colour swatches + name, sky), EFFECTS (sound effects, old-TV lines, alarm sound), THE DOT (size, see-through when docked, fade, snap, tuck, close on click-away), FOCUS (block and break length), APP (start with Windows, Quit), YOUR DATA (backup status, BACK UP NOW, OPEN FOLDER, EXPORT JSON, EXPORT CSV, IMPORT; a JSON import opens an inline confirm with a gold bar, REPLACE ALL in ruby and CANCEL).
- Each option is a Segment row or a Switch, with exactly one short help line under it (DotGothic 13, white-1).

## Do's and Don'ts

### Do:
- **Do** build every container from `PixelFrame` (Card, Well, keys) and keep every size, offset and step on the 3 px grid.
- **Do** animate with discrete keyframes (`Steps(...)`, `DiscreteDoubleKeyFrame`, `DiscreteColorKeyFrame`): 3-9 frames, positions rounded to 3 px. Theme changes are a palette swap in three hard steps over 240 ms. Every `Anim.*` helper is stepped at about 22 frames a second (`Anim.FrameMs`); the ease only shapes where each frame lands. The dot's snap moves in ~30 fps steps with no overshoot. Scrolling and dragging stay smooth: they follow the hand.
- **Do** check `SystemParameters.ClientAreaAnimation`: when Windows animations are off, skip bursts, bumps, scene ticking and text type-on; keep sounds and state changes.
- **Do** keep the panel, dot and toasts cheap: they are CPU-rendered layered windows (`RenderMode.SoftwareOnly`). No Effects there (use `TextShade`), and avoid overdraw (PixelFrame draws rings, not stacked rectangles).
- **Do** keep `Hard` DropShadowEffects to big lettering on the GPU dashboard, and `BitmapCache` any overlay sitting on the 8 fps sky.
- **Do** draw new art as a `Sprites` character map, shown with nearest-neighbour scaling at a whole multiple.
- **Do** put every app option on the Settings page, in its group, as a Segment or Switch with one short help line. Never a loose control on another page.

### Don't:
- **Don't** use radius, gradients, blur, glows, soft shadows or smooth opacity fades on the dashboard (stepped fades of 3-9 frames are fine); the stepped corner and hard shadow are the whole vocabulary.
- **Don't** ease motion (no cubic, exponential or spring curves) on new dashboard work.
- **Don't** use a meaning colour for decoration, or white text on gold.
- **Don't** add icon-font glyphs or vector line icons; use sprites.
- **Don't** set sentences in Jersey 10 or buttons and titles in DotGothic16.

### Known gaps (open, not rules)
- Level-up and trophy cards beside the dot (when the dashboard is hidden) are built but not covered by the self-test.
