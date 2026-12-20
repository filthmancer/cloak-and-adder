using System.Text.Json;

namespace CloakAndAdder.Core;


/// <summary>
/// A guard in a room template. <see cref="Waits"/>, <see cref="Looks"/> and <see cref="BackLooks"/> have
/// one entry per waypoint: the ticks the guard stands there before moving on, and where it looks, as an
/// offset from itself, from the moment it reaches that waypoint until it reaches the next. A guard that
/// walks back and forth uses <see cref="BackLooks"/> instead at the waypoints between the ends on its
/// way back. It sees a cone in the direction of the look offset, as far as <see cref="GameConfig.GuardSight"/>.
/// Its walking speed is global: <see cref="GameConfig.GuardSpeed"/>, or <see cref="GameConfig.TankSpeed"/> for a tank,
/// a guard that cannot be eaten.
/// A waypoint with no wait given waits as long as one step, so guards pause at every node.
/// Waypoints can share a cell: a guard that loops over four waypoints on one cell, each looking another
/// way, stands and turns. Rooms that gave a standing guard a "spin" get such a path when read.
/// </summary>
public sealed record GuardDef(IReadOnlyList<Cell> Path, IReadOnlyList<int> Waits, IReadOnlyList<Cell> Looks, IReadOnlyList<Cell> BackLooks, bool Loop, bool IsTank)
{
    /// <summary>Ticks between quarter turns of a standing guard that spun, in rooms from before spins were paths.</summary>
    public const int OldSpinInterval = 16;
    /// <summary>Ticks a guard waits at a waypoint that does not say. Rooms that gave a guard a speed wait that long instead.</summary>
    public const int DefaultWait = 16;
    /// <summary>How far away an old room's guard looked when it did not say: the distance given to its converted look targets.</summary>
    public const int DefaultSight = 4;
    /// <summary>The furthest an old room's guard could look.</summary>
    public const int MaxSight = 10;
}

/// <summary>
/// A fire grate in a room template. It is floor that burns in a repeating cycle: lit for
/// <see cref="On"/> turns, then cold for <see cref="Off"/> turns, starting after <see cref="Delay"/> turns.
/// </summary>
public sealed record GrateDef(Cell At, int On, int Off, int Delay)
{
    public bool IsActive(int turn) => turn >= Delay && (turn - Delay) % (On + Off) < On;
}

/// <summary>
/// A floor button in a room template. The snake presses it by lying on it. It triggers each cell in
/// <see cref="Links"/>: a door there, or another button. A button linked to another button only chains: the
/// last button in a chain triggers its targets only while every button leading into it is pressed too.
/// </summary>
public sealed record ButtonDef(Cell At, IReadOnlyList<Cell> Links);

/// <summary>
/// A door worked by buttons (a "gate" in room data, to keep it apart from the doorways between rooms). It
/// starts open or shut, and is the other way while a button linked to it is triggered. Shut, it blocks the
/// snake, guards and sight like a wall.
/// </summary>
public sealed record GateDef(Cell At, bool Open);

/// <summary>
/// A room template. Every room is a Width x Height grid. Any cell of the border except the corners
/// can be a door slot; <see cref="DoorSlots"/> lists them per side. Where two rooms meet, the level
/// generator opens one slot they both have and walls up the rest of the border.
///
/// Tile characters: '#' wall, '.' floor, 'S' possible snake spawn, 'X' possible exit,
/// 'k' keycard spot. Guards, fire grates, buttons and gates are listed separately and sit on floor tiles.
///
/// Times (guard speed and waits, grate cycles) are in ticks. One snake move is
/// <see cref="GameConfig.TicksPerMove"/> ticks.
/// </summary>
public sealed class RoomDef
{
    public const int Width = 11;
    public const int Height = 17;
    /// <summary>Format version written by the editor: tall rooms, times in ticks, look targets per guard waypoint.</summary>
    public const int Version = 5;
    /// <summary>Height of rooms saved before version 2. They are padded with floor rows when read.</summary>
    private const int OldHeight = 11;
    /// <summary>Rooms saved before version 2 counted time in snake moves.</summary>
    private const int MaxTicks = 800;

    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    /// <summary>Whether the room has a spawn tile. A level uses one spawn and one exit; the rest are plain floor.</summary>
    public bool HasSpawn => Tiles.Any(r => r.Contains('S'));
    public bool HasExit => Tiles.Any(r => r.Contains('X'));
    /// <summary>Door slots per side, as positions along that edge: x for north and south, y for east and west.</summary>
    public IReadOnlyDictionary<Dir, IReadOnlyList<int>> DoorSlots { get; init; } = new Dictionary<Dir, IReadOnlyList<int>>();
    /// <summary>The sides the room can connect on.</summary>
    public IEnumerable<Dir> Doors => DoorSlots.Where(s => s.Value.Count > 0).Select(s => s.Key);
    public IReadOnlyList<int> SlotsOn(Dir side) => DoorSlots.TryGetValue(side, out var slots) ? slots : Array.Empty<int>();
    public string[] Tiles { get; init; } = Array.Empty<string>();
    public IReadOnlyList<GuardDef> Guards { get; init; } = Array.Empty<GuardDef>();
    public IReadOnlyList<GrateDef> Grates { get; init; } = Array.Empty<GrateDef>();
    public IReadOnlyList<ButtonDef> Buttons { get; init; } = Array.Empty<ButtonDef>();
    public IReadOnlyList<GateDef> Gates { get; init; } = Array.Empty<GateDef>();

