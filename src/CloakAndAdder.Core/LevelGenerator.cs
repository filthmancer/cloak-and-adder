namespace CloakAndAdder.Core;

/// <summary>
/// Builds a level from the room pool: a winding main path from a room with a spawn tile to a room
/// with an exit tile, plus a few dead-end side rooms. One spawn tile in the first room and one exit
/// tile in the last become the real ones; every other spawn tile is plain floor and every other exit tile a wall. Start-only
/// rooms are only ever the first room. Rooms may be rotated to fit the doors a slot needs. Reward spots
/// are filled with intel and keycards, within the level's limits, and each keycard gets a door along the
/// main path, locked in its colour, that lies beyond it.
/// </summary>
public static class LevelGenerator
{
    /// <summary>The number of rooms a level of a run is expected to have.</summary>
    public static int StandardRooms(int levelNumber) => 3 + levelNumber;

    /// <summary>A level of exactly <paramref name="rooms"/> rooms (2 or more), a quarter of them on side branches.</summary>
    public static Level GenerateSized(RoomPool pool, int seed, int rooms, int intel = 0, IReadOnlyCollection<string>? avoid = null) =>
        Generate(pool, seed, rooms - rooms / 4, intel, avoid, rooms / 4);

    /// <summary>A two-word name for the facility a run breaks into.</summary>
    public static string FacilityName(Random rng) => $"{NameFirsts[rng.Next(NameFirsts.Length)]} {NameSeconds[rng.Next(NameSeconds.Length)]}";

    private static readonly string[] NameFirsts =
    {
        "Hollow", "Silent", "Iron", "Pale", "Crimson", "Frozen", "Black", "Amber", "Broken", "Obsidian",
        "Sleeping", "Burning", "Glass", "Sunken", "Ashen", "Cobalt", "Feral", "Winter", "Blind", "Scarlet",
    };

    private static readonly string[] NameSeconds =
    {
        "Gideon", "Jericho", "Babel", "Lazarus", "Orchard", "Cradle", "Anvil", "Meridian", "Sanctum", "Citadel",
        "Harbour", "Reliquary", "Nimrod", "Solomon", "Vigil", "Lantern", "Bastion", "Tabernacle", "Cain", "Spire",
    };

