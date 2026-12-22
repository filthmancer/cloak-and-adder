namespace CloakAndAdder.Core;

/// <summary>Points for clearing a level quickly, or against it for dawdling: moves (waits included) against par.</summary>
public static class MoveScore
{
    /// <summary>
    /// The most moves, as a percentage of par, that earn +100, +75 and so on down to -75, in steps of 25.
    /// Anything slower is -100. These are the numbers to tune.
    /// </summary>
    private static readonly int[] Bands = { 110, 125, 140, 160, 180, 200, 230, 260 };

    public static int Points(int moves, int par)
    {
        int band = Array.FindIndex(Bands, b => moves * 100 <= par * b);
        return 100 - 25 * (band < 0 ? Bands.Length : band);
    }

    /// <summary>
    /// A shortest route from the spawn to the exit by way of every keycard and whatever the objective asks for,
    /// nearest first. Guards, crates, doors and grates are ignored, so real play takes somewhat longer.
    /// </summary>
    public static int Par(Level level)
    {
        var targets = level.Keycards.Keys.ToList();
        if (level.Objective == Objective.CollectAllCoins) targets.AddRange(level.Coins);
        if (level.Objective == Objective.EatAllGuards) targets.AddRange(level.Guards.Select(g => g.Route[0]));

        var at = level.Spawn;
        int par = 0;
        while (targets.Count > 0)
        {
            var (next, path) = targets.Select(t => (t, level.FindPath(at, t))).MinBy(p => p.Item2?.Count ?? int.MaxValue);
            targets.Remove(next);
            if (path is null) continue;
            par += path.Count - 1;
            at = next;
        }
        for (int y = 0; y < level.Height; y++)
            for (int x = 0; x < level.Width; x++)
                if (level[new Cell(x, y)] == Tile.Exit && level.FindPath(at, new Cell(x, y)) is { } exit)
                    return par + exit.Count - 1;
        return par;
    }
}