    public char this[int x, int y] => Tiles[y][x];

    /// <summary>How many cells long a side is: the width for north and south, the height for east and west.</summary>
    public static int EdgeLength(Dir side) => side is Dir.N or Dir.S ? Width : Height;
    /// <summary>The middle position of a side, where a door goes when a room only names its sides.</summary>
    public static int MiddleOf(Dir side) => EdgeLength(side) / 2;

    /// <summary>The border cell at a position along a side.</summary>
    public static Cell EdgeCell(Dir side, int index) => side switch
    {
        Dir.N => new(index, 0),
        Dir.E => new(Width - 1, index),
        Dir.S => new(index, Height - 1),
        _ => new(0, index),
    };

    /// <summary>Every position along every side: what a room open on all sides offers.</summary>
    public static Dictionary<Dir, IReadOnlyList<int>> AllSlots() =>
        DirExtensions.All.ToDictionary(d => d, d => (IReadOnlyList<int>)Enumerable.Range(1, EdgeLength(d) - 2).ToList());

    public static bool IsInterior(Cell c) => c.X >= 1 && c.Y >= 1 && c.X < Width - 1 && c.Y < Height - 1;

    /// <summary>
    /// The ways a room can be placed. Rooms are taller than wide, so they cannot be turned a quarter;
    /// they can be mirrored left to right, top to bottom, or both (which is a half turn).
    /// </summary>
    public IEnumerable<RoomDef> Variants()
    {
        yield return this;
        yield return Mirrored(true, false);
        yield return Mirrored(false, true);
        yield return Mirrored(true, true);
    }

