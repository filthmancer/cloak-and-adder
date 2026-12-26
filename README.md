# Cloak and Adder

A whitebox stealth game: you are a snake sneaking through a secret facility. Guards can only
see your **head**, never your tail, which is drawn see-through. Reach the exit of each level before the guards wear your tail down.

- Move one grid cell at a time: **swipe** on a phone, **arrow keys / WASD** on desktop. Hold the
  key, or keep your finger down after the swipe, to keep moving.
- You cannot move backwards or cross your own tail, so dead ends are fatal.
- Guards walk fixed patrol routes. Red cells are what they can see right now, in two shades: the
  dark red inner range, 2 cells ahead (`GameConfig.GuardAlertSight`), and the light red outer range,
  2 cells beyond that (`GameConfig.GuardSussSight`).
- A guard only knows the last cell it saw your head in. That cell is marked, and the guard goes there.
  If it sees your head again, the mark moves. On the step your head leaves a
  chasing guard's sight it sees where you went: it turns and makes for that cell. A sussing guard does not.
- A guard that sees your head in its **outer** range susses (a yellow **?** over it and on the mark). It keeps
  facing the way it was on the step it spots you and turns to look on its next step; it stands for 1 step
  (`GameConfig.SussPauseSteps`), then walks to the mark.
- A guard that sees your head in its **inner** range, or that walks into your head, is **alerted**: a red
  **!** over it and on the mark, and it runs there at once, from its next step. A chasing guard can look
  diagonally too, and turns to keep your head in view. It keeps its facing while your head stays within its
  cone's angle, rather than snapping between two facings as it walks. A guard never chases faster than you
  move. Walking into your head does no harm by itself.
- A chasing guard attacks in two parts. Once your head has been beside it (orthogonally) for 2 steps in a
  row (`GameConfig.AttackSteps`, "Turns before attack" in the settings), it marks the cell you are in with a red
  crosshair and stands still. On its next step it strikes that cell: you lose a tail segment only if your
  head is still there. A chasing **tank** does the same from any distance, as long as your head is in its
  sight. After a strike that lands the guard stands for 3 steps, so you can get away; after a miss it starts
  counting again. Losing reach, or stunning the guard, starts the count over.
  A guard only chases inside its own room.
- A guard that gets to the mark and cannot see you (or has no way there, or is held up by other guards for
  3 steps) stands looking for 1 step (`GameConfig.LookSteps`), a **?** over it. It is no longer alerted then,
  so this is the time to get it from the side or behind. After that it walks back to the closest point of its
  patrol route and carries on from there.
- Guards block your way: the snake cannot eat them without **Gorge** (see the powerup shop), which eats
  one guard in each room. A sussing guard can be bitten from any side, even head-on, and one that is
  patrolling, standing looking or walking back from its side or back. A chasing guard cannot be eaten: it
  blocks your way, and bumping into it does not use up the room's one meal. Tanks cannot be bitten.
- Guards walk straight over your tail.
- With Gorge, move your head into a guard from its side or back to eat it. It leaves a splatter, and its body
  fills the segment it is in (bigger, with a border) and stays on that cell while your tail slides over it, until it reaches the
  end of your tail (or the full segments there) and fills that segment: your food level. Once every
  tail segment is full, they all empty and you grow one segment: a 3-segment tail takes 3 meals to
  grow, a 6-segment tail 6. Segments lost from the end take their food with them. Your food level,
  meals still on their way down included, carries over to the next level with your tail. Head-on
  (or into a tank or a chasing guard, or once Gorge is used up in the room) the guard blocks your way. **Rations** left on the floor are food too: move your
  head onto one and it fills a segment the same way.
- **Ghost bonus:** clear a level with no guard alerted and none eaten and your tail starts the next
  level a segment longer.
- Some doors on the way to the exit are locked and drawn in a colour. Picking up the keycard of
  that colour opens them. A keycard is always reachable before its door.
- Fire grates switch on and off on a fixed rhythm. Moving your head onto a grate burns off the last
  tail segment if the grate is lit at the moment that move ends; a grate that glows faintly is
  going to be lit when your next move ends. Nothing else burns: not leaving a grate, not your
  tail crossing one, not a grate lighting while you rest on it. Your tail is your health: lose the last
  segment and the run is over. Some grates are always lit or never lit, until a button swaps them.
- Conveyor belts carry whatever stands on them (your head, a guard or a crate) one cell each step, after
  the snake has moved and the guards have stepped. A button starts a stopped one or stops a running one.