    /// <param name="intel">How much intel the level holds: reward spots first, then topped up at random.</param>
    /// <param name="avoid">Room ids to leave out where another room fits, such as those earlier levels of a run used.</param>
    public static Level Generate(RoomPool pool, int seed, int mainPathRooms, int intel = 0, IReadOnlyCollection<string>? avoid = null, int? branches = null)
    {
        avoid ??= Array.Empty<string>();
        var rng = new Random(seed);
        mainPathRooms = Math.Max(2, mainPathRooms);

        // 1. Lay out room slots on a coarse grid. The start and exit rooms are chosen first, evenly among the
        // rooms that can be them, and the path is walked again until it reaches each through a side it has a
        // door on, so a room with doors on few sides is still picked as often as any other.
        var startRoom = ChooseEnd(pool, rng, 'S', avoid);
        var exitRoom = ChooseEnd(pool, rng, 'X', avoid);
        List<Cell> path = WalkPath(rng, mainPathRooms);
        for (int tries = 0; tries < 50 && !(HasSide(startRoom, path[0], path[1]) && HasSide(exitRoom, path[^1], path[^2])); tries++)
            path = WalkPath(rng, mainPathRooms);
        var prefer = new Dictionary<Cell, string?> { [path[0]] = startRoom?.Id, [path[^1]] = exitRoom?.Id };
        var doors = new Dictionary<Cell, HashSet<Dir>>();
        foreach (var c in path) doors[c] = new();
        // The first room must have a spawn tile and the last an exit tile.
        var needs = new Dictionary<Cell, char> { [path[0]] = 'S', [path[^1]] = 'X' };
        for (int i = 0; i + 1 < path.Count; i++) Connect(doors, path[i], path[i + 1]);

        for (int i = 0; i < (branches ?? mainPathRooms / 3); i++)
        {
            // Off any path room but the two ends that still has a free side, so the level gets every room asked for.
            var free = path.Skip(1).SkipLast(1).SelectMany(from => DirExtensions.All.Select(d => (From: from, Side: from.Step(d))))
                .Where(b => !doors.ContainsKey(b.Side)).ToList();
            if (free.Count == 0) break;
            var (at, side) = free[rng.Next(free.Count)];
            doors[side] = new();
            Connect(doors, at, side);
        }

        // 2. Pick a room template for every slot and stamp it.
        int minX = doors.Keys.Min(c => c.X), minY = doors.Keys.Min(c => c.Y);
        int maxX = doors.Keys.Max(c => c.X), maxY = doors.Keys.Max(c => c.Y);
        // Neighbouring rooms overlap by one cell, so they share a single wall with the door in it.
        const int strideX = Level.RoomStrideX, strideY = Level.RoomStrideY;
        var level = new Level((maxX - minX + 1) * strideX + 1, (maxY - minY + 1) * strideY + 1) { Seed = seed };

        var used = new HashSet<string>();
        var picked = new Dictionary<Cell, RoomDef>();
        // The exit and start rooms go first, so their neighbours fit their doors rather than the other way round.
        var slots = doors.Keys.OrderBy(c => c == path[^1] ? 0 : c == path[0] ? 1 : 2).ThenBy(c => c.Y).ThenBy(c => c.X).ToList();
        foreach (var slot in slots)
        {
            picked[slot] = PickRoom(pool, rng, needs.GetValueOrDefault(slot, '.'), slot, doors[slot], picked, used, avoid, prefer.GetValueOrDefault(slot));
            used.Add(picked[slot].Id);
        }

        // Where two rooms meet, every door slot they both have is open, unless the doorway ends up locked.
        var doorAt = new Dictionary<(Cell Slot, Dir Side), int[]>();
        foreach (var slot in slots)
            foreach (var side in doors[slot].Where(d => d is Dir.E or Dir.S).OrderBy(d => d))
            {
                var other = slot.Step(side);
                var shared = picked[slot].SlotsOn(side).Intersect(picked[other].SlotsOn(side.Opposite())).OrderBy(i => i).ToArray();
                if (shared.Length == 0) shared = new[] { RoomDef.MiddleOf(side) };
                doorAt[(slot, side)] = shared;
                doorAt[(other, side.Opposite())] = shared;
            }

        var origins = new Dictionary<Cell, Cell>();
        var pendingGuards = new List<(GuardDef def, Cell origin)>();
        var marks = new Dictionary<Cell, List<(char Mark, Cell At)>>();
        foreach (var slot in slots)
        {
            var room = picked[slot];
            var origin = new Cell((slot.X - minX) * strideX, (slot.Y - minY) * strideY);
            origins[slot] = origin;
            marks[slot] = Stamp(level, room, origin, doors[slot].SelectMany(d => doorAt[(slot, d)].Select(i => RoomDef.EdgeCell(d, i))).ToHashSet());
            pendingGuards.AddRange(room.Guards.Select(g => (g, origin)));
        }

        // One of the first room's spawn tiles and one of the last room's exit tiles are the real ones.
        var spawns = marks[path[0]].Where(m => m.Mark == 'S').Select(m => m.At).ToList();
        var exits = marks[path[^1]].Where(m => m.Mark == 'X').Select(m => m.At).ToList();
        level.Spawn = spawns[rng.Next(spawns.Count)];
        level[exits[rng.Next(exits.Count)]] = Tile.Exit;
        WallUnusedExits(level, marks.Values.SelectMany(m => m));

        // 3. Fill reward spots with intel and keycards, then lock a door beyond each keycard.
        var doorways = Enumerable.Range(0, path.Count - 1).Select(i =>
        {
            var side = DirExtensions.Between(path[i], path[i + 1]);
            return doorAt[(path[i], side)].Select(slot => origins[path[i]] + RoomDef.EdgeCell(side, slot)).ToList();
        }).ToList();
        PlaceRewards(level, rng, doorways, Math.Min(Level.MaxKeycards(slots.Count), Level.KeyColors), intel);

        // 4. Turn guard waypoints into walkable patrol cycles.
        foreach (var (def, origin) in pendingGuards)
        {
            var spawn = BuildRoute(level, def, origin);
            if (spawn != null) level.Guards.Add(spawn);
        }

        // 5. Scatter intel on free floor until there are as many as asked for.
        TopUpIntel(level, rng, intel);

        // 6. A briefcase wherever one fits, making up for any intel it took the spot of. Then the objectives:
        // all those the level allows.
        PlaceBriefcase(level, rng);
        TopUpIntel(level, rng, intel);
        level.Objectives = ObjectivesFor(level);

        // 7. Rations, once intel, keycards and the briefcase have their spots.
        PlaceRations(level, rng);
        return level;
    }

