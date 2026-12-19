namespace CloakAndAdder.Core;

/// <summary>
/// Builds a level from the room pool: a winding main path from a start room to an exit room,
/// plus a few dead-end side rooms. Rooms may be rotated to fit the doors a slot needs.
/// </summary>
public static class LevelGenerator
{
    public static Level Generate(RoomPool pool, int seed, int mainPathRooms)
    {
        var rng = new Random(seed);
        mainPathRooms = Math.Max(2, mainPathRooms);

        // 1. Lay out room slots on a coarse grid.
        var path = WalkPath(rng, mainPathRooms);
        var doors = new Dictionary<Cell, HashSet<Dir>>();
        var types = new Dictionary<Cell, RoomType>();
        foreach (var c in path) { doors[c] = new(); types[c] = RoomType.Normal; }
        types[path[0]] = RoomType.Start;
        types[path[^1]] = RoomType.Exit;
        for (int i = 0; i + 1 < path.Count; i++) Connect(doors, path[i], path[i + 1]);

        int branches = path.Count > 2 ? mainPathRooms / 3 : 0;
        for (int i = 0; i < branches; i++)
        {
            var from = path[rng.Next(1, path.Count - 1)];
            var free = DirExtensions.All.Select(from.Step).Where(n => !doors.ContainsKey(n)).ToList();
            if (free.Count == 0) continue;
            var side = free[rng.Next(free.Count)];
            doors[side] = new();
            types[side] = RoomType.Normal;
            Connect(doors, from, side);
        }

        // 2. Pick a room template for every slot and stamp it.
        int minX = doors.Keys.Min(c => c.X), minY = doors.Keys.Min(c => c.Y);
        int maxX = doors.Keys.Max(c => c.X), maxY = doors.Keys.Max(c => c.Y);
        const int n = RoomDef.Size;
        var level = new Level((maxX - minX + 1) * n, (maxY - minY + 1) * n) { Seed = seed };

        var used = new HashSet<string>();
        var pendingGuards = new List<(GuardDef def, Cell origin)>();
        foreach (var slot in doors.Keys.OrderBy(c => c.Y).ThenBy(c => c.X))
        {
            var room = PickRoom(pool, rng, types[slot], doors[slot], used);
            used.Add(room.Id);
            var origin = new Cell((slot.X - minX) * n, (slot.Y - minY) * n);
            Stamp(level, room, origin, doors[slot]);
            pendingGuards.AddRange(room.Guards.Select(g => (g, origin)));
        }

        // 3. Turn guard waypoints into walkable patrol cycles.
        foreach (var (def, origin) in pendingGuards)
        {
            var spawn = BuildRoute(level, def, origin);
            if (spawn != null) level.Guards.Add(spawn);
        }
        return level;
    }

    private static List<Cell> WalkPath(Random rng, int count)
    {
        while (true)
        {
            var path = new List<Cell> { new(0, 0) };
            var taken = new HashSet<Cell> { path[0] };
            while (path.Count < count)
            {
                var options = DirExtensions.All.Select(path[^1].Step).Where(c => !taken.Contains(c)).ToList();
                if (options.Count == 0) break;
                var next = options[rng.Next(options.Count)];
                path.Add(next);
                taken.Add(next);
            }
            if (path.Count == count) return path;
        }
    }

    private static void Connect(Dictionary<Cell, HashSet<Dir>> doors, Cell a, Cell b)
    {
        var d = DirExtensions.Between(a, b);
        doors[a].Add(d);
        doors[b].Add(d.Opposite());
    }

    private static RoomDef PickRoom(RoomPool pool, Random rng, RoomType type, HashSet<Dir> needed, HashSet<string> used)
    {
        var fits = new List<RoomDef>();
        foreach (var room in pool.Rooms.Where(r => r.Type == type))
            for (int turns = 0; turns < 4; turns++)
            {
                var rotated = room.Rotated(turns);
                if (needed.IsSubsetOf(rotated.Doors)) fits.Add(rotated);
            }
        if (fits.Count == 0) return RoomPool.Fallback(type);
        var fresh = fits.Where(r => !used.Contains(r.Id)).ToList();
        if (fresh.Count > 0) fits = fresh;
        return fits[rng.Next(fits.Count)];
    }

    private static void Stamp(Level level, RoomDef room, Cell origin, HashSet<Dir> open)
    {
        const int n = RoomDef.Size;
        var doorCells = open.Select(RoomDef.DoorCell).ToHashSet();
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                var local = new Cell(x, y);
                var world = origin + local;
                bool border = x == 0 || y == 0 || x == n - 1 || y == n - 1;
                if (border)
                {
                    level[world] = doorCells.Contains(local) ? Tile.Floor : Tile.Wall;
                    continue;
                }
                char ch = room[x, y];
                level[world] = ch switch
                {
                    '#' => Tile.Wall,
                    'X' when room.Type == RoomType.Exit => Tile.Exit,
                    _ => Tile.Floor,
                };
                if (ch == 'S' && room.Type == RoomType.Start) level.Spawn = world;
                if (ch == 'k') level.Pickups.Add(world);
            }
        level.Rooms.Add(new PlacedRoom(room, origin));
    }

    private static GuardSpawn? BuildRoute(Level level, GuardDef def, Cell origin)
    {
        var points = new List<(Cell Cell, int Wait)>();
        for (int i = 0; i < def.Path.Count; i++)
        {
            var c = origin + def.Path[i];
            if (level.IsWalkable(c)) points.Add((c, def.Waits[i]));
        }
        if (points.Count == 0) return null;

        var route = new List<Cell> { points[0].Cell };
        var waits = new List<int> { points[0].Wait };
        for (int i = 1; i < points.Count; i++)
        {
            var leg = level.FindPath(route[^1], points[i].Cell);
            if (leg == null) continue;
            foreach (var c in leg.Skip(1))
            {
                route.Add(c);
                waits.Add(0);
            }
            waits[^1] = points[i].Wait;
        }

        if (route.Count > 1)
        {
            var back = def.Loop ? level.FindPath(route[^1], route[0]) : null;
            if (back != null && back.Count >= 2)
            {
                foreach (var c in back.Skip(1).Take(back.Count - 2))
                {
                    route.Add(c);
                    waits.Add(0);
                }
            }
            else
            {
                // Back and forth: walk to the end, then retrace, pausing at the same waypoints.
                for (int i = route.Count - 2; i >= 1; i--)
                {
                    route.Add(route[i]);
                    waits.Add(waits[i]);
                }
            }
        }
        return new GuardSpawn(route, waits, def.Facing, def.Spin, def.Speed);
    }
}
