using CloakAndAdder.Core;

namespace CloakAndAdder.PoolTool;

/// <summary>
/// Plays one room through every move the snake can make, using the game's own rules for buttons, button doors
/// and crates, to show that wherever a level can put the snake and send it, it can get there. Guards and fire
/// grates are left out (they move or go out), so this says nothing about getting past them unseen. The snake
/// has its starting length.
///
/// From every way in (each door slot and spawn tile) it must be possible to:
/// reach every door slot on another side, and every exit tile; and reach every floor cell (any of them can
/// hold a coin or keycard, and guards to be eaten stand on them) and then still leave, by any door slot.
/// </summary>
public static class RoomSolver
{
    /// <summary>Positions searched from one way in before giving up: a room not shown solvable by then is refused.</summary>
    private const int MaxStates = 200_000;

    // The room sits one room in from the level's corner, so there is space outside each door for the snake.
    private static readonly Cell Origin = new(Level.RoomStrideX, Level.RoomStrideY);

    private sealed record Way(string Name, Cell At, Dir? Side);

    /// <summary>What is wrong with the room, or null if nothing is.</summary>
    public static string? Problem(RoomDef room)
    {
        var doors = DirExtensions.All
            .SelectMany(side => room.SlotsOn(side).Select(i => new Way($"the {side} door at {i}", Origin + RoomDef.EdgeCell(side, i), side)))
            .ToList();
        var spawns = new List<Way>();
        var exits = new List<Cell>();
        var floor = new List<Cell>();
        var furniture = room.Crates.Concat(room.Buttons.Select(b => b.At)).Concat(room.Gates.Select(g => g.At)).ToHashSet();
        for (int y = 1; y < RoomDef.Height - 1; y++)
            for (int x = 1; x < RoomDef.Width - 1; x++)
            {
                char tile = room[x, y];
                if (tile == '#') continue;
                var at = Origin + new Cell(x, y);
                if (tile == 'S') spawns.Add(new Way($"the start at [{x}, {y}]", at, null));
                if (tile == 'X') exits.Add(at);
                if (!furniture.Contains(new Cell(x, y))) floor.Add(at);
            }

        foreach (var way in spawns.Concat(doors))
            if (Search(room, way, doors, exits, floor) is { } problem)
                return $"Room \"{room.Id}\": from {way.Name}, {problem}.";
        return null;
    }

    private static Level Build(RoomDef room, Way way, List<Way> doors)
    {
        var level = new Level(3 * Level.RoomStrideX + 1, 3 * Level.RoomStrideY + 1);
        for (int y = 0; y < RoomDef.Height; y++)
            for (int x = 0; x < RoomDef.Width; x++)
                level[Origin + new Cell(x, y)] = RoomDef.IsInterior(new Cell(x, y)) && room[x, y] != '#' ? Tile.Floor : Tile.Wall;
        foreach (var door in doors) level[door.At] = Tile.Floor;
        foreach (var b in room.Buttons) level.Buttons[Origin + b.At] = b.Links.Select(t => Origin + t).ToList();
        foreach (var g in room.Gates)
        {
            level.Gates[Origin + g.At] = g.Open;
            if (g.Hold) level.HoldGates.Add(Origin + g.At);
        }
        foreach (var c in room.Crates) level.Crates.Add(Origin + c);
        level.Spawn = way.At;
        if (way.Side is { } side)
        {
            // Two cells of passage outside the door, for the snake to come in along.
            level[way.At.Step(side)] = Tile.Floor;
            level[way.At.Step(side).Step(side)] = Tile.Floor;
            level.Spawn = way.At.Step(side).Step(side);
        }
        return level;
    }

