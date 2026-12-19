namespace CloakAndAdder.Core;

public enum GameStatus { Playing, Caught, Trapped, Burned, Escaped }

public sealed class GameConfig
{
    /// <summary>Segments in the snake at full length, head included.</summary>
    public int SnakeLength { get; set; } = 3;
    /// <summary>Turns between quarter-turns for a standing guard that spins.</summary>
    public int SpinInterval { get; set; } = 8;
    /// <summary>Turns a guard stays stunned after walking into the snake's tail.</summary>
    public int StunTurns { get; set; } = 20;
    /// <summary>Ticks that pass for each snake move. Guard and grate times are in ticks.</summary>
    public int TicksPerMove { get; set; } = 4;
    /// <summary>Tail segments lost each time a lit fire grate burns the snake.</summary>
    public int GrateDamage { get; set; } = 1;
    /// <summary>
    /// For the front end: when true, the world only moves when the snake does. When false, call
    /// <see cref="Game.Advance"/> every beat whether the snake moves or not.
    /// </summary>
    public bool TurnBased { get; set; } = true;
}

public sealed class Guard
{
    public IReadOnlyList<Cell> Route { get; }
    public int RouteIndex { get; internal set; }
    public Dir Facing { get; internal set; }
    public IReadOnlyList<int> Waits { get; }
    public int Spin { get; }
    /// <summary>Turns it takes to walk one cell.</summary>
    public int Speed { get; }
    /// <summary>How many cells ahead it sees.</summary>
    public int Sight { get; }
    internal int SpinClock;
    internal int StepClock;
    /// <summary>Turns left before a stunned guard recovers. A stunned guard neither moves nor sees.</summary>
    public int Stunned { get; internal set; }
    public Cell Position => Route[RouteIndex];
    /// <summary>Origin of the room this guard patrols. It only acts while the snake is in that room.</summary>
    public Cell Room { get; }

    internal Guard(GuardSpawn spawn)
    {
        Route = spawn.Route;
        Room = Level.RoomOriginOf(Route[0]);
        Waits = spawn.Waits;
        Spin = spawn.Spin;
        Speed = Math.Max(1, spawn.Speed);
        Sight = Math.Max(1, spawn.Sight);
        Facing = Route.Count > 1 ? DirExtensions.Between(Route[0], Route[1]) : spawn.Facing;
    }
}

/// <summary>
/// The whole simulation, free of any rendering or input code.
/// Rules: the snake moves one cell per input, never backwards and never onto its own body.
/// Guards only detect the head. A guard that walks into the tail is stunned. Moving the head into a
/// guard from its side or back eats it and grows the snake; from the front, the snake is caught.
/// The tail is also the snake's health: a lit fire grate under any segment burns tail segments off,
/// and losing the last one ends the run.
/// Only the room the snake is in is awake: guards and fire grates elsewhere hold still until it enters.
/// Picking up a keycard opens the locked doors of its colour. Reaching the exit tile wins the level.
/// </summary>
public sealed class Game
{
    private readonly List<Cell> _snake = new();
    private readonly HashSet<Cell> _vision = new();
    private readonly Dictionary<Cell, int> _roomTurns = new();

    public Level Level { get; }
    public GameConfig Config { get; }
    public GameStatus Status { get; private set; } = GameStatus.Playing;
    public IReadOnlyList<Cell> Snake => _snake;
    public Cell Head => _snake[0];
    public Dir Heading { get; private set; } = Dir.N;
    public bool HasMoved { get; private set; }
    public int Length { get; private set; }
    public int Moves { get; private set; }
    /// <summary>Turns elapsed in the whole level.</summary>
    public int Turn { get; private set; }
    /// <summary>
    /// Origin of the room the snake is in. A doorway belongs to two rooms, so this only changes once
    /// the head is inside the next room.
    /// </summary>
    public Cell ActiveRoom { get; private set; }
    /// <summary>Turns a room has been awake for. Its guards and fire grates run on this clock.</summary>
    public int RoomTurn(Cell roomOrigin) => _roomTurns.GetValueOrDefault(roomOrigin);
    public bool IsAwake(Guard guard) => guard.Room == ActiveRoom;
    /// <summary>Colours of the keycards collected so far.</summary>
    public HashSet<int> KeysHeld { get; } = new();
    public int GuardsEaten { get; private set; }
    public int TimesBurned { get; private set; }
    public List<Guard> Guards { get; }
    /// <summary>Keycards still lying in the level, with their colour.</summary>
    public Dictionary<Cell, int> Keycards { get; }
    /// <summary>Doors that are still locked, with the colour of keycard that opens them.</summary>
    public Dictionary<Cell, int> LockedDoors { get; }
    /// <summary>Every cell a guard can currently see.</summary>
    public IReadOnlySet<Cell> Vision => _vision;
    /// <summary>The guard that spotted the snake, once caught.</summary>
    public Guard? Spotter { get; private set; }

