namespace CloakAndAdder.Core;

public enum GameStatus { Playing, Caught, Trapped, Burned, Escaped }

public sealed class GameConfig
{
    /// <summary>Segments in the snake at full length, head included.</summary>
    public int SnakeLength { get; set; } = 3;
    /// <summary>How many cells ahead every guard sees. A guard's look only gives the direction.</summary>
    public int GuardSight { get; set; } = 4;
    /// <summary>Ticks a guard takes to walk one cell.</summary>
    public int GuardSpeed { get; set; } = 8;
    /// <summary>Ticks a tank takes to walk one cell.</summary>
    public int TankSpeed { get; set; } = 16;
    /// <summary>Turns a guard stays stunned after walking into the snake's tail.</summary>
    public int StunTurns { get; set; } = 40;
    /// <summary>Ticks the snake takes to move one cell: the snake's speed. Guard and grate times are in ticks.</summary>
    public int TicksPerMove { get; set; } = 8;
    /// <summary>Tail segments lost each time a lit fire grate burns the snake.</summary>
    public int GrateDamage { get; set; } = 1;
    /// <summary>
    /// When true, the world only takes its ticks while the snake is moving. When false, it runs on
    /// every <see cref="Game.Tick"/> whether the snake moves or not.
    /// </summary>
    public bool TurnBased { get; set; } = true;
}

public sealed class Guard
{
    public IReadOnlyList<Cell> Route { get; }
    public int RouteIndex { get; internal set; }
    public IReadOnlyList<int> Waits { get; }
    /// <summary>Per route cell, where the guard looks from leaving that cell (after its wait) until it leaves the next.</summary>
    public IReadOnlyList<Cell> Looks { get; }
    /// <summary>Where the guard looks now, as an offset from itself. Its sight cone reaches out to it.</summary>
    public Cell Look { get; internal set; }
    /// <summary>The way the guard faces, in degrees clockwise from north, to the nearest eighth of a turn.</summary>
    public int FacingAngle => Look.EighthAngle;
    /// <summary>A tank: a guard that cannot be eaten, which walks at <see cref="GameConfig.TankSpeed"/>.</summary>
    public bool IsTank { get; }
    /// <summary>Ticks it takes to walk one cell.</summary>
    public int Speed { get; }
    internal int StepClock;
    /// <summary>Whether the guard has crossed into the next cell on the walk it is on.</summary>
    internal bool Crossed;
    /// <summary>Where the guard is walking from and to, and how far along it is (0 to 1). Both cells are its position when it stands.</summary>
    public Cell WalkFrom { get; internal set; }
    public Cell WalkTo { get; internal set; }
    public double WalkProgress { get; internal set; }
    /// <summary>Turns left before a stunned guard recovers. A stunned guard neither moves nor sees.</summary>
    public int Stunned { get; internal set; }
    public Cell Position => Route[RouteIndex];
    /// <summary>Origin of the room this guard patrols. It only acts while the snake is in that room.</summary>
    public Cell Room { get; }

    internal Guard(GuardSpawn spawn, GameConfig config)
    {
        Route = spawn.Route;
        Room = Level.RoomOriginOf(Route[0]);
        Waits = spawn.Waits;
        Looks = spawn.Looks;
        IsTank = spawn.IsTank;
        Speed = Math.Max(1, spawn.IsTank ? config.TankSpeed : config.GuardSpeed);
        // A guard starts as if it had just walked in to its first waypoint, looking the way it would have
        // arrived: it turns to the waypoint's own look once it has waited there.
        Look = Looks[^1];
        WalkFrom = WalkTo = Route[0];
    }
}

