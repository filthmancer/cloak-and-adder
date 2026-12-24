namespace CloakAndAdder.Core.Hex;

/// <summary>The prototype's one room, closed all round: the hex grid's <see cref="Level"/>.</summary>
public sealed class HexRoom
{
    /// <summary># wall, c cover, S the snake's head, g the guard, 1 to 6 the corners of its patrol, in order.</summary>
    private static readonly string[] Map =
    {
        "#########",
        "#g.....1#",
        "#..cc...#",
        "#...c...#",
        "#.......#",
        "#3....2.#",
        "#..ccc..#",
        "#.......#",
        "#.c...c.#",
        "#4c..cc5#",
        "#.......#",
        "#...S...#",
        "#########",
    };

    private readonly List<HexCell> _patrol = new();

    public int Columns => Map[0].Length;
    public int Rows => Map.Length;
    public HexCell SnakeStart { get; }
    public HexCell GuardStart { get; }
    public IReadOnlyList<HexCell> Patrol => _patrol;

    public HexRoom()
    {
        var corners = new SortedDictionary<char, HexCell>();
        foreach (var c in Cells)
        {
            char m = At(c);
            if (m == 'S') SnakeStart = c;
            else if (m == 'g') GuardStart = c;
            else if (char.IsDigit(m)) corners[m] = c;
        }
        _patrol.AddRange(corners.Values);
    }

    public IEnumerable<HexCell> Cells =>
        from r in Enumerable.Range(0, Rows) from c in Enumerable.Range(0, Columns) select new HexCell(c, r);

    private char At(HexCell c) => c.Row >= 0 && c.Row < Rows && c.Col >= 0 && c.Col < Columns ? Map[c.Row][c.Col] : '#';
    public bool IsWall(HexCell c) => At(c) == '#';
    public bool IsCover(HexCell c) => At(c) == 'c';
    /// <summary>Walls and cover both block movement and sight.</summary>
    public bool IsOpen(HexCell c) => !IsWall(c) && !IsCover(c);

    /// <summary>The first step of a shortest way from one cell to another, if there is one.</summary>
    public HexCell? NextStep(HexCell start, HexCell target)
    {
        if (start == target || !IsOpen(target)) return null;
        var from = new Dictionary<HexCell, HexCell> { [start] = start };
        var queue = new Queue<HexCell>();
        queue.Enqueue(start);
        while (queue.TryDequeue(out var c))
            foreach (var d in HexDirExtensions.All)
            {
                var n = c.Step(d);
                if (!IsOpen(n) || !from.TryAdd(n, c)) continue;
                if (n == target)
                {
                    while (from[n] != start) n = from[n];
                    return n;
                }
                queue.Enqueue(n);
            }
        return null;
    }
}
