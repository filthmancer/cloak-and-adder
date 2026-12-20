namespace CloakAndAdder.Core;

public enum GameStatus { Playing, Caught, Trapped, Burned, Escaped }

/// <summary>A tail segment lost (popping) or grown (spawning in) on <see cref="Game.TickCount"/> <paramref name="Tick"/>.</summary>
public sealed record TailEffect(int Id, Cell At, int Tick, bool Grow);

public sealed class GameConfig
{
    /// <summary>Segments in the snake at full length, head included.</summary>
    public int SnakeLength { get; set; } = 3;
    /// <summary>How many cells ahead every guard sees. A guard's look only gives the direction.</summary>
    public int GuardSight { get; set; } = 4;
    /// <summary>
    /// Ticks in one step. Every speed and duration setting is counted in steps, never lower than one; room
    /// data (node waits, grate timings) stays in ticks.
    /// </summary>
    public int TicksPerStep { get; set; } = 4;
    /// <summary>Steps the snake takes to move one cell: the snake's speed.</summary>
    public int SnakeSpeed { get; set; } = 2;
    /// <summary>Steps a guard takes to walk one cell.</summary>
    public int GuardSpeed { get; set; } = 2;
    /// <summary>Steps a tank takes to walk one cell.</summary>
    public int TankSpeed { get; set; } = 4;
    /// <summary>Ticks one snake move takes: <see cref="SnakeSpeed"/> steps.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public int TicksPerMove => Ticks(SnakeSpeed);
    /// <summary>A number of steps in ticks, at least one step.</summary>
    public int Ticks(int steps) => Math.Max(1, steps) * Math.Max(1, TicksPerStep);
    /// <summary>Tail segments lost each time a lit fire grate burns the snake.</summary>
    public int GrateDamage { get; set; } = 1;
    /// <summary>Tail segments lost each time a guard runs into the snake's head.</summary>
    public int GuardDamage { get; set; } = 1;
    /// <summary>Steps a guard that spots the head stands showing "!" before it gives chase.</summary>
    public int AlertSteps { get; set; } = 2;
    /// <summary>Steps a chasing guard stands still after running into the snake's head.</summary>
    public int HitWaitSteps { get; set; } = 6;
    /// <summary>Steps the head must stay out of a chasing guard's sight before the guard gives up.</summary>
    public int LoseSightSteps { get; set; } = 8;
    /// <summary>Steps a guard that gave up waits where it is before walking back to the closest point of its route.</summary>
    public int SearchSteps { get; set; } = 8;
    /// <summary>Times the snake must run its head into an alerted guard (from any side) to kill it.</summary>
    public int GuardHitPoints { get; set; } = 2;
    /// <summary>
    /// When true, the world only takes its ticks while the snake is moving. When false, it runs on
    /// every <see cref="Game.Tick"/> whether the snake moves or not.
    /// </summary>
    public bool TurnBased { get; set; } = true;
}

/// <summary>
/// Patrol: walking its route. Alert: has just spotted the head and stands showing "!". Chase: walks
/// towards the head. Search: lost sight of the head and waits where it is. Return: walks back to the
/// closest cell of its route, then patrols on from there.
/// </summary>
public enum GuardMode { Patrol, Alert, Chase, Search, Return }