    /// <summary>How many rations a generated level has.</summary>
    public const int RationsPerLevel = 3;

    /// <summary>
    /// Puts <see cref="RationsPerLevel"/> rations on reward spots left over, picked at random, and makes up
    /// any shortfall on random free floor cells: floor inside a room (not a doorway) with nothing else on it.
    /// Only cells the snake can walk to from the spawn get one.
    /// </summary>
    internal static void PlaceRations(Level level, Random rng)
    {
        var reach = level.Reachable(level.Spawn, _ => false);
        var taken = new HashSet<Cell>(level.Crates.Concat(level.Buttons.Keys).Concat(level.Gates.Keys)
            .Concat(level.Keycards.Keys).Concat(level.Grates.Select(g => g.At)).Concat(level.Conveyors.Keys)
            .Concat(level.Guards.Select(g => g.Route[0])).Concat(level.Intel).Append(level.Spawn));
        if (level.Briefcase is { } briefcase) taken.Add(briefcase);
        void Place(List<Cell> free)
        {
            while (level.Rations.Count < RationsPerLevel && free.Count > 0)
            {
                int i = rng.Next(free.Count);
                level.Rations.Add(free[i]);
                taken.Add(free[i]);
                free.RemoveAt(i);
            }
        }

        // A reward spot holds its ration whatever else its cell is, as long as nothing is lying on it.
        Place(level.RewardSpots.Select(r => r.At).Distinct().Where(c => reach.Contains(c) && c != level.Spawn && c != level.Briefcase
            && !level.Intel.Contains(c) && !level.Keycards.ContainsKey(c) && !level.Crates.Contains(c)).ToList());
        Place(reach.Where(c => level[c] == Tile.Floor && !Level.IsOnRoomBorder(c) && !taken.Contains(c))
            .OrderBy(c => c.Y).ThenBy(c => c.X).ToList());
    }

    /// <summary>Reward spots the briefcase can start on: reachable, with no keycard or crate on them.</summary>
    private static List<Cell> BriefcaseSpots(Level level)
    {
        var reach = level.Reachable(level.Spawn, _ => false);
        return level.RewardSpots.Select(r => r.At)
            .Where(c => c != level.Spawn && reach.Contains(c) && !level.Keycards.ContainsKey(c) && !level.Crates.Contains(c)).ToList();
    }

    /// <summary>Puts the briefcase on a reward spot, if it has one for it: an empty one if there is one, else in place of its intel.</summary>
    private static void PlaceBriefcase(Level level, Random rng)
    {
        var spots = BriefcaseSpots(level);
        if (spots.Count == 0) return;
        var empty = spots.Where(c => !level.Intel.Contains(c)).ToList();
        if (empty.Count > 0) spots = empty;
        var at = spots[rng.Next(spots.Count)];
        level.Intel.Remove(at);
        level.Briefcase = at;
    }

