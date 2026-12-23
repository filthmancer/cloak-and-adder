using CloakAndAdder.Core;

namespace CloakAndAdder.PoolTool;

/// <summary>
/// Plays one room through every move the snake can make, using the game's own rules for buttons, button doors,
/// conveyors and crates, to show that wherever a level can put the snake and send it, it can get there. Guards and fire
/// grates are left out (they move or go out, though one that is always lit does neither: it only costs tail), so
/// this says nothing about getting past them unseen or unburnt. The snake
/// has its starting length.
///
/// No floor cell may have only one way in: that is a dead end, and the snake cannot back out of one.
///
/// From every way in (each door slot and spawn tile) it must be possible to reach every door slot on
/// another side, and every reward spot that can hold a keycard, still being able to leave by any door slot
/// once it has been there. Other areas may be cut off from a way in, or be ones it cannot get back out of.
///
/// Whatever lies behind a shut button door, seen from a way in, is not asked for: neither reaching it nor
/// leaving by it. A door no button is linked to never opens, so it counts as wall.
///
/// As in a level, an exit tile that is not the level's exit is a wall. Each exit tile of a room that can
/// end a level is also tried as the exit: from every door slot it and the keycard spots must be
/// reachable, with the exit still reachable after each keycard spot.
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
        // A tile holds one ground entity (button or grate) and one standing one (crate, guard, shut door) at most.
        if (Twice(room.Buttons.Select(b => b.At).Concat(room.Grates.Select(g => g.At)).Concat(room.Conveyors.Select(c => c.At))) is { } ground)
            return $"Room \"{room.Id}\": two ground entities (buttons, grates or conveyors) at [{ground.X}, {ground.Y}].";
        if (Twice(room.Crates.Concat(room.Guards.Select(g => g.Path[0])).Concat(room.Gates.Where(g => !g.Open).Select(g => g.At))) is { } standing)
            return $"Room \"{room.Id}\": two standing entities (crates, guards or shut doors) at [{standing.X}, {standing.Y}].";

        // A door belongs with what stands on the floor, but buttons find what they work by its cell.
        if (Twice(room.Linked.Select(l => l.At)) is { } shared)
            return $"Room \"{room.Id}\": a door shares [{shared.X}, {shared.Y}] with a grate or conveyor.";

        var doors = DirExtensions.All
            .SelectMany(side => room.SlotsOn(side).Select(i => new Way($"the {side} door at {i}", Origin + RoomDef.EdgeCell(side, i), side)))
            .ToList();
        var spawns = new List<Way>();
        var exits = new List<Cell>();
        var deadEnds = new List<Cell>();
        var keys = room.Rewards.Where(r => r.Options.Contains(RewardItem.Keycard)).Select(r => Origin + r.At).ToList();
        for (int y = 1; y < RoomDef.Height - 1; y++)
            for (int x = 1; x < RoomDef.Width - 1; x++)
            {
                char tile = room[x, y];
                var at = Origin + new Cell(x, y);
                if (tile == 'X') { exits.Add(at); continue; }
                if (tile == '#') continue;
                // Door slots do not count as a way in: a level can leave any of them walled up.
                if (DirExtensions.All.Count(d => IsFloor(room, new Cell(x, y).Step(d))) <= 1) deadEnds.Add(at);
                if (tile == 'S') spawns.Add(new Way($"the start at [{x}, {y}]", at, null));
            }

        if (deadEnds.Count > 0)
            return $"Room \"{room.Id}\": only one way into {string.Join(", ", deadEnds.Select(Local))} (a dead end).";

        foreach (var way in spawns.Concat(doors))
            if (Search(room, way, doors, null, keys) is { } problem)
                return $"Room \"{room.Id}\": from {way.Name}, {problem}.";
        // As the last room of a level, entered by a door.
        if (!room.StartOnly)
            foreach (var exit in exits)
                foreach (var way in doors)
                    if (Search(room, way, doors, exit, keys) is { } problem)
                        return $"Room \"{room.Id}\": with the exit at {Local(exit)}, from {way.Name}, {problem}.";
        return null;
    }

    private static Cell? Twice(IEnumerable<Cell> cells) =>
        cells.GroupBy(c => c).Where(g => g.Count() > 1).Select(g => (Cell?)g.Key).FirstOrDefault();

    /// <summary>Whether a cell of the room is floor in a level where it does not hold the exit.</summary>
    private static bool IsFloor(RoomDef room, Cell c) => RoomDef.IsInterior(c) && room[c.X, c.Y] is not ('#' or 'X');

    private static Level Build(RoomDef room, Way way, List<Way> doors, Cell? exit)
    {
        var level = new Level(3 * Level.RoomStrideX + 1, 3 * Level.RoomStrideY + 1);
        for (int y = 0; y < RoomDef.Height; y++)
            for (int x = 0; x < RoomDef.Width; x++)
                level[Origin + new Cell(x, y)] = IsFloor(room, new Cell(x, y)) ? Tile.Floor : Tile.Wall;
        if (exit is { } goal) level[goal] = Tile.Exit;
        foreach (var door in doors) level[door.At] = Tile.Floor;
        foreach (var b in room.Buttons)
        {
            level.Buttons[Origin + b.At] = b.Links.Select(t => Origin + t).ToList();
            if (b.Timer > 0) level.ButtonTimers[Origin + b.At] = b.Timer;
        }
        foreach (var g in room.Gates)
        {
            level.Gates[Origin + g.At] = g.Open;
        }
        // Grates are left out, so belts and doors are what there is to hold.
        foreach (var c in room.Conveyors) level.Conveyors[Origin + c.At] = c with { At = Origin + c.At };
        foreach (var l in room.Gates.Concat<LinkedDef>(room.Conveyors).Where(l => l.Hold)) level.Holds.Add(Origin + l.At);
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

    private static string? Search(RoomDef room, Way way, List<Way> doors, Cell? exit, List<Cell> keys)
    {
        var game = new Game(Build(room, way, doors, exit), new GameConfig());
        if (way.Side is { } side)
        {
            game.Step(side.Opposite());
            game.Step(side.Opposite());
            if (game.Head != way.At) return null; // Cannot happen: the passage is clear.
        }

        // Behind a shut door: open floor if the buttons' doors were open, but not while they are shut.
        var linked = game.Level.Buttons.Values.SelectMany(t => t).ToHashSet();
        bool Shut(Cell c) => game.Level.Gates.TryGetValue(c, out bool open) && !open;
        var gated = game.Level.Reachable(way.At, c => Shut(c) && !linked.Contains(c));
        gated.ExceptWith(game.Level.Reachable(way.At, Shut));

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
                var missing = Missing(way, doors, exit, keys, gated, states, from);
                if (missing == null) return null;
                if (!more) return missing;
                if (states.Count >= MaxStates) return $"{missing} (not shown in {MaxStates:N0} positions)";
                checkAt = Math.Min(checkAt * 4, MaxStates);
            }
            var state = states[i];
            // The snake leaves by a doorway or the exit, so nothing carries on from there.
            if (i > 0 && (doorCells.Contains(state.Snake[0]) || state.Snake[0] == exit)) continue;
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
    private static string? Missing(Way way, List<Way> doors, Cell? exit, List<Cell> keys, HashSet<Cell> gated,
        List<PuzzleState> states, List<List<int>> from)
    {
        var heads = states.Skip(1).Select(s => s.Snake[0]).Prepend(states[0].Snake[0]).ToHashSet();
        // The way in counts as left by again only once the snake has moved off it and come back.
        var left = states.Skip(1).Select(s => s.Snake[0]).ToHashSet();
        keys = keys.Where(k => !gated.Contains(k)).ToList();
        if (exit is { } goal && !gated.Contains(goal) && !heads.Contains(goal)) return "the exit cannot be reached";
        if (exit is null)
            foreach (var door in doors)
                if (door.Side != way.Side && !gated.Contains(door.At) && !heads.Contains(door.At)) return $"{door.Name} cannot be reached";
        foreach (var cell in keys)
            if (!heads.Contains(cell)) return $"the keycard spot at {Local(cell)} cannot be reached";

        if (keys.Count == 0) return null;

        // Where the snake can leave by: the exit in the last room of a level, otherwise any door.
        var ways = exit is { } end ? new[] { (At: end, Name: "the exit") } : doors.Select(d => (d.At, d.Name)).ToArray();
        foreach (var (at, name) in ways.Where(w => !gated.Contains(w.At)))
        {
            // Every position the snake can still get out this way from, found backwards from it.
            var canLeave = new bool[states.Count];
            var queue = new Queue<int>();
            for (int i = 1; i < states.Count; i++)
                if (states[i].Snake[0] == at) { canLeave[i] = true; queue.Enqueue(i); }
            while (queue.Count > 0)
                foreach (int p in from[queue.Dequeue()])
                    if (!canLeave[p]) { canLeave[p] = true; queue.Enqueue(p); }
            var covered = new HashSet<Cell>();
            for (int i = 0; i < states.Count; i++)
                if (canLeave[i]) covered.Add(states[i].Snake[0]);
            foreach (var cell in keys)
                if (!covered.Contains(cell)) return $"after the keycard spot at {Local(cell)} the snake cannot get to {name}";
        }
        return null;
    }

    private static string Local(Cell c) => $"[{c.X - Origin.X}, {c.Y - Origin.Y}]";

    private static string Key(PuzzleState s)
    {
        static string Cells(IEnumerable<Cell> cells) => string.Concat(cells.Select(c => (char)(c.Y * 64 + c.X + 1)));
        static string Sorted(IEnumerable<Cell> cells) => Cells(cells.OrderBy(c => c.Y).ThenBy(c => c.X));
        return string.Join('\0', Cells(s.Snake), (int)s.Heading + (s.HasMoved ? "m" : ""), Sorted(s.Crates), Sorted(s.Held), Sorted(s.Shut),
            string.Concat(s.Timers.OrderBy(t => t.Key.Y).ThenBy(t => t.Key.X).Select(t => Cells(new[] { t.Key }) + (char)(t.Value + 1))));
    }
}