- Only the room you are in is awake. Guards and fire grates in other rooms hold still, and those
  guards see nothing, until you enter. Leaving a room sends its living guards back to where they
  started, patrolling and unhurt.
- Everything runs on one clock, counted in **steps**, the game's one unit of time: one step is one
  snake move, a cell, every 180 ms ("Step, ms" in the settings, in 10 ms steps). Every speed and duration
  is a whole number of steps, never less than one. Guards walk a cell a step (`GameConfig.GuardSpeed`)
  and tanks a cell every 2 steps (`GameConfig.TankSpeed`), counting as being in the cell they walk into
  from halfway through. Every step the snake moves, then the guards and grates take their step, and only
  then is anything judged, so moving into a cell a guard is looking at on the step it turns or walks away
  is safe, and reaching the exit gets you out even if a guard turns to face it that step.
  On screen the snake moves first and the rest of the step follows a moment later ("World delay, ms"
  under Display in the settings, `GameConfig.WorldDelayMs`, default 100, never more than half a step).
- **Environment speed factor** (under Display in the settings, default 1): the world (guards, tanks, grates and
  every guard timer) takes one step every this many snake moves. At 1 it keeps pace with the snake; at 2
  the snake moves twice for every step of everything else, so raising it makes the snake faster than the
  rest of the level, for example for a speed boost.
- One input sets the snake going and it keeps going until it runs head-first into something,
  where it waits for you to turn. A turn you give mid-move happens when that move ends, and the
  head turns when the snake does. A turn into a wall you are sliding along is ignored.
- **Motion time** (under Display in the settings, 0 to 1 in steps of 0.1, default 1): how long the snake and
  guards take to glide into the cell they count as being in, as a share of the time that move takes (step
  length times the steps it needs). At 1 the snake glides for its whole move; at 0 everything snaps.
  Only the drawing changes. Saved on the device.
- **Coil** (the hourglass button, or Space): a turn without moving that pulls the segment behind your head
  into it. The rest of the tail slides up, and coiled segments come back out as you move, the last one in
  first. A coil counts as 1 move against par ("Coil cost, moves" in the settings) and disables the segment's powerup for as long as it is coiled.
  Its food is kept. With the whole tail coiled you may turn right round.
- Dying ends the run: the score shows and there is no retrying the level. A snake coiled right up with
  no move passes turns (tap the hourglass) until something lets it out; if nothing ever could, the run ends.
  While trying a room from the editor, the restart button (or R) puts it back for one tail segment.
- **Held step time change** (under Speed in the settings): while a movement input is held, each step shortens the step
  time by "Decrease amount" (default 10 ms; 0 turns this off), once every "Decrease step interval" steps
  (default 2), no shorter than "Step time threshold" (default 80 ms). Letting go puts it back to normal.
- **Update** (under Display in the settings): Step (default; one cell per input, or one after another while held, and
  the guards and grates only move while the snake does) or Real-time (one input sets the snake going
  and the world keeps running). In Step, an input steps the game at once instead of waiting for the
  clock, and the clock restarts from that moment, so held input carries on at the step rate. Settings are in a window with tabs (the **⋯** button); the game waits while it is open, and they, like the step length and
  motion time, are saved on the device.
- **Runs:** the page opens on a title screen (the **i** button works there too). **Start** there
  begins a run of 4 levels with the starting snake and no points. Rooms used in earlier levels of
  the run are left out of later ones wherever another room fits.
- **Levels:** there is no level to pick: **Start** begins level 1, and leaving the shop begins the next. Level N has
  3 + N rooms.
- **Moves:** par is 35 moves plus 35 a room, and each coil counts as 1 move by default. Gold (100 points) allows par. Silver (50 points) allows
  30% more than gold, and bronze (20 points) 30% more than silver, both rounded down. Slower earns no medal, which scores
  nothing and never takes points away.
- **Objectives and points:** every level has all the objectives it allows, each an icon at the top that fills in once
  met: **collect all the intel** (levels with intel, with a count beside its icon), **retrieve the briefcase** (levels
  with a reward spot for one: walk your head over it and carry it on a tail segment that has no powerup, one holding
  food will do; with none free you cannot pick it up, tapping it drops it where that segment is, and losing the
  segment destroys it) and **no trace** (levels with guards: no guard ever alerted, sussing is fine, and none killed,
  by bite or by Auto Sentry; filled until broken). At the exit the briefcase scores 50 points and no trace 100. Each piece of intel
  collected is 20 points, and the level-clear panel shows what was earned. Points are what the shop takes.
  Clearing the last level ends the run with its score: the points you have left (powerups on your
  tail add nothing). Guards eaten
  and tail length no longer score. **Continue** (or Enter) goes back to the title screen. Loading a new
  room pool also starts a new run.