    /// <summary>
    /// Every objective the level can be cleared with: collecting every intel needs intel, the briefcase needs the
    /// level to have one, and no trace (no alerts, no kills) needs guards.
    /// </summary>
    internal static List<Objective> ObjectivesFor(Level level)
    {
        var objectives = new List<Objective>();
        if (level.Intel.Count > 0) objectives.Add(Objective.CollectAllIntel);
        if (level.Briefcase != null) objectives.Add(Objective.RetrieveBriefcase);
        if (level.Guards.Count > 0) objectives.Add(Objective.NoTrace);
        return objectives;
    }

    /// <summary>
    /// Adds intel on random free floor cells until the level has <paramref name="count"/>: floor inside a room
    /// (not a doorway) with nothing else on it, not the spawn, exit or a guard's starting cell, and only in
    /// rooms that have no intel of their own.
    /// </summary>
    internal static void TopUpIntel(Level level, Random rng, int count)
    {
        if (level.Intel.Count >= count) return;
        var taken = new HashSet<Cell>(level.Crates.Concat(level.Buttons.Keys).Concat(level.Gates.Keys)
            .Concat(level.Keycards.Keys).Concat(level.RewardSpots.Select(r => r.At)).Concat(level.Grates.Select(g => g.At)).Concat(level.Conveyors.Keys)
            .Concat(level.Guards.Select(g => g.Route[0])).Concat(level.Intel).Append(level.Spawn));
        // Intel topped up earlier does not count: the briefcase can take a spot's intel after that, leaving it to make up.
        var roomsWithIntel = level.Intel.Where(c => level.RewardSpots.Any(r => r.At == c)).Select(Level.RoomOriginOf).ToHashSet();
        var free = new List<Cell>();
        for (int y = 0; y < level.Height; y++)
            for (int x = 0; x < level.Width; x++)
            {
                var c = new Cell(x, y);
                if (level[c] == Tile.Floor && !Level.IsOnRoomBorder(c) && !taken.Contains(c) && !roomsWithIntel.Contains(Level.RoomOriginOf(c))) free.Add(c);
            }
        while (level.Intel.Count < count && free.Count > 0)
        {
            int i = rng.Next(free.Count);
            level.Intel.Add(free[i]);
            free[i] = free[^1];
            free.RemoveAt(free.Count - 1);
        }
    }

    /// <summary>
    /// A level of just <paramref name="room"/>, to try it out: one slot of each side's doors is opened (a
    /// dead end, as nothing lies beyond), the snake starts on one of its spawn tiles or else in one of those
    /// doorways, and one of its exit tiles, if it has any, is the exit. No keycards or locks.
    /// </summary>
    public static Level TestRoom(RoomDef room, int seed)
    {
        var rng = new Random(seed);
        var level = new Level(RoomDef.Width, RoomDef.Height) { Seed = seed };
        var doorCells = room.Doors.Select(side => { var slots = room.SlotsOn(side); return RoomDef.EdgeCell(side, slots[rng.Next(slots.Count)]); }).ToList();
        var marks = Stamp(level, room, new Cell(0, 0), doorCells.ToHashSet());
        var spawns = marks.Where(m => m.Mark == 'S').Select(m => m.At).ToList();
        if (spawns.Count == 0) spawns = doorCells;
        if (spawns.Count == 0)
            for (int y = 1; y < RoomDef.Height - 1 && spawns.Count == 0; y++)
                for (int x = 1; x < RoomDef.Width - 1 && spawns.Count == 0; x++)
                    if (level.IsWalkable(new Cell(x, y))) spawns.Add(new Cell(x, y));
        level.Spawn = spawns.Count > 0 ? spawns[rng.Next(spawns.Count)] : new Cell(1, 1);
        var exits = marks.Where(m => m.Mark == 'X').Select(m => m.At).ToList();
        if (exits.Count > 0) level[exits[rng.Next(exits.Count)]] = Tile.Exit;
        WallUnusedExits(level, marks);
        foreach (var def in room.Guards)
            if (BuildRoute(level, def, new Cell(0, 0)) is { } guard) level.Guards.Add(guard);
        PlaceBriefcase(level, rng);
        level.Objectives = ObjectivesFor(level);
        return level;
    }