public sealed class Guard
{
    private readonly GameConfig _config;
    public IReadOnlyList<Cell> Route { get; }
    public GuardMode Mode { get; internal set; }
    /// <summary>Spotted the snake and is about to chase it or chasing it: drawn with a "!".</summary>
    public bool IsAlerted => Mode is GuardMode.Alert or GuardMode.Chase;
    /// <summary>Ticks left of the alert pause, a hit pause while chasing, or the search wait.</summary>
    internal int ModeClock;
    /// <summary>Times the snake's head has run into this guard while it was alerted.</summary>
    public int Hits { get; internal set; }
    /// <summary>The level turn on which the guard last ran into the snake's head, for the attack animation.</summary>
    public int HitTurn { get; internal set; } = int.MinValue / 2;
    /// <summary>Ticks a chasing guard has gone without seeing the head.</summary>
    internal int Unseen;
    /// <summary>Where an alerted guard last saw (or hit) the snake's head: where it heads, until it sees it again.</summary>
    public Cell LastSeen { get; internal set; }
    /// <summary>The way the head was heading when last seen: where a guard that lost it goes looking.</summary>
    internal Dir LastHeading;
    /// <summary>The route index a returning guard is walking back to: the route cell closest to where it gave up.</summary>
    internal int ReturnIndex;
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
    /// <summary>Ticks it takes to walk one cell. Read live, so settings changed mid-game apply at once.</summary>
    public int Speed => _config.Ticks(IsTank ? _config.TankSpeed : _config.GuardSpeed);
    internal int StepClock;
    /// <summary>Whether the guard has crossed into the next cell on the walk it is on.</summary>
    internal bool Crossed;
    /// <summary>Whether the guard has walked onto its cell and not yet turned to the cell's look, which it does on the next beat.</summary>
    internal bool TurnDue;
    /// <summary>Where the guard is walking from and to, and how far along it is (0 to 1). Both cells are its position when it stands.</summary>
    public Cell WalkFrom { get; internal set; }
    public Cell WalkTo { get; internal set; }
    public double WalkProgress { get; internal set; }
    /// <summary>The cell the guard counts as being in: on its route while patrolling, anywhere in its room while chasing.</summary>
    public Cell Position { get; internal set; }
    /// <summary>Origin of the room this guard patrols. It only acts while the snake is in that room.</summary>
    public Cell Room { get; }

    internal Guard(GuardSpawn spawn, GameConfig config)
    {
        _config = config;
        Route = spawn.Route;
        Room = Level.RoomOriginOf(Route[0]);
        Waits = spawn.Waits;
        Looks = spawn.Looks;
        IsTank = spawn.IsTank;
        Reset();
    }

    /// <summary>Back to how the guard started the level: first route cell, first look, patrolling, unhurt.</summary>
    internal void Reset()
    {
        RouteIndex = 0;
        Position = WalkFrom = WalkTo = Route[0];
        WalkProgress = 0;
        // On its first waypoint, facing that waypoint's way.
        Look = Looks[0];
        Mode = GuardMode.Patrol;
        ModeClock = Unseen = StepClock = 0;
        Crossed = TurnDue = false;
        Hits = 0;
        HitTurn = int.MinValue / 2;
    }
}