- The header is two lines, as tall as its buttons: the facility's name (one per run), the level of the run; under
  them the objective icons, your current medal and moves made, and your keycards. The intel and move counts
  slide open to show their total (for example 37 / 175) when tapped, until tapped again, a tap elsewhere or a move. At
  the top right are the **i** button, which shows and hides how to play, the room editor and the menu. At the bottom right, the hourglass button coils
  (Space too), and the backpack button shows your tail and what it carries until you press **Close**. To their
  left is a button for each powerup you carry: it does what tapping that powerup's segment does.
- Your tail carries over from one level to the next. Retrying a level starts it with the tail you
  entered it with.
- **Powerup shop:** after clearing a level (but the last of a run) the shop opens before the next one. It shows your snake coiled
  in a grid five wide (head top left, left to right, then back) and the powerups for sale. Each powerup
  takes up one tail segment and shows on it, in the shop and in the level. **Tail in guard sight** (under Display in the settings) changes how segments in a guard's view are drawn: None (default), Tint (red), Overlay (under the red of the guard's sight) or Fade (faint, as solid as **Fade opacity** says, default 16%). Tap a powerup and press **Buy** to put it on
  the first empty tail segment, counting from the head, or **drag** it from the list onto the empty segment you want. You can carry one of each (Body Armour
  excepted). Drag one between segments to move it (onto a filled segment swaps them). Tap one on your
  tail to **upgrade** it, or to sell it for half of what you paid for it and its upgrades, rounded down
  (dragging it back onto the list sells it too). Upgrades are bought in order and show as dots on the
  segment. Powerups carry over with your tail, and a segment lost takes its powerup and upgrades with it.
  The powerups (`Powerups.cs`), with their prices in points, then each upgrade's:
  - **Screening Scales** (225): your tail blocks guards' distant (outer) sight. Upgrade (225): their close sight too.
  - **Low Profile** (450): guards see one cell less (the outer range goes first). Upgrade (450): one more.
  - **Heat-Proof Scales** (125): shields one fire grate burn in each room. Upgrades (125 each): two per room;
    a grate that burns the shield goes out; three per room.
  - **Venom Scales** (150): a guard (not a tank) that steps onto your tail from off it is stunned for 3
    world steps (`GameConfig.StunSteps`): it neither moves, turns, sees nor attacks. One walking along
    your tail is not stunned again. Upgrades (150 each): 2 steps longer; tanks too.
  - **Body Armour** (150): takes a guard's hit in place of a tail segment, then breaks (the copy nearest
    the end of your tail goes first). You can carry several.
  - **Sledgehammer** (150): move into a destructible (cracked) wall to smash it. Set **Destructible** on a
    wall in the room editor. Upgrades (250 each): also smashes one plain wall inside a room each level;
    then a second.
  - **Trajectory Analysis** (250): marks where each guard will be after your next move. Upgrades (250 each):
    one move further; what guards will see after your next move.
  - **Auto Sentry** (250): shoots the first guard (not a tank) that starts chasing you, once per level.
    Upgrades (250 each): a second shot; a shot guard does not count as an alert; a third shot.
  - **Gorge** (300): eat one guard in each room, which is a meal. Upgrade (300): guards that see you eat one
    are stunned for 3 steps.
  - **Cold Blood** (200): after you coil, guards cannot see you while its segment is still out. Upgrade
    (200): for 1 move after coiling too, unless the coil took its segment in.
  - **Ouroboros** (200, active, tap its segment or **Q**): swap ends, the tip of your tail becoming your
    head, once per level. Powerups stay on their segment numbers, counted from the new head. Upgrades
    (200 each): a second and third use.
  - **Rattle** (150, active, tap its segment or **E**): every awake guard in the room that has not spotted
    you stops and looks at the cell that segment is on for 3 turns (`GameConfig.RattleSteps`), then carries
    on. Alerted guards keep watching where they saw you. Once per room. Upgrades (150 each): twice per
    room; the same cell rattles again 5 turns after it wears off.
  - **Pickpocket** (300): when you move and its segment ends up beside (not diagonal to) a guard that
    is not chasing or searching for you, it lifts the guard's ration, a meal that starts on that segment.
    Once per guard; tanks carry none. Upgrade (300): the guard is stunned for 3 steps too.
  Tap a passive powerup's segment in a level to switch it off or back on: switched off it does nothing. It
  takes no step, and the switch stays with the powerup from level to level.