    /// <summary>Exit tiles other than the level's exit become walls, so none is left as a dead end.</summary>
    private static void WallUnusedExits(Level level, IEnumerable<(char Mark, Cell At)> marks)
    {
        foreach (var (mark, at) in marks)
            if (mark == 'X' && level[at] != Tile.Exit) level[at] = Tile.Wall;
    }

    /// <summary>A room that can start (<paramref name="need"/> 'S') or end ('X') a level, each equally likely; null if none.</summary>
    private static RoomDef? ChooseEnd(RoomPool pool, Random rng, char need, IReadOnlyCollection<string> avoid)
    {
        var rooms = pool.Rooms.Where(r => r.Tiles.Any(row => row.Contains(need)) && (need == 'S' || !r.StartOnly)).ToList();
        var fresh = rooms.Where(r => !avoid.Contains(r.Id)).ToList();
        if (fresh.Count > 0) rooms = fresh;
        return rooms.Count == 0 ? null : rooms[rng.Next(rooms.Count)];
    }

    /// <summary>Whether <paramref name="room"/>, in some placement, has a door on the side of <paramref name="slot"/> facing <paramref name="next"/>.</summary>
    private static bool HasSide(RoomDef? room, Cell slot, Cell next)
    {
        if (room is null) return true;
        var side = DirExtensions.Between(slot, next);
        return room.Variants().Any(v => v.SlotsOn(side).Count > 0);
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

    /// <summary>
    /// A room, in some rotation, with a door slot on every side the slot connects on. Next to a room
    /// that is already chosen, the two must have at least one slot in the same place. With
    /// <paramref name="need"/> 'S' or 'X', the room must also have that tile. Start-only rooms only fill
    /// the start slot (need 'S').
    /// </summary>
    private static RoomDef PickRoom(RoomPool pool, Random rng, char need, Cell slot, HashSet<Dir> needed,
        Dictionary<Cell, RoomDef> picked, HashSet<string> used, IReadOnlyCollection<string> avoid, string? prefer = null)
    {
        bool Fits(RoomDef room) => needed.All(side =>
        {
            var mine = room.SlotsOn(side);
            if (mine.Count == 0) return false;
            return !picked.TryGetValue(slot.Step(side), out var other) || mine.Intersect(other.SlotsOn(side.Opposite())).Any();
        });

        var fits = new List<RoomDef>();
        foreach (var room in pool.Rooms.Where(r => (need == '.' || r.Tiles.Any(row => row.Contains(need))) && (need == 'S' || !r.StartOnly)))
            fits.AddRange(room.Variants().Where(Fits));
        if (fits.Count == 0) return RoomPool.Fallback(need);
        // The room chosen for this slot, if it fits.
        if (prefer != null && fits.Any(r => r.Id == prefer)) fits = fits.Where(r => r.Id == prefer).ToList();
        // Rooms not yet in this level, nor in those to avoid; failing that, not yet in this level.
        var fresh = fits.Where(r => !used.Contains(r.Id) && !avoid.Contains(r.Id)).ToList();
        if (fresh.Count == 0) fresh = fits.Where(r => !used.Contains(r.Id)).ToList();
        if (fresh.Count > 0) fits = fresh;
        // Each room equally likely, however many of its placements fit; then one of those placements.
        var ids = fits.Select(r => r.Id).Distinct().ToList();
        var id = ids[rng.Next(ids.Count)];
        var placements = fits.Where(r => r.Id == id).ToList();
        return placements[rng.Next(placements.Count)];
    }

    /// <summary>Copies a room into the level. Returns its spawn and exit tiles, which are stamped as floor.</summary>
    private static List<(char Mark, Cell At)> Stamp(Level level, RoomDef room, Cell origin, HashSet<Cell> doorCells)
    {
        var marks = new List<(char, Cell)>();
        for (int y = 0; y < RoomDef.Height; y++)
            for (int x = 0; x < RoomDef.Width; x++)
            {
                var local = new Cell(x, y);
                var world = origin + local;
                bool border = !RoomDef.IsInterior(local);
                if (border)
                {
                    level[world] = doorCells.Contains(local) ? Tile.Floor : Tile.Wall;
                    continue;
                }
                char ch = room[x, y];
                level[world] = ch switch
                {
                    '#' => Tile.Wall,
                    _ => Tile.Floor,
                };
                if (ch is 'S' or 'X') marks.Add((ch, world));
            }
        level.Grates.AddRange(room.Grates.Select(g => g with { At = origin + g.At }));
        foreach (var c in room.Conveyors) level.Conveyors[origin + c.At] = c with { At = origin + c.At };
        foreach (var l in room.Linked.Where(l => l.Hold)) level.Holds.Add(origin + l.At);
        foreach (var b in room.Buttons)
        {
            level.Buttons[origin + b.At] = b.Links.Select(t => origin + t).ToList();
            if (b.Timer > 0) level.ButtonTimers[origin + b.At] = b.Timer;
        }
        foreach (var g in room.Gates)
        {
            level.Gates[origin + g.At] = g.Open;
        }
        foreach (var c in room.Crates) level.Crates.Add(origin + c);
        foreach (var c in room.Breakables) level.Breakables.Add(origin + c);
        level.RewardSpots.AddRange(room.Rewards.Select(r => r with { At = origin + r.At }));
        level.Rooms.Add(new PlacedRoom(room, origin));
        return marks;
    }

    /// <summary>
    /// Decides what each reward spot holds, in a random order: one of the items it allows that the level
    /// still has room for, picked at random, or nothing. A level holds at most <paramref name="intel"/>
    /// intel and <paramref name="maxKeys"/> keycards, and a keycard only goes where some main-path door
    /// lies beyond it. Then each keycard gets its own doorway (<paramref name="doors"/>, the open cells between
    /// each pair of main-path rooms, in order from the start) that the snake can only reach after it, locked in its colour; colours go up from the start.
    /// A keycard left without a door becomes intel if its spot allows one and there is room, or nothing.
    /// </summary>
    private static void PlaceRewards(Level level, Random rng, List<List<Cell>> doors, int maxKeys, int intel)
    {
        // For each spot, the first door it lies before: the first door that, shut, still lets the snake
        // reach the spot (every door after it does too).
        var before = doors.Select(d => level.Reachable(level.Spawn, d.Contains)).ToList();
        int? FirstDoor(Cell c) { for (int i = 0; i < doors.Count; i++) if (before[i].Contains(c)) return i; return null; }

        var keys = new List<(Cell At, RewardDef Spot, int First)>();
        int intelCount = 0;
        foreach (var spot in level.RewardSpots.OrderBy(_ => rng.Next()))
        {
            int? first = FirstDoor(spot.At);
            var options = spot.Options.Where(item => item switch
            {
                RewardItem.Intel => intelCount < intel,
                RewardItem.Keycard => keys.Count < maxKeys && first != null,
                _ => false,
            }).ToList();
            if (options.Count == 0) continue;
            if (options[rng.Next(options.Count)] == RewardItem.Intel) { level.Intel.Add(spot.At); intelCount++; }
            else keys.Add((spot.At, spot, first!.Value));
        }

        // Keys with the fewest doors to choose from pick first, so every key that can have a door gets one.
        var lockedBy = new Dictionary<int, Cell>();
        foreach (var key in keys.OrderByDescending(k => k.First).ThenBy(_ => rng.Next()))
        {
            var free = Enumerable.Range(key.First, doors.Count - key.First).Where(i => !lockedBy.ContainsKey(i)).ToList();
            if (free.Count > 0) { lockedBy[free[rng.Next(free.Count)]] = key.At; continue; }
            if (key.Spot.Options.Contains(RewardItem.Intel) && intelCount < intel) { level.Intel.Add(key.At); intelCount++; }
        }
        int color = 0;
        foreach (var (door, key) in lockedBy.OrderBy(d => d.Key))
        {
            // A locked doorway is only one or two of its openings wide; the rest are walled up. Any one of them
            // will do: the room check has every door slot lead to every keycard spot and other side.
            var cells = doors[door].OrderBy(_ => rng.Next()).ToList();
            int open = rng.Next(1, Math.Min(2, cells.Count) + 1);
            foreach (var cell in cells.Take(open)) level.LockedDoors[cell] = color;
            foreach (var cell in cells.Skip(open)) level[cell] = Tile.Wall;
            level.Keycards[key] = color++;
        }
    }

    private static GuardSpawn? BuildRoute(Level level, GuardDef def, Cell origin)
    {
        var points = new List<(Cell Cell, int Wait, Cell Look, Cell Back)>();
        for (int i = 0; i < def.Path.Count; i++)
        {
            var c = origin + def.Path[i];
            if (level.IsWalkable(c)) points.Add((c, def.Waits[i], def.Looks[i], def.BackLooks[i]));
        }
        if (points.Count == 0) return null;

        // A guard looks the way of the waypoint it last reached, so every cell on a leg takes the look
        // of the waypoint the leg sets off from.
        var route = new List<Cell> { points[0].Cell };
        var waits = new List<int> { points[0].Wait };
        var looks = new List<Cell> { points[0].Look };
        // For each route cell: the waypoint it is, or else the waypoint its leg heads for.
        var point = new List<int> { 0 };
        var isPoint = new List<bool> { true };
        int last = 0;
        for (int i = 1; i < points.Count; i++)
        {
            var leg = level.FindPath(route[^1], points[i].Cell);
            if (leg == null) continue;
            var from = points[last].Look;
            last = i;
            // A waypoint on the same cell as the one before is one more stop there, with no walk between.
            foreach (var c in leg.Count == 1 ? leg : leg.Skip(1))
            {
                route.Add(c);
                waits.Add(0);
                looks.Add(from);
                point.Add(i);
                isPoint.Add(false);
            }
            waits[^1] = points[i].Wait;
            looks[^1] = points[i].Look;
            isPoint[^1] = true;
        }

        if (route.Count > 1)
        {
            var back = level.FindPath(route[^1], route[0]);
            if (back != null)
            {
                // Looping: walk from the last waypoint back to the first (nothing to add if they share a cell).
                foreach (var c in back.Skip(1).Take(back.Count - 2))
                {
                    route.Add(c);
                    waits.Add(0);
                    looks.Add(points[last].Look);
                    isPoint.Add(false);
                }
            }
            else
            {
                // No way back to the first waypoint: walk to the end, then retrace, pausing at the same waypoints. On the way back
                // waypoints use their back looks, and a leg sets off from the waypoint it led to on the way out
                // (the far end has just the one look).
                Cell Back(int p) => p == last ? points[p].Look : points[p].Back;
                for (int i = route.Count - 2; i >= 1; i--)
                {
                    route.Add(route[i]);
                    waits.Add(waits[i]);
                    looks.Add(Back(point[i]));
                    isPoint.Add(isPoint[i]);
                }
            }
        }
        return new GuardSpawn(route, waits, looks, def.IsTank, isPoint);
    }
}