    private static string? Search(RoomDef room, Way way, List<Way> doors, List<Cell> exits, List<Cell> floor)
    {
        var game = new Game(Build(room, way, doors), new GameConfig());
        if (way.Side is { } side)
        {
            game.Step(side.Opposite());
            game.Step(side.Opposite());
            if (game.Head != way.At) return null; // Cannot happen: the passage is clear.
        }

        var doorCells = doors.Select(d => d.At).ToHashSet();
        var start = game.Save();
        var states = new List<PuzzleState> { start };
        var from = new List<List<int>> { new() }; // For each state, the states one move before it.
        var seen = new Dictionary<string, int> { [Key(start)] = 0 };

        // Which position to carry on from next. Crates make far too many positions to take in the order found,
        // so turns go round three queues: the order found; positions with the head somewhere it has seldom been
        // (with the same doors held); and positions with crates nearest the buttons.
        var expanded = new HashSet<int>();
        var visits = new Dictionary<(Cell, Dir, int), int>();
        var inOrder = new Queue<int>();
        var rare = new PriorityQueue<int, (int, int)>();
        var nearButtons = new PriorityQueue<int, (int, int, int)>();
        void Add(int i)
        {
            var s = states[i];
            var spot = (s.Snake[0], s.Heading, s.Held.Length);
            int count = visits[spot] = visits.GetValueOrDefault(spot) + 1;
            inOrder.Enqueue(i);
            rare.Enqueue(i, (count, i));
            if (s.Crates.Length > 0) nearButtons.Enqueue(i, (-s.Held.Length + FromButtons(game.Level, s), count, i));
        }
        Add(0);

        bool Next(int turn, out int i)
        {
            for (int n = 0; n < 3; n++)
                switch ((turn + n) % 3)
                {
                    case 0: while (inOrder.TryDequeue(out i)) if (expanded.Add(i)) return true; break;
                    case 1: while (rare.TryDequeue(out i, out _)) if (expanded.Add(i)) return true; break;
                    default: while (nearButtons.TryDequeue(out i, out _)) if (expanded.Add(i)) return true; break;
                }
            i = -1;
            return false;
        }

        int checkAt = 2_000;
        for (int turn = 0; ; turn++)
        {
            bool more = Next(turn, out int i);
            if (!more || states.Count >= checkAt)
            {
                var missing = Missing(way, doors, exits, floor, states, from);
                if (missing == null) return null;
                if (!more) return missing;
                if (states.Count >= MaxStates) return $"{missing} (not shown in {MaxStates:N0} positions)";
                checkAt = Math.Min(checkAt * 4, MaxStates);
            }
            var state = states[i];
            // A doorway the snake has got to is where it leaves the room, so nothing carries on from there.
            if (i > 0 && doorCells.Contains(state.Snake[0])) continue;
            foreach (var dir in DirExtensions.All)
            {
                game.Load(state);
                if (!game.CanMove(dir)) continue;
                game.Step(dir);
                if (game.Head == state.Snake[0]) continue;
                var next = game.Save();
                var key = Key(next);
                bool found = !seen.TryGetValue(key, out int j);
                if (found)
                {
                    seen[key] = j = states.Count;
                    states.Add(next);
                    from.Add(new());
                }
                from[j].Add(i);
                if (found) Add(j);
            }
        }
    }

    /// <summary>How far, in cells, the buttons are from having a crate on each.</summary>
    private static int FromButtons(Level level, PuzzleState s) =>
        level.Buttons.Keys.Sum(b => s.Crates.Min(c => Math.Abs(c.X - b.X) + Math.Abs(c.Y - b.Y)));

    /// <summary>The first thing the positions found so far do not show can be done, or null if they show it all.</summary>
    private static string? Missing(Way way, List<Way> doors, List<Cell> exits, List<Cell> floor, List<PuzzleState> states, List<List<int>> from)
    {
        var heads = states.Skip(1).Select(s => s.Snake[0]).Prepend(states[0].Snake[0]).ToHashSet();
        // The way in counts as left by again only once the snake has moved off it and come back.
        var left = states.Skip(1).Select(s => s.Snake[0]).ToHashSet();
        foreach (var door in doors)
            if (door.Side != way.Side && !heads.Contains(door.At)) return $"{door.Name} cannot be reached";
        foreach (var exit in exits)
            if (!heads.Contains(exit)) return $"the exit at {Local(exit)} cannot be reached";
        foreach (var cell in floor)
            if (!heads.Contains(cell)) return $"{Local(cell)} cannot be reached";

        foreach (var door in doors)
        {
            // Every position the snake can still get to this door from, found backwards from the door.
            var canLeave = new bool[states.Count];
            var queue = new Queue<int>();
            for (int i = 1; i < states.Count; i++)
                if (states[i].Snake[0] == door.At) { canLeave[i] = true; queue.Enqueue(i); }
            while (queue.Count > 0)
                foreach (int p in from[queue.Dequeue()])
                    if (!canLeave[p]) { canLeave[p] = true; queue.Enqueue(p); }
            var covered = new HashSet<Cell>();
            for (int i = 0; i < states.Count; i++)
                if (canLeave[i]) covered.Add(states[i].Snake[0]);
            foreach (var cell in floor)
                if (cell != door.At && !covered.Contains(cell)) return $"after reaching {Local(cell)} the snake cannot get to {door.Name}";
        }
        return null;
    }

    private static string Local(Cell c) => $"[{c.X - Origin.X}, {c.Y - Origin.Y}]";

    private static string Key(PuzzleState s)
    {
        static string Cells(IEnumerable<Cell> cells) => string.Concat(cells.Select(c => (char)(c.Y * 64 + c.X + 1)));
        static string Sorted(IEnumerable<Cell> cells) => Cells(cells.OrderBy(c => c.Y).ThenBy(c => c.X));
        return string.Join('\0', Cells(s.Snake), (int)s.Heading + (s.HasMoved ? "m" : ""), Sorted(s.Crates), Sorted(s.Held), Sorted(s.Shut));
    }
}
