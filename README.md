# Cloak and Adder

A whitebox stealth game: you are a snake sneaking through a secret facility. Guards can only
see your **head**, never your tail. Reach the exit of each level without being spotted.

- Move one grid cell at a time: **swipe** on a phone, **arrow keys / WASD** on desktop. Hold the
  key, or keep your finger down after the swipe, to keep moving every quarter second.
- You cannot move backwards or cross your own tail, so dead ends are fatal.
- Guards walk fixed patrol routes. Red cells are what they can see right now.
- A guard that walks into your tail is stunned for 5 moves and sees nothing meanwhile.
- Move your head into a guard from its side or back to eat it and grow a tail segment. Head-on,
  you are caught.
- Some doors on the way to the exit are locked and drawn in a colour. Picking up the keycard of
  that colour opens them. A keycard is always reachable before its door.
- Fire grates switch on and off on a fixed rhythm. You can cross one, but every lit grate under
  your head or tail after a move burns off a tail segment. Your tail is your health: lose the last
  segment and the run is over. A grate glows faintly the turn before it lights.
- Only the room you are in is awake. Guards and fire grates in other rooms hold still, and those
  guards see nothing, until you enter.
- By default everything runs on one clock: a tick every 130 ms (change it in 10 ms steps from the
  menu), and a **beat** every 4 ticks. Everything on the grid moves together, once a beat: the snake
  takes its step and the guards and grates take their 4 ticks in the same update, and only then is
  anything judged. So stepping into a cell a guard is looking at, on the beat that guard turns or
  walks away, is safe; stepping onto a grate on the beat it goes out is safe; reaching the exit
  gets you out even if a guard turns to face it that beat.
- Moves wait for the beat, but the snake's head turns the moment you swipe, to show which way
  its next step will go.
- **Quick input** in the menu (on by default): when the snake is stopped, it starts sliding toward
  its next cell the moment you swipe, timed to arrive on the beat. A swipe that comes within one
  tick after a beat still counts for that beat, so the snake steps at once. The snake stays on the
  guards' beat either way. Saved on the device.
- **Snake motion** in the menu: Snap (the snake jumps to its new cell at the start of the beat) or
  Smooth (it glides there over the whole beat). Only the drawing changes. Saved on the device.
  One input sets the snake going and it keeps going until it runs head-first into something,
  where it waits for you to turn. A turn into a wall you are sliding along is ignored.
- The restart button rolls a new layout for the current level. Retrying after being caught keeps
  the same layout.
- The menu has two toggles: **Movement** (Real-time, or Step: one cell per input, or per beat while
  held) and **Guards** (Real-time, or Turn-based: guards only move when you do). Inputs wait for
  the next beat, except in Step movement against turn-based guards, where they move at once.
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
| `src/CloakAndAdder.Web/wwwroot/editor/index.html` | The room editor: opened from the game's Editor button, and also the source of the standalone editor page. |

Tunables (snake length, vision range, stun length, turn-based or real-time guards) are in `GameConfig` in
`src/CloakAndAdder.Core/Game.cs`. Colours are CSS variables at the top of `wwwroot/css/app.css`.

## Live room pool

The deployed game loads `src/CloakAndAdder.Web/wwwroot/rooms.json` from the `main` branch on
GitHub each time it starts, and falls back to the copy built into the site if that fails. A change
to that file is live within about five minutes (GitHub caches raw files), with no rebuild. A local
run always uses the local file.

## Rooms

A room is 17 rows of 11 characters. The outer ring is wall, and any cell of it except the corners
can be a door slot.

| Tile | Meaning |
| --- | --- |
| `#` | Wall |
| `.` | Floor |
| `S` | Snake spawn (start rooms) |
| `X` | Level exit (exit rooms) |
| `k` | Keycard spot: a place a keycard may appear |

```json
{
  "id": "server-racks", "name": "Server racks", "type": "normal", "doors": "NS",
  "tiles": ["###########", "#.........#", "..."],
  "grates": [{ "at": [5, 3], "on": 2, "off": 2, "delay": 0 }],
  "guards": [{ "path": [[1, 5, 8], [9, 5, 20]], "loop": false, "facing": "S", "spin": 0, "speed": 8, "sight": 4 }]
}
```

- Times are in **ticks**. One snake move is 4 ticks (`GameConfig.TicksPerMove`), so a guard with
  speed 8 walks one cell every two moves.
- `v`: format version, 2. Rooms without it are from the older format (11 rows, times in moves);
  the game and the editor convert them when read, adding three floor rows at the top and bottom.
- `type`: `start`, `exit` or `normal`. A level is one start room, a path of normal rooms and one exit room.
- `doors`: the sides (`N`, `E`, `S`, `W`) the room may connect on, each with one door slot in the
  middle of the side.
- `doorCells`: optional, replaces `doors`. Door slots per side as positions along the edge (1 to 9,
  x for north and south, y for east and west), for example `{ "N": [2, 5], "E": [5] }`. The
  generator rotates rooms to fit. Where two rooms meet it opens one slot they both have in the
  same place, picked at random, and walls up the rest of the edge.
- `guards[].path`: path nodes as `[x, y, wait]`: the guard stands at the node for `wait` ticks.
  Left out, the wait is the guard's `speed`, so it pauses for one step at every node. The guard walks the shortest route between nodes, then either retraces its
  steps or, with `loop`, walks back to the first node. A single node is a standing guard that
  looks along `facing` and turns if `spin` is `1` or `-1`.
- `guards[].speed`: ticks the guard takes to walk one cell. Defaults to 8.
- `guards[].sight`: how many cells ahead the guard sees, 1 to 10. Defaults to 4.
- `grates[]`: fire grates on floor cells. Each is lit for `on` ticks, then off for `off` ticks,
  starting on turn `delay` (defaults: on 8, off 18, delay 0). Guards ignore them. Tail segments lost per burn is
  `GameConfig.GrateDamage` (1).

Each level locks a few doors between rooms on the main route (one on level 1, up to four later)
and puts each door's keycard on a keycard spot the snake can reach while that door is still shut.
Spots that are not needed stay empty, and a door with no free spot before it is left unlocked, so
rooms with spots are what make locked doors possible.

### Adding rooms

Use the room editor to draw rooms and save them to its pool. Then either:

- **Try it now:** copy the pool from the editor and paste it into the game's **Rooms** panel. It
  is remembered on that device only.
- **Ship it:** replace `src/CloakAndAdder.Web/wwwroot/rooms.json` with the editor's export.