    private RoomDef Mirrored(bool flipX, bool flipY)
    {
        Cell Map(Cell c) => new(flipX ? Width - 1 - c.X : c.X, flipY ? Height - 1 - c.Y : c.Y);
        Dir MapDir(Dir d) => (d is Dir.E or Dir.W ? flipX : flipY) ? d.Opposite() : d;
        var grid = new char[Height][];
        for (int y = 0; y < Height; y++) grid[y] = new char[Width];
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                var m = Map(new Cell(x, y));
                grid[m.Y][m.X] = Tiles[y][x];
            }
        return new RoomDef
        {
            Id = Id,
            Name = Name,
            DoorSlots = DoorSlots.ToDictionary(
                s => MapDir(s.Key),
                s => (IReadOnlyList<int>)((s.Key is Dir.N or Dir.S ? flipX : flipY)
                    ? s.Value.Select(i => EdgeLength(s.Key) - 1 - i).OrderBy(i => i).ToList()
                    : s.Value)),
            Tiles = grid.Select(row => new string(row)).ToArray(),
            Guards = Guards
                .Select(g => g with
                {
                    Path = g.Path.Select(Map).ToList(),
                    Looks = g.Looks.Select(l => new Cell(flipX ? -l.X : l.X, flipY ? -l.Y : l.Y)).ToList(),
                    BackLooks = g.BackLooks.Select(l => new Cell(flipX ? -l.X : l.X, flipY ? -l.Y : l.Y)).ToList(),
                })
                .ToList(),
            Grates = Grates.Select(g => g with { At = Map(g.At) }).ToList(),
            Buttons = Buttons.Select(b => new ButtonDef(Map(b.At), b.Links.Select(Map).ToList())).ToList(),
            Gates = Gates.Select(g => g with { At = Map(g.At) }).ToList(),
        };
    }

    /// <summary>Parses one room. Throws <see cref="FormatException"/> with a readable message on bad data.</summary>
    public static RoomDef FromJson(JsonElement e)
    {
        string id = Str(e, "id") ?? throw new FormatException("A room is missing its \"id\".");
        FormatException Bad(string msg) => new($"Room \"{id}\": {msg}");

        if (!e.TryGetProperty("tiles", out var tilesEl) || tilesEl.ValueKind != JsonValueKind.Array)
            throw Bad("missing \"tiles\".");
        var tiles = tilesEl.EnumerateArray().Select(t => t.GetString() ?? "").ToArray();
        if (tiles.Any(r => r.Length != Width) || (tiles.Length != Height && tiles.Length != OldHeight))
            throw Bad($"tiles must be {Height} rows of {Width} characters.");

        // Older rooms are shorter: they get floor rows added above and below, and everything in them moves down.
        int shift = 0;
        if (tiles.Length == OldHeight)
        {
            shift = (Height - OldHeight) / 2;
            string open = "#" + new string('.', Width - 2) + "#";
            tiles = new[] { tiles[0] }.Concat(Enumerable.Repeat(open, shift)).Concat(tiles[1..^1])
                .Concat(Enumerable.Repeat(open, shift)).Append(tiles[^1]).ToArray();
        }
        // Older rooms count time in coarser ticks: format 1 in snake moves, format 2 in ticks twice as
        // long as today's.
        int version = e.TryGetProperty("v", out var vEl) && vEl.ValueKind == JsonValueKind.Number ? vEl.GetInt32() : 1;
        int scale = version >= 3 ? 1 : version == 2 ? 2 : 8;

        // "doorCells" lists slots per side. Without it, "doors" names sides with one slot in the middle.
        var doors = new Dictionary<Dir, IReadOnlyList<int>>();
        if (e.TryGetProperty("doorCells", out var cellsEl) && cellsEl.ValueKind == JsonValueKind.Object)
        {
            foreach (var side in cellsEl.EnumerateObject())
            {
                if (side.Name.Length != 1 || DirExtensions.Parse(side.Name[0]) is not { } dir || side.Value.ValueKind != JsonValueKind.Array) continue;
                int move = dir is Dir.E or Dir.W ? shift : 0;
                var slots = side.Value.EnumerateArray().Where(v => v.ValueKind == JsonValueKind.Number).Select(v => v.GetInt32() + move)
                    .Where(i => i >= 1 && i <= EdgeLength(dir) - 2).Distinct().OrderBy(i => i).ToList();
                if (slots.Count > 0) doors[dir] = slots;
            }
        }
        else
        {
            foreach (var dir in (Str(e, "doors") ?? "NESW").Select(DirExtensions.Parse).OfType<Dir>())
                doors[dir] = new[] { MiddleOf(dir) };
        }
        if (doors.Count == 0) throw Bad("needs at least one door.");

        var guards = new List<GuardDef>();
        if (e.TryGetProperty("guards", out var guardsEl) && guardsEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var g in guardsEl.EnumerateArray())
            {
                // A waypoint without its own wait pauses for the guard's old speed if the room gave one (speed
                // itself is global now and otherwise ignored), or else for the default wait.
                int speed = g.TryGetProperty("speed", out var sp) && sp.ValueKind == JsonValueKind.Number
                    ? Math.Clamp(sp.GetInt32() * scale, 1, MaxTicks) : GuardDef.DefaultWait;
                // Older rooms gave a guard one sight range and looked where it walked.
                int sight = g.TryGetProperty("sight", out var si) && si.ValueKind == JsonValueKind.Number
                    ? Math.Clamp(si.GetInt32(), 1, GuardDef.MaxSight) : GuardDef.DefaultSight;
                var path = new List<Cell>();
                var waits = new List<int>();
                var targets = new List<Cell?>();
                var backTargets = new List<Cell?>();
                if (g.TryGetProperty("path", out var pathEl) && pathEl.ValueKind == JsonValueKind.Array)
                    foreach (var p in pathEl.EnumerateArray())
                    {
                        var c = new Cell(p[0].GetInt32(), p[1].GetInt32() + shift);
                        if (!IsInterior(c) || tiles[c.Y][c.X] == '#')
                            throw Bad($"guard waypoint [{c.X},{c.Y}] is not on a floor tile inside the room.");
                        path.Add(c);
                        // Optional third number: ticks to wait at this waypoint.
                        waits.Add(p.GetArrayLength() > 2 ? Math.Clamp(p[2].GetInt32() * scale, 0, MaxTicks) : speed);
                        // Optional fourth and fifth: the cell the guard looks at from here; sixth and seventh:
                        // the one it looks at from here on its way back.
                        targets.Add(p.GetArrayLength() > 4 ? new Cell(p[3].GetInt32(), p[4].GetInt32() + shift) : null);
                        backTargets.Add(p.GetArrayLength() > 6 ? new Cell(p[5].GetInt32(), p[6].GetInt32() + shift) : null);
                    }
                if (path.Count == 0) throw Bad("a guard has an empty path.");
                bool loop = g.TryGetProperty("loop", out var l) && l.ValueKind == JsonValueKind.True;
                var facing = DirExtensions.Parse((Str(g, "facing") ?? "S")[0]) ?? Dir.S;
                int spin = g.TryGetProperty("spin", out var s) && s.ValueKind == JsonValueKind.Number ? Math.Sign(s.GetInt32()) : 0;
                // Rooms from before looks were per waypoint get looks that walk the way the guard used to look.
                var (oldLooks, oldBacks) = OldLooks(tiles, path, loop, facing, sight);
                var looks = path.Select((c, i) => targets[i] is { } t && t != c ? t - c : oldLooks[i]).ToList();
                var backs = path.Select((c, i) => backTargets[i] is { } t && t != c ? t - c
                    : targets[i] is { } u && u != c ? looks[i] : oldBacks[i]).ToList();
                bool tank = g.TryGetProperty("tank", out var tk) && tk.ValueKind == JsonValueKind.True;
                if (spin != 0 && path.Count == 1)
                {
                    // A standing guard that spun: four waypoints on its cell, looping, each looking a quarter
                    // turn on in the way it spun. It starts looking the way it faced (the last waypoint's look,
                    // which it arrives at the first with) and turns every 16 ticks, as it used to.
                    var face = Cardinal(looks[0]);
                    path = Enumerable.Repeat(path[0], 4).ToList();
                    waits = Enumerable.Repeat(GuardDef.OldSpinInterval, 4).ToList();
                    looks = Enumerable.Range(1, 4).Select(k => face.Clockwise(spin * (k % 4)) * GuardDef.DefaultSight).ToList();
                    backs = looks.ToList();
                    loop = true;
                }
                guards.Add(new GuardDef(path, waits, looks, backs, loop, tank));
            }
        }

        var grates = new List<GrateDef>();
        if (e.TryGetProperty("grates", out var gratesEl) && gratesEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var g in gratesEl.EnumerateArray())
            {
                var at = g.GetProperty("at");
                var c = new Cell(at[0].GetInt32(), at[1].GetInt32() + shift);
                if (!IsInterior(c) || tiles[c.Y][c.X] == '#')
                    throw Bad($"fire grate [{c.X},{c.Y}] is not on a floor tile inside the room.");
                int Num(string name, int fallback, int min) =>
                    g.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? Math.Clamp(v.GetInt32() * scale, min, MaxTicks) : fallback;
                grates.Add(new GrateDef(c, Num("on", 4, 1), Num("off", 36, 1), Num("delay", 0, 0)));
            }
        }

        Cell FloorCell(JsonElement at, string what)
        {
            var c = new Cell(at[0].GetInt32(), at[1].GetInt32() + shift);
            if (!IsInterior(c) || tiles[c.Y][c.X] == '#') throw Bad($"{what} [{c.X},{c.Y}] is not on a floor tile inside the room.");
            return c;
        }
        var gates = new List<GateDef>();
        if (e.TryGetProperty("gates", out var gatesEl) && gatesEl.ValueKind == JsonValueKind.Array)
            foreach (var g in gatesEl.EnumerateArray())
                gates.Add(new GateDef(FloorCell(g.GetProperty("at"), "door"), g.TryGetProperty("open", out var o) && o.ValueKind == JsonValueKind.True));
        var buttons = new List<ButtonDef>();
        if (e.TryGetProperty("buttons", out var buttonsEl) && buttonsEl.ValueKind == JsonValueKind.Array)
            foreach (var b in buttonsEl.EnumerateArray())
            {
                var links = b.TryGetProperty("links", out var l) && l.ValueKind == JsonValueKind.Array
                    ? l.EnumerateArray().Select(t => new Cell(t[0].GetInt32(), t[1].GetInt32() + shift)).ToList() : new List<Cell>();
                buttons.Add(new ButtonDef(FloorCell(b.GetProperty("at"), "button"), links));
            }
        // A link only counts if it points at a door or another button.
        var linkable = gates.Select(g => g.At).Concat(buttons.Select(b => b.At)).ToHashSet();
        buttons = buttons.Select(b => b with { Links = b.Links.Where(t => t != b.At && linkable.Contains(t)).Distinct().ToList() }).ToList();

        return new RoomDef
        {
            Buttons = buttons,
            Gates = gates,
            Id = id,
            Name = Str(e, "name") ?? id,
            DoorSlots = doors,
            Tiles = tiles,
            Guards = guards,
            Grates = grates,
        };
    }

    /// <summary>
    /// Looks for a guard from a room saved before looks were per waypoint, when guards looked the way they
    /// walked: from each waypoint, the way of its first step towards the next one (the last, towards the
    /// first if it loops or back towards the one before), and on the way back, its first step towards the
    /// one before. A standing guard keeps its facing. Each reaches as far as the guard's sight did, kept
    /// inside the room.
    /// </summary>
    private static (List<Cell> Looks, List<Cell> Backs) OldLooks(string[] tiles, List<Cell> path, bool loop, Dir facing, int sight)
    {
        int n = path.Count;
        Dir? First(int from, int to) => Steps(tiles, path[from], path[to]) is { Count: > 0 } s ? s[0] : null;
        var outs = new Dir[n];
        var backs = new Dir[n];
        for (int i = 0; i < n; i++)
        {
            int next = i + 1 < n ? i + 1 : loop ? 0 : i - 1;
            outs[i] = (n > 1 ? First(i, next) : null) ?? (i > 0 ? outs[i - 1] : facing);
        }
        // Only a back-and-forth guard walks back; a looping one keeps one look per waypoint.
        for (int i = 0; i < n; i++) backs[i] = (!loop && i > 0 ? First(i, i - 1) : null) ?? outs[i];
        Cell Reach(Cell c, Dir d)
        {
            int reach = sight;
            while (reach > 1 && !InRoom(c + new Cell(d.Dx(), d.Dy()) * reach)) reach--;
            return new Cell(d.Dx() * reach, d.Dy() * reach);
        }
        return (path.Select((c, i) => Reach(c, outs[i])).ToList(), path.Select((c, i) => Reach(c, backs[i])).ToList());
    }

    /// <summary>The nearest of the four compass steps to an offset (ties go north or south).</summary>
    private static Cell Cardinal(Cell c) => Math.Abs(c.X) > Math.Abs(c.Y) ? new Cell(Math.Sign(c.X), 0) : new Cell(0, c.Y < 0 ? -1 : 1);

    private static bool InRoom(Cell c) => c.X >= 0 && c.Y >= 0 && c.X < Width && c.Y < Height;

    /// <summary>The steps of the shortest walk between two cells of a room. Neighbours are tried in the order
    /// the level generator and the editor use, so all three find the same walk.</summary>
    private static List<Dir>? Steps(string[] tiles, Cell from, Cell to)
    {
        bool Open(Cell c) => IsInterior(c) && tiles[c.Y][c.X] != '#';
        if (!Open(from) || !Open(to)) return null;
        var prev = new Dictionary<Cell, (Cell, Dir)?> { [from] = null };
        var queue = new Queue<Cell>();
        queue.Enqueue(from);
        while (queue.Count > 0)
        {
            var c = queue.Dequeue();
            if (c == to) break;
            foreach (var d in DirExtensions.All)
            {
                var n = c.Step(d);
                if (Open(n) && prev.TryAdd(n, (c, d))) queue.Enqueue(n);
            }
        }
        if (!prev.ContainsKey(to)) return null;
        var steps = new List<Dir>();
        for (var c = to; prev[c] is { } p; c = p.Item1) steps.Add(p.Item2);
        steps.Reverse();
        return steps;
    }

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
