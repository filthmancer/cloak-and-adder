namespace CloakAndAdder.Core;

public enum Tile : byte { Void, Wall, Floor, Exit }

/// <summary>
/// A guard placed in a level. <see cref="Route"/> is a closed cycle of adjacent cells,
/// <see cref="IsNode"/> which route cells are the guard's nodes (all of them if not said),
/// <see cref="Waits"/> the steps to stand at each of them before moving on, and <see cref="Looks"/>
/// the way the guard looks from reaching each cell (through its wait there) until it reaches the next, as an
/// offset from itself. It starts on the first cell facing its look. Consecutive cells can be the same cell:
/// the guard turns there without walking.
/// </summary>
public sealed record GuardSpawn(IReadOnlyList<Cell> Route, IReadOnlyList<int> Waits, IReadOnlyList<Cell> Looks, bool IsTank, IReadOnlyList<bool>? IsNode = null);

public sealed record PlacedRoom(RoomDef Room, Cell Origin);

/// <summary>A generated level: rooms stamped onto one tile grid.</summary>
/// <summary>What the player is asked to do in a level, besides reaching the exit: the main way to score.</summary>
public enum Objective { EatAllGuards, CollectAllIntel, NoAlerts, RetrieveBriefcase, NoTrace }

public sealed class Level
{
    private readonly Tile[,] _tiles;

    public int Width { get; }
    public int Height { get; }
    public int Seed { get; init; }
    /// <summary>The facility name on its choice card; empty for a level not offered as a choice.</summary>
    public string Name { get; set; } = "";
    public Cell Spawn { get; set; }
    private int? _routeMoves;
    private bool _routed;
    /// <summary><see cref="RouteEstimate"/> for this level, worked out when first asked for, once it is built.</summary>
    public int? RouteMoves
    {
        get
        {
            if (!_routed) (_routeMoves, _routed) = (RouteEstimate.Moves(this), true);
            return _routeMoves;
        }
    }
    /// <summary>Distance between room origins. Rooms overlap by one cell, so neighbours share a wall.</summary>
    public const int RoomStrideX = RoomDef.Width - 1;
    public const int RoomStrideY = RoomDef.Height - 1;
    /// <summary>Origin of the room an interior cell belongs to.</summary>
    public static Cell RoomOriginOf(Cell c) => new(c.X / RoomStrideX * RoomStrideX, c.Y / RoomStrideY * RoomStrideY);
    /// <summary>Whether a cell is on the wall line between rooms, where doorways are.</summary>
    public static bool IsOnRoomBorder(Cell c) => c.X % RoomStrideX == 0 || c.Y % RoomStrideY == 0;

    /// <summary>What earns bonus points at the exit: two different objectives, each scoring on its own.</summary>
    public List<Objective> Objectives { get; set; } = new() { Objective.NoAlerts };
    public List<PlacedRoom> Rooms { get; } = new();
    public List<GuardSpawn> Guards { get; } = new();
    /// <summary>Fire grates, with cells in level coordinates.</summary>
    public List<GrateDef> Grates { get; } = new();
    /// <summary>Floor buttons, by cell, with the doors, grates and conveyors they help trigger.</summary>
    public Dictionary<Cell, IReadOnlyList<Cell>> Buttons { get; } = new();
    /// <summary>World steps each timed button stays pressed after it is left. Untimed buttons are not listed.</summary>
    public Dictionary<Cell, int> ButtonTimers { get; } = new();
    /// <summary>Doors worked by buttons, by cell, with whether each starts open.</summary>
    public Dictionary<Cell, bool> Gates { get; } = new();
    /// <summary>Cells of the doors, grates and conveyors that remain activated once triggered (and keep their buttons pressed).</summary>
    public HashSet<Cell> Holds { get; } = new();
    /// <summary>Conveyor belts, by cell, with cells in level coordinates.</summary>
    public Dictionary<Cell, ConveyorDef> Conveyors { get; } = new();
    /// <summary>Where the pushable crates start.</summary>
    public HashSet<Cell> Crates { get; } = new();
    /// <summary>Wall tiles a snake with a Sledgehammer can smash.</summary>
    public HashSet<Cell> Breakables { get; } = new();
    /// <summary>Where the intel lie: in reward spots, topped up at random to the level's count.</summary>
    public HashSet<Cell> Intel { get; } = new();
    /// <summary>Where the briefcase starts, in a level with a reward spot for it, whether or not retrieving it is an objective.</summary>
    public Cell? Briefcase { get; set; }
    /// <summary>Rations, in reward spots that got neither intel nor a keycard: each is a meal.</summary>
    public HashSet<Cell> Rations { get; } = new();
    /// <summary>How many keycard colours exist. Colours are numbered from 0.</summary>
    public const int KeyColors = 4;

    /// <summary>Every reward spot the rooms offer, with what it may hold. Only some get intel or keycard.</summary>
    public List<RewardDef> RewardSpots { get; } = new();
    /// <summary>The most keycards (and so locked doors) a level of <paramref name="rooms"/> rooms has: one per four rooms, at most three.</summary>
    public static int MaxKeycards(int rooms) => Math.Min(3, rooms / 4);
    /// <summary>Keycards in this level, by cell, with their colour.</summary>
    public Dictionary<Cell, int> Keycards { get; } = new();
    /// <summary>Locked doors, by cell, with the colour of the keycard that opens them.</summary>
    public Dictionary<Cell, int> LockedDoors { get; } = new();

    public Level(int width, int height)
    {
        Width = width;
        Height = height;
        _tiles = new Tile[width, height];
    }

    public bool InBounds(Cell c) => c.X >= 0 && c.Y >= 0 && c.X < Width && c.Y < Height;

    public Tile this[Cell c]
    {
        get => InBounds(c) ? _tiles[c.X, c.Y] : Tile.Void;
        set => _tiles[c.X, c.Y] = value;
    }

    public bool IsWalkable(Cell c) => this[c] is Tile.Floor or Tile.Exit;

    /// <summary>Every cell that can be walked to from <paramref name="from"/> without entering a blocked cell.</summary>
    public HashSet<Cell> Reachable(Cell from, Func<Cell, bool> blocked)
    {
        var seen = new HashSet<Cell> { from };
        var queue = new Queue<Cell>();
        queue.Enqueue(from);
        while (queue.Count > 0)
        {
            var c = queue.Dequeue();
            foreach (var d in DirExtensions.All)
            {
                var n = c.Step(d);
                if (IsWalkable(n) && !blocked(n) && seen.Add(n)) queue.Enqueue(n);
            }
        }
        return seen;
    }

    /// <summary>Shortest walkable path between two cells, including both ends. Null if unreachable.</summary>
    public List<Cell>? FindPath(Cell from, Cell to)
    {
        if (!IsWalkable(from) || !IsWalkable(to)) return null;
        var prev = new Dictionary<Cell, Cell> { [from] = from };
        var queue = new Queue<Cell>();
        queue.Enqueue(from);
        while (queue.Count > 0)
        {
            var c = queue.Dequeue();
            if (c == to) break;
            foreach (var d in DirExtensions.All)
            {
                var n = c.Step(d);
                if (IsWalkable(n) && prev.TryAdd(n, c)) queue.Enqueue(n);
            }
        }
        if (!prev.ContainsKey(to)) return null;
        var path = new List<Cell>();
        for (var c = to; ; c = prev[c])
        {
            path.Add(c);
            if (c == from) break;
        }
        path.Reverse();
        return path;
    }
}
