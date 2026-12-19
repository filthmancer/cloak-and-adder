using System.Text.Json;

namespace CloakAndAdder.Core;

public enum RoomType { Normal, Start, Exit }

/// <summary>
/// A guard in a room template. <see cref="Waits"/> has one entry per waypoint: the turns the guard
/// stands there before moving on. <see cref="Speed"/> is the ticks it takes to walk one cell.
/// A waypoint with no wait given waits as long as one step, so guards pause at every node.
/// <see cref="Sight"/> is how many cells ahead the guard sees.
/// </summary>
public sealed record GuardDef(IReadOnlyList<Cell> Path, IReadOnlyList<int> Waits, bool Loop, Dir Facing, int Spin, int Speed, int Sight)
{
    public const int DefaultSpeed = 16;
    public const int DefaultSight = 4;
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
/// A room template. Every room is a Width x Height grid. Any cell of the border except the corners
/// can be a door slot; <see cref="DoorSlots"/> lists them per side. Where two rooms meet, the level
/// generator opens one slot they both have and walls up the rest of the border.
///
/// Tile characters: '#' wall, '.' floor, 'S' snake spawn (start rooms), 'X' exit (exit rooms),
/// 'k' keycard spot. Guards and fire grates are listed separately and sit on floor tiles.
///
/// Times (guard speed and waits, grate cycles) are in ticks. One snake move is
/// <see cref="GameConfig.TicksPerMove"/> ticks.
/// </summary>
public sealed class RoomDef
{
    public const int Width = 11;
    public const int Height = 17;
    /// <summary>Format version written by the editor: tall rooms, times in ticks.</summary>
    public const int Version = 3;
    /// <summary>Height of rooms saved before version 2. They are padded with floor rows when read.</summary>
    private const int OldHeight = 11;
    /// <summary>Rooms saved before version 2 counted time in snake moves.</summary>
    private const int MaxTicks = 800;

    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public RoomType Type { get; init; } = RoomType.Normal;
    /// <summary>Door slots per side, as positions along that edge: x for north and south, y for east and west.</summary>
    public IReadOnlyDictionary<Dir, IReadOnlyList<int>> DoorSlots { get; init; } = new Dictionary<Dir, IReadOnlyList<int>>();
    /// <summary>The sides the room can connect on.</summary>
    public IEnumerable<Dir> Doors => DoorSlots.Where(s => s.Value.Count > 0).Select(s => s.Key);
    public IReadOnlyList<int> SlotsOn(Dir side) => DoorSlots.TryGetValue(side, out var slots) ? slots : Array.Empty<int>();
    public string[] Tiles { get; init; } = Array.Empty<string>();
    public IReadOnlyList<GuardDef> Guards { get; init; } = Array.Empty<GuardDef>();
    public IReadOnlyList<GrateDef> Grates { get; init; } = Array.Empty<GrateDef>();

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
        // One mirror reverses which way a spinning guard turns; two cancel out.
        int spinSign = flipX ^ flipY ? -1 : 1;
        return new RoomDef
        {
            Id = Id,
            Name = Name,
            Type = Type,
            DoorSlots = DoorSlots.ToDictionary(
                s => MapDir(s.Key),
                s => (IReadOnlyList<int>)((s.Key is Dir.N or Dir.S ? flipX : flipY)
                    ? s.Value.Select(i => EdgeLength(s.Key) - 1 - i).OrderBy(i => i).ToList()
                    : s.Value)),
            Tiles = grid.Select(row => new string(row)).ToArray(),
            Guards = Guards
                .Select(g => g with { Path = g.Path.Select(Map).ToList(), Facing = MapDir(g.Facing), Spin = g.Spin * spinSign })
                .ToList(),
            Grates = Grates.Select(g => g with { At = Map(g.At) }).ToList(),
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
        int scale = version >= Version ? 1 : version == 2 ? 2 : 8;

        var type = (Str(e, "type") ?? "normal").ToLowerInvariant() switch
        {
            "start" => RoomType.Start,
            "exit" => RoomType.Exit,
            _ => RoomType.Normal,
        };
        if (type == RoomType.Start && !tiles.Any(r => r.Contains('S'))) throw Bad("start rooms need an 'S' spawn tile.");
        if (type == RoomType.Exit && !tiles.Any(r => r.Contains('X'))) throw Bad("exit rooms need an 'X' exit tile.");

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
                // Speed first: a waypoint without its own wait pauses for one step.
                int speed = g.TryGetProperty("speed", out var sp) && sp.ValueKind == JsonValueKind.Number
                    ? Math.Clamp(sp.GetInt32() * scale, 1, MaxTicks) : GuardDef.DefaultSpeed;
                int sight = g.TryGetProperty("sight", out var si) && si.ValueKind == JsonValueKind.Number
                    ? Math.Clamp(si.GetInt32(), 1, GuardDef.MaxSight) : GuardDef.DefaultSight;
                var path = new List<Cell>();
                var waits = new List<int>();
                if (g.TryGetProperty("path", out var pathEl) && pathEl.ValueKind == JsonValueKind.Array)
                    foreach (var p in pathEl.EnumerateArray())
                    {
                        var c = new Cell(p[0].GetInt32(), p[1].GetInt32() + shift);
                        if (!IsInterior(c) || tiles[c.Y][c.X] == '#')
                            throw Bad($"guard waypoint [{c.X},{c.Y}] is not on a floor tile inside the room.");
                        path.Add(c);
                        // Optional third number: ticks to wait at this waypoint.
                        waits.Add(p.GetArrayLength() > 2 ? Math.Clamp(p[2].GetInt32() * scale, 0, MaxTicks) : speed);
                    }
                if (path.Count == 0) throw Bad("a guard has an empty path.");
                bool loop = g.TryGetProperty("loop", out var l) && l.ValueKind == JsonValueKind.True;
                var facing = DirExtensions.Parse((Str(g, "facing") ?? "S")[0]) ?? Dir.S;
                int spin = g.TryGetProperty("spin", out var s) && s.ValueKind == JsonValueKind.Number ? Math.Sign(s.GetInt32()) : 0;
                guards.Add(new GuardDef(path, waits, loop, facing, spin, speed, sight));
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
                grates.Add(new GrateDef(c, Num("on", 16, 1), Num("off", 36, 1), Num("delay", 0, 0)));
            }
        }

        return new RoomDef
        {
            Id = id,
            Name = Str(e, "name") ?? id,
            Type = type,
            DoorSlots = doors,
            Tiles = tiles,
            Guards = guards,
            Grates = grates,
        };
    }

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
