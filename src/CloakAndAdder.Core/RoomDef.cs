using System.Text.Json;

namespace CloakAndAdder.Core;

public enum RoomType { Normal, Start, Exit }

/// <summary>
/// A guard in a room template. <see cref="Waits"/> has one entry per waypoint: the turns the guard
/// stands there before moving on. <see cref="Speed"/> is the turns it takes to walk one cell.
/// </summary>
public sealed record GuardDef(IReadOnlyList<Cell> Path, IReadOnlyList<int> Waits, bool Loop, Dir Facing, int Spin, int Speed)
{
    public const int DefaultSpeed = 2;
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
/// A room template. Every room is a Size x Size grid. Any cell of the border except the corners
/// can be a door slot; <see cref="DoorSlots"/> lists them per side. Where two rooms meet, the level
/// generator opens one slot they both have and walls up the rest of the border.
///
/// Tile characters: '#' wall, '.' floor, 'S' snake spawn (start rooms), 'X' exit (exit rooms),
/// 'k' keycard spot. Guards and fire grates are listed separately and sit on floor tiles.
/// </summary>
public sealed class RoomDef
{
    public const int Size = 11;
    public const int DoorIndex = Size / 2;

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

    /// <summary>The border cell at a position along a side.</summary>
    public static Cell EdgeCell(Dir side, int index) => side switch
    {
        Dir.N => new(index, 0),
        Dir.E => new(Size - 1, index),
        Dir.S => new(index, Size - 1),
        _ => new(0, index),
    };

    /// <summary>Every position along every side: what a room open on all sides offers.</summary>
    public static Dictionary<Dir, IReadOnlyList<int>> AllSlots() =>
        DirExtensions.All.ToDictionary(d => d, _ => (IReadOnlyList<int>)Enumerable.Range(1, Size - 2).ToList());

    /// <summary>The same room turned clockwise by a number of quarter turns.</summary>
    public RoomDef Rotated(int quarterTurns)
    {
        var room = this;
        for (int i = 0; i < ((quarterTurns % 4) + 4) % 4; i++) room = room.RotatedOnce();
        return room;
    }

    private RoomDef RotatedOnce()
    {
        static Cell Rot(Cell c) => new(Size - 1 - c.Y, c.X);
        var grid = new char[Size][];
        for (int y = 0; y < Size; y++) grid[y] = new char[Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                var r = Rot(new Cell(x, y));
                grid[r.Y][r.X] = Tiles[y][x];
            }
        return new RoomDef
        {
            Id = Id,
            Name = Name,
            Type = Type,
            // Turning clockwise keeps positions on the north and south edges and mirrors the other two.
            DoorSlots = DoorSlots.ToDictionary(
                s => s.Key.Clockwise(),
                s => (IReadOnlyList<int>)(s.Key is Dir.N or Dir.S ? s.Value : s.Value.Select(i => Size - 1 - i).OrderBy(i => i).ToList())),
            Tiles = grid.Select(row => new string(row)).ToArray(),
            Guards = Guards
                .Select(g => g with { Path = g.Path.Select(Rot).ToList(), Facing = g.Facing.Clockwise() })
                .ToList(),
            Grates = Grates.Select(g => g with { At = Rot(g.At) }).ToList(),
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
        if (tiles.Length != Size || tiles.Any(r => r.Length != Size))
            throw Bad($"tiles must be {Size} rows of {Size} characters.");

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
                var slots = side.Value.EnumerateArray().Where(v => v.ValueKind == JsonValueKind.Number).Select(v => v.GetInt32())
                    .Where(i => i >= 1 && i <= Size - 2).Distinct().OrderBy(i => i).ToList();
                if (slots.Count > 0) doors[dir] = slots;
            }
        }
        else
        {
            foreach (var dir in (Str(e, "doors") ?? "NESW").Select(DirExtensions.Parse).OfType<Dir>())
                doors[dir] = new[] { DoorIndex };
        }
        if (doors.Count == 0) throw Bad("needs at least one door.");

        var guards = new List<GuardDef>();
        if (e.TryGetProperty("guards", out var guardsEl) && guardsEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var g in guardsEl.EnumerateArray())
            {
                var path = new List<Cell>();
                var waits = new List<int>();
                if (g.TryGetProperty("path", out var pathEl) && pathEl.ValueKind == JsonValueKind.Array)
                    foreach (var p in pathEl.EnumerateArray())
                    {
                        var c = new Cell(p[0].GetInt32(), p[1].GetInt32());
                        if (c.X < 1 || c.Y < 1 || c.X >= Size - 1 || c.Y >= Size - 1 || tiles[c.Y][c.X] == '#')
                            throw Bad($"guard waypoint [{c.X},{c.Y}] is not on a floor tile inside the room.");
                        path.Add(c);
                        // Optional third number: turns to wait at this waypoint.
                        waits.Add(p.GetArrayLength() > 2 ? Math.Clamp(p[2].GetInt32(), 0, 99) : 0);
                    }
                if (path.Count == 0) throw Bad("a guard has an empty path.");
                bool loop = g.TryGetProperty("loop", out var l) && l.ValueKind == JsonValueKind.True;
                var facing = DirExtensions.Parse((Str(g, "facing") ?? "S")[0]) ?? Dir.S;
                int spin = g.TryGetProperty("spin", out var s) && s.ValueKind == JsonValueKind.Number ? Math.Sign(s.GetInt32()) : 0;
                int speed = g.TryGetProperty("speed", out var sp) && sp.ValueKind == JsonValueKind.Number
                    ? Math.Clamp(sp.GetInt32(), 1, 20) : GuardDef.DefaultSpeed;
                guards.Add(new GuardDef(path, waits, loop, facing, spin, speed));
            }
        }

        var grates = new List<GrateDef>();
        if (e.TryGetProperty("grates", out var gratesEl) && gratesEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var g in gratesEl.EnumerateArray())
            {
                var at = g.GetProperty("at");
                var c = new Cell(at[0].GetInt32(), at[1].GetInt32());
                if (c.X < 1 || c.Y < 1 || c.X >= Size - 1 || c.Y >= Size - 1 || tiles[c.Y][c.X] == '#')
                    throw Bad($"fire grate [{c.X},{c.Y}] is not on a floor tile inside the room.");
                int Num(string name, int fallback, int min) =>
                    g.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? Math.Clamp(v.GetInt32(), min, 99) : fallback;
                grates.Add(new GrateDef(c, Num("on", 2, 1), Num("off", 2, 1), Num("delay", 0, 0)));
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
