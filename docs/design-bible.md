# Design bible: input and UI/UX for grid-based web games

Principles worked out while building Cloak and Adder, a turn-paced stealth snake game in the browser,
written so that another grid-based web project can follow them without knowing that game.

**How to read it.** "Rules" are what a new project should do. The numbers are the values in use now, and
are starting points to tune, not laws. "Tried and dropped" records what was replaced, so it is not tried
again by accident. "Source" notes name where the idea lives in this repository.

**Keeping it current.** Any change here to input, layout, feedback, motion, menus or wording updates this
file in the same commit. A new decision replaces the old rule, and the old one moves to
[Tried and dropped](#11-tried-and-dropped).

Last checked against the code: 2026-12-27.

## Contents

1. [Core principles](#1-core-principles)
2. [Time and the grid](#2-time-and-the-grid)
3. [Input](#3-input)
4. [Screen layout](#4-screen-layout)
5. [Heads-up display](#5-heads-up-display)
6. [Telling the player what will happen](#6-telling-the-player-what-will-happen)
7. [Motion](#7-motion)
8. [Visual language](#8-visual-language)
9. [Menus, shops and end screens](#9-menus-shops-and-end-screens)
10. [Settings and authoring tools](#10-settings-and-authoring-tools)
11. [Tried and dropped](#11-tried-and-dropped)
12. [Open questions and known gaps](#12-open-questions-and-known-gaps)
13. [Checklist for a new project](#13-checklist-for-a-new-project)

## 1. Core principles

1. **Phone first, keyboard equal.** Every action works with one thumb and with keys.
2. **One input, one result.** A gesture never moves further or does more than the player can predict.
3. **The board comes first.** Chrome is small, sits at the edges and hides what is not needed right now.
4. **Warn before you punish.** Anything that will hurt is shown at least one step ahead.
5. **Readable beats detailed.** When two layers compete (the player's body and a danger zone), fade the
   less important one.
6. **Make it tunable while playing.** Feel is decided by trying values on the real device, so timings and
   effects are settings, not constants.
7. **Words are few.** Prefer an icon, a shape or a state on the board. Help is at most five short messages.

## 2. Time and the grid

- **One clock, one unit.** Everything is counted in *steps*: one step is one cell of player movement. Every
  speed, wait and duration is a whole number of steps, never less than one.
- **The world waits for the player.** By default nothing moves while the player stands still. A real-time
  mode is an option in settings, not the default.
- **Order within a step:** the player's logic runs first, then everything else, in the same frame. Only then
  is anything judged. So moving into a spot that a threat is leaving on that step is safe.
- **Draw the same order.** The player's move is drawn at once and the world follows after a short delay
  (100 ms, never more than half a step). This reads as cause, then effect. The delay is visual only.
- **Carried is two moves.** When the world carries the player along (a conveyor), show the player's own move
  onto it and then the ride, each with half the step. One glide straight to the end looks like a
  diagonal cheat. Only the carried player's step is split: when the world carries other things, the
  player keeps the whole step, or their glide turns into a snap.
- **One scale for cells.** A cell is the same size on screen in the game and in the level editor.
- **Cell occupancy is explicit.** A cell holds at most one flat "ground" thing (button, grate) and one
  "standing" thing with height (actor, crate, wall). Purely decorative or trailing parts count as neither.

## 3. Input

### 3.1 Actions and bindings

| Action | Touch | Keyboard |
| --- | --- | --- |
| Move | Swipe; keep the finger down to keep moving | Arrows or WASD; hold to keep moving |
| Skip or wait | Dedicated button | Space |
| Use an ability | Its button, or tap it on the character | A letter per ability (Q, E) |
| Confirm, continue | Button | Enter |
| Close an overlay | Close button | Enter or Escape |

### 3.2 Swipes

- **Act during the drag, not on release.** A move fires as soon as the finger has travelled **24 px**.
- **The finger is a floating joystick.** While it stays down the player keeps moving. The origin follows the
  finger, so the next turn is measured from where it is now, not from where the swipe began.
- **Demand a clear axis.** The longer axis must be at least **1.5 times** the shorter (about 34 degrees of
  slack). Otherwise the drag is ignored.
- **Turns mid-drag need more travel** (**28 px**) than the first move, so a drifting thumb is not a turn.
- **One swipe never moves two cells** unless the finger stays down long enough for the next step.

### 3.3 Timing and buffering

- **Respond at once.** If the last move has finished, an input steps the game immediately and restarts the
  clock from that moment. If a move is still under way, the input waits for it to end. Moves then always run
  cell centre to cell centre, and two quick turns never cut a corner.
- **Buffer two turns**, applied one per move.
- **A held direction stays armed.** It is retried at the end of every move, so a held turn takes the next
  opening.
- **Impossible input is ignored, not punished.** Reversing does nothing. Pushing into a wall while sliding
  along it does nothing.
- **Hold to speed up.** While held, the step shortens by **10 ms every 2 steps**, down to **80 ms** from a
  base of **180 ms**. Releasing restores it. The world speeds up with the player.
- **Costly actions need a fresh press.** A held direction or auto-run never performs an irreversible or
  consuming action (here, eating an enemy).
- **Ignore OS key repeat** and do your own holding. Release the held input when the window loses focus.

### 3.4 Taps

- A tap is down and up within 24 px with no swipe.
- **Be generous.** A tap counts for an object within **0.9 cells** of its centre, because cells are small on
  a phone. Where the player character itself is nearer, the tap does nothing.
- **Counters and disclosures open on touch up**, never on touch down, and a second tap closes them.
- **Frequent actions on the board also have a button**, so tapping a small object is a shortcut and not the
  only way.
- **A refused action says why** in a short note ("No empty slot to carry it."), shown for 2.5 s.

### 3.5 Make the browser behave like an app

- `touch-action: none` on the game surface, `auto` on scrolling panels and embedded tools.
- No text selection, long-press callout, context menu or tap highlight, except in text fields. Safari also
  needs `selectstart`, `contextmenu` and a non-passive `touchstart` cancelled.
- Viewport: no user zoom, `viewport-fit=cover`, size with `100dvh`, and pad every edge control by
  `env(safe-area-inset-*)`.
- `overscroll-behavior: none` so a swipe never bounces or refreshes the page.
- Give focus back to the game after a button press, so keys keep working and Space does not re-press it.
- UI controls stop their pointer events from reaching the board.

## 4. Screen layout

```
┌───────────────────────────────┐
│ Title · level        [i][✎][⋯]│  header: two lines, no taller than its buttons
│ objectives · score · keys     │
│                               │
│            BOARD              │  the current room, centred, as large as fits
│                               │
│   transient note              │
│                    [▫][▫][B][⏳] │  actions, bottom right
└───────────────────────────────┘
```

- **Size the cell from the window**: `min((width - 16px) / columns, (height - 104px) / rows)`. The 104 px
  reserves the header and the bottom bar.
- **The world continues to the screen edges** beyond the current area, hidden under an almost opaque fog.
  The camera slides between areas (0.3 s, ease-out) and snaps, without a slide, when a level starts.
- **Meta controls go top right** (help, tools, menu), joined in one divided plate.
- **Play actions go bottom right**, under the thumb. The most used is in the corner; more are added leftward
  and wrap upward.
- **A control never changes place between screens** without a reason. The help button is also on the title
  screen.
- Check at **320 to 375 px** wide. Below 360 px, shrink type and gaps before dropping information.

## 5. Heads-up display

- **Two text lines at most.** Line one: where you are (a name for the run, then "1/4"). Line two:
  objectives, then score, then keys.
- **Cut anything the player does not act on** during play. Internal names, pool names and currency totals
  were all removed from the header; currency shows where it is spent.
- **Show the current value only.** Tapping a counter slides out "current / limit" (0.2 s). It closes on a
  second tap, a tap elsewhere, or any move.
- **Objectives are icons with three states:** open (outline), done (filled, green), failed (red). A rule
  that can only be broken starts filled and empties.
- **Show the tier you are on now** (a medal) beside the count, so the limit that matters is the next one.
- **Keys and other inventory** are small pips in the colour of what they open, hollow until held.
- **Button states:** ready (bright border), passive on, off or used up (grey), upgrade level as dots. The
  same icon, colour and dots appear on the button, on the character and in the shop.
- Every icon-only control has an `aria-label`, and a `title` where it helps.

## 6. Telling the player what will happen

- **Show the danger itself.** Threat vision is drawn on the cells, in two strengths: faint where you will be
  noticed, strong where you will be caught.
  Overlapping threats never add up: a cell is tinted once, with the strongest of them, so shade always
  means the same thing. The level editor draws it the same way as the game.
- **Signpost attacks one step early.** After 2 adjacent turns the enemy marks the target cell with a pulsing
  crosshair and stands still; next step it strikes that cell only. A ranged attack also draws its aim line.
- **Signpost turns one step early** with a small chevron on the side the enemy will face.
- **Show what an enemy believes.** Draw the cell it last saw you in: a dotted outline with "?" when curious,
  "!" when chasing. The same symbol sits over its head.
- **Enemies know only what they saw.** Chase logic that uses information the player cannot see reads as
  cheating. Go to the mark, look around, go home.
- **Warn about hazards on a rhythm** with an in-between state (a grate glows the move before it is lit).
- **Write the number on anything timed.** A timed button shows its steps, and counts them down once left.
- **What enemies cannot see looks see-through.** Stealth is a pale, translucent body with a dotted outline
  in the normal colour.
- **State is shape and size, not only colour.** A segment holding something is bigger and bordered.
- **A change over a delay is visible as a change:** a turning vision cone sweeps across its cells, a lost
  part bursts, a gained one rings.

## 7. Motion

| Thing | Value |
| --- | --- |
| Step | 180 ms |
| Glide between cells | whole step (100%), ease-out, never past the end of the move |
| World delay after the player | 100 ms, capped at half a step |
| Delay between chained body parts | 15 ms, the last starting within half a step |
| Camera slide | 300 ms ease-out |
| Disclosure slide | 200 ms ease-out |
| Spawn, hit, strike effects | 200 to 350 ms |

- **Glide, stretch, squash.** A mover stretches along its direction and squashes as it lands. A chain moves
  head first, each part a moment later.
- **Everything that changes cell glides**, pushed and carried objects too. A pushed object moves with the
  player; one the world moves follows with the world.
- **Motion blur is a short trailing smear** along the travel axis, gone by the time the mover arrives.
- **Animation never delays logic or input**, and never moves what counts for hit tests.
- **Jump, do not glide,** on level start, restart or teleport.
- **One "motion" setting can turn it all off.** Honour `prefers-reduced-motion`.
- Animate `transform` and `opacity`.

## 8. Visual language

- **Flat "whitebox" fills**, with every colour in one place (CSS variables) so art can replace them later.
- **Dark ground, one hue per meaning:**

| Meaning | Colour |
| --- | --- |
| Player, player actions and the button that carries on | green `#37d67a`, body `#1f9a55` |
| Threat | red `#e5484d` (vision at 16% and 42%) |
| Attention, keys, awards | yellow `#f5c542` |
| Goal (the exit) | blue `#3b82f6` |
| Switches and what they work | teal `#2dd4bf` |
| Background, floor, wall | `#0d1014`, `#232a31`, `#6f7b87` |

- **Things that are linked show it**: a dashed line from a button to its door, brighter while active.
- **Type:** one narrow signage face everywhere (Barlow Semi Condensed, 500 and 600) with tabular figures.
  Monospace only where code is pasted. Sentence case, no tracked capitals.
- **Depth is one cue: a darker side showing underneath.** Walls and shut doors show it over open floor;
  crates, belts and buttons sit on their own side. A pressed button sinks almost flush. Fire grates are
  flat, level with the floor. No gradients or drop shadows, and footprints stay inside the cell.
- **Overlays are plates:** one dark panel colour, one thin edge, large rounded corners.
- **Controls borrow the game's shapes.** The action bar is drawn as a length of the snake's body.
- **Names have a voice.** Generated names (two-word facility names) are original and fit the theme.

## 9. Menus, shops and end screens

- **Title screen:** the name, a picture of the game's one rule drawn with the board's own shapes, and one
  Start button at the bottom under the thumb. No choice the player cannot yet judge.
- **One main button per screen**, full width, in the player's colour.
- **Show limits side by side** with the one reached lit, not in a sentence.
- **Result screens share one design:** headline, award, total, then a list of "what, how many, points".
  A thing gets one line: a goal already counted on its own line is not listed again as done or missed.
- **Always give a button to continue.** Never rely on "tap anywhere".
- **Pace reveals by how often they are seen.** Between levels everything shows at once. The end of a run
  reveals one line every 2 s while the total counts up.
- **Failure is quick to leave:** one button starts again.
- **Shops:** selecting an item shows what it does and a **Buy** button that fills the first free slot.
  Dragging to a chosen slot also works (drag starts after 8 px). Unaffordable items are dimmed.
- **Show the next decision only.** Upgrade text appears once the item is owned.
- **Show inventory as it is on the character.** The shop and the in-level "backpack" are the same view, the
  backpack read-only, with one Close button.
- **No panel is taller than the screen.** What does not fit scrolls inside the panel, and its main button
  stays in view. The description gives up height before the things being chosen.
- **Settings are a window with tabs**, not a dropdown: a title and close button, the tabs all visible without
  scrolling, one height for every tab, a body that scrolls, and the window-wide actions fixed at the foot.
  Close with the button, Escape or a tap outside.
- **Page long shop lists** (4 rows of 2) instead of scrolling them. The page arrows sit beside the main
  button, and the shop opens on page one.
- **The page pauses** while any overlay is open.

## 10. Settings and authoring tools

### Settings

- Every feel value is editable **while playing**, applies at once, is saved on the device, and has one
  "Reset settings".
- **Group by what the player sees**, one tab each (Speed, Guards, Level, Motion, Display, Debug), with a
  heading where a tab holds more than one group. One big group beats four small overlapping ones.
- Numbers use a **minus and plus stepper** with the value in the middle. No free typing.
- **Ship comparisons as toggles** (two sight shapes, four ways to draw the body in danger), decide by
  playing, then remove the losers or keep them.
- Changing a default does not change devices that already saved values. Say so when you do it.
- Keep a debug shortcut to any screen that is slow to reach.

### Level editor

- **It uses the player's current settings and the game's rules**, so what you test is what plays.
- **It looks like the game:** same shapes on the board and in the tool palette, same face, plates and
  button colours. A visual change to the game lands in the editor in the same commit.
- It opens **on the room being played**, and can launch straight back into it.
- **Tap a tool to paint with it, or drag it onto a cell**, with a ghost under the finger and the target
  cell highlighted.
- **Settings float next to the selected thing**, small (at most 5 by 6 cells), never covering it: move to
  another corner if they would.
- **A tight header first** (name, copy, delete); details open on request.
- **Tapping the same cell cycles** through what is on it.
- **Delete removes only what is selected** (one path point, not the whole actor).
- **Dragging a selected handle wins** over selecting something beneath it.
- **Sensible defaults for new items** (a patrol point looks at the next one), with one button to reset them.
- **Holding a stepper repeats and accelerates** (400 ms, then 30% faster each time, to 40 ms).
- **Destructive actions take a second press** on the same button (delete a room, discard unsaved changes).
- **Messages float** and never push the grid.
- **One entity with a type setting** beats two near-identical tools.
- **Validate before publishing** (no dead ends, everything reachable).

## 11. Tried and dropped

Where no reason was recorded, the one given is the likely one.

| Was | Now | Why |
| --- | --- | --- |
| Tap your own character to wait | A wait button and Space | A board tap is small and ambiguous |
| Waiting free | A wait counts as a move (a setting) and switches off that segment's ability | Free waiting dodged every threat |
| No ability buttons, tap the body only | Buttons as well as body taps | Body taps alone were too fiddly |
| Looping dots counting an enemy's wait | A chevron one step before it turns | Show what will happen, not a timer |
| Enemies knowing where you went out of sight | Run to the last seen cell (plus one step of tracking) | Chases were hard to read |
| Instant damage on contact | Mark, then strike | Gives a turn to react |
| Red overlay, then a bulge, for a full segment | Bigger bordered square | Reads at a glance, keeps icons visible |
| Flat ability colours on the body, smaller empty parts | Icons, original size | Colour alone was not readable |
| Opaque body | See-through body | Signals "not seen", cuts clutter |
| Choice of 3 levels with stats | Straight into the next level | An extra screen between play |
| Counters always showing "n / max" | "n", max on tap | Less header |
| Depth on fire grates | Flat grates | A grate is part of the floor |
| Meta buttons stacked bottom left | Top right | They covered the board |
| 44 px action buttons | 38 px | The smaller size was preferred |
| Monospace numbers beside a system font | One signage face | The screens looked unrelated to the header |
| Blue main button | Green | One colour for what the player does next |
| "Tap or press Enter" text | A button | Clearer on touch |
| Restart and "you are stuck" overlays | Waiting always gets you out | Removed a whole failure state |
| Negative move score | Gold, silver, bronze, none | Reward play, do not fine it |
| Tap a selected cell to toggle its popup (editor) | Tap cycles; an arrow opens | Stacked items were unreachable |
| Four enemy settings sections | One | Hunting across sections |
| Settings in a dropdown of fold-out sections | A window with tabs | One long list was hard to move around |

## 12. Open questions and known gaps

- Much of the touch feel was checked in Chromium, not on an iPhone or in Safari. Test on real devices early.
- The 38 px action buttons and 36 by 34 px header buttons are under the usual 44 px touch target. This was
  chosen to save board space; revisit it for a project with more room.
- Whether a wait should forbid stepping straight back is undecided.
- The motion blur is not switched off by `prefers-reduced-motion` here. A new project should do that.

## 13. Checklist for a new project

- [ ] One step unit, one clock, player first then world.
- [ ] Swipe fires during the drag (24 px, 1.5:1 axis), holds to repeat, buffers two.
- [ ] Keys for everything, OS repeat ignored, release on blur.
- [ ] Browser gestures, selection and zoom disabled on the board; safe areas padded.
- [ ] Cell size computed from the window; header two lines; actions bottom right.
- [ ] Every threat shown one step before it lands.
- [ ] Feel values in an in-game settings menu with reset.
- [ ] Reduced motion honoured.
- [ ] Help in five messages or fewer, updated with the rules.
- [ ] Tried on a real phone.

## Source

`src/CloakAndAdder.Web/GameView.razor` (input, HUD, shop, settings, motion),
`src/CloakAndAdder.Web/wwwroot/css/app.css` (colours, layout),
`src/CloakAndAdder.Web/wwwroot/index.html` (browser behaviour),
`src/CloakAndAdder.Web/wwwroot/editor/index.html` (editor) and `GameConfig` in
`src/CloakAndAdder.Core/Game.cs` (defaults).