    public Game(Level level, GameConfig? config = null)
    {
        Level = level;
        Config = config ?? new GameConfig();
        Length = Config.SnakeLength;
        _snake.Add(level.Spawn);
        ActiveRoom = Level.RoomOriginOf(level.Spawn);
        Guards = level.Guards.Select(g => new Guard(g)).ToList();
        Keycards = new Dictionary<Cell, int>(level.Keycards);
        LockedDoors = new Dictionary<Cell, int>(level.LockedDoors);
        UpdateVision();
        CheckDetection();
    }

    /// <summary>Floor that is not behind a locked door. Locked doors block movement and sight.</summary>
    public bool IsOpen(Cell c) => Level.IsWalkable(c) && !LockedDoors.ContainsKey(c);

    public bool CanMove(Dir dir)
    {
        if (Status != GameStatus.Playing) return false;
        if (HasMoved && dir == Heading.Opposite()) return false;
        var target = Head.Step(dir);
        if (!IsOpen(target)) return false;
        // The tail tip moves out of the way this turn unless the snake is still growing.
        int solid = _snake.Count < Length ? _snake.Count : _snake.Count - 1;
        for (int i = 0; i < solid; i++)
            if (_snake[i] == target) return false;
        return true;
    }

    /// <summary>
    /// Moves the snake one cell and lets the world take its beat. Returns false, changing nothing,
    /// if the move is not allowed.
    /// </summary>
    public bool TryMove(Dir dir)
    {
        if (!CanMove(dir)) return false;
        Advance(dir);
        return true;
    }

    /// <summary>One beat with the snake standing still: only the world moves.</summary>
    public void Wait() => Advance(null);

    /// <summary>
    /// One beat. Everything moves at once: the snake takes its step (if it has one), the room it is in
    /// takes <see cref="GameConfig.TicksPerMove"/> ticks, and only then is the result judged. So stepping
    /// into a cell a guard is looking at, on the beat it looks away, is safe, and so is stepping onto a
    /// grate on the beat it goes out.
    /// </summary>
    public void Advance(Dir? dir)
    {
        if (Status != GameStatus.Playing) return;
        if (dir is { } d && CanMove(d)) MoveSnake(d);
        for (int i = 0; i < Config.TicksPerMove; i++) TickWorld();
        UpdateVision();

        // Judge the new state as a whole. Reaching the exit gets you out before anyone can react.
        if (Level[Head] == Tile.Exit)
        {
            Status = GameStatus.Escaped;
            return;
        }
        if (CheckDetection()) return;
        ApplyGrates();
        if (Status == GameStatus.Playing && !DirExtensions.All.Any(CanMove)) Status = GameStatus.Trapped;
    }

    /// <summary>
    /// A snake step that joins the beat that has just happened, for an input that arrived a moment
    /// too late for it. The world has already taken its ticks, so only the snake moves; it is judged
    /// at once, and a lit grate burns only the cell the head has just stepped onto.
    /// Returns false, changing nothing, if the move is not allowed.
    /// </summary>
    public bool StepLate(Dir dir)
    {
        if (Status != GameStatus.Playing || !CanMove(dir)) return false;
        MoveSnake(dir);
        UpdateVision();
        if (Level[Head] == Tile.Exit)
        {
            Status = GameStatus.Escaped;
            return true;
        }
        if (CheckDetection()) return true;
        Burn(Level.Grates.Count(g => g.At == Head && IsLit(g)));
        if (Status == GameStatus.Playing && !DirExtensions.All.Any(CanMove)) Status = GameStatus.Trapped;
        return true;
    }

    private void MoveSnake(Dir dir)
    {
        // Biting a guard from its side or back eats it. Head-on, the guard wins.
        var target = Head.Step(dir);
        var bitten = Guards.FirstOrDefault(g => g.Position == target);
        if (bitten != null && dir != bitten.Facing.Opposite())
        {
            Guards.Remove(bitten);
            GuardsEaten++;
            Length++;
        }

        _snake.Insert(0, target);
        if (_snake.Count > Length) _snake.RemoveAt(_snake.Count - 1);
        Heading = dir;
        HasMoved = true;
        Moves++;
        // Entering a room wakes it for this beat; the room left behind goes to sleep.
        if (!Level.IsOnRoomBorder(Head)) ActiveRoom = Level.RoomOriginOf(Head);

        if (Keycards.Remove(Head, out int color))
        {
            // A keycard opens every door of its colour straight away.
            KeysHeld.Add(color);
            foreach (var door in LockedDoors.Where(d => d.Value == color).Select(d => d.Key).ToList())
                LockedDoors.Remove(door);
        }
    }

