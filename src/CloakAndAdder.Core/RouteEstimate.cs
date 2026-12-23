namespace CloakAndAdder.Core;

/// <summary>
/// A quick guess at the fewest moves that finish a level's objectives and reach the exit, walking its tiles.
/// Keycards and the buttons of shut doors are optional stops, and a door counts as open once everything it needs
/// has been visited. Guards, grates, crate pushing, powerups and not turning back are all left out, and the order
/// of stops is a good one rather than the best, so it is only ever used to loosen a limit.
/// </summary>
public static class RouteEstimate
{
    private const int NoRoute = 1_000_000;
    /// <summary>Stands for a door nothing visited can open.</summary>
    private const ulong Never = 1UL << 63;

    /// <summary>The estimate, or null if no route was found.</summary>
    public static int? Moves(Level level)
    {
        var targets = new List<Cell>();
        if (level.Objectives.Contains(Objective.CollectAllIntel)) targets.AddRange(level.Intel);
        if (level.Objectives.Contains(Objective.RetrieveBriefcase) && level.Briefcase is { } briefcase) targets.Add(briefcase);
        if (level.Objectives.Contains(Objective.EatAllGuards)) targets.AddRange(level.Guards.Where(g => !g.IsTank).Select(g => g.Route[0]));
        targets = targets.Distinct().ToList();

        int w = level.Width, h = level.Height;
        int At(Cell c) => c.Y * w + c.X;

        // The stops that open something, each with its own bit, and what every closed door needs.
        var openers = new List<Cell>();
        var colorBits = new Dictionary<int, ulong>();
        foreach (var (cell, color) in level.Keycards)
        {
            colorBits[color] = 1UL << openers.Count;
            openers.Add(cell);
        }
        var shut = level.Gates.Where(g => !g.Value).Select(g => g.Key).ToList();
        var buttonBits = new List<(ulong Bit, IReadOnlyList<Cell> Feeds)>();
        foreach (var (cell, feeds) in level.Buttons)
            if (feeds.Any(shut.Contains))
            {
                buttonBits.Add((1UL << openers.Count, feeds));
                openers.Add(cell);
            }
        var doors = new List<(int Cell, ulong Need)>();
        foreach (var (cell, color) in level.LockedDoors) doors.Add((At(cell), colorBits.GetValueOrDefault(color, Never)));
        foreach (var gate in shut)
        {
            ulong need = buttonBits.Where(b => b.Feeds.Contains(gate)).Aggregate(0UL, (all, b) => all | b.Bit);
            doors.Add((At(gate), need == 0 ? Never : need));
        }
        // The bits run out past this: far more than any level of a run holds.
        if (openers.Count > 62 || doors.Count > 128) return null;

        // Stop 0 is the start, then the targets, then the openers.
        var stops = new List<Cell> { level.Spawn };
        stops.AddRange(targets);
        stops.AddRange(openers);
        int count = stops.Count;
        var grant = new ulong[count];
        for (int i = 0; i < openers.Count; i++) grant[1 + targets.Count + i] = 1UL << i;

        var floor = new bool[w * h];
        var exit = new bool[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var c = new Cell(x, y);
                floor[At(c)] = level.IsWalkable(c) && !level.Crates.Contains(c);
                exit[At(c)] = level[c] == Tile.Exit;
            }

        // Walking distances from a stop to every stop, and last to the exit, with the doors these grants open.
        var cache = new Dictionary<(ulong, ulong, int), int[]>();
        var queue = new int[w * h];
        var dist = new int[w * h];
        var open = new bool[w * h];
        int[] Row(ulong granted, int from)
        {
            ulong lo = 0, hi = 0;
            for (int k = 0; k < doors.Count; k++)
                if ((granted & doors[k].Need) == doors[k].Need)
                {
                    if (k < 64) lo |= 1UL << k;
                    else hi |= 1UL << (k - 64);
                }
            if (cache.TryGetValue((lo, hi, from), out var row)) return row;

            Array.Copy(floor, open, open.Length);
            foreach (var door in doors)
                if ((granted & door.Need) != door.Need) open[door.Cell] = false;
            Array.Fill(dist, -1);
            int head = 0, tail = 0, toExit = NoRoute;
            dist[At(stops[from])] = 0;
            queue[tail++] = At(stops[from]);
            void Visit(int next, int previous)
            {
                if (dist[next] >= 0 || !open[next]) return;
                dist[next] = dist[previous] + 1;
                queue[tail++] = next;
            }
            while (head < tail)
            {
                int c = queue[head++];
                // Stepping on an exit ends the level, so no route goes through one.
                if (exit[c])
                {
                    toExit = Math.Min(toExit, dist[c]);
                    continue;
                }
                int x = c % w, y = c / w;
                if (x > 0) Visit(c - 1, c);
                if (x < w - 1) Visit(c + 1, c);
                if (y > 0) Visit(c - w, c);
                if (y < h - 1) Visit(c + w, c);
            }
            row = new int[count + 1];
            for (int j = 0; j < count; j++)
            {
                int d = dist[At(stops[j])];
                row[j] = d < 0 ? NoRoute : d;
            }
            row[count] = toExit;
            return cache[(lo, hi, from)] = row;
        }

        // The moves to visit the stops in this order and leave, if that takes in every target.
        int Length(List<int> order)
        {
            ulong granted = 0;
            int at = 0, total = 0, reached = 0;
            foreach (int stop in order)
            {
                total += Row(granted, at)[stop];
                if (total >= NoRoute) return NoRoute;
                granted |= grant[stop];
                at = stop;
                if (stop <= targets.Count) reached++;
            }
            return reached < targets.Count ? NoRoute : Math.Min(NoRoute, total + Row(granted, at)[count]);
        }

        // Start with the nearest stop each time, until every target is in and the exit is open.
        var left = Enumerable.Range(1, count - 1).ToList();
        var order = new List<int>();
        ulong held = 0;
        for (int at = 0, wanted = targets.Count; left.Count > 0 && (wanted > 0 || Row(held, at)[count] >= NoRoute);)
        {
            var row = Row(held, at);
            int next = left.MinBy(j => row[j]);
            if (row[next] >= NoRoute) break;
            order.Add(next);
            left.Remove(next);
            held |= grant[next];
            at = next;
            if (next <= targets.Count) wanted--;
        }
        int best = Length(order);
        if (best >= NoRoute) return null;

        // Then drop openers that are not needed, and move single stops or reverse runs while that shortens it.
        var trial = new List<int>(count);
        for (bool improved = true; improved;)
        {
            improved = false;
            for (int i = order.Count - 1; i >= 0; i--)
            {
                if (order[i] <= targets.Count) continue;
                trial.Clear();
                trial.AddRange(order);
                trial.RemoveAt(i);
                int length = Length(trial);
                if (length > best || length >= NoRoute) continue;
                improved |= length < best;
                best = length;
                order.RemoveAt(i);
            }
            bool Take()
            {
                int length = Length(trial);
                if (length >= best) return false;
                order.Clear();
                order.AddRange(trial);
                best = length;
                return true;
            }
            for (int i = 0; i < order.Count; i++)
                for (int j = 0; j < order.Count; j++)
                {
                    if (i == j) continue;
                    trial.Clear();
                    trial.AddRange(order);
                    int stop = trial[i];
                    trial.RemoveAt(i);
                    trial.Insert(j, stop);
                    improved |= Take();
                    if (j <= i + 1) continue;
                    trial.Clear();
                    trial.AddRange(order);
                    trial.Reverse(i, j - i + 1);
                    improved |= Take();
                }
        }
        return best;
    }
}
