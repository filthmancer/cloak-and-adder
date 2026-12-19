namespace CloakAndAdder.Core;

public enum Tile : byte { Void, Wall, Floor, Exit }

/// <summary>
/// A guard placed in a level. <see cref="Route"/> is a closed cycle of adjacent cells and
/// <see cref="Waits"/> the turns to stand at each of them before moving on.
/// </summary>
public sealed record GuardSpawn(IReadOnlyList<Cell> Route, IReadOnlyList<int> Waits, Dir Facing, int Spin, int Speed);

public sealed record PlacedRoom(RoomDef Room, Cell Origin);

/// <summary>A generated level: rooms stamped onto one tile grid.</summary>
public sealed class Level
{
    private readonly Tile[,] _tiles;

    public int Width { get; }
    public int Height { get; }
    public int Seed { get; init; }
    public Cell Spawn { get; set; }
    public List<PlacedRoom> Rooms { get; } = new();
    public List<GuardSpawn> Guards { get; } = new();
    public HashSet<Cell> Pickups { get; } = new();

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