    /// <summary>One tick of the room the snake is in: its guards step and turn, and its grates cycle.</summary>
    private void TickWorld()
    {
        Turn++;
        _roomTurns[ActiveRoom] = RoomTurn(ActiveRoom) + 1;
        foreach (var g in Guards)
        {
            if (!IsAwake(g)) continue;
            if (g.Stunned > 0)
            {
                g.Stunned--;
                continue;
            }
            if (g.Route.Count > 1)
            {
                // Stand for this cell's wait, then spend Speed ticks walking to the next one.
                if (++g.StepClock < g.Speed + g.Waits[g.RouteIndex]) continue;
                g.StepClock = 0;

                // Walking into the snake's body stuns the guard where it stands.
                var step = g.Route[(g.RouteIndex + 1) % g.Route.Count];
                if (_snake.IndexOf(step) > 0)
                {
                    g.Stunned = Config.StunTurns;
                    continue;
                }
                g.RouteIndex = (g.RouteIndex + 1) % g.Route.Count;
                // Guards look where they are about to walk, so the cone shows their next step.
                var next = g.Route[(g.RouteIndex + 1) % g.Route.Count];
                g.Facing = DirExtensions.Between(g.Position, next);
            }
            else if (g.Spin != 0 && ++g.SpinClock >= Config.SpinInterval)
            {
                g.SpinClock = 0;
                g.Facing = g.Facing.Clockwise(g.Spin);
            }
        }
    }

    /// <summary>Whether the grate is lit this turn.</summary>
    public bool IsLit(GrateDef grate) => grate.IsActive(RoomTurn(Level.RoomOriginOf(grate.At)));
    /// <summary>Whether the grate will be lit one snake move from now.</summary>
    public bool IsLitNext(GrateDef grate) => grate.IsActive(RoomTurn(Level.RoomOriginOf(grate.At)) + Config.TicksPerMove);

    /// <summary>
    /// Every lit grate with any part of the snake on it burns off tail segments.
    /// Losing the whole tail is game over.
    /// </summary>
    private void ApplyGrates()
    {
        if (Status != GameStatus.Playing) return;
        Burn(Level.Grates.Count(g => IsLit(g) && _snake.Contains(g.At)));
    }

    private void Burn(int burns)
    {
        if (Status != GameStatus.Playing || burns == 0) return;
        Length = Math.Max(1, Length - burns * Config.GrateDamage);
        TimesBurned += burns;
        while (_snake.Count > Length) _snake.RemoveAt(_snake.Count - 1);
        if (Length <= 1) Status = GameStatus.Burned;
    }

    public IEnumerable<Cell> VisibleCells(Guard g)
    {
        // Stunned guards see nothing, and neither do guards asleep in another room.
        if (g.Stunned > 0 || !IsAwake(g)) yield break;
        int fx = g.Facing.Dx(), fy = g.Facing.Dy();
        for (int forward = 1; forward <= g.Sight; forward++)
            for (int side = -forward / 2; side <= forward / 2; side++)
            {
                // Sideways axis is the facing direction rotated a quarter turn.
                var c = new Cell(g.Position.X + fx * forward - fy * side, g.Position.Y + fy * forward + fx * side);
                if (IsOpen(c) && HasLineOfSight(g.Position, c)) yield return c;
            }
    }

    private bool HasLineOfSight(Cell a, Cell b)
    {
        int dx = Math.Abs(b.X - a.X), dy = Math.Abs(b.Y - a.Y);
        int sx = a.X < b.X ? 1 : -1, sy = a.Y < b.Y ? 1 : -1;
        int err = dx - dy, x = a.X, y = a.Y;
        while (x != b.X || y != b.Y)
        {
            int e2 = 2 * err;
            if (e2 > -dy) { err -= dy; x += sx; }
            if (e2 < dx) { err += dx; y += sy; }
            if (!IsOpen(new Cell(x, y))) return false;
        }
        return true;
    }

    private void UpdateVision()
    {
        _vision.Clear();
        foreach (var g in Guards) _vision.UnionWith(VisibleCells(g));
    }

    private bool CheckDetection()
    {
        if (Status != GameStatus.Playing) return false;
        Spotter = Guards.FirstOrDefault(g => g.Position == Head)
                  ?? (_vision.Contains(Head) ? Guards.FirstOrDefault(g => VisibleCells(g).Contains(Head)) : null);
        if (Spotter == null) return false;
        Status = GameStatus.Caught;
        return true;
    }
}