/// <summary>
/// The whole simulation, free of any rendering or input code.
/// Time runs in ticks, and everything moves on the same tick. A move takes
/// <see cref="GameConfig.TicksPerMove"/> ticks and can start on any tick; an entity counts as being in
/// the cell it is moving into from halfway through the move, and guards walk the same way.
/// Rules: the snake moves one cell at a time, never backwards and never onto its own body.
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

    /// <param name="length">The snake's full length, head included, if not <see cref="GameConfig.SnakeLength"/>:
    /// a snake starting a new level keeps the length it had at the end of the last one.</param>
    public Game(Level level, GameConfig? config = null, int? length = null)
    {
        Level = level;
        Config = config ?? new GameConfig();
        Length = Math.Max(1, length ?? Config.SnakeLength);
        _snake.Add(level.Spawn);
        ActiveRoom = Level.RoomOriginOf(level.Spawn);
        Guards = level.Guards.Select(g => new Guard(g, Config)).ToList();
        Keycards = new Dictionary<Cell, int>(level.Keycards);
        LockedDoors = new Dictionary<Cell, int>(level.LockedDoors);
        UpdateVision();
        CheckDetection();
    }

    /// <summary>Floor that is not behind a locked door. Locked doors block movement and sight.</summary>
    public bool IsOpen(Cell c) => Level.IsWalkable(c) && !LockedDoors.ContainsKey(c);

    /// <summary>
    /// Whether the snake can move this way next: now if it is standing, or straight after the move it
    /// is making.
    /// </summary>
    public bool CanMove(Dir dir)
    {
        if (Status != GameStatus.Playing) return false;
        var body = SnakeTo;
        if ((HasMoved || IsMoving) && dir == Heading.Opposite()) return false;
        var target = body[0].Step(dir);
        if (!IsOpen(target)) return false;
        // The tail tip moves out of the way unless the snake is still growing.
        int solid = body.Count < Length ? body.Count : body.Count - 1;
        for (int i = 0; i < solid; i++)
            if (body[i] == target) return false;
        return true;
    }

    private Dir? _moveDir;
    private int _moveTick;
    private bool _crossed;
    private readonly List<Cell> _from = new();
    /// <summary>Burning grates, with the ticks left before each can burn again.</summary>
    private readonly Dictionary<Cell, int> _grateCooldown = new();

    /// <summary>Whether the snake is partway through a move.</summary>
    public bool IsMoving => _moveDir != null;
    /// <summary>How far through its move the snake is, from 0 to 1.</summary>
    public double MoveProgress => _moveDir == null ? 0 : (double)_moveTick / Config.TicksPerMove;
    /// <summary>The snake's cells when its current move started.</summary>
    public IReadOnlyList<Cell> SnakeFrom => IsMoving ? _from : _snake;
    /// <summary>The snake's cells when its current move ends.</summary>
    public IReadOnlyList<Cell> SnakeTo
    {
        get
        {
            if (_moveDir is not { } dir || _crossed) return _snake;
            var to = new List<Cell>(_snake.Count + 1) { Head.Step(dir) };
            to.AddRange(_snake);
            if (to.Count > Length) to.RemoveAt(to.Count - 1);
            return to;
        }
    }

    /// <summary>
    /// One tick of the whole game. A standing snake given a direction it can take starts moving at
    /// once; it crosses into the next cell halfway through the move and finishes it
    /// <see cref="GameConfig.TicksPerMove"/> ticks after it started. The room the snake is in takes
    /// its tick in the same update, and then the result is judged on the new state. Ask for the next
    /// move once <see cref="IsMoving"/> is false; directions given mid-move are ignored.
    /// </summary>
    public void Tick(Dir? dir)
    {
        if (Status != GameStatus.Playing) return;
        if (_moveDir == null && dir is { } d && CanMove(d))
        {
            _moveDir = d;
            _moveTick = 0;
            _crossed = false;
            _from.Clear();
            _from.AddRange(_snake);
            Heading = d;
        }

        bool moving = _moveDir != null;
        if (_moveDir is { } m)
        {
            _moveTick++;
            if (!_crossed && _moveTick * 2 >= Config.TicksPerMove)
            {
                MoveSnake(m);
                _crossed = true;
            }
            if (_moveTick >= Config.TicksPerMove) _moveDir = null;
        }
        if (!Config.TurnBased || moving) TickWorld();
        UpdateVision();

        // Judge the new state as a whole. Reaching the exit gets you out before anyone can react.
        if (Level[Head] == Tile.Exit)
        {
            Status = GameStatus.Escaped;
            return;
        }
        if (CheckDetection()) return;
        ApplyGrates();
        if (Status == GameStatus.Playing && !IsMoving && !DirExtensions.All.Any(CanMove)) Status = GameStatus.Trapped;
    }

    private void MoveSnake(Dir dir)
    {
        // Biting a guard from its side or back eats it. From any cell in front of it, the guard wins,
        // and a tank always does: it cannot be eaten.
        var target = Head.Step(dir);
        var bitten = Guards.FirstOrDefault(g => g.Position == target);
        if (bitten != null && !bitten.IsTank && dir.Dx() * bitten.Look.X + dir.Dy() * bitten.Look.Y >= 0)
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
            if (g.Route.Count < 2) continue;
            // Stand for this cell's wait, then spend Speed ticks walking to the next one, crossing into
            // it halfway. The next waypoint can be on the same cell: then the guard turns without walking.
            int wait = g.Crossed ? g.Waits[(g.RouteIndex - 1 + g.Route.Count) % g.Route.Count] : g.Waits[g.RouteIndex];
            int walked = ++g.StepClock - wait;
            if (walked > 0 && (g.Crossed || NextCell(g) != g.Position))
            {
                if (!g.Crossed)
                {
                    // Done waiting: turn to this cell's look and set off. A guard arriving at a
                    // waypoint keeps the look it walked in with until its wait there is over.
                    if (walked == 1) g.Look = g.Looks[g.RouteIndex];
                    var step = NextCell(g);
                    g.WalkFrom = g.Position;
                    g.WalkTo = step;
                    if (walked * 2 >= g.Speed)
                    {
                        // Walking into the snake's body stuns the guard where it stands.
                        if (_snake.IndexOf(step) > 0)
                        {
                            g.Stunned = Config.StunTurns;
                            g.StepClock = 0;
                            g.WalkTo = g.Position;
                            g.WalkProgress = 0;
                            continue;
                        }
                        g.RouteIndex = (g.RouteIndex + 1) % g.Route.Count;
                        g.Crossed = true;
                    }
                }
                g.WalkProgress = Math.Min(1, (double)walked / g.Speed);
                if (walked >= g.Speed)
                {
                    g.StepClock = 0;
                    g.Crossed = false;
                    g.WalkFrom = g.WalkTo = g.Position;
                    g.WalkProgress = 0;
                }
            }
            TurnInPlace(g);
        }
    }

    private static Cell NextCell(Guard g) => g.Route[(g.RouteIndex + 1) % g.Route.Count];

    /// <summary>
    /// Moves a standing guard on to its next waypoints for as long as they are on its own cell and
    /// it has waited out the one it is at. Each takes the look of the one it leaves, so a waypoint's
    /// wait is spent looking the way the one before pointed. A wait of 16 ticks lasts 16 ticks.
    /// </summary>
    private static void TurnInPlace(Guard g)
    {
        for (int n = 0; n < g.Route.Count; n++)
        {
            if (g.Crossed || g.StepClock < g.Waits[g.RouteIndex] || NextCell(g) != g.Position) return;
            g.Look = g.Looks[g.RouteIndex];
            g.RouteIndex = (g.RouteIndex + 1) % g.Route.Count;
            g.StepClock = 0;
        }
    }

    /// <summary>Whether the grate is lit this turn.</summary>
    public bool IsLit(GrateDef grate) => grate.IsActive(RoomTurn(Level.RoomOriginOf(grate.At)));
    /// <summary>Whether the grate will be lit one snake move from now.</summary>
    public bool IsLitNext(GrateDef grate) => grate.IsActive(RoomTurn(Level.RoomOriginOf(grate.At)) + Config.TicksPerMove);

    /// <summary>
    /// A lit grate with any part of the snake on it burns off tail segments, then again every
    /// <see cref="GameConfig.TicksPerMove"/> ticks while it stays lit and occupied.
    /// Losing the whole tail is game over.
    /// </summary>
    private void ApplyGrates()
    {
        if (Status != GameStatus.Playing) return;
        foreach (var cell in _grateCooldown.Keys.ToList())
            if (--_grateCooldown[cell] <= 0) _grateCooldown.Remove(cell);
        int burns = 0;
        foreach (var g in Level.Grates)
        {
            if (!IsLit(g) || !_snake.Contains(g.At) || _grateCooldown.ContainsKey(g.At)) continue;
            burns++;
            _grateCooldown[g.At] = Config.TicksPerMove;
        }
        if (burns == 0) return;
        Length = Math.Max(1, Length - burns * Config.GrateDamage);
        TimesBurned += burns;
        while (_snake.Count > Length) _snake.RemoveAt(_snake.Count - 1);
        if (Length <= 1) Status = GameStatus.Burned;
    }

    public IEnumerable<Cell> VisibleCells(Guard g)
    {
        // Stunned guards see nothing, and neither do guards asleep in another room.
        if (g.Stunned > 0 || !IsAwake(g)) yield break;
        foreach (var offset in Cone(g.Look, Config.GuardSight))
        {
            var c = g.Position + offset;
            if (IsOpen(c) && HasLineOfSight(g.Position, c)) yield return c;
        }
    }

    /// <summary>
    /// The cells of a sight cone, as offsets from the guard: everything ahead in the direction of the look
    /// offset (its length does not matter), out to <paramref name="sight"/> cells, that is no further to the
    /// side than half its distance ahead. Looking straight along an axis, each row ahead is one cell wider on
    /// each side every two rows.
    /// </summary>
    public static IEnumerable<Cell> Cone(Cell look, int sight)
    {
        double length = look.Length;
        if (length == 0 || sight < 1) yield break;
        double reach = sight, ux = look.X / length, uy = look.Y / length;
        const double eps = 1e-9;
        int r = (int)Math.Ceiling(reach);
        for (int dy = -r; dy <= r; dy++)
            for (int dx = -r; dx <= r; dx++)
            {
                double ahead = dx * ux + dy * uy, side = Math.Abs(dx * uy - dy * ux);
                if (ahead > eps && ahead <= reach + eps && side <= ahead / 2 + eps) yield return new Cell(dx, dy);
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