- Levels are generated from a pool of rooms 11 wide and 17 tall, mirrored to fit and joined by doors. Neighbouring
  rooms share one wall.

## Run it

Requires the [.NET 8 SDK](https://dotnet.microsoft.com/download).

```
dotnet run --project src/CloakAndAdder.Web
```

Open the printed URL. To play on a phone on the same network, add `--urls http://0.0.0.0:5080`
and browse to your computer's address. Pushing to `main` also deploys to GitHub Pages once Pages
is set to "GitHub Actions" in the repository settings.

## Layout

| Path | What it is |
| --- | --- |
| `src/CloakAndAdder.Core` | All game rules, with no UI code: rooms, level generation, snake, guards, vision. |
| `src/CloakAndAdder.Web` | Blazor WebAssembly front end. Draws the game as SVG and handles input. |
| `src/CloakAndAdder.Web/wwwroot/rooms.json` | The room pool levels are built from. |
| `src/CloakAndAdder.Web/wwwroot/editor/index.html` | The room editor: opened from the game's pencil button (closing it carries on with the level being played; the edited pool is used from the next level or a restart), and also the source of the standalone editor page. |
| `tools/CloakAndAdder.PoolTool` | Merges rooms into `rooms.json` and checks the pool (used by the "Update room pool" workflow). |

Tunables (snake length, vision range, guard alert timings and damage, turn-based or
real-time guards) are in `GameConfig` in `src/CloakAndAdder.Core/Game.cs`. Every one of them can also
be changed while playing in the settings window (the **⋯** button); changes
apply at once and are saved on the device. Tests: `dotnet test`. Colours are CSS variables at the top of `wwwroot/css/app.css`.

## Live room pool

The deployed game loads `src/CloakAndAdder.Web/wwwroot/rooms.json` from the `main` branch on
GitHub each time it starts, and falls back to the copy built into the site if that fails. A change
to that file is live within about five minutes (GitHub caches raw files), with no rebuild. A local
run always uses the local file.

### Push to live from the editor

The editor in the game (and its page on GitHub Pages) has a **Push to live** button. It sends the
rooms saved in the pool it shows since they were last pushed (marked **changed** in the list) to
the **Update room pool** workflow (`.github/workflows/pool.yml`). The workflow replaces each room
with the same id in `rooms.json`, or adds it, checks the pool (every room parses, some room has a
start and some room an exit, every room passes the room check below, and 3000 generated levels can
all be won), then commits to `main`. If
a check fails nothing is committed, and the editor says which step failed with a link to the run.
Rooms deleted or renamed in the editor are not removed from the live pool: edit `rooms.json` for that.

The room check (`RoomSolver.cs` in the pool tool) refuses a room with a dead end: a floor cell with
only one way in, not counting doorways. It also plays each room on its own with the game's rules for
buttons, button doors and crates. From every door slot and start tile, a snake of the starting length
must be able to reach every door on the other sides and every reward spot that can hold a keycard, and
still leave afterwards. Other areas may be cut off, and whatever lies behind a shut button door is not
asked for (a door with no button counts as wall), so the check does not show such a door can be opened. Each exit tile is also tried as the level's exit,
which must stay reachable. Guards and fire grates are left out, so it does not show that they can be
passed, or that the "no trace" objective can be done.

It needs a GitHub token, entered once with the **GitHub token** button and kept in that browser:
a fine-grained personal access token (GitHub > Settings > Developer settings > Fine-grained
tokens) with access to only this repository and **Actions: Read and write**. The workflow commits
with its own token, so yours needs nothing else. Large pushes go in batches, one run after another,
because a workflow input holds at most 65,535 characters.

The editor artifact in Claude keeps its own Push to live, which asks Claude to copy its whole pool.

To run the same steps by hand:

```sh
dotnet run --project tools/CloakAndAdder.PoolTool -- merge src/CloakAndAdder.Web/wwwroot/rooms.json my-rooms.json
dotnet run --project tools/CloakAndAdder.PoolTool -- check src/CloakAndAdder.Web/wwwroot/rooms.json
gh workflow run pool.yml -f rooms="$(cat my-rooms.json)"   # or let the workflow do both
```

## Rooms

A room is 17 rows of 11 characters. The outer ring is wall, and any cell of it except the corners
can be a door slot.

| Tile | Meaning |
| --- | --- |
| `#` | Wall |
| `.` | Floor |
| `S` | Possible snake spawn |
| `X` | Possible level exit; a wall in a level where it is not the exit |

```json
{
  "id": "server-racks", "v": 6, "doors": "NS",
  "tiles": ["###########", "#.........#", "..."],
  "grates": [{ "at": [5, 3], "on": 2, "off": 2, "delay": 0 }],
  "guards": [{ "path": [[1, 5, 8, 5, 5], [5, 5, 8, 5, 9, 5, 1], [9, 5, 20, 5, 5]], "loop": false }]
}
```

- Times in rooms are in **steps**, one snake move each. Speeds are global settings in `GameConfig`, also in
  steps: a guard walks a cell in 1 (`GuardSpeed`) and a tank in 2 (`TankSpeed`).
- `v`: format version, 7. Older rooms are converted when read by the game and the editor: format 6
  counted steps of half a move (times are halved and rounded up; a grate's `off` is what is left of its
  halved cycle, so the cycle keeps its length), formats 3
  to 5 stored times in ticks, four to a half-move step (times are divided by 8 and rounded); format 4
  had no back looks (they copy the look); before format 4 a guard had one `facing` and `sight` and
  looked the way it walked, so each node gets a look target `sight` cells along its first step
  towards the next node (the last node: towards the first if it loops, or back), and a back look
  along its first step towards the node before; a standing guard keeps its `facing`. Targets are kept
  inside the room; format 2 counted ticks four to a move
  (times are divided by 4), and rooms without `v` are 11 rows tall with times in moves (three
  floor rows added at the top and bottom).
- Any room can have any number of `S` and `X` tiles. A level's main path starts in a room with an `S` and ends in a room with an `X`; one `S` in the first room becomes the spawn and one `X` in the last room the exit. Every other `S` in the level is plain floor and every other `X` a wall. The start and exit rooms are chosen first, each room that can be one equally likely however many sides it has doors on, and the level's path is laid out so it reaches them through a side they have a door on; then they are placed before their neighbours, which are fitted to their doors. Every other slot also picks each fitting room equally often, whichever of its placements fit. (Older files may still have a `type` field; it is ignored.)
- `doors`: the sides (`N`, `E`, `S`, `W`) the room may connect on, each with one door slot in the
  middle of the side.
- `doorCells`: optional, replaces `doors`. Door slots per side as positions along the edge (1 to 9,
  x for north and south, y for east and west), for example `{ "N": [2, 5], "E": [5] }`. The
  generator rotates rooms to fit. Where two rooms meet it opens every slot they both have in the
  same place, and walls up the rest of the edge. A doorway locked by a keycard keeps only one or two of them.
- `guards[].path`: path nodes as `[x, y, wait, lookX, lookY, backX, backY]`: the guard stands at the
  node for `wait` steps looking at the cell `lookX, lookY`, then walks on to the next node with that
  look. It turns to a node's look on the step after it walks onto the node. A guard starts on its first
  node, facing that node's look. Nodes can share a
  cell: going from one to the next on the same cell is a turn on the spot with no walk, so four
  looping nodes on one cell, each looking another way, make a guard that stands and turns every
  `wait` steps. Rooms that gave a standing guard `spin` (`1` clockwise, `-1` anticlockwise) get
  such a path when read, turning every 2 steps as before. Left out, the wait is 2
  steps (or the guard's `speed`, in rooms from before speeds were global). The guard walks the shortest route
  between nodes and loops from the last node back to the first. Only a guard with no walkable way back
  retraces its steps, looking at `backX, backY` instead from the nodes between the two ends on its way
  back (left out, it uses the look). The old `loop` setting is ignored.
- Looking: only the look target's direction from the guard counts, in any of eight directions or
  in between, not how far away it is. Every guard sees a cone that way, out to
  `GameConfig.GuardAlertSight` + `GameConfig.GuardSussSight` cells (2 + 2: the inner range alerts,
  the outer one only susses), as wide on each side as half the distance ahead, up to 3 cells across;
  walls and locked doors block it. With **3-wide box sight** on (under Guards in the settings, off by default) the
  shape is a box instead, 3 cells across from the first row on, to the same distance. A single node is a guard that stands looking one way. Biting a
  guard is safe unless the snake comes at it from in front, where it is looking.
- `guards[].tank`: `true` for a tank, drawn as a guard with a grey rim. It walks at the tank speed
  and cannot be eaten: it blocks the snake from any side. Otherwise it is a guard.
- `guards[].speed`: no longer used; speeds are global.
- `type`: `"start"` makes a start-only room ("Start room only" under the room id in the editor). It is
  only ever the first room of a level, never placed mid-level, and needs an `S` tile. Any other room with
  an `S` tile can be the first room or sit anywhere else, where its `S` is hidden.
- `rewards[]`: reward spots on floor cells, `{"at":[x,y],"item":"intel"|"keycard"|"random"}` (the Reward tool;
  its **Holds** setting). When a level is built each spot gets its item, or for `random` intel or a
  keycard, or nothing once the level has all of that item it can hold (see below). The head picks intel
  up by moving onto it; each is worth 20 points, which the header adds to your points. Rooms from before rewards had
  `intel[]`, which load as intel rewards, and `k` tiles, which load as keycard rewards.
- `grates[]`: fire grates on floor cells. Each is lit for `on` steps, then off for `off` steps,
  starting on step `delay` (defaults: on 1, off 4, delay 0). Guards ignore them. Tail segments lost per burn is
  `GameConfig.GrateDamage` (1). `"mode"` is `"cycle"` (the default, as described), `"on"` (always lit) or `"off"`
  (never lit); buttons put out an `on` or cycling grate and light an `off` one.
- `conveyors[]`: conveyor belts on floor cells, `{"at":[x,y],"dir":"N"|"E"|"S"|"W"}`, running unless `"on":false`.
  Each world step, after the guards, a running belt of the snake's room carries the head, a guard or a crate on it
  one cell, if that cell is clear (the head is never carried back into its neck, a crate or guard never into a
  doorway). A guard carried off its patrol walks back.
- **Buttons and what they work:** doors, grates and conveyors are all triggered the same way, while every button
  linked is pressed, and each takes `"hold":true` ("Remain activated" in the editor) to stay triggered for good.
- `gates[]`: doors worked by buttons, on floor cells: `{"at":[x,y]}` starts shut, `"open":true` starts
  open. While every button linked to it is pressed, a door is triggered and the other way; with
  `"hold":true` ("Remain activated" in the editor) it stays triggered once it is, and its
  buttons stay pressed with nothing on them. Shut, it blocks the snake,
  guards and sight like a wall; it never shuts on the snake or a guard, but waits until its cell is clear.
- `crates[]`: pushable crates, `{"at":[x,y]}` on floor cells. Moving the head into one pushes it a cell,
  if the cell beyond is open floor in the same room (never a doorway, the next room, the exit, a keycard,
  a guard or the snake); otherwise the way is blocked. A crate presses a button it sits on, holds a door
  open like the snake does, and blocks guards and their sight like a wall. Place them with the Crate tool.
- `buttons[]`: floor buttons, `{"at":[x,y],"links":[[x,y],...]}`, plus `"timer":n` (1 to 24) for one that stays
  pressed for n world steps after whatever is on it leaves (counted only while the snake is in its room). The snake presses one by lying on it
  (any segment). Each link is the cell of a door, grate or conveyor (links to other buttons, from older rooms, are
  dropped). In the editor, place them with the Button and Door tools, then
  drag from a button onto one to link it (again to unlink); dragging a button onto empty
  floor moves it.

Rewards are filled before any door is locked, going through the level's reward spots in random order:

- **Intel:** up to `IntelBase + level number × LevelIntelMultiplier` (defaults 3 and 1, under Level in the
  settings). If the spots give fewer, more intel go on random free floor cells, only in rooms with no reward
  spots of their own, until the level has that many.
- **Keycards:** up to rooms in the level ÷ 4 (rounded down), at most 3. A spot only gets a keycard if
  there is a door between rooms on the main route after it. Each keycard then locks one of those doorways,
  narrowed to one or two of its openings (the rest are walled up), in its colour, so the snake can always reach a keycard while its door is still shut. A keycard that
  finds no door to lock becomes intel if the level still has room for one, or else nothing.

- **Rations:** every reward spot left over, once intel, keycards and the briefcase have theirs, holds one.

So rooms with reward spots are what make locked doors possible.

### Adding rooms

Use the room editor to draw rooms and save them to its pool. Then either:

- **Try it now:** copy the pool from the editor and paste it into the game's **Rooms** panel. It
  is remembered on that device only.
- **Ship it:** press **Push to live** in the editor (see above), or replace
  `src/CloakAndAdder.Web/wwwroot/rooms.json` with the editor's export.