/// <summary>
/// The whole simulation, free of any rendering or input code.
/// Time runs in ticks, and everything moves on the same tick. A move takes
/// <see cref="GameConfig.TicksPerMove"/> ticks and can start on any tick; an entity counts as being in
/// the cell it is moving into from halfway through the move, and guards walk the same way.
/// Rules: the snake moves one cell at a time, never backwards and never onto its own body.
/// Guards only detect the head. A guard that sees it goes on alert, then chases it at no more than the
/// snake's pace; one that runs into the head burns a tail segment and stands for a while, and one that
/// loses sight of the head for long enough waits, then walks back to the closest point of its route. Guards walk
/// over the tail. Moving the head into a guard from its side or back eats it and grows the snake;
/// from the front (or into a tank) the way is blocked.
/// The tail is also the snake's health: guards and lit fire grates take tail segments off, and losing
/// the last one ends the run.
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
    /// <summary>Every <see cref="Tick"/> taken, moving or not.</summary>
    public int TickCount { get; private set; }
    /// <summary>Times the head has run into an alerted guard, and the <see cref="TickCount"/> of the last time, for the bite animation.</summary>
    public int Bites { get; private set; }
    public int LastBiteTick { get; private set; } = int.MinValue / 2;
    private readonly HashSet<Cell> _splatters = new();
    private readonly List<Cell> _digests = new();
    private bool _beat;
    /// <summary>
    /// The food level: tail segments, counted from the end, full of a digested guard (drawn red). When every
    /// tail segment is full they all empty and the tail grows by one, so a longer tail needs more kills to grow.
    /// </summary>
    public int Food { get; private set; }
    /// <summary>The food to start the next level with: the food level plus any meals still on their way down.</summary>
    public int CarriedFood => _growPops > 0 ? 0 : Food + _digests.Count;
    private readonly List<TailEffect> _effects = new();
    private int _effectIds, _growPops;
    /// <summary>Cells where a guard was eaten, marked for the rest of the level.</summary>
    public IReadOnlySet<Cell> Splatters => _splatters;
    /// <summary>Cells holding a guard the snake is digesting. The segment on one is drawn tinted.</summary>
    public IReadOnlyList<Cell> Digests => _digests;
    /// <summary>Recent tail segments lost (popping) or grown (spawning in), for their animations.</summary>
    public IReadOnlyList<TailEffect> Effects => _effects;
    /// <summary>The guard that took the snake's last tail segment, once caught.</summary>
    public Guard? Spotter { get; private set; }

    /// <param name="length">The snake's full length, head included, if not <see cref="GameConfig.SnakeLength"/>:
    /// a snake starting a new level keeps the length it had at the end of the last one.</param>
    public Game(Level level, GameConfig? config = null, int? length = null, int food = 0)
    {
        Level = level;
        Config = config ?? new GameConfig();
        Length = Math.Max(1, length ?? Config.SnakeLength);
        // Food carried from the last level; enough to fill the whole tail grows it straight away.
        Food = Math.Max(0, food);
        if (Length > 1 && Food >= Length - 1)
        {
            Length++;
            Food = 0;
        }
        _snake.Add(level.Spawn);
        ActiveRoom = Level.RoomOriginOf(level.Spawn);
        Guards = level.Guards.Select(g => new Guard(g, Config)).ToList();
        Keycards = new Dictionary<Cell, int>(level.Keycards);
        LockedDoors = new Dictionary<Cell, int>(level.LockedDoors);
        foreach (var (gate, open) in level.Gates)
            if (!open) _shut.Add(gate);
        UpdateVision();
        UpdateAlerts(false);
    }

    /// <summary>Floor that is not behind a locked door. Locked doors block movement and sight.</summary>
    public bool IsOpen(Cell c) => Level.IsWalkable(c) && !LockedDoors.ContainsKey(c) && !_shut.Contains(c);

    private readonly HashSet<Cell> _shut = new(), _pressed = new(), _active = new();
    /// <summary>Whether a button-worked door is open now.</summary>
    public bool IsGateOpen(Cell c) => Level.Gates.ContainsKey(c) && !_shut.Contains(c);
    /// <summary>Whether something is lying on a button.</summary>
    public bool IsPressed(Cell button) => _pressed.Contains(button);
    /// <summary>Whether a button is triggering its targets: pressed, with every button chained into it pressed too.</summary>
    public bool IsActive(Cell button) => _active.Contains(button);

    /// <summary>
    /// Presses the buttons the snake lies on, works out which are triggered through their chains, and opens or
    /// shuts the doors. A door that would shut on the snake or a guard stays open until its cell is clear.
    /// </summary>
    private void UpdateGates()
    {
        if (Level.Buttons.Count == 0 && Level.Gates.Count == 0) return;
        _pressed.Clear();
        foreach (var b in Level.Buttons.Keys)
            if (_snake.Contains(b)) _pressed.Add(b);
        var feeds = Level.Buttons.SelectMany(b => b.Value.Select(t => (From: b.Key, To: t)))
            .Where(l => Level.Buttons.ContainsKey(l.To)).ToLookup(l => l.To, l => l.From);
        var memo = new Dictionary<Cell, bool>();
        bool Active(Cell b, HashSet<Cell> path)
        {
            if (memo.TryGetValue(b, out bool known)) return known;
            // A button in a loop of links needs the rest of the loop pressed, not itself again.
            bool on = _pressed.Contains(b) && path.Add(b) && feeds[b].All(f => path.Contains(f) || Active(f, path));
            path.Remove(b);
            return memo[b] = on;
        }
        _active.Clear();
        foreach (var b in Level.Buttons.Keys)
            if (Active(b, new HashSet<Cell>())) _active.Add(b);
        foreach (var (gate, startsOpen) in Level.Gates)
        {
            bool triggered = Level.Buttons.Any(b => _active.Contains(b.Key) && b.Value.Contains(gate));
            bool shut = startsOpen == triggered;
            if (shut && (_snake.Contains(gate) || Guards.Any(g => g.Position == gate || g.WalkTo == gate))) shut = false;
            if (shut) _shut.Add(gate); else _shut.Remove(gate);
        }
    }

    /// <summary>
    /// Whether the snake can move this way next: now if it is standing, or straight after the move it
    /// is making.
    /// </summary>
    public bool CanMove(Dir dir) => CanMove(dir, guardsBlock: true);

    /// <summary>Whether moving this way would bite an alerted guard rather than move into a new cell.</summary>
    public bool WouldBite(Dir dir)
    {
        var target = SnakeTo[0].Step(dir);
        return Guards.Any(g => g.Position == target && CanHit(g));
    }

    /// <summary>
    /// The guard in the cell the snake's current move heads into. It holds still (no walking, turning or
    /// spotting) until the head gets there, so it is eaten or bitten as it was when the move began.
    /// </summary>
    private Guard? _prey;

    /// <param name="guardsBlock">False to ignore guards in the way: they move, so they never trap the snake.</param>
    private bool CanMove(Dir dir, bool guardsBlock)
    {
        if (Status != GameStatus.Playing) return false;
        var body = SnakeTo;
        if ((HasMoved || IsMoving) && dir == Heading.Opposite()) return false;
        var target = body[0].Step(dir);
        if (!IsOpen(target)) return false;
        if (guardsBlock && Guards.Any(g => g.Position == target && !CanHit(g) && !CanEat(g, dir))) return false;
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
        TickCount++;
        if (_moveDir == null && dir is { } d && CanMove(d))
        {
            _moveDir = d;
            _moveTick = 0;
            _crossed = false;
            _from.Clear();
            _from.AddRange(_snake);
            Heading = d;
            var target = Head.Step(d);
            _prey = Guards.FirstOrDefault(g => g.Position == target);
            // An alerted guard that sees the head set off knows where it is going.
            if (_vision.Contains(Head))
                foreach (var g in Guards)
                    if (g.IsAlerted && g != _prey && VisibleCells(g).Contains(Head))
                    {
                        g.LastSeen = target;
                        g.LastHeading = d;
                    }
        }

        bool moving = _moveDir != null;
        // Guards only cross into a new cell on a beat, so they move on the same frame as the snake: the tick
        // the snake crosses while it is moving, or a steady once-per-move tick while it is still (real time).
        _beat = !moving && (Turn + 1) % Config.TicksPerMove == 0;
        if (_moveDir is { } m)
        {
            _moveTick++;
            if (!_crossed && _moveTick * 2 >= Config.TicksPerMove)
            {
                _beat = true;
                _crossed = MoveSnake(m);
                _prey = null;
                // A bite, or a guard in the way: the snake stays where it is.
                if (!_crossed) _moveDir = null;
            }
            if (_moveTick >= Config.TicksPerMove) _moveDir = null;
        }
        bool world = !Config.TurnBased || moving;
        UpdateGates();
        if (world) TickWorld();
        UpdateVision();

        // Judge the new state as a whole. Reaching the exit gets you out before anyone can react.
        if (Level[Head] == Tile.Exit)
        {
            Status = GameStatus.Escaped;
            return;
        }
        if (Status != GameStatus.Playing) return;
        UpdateAlerts(world);
        ApplyGrates();
        if (Status == GameStatus.Playing && !IsMoving && !DirExtensions.All.Any(d => CanMove(d, guardsBlock: false))) Status = GameStatus.Trapped;
    }

    /// <summary>Biting a guard from its side or back eats it. From in front, or into a tank, the way is blocked.</summary>
    private static bool CanEat(Guard g, Dir dir) => !g.IsTank && dir.Dx() * g.Look.X + dir.Dy() * g.Look.Y >= 0;

    /// <summary>An alerted guard (not a tank) can be hit from any side, so the snake is never stuck facing one.</summary>
    private static bool CanHit(Guard g) => g.IsAlerted && !g.IsTank;

    /// <summary>
    /// Moves the head into the next cell, eating a guard there. Into an alerted guard the head bumps it
    /// instead and stays put, killing it on the <see cref="GameConfig.GuardHitPoints"/>th bump, which grows
    /// the snake like eating. False if the head stays where it is.
    /// </summary>
    private bool MoveSnake(Dir dir)
    {
        var target = Head.Step(dir);
        var bitten = Guards.FirstOrDefault(g => g.Position == target);
        if (bitten != null && CanHit(bitten))
        {
            Bites++;
            LastBiteTick = TickCount;
            if (++bitten.Hits < Math.Max(1, Config.GuardHitPoints))
            {
                // A guard that survives the bite strikes back on the same step, and the head stays put.
                StopWalk(bitten);
                HitSnake(bitten);
                return false;
            }
            // The killing bite: the guard is eaten and the head moves into its cell, as when eaten from behind.
            Eat(bitten, target);
        }
        else if (bitten != null)
        {
            if (!CanEat(bitten, dir)) return false;
            Eat(bitten, target);
        }

        int before = _snake.Count;
        _snake.Insert(0, target);
        if (_snake.Count > Length) _snake.RemoveAt(_snake.Count - 1);
        if (_snake.Count > before && _growPops > 0)
        {
            // The segment a digested guard became joins the end of the tail, on the meal's cell.
            _growPops--;
            AddEffect(_snake[^1], grow: true);
            Food = 0;
        }
        Digest();
        Heading = dir;
        HasMoved = true;
        Moves++;
        // Entering a room wakes it for this beat; the room left behind goes to sleep, its living guards
        // back where they started.
        if (!Level.IsOnRoomBorder(Head) && Level.RoomOriginOf(Head) != ActiveRoom)
        {
            foreach (var g in Guards)
                if (g.Room == ActiveRoom) g.Reset();
            ActiveRoom = Level.RoomOriginOf(Head);
        }

        if (Keycards.Remove(Head, out int color))
        {
            // A keycard opens every door of its colour straight away.
            KeysHeld.Add(color);
            foreach (var door in LockedDoors.Where(d => d.Value == color).Select(d => d.Key).ToList())
                LockedDoors.Remove(door);
        }
        return true;
    }

    /// <summary>One tick of the room the snake is in: its guards step and turn, and its grates cycle.</summary>
    private void TickWorld()
    {
        Turn++;
        _roomTurns[ActiveRoom] = RoomTurn(ActiveRoom) + 1;
        foreach (var g in Guards)
        {
            if (!IsAwake(g) || g == _prey) continue;
            switch (g.Mode)
            {
                case GuardMode.Patrol:
                    Patrol(g);
                    break;
                case GuardMode.Alert:
                    if (--g.ModeClock > 0) break;
                    // The alert is over: give chase on this same tick.
                    g.Mode = GuardMode.Chase;
                    if (WalkToward(g, g.LastSeen)) FollowTrail(g);
                    break;
                case GuardMode.Chase:
                    // Stands after a hit, then heads for the snake on the tick the wait runs out.
                    if (g.ModeClock > 0 && --g.ModeClock > 0) break;
                    if (WalkToward(g, g.LastSeen)) FollowTrail(g);
                    break;
                case GuardMode.Search:
                    if (--g.ModeClock <= 0)
                    {
                        g.ReturnIndex = ClosestRouteIndex(g);
                        g.Mode = GuardMode.Return;
                    }
                    break;
                case GuardMode.Return:
                    if (WalkToward(g, g.Route[g.ReturnIndex]))
                    {
                        // Back on the route: patrol on from that cell, starting with its wait.
                        g.RouteIndex = g.ReturnIndex;
                        g.Look = g.Looks[g.RouteIndex];
                        g.TurnDue = false;
                        g.Mode = GuardMode.Patrol;
                    }
                    break;
            }
        }
    }

    private void Patrol(Guard g)
    {
        if (g.Route.Count < 2) return;
        // A guard that walked onto a cell turns to its look on the step after, not the one it arrived on.
        if (g.TurnDue && _beat) { g.Look = g.Looks[g.RouteIndex]; g.TurnDue = false; }
        // Stand for this cell's wait, then spend Speed ticks walking to the next one, crossing into
        // it halfway. The next waypoint can be on the same cell: then the guard turns without walking.
        int wait = g.Crossed ? g.Waits[(g.RouteIndex - 1 + g.Route.Count) % g.Route.Count] : g.Waits[g.RouteIndex];
        int walked = ++g.StepClock - wait;
        if (walked > 0 && (g.Crossed || NextCell(g) != g.Position))
        {
            if (!g.Crossed)
            {
                // Done waiting: set off, still facing this cell's way.
                var step = NextCell(g);
                g.WalkFrom = g.Position;
                g.WalkTo = step;
                if (walked * 2 >= g.Speed)
                {
                    if (!_beat)
                    {
                        // Ready to cross, but not on the snake's beat: hold here until it comes.
                        g.StepClock--;
                        return;
                    }
                    if (Bump(g, step)) return;
                    if (!IsOpen(step) || Guards.Any(o => o != g && o.Mode != GuardMode.Patrol && o.Position == step))
                    {
                        // A shut door or an off-route guard in the way: hold here and try again next tick.
                        g.StepClock--;
                        return;
                    }
                    g.RouteIndex = (g.RouteIndex + 1) % g.Route.Count;
                    g.Position = g.Route[g.RouteIndex];
                    g.Crossed = true;
                    // Arriving: keep the look it walked in with until the next beat.
                    g.TurnDue = true;
                }
            }
            g.WalkProgress = Math.Min(1, (double)walked / g.Speed);
            if (walked >= g.Speed) StopWalk(g);
        }
        TurnInPlace(g);
    }

    private static Cell NextCell(Guard g) => g.Route[(g.RouteIndex + 1) % g.Route.Count];

    /// <summary>
    /// Moves a standing guard on to its next waypoints for as long as they are on its own cell and
    /// it has waited out the one it is at. It turns to each one's look as it reaches it and waits there
    /// facing that way. A wait of 16 ticks lasts 16 ticks.
    /// </summary>
    private static void TurnInPlace(Guard g)
    {
        for (int n = 0; n < g.Route.Count; n++)
        {
            if (g.Crossed || g.StepClock < g.Waits[g.RouteIndex] || NextCell(g) != g.Position) return;
            g.RouteIndex = (g.RouteIndex + 1) % g.Route.Count;
            g.Look = g.Looks[g.RouteIndex];
            g.StepClock = 0;
        }
    }

    /// <summary>
    /// One tick of an off-route walk towards <paramref name="target"/> inside the guard's room, a cell at a
    /// time and never faster than the snake. Returns whether the guard is standing on the target.
    /// </summary>
    private bool WalkToward(Guard g, Cell target)
    {
        int speed = Math.Max(g.Speed, Config.TicksPerMove);
        if (g.StepClock == 0)
        {
            if (g.Position == target) return true;
            if (NextStep(g, target) is not { } step)
            {
                // No way through (the head outside the room, or other guards in the way): stand and watch.
                Face(g, target);
                return false;
            }
            g.WalkFrom = g.Position;
            g.WalkTo = step;
        }
        int walked = ++g.StepClock;
        if (!g.Crossed && walked * 2 >= speed)
        {
            if (!_beat)
            {
                // Ready to cross, but not on the snake's beat: hold here until it comes.
                g.StepClock--;
                return false;
            }
            if (Bump(g, g.WalkTo)) return false;
            if (Guards.Any(o => o != g && o.Position == g.WalkTo))
            {
                // Another guard got there first: stay and pick a way again next tick.
                StopWalk(g);
                return false;
            }
            // Turn and step into the cell together, so the guard never turns on one step and moves on the next.
            // An alerted guard keeps its eyes on its target, diagonals included; otherwise it looks where it walks.
            g.Look = g.IsAlerted && target != g.WalkTo ? target - g.WalkTo : g.WalkTo - g.Position;
            g.Position = g.WalkTo;
            g.Crossed = true;
        }
        g.WalkProgress = Math.Min(1, (double)walked / speed);
        if (walked >= speed) StopWalk(g);
        return g.StepClock == 0 && g.Position == target;
    }

    /// <summary>
    /// A guard about to cross into <paramref name="step"/>. Into the head: the snake loses tail, and the
    /// guard stays where it is and stands, chasing. Guards walk over the tail.
    /// </summary>
    private bool Bump(Guard g, Cell step)
    {
        if (step != Head) return false;
        StopWalk(g);
        HitSnake(g);
        return true;
    }

    /// <summary>The guard hits the snake's head: tail lost, and the guard stands facing it, chasing, for the hit wait.</summary>
    private void HitSnake(Guard g)
    {
        LoseTail(Config.GuardDamage);
        g.Mode = GuardMode.Chase;
        g.ModeClock = Config.Ticks(Config.HitWaitSteps);
        g.Unseen = 0;
        g.LastSeen = Head;
        g.LastHeading = Heading;
        g.HitTurn = Turn;
        Face(g, Head);
        if (Length <= 1)
        {
            Status = GameStatus.Caught;
            Spotter = g;
        }
    }

    /// <summary>Tail segments lost: always from the end of the tail, each one popping.</summary>
    private void LoseTail(int segments)
    {
        Length = Math.Max(1, Length - segments);
        while (_snake.Count > Length)
        {
            AddEffect(_snake[^1], grow: false);
            _snake.RemoveAt(_snake.Count - 1);
            // Full segments are at the end of the tail, so they go first.
            if (Food > 0) Food--;
        }
    }

    /// <summary>
    /// A guard is eaten: gone, with a splatter left on its cell. Its body is digested from
    /// <paramref name="at"/>, the cell the head is on, and becomes a new tail segment once the end of the
    /// tail reaches the full segments, filling one more.
    /// </summary>
    private void Eat(Guard g, Cell at)
    {
        Guards.Remove(g);
        GuardsEaten++;
        _splatters.Add(g.Position);
        _digests.Add(at);
    }

    /// <summary>
    /// A meal stays on the cell it was eaten on while the snake slides over it, until the segment on it is
    /// the last empty one: then that segment fills. Once every tail segment is full the snake grows by one,
    /// so the next move adds a segment and empties the rest. A meal on a segment knocked off is lost.
    /// </summary>
    private void Digest()
    {
        bool full = _growPops > 0 || Food >= Length - 1;
        for (int i = _digests.Count - 1; i >= 0 && !full; i--)
        {
            int at = _snake.IndexOf(_digests[i]);
            if (at >= 0 && at < _snake.Count - 1 - Food) continue;
            _digests.RemoveAt(i);
            if (at < 0) continue;
            Food++;
            full = Food >= Length - 1;
            if (full)
            {
                Length++;
                _growPops++;
            }
        }
    }

    private void AddEffect(Cell at, bool grow)
    {
        _effects.RemoveAll(e => TickCount - e.Tick > 64);
        _effects.Add(new TailEffect(++_effectIds, at, TickCount, grow));
    }

    private static void StopWalk(Guard g)
    {
        g.StepClock = 0;
        g.Crossed = false;
        g.WalkFrom = g.WalkTo = g.Position;
        g.WalkProgress = 0;
    }

    /// <summary>
    /// A chasing guard reached where it last saw the head without seeing it again: it looks the way the head was
    /// heading and carries on that way, a cell at a time, until it spots it, runs into a wall or gives up.
    /// </summary>
    private void FollowTrail(Guard g)
    {
        g.Look = new Cell(g.LastHeading.Dx(), g.LastHeading.Dy());
        var next = g.LastSeen.Step(g.LastHeading);
        if (CanWalk(g, next) || next == Head) g.LastSeen = next;
    }

    private static void Face(Guard g, Cell at)
    {
        if (at != g.Position) g.Look = at - g.Position;
    }

    /// <summary>
    /// The first cell of a shortest way from the guard to <paramref name="target"/> (which may be a doorway),
    /// going around other guards. Of the first steps on a shortest way, the one pointing most straight at the
    /// target wins, so neither axis is preferred. Null, so the guard waits where it is, if there is no way,
    /// or if going around the guards in the way would take it further from the target than it is now.
    /// </summary>
    private Cell? NextStep(Guard g, Cell target)
    {
        if (!IsOpen(target)) return null;
        var free = Distances(g, target, null);
        var dist = Distances(g, target, OtherGuardCells(g));
        if (!dist.TryGetValue(g.Position, out int d)) return null;
        var step = DirExtensions.All.Select(dir => (Cell?)g.Position.Step(dir))
            .Where(n => dist.TryGetValue(n!.Value, out int dn) && dn == d - 1)
            .MinBy(n => (target - n!.Value).Length);
        return step is { } s && free[s] <= free[g.Position] ? s : null;
    }

    /// <summary>The cells other guards are in or walking into.</summary>
    private HashSet<Cell> OtherGuardCells(Guard g)
    {
        var cells = new HashSet<Cell>();
        foreach (var o in Guards)
        {
            if (o == g) continue;
            cells.Add(o.Position);
            cells.Add(o.WalkTo);
        }
        return cells;
    }

    /// <summary>A cell a guard can walk through off its route: open and inside its own room. Guards walk over the tail, not the head.</summary>
    private bool CanWalk(Guard g, Cell c) =>
        IsOpen(c) && Level.RoomOriginOf(c) == g.Room && !Level.IsOnRoomBorder(c) && c != Head;

    /// <summary>
    /// Steps from <paramref name="from"/> to every cell the guard can walk to, and to the guard itself, not
    /// passing through <paramref name="blocked"/>.
    /// </summary>
    private Dictionary<Cell, int> Distances(Guard g, Cell from, HashSet<Cell>? blocked)
    {
        var dist = new Dictionary<Cell, int> { [from] = 0 };
        var queue = new Queue<Cell>();
        queue.Enqueue(from);
        while (queue.Count > 0)
        {
            var c = queue.Dequeue();
            foreach (var d in DirExtensions.All)
            {
                var n = c.Step(d);
                bool open = n == g.Position || (CanWalk(g, n) && blocked?.Contains(n) != true);
                if (open && dist.TryAdd(n, dist[c] + 1)) queue.Enqueue(n);
            }
        }
        return dist;
    }

    /// <summary>
    /// The index of the route cell the guard can walk to in the fewest steps, the nearest in a straight line
    /// among those as close. Where its whole route is cut off, the route cell nearest in a straight line.
    /// </summary>
    private int ClosestRouteIndex(Guard g)
    {
        var dist = Distances(g, g.Position, null);
        return Enumerable.Range(0, g.Route.Count)
            .OrderBy(i => dist.TryGetValue(g.Route[i], out int d) ? d : int.MaxValue)
            .ThenBy(i => (g.Route[i] - g.Position).Length)
            .First();
    }

    /// <summary>
    /// The cell a guard is walking to off its route: the head while it is alerted, the closest route cell
    /// on its way back. Null while it patrols or searches, or sleeps in another room.
    /// </summary>
    public Cell? TargetOf(Guard g) => !IsAwake(g) ? null : g.Mode switch
    {
        GuardMode.Alert or GuardMode.Chase => g.LastSeen,
        GuardMode.Return => g.Route[g.ReturnIndex],
        _ => null,
    };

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
        LoseTail(burns * Config.GrateDamage);
        TimesBurned += burns;
        if (Length <= 1) Status = GameStatus.Burned;
    }

    public IEnumerable<Cell> VisibleCells(Guard g)
    {
        // Guards asleep in another room see nothing.
        if (!IsAwake(g)) yield break;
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
        if (look.Length == 0 || sight < 1) yield break;
        // Aim along the eighth of a turn the guard is drawn facing, so the cone matches its nose.
        double angle = look.EighthAngle * Math.PI / 180;
        double reach = sight, ux = Math.Round(Math.Sin(angle), 12), uy = Math.Round(-Math.Cos(angle), 12);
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
            bool stepX = e2 > -dy, stepY = e2 < dx;
            // A diagonal step needs both cells beside it open: no peeking around a corner or through a gap.
            if (stepX && stepY && (!IsOpen(new Cell(x + sx, y)) || !IsOpen(new Cell(x, y + sy)))) return false;
            if (stepX) { err -= dy; x += sx; }
            if (stepY) { err += dx; y += sy; }
            if (!IsOpen(new Cell(x, y))) return false;
        }
        return true;
    }

    private void UpdateVision()
    {
        _vision.Clear();
        foreach (var g in Guards) _vision.UnionWith(VisibleCells(g));
    }

    /// <summary>
    /// Guards that see the head go on alert. A chasing guard that has not seen it for
    /// <see cref="GameConfig.LoseSightSteps"/> gives up and waits where it is.
    /// </summary>
    /// <param name="worldTicked">Whether the world took a tick, so a chasing guard's lost-sight clock runs.</param>
    private void UpdateAlerts(bool worldTicked)
    {
        bool headSeen = _vision.Contains(Head), turned = false;
        foreach (var g in Guards)
        {
            if (!IsAwake(g) || g == _prey) continue;
            bool sees = headSeen && VisibleCells(g).Contains(Head);
            if (sees && g.Mode is GuardMode.Patrol or GuardMode.Search or GuardMode.Return)
            {
                StopWalk(g);
                Face(g, Head);
                g.Mode = GuardMode.Alert;
                g.ModeClock = Config.Ticks(Config.AlertSteps);
                g.Unseen = 0;
                g.LastSeen = Head;
                g.LastHeading = Heading;
                turned = true;
            }
            else if (g.Mode == GuardMode.Chase)
            {
                if (sees)
                {
                    // Standing, it turns to keep the head in view.
                    if (g.StepClock == 0 && g.Position != Head && (Head - g.Position).EighthAngle != g.FacingAngle)
                    {
                        Face(g, Head);
                        turned = true;
                    }
                    g.Unseen = 0;
                    g.LastSeen = Head;
                    g.LastHeading = Heading;
                }
                else if (worldTicked && ++g.Unseen >= Config.Ticks(Config.LoseSightSteps))
                {
                    StopWalk(g);
                    g.Mode = GuardMode.Search;
                    g.ModeClock = Config.Ticks(Config.SearchSteps);
                }
            }
        }
        // A guard that spotted the head turned to face it: draw its cone the way it now looks.
        if (turned) UpdateVision();
    }
}
