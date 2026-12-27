namespace CloakAndAdder.Core;

public enum GameStatus { Playing, Caught, Trapped, Burned, Escaped }

/// <summary>
/// Where the snake, the crates and the button doors are at one moment, enough to carry on from there in a level
/// with no guards, grates, intel or keycards. Used to search a room for what can be reached.
/// </summary>
public sealed record PuzzleState(Cell[] Snake, Dir Heading, bool HasMoved, Cell[] Crates, Cell[] Held, Cell[] Shut, KeyValuePair<Cell, int>[] Timers);

/// <summary>A tail segment lost (popping) or grown (spawning in) on <see cref="Game.StepCount"/> <paramref name="Step"/>.</summary>
public sealed record TailEffect(int Id, Cell At, int Step, bool Grow);

/// <summary>Auto Sentry fired on <see cref="Game.StepCount"/> <paramref name="Step"/>, from the segment on <paramref name="From"/>.</summary>
public sealed record SentryShot(int Id, Cell From, Cell At, int Step);

/// <summary>
/// What conveyors moved on <see cref="Game.StepCount"/> <paramref name="Step"/>, as it was before they did, so the
/// view can show the move onto a belt first and the ride after it: each snake segment's cell (0 is the head), the
/// way the head faced, and the cells of the crates carried, by number. <see cref="TwoMoves"/> says the snake, or a
/// crate its head pushed this step, rode: it moves and then rides, so the step's time is shared between the two.
/// </summary>
public sealed record BeltRide(int Step, Cell[] Segments, Dir Heading, IReadOnlyDictionary<int, Cell> Crates, bool TwoMoves);

public sealed class GameConfig
{
    /// <summary>While a movement input is held: ms taken off the step time each time, the shortest it gets to,
    /// and how many steps go by between one decrease and the next.</summary>
    public int HeldDecreaseMs { get; set; } = 10;
    public int HeldMinStepMs { get; set; } = 80;
    public int HeldDecreaseEvery { get; set; } = 2;
    /// <summary>The step time after <paramref name="heldSteps"/> steps of one hold, from a normal one of <paramref name="stepMs"/>.</summary>
    public int HeldStepMs(int stepMs, int heldSteps) => Math.Min(stepMs, Math.Max(HeldMinStepMs, stepMs - HeldDecreaseMs * (heldSteps / Math.Max(1, HeldDecreaseEvery))));
    /// <summary>How many moves one coil counts as against par. 1 counts it the same as a move.</summary>
    public int CoilMoves { get; set; } = 1;
    /// <summary>Segments in the snake at full length, head included.</summary>
    public int SnakeLength { get; set; } = 3;
    /// <summary>
    /// How many cells ahead a guard's inner, darker sight reaches: seeing the head there alerts it at once, and it
    /// gives chase. A guard's look only gives the direction.
    /// </summary>
    public int GuardAlertSight { get; set; } = 2;
    /// <summary>How many cells further its outer, lighter sight reaches: seeing the head there makes it suss.</summary>
    public int GuardSussSight { get; set; } = 2;
    /// <summary>Guards see a box 3 cells wide ahead of them, in place of the cone. It reaches as far as the cone does.</summary>
    public bool BoxSight { get; set; }
    /// <summary>World steps a guard takes to walk one cell.</summary>
    public int GuardSpeed { get; set; } = 1;
    /// <summary>World steps a tank takes to walk one cell.</summary>
    public int TankSpeed { get; set; } = 2;
    /// <summary>
    /// Snake moves per world step: everything but the snake (guards, grates and their clocks) takes one step
    /// every this many snake moves. 1 runs them in step with the snake; raise it to make the snake faster
    /// than everything else.
    /// </summary>
    public int EnvironmentFactor { get; set; } = 1;
    /// <summary>World steps every fire grate stays lit in each of its cycles.</summary>
    public int GrateLitSteps { get; set; } = 1;
    /// <summary>Tail segments lost each time a lit fire grate burns the snake.</summary>
    public int GrateDamage { get; set; } = 1;
    /// <summary>Intel every level holds at least, before the per-level intel.</summary>
    public int IntelBase { get; set; } = 3;
    /// <summary>Extra intel a level holds at least, per level number: a level has IntelBase + level × this.</summary>
    public int LevelIntelMultiplier { get; set; } = 1;
    // Settings saved before intel was called that.
    public int CoinBase { set => IntelBase = value; }
    public int LevelCoinMultiplier { set => LevelIntelMultiplier = value; }
    /// <summary>How many intel level <paramref name="level"/> (1 for the first) holds at least.</summary>
    public int IntelForLevel(int level) => Math.Max(0, IntelBase + level * LevelIntelMultiplier);
    /// <summary>Tail segments lost each time a guard runs into the snake's head.</summary>
    public int GuardDamage { get; set; } = 1;
    /// <summary>World steps a sussing guard (showing "?") stands before it walks over to where it saw the head.</summary>
    public int SussPauseSteps { get; set; } = 1;
    /// <summary>A guard that sees a tail segment goes suss and looks over there. The tail never alerts it.</summary>
    public bool TailSuss { get; set; }
    /// <summary>
    /// World steps in a row a chasing guard must have the head beside it (a tank: in its sight) before it marks
    /// the head's cell, to strike it on its next world step.
    /// </summary>
    public int AttackSteps { get; set; } = 2;
    /// <summary>Steps a chasing guard stands still after a strike that lands.</summary>
    public int HitWaitSteps { get; set; } = 3;
    /// <summary>World steps a guard that found nothing where it last saw the head stands looking, before it walks home.</summary>
    public int LookSteps { get; set; } = 1;
    /// <summary>World steps a guard stays stunned after walking onto a tail with Venom Scales.</summary>
    public int StunSteps { get; set; } = 3;
    /// <summary>World steps a Rattle holds a guard's attention.</summary>
    public int RattleSteps { get; set; } = 3;
    /// <summary>
    /// When true, the world only takes its steps while the snake is moving. When false, it runs on
    /// every <see cref="Game.Step"/> whether the snake moves or not.
    /// </summary>
    public bool TurnBased { get; set; } = true;
    /// <summary>
    /// Milliseconds the screen draws the snake's move ahead of everything else's part of the same step. Only
    /// for the view: the simulation takes the whole step at once. Never more than half a step.
    /// </summary>
    public int WorldDelayMs { get; set; } = 100;
    /// <summary>
    /// Milliseconds each snake segment starts its move after the one ahead of it, head first. Only for the view,
    /// which shortens it for a long snake so the last segment starts within half a step.
    /// </summary>
    public int SegmentDelayMs { get; set; } = 15;
    /// <summary>
    /// Squash and stretch of a moving segment, only for the view, all in percent: how much longer (along the move)
    /// and thinner it gets as it sets off, how much shorter and wider as it lands, and when in the move each peaks.
    /// </summary>
    public int StretchLongPercent { get; set; } = 24;
    public int StretchThinPercent { get; set; } = 18;
    public int SquashShortPercent { get; set; } = 14;
    public int SquashWidePercent { get; set; } = 12;
    public int StretchPeakPercent { get; set; } = 35;
    public int SquashPeakPercent { get; set; } = 75;
    /// <summary>
    /// Motion blur, only for the view, all in percent: the blurred smear that trails whatever glides into a new cell.
    /// How strongly it shows (0 turns it off), how soft it is along the move (of a cell), and how far behind it
    /// runs (of the time the glide takes).
    /// </summary>
    public int BlurOpacityPercent { get; set; } = 60;
    public int BlurSoftnessPercent { get; set; } = 10;
    public int BlurLagPercent { get; set; } = 30;
}

/// <summary>
/// Patrol: walking its route. Suss: saw the head in its outer sight and, after a pause, walks to where it saw it.
/// Chase: saw the head in its inner sight (or ran into it) and runs to where it saw it, showing "!". Either
/// only knows the last cell it saw the head in, except that a chaser also learns the cell the head steps to
/// as it leaves its sight. Search: got there, or could not, with nothing in sight,
/// and stands looking. Return: walks back to the closest cell of its route, then patrols on from there.
/// </summary>
public enum GuardMode { Patrol, Suss, Chase, Search, Return }

public sealed class Guard
{
    private readonly GameConfig _config;
    public IReadOnlyList<Cell> Route { get; }
    public GuardMode Mode { get; internal set; }
    /// <summary>Sussing ("?") or chasing ("!"): it is on its way to where it last saw the snake.</summary>
    public bool IsAlerted => Mode is GuardMode.Suss or GuardMode.Chase;
    /// <summary>Steps left of the alert pause, a hit pause while chasing, or the look around.</summary>
    internal int ModeClock;
    /// <summary>World steps left of a stun (Venom Scales): a stunned guard neither moves, turns nor sees.</summary>
    public int Stun { get; internal set; }
    public bool IsStunned => Stun > 0;
    /// <summary>Its ration has been lifted (Pickpocket): it has no other.</summary>
    public bool Picked { get; internal set; }
    /// <summary>World steps left of standing and looking at a Rattle.</summary>
    public int Rattled { get; internal set; }
    /// <summary>Where it was looking before a Rattle, to look again once it moves on.</summary>
    internal Cell? LookBeforeRattle;
    /// <summary>The cell the guard has marked, which it strikes on its next world step. It stands still until then.</summary>
    public Cell? AttackAt { get; internal set; }
    /// <summary>World steps in a row the head has been in reach of a chaser's next mark.</summary>
    internal int Aimed;
    /// <summary>The level turn on which the guard last struck, hit or miss, and the cell it struck, for the animation.</summary>
    public int StrikeTurn { get; internal set; } = int.MinValue / 2;
    public Cell StruckAt { get; internal set; }
    /// <summary>World steps an alerted guard has been held up by other guards on its way to <see cref="LastSeen"/>.</summary>
    internal int Blocked;
    /// <summary>Set the step a guard spots the head: it keeps its facing until its next world step, then turns.</summary>
    internal bool HoldFacing;
    /// <summary>Whether the guard saw the head last step, so a chaser notices the step the head slips out of view.</summary>
    internal bool SawHead;
    /// <summary>Where an alerted guard last saw (or hit) the snake's head: where it heads, until it sees it again.</summary>
    public Cell LastSeen { get; internal set; }
    /// <summary>The route index a returning guard is walking back to: the route cell closest to where it gave up.</summary>
    internal int ReturnIndex;
    public int RouteIndex { get; internal set; }
    /// <summary>Walking its route the other way round, having turned back from a guard that could not get out of its way.</summary>
    internal bool Reversed;
    /// <summary>The route index <paramref name="steps"/> on from where it is, the way it is walking the route.</summary>
    internal int RouteAt(int steps) => ((RouteIndex + (Reversed ? -steps : steps)) % Route.Count + Route.Count) % Route.Count;
    public IReadOnlyList<int> Waits { get; }
    /// <summary>Per route cell, where the guard looks from leaving that cell (after its wait) until it leaves the next.</summary>
    public IReadOnlyList<Cell> Looks { get; }
    /// <summary>Where the guard looks now, as an offset from itself. Its sight cone reaches out to it.</summary>
    public Cell Look { get; internal set; }
    /// <summary>The way the guard faces, in degrees clockwise from north, to the nearest eighth of a turn.</summary>
    public int FacingAngle => Look.EighthAngle;
    /// <summary>A tank: a guard that cannot be eaten, which walks at <see cref="GameConfig.TankSpeed"/>.</summary>
    public bool IsTank { get; }
    /// <summary>Steps it takes to walk one cell. Read live, so settings changed mid-game apply at once.</summary>
    public int Speed => Math.Max(1, IsTank ? _config.TankSpeed : _config.GuardSpeed);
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

    /// <summary>Sets this guard's picks between equally short ways apart from other guards'.</summary>
    internal int Seed { get; init; }

    /// <summary>A copy to try a step on, leaving this guard as it is.</summary>
    /// <summary>The route index of the node a patrolling guard is making for, off the order of its route, because its way was shut. -1 otherwise.</summary>
    internal int Detour = -1;
    public IReadOnlyList<bool>? IsNode { get; }
    internal Guard Copy() => (Guard)MemberwiseClone();

    internal Guard(GuardSpawn spawn, GameConfig config)
    {
        _config = config;
        Route = spawn.Route;
        Room = Level.RoomOriginOf(Route[0]);
        Waits = spawn.Waits;
        IsNode = spawn.IsNode;
        Looks = spawn.Looks;
        IsTank = spawn.IsTank;
        Reset();
    }

    /// <summary>Back to how the guard started the level: first route cell, first look, patrolling, unhurt.</summary>
    /// <param name="at">The route cell to start on, if not the first, where that one cannot be had.</param>
    internal void Reset(int at = 0)
    {
        RouteIndex = at;
        Reversed = false;
        Position = WalkFrom = WalkTo = Route[at];
        WalkProgress = 0;
        // On its first waypoint, facing that waypoint's way.
        Look = Looks[at];
        Mode = GuardMode.Patrol;
        ModeClock = Blocked = StepClock = Stun = 0;
        Crossed = TurnDue = HoldFacing = SawHead = false;
        Detour = -1;
        Rattled = 0;
        LookBeforeRattle = null;
        AttackAt = null;
        Aimed = 0;
        // It does not stand out its first wait: with somewhere to walk to, it sets off on its first step.
        if (Route[RouteAt(1)] != Position) StepClock = Waits[at];
        StrikeTurn = int.MinValue / 2;
    }
}

/// <summary>
/// The whole simulation, free of any rendering or input code.
/// Time runs in steps, one update each: a step is one snake move. The world (guards, grates and every
/// clock they keep) takes its own step every <see cref="GameConfig.EnvironmentFactor"/> snake steps, in the
/// same update as the snake's move. A guard walking a cell in more than one world step counts as being in
/// the cell it walks into from halfway through.
/// Rules: the snake moves one cell at a time, never backwards and never onto its own body.
/// Guards only detect the head. A guard that sees it goes on alert, then runs to the last cell it saw it in,
/// at no more than the snake's pace; a chaser that stays beside the head (a tank: that keeps it in sight) marks
/// its cell and strikes it on the next step, burning a tail segment if the head is still there;
/// and one that gets there and sees nothing looks around, then walks back to the closest point of its route. No two guards
/// share a cell: a patrolling one waits for the way to clear, and turns back along its route if it never would. Guards walk
/// over the tail, which takes up no room. With Gorge, moving the head into a guard from its side or back eats it, once in each room, and
/// feeds the snake; otherwise the way is blocked.
/// The tail is also the snake's health: guards, and fire grates lit as the head finishes a move onto them, take tail segments off, and losing
/// the last one ends the run.
/// Only the room the snake is in is awake: guards and fire grates elsewhere hold still until it enters.
/// Guards of a room the snake leaves go home if the doors and crates let them.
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
    /// <summary>Snake moves, and <see cref="GameConfig.CoilMoves"/> for each coil, which <see cref="MoveScore"/> judges at the exit.</summary>
    public int Moves { get; private set; }
    /// <summary>World steps taken in the whole level.</summary>
    public int Turn { get; private set; }
    /// <summary>
    /// Origin of the room the snake is in. A doorway belongs to two rooms, so this only changes once
    /// the head is inside the next room.
    /// </summary>
    public Cell ActiveRoom { get; private set; }
    /// <summary>World steps a room has been awake for. Its guards and fire grates run on this clock.</summary>
    public int RoomTurn(Cell roomOrigin) => _roomTurns.GetValueOrDefault(roomOrigin);
    public bool IsAwake(Guard guard) => guard.Room == ActiveRoom;
    /// <summary>Colours of the keycards collected so far.</summary>
    public HashSet<int> KeysHeld { get; } = new();
    public int GuardsEaten { get; private set; }
    /// <summary>Whether any guard has been alerted (gone after the snake, "!") this level. Sussing does not count.</summary>
    public bool Alerted { get; private set; }
    public int TimesBurned { get; private set; }
    /// <summary>Burns Heat-Proof Scales took.</summary>
    public int ShieldedBurns { get; private set; }
    public List<Guard> Guards { get; }
    /// <summary>Keycards still lying in the level, with their colour.</summary>
    public Dictionary<Cell, int> Keycards { get; }
    /// <summary>Doors that are still locked, with the colour of keycard that opens them.</summary>
    public Dictionary<Cell, int> LockedDoors { get; }
    /// <summary>Every cell a guard can currently see.</summary>
    public IReadOnlySet<Cell> Vision => _vision;
    /// <summary>The cells of <see cref="Vision"/> in some guard's inner sight, where seeing the head alerts it.</summary>
    public IReadOnlySet<Cell> AlertVision => _alertVision;
    private readonly HashSet<Cell> _alertVision = new();
    /// <summary>Whether the level asks for no trace and none has been left, which earns points at the exit.</summary>
    public bool Traceless => Level.Objectives.Contains(Objective.NoTrace) && IsDone(Objective.NoTrace);
    /// <summary>Whether the level asks for the briefcase and it is being carried, which earns points at the exit.</summary>
    public bool BriefcaseRecovered => Level.Objectives.Contains(Objective.RetrieveBriefcase) && IsDone(Objective.RetrieveBriefcase);
    /// <summary>Whether an objective is met so far (no trace: not yet broken; at the exit, met for good).</summary>
    public bool IsDone(Objective objective) => objective switch
    {
        Objective.CollectAllIntel => Level.Intel.Count > 0 && _intel.Count == 0,
        Objective.RetrieveBriefcase => BriefcaseSlot is not null,
        // No guard alerted, and none killed however it happens: eaten, or shot by Auto Sentry.
        _ => !Alerted && Guards.Count == Level.Guards.Count,
    };
    /// <summary>Every <see cref="Step"/> taken, moving or not.</summary>
    public int StepCount { get; private set; }
    private readonly HashSet<Cell> _splatters = new();
    private readonly List<Cell> _digests = new();
    /// <summary>
    /// The food level: tail segments, counted from the end, full of a digested guard (drawn red). When every
    /// tail segment is full the head is next: filling it grows the tail by one and empties the rest, so a growth
    /// takes <see cref="Length"/> meals.
    /// </summary>
    public int Food { get; private set; }
    /// <summary>The level was cleared with no guard alerted or eaten, which earns a tail segment.</summary>
    public bool GhostBonus => Status == GameStatus.Escaped && !Alerted && GuardsEaten == 0;
    /// <summary>The length to start the next level with: the ghost bonus's segment included.</summary>
    public int CarriedLength => Length + (GhostBonus ? 1 : 0);
    /// <summary>The food to start the next level with: the food level plus any meals still on their way down.</summary>
    public int CarriedFood => _growPops > 0 ? 0 : Food + _digests.Count;
    private readonly List<TailEffect> _effects = new();
    private int _effectIds, _growPops;
    /// <summary>The head has just filled: the new segment comes out on the next move.</summary>
    public bool Growing => _growPops > 0;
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
    /// <param name="powerups">Powerups on tail segments, by segment: 1 is the segment behind the head.</param>
    /// <param name="off">Segments whose passive powerup is switched off.</param>
    /// <param name="upgrades">How many times each carried powerup has been upgraded.</param>
    public Game(Level level, GameConfig? config = null, int? length = null, int food = 0, IReadOnlyDictionary<int, PowerupKind>? powerups = null,
        IEnumerable<int>? off = null, IReadOnlyDictionary<PowerupKind, int>? upgrades = null)
    {
        Level = level;
        Config = config ?? new GameConfig();
        Length = Math.Max(1, length ?? Config.SnakeLength);
        // Food carried from the last level; enough to fill the whole tail grows it straight away.
        Food = Math.Max(0, food);
        if (Length > 1 && Food >= Length)
        {
            Length++;
            Food = 0;
        }
        Equip(powerups, off, upgrades);
        _snake.Add(level.Spawn);
        // The room the snake starts in: the placed room that holds the spawn. A spawn in a doorway on a room's
        // right or bottom wall would otherwise count as the next room over, which may not exist.
        ActiveRoom = level.Rooms.Select(r => r.Origin).Where(o => level.Spawn.X >= o.X && level.Spawn.X <= o.X + Level.RoomStrideX
            && level.Spawn.Y >= o.Y && level.Spawn.Y <= o.Y + Level.RoomStrideY).DefaultIfEmpty(Level.RoomOriginOf(level.Spawn)).First();
        Guards = level.Guards.Select((g, i) => new Guard(g, Config) { Seed = i + 1 }).ToList();
        Keycards = new Dictionary<Cell, int>(level.Keycards);
        LockedDoors = new Dictionary<Cell, int>(level.LockedDoors);
        PlaceCrates(level.Crates);
        _intel.UnionWith(level.Intel);
        _rations.UnionWith(level.Rations);
        Briefcase = level.Briefcase;
        foreach (var (gate, open) in level.Gates)
            if (!open) _shut.Add(gate);
        _restoreRoom = RememberRoom();
        UpdateLinks();
        UpdateVision();
        UpdateAlerts(false);
        // A guard beside the spawn can shut the snake in before its first move.
        CheckTrapped();
    }

    /// <summary>Puts the game back as it was when the snake entered the room it is in (the spawn, in the first).</summary>
    private Action _restoreRoom;

    /// <summary>
    /// Everything a room restart undoes. Only the room the snake is in changes, so this takes the whole game.
    /// What has happened stays happened: alerts, burns, moves and the clocks that animations run on.
    /// </summary>
    private Action RememberRoom()
    {
        var (snake, heading, moved, room) = (_snake.ToArray(), Heading, HasMoved, ActiveRoom);
        var (length, food, growPops, eaten, intelCollected) = (Length, Food, _growPops, GuardsEaten, IntelCollected);
        var roomTurn = RoomTurn(ActiveRoom);
        var (ouroboros, sentry, smashed) = (_ouroborosUsed, _sentryUsed, _wallsSmashed);
        var (echo, cold, coiled, dead) = (_echo, _cold, _coiled, _deadGrates.ToArray());
        var guards = Guards.Select(g => g.Copy()).ToList();
        var (keycards, doors, keys) = (Keycards.ToArray(), LockedDoors.ToArray(), KeysHeld.ToArray());
        var (crates, intel, shut, held) = (_crates.Keys.ToArray(), _intel.ToArray(), _shut.ToArray(), _held.ToArray());
        var (broken, splatters, digests) = (_broken.ToArray(), _splatters.ToArray(), _digests.ToArray());
        var timers = _timers.ToArray();
        var (briefcase, carried) = (Briefcase, BriefcaseSlot);
        var rations = _rations.ToArray();
        var (rattles, shields, gorged) = (_rattlesUsed.ToArray(), _heatShieldsUsed.ToArray(), _gorgedRooms.ToArray());

        static void Fill<T>(ICollection<T> into, IEnumerable<T> from)
        {
            into.Clear();
            foreach (var item in from) into.Add(item);
        }
        return () =>
        {
            Fill(_snake, snake);
            (Heading, HasMoved, ActiveRoom, Length, Food, _growPops) = (heading, moved, room, length, food, growPops);
            (GuardsEaten, IntelCollected, _roomTurns[room]) = (eaten, intelCollected, roomTurn);
            (_ouroborosUsed, _sentryUsed, _wallsSmashed, _echo, _cold, _coiled) = (ouroboros, sentry, smashed, echo, cold, coiled);
            Fill(_deadGrates, dead);
            // Copies again, so the room can be restarted more than once.
            Fill(Guards, guards.Select(g => g.Copy()));
            Fill(Keycards, keycards);
            Fill(LockedDoors, doors);
            Fill(KeysHeld, keys);
            PlaceCrates(crates);
            Fill(_intel, intel);
            Fill(_rations, rations);
            Fill(_shut, shut);
            Fill(_held, held);
            Fill(_timers, timers);
            // A destroyed briefcase stays destroyed.
            (Briefcase, BriefcaseSlot) = BriefcaseLost ? (null, null) : (briefcase, carried);
            Fill(_broken, broken);
            Fill(_splatters, splatters);
            Fill(_digests, digests);
            Fill(_rattlesUsed, rattles);
            Fill(_heatShieldsUsed, shields);
            Fill(_gorgedRooms, gorged);
            _worldWait = 0;
        };
    }

    /// <summary>Whether the room can be restarted: it takes a tail segment, so there must be one.</summary>
    public bool CanRestartRoom => Status is GameStatus.Playing or GameStatus.Trapped && Length > 1;

    /// <summary>
    /// Puts the room back as it was when the snake came in, at the cost of the last tail segment (with any
    /// powerup on it; Body Armour does not take it). Tail and armour lost in the room stay lost. False if it cannot.
    /// </summary>
    public bool RestartRoom()
    {
        if (!CanRestartRoom) return false;
        int length = Length;
        var powerups = _powerups.ToArray();
        _restoreRoom();
        _powerups.Clear();
        foreach (var (slot, kind) in powerups) _powerups[slot] = kind;
        // Back down to the length it had before restarting, unseen: those segments were already lost.
        if (Length > length) LoseTail(Length - length);
        _effects.Clear();
        LoseTail(1);
        Status = GameStatus.Playing;
        AfterAbility();
        return true;
    }

    /// <summary>The snake, crates and button doors as they are now.</summary>
    public PuzzleState Save() => new(_snake.ToArray(), Heading, HasMoved, _crates.Keys.ToArray(), _held.ToArray(), _shut.ToArray(), _timers.ToArray());

    /// <summary>Puts the snake, crates and button doors back as <see cref="Save"/> found them.</summary>
    public void Load(PuzzleState state)
    {
        _snake.Clear();
        _snake.AddRange(state.Snake);
        _coiled = 0;
        Heading = state.Heading;
        HasMoved = state.HasMoved;
        PlaceCrates(state.Crates);
        _held.Clear();
        _held.UnionWith(state.Held);
        _shut.Clear();
        _shut.UnionWith(state.Shut);
        _timers.Clear();
        foreach (var (button, left) in state.Timers) _timers[button] = left;
        Status = GameStatus.Playing;
        ActiveRoom = Level.RoomOriginOf(Head);
    }

    private readonly Dictionary<int, PowerupKind> _powerups = new();
    /// <summary>Powerups on tail segments, by segment (1 is the one behind the head). One lost with its segment is gone.</summary>
    public IReadOnlyDictionary<int, PowerupKind> Powerups => _powerups;
    private readonly HashSet<int> _off = new();
    /// <summary>Segments whose passive powerup is switched off: it does nothing until switched back on.</summary>
    public IReadOnlySet<int> Off => _off;
    /// <summary>The segments whose copy of this powerup is working (switched on and not coiled), from the head end down.</summary>
    private IEnumerable<int> SlotsOf(PowerupKind kind) => _powerups.Where(p => p.Value == kind && !_off.Contains(p.Key) && !IsCoiled(p.Key)).Select(p => p.Key).Order();
    private readonly Dictionary<PowerupKind, int> _upgrades = new();
    /// <summary>How many times each carried powerup has been upgraded. Lost with its segment.</summary>
    public IReadOnlyDictionary<PowerupKind, int> Upgrades => _upgrades;
    public int LevelOf(PowerupKind kind) => _upgrades.GetValueOrDefault(kind);

    private void Equip(IReadOnlyDictionary<int, PowerupKind>? powerups, IEnumerable<int>? off, IReadOnlyDictionary<PowerupKind, int>? upgrades)
    {
        _powerups.Clear();
        foreach (var (slot, kind) in (powerups ?? new Dictionary<int, PowerupKind>()).OrderBy(p => p.Key))
            if (slot >= 1 && slot < Length && (Core.Powerups.Get(kind).Stacks || !_powerups.ContainsValue(kind)))
                _powerups[slot] = kind;
        _off.Clear();
        if (off != null) _off.UnionWith(off.Where(_powerups.ContainsKey));
        _upgrades.Clear();
        foreach (var (kind, level) in upgrades ?? new Dictionary<PowerupKind, int>())
            if (_powerups.ContainsValue(kind)) _upgrades[kind] = Math.Clamp(level, 0, Core.Powerups.Get(kind).Upgrades.Length);
    }

    /// <summary>Replaces what the tail carries: the debug shop, opened mid-level.</summary>
    public void SetPowerups(IReadOnlyDictionary<int, PowerupKind> powerups, IEnumerable<int> off, IReadOnlyDictionary<PowerupKind, int>? upgrades = null)
    {
        var (before, beforeOff, beforeLevels) = (new Dictionary<int, PowerupKind>(_powerups), _off.ToHashSet(), new Dictionary<PowerupKind, int>(_upgrades));
        Equip(powerups, off, upgrades);
        if (beforeOff.SetEquals(_off) && before.Count == _powerups.Count && before.All(p => _powerups.TryGetValue(p.Key, out var k) && k == p.Value)
            && beforeLevels.Count == _upgrades.Count && beforeLevels.All(u => LevelOf(u.Key) == u.Value)) return;
        // A powerup not carried before starts fresh.
        bool New(PowerupKind kind) => !before.ContainsValue(kind);
        if (New(PowerupKind.Ouroboros)) _ouroborosUsed = 0;
        if (New(PowerupKind.AutoSentry)) _sentryUsed = 0;
        if (New(PowerupKind.Sledgehammer)) _wallsSmashed = 0;
        if (New(PowerupKind.Rattle)) { _rattlesUsed.Clear(); _echo = null; }
        if (New(PowerupKind.HeatProofScales)) _heatShieldsUsed.Clear();
        if (Status is not (GameStatus.Playing or GameStatus.Trapped)) return;
        Status = GameStatus.Playing;
        AfterAbility();
    }

    /// <summary>How many of this powerup the tail carries, switched on.</summary>
    public int CountOf(PowerupKind kind) => SlotsOf(kind).Count();
    private int _ouroborosUsed, _sentryUsed, _wallsSmashed;
    private readonly Dictionary<Cell, int> _rattlesUsed = new(), _heatShieldsUsed = new();
    /// <summary>The rooms (by origin) where Gorge has eaten its one guard.</summary>
    private readonly HashSet<Cell> _gorgedRooms = new();

    /// <summary>How many times a powerup with limited uses works, per level or per room, as upgraded.</summary>
    private int Uses(PowerupKind kind) => kind switch
    {
        PowerupKind.Ouroboros => 1 + LevelOf(kind),
        PowerupKind.Rattle => LevelOf(kind) >= 1 ? 2 : 1,
        PowerupKind.AutoSentry => LevelOf(kind) switch { 0 => 1, 1 or 2 => 2, _ => 3 },
        PowerupKind.HeatProofScales => LevelOf(kind) switch { 0 => 1, 1 or 2 => 2, _ => 3 },
        PowerupKind.Gorge => 1,
        _ => 0,
    };

    private int Used(PowerupKind kind) => kind switch
    {
        PowerupKind.Ouroboros => _ouroborosUsed,
        PowerupKind.Rattle => _rattlesUsed.GetValueOrDefault(ActiveRoom),
        PowerupKind.AutoSentry => _sentryUsed,
        PowerupKind.HeatProofScales => _heatShieldsUsed.GetValueOrDefault(ActiveRoom),
        PowerupKind.Gorge => _gorgedRooms.Contains(ActiveRoom) ? 1 : 0,
        _ => 0,
    };

    /// <summary>Whether the powerup on this segment has been used up, for now.</summary>
    public bool IsSpent(int slot) => _powerups.TryGetValue(slot, out var kind) && Uses(kind) > 0 && Used(kind) >= Uses(kind);

    /// <summary>The first segment, from the head end, with a copy that is switched on and not spent.</summary>
    public int? ReadySlot(PowerupKind kind) => SlotsOf(kind).Where(s => !IsSpent(s)).Select(s => (int?)s).FirstOrDefault();

    /// <summary>Switches the passive powerup on a segment off, or back on. Takes no step. False if it cannot.</summary>
    public bool Toggle(int slot)
    {
        if (Status != GameStatus.Playing || IsCoiled(slot) || !_powerups.TryGetValue(slot, out var kind) || Core.Powerups.Get(kind).IsActive) return false;
        if (!_off.Remove(slot)) _off.Add(slot);
        AfterAbility();
        return true;
    }

    /// <summary>Uses left of an active powerup: Ouroboros this level, Rattle in this room.</summary>
    public int UsesLeft(PowerupKind kind) => Core.Powerups.Get(kind).IsActive && CountOf(kind) > 0 ? Math.Max(0, Uses(kind) - Used(kind)) : 0;

    private readonly List<SentryShot> _shots = new();
    /// <summary>Auto Sentry's shots this level.</summary>
    public IReadOnlyList<SentryShot> Shots => _shots;

    /// <summary>Auto Sentry: a guard (not a tank) that has just started chasing is shot, if there is a shot left.</summary>
    private bool Sentry(Guard g)
    {
        if (g.IsTank || ReadySlot(PowerupKind.AutoSentry) is not { } slot) return false;
        _sentryUsed++;
        _shots.Add(new SentryShot(_shots.Count, CellOf(slot), g.Position, StepCount));
        _splatters.Add(g.Position);
        Guards.Remove(g);
        return true;
    }

    /// <summary>Set while <see cref="NextGuardCells"/> tries a world step: a guard reaching the head does nothing to it.</summary>
    private bool _peeking;

    /// <summary>
    /// Trajectory Analysis: each move to another cell a guard will make in the next world step (two, once
    /// upgraded), taking the snake to stay where it is.
    /// </summary>
    public IReadOnlyList<(Guard Guard, Cell From, Cell To)> NextGuardCells()
    {
        var moves = new List<(Guard, Cell, Cell)>();
        var at = Guards.Select(g => g.Position).ToList();
        Peek(LevelOf(PowerupKind.TrajectoryAnalysis) >= 1 ? 2 : 1, (real, copies) =>
        {
            for (int i = 0; i < real.Count; i++)
                if (copies[i].Position != at[i])
                {
                    moves.Add((real[i], at[i], copies[i].Position));
                    at[i] = copies[i].Position;
                }
        });
        return moves;
    }

    /// <summary>Trajectory Analysis: every cell some guard will see after the next world step.</summary>
    public IReadOnlySet<Cell> NextVision()
    {
        var cells = new HashSet<Cell>();
        Peek(1, (_, copies) => cells.UnionWith(copies.SelectMany(VisibleCells)));
        return cells;
    }

    /// <summary>
    /// The guards that will turn on the next world step, each with the way it will then face, in degrees
    /// clockwise from north. A guard that turns and walks off in the same step counts. Alerted guards are left
    /// out: their turns follow the snake.
    /// </summary>
    public IReadOnlyDictionary<Guard, int> NextTurns()
    {
        var turns = new Dictionary<Guard, int>();
        Peek(1, (real, copies) =>
        {
            for (int i = 0; i < real.Count; i++)
                if (IsAwake(real[i]) && !real[i].IsAlerted && copies[i].FacingAngle != real[i].FacingAngle)
                    turns[real[i]] = copies[i].FacingAngle;
        });
        return turns;
    }

    /// <summary>Runs the guards' own steps on copies of them, showing them after each.</summary>
    private void Peek(int steps, Action<List<Guard>, List<Guard>> look)
    {
        var real = Guards.ToList();
        var copies = real.Select(g => g.Copy()).ToList();
        int turn = Turn, roomTurn = RoomTurn(ActiveRoom);
        var crates = _crates.ToArray();
        Guards.Clear();
        Guards.AddRange(copies);
        _peeking = true;
        try
        {
            for (int i = 0; i < steps; i++)
            {
                StepWorld();
                RunConveyors(head: false);
                look(real, copies);
            }
        }
        finally
        {
            _peeking = false;
            Guards.Clear();
            Guards.AddRange(real);
            Turn = turn;
            _roomTurns[ActiveRoom] = roomTurn;
            _crates.Clear();
            foreach (var (at, id) in crates) _crates[at] = id;
        }
    }

    /// <summary>
    /// How far guards see, inner and outer sight together: a cell less with Low Profile (two upgraded), never under one
    /// (unless the settings give them no sight at all).
    /// </summary>
    public int Sight
    {
        get
        {
            int full = Math.Max(0, Config.GuardAlertSight) + Math.Max(0, Config.GuardSussSight);
            return full <= 0 ? 0 : Math.Max(1, full - (CountOf(PowerupKind.LowProfile) > 0 ? 1 + LevelOf(PowerupKind.LowProfile) : 0));
        }
    }
    /// <summary>How far a guard's inner sight reaches: <see cref="GameConfig.GuardAlertSight"/>, cut short where Low Profile shortens the whole sight.</summary>
    public int AlertSight => Math.Min(Math.Max(0, Config.GuardAlertSight), Sight);
    /// <summary>Whether <paramref name="c"/>, a cell the guard sees, is in its inner sight.</summary>
    private bool InAlertSight(Guard g, Cell c) => InCone(g.Look, c - g.Position, AlertSight, Config.BoxSight);

    /// <summary>Works out sight again after a setting changes it, without waiting for the next step.</summary>
    public void RefreshVision() => UpdateVision();

    /// <summary>
    /// Ouroboros: the snake swaps ends, the tip of its tail becoming its head, and faces the way that end was
    /// going. Powerups stay on their segments, counted from the new head. Takes no step. False if it cannot.
    /// </summary>
    /// <param name="slot">The copy to use; the first ready one if not given.</param>
    public bool UseOuroboros(int? slot = null)
    {
        slot ??= ReadySlot(PowerupKind.Ouroboros);
        if (!CanUseOuroboros || slot is not { } s || !IsReady(PowerupKind.Ouroboros, s)) return false;
        _ouroborosUsed++;
        SwapEnds();
        EnterRoomOfHead();
        AfterAbility();
        return true;
    }

    /// <summary>Not while a guard is on the tail tip: the head cannot stand where a guard does.</summary>
    private bool CanUseOuroboros => Status == GameStatus.Playing && UsesLeft(PowerupKind.Ouroboros) > 0 && _snake.Count >= 2
        && !Guards.Any(g => g.Position == _snake[^1]);

    private void SwapEnds()
    {
        _snake.Reverse();
        var d = Head - _snake[1];
        Heading = DirExtensions.All.First(x => x.Dx() == d.X && x.Dy() == d.Y);
        HasMoved = true;
    }

    private bool IsReady(PowerupKind kind, int slot) => SlotsOf(kind).Contains(slot) && !IsSpent(slot);

    /// <summary>Rattle: every awake guard in the room looks at the cell its segment is on. Takes no step. False if it cannot.</summary>
    /// <param name="slot">The copy to use; the first ready one if not given.</param>
    public bool UseRattle(int? slot = null)
    {
        slot ??= ReadySlot(PowerupKind.Rattle);
        if (Status != GameStatus.Playing || slot is not { } s || !IsReady(PowerupKind.Rattle, s)) return false;
        _rattlesUsed[ActiveRoom] = _rattlesUsed.GetValueOrDefault(ActiveRoom) + 1;
        var at = CellOf(s);
        Rattle(at);
        // Upgraded twice, the cell rattles again once this has worn off and five more turns have passed.
        if (LevelOf(PowerupKind.Rattle) >= 2) _echo = (at, Math.Max(0, Config.RattleSteps) + EchoDelay);
        AfterAbility();
        return true;
    }

    private const int EchoDelay = 5;
    /// <summary>A Rattle still to sound again in this room: its cell, and the world steps until then.</summary>
    private (Cell At, int Clock)? _echo;

    private void Rattle(Cell at)
    {
        TurnGuardsTo(at);
        // An alerted guard keeps its eyes on where it saw the head, so it is not held.
        foreach (var g in Guards)
            if (IsAwake(g) && !g.IsStunned && !g.IsAlerted) g.Rattled = Math.Max(0, Config.RattleSteps);
    }

    private void TurnGuardsTo(Cell at)
    {
        foreach (var g in Guards)
            if (IsAwake(g) && !g.IsStunned && g.Position != at)
            {
                if (!g.IsAlerted) g.LookBeforeRattle ??= g.Look;
                g.Look = at - g.Position;
            }
    }

    /// <summary>Whether a ready Rattle would leave a guard beside the head open to a bite.</summary>
    private bool RattleFrees()
    {
        var looks = Guards.Select(g => (g.Look, g.LookBeforeRattle)).ToList();
        bool frees = false;
        foreach (int slot in SlotsOf(PowerupKind.Rattle).Where(s => !IsSpent(s)))
        {
            TurnGuardsTo(CellOf(slot));
            // Its back is turned, or it now sees the head from far enough to suss: Gorge can eat a sussing guard from any side.
            frees |= DirExtensions.All.Any(d => CanMove(d, stayersOnly: true) || (ReadySlot(PowerupKind.Gorge) != null && !Backwards(d)
                && Guards.Any(g => g.Position == Head.Step(d) && !g.IsTank && !_snake.Contains(g.Position)
                    && g.Mode != GuardMode.Chase && VisibleCells(g).Contains(Head) && !InAlertSight(g, Head))));
            for (int i = 0; i < Guards.Count; i++) (Guards[i].Look, Guards[i].LookBeforeRattle) = looks[i];
        }
        return frees;
    }

    /// <summary>After an ability or a room restart: the guards look again, and the snake may have reached the exit or be stuck.</summary>
    private void AfterAbility()
    {
        // Ouroboros can change rooms, which sends guards home, on or off buttons.
        UpdateLinks();
        UpdateVision();
        if (Level[Head] == Tile.Exit) { Status = GameStatus.Escaped; return; }
        UpdateAlerts(false);
        CheckTrapped();
    }

    /// <summary>Entering a room wakes it; the room left behind goes to sleep, its living guards walking home.</summary>
    private void EnterRoomOfHead()
    {
        if (Level.IsOnRoomBorder(Head))
        {
            // In a doorway: whoever stands just inside the next room makes way before the head gets there.
            var beyond = Head.Step(Heading);
            if (Level.RoomOriginOf(beyond) != ActiveRoom) ClearEntrance(beyond);
            return;
        }
        if (Level.RoomOriginOf(Head) == ActiveRoom) return;
        // Doors as the snake leaves them, to judge who can get home.
        UpdateLinks();
        // The doorway it left by: its segment nearest the head on a wall line, or just behind the head.
        _echo = null;
        SendHome(ActiveRoom, _snake.Where(Level.IsOnRoomBorder).Append(Head.Step(Heading.Opposite())).First());
        ActiveRoom = Level.RoomOriginOf(Head);
        ClearEntrance(Head);
        _restoreRoom = RememberRoom();
    }

    /// <summary>World steps a guard that was chasing watches the doorway the snake left by, once the snake is back.</summary>
    private const int WatchSteps = 3;

    /// <summary>
    /// The guards of the room left behind are back on their posts, calm and unhurt. One cut off from its post
    /// by a door or crate takes the first node of its patrol it can reach, or else stays where it is, and
    /// walks back once the way opens. One that was chasing stands watching <paramref name="door"/>.
    /// </summary>
    private void SendHome(Cell room, Cell door)
    {
        var guards = Guards.Where(g => g.Room == room).ToList();
        var homes = guards.ToDictionary(g => g, g =>
        {
            var reach = Distances(g, g.Position, null);
            return Enumerable.Range(0, g.Route.Count)
                .Where(i => g.IsNode?[i] != false && reach.ContainsKey(g.Route[i]) && !_crates.ContainsKey(g.Route[i])
                    && (i == 0 || !guards.Any(o => o != g && o.Route[0] == g.Route[i])))
                .ToList();
        });
        var stays = guards.Where(g => homes[g].Count == 0).ToHashSet();
        var post = new Dictionary<Guard, int>();
        // No two on one cell: a guard left with no free node stays put, and the others pick again around it.
        for (bool again = true; again;)
        {
            again = false;
            post.Clear();
            var taken = stays.Select(g => g.Position).ToHashSet();
            foreach (var g in guards.Where(g => !stays.Contains(g)))
            {
                var free = homes[g].Where(i => !taken.Contains(g.Route[i])).Take(1).ToList();
                if (free.Count == 0)
                {
                    again = stays.Add(g);
                    break;
                }
                post[g] = free[0];
                taken.Add(g.Route[free[0]]);
            }
        }
        foreach (var g in guards)
        {
            bool chased = g.Mode is GuardMode.Chase or GuardMode.Search;
            if (post.TryGetValue(g, out int at)) g.Reset(at);
            else
            {
                var (here, look) = (g.Position, g.Look);
                g.Reset();
                g.Position = g.WalkFrom = g.WalkTo = here;
                g.Look = look;
                g.StepClock = 0;
                g.Mode = GuardMode.Return;
                g.ReturnIndex = ClosestRouteIndex(g);
            }
            g.SawHead = false;
            if (!chased) continue;
            // Frozen with the room, so the watch runs from the snake's return.
            g.Mode = GuardMode.Search;
            g.ModeClock = WatchSteps;
            g.LastSeen = door;
            Face(g, door);
        }
    }

    /// <summary>
    /// Coming back to a room, no guard stands on or beside <paramref name="entry"/>, the cell the snake arrives
    /// on, if further along its patrol there is somewhere else to be. A first visit plays as laid out. Guards
    /// cut off from their patrol stay where they are, and none is moved onto or off a button.
    /// </summary>
    private void ClearEntrance(Cell entry)
    {
        var room = Level.RoomOriginOf(entry);
        if (RoomTurn(room) == 0) return;
        bool Beside(Cell c) => Math.Abs(c.X - entry.X) + Math.Abs(c.Y - entry.Y) <= 1;
        foreach (var g in Guards.Where(g => g.Room == room && g.Mode != GuardMode.Return && Beside(g.Position) && !Level.Buttons.ContainsKey(g.Position)))
        {
            var reach = Distances(g, g.Position, null);
            for (int k = 1; k < g.Route.Count; k++)
            {
                int i = g.RouteAt(k);
                var c = g.Route[i];
                if (Beside(c) || !reach.ContainsKey(c) || _crates.ContainsKey(c) || Level.Buttons.ContainsKey(c) || Guards.Any(o => o.Position == c)) continue;
                g.RouteIndex = i;
                g.Position = g.WalkFrom = g.WalkTo = c;
                g.StepClock = 0;
                if (g.Mode == GuardMode.Search) Face(g, g.LastSeen);
                else g.Look = g.Looks[i];
                break;
            }
        }
    }

    /// <summary>Whether a guard can see through this cell: open floor, and not a tail segment that screens this look.</summary>
    private bool SeeThrough(Cell c, bool screened) => IsOpen(c) && !(screened && c != Head && _snake.Contains(c));

    /// <summary>Floor that is not behind a locked door. Locked doors block movement and sight.</summary>
    public bool IsOpen(Cell c) => (Level.IsWalkable(c) || _broken.Contains(c)) && !LockedDoors.ContainsKey(c) && !_shut.Contains(c) && !_crates.ContainsKey(c);

    private readonly HashSet<Cell> _broken = new();
    /// <summary>Destructible walls smashed this level: floor from then on.</summary>
    public IReadOnlySet<Cell> Broken => _broken;
    private bool IsCracked(Cell c) => Level.Breakables.Contains(c) && !_broken.Contains(c);
    private bool CanBreak(Cell c) => CountOf(PowerupKind.Sledgehammer) > 0 && (IsCracked(c) || IsSmashable(c));
    /// <summary>A plain wall inside a room, while an upgraded Sledgehammer has a swing left for one.</summary>
    private bool IsSmashable(Cell c) => _wallsSmashed < LevelOf(PowerupKind.Sledgehammer) && Level[c] == Tile.Wall
        && !Level.IsOnRoomBorder(c) && !Level.Breakables.Contains(c) && !_broken.Contains(c);

    /// <summary>Where the briefcase lies, or null while it is carried, destroyed or not in this level.</summary>
    public Cell? Briefcase { get; private set; }
    /// <summary>The tail segment carrying the briefcase (1 is the one behind the head).</summary>
    public int? BriefcaseSlot { get; private set; }
    /// <summary>The segment carrying the briefcase was destroyed, and it with it.</summary>
    public bool BriefcaseLost { get; private set; }
    /// <summary>The <see cref="StepCount"/> the head last walked over the briefcase with no empty segment to take it.</summary>
    public int BriefcaseRefusedStep { get; private set; } = int.MinValue / 2;

    /// <summary>Takes the briefcase onto the empty segment nearest the head: one with no powerup. Food on it does not count.</summary>
    private void PickUpBriefcase()
    {
        if (Head != Briefcase) return;
        for (int slot = 1; slot < Length; slot++)
            if (!_powerups.ContainsKey(slot))
            {
                (Briefcase, BriefcaseSlot) = (null, slot);
                return;
            }
        BriefcaseRefusedStep = StepCount;
    }

    /// <summary>Puts the briefcase down under the segment carrying it. Takes no step. False if it cannot.</summary>
    public bool DropBriefcase()
    {
        if (Status != GameStatus.Playing || BriefcaseSlot is not { } slot) return false;
        (Briefcase, BriefcaseSlot) = (CellOf(ShownSlot(slot)), null);
        return true;
    }

    /// <summary>The crates by cell, each with a number that stays with it as it moves.</summary>
    private readonly Dictionary<Cell, int> _crates = new();
    private int _crateIds;
    /// <summary>The number of the crate the head pushed on this step.</summary>
    private int? _pushed;
    private readonly HashSet<Cell> _intel = new();
    /// <summary>Intel still lying in the level. The head picks one up by moving onto it.</summary>
    public IReadOnlyCollection<Cell> Intel => _intel;
    /// <summary>Intel picked up this level.</summary>
    public int IntelCollected { get; private set; }
    /// <summary>
    /// Where the crates are now. A crate blocks guards and their sight like a wall, presses a button it sits
    /// on, and moves a cell when the head pushes into it.
    /// </summary>
    public IReadOnlyCollection<Cell> Crates => _crates.Keys;

    /// <summary>
    /// The crates with their numbers, in number order, so a move can be told apart from one crate going and another
    /// coming. Crates put back by a restart get new numbers.
    /// </summary>
    public IEnumerable<(int Id, Cell At)> NumberedCrates => _crates.OrderBy(c => c.Value).Select(c => (c.Value, c.Key));

    private void PlaceCrates(IEnumerable<Cell> cells)
    {
        _crates.Clear();
        foreach (var at in cells) _crates[at] = ++_crateIds;
    }

    private void MoveCrate(Cell from, Cell to)
    {
        if (_crates.Remove(from, out int id)) _crates[to] = id;
    }

    /// <summary>
    /// Whether the head can push the crate at <paramref name="crate"/> one cell <paramref name="dir"/>: into an
    /// open floor cell of the same room (never a doorway or the next room), clear of guards, the snake,
    /// keycards and the exit.
    /// </summary>
    private bool CanPush(Cell crate, Dir dir, bool stayersOnly = false)
    {
        var to = crate.Step(dir);
        return IsOpen(to) && !Level.IsOnRoomBorder(to) && Level.RoomOriginOf(to) == Level.RoomOriginOf(crate)
            && Level[to] != Tile.Exit && !Keycards.ContainsKey(to) && to != Briefcase && !_snake.Contains(to)
            && !Guards.Any(g => (g.Position == to || g.WalkTo == to) && (!stayersOnly || Stays(g)));
    }

    private readonly HashSet<Cell> _rations = new();
    /// <summary>Rations still lying in the level. The head eats one by moving onto it: a meal, like a guard.</summary>
    public IReadOnlyCollection<Cell> Rations => _rations;

    private readonly HashSet<Cell> _shut = new(), _pressed = new(), _held = new(), _triggered = new();
    /// <summary>World steps each timed button stays pressed once nothing is on it.</summary>
    private readonly Dictionary<Cell, int> _timers = new();
    /// <summary>
    /// Whether the door, grate or conveyor at <paramref name="c"/> is triggered now: every button linked to it is
    /// pressed, or it remains activated and has been triggered once.
    /// </summary>
    public bool IsTriggered(Cell c) => _triggered.Contains(c);
    /// <summary>The last step on which a conveyor moved the snake or a crate, or null if none has.</summary>
    public BeltRide? LastRide { get; private set; }
    /// <summary>Whether the conveyor carries what stands on it now.</summary>
    public bool IsRunning(ConveyorDef belt) => belt.On != IsTriggered(belt.At);
    /// <summary>Whether a button-worked door is open now.</summary>
    public bool IsGateOpen(Cell c) => Level.Gates.ContainsKey(c) && !_shut.Contains(c);
    /// <summary>Whether a button is pressed: something lies on it, its timer is running, or it triggered a door that keeps its state.</summary>
    public bool IsPressed(Cell button) => _pressed.Contains(button);
    /// <summary>
    /// The number a timed button shows: the steps it will stay pressed once left, counting down while its
    /// timer runs. Null for a button with no timer, and for one held down for good.
    /// </summary>
    public int? CountdownOf(Cell button)
    {
        if (!Level.ButtonTimers.TryGetValue(button, out int timer)) return null;
        if (_timers.TryGetValue(button, out int left)) return Math.Min(left + 1, timer);
        return IsPressed(button) ? null : timer;
    }
    /// <summary>Whether a button is pressed, lighting its links.</summary>
    public bool IsActive(Cell button) => _pressed.Contains(button);

    /// <summary>
    /// Presses the buttons the snake, a crate or a guard is on, and triggers what they are linked to: that is while every
    /// button linked to it is pressed. One that remains activated stays triggered once it is, holding its
    /// buttons down. A door is the other way from how it starts while triggered, but one that would shut on anything
    /// standing there (the snake, a crate or a guard) stays open until its cell is clear.
    /// A timed button stays pressed for that many world steps after it is left; <paramref name="tick"/> counts one
    /// of them off the buttons of the room the snake is in.
    /// </summary>
    private void UpdateLinks(bool tick = false)
    {
        if (Level.Buttons.Count == 0 && Level.Gates.Count == 0) return;
        var feeds = Level.Buttons.SelectMany(b => b.Value.Select(t => (Button: b.Key, Target: t))).ToLookup(l => l.Target, l => l.Button);
        _pressed.Clear();
        foreach (var b in Level.Buttons.Keys)
        {
            if (_snake.Contains(b) || _crates.ContainsKey(b) || Guards.Any(g => g.Position == b))
            {
                _pressed.Add(b);
                if (Level.ButtonTimers.TryGetValue(b, out int timer)) _timers[b] = timer;
            }
            else if (_timers.TryGetValue(b, out int left))
            {
                if (tick && Level.RoomOriginOf(b) == ActiveRoom && left-- == 0) _timers.Remove(b);
                else
                {
                    _timers[b] = left;
                    _pressed.Add(b);
                }
            }
        }
        foreach (var target in feeds)
            if (Level.Holds.Contains(target.Key) && target.All(_pressed.Contains))
                _held.Add(target.Key);
        foreach (var target in _held) _pressed.UnionWith(feeds[target]);
        _triggered.Clear();
        _triggered.UnionWith(_held);
        _triggered.UnionWith(feeds.Where(t => t.All(_pressed.Contains)).Select(t => t.Key));
        foreach (var (gate, startsOpen) in Level.Gates)
        {
            bool shut = startsOpen == _triggered.Contains(gate);
            if (shut && (_snake.Contains(gate) || _crates.ContainsKey(gate) || Guards.Any(g => g.Position == gate))) shut = false;
            if (shut) _shut.Add(gate); else _shut.Remove(gate);
        }
    }

    /// <summary>Whether the head can be carried one cell <paramref name="dir"/>: not back into its neck, and only into a clear cell.</summary>
    private bool CanCarryHead(Dir dir)
    {
        var to = Head.Step(dir);
        if (Backwards(dir) || !IsOpen(to) || Guards.Any(g => g.Position == to)) return false;
        // The tail tip moves out of the way unless the snake is still growing.
        int solid = _snake.Count < Length ? _snake.Count : _snake.Count - 1;
        return _snake.IndexOf(to) is var i && (i < 0 || i >= solid);
    }

    /// <summary>Whether a standing guard can be carried one cell <paramref name="dir"/>: it stays in its room, out of doorways.</summary>
    private bool CanCarry(Guard g, Dir dir)
    {
        var to = g.Position.Step(dir);
        return IsOpen(to) && to != Head && !Level.IsOnRoomBorder(to) && Level.RoomOriginOf(to) == g.Room && !Guards.Any(o => o.Position == to);
    }

    /// <summary>
    /// A guard is carried a cell. Alerted, it goes on from there. On patrol, carried to the next cell of its route it
    /// is simply further along, and anywhere else it walks back to its route.
    /// </summary>
    private void Carry(Guard g, Dir dir)
    {
        var to = g.Position.Step(dir);
        g.Position = to;
        StopWalk(g);
        g.TurnDue = false;
        if (g.Mode == GuardMode.Patrol)
        {
            if (g.Detour < 0 && g.Route.Count > 1 && to == g.Route[g.RouteAt(1)])
            {
                g.RouteIndex = g.RouteAt(1);
                g.TurnDue = !g.Reversed;
            }
            else
            {
                g.Detour = -1;
                g.ReturnIndex = ClosestRouteIndex(g);
                g.Mode = GuardMode.Return;
            }
        }
        Envenom(g);
    }

    /// <summary>A guard on the cell, done walking: one still on its way there is carried once it arrives.</summary>
    private Guard? StandingGuard(Cell c) => Guards.FirstOrDefault(g => g.Position == c && g.WalkTo == g.WalkFrom);

    /// <summary>
    /// The running conveyors of the room the snake is in carry what stands on them one cell each, after the snake's
    /// move and the guards' steps. Each thing is carried once however many belts lie ahead, and one in the way of
    /// another goes first if it can.
    /// </summary>
    private void RunConveyors(bool head)
    {
        var room = ActiveRoom;
        var belts = Level.Conveyors.Values.Where(b => Level.RoomOriginOf(b.At) == room && IsRunning(b)).ToList();
        if (belts.Count == 0) return;
        var crates = belts.Where(b => _crates.ContainsKey(b.At)).ToList();
        var guards = belts.Select(b => (Belt: b, Guard: StandingGuard(b.At))).Where(r => r.Guard != null).ToList();
        var under = head ? belts.FirstOrDefault(b => b.At == Head) : null;
        // As things are before the ride, for the view.
        var segments = head ? Enumerable.Range(0, Length).Select(CellOf).ToArray() : Array.Empty<Cell>();
        var heading = Heading;
        var carried = new Dictionary<int, Cell>();
        bool rode = false;
        bool moved;
        do
        {
            moved = false;
            for (int i = crates.Count - 1; i >= 0; i--)
                if (CanPush(crates[i].At, crates[i].Dir))
                {
                    carried[_crates[crates[i].At]] = crates[i].At;
                    MoveCrate(crates[i].At, crates[i].At.Step(crates[i].Dir));
                    crates.RemoveAt(i);
                    moved = true;
                }
            for (int i = guards.Count - 1; i >= 0; i--)
                if (CanCarry(guards[i].Guard!, guards[i].Belt.Dir))
                {
                    Carry(guards[i].Guard!, guards[i].Belt.Dir);
                    guards.RemoveAt(i);
                    moved = true;
                }
            // Last, as it can take the snake into another room.
            if (under != null && CanCarryHead(under.Dir))
            {
                Advance(Head.Step(under.Dir), under.Dir);
                under = null;
                rode = true;
                // Carried onto a grate, the head burns as when it moves there.
                _landed = true;
                moved = true;
            }
        } while (moved && ActiveRoom == room);
        // Not for a look ahead, which carries no head.
        if (head && (rode || carried.Count > 0)) LastRide = new(StepCount, segments, heading, carried, rode || _pushed is { } pushed && carried.ContainsKey(pushed));
    }

    /// <summary>Whether a belt in this room would move something on the next world step.</summary>
    private bool BeltsCanCarry() => Level.Conveyors.Values.Any(b => Level.RoomOriginOf(b.At) == ActiveRoom && IsRunning(b)
        && (b.At == Head && CanCarryHead(b.Dir) || _crates.ContainsKey(b.At) && CanPush(b.At, b.Dir) || StandingGuard(b.At) is { } g && CanCarry(g, b.Dir)));

    /// <summary>Whether the snake can move this way on its next step.</summary>
    public bool CanMove(Dir dir) => CanMove(dir, stayersOnly: false);

    /// <summary>The way back into the neck. A snake folded up into its head has none, and may turn right round.</summary>
    public bool Backwards(Dir dir) => HasMoved && _snake.Count > 1 && dir == Heading.Opposite();

    /// <summary>Whether the snake can coil: there is a tail segment out to pull in, or it is <see cref="IsStuck"/>.</summary>
    public bool CanCoil => Status == GameStatus.Playing && (_snake.Count > 1 || IsStuck);

    // Coiling pulls in the segment nearest the head first; the rest of the tail slides up behind the head, and
    // the last one pulled in is the first to come back out. CellOf, IsCoiled and Coil hold that order.
    private int _coiled;
    /// <summary>Whether this segment (1 is the one behind the head) is coiled into the head, its powerup disabled.</summary>
    public bool IsCoiled(int slot) => slot >= 1 && slot <= _coiled;
    /// <summary>Whether this segment has a cell of its own: not coiled, and not still to come out as on entering a level.</summary>
    public bool IsSegmentOut(int slot) => slot > _coiled && slot - _coiled < _snake.Count;
    /// <summary>The cell segment <paramref name="slot"/> is in: the head's while coiled, the tip's while still to come out.</summary>
    public Cell CellOf(int slot) => slot <= _coiled ? Head : _snake[Math.Min(slot - _coiled, _snake.Count - 1)];
    /// <summary>The segment that <paramref name="slot"/> is shown on: itself if out, else the nearest one that is.</summary>
    public int ShownSlot(int slot) => _snake.Count == 1 ? slot : Math.Clamp(slot, _coiled + 1, _coiled + _snake.Count - 1);

    /// <summary>Folded right up with no move: it can only pass turns until the world lets it out.</summary>
    public bool IsStuck { get; private set; }
    private int _stuckTurns;
    // shortcut: a world that keeps changing but never frees the snake ends the run after this many turns, rather than being searched.
    private const int MaxStuckTurns = 50;

    /// <summary>
    /// Pulls the segment behind the head into it. It is not lost: it comes out again as the snake moves on. Its
    /// food is kept: a full segment comes back full, and a meal passing through stays on its cell.
    /// </summary>
    private void Coil()
    {
        // A stuck snake is folded right up already: the turn just passes.
        if (_snake.Count == 1) return;
        _coiled++;
        var tip = _snake[^1];
        _snake.RemoveAt(_snake.Count - 1);
        if (_snake.Contains(tip)) return;
        for (int i = 0; i < _digests.Count; i++)
            if (_digests[i] == tip) _digests[i] = _snake[^1];
    }

    /// <param name="stayersOnly">True to count only the guards in the way that will never move off (<see cref="Stays"/>).</param>
    private bool CanMove(Dir dir, bool stayersOnly)
    {
        if (Status != GameStatus.Playing) return false;
        var body = _snake;
        if (Backwards(dir)) return false;
        var target = body[0].Step(dir);
        if (!IsOpen(target) && !(_crates.ContainsKey(target) && CanPush(target, dir, stayersOnly)) && !CanBreak(target)
            // A Sledgehammer that is switched off can be switched on, so it does not count as trapped.
            && !(stayersOnly && (IsCracked(target) || IsSmashable(target)) && _powerups.Any(p => p.Value == PowerupKind.Sledgehammer && !IsCoiled(p.Key)))) return false;
        // A guard blocks the way unless it can be eaten. A switched off Gorge can be switched on, so it does not count as trapped.
        bool gorge = ReadySlot(PowerupKind.Gorge) != null || stayersOnly && !_gorgedRooms.Contains(ActiveRoom)
            && _powerups.Any(p => p.Value == PowerupKind.Gorge && !IsCoiled(p.Key));
        if (Guards.Any(g => g.Position == target && !(gorge && CanEat(g, dir)) && (!stayersOnly || Stays(g)))) return false;
        // The tail tip moves out of the way unless the snake is still growing.
        int solid = body.Count < Length ? body.Count : body.Count - 1;
        for (int i = 0; i < solid; i++)
            if (body[i] == target) return false;
        return true;
    }

    /// <summary>
    /// Whether a guard in the way is there for good. In turn-based play the world only steps when the snake
    /// moves, so a snake that cannot move leaves every guard where it is. In real time guards walk on (or
    /// attack), so only a tank posted on one cell stays.
    /// </summary>
    private bool Stays(Guard g) => Config.TurnBased || (g.IsTank && g.Mode == GuardMode.Patrol && g.Route.All(c => c == g.Position));

    /// <summary>
    /// The snake is stuck when no neighbouring cell will let it in, it has nothing to fold and no Rattle would
    /// change that. It may then pass turns (<see cref="IsStuck"/>). It is trapped, ending the run, only if that
    /// could never free it.
    /// </summary>
    private void CheckTrapped()
    {
        IsStuck = false;
        if (Status != GameStatus.Playing) return;
        // Coiling lets guards move on and pulls the tail out of the way; it runs out, and this is asked again.
        // Rattle can turn a guard's back to the snake, for Gorge to eat. (Ouroboros needs a tail out.)
        if (DirExtensions.All.Any(d => CanMove(d, stayersOnly: true)) || _snake.Count > 1 || RattleFrees())
        {
            _stuckTurns = 0;
            return;
        }
        // With every awake guard posted for good, no turn changes anything.
        // A running button timer can change a door too, and a belt can carry something out of the way.
        bool changing = Guards.Any(g => IsAwake(g) && !IsFixed(g)) || _timers.Keys.Any(b => Level.RoomOriginOf(b) == ActiveRoom) || BeltsCanCarry();
        if (changing && _stuckTurns < MaxStuckTurns) IsStuck = true;
        else Status = GameStatus.Trapped;
    }

    /// <summary>A guard that will stand and look the same way for as long as nothing disturbs it.</summary>
    private static bool IsFixed(Guard g) => g.Mode == GuardMode.Patrol && !g.IsStunned && g.Rattled == 0 && g.LookBeforeRattle is null
        && g.Route.All(c => c == g.Position) && g.Looks.All(l => l == g.Look);

    /// <summary>Moves' worth of Cold Blood left from the last coil.</summary>
    private int _cold;
    /// <summary>Cold Blood: guards cannot see the head, after a coil, while its segment is still out.</summary>
    public bool Hidden => _cold > 0 && ReadySlot(PowerupKind.ColdBlood) is { } slot && IsSegmentOut(slot);

    /// <summary>Whether the snake moved into a new cell on this step.</summary>
    private bool _landed;
    /// <summary>Snake steps since the world last took a step, counted only on steps that can step the world.</summary>
    private int _worldWait;
    private int Factor => Math.Max(1, Config.EnvironmentFactor);
    /// <summary>Whether the world takes a step on the snake's next move.</summary>
    public bool WorldStepsNext => _worldWait + 1 >= Factor;

    /// <summary>
    /// One step of the whole game: the snake's move, if it is given a direction it can take, then the world's
    /// step if it is due, and then the result is judged on the new state. In turn-based play the world only
    /// counts steps on which the snake tries to move; in real time it counts every step.
    /// </summary>
    public void Step(Dir? dir, bool coil = false)
    {
        if (Status != GameStatus.Playing) return;
        StepCount++;
        _landed = false;
        _pushed = null;
        bool moving = false, slid = false;
        if (dir is { } d && CanMove(d))
        {
            moving = true;
            Heading = d;
            var target = Head.Step(d);
            _cold = Math.Max(0, _cold - 1);
            // A bite, or a guard in the way: the snake stays where it is.
            _landed = slid = MoveSnake(d);
        }
        // Coiling is a turn like a move: the snake's part is pulling a segment in.
        else if (coil && CanCoil)
        {
            moving = true;
            Coil();
            // A coil that takes Cold Blood's segment in shows the snake, and the moves after it stay seen.
            bool takenIn = _powerups.Any(p => p.Value == PowerupKind.ColdBlood && !_off.Contains(p.Key) && !IsSegmentOut(p.Key));
            _cold = takenIn ? 0 : 1 + LevelOf(PowerupKind.ColdBlood);
            Moves += Config.CoilMoves;
            if (IsStuck) _stuckTurns++;
            // Coiling on a lit grate burns, as moving onto one does.
            _landed = true;
        }
        bool world = false;
        if (!Config.TurnBased || moving)
        {
            world = ++_worldWait >= Factor;
            if (world) _worldWait = 0;
        }
        UpdateLinks();
        if (world)
        {
            StepWorld();
            if (Level.Conveyors.Count > 0)
            {
                // Buttons the guards have just stepped on or off work the belts on this step.
                UpdateLinks();
                RunConveyors(head: true);
            }
            // Again, so a guard works a button on the step it walks on or off it, as the snake does.
            UpdateLinks(tick: true);
        }
        UpdateVision();

        // Judge the new state as a whole. Reaching the exit gets you out before anyone can react.
        if (Level[Head] == Tile.Exit)
        {
            Status = GameStatus.Escaped;
            return;
        }
        if (Status != GameStatus.Playing) return;
        UpdateAlerts(world);
        if (slid && Status == GameStatus.Playing) Pickpocket();
        if (world) MarkAttacks();
        ApplyGrates();
        CheckTrapped();
    }

    /// <summary>
    /// Pickpocket: its segment moving beside a guard that is not after the snake (side by side, not diagonally)
    /// lifts its ration, a meal that starts on that segment. Once per guard; tanks carry none. Upgraded, the
    /// guard is stunned too.
    /// </summary>
    private void Pickpocket()
    {
        // A segment not out has not passed anyone.
        if (ReadySlot(PowerupKind.Pickpocket) is not { } slot || !IsSegmentOut(slot)) return;
        var at = CellOf(slot);
        var marks = Guards.Where(g => !g.Picked && !g.IsTank && g.Mode != GuardMode.Chase
            && Math.Abs(g.Position.X - at.X) + Math.Abs(g.Position.Y - at.Y) == 1).ToList();
        if (marks.Count == 0) return;
        foreach (var g in marks)
        {
            g.Picked = true;
            _digests.Add(at);
            if (LevelOf(PowerupKind.Pickpocket) < 1) continue;
            Daze(g, Math.Max(g.Stun, Math.Max(1, Config.StunSteps)));
        }
        // Now, not on the next move: by then the tip of the tail has left its cell.
        Digest();
        UpdateVision();
    }

    /// <summary>
    /// Whether Gorge, if ready, can eat this guard: a sussing one from any side, one that is patrolling (or
    /// looking about, or walking back) from its side or back. Tanks and chasing guards cannot be eaten.
    /// </summary>
    private static bool CanEat(Guard g, Dir dir) =>
        !g.IsTank && g.Mode != GuardMode.Chase && (g.Mode == GuardMode.Suss || dir.Dx() * g.Look.X + dir.Dy() * g.Look.Y >= 0);

    /// <summary>
    /// Moves the head into the next cell, eating a guard there. False if the head stays where it is.
    /// </summary>
    private bool MoveSnake(Dir dir)
    {
        var target = Head.Step(dir);
        if (_crates.ContainsKey(target))
        {
            // Pushing a crate: it moves on a cell, or, if something got in its way since the move began, the head stays put.
            if (!CanPush(target, dir)) return false;
            MoveCrate(target, target.Step(dir));
            _pushed = _crates[target.Step(dir)];
        }
        var bitten = Guards.FirstOrDefault(g => g.Position == target);
        if (bitten != null)
        {
            if (ReadySlot(PowerupKind.Gorge) == null || !CanEat(bitten, dir)) return false;
            Eat(bitten, target);
        }
        if (CanBreak(target))
        {
            if (IsSmashable(target)) _wallsSmashed++;
            _broken.Add(target);
        }
        Moves++;
        Advance(target, dir);
        return true;
    }

    /// <summary>The head goes into a clear cell, moving there or carried by a belt, and the tail follows.</summary>
    private void Advance(Cell target, Dir dir)
    {
        // Digested like a guard, from the cell the head is on.
        if (_rations.Remove(target)) _digests.Add(target);
        int before = _snake.Count;
        _snake.Insert(0, target);
        if (_snake.Count > Length) _snake.RemoveAt(_snake.Count - 1);
        // A longer snake has let a segment out: a new one, if it has just grown, or else the last one coiled.
        if (_snake.Count > before && _growPops == 0 && _coiled > 0) _coiled--;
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
        if (_intel.Remove(Head)) IntelCollected++;
        if (Keycards.Remove(Head, out int color))
        {
            // A keycard opens every door of its colour straight away.
            KeysHeld.Add(color);
            foreach (var door in LockedDoors.Where(d => d.Value == color).Select(d => d.Key).ToList())
                LockedDoors.Remove(door);
        }
        PickUpBriefcase();
        // Entering a room wakes it for this beat; the room left behind goes to sleep, its living guards
        // walking home. After the pickups, so a restart keeps what the way in picked up.
        EnterRoomOfHead();
    }

    /// <summary>One step of the room the snake is in: its guards step and turn, and its grates cycle.</summary>
    private void StepWorld()
    {
        Turn++;
        _roomTurns[ActiveRoom] = RoomTurn(ActiveRoom) + 1;
        // A copy of the list: Auto Sentry removes guards as they are alerted.
        foreach (var g in Guards.ToList())
        {
            if (!IsAwake(g)) continue;
            if (g.IsStunned) { g.Stun--; continue; }
            // Rattled: it stands where it is, mid-walk or not, and every clock it keeps waits.
            if (g.Rattled > 0) { g.Rattled--; continue; }
            if (g.LookBeforeRattle is { } look)
            {
                g.Look = look;
                g.LookBeforeRattle = null;
            }
            // Striking is the guard's whole step.
            if (g.AttackAt is { } marked)
            {
                Strike(g, marked);
                continue;
            }
            switch (g.Mode)
            {
                case GuardMode.Patrol:
                    Patrol(g);
                    break;
                case GuardMode.Suss:
                    // It stands for its pause on spotting the head, then walks to where it saw it.
                    if (g.ModeClock > 0) { g.ModeClock--; break; }
                    WalkToward(g, g.LastSeen);
                    break;
                case GuardMode.Chase:
                    // Stands after a hit, then runs on on the step the wait runs out.
                    if (g.ModeClock > 0 && --g.ModeClock > 0) break;
                    WalkToward(g, g.LastSeen);
                    break;
                case GuardMode.Search:
                    if (--g.ModeClock <= 0)
                    {
                        g.ReturnIndex = ClosestRouteIndex(g);
                        g.Mode = GuardMode.Return;
                    }
                    break;
                case GuardMode.Return:
                    ReturnStep(g);
                    break;
            }
        }
        if (!_peeking && _echo is { } echo)
        {
            _echo = echo.Clock > 1 ? (echo.At, echo.Clock - 1) : null;
            if (_echo is null) Rattle(echo.At);
        }
    }

    /// <summary>One step of a guard's walk back to its route; once on it, it patrols on from there.</summary>
    private void ReturnStep(Guard g)
    {
        // Other guards in the way: make for the closest route cell it can get to without passing them.
        if (g.StepClock == 0 && g.Position != g.Route[g.ReturnIndex] && NextStep(g, g.Route[g.ReturnIndex]) is null)
            g.ReturnIndex = ClosestRouteIndex(g, OtherGuardCells(g));
        if (!WalkToward(g, g.Route[g.ReturnIndex])) return;
        // Back on the route: patrol on from that cell, starting with its wait.
        g.RouteIndex = g.ReturnIndex;
        g.Reversed = false;
        g.Detour = -1;
        g.Look = g.Looks[g.RouteIndex];
        g.TurnDue = false;
        g.Mode = GuardMode.Patrol;
        // Its alert is over: spotting the snake again starts a fresh one.
        g.ModeClock = g.Blocked = g.StepClock = 0;
    }

    private void Patrol(Guard g)
    {
        if (g.Route.Count < 2) return;
        // A guard that walked onto a cell turns to its look on the step after, not the one it arrived on.
        if (g.TurnDue) { g.Look = g.Looks[g.RouteIndex]; g.TurnDue = false; }
        // Stand for this cell's wait, then spend Speed steps walking to the next one, crossing into
        // it halfway. The next waypoint can be on the same cell: then the guard turns without walking.
        int wait = g.Detour >= 0 ? 0 : g.Crossed ? g.Waits[g.RouteAt(-1)] : g.Waits[g.RouteIndex];
        // About to set off and the way is shut: make for the next node it can get to instead.
        if (!g.Crossed && g.StepClock >= wait && NextCell(g) is var ahead && (ahead == g.Position ? g.Detour >= 0 : !IsOpen(ahead))
            && NextNode(g) is { } node)
        {
            g.Detour = node;
            g.StepClock = wait = 0;
        }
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
                    if (Bump(g, step)) return;
                    var other = Guards.FirstOrDefault(o => o != g && o.Position == step);
                    if (!IsOpen(step) || other != null)
                    {
                        // A shut door or a guard in the way: hold here and try again next step, turning back
                        // first if that guard will never get out of the way.
                        g.StepClock--;
                        g.WalkTo = g.Position;
                        g.WalkProgress = 0;
                        if (IsOpen(step) && Deadlocked(g, other!)) g.Reversed = !g.Reversed;
                        return;
                    }
                    if (g.Detour < 0) g.RouteIndex = g.RouteAt(1);
                    g.Position = step;
                    g.Crossed = true;
                    Envenom(g);
                    // Arriving: keep the look it walked in with until the next beat.
                    g.TurnDue = !g.Reversed && g.Detour < 0;
                    // Turned back or off its route's order, it looks where it walks: the route's looks are for walking it forwards.
                    if (g.Reversed || g.Detour >= 0) g.Look = g.Position - g.WalkFrom;
                }
            }
            g.WalkProgress = Math.Min(1, (double)walked / g.Speed);
            if (walked >= g.Speed)
            {
                StopWalk(g);
                if (g.Detour >= 0 && g.Position == g.Route[g.Detour])
                {
                    // Got there: patrol on from that node.
                    g.RouteIndex = g.Detour;
                    g.Detour = -1;
                    g.Reversed = false;
                    g.TurnDue = true;
                }
            }
        }
        if (g.Detour < 0) TurnInPlace(g);
    }

    /// <summary>The cell a patrolling guard walks into next; its own while a detour has no way through.</summary>
    private Cell NextCell(Guard g)
    {
        if (g.Detour < 0) return g.Route[g.RouteAt(1)];
        var dist = Distances(g, g.Route[g.Detour], null);
        if (!IsOpen(g.Route[g.Detour]) || !dist.TryGetValue(g.Position, out int d)) return g.Position;
        // The first of the shortest ways in a fixed order, which the editor's preview follows too.
        return DirExtensions.All.Select(g.Position.Step).First(n => dist.TryGetValue(n, out int dn) && dn == d - 1);
    }

    /// <summary>The route index of the next node in the guard's list, other than where it stands, that it can get to now.</summary>
    private int? NextNode(Guard g)
    {
        for (int k = 1; k <= g.Route.Count; k++)
        {
            int i = g.RouteAt(k);
            if (g.IsNode?[i] != false && g.Route[i] != g.Position && IsOpen(g.Route[i]) && Distances(g, g.Route[i], null).ContainsKey(g.Position))
                return i;
        }
        return null;
    }

    /// <summary>
    /// Whether <paramref name="g"/>, held up by <paramref name="other"/>, would wait for ever: the guards ahead
    /// lead back to it (head on, or round in a ring), or end in one that cannot move on.
    /// </summary>
    private bool Deadlocked(Guard g, Guard other)
    {
        var seen = new HashSet<Guard>();
        while (seen.Add(other))
        {
            // It moves on once the Rattle wears off.
            if (other.Rattled > 0) return false;
            Cell next;
            if (other.Mode == GuardMode.Patrol)
            {
                if (other.Route.All(c => c == other.Position)) return true;
                next = NextCell(other);
                if (next == other.Position) return false;
                if (!IsOpen(next)) return true;
            }
            else if (other.Mode is GuardMode.Return or GuardMode.Chase)
            {
                if (NextStep(other, TargetOf(other)!.Value) is not { } step) return true;
                next = step;
            }
            // Sussing and searching guards move on in time.
            else return false;
            var ahead = Guards.FirstOrDefault(o => o != other && o.Position == next);
            if (ahead == null) return false;
            if (ahead == g) return true;
            other = ahead;
        }
        // A ring further on that it is not part of: that one sorts itself out.
        return false;
    }

    /// <summary>
    /// Moves a standing guard on to its next waypoints for as long as they are on its own cell and
    /// it has waited out the one it is at. It turns to each one's look as it reaches it and waits there
    /// facing that way. A wait of 4 steps lasts 4 steps.
    /// </summary>
    private static void TurnInPlace(Guard g)
    {
        for (int n = 0; n < g.Route.Count; n++)
        {
            if (g.Crossed || g.StepClock < g.Waits[g.RouteIndex] || g.Route[g.RouteAt(1)] != g.Position) return;
            g.RouteIndex = g.RouteAt(1);
            g.Look = g.Looks[g.RouteIndex];
            g.StepClock = 0;
        }
    }

    /// <summary>
    /// One step of an off-route walk towards <paramref name="target"/> inside the guard's room, a cell at a
    /// time and never faster than the snake. Returns whether the guard is standing on the target.
    /// </summary>
    private bool WalkToward(Guard g, Cell target)
    {
        int speed = g.Speed;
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
            if (Bump(g, g.WalkTo)) return false;
            if (!IsOpen(g.WalkTo) || Guards.Any(o => o != g && o.Position == g.WalkTo))
            {
                // A door shut or another guard got there first: stay and pick a way again next step.
                StopWalk(g);
                return false;
            }
            // Turn and step into the cell together, so the guard never turns on one step and moves on the next.
            // An alerted guard keeps its eyes on its target, diagonals included; otherwise it looks where it walks.
            g.Look = g.IsAlerted && target != g.WalkTo ? Aim(g, target - g.WalkTo) : g.WalkTo - g.Position;
            g.Position = g.WalkTo;
            g.Crossed = true;
            Envenom(g);
        }
        g.WalkProgress = Math.Min(1, (double)walked / speed);
        if (walked >= speed) StopWalk(g);
        return g.StepClock == 0 && g.Position == target;
    }

    /// <summary>
    /// A guard about to cross into <paramref name="step"/>. Into the head: it stays where it is, and is alerted
    /// if it was not chasing already. Walking into it does no harm. Guards walk over the tail.
    /// </summary>
    private bool Bump(Guard g, Cell step)
    {
        if (step != Head) return false;
        StopWalk(g);
        if (_peeking) return true;
        if (g.Mode != GuardMode.Chase) Alert(g);
        else
        {
            g.LastSeen = Head;
            Face(g, Head);
        }
        return true;
    }

    /// <summary>
    /// The guard sees the head in its outer sight: it susses, standing for its pause before it walks over to
    /// look. It turns to face the head on its next step.
    /// </summary>
    private void Spot(Guard g, Cell at)
    {
        StopWalk(g);
        EndRattle(g);
        g.Mode = GuardMode.Suss;
        // It keeps facing the way it was on the step it spots the head, and turns to look on its next step.
        g.HoldFacing = true;
        g.ModeClock = Math.Max(1, Config.SussPauseSteps);
        g.Blocked = 0;
        g.LastSeen = at;
    }

    /// <summary>
    /// The guard sees the head in its inner sight, or walks into it: it is alerted and gives chase from its next
    /// step. It turns to face the head on that step.
    /// </summary>
    private void Alert(Guard g)
    {
        StopWalk(g);
        EndRattle(g);
        bool wasAlerted = Alerted;
        Alerted = true;
        g.Mode = GuardMode.Chase;
        g.HoldFacing = true;
        g.ModeClock = 0;
        g.Blocked = 0;
        g.LastSeen = Head;
        // Upgraded twice, a shot guard never raised the alarm.
        if (Sentry(g) && LevelOf(PowerupKind.AutoSentry) >= 2) Alerted = wasAlerted;
    }

    /// <summary>
    /// Counts the world steps each chasing guard has had the head in reach: beside it, or for a tank anywhere in
    /// its sight. At <see cref="GameConfig.AttackSteps"/> in a row it marks the head's cell and stops there.
    /// A step it struck on, or stood out after a hit, does not count.
    /// </summary>
    private void MarkAttacks()
    {
        if (Status != GameStatus.Playing) return;
        bool marked = false;
        foreach (var g in Guards)
        {
            if (!IsAwake(g) || g.AttackAt != null) continue;
            bool inReach = g.Mode == GuardMode.Chase && !g.IsStunned && !Hidden && g.ModeClock == 0 && g.StrikeTurn != Turn
                && (g.IsTank ? VisibleCells(g).Contains(Head) : Math.Abs(g.Position.X - Head.X) + Math.Abs(g.Position.Y - Head.Y) == 1);
            g.Aimed = inReach ? g.Aimed + 1 : 0;
            if (g.Aimed < Math.Max(1, Config.AttackSteps)) continue;
            g.Aimed = 0;
            g.AttackAt = g.LastSeen = Head;
            StopWalk(g);
            g.HoldFacing = false;
            Face(g, Head);
            marked = true;
        }
        if (marked) UpdateVision();
    }

    /// <summary>The guard strikes the cell it marked, which only does harm if the head is still on it.</summary>
    private void Strike(Guard g, Cell at)
    {
        g.AttackAt = null;
        g.Aimed = 0;
        if (_peeking || Status != GameStatus.Playing) return;
        g.StrikeTurn = Turn;
        g.StruckAt = at;
        Face(g, at);
        if (at == Head) HitSnake(g);
    }

    /// <summary>The guard hits the snake's head: tail lost, and the guard stands facing it, chasing, for the hit wait.</summary>
    private void HitSnake(Guard g)
    {
        Alerted = true;
        // Body Armour takes the hit in place of the tail: the copy nearest the end of the tail breaks.
        var armour = SlotsOf(PowerupKind.BodyArmour).DefaultIfEmpty(0).Max();
        if (armour > 0)
        {
            _powerups.Remove(armour);
            _off.Remove(armour);
            ArmourBroken++;
            LastArmourBreakStep = StepCount;
        }
        else LoseTail(Config.GuardDamage);
        g.Mode = GuardMode.Chase;
        g.ModeClock = Math.Max(1, Config.HitWaitSteps);
        g.Blocked = 0;
        g.LastSeen = Head;
        Face(g, Head);
        if (Length <= 1)
        {
            Status = GameStatus.Caught;
            Spotter = g;
        }
    }

    /// <summary>
    /// Debugging: makes the tail <paramref name="segments"/> long (not counting the head). Shorter, the end
    /// pops off as when hit; longer, the new segments grow in as the snake moves.
    /// </summary>
    public void SetTailSegments(int segments)
    {
        int length = Math.Max(1, segments + 1);
        if (length < Length) LoseTail(Length - length);
        else Length = length;
    }

    /// <summary>Times Body Armour broke, and the <see cref="StepCount"/> of the last time, for its animation.</summary>
    public int ArmourBroken { get; private set; }
    public int LastArmourBreakStep { get; private set; } = int.MinValue / 2;

    /// <summary>
    /// Venom Scales: a guard (not a tank) that walks onto the tail from off it is stunned. One already on the
    /// tail walking along it is not stunned again, so a guard is never pinned for good.
    /// </summary>
    private void Envenom(Guard g)
    {
        if ((g.IsTank && LevelOf(PowerupKind.VenomScales) < 2) || CountOf(PowerupKind.VenomScales) == 0 || g.Position == Head || !_snake.Contains(g.Position)) return;
        if (_snake.Contains(g.WalkFrom)) return;
        Daze(g, Math.Max(1, Config.StunSteps) + (LevelOf(PowerupKind.VenomScales) >= 1 ? 2 : 0));
    }

    /// <summary>Tail segments lost: always from the end of the tail, each one popping, with any powerups on them.</summary>
    private void LoseTail(int segments)
    {
        for (; segments > 0 && Length > 1; segments--)
        {
            Length--;
            // One not out pops where it is.
            AddEffect(CellOf(Length), grow: false);
            _coiled = Math.Min(_coiled, Length - 1);
            if (_snake.Count > Length - _coiled) _snake.RemoveAt(_snake.Count - 1);
            // Full segments are at the end of the tail, so they go first.
            if (Food > 0) Food--;
        }
        foreach (var slot in _powerups.Keys.Where(k => k >= Length).ToList())
        {
            _upgrades.Remove(_powerups[slot]);
            _powerups.Remove(slot);
        }
        _off.RemoveWhere(k => k >= Length);
        if (BriefcaseSlot >= Length) (BriefcaseSlot, BriefcaseLost) = (null, true);
    }

    /// <summary>
    /// A meal that lands on the tail at once (a ration bought while this level is in play): it fills the next
    /// segment, and if that is the head the snake grows on its next move.
    /// </summary>
    public void Feed()
    {
        // Still growing: the tail empties when the new segment comes out, so the meal waits on the head's cell.
        if (_growPops > 0 || Food >= Length) { _digests.Add(Head); return; }
        if (++Food < Length) return;
        Length++;
        _growPops++;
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
        _gorgedRooms.Add(ActiveRoom);
        if (LevelOf(PowerupKind.Gorge) < 1 || Hidden) return;
        foreach (var o in Guards.Where(o => !o.IsTank && VisibleCells(o).Contains(Head)).ToList())
        {
            Daze(o, Math.Max(o.Stun, GorgeStun));
        }
    }

    private const int GorgeStun = 3;

    /// <summary>
    /// A meal stays on the cell it was eaten on while the snake slides over it, until the segment on it is
    /// the last empty one: then that segment fills, the head last. Once the head fills the snake grows by one,
    /// so the next move adds a segment and empties the rest. A meal on a segment knocked off is lost.
    /// </summary>
    private void Digest()
    {
        bool full = _growPops > 0 || Food >= Length;
        for (int i = _digests.Count - 1; i >= 0 && !full; i--)
        {
            int at = _snake.IndexOf(_digests[i]);
            // Behind the head, the cell holds a segment further down by however many are coiled.
            if (at >= 0 && (at == 0 ? 0 : at + _coiled) < Length - 1 - Food) continue;
            _digests.RemoveAt(i);
            if (at < 0) continue;
            Food++;
            full = Food >= Length;
            if (full)
            {
                Length++;
                _growPops++;
            }
        }
    }

    private void AddEffect(Cell at, bool grow)
    {
        _effects.RemoveAll(e => StepCount - e.Step > 8);
        _effects.Add(new TailEffect(++_effectIds, at, StepCount, grow));
    }

    /// <summary>Stuns a guard: it stops where it is, and any strike it was lining up is off.</summary>
    private static void Daze(Guard g, int steps)
    {
        g.Stun = steps;
        g.AttackAt = null;
        g.Aimed = 0;
        StopWalk(g);
    }

    /// <summary>A guard that spots the head is done with the Rattle.</summary>
    private static void EndRattle(Guard g)
    {
        g.Rattled = 0;
        g.LookBeforeRattle = null;
    }

    private static void StopWalk(Guard g)
    {
        g.StepClock = 0;
        g.Crossed = false;
        g.WalkFrom = g.WalkTo = g.Position;
        g.WalkProgress = 0;
    }

    private void Face(Guard g, Cell at)
    {
        if (at != g.Position) g.Look = Aim(g, at - g.Position);
    }

    /// <summary>
    /// The look of a guard turning towards offset <paramref name="d"/>. A chaser that already has it inside its
    /// cone's angle keeps the look it has: rounding the way to the nearest eighth of a turn would otherwise flip
    /// it between two facings as it walks, the head standing still.
    /// </summary>
    private Cell Aim(Guard g, Cell d) =>
        g.Mode == GuardMode.Chase && InCone(g.Look, d, double.MaxValue, Config.BoxSight) ? g.Look : d;

    /// <summary>
    /// The first cell of a shortest way from the guard to <paramref name="target"/> (which may be a doorway),
    /// going around other guards. Of the first steps on a shortest way, one is picked at random
    /// (<see cref="Pick"/>), so neither axis is preferred. Null, so the guard waits where it is, if there is no way,
    /// or if going around the guards in the way would take it further from the target than it is now.
    /// </summary>
    private Cell? NextStep(Guard g, Cell target)
    {
        if (!IsOpen(target)) return null;
        var free = Distances(g, target, null);
        var dist = Distances(g, target, OtherGuardCells(g));
        if (!dist.TryGetValue(g.Position, out int d)) return null;
        var options = DirExtensions.All.Select(g.Position.Step).Where(n => dist.TryGetValue(n, out int dn) && dn == d - 1).ToList();
        if (options.Count == 0) return null;
        var s = Pick(g, g.Position, target, options);
        return free[s] <= free[g.Position] ? s : null;
    }

    /// <summary>
    /// One of the first steps of a shortest way from <paramref name="at"/> to <paramref name="target"/>, picked
    /// at random, so a guard heads off along either axis as often as the other. The pick is a hash of the guard,
    /// the cell and the target, so it holds still for the same choice (the drawn path matches the walk) and
    /// changes as the guard moves on.
    /// </summary>
    private static Cell Pick(Guard g, Cell at, Cell target, IEnumerable<Cell> options) =>
        options.MinBy(n => Mix(Mix(g.Seed, Mix(at.X, at.Y)), Mix(Mix(n.X, n.Y), Mix(target.X, target.Y))));

    private static int Mix(int a, int b)
    {
        unchecked
        {
            uint h = (uint)a * 0x9E3779B1u ^ (uint)b * 0x85EBCA77u;
            h ^= h >> 15; h *= 0xC2B2AE3Du; h ^= h >> 13;
            return (int)h;
        }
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

    /// <summary>
    /// A cell a guard can walk through off its route: open and inside its own room. Guards walk over the tail,
    /// and the head does not block a way either: a guard that reaches it bumps it (a chasing one attacks), so
    /// a head in a one-cell corridor does not send it the long way round.
    /// </summary>
    private bool CanWalk(Guard g, Cell c) =>
        IsOpen(c) && Level.RoomOriginOf(c) == g.Room && !Level.IsOnRoomBorder(c);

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
    private int ClosestRouteIndex(Guard g, HashSet<Cell>? blocked = null)
    {
        var dist = Distances(g, g.Position, blocked);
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
        GuardMode.Suss or GuardMode.Chase => g.LastSeen,
        GuardMode.Return => g.Route[g.ReturnIndex],
        _ => null,
    };

    /// <summary>
    /// The cells an off-route guard means to walk to reach <see cref="TargetOf"/>, not counting its own: a
    /// shortest way, choosing steps as it does (other guards aside). Empty with no target or no way there.
    /// </summary>
    public IReadOnlyList<Cell> PathOf(Guard g)
    {
        var path = new List<Cell>();
        if (TargetOf(g) is not { } target || !IsOpen(target)) return path;
        var dist = Distances(g, target, null);
        if (!dist.TryGetValue(g.Position, out int d)) return path;
        for (var at = g.Position; d > 0; d--)
        {
            var here = at;
            at = Pick(g, here, target, DirExtensions.All.Select(here.Step).Where(n => dist.TryGetValue(n, out int dn) && dn == d - 1));
            path.Add(at);
        }
        return path;
    }

    private readonly HashSet<Cell> _deadGrates = new();
    /// <summary>Whether an upgraded Heat-Proof shield has put the grate out.</summary>
    public bool IsOut(GrateDef grate) => _deadGrates.Contains(grate.At);

    /// <summary>Whether the grate is lit this turn.</summary>
    public bool IsLit(GrateDef grate) => !_deadGrates.Contains(grate.At) && grate.IsActive(RoomTurn(Level.RoomOriginOf(grate.At)), Config.GrateLitSteps, IsTriggered(grate.At));
    /// <summary>Whether the grate will be lit after the snake's next move.</summary>
    public bool IsLitNext(GrateDef grate) => !_deadGrates.Contains(grate.At) && grate.IsActive(RoomTurn(Level.RoomOriginOf(grate.At)) + (WorldStepsNext ? 1 : 0), Config.GrateLitSteps, IsTriggered(grate.At));

    /// <summary>
    /// A grate burns once per move, and only the head: when the head moves onto a grate, it burns if the
    /// grate is lit once that step is taken, as <see cref="IsLitNext"/> warned before the move.
    /// Lighting under a resting snake, or under the tail, does nothing.
    /// Losing the whole tail is game over.
    /// </summary>
    private void ApplyGrates()
    {
        if (Status != GameStatus.Playing || !_landed) return;
        var grate = Level.Grates.FirstOrDefault(g => g.At == Head);
        if (grate == null || !IsLit(grate)) return;
        // Heat-Proof Scales shield burns in each room.
        if (ReadySlot(PowerupKind.HeatProofScales) is not null)
        {
            _heatShieldsUsed[ActiveRoom] = _heatShieldsUsed.GetValueOrDefault(ActiveRoom) + 1;
            if (LevelOf(PowerupKind.HeatProofScales) >= 2) _deadGrates.Add(grate.At);
            ShieldedBurns++;
            return;
        }
        LoseTail(Config.GrateDamage);
        TimesBurned++;
        if (Length <= 1) Status = GameStatus.Burned;
    }

    public IEnumerable<Cell> VisibleCells(Guard g)
    {
        // Guards asleep in another room, or stunned, see nothing.
        if (!IsAwake(g) || g.IsStunned) yield break;
        bool screening = CountOf(PowerupKind.ScreeningScales) > 0, all = LevelOf(PowerupKind.ScreeningScales) >= 1;
        foreach (var offset in Cone(g.Look, Sight, Config.BoxSight))
        {
            var c = g.Position + offset;
            // The tail screens distant sight; upgraded, close sight too.
            bool screened = screening && (all || !InAlertSight(g, c));
            if (SeeThrough(c, screened) && HasLineOfSight(g.Position, c, screened)) yield return c;
        }
    }

    /// <summary>
    /// The cells of a sight cone, as offsets from the guard: everything ahead in the direction of the look
    /// offset (its length does not matter), out to <paramref name="sight"/> cells, that is no further to the
    /// side than half its distance ahead nor than one cell, so it is never more than 3 cells across. With
    /// <paramref name="box"/> it is <see cref="GameConfig.BoxSight"/>'s shape instead: one cell to either side
    /// from the start.
    /// </summary>
    public static IEnumerable<Cell> Cone(Cell look, int sight, bool box = false)
    {
        if (look.Length == 0 || sight < 1) yield break;
        for (int dy = -sight; dy <= sight; dy++)
            for (int dx = -sight; dx <= sight; dx++)
                if (InCone(look, new Cell(dx, dy), sight, box)) yield return new Cell(dx, dy);
    }

    /// <summary>Whether offset <paramref name="d"/> is inside the cone of <paramref name="look"/>, out to <paramref name="reach"/> cells.</summary>
    private static bool InCone(Cell look, Cell d, double reach, bool box)
    {
        // Aim along the eighth of a turn the guard is drawn facing, so the cone matches its nose.
        double angle = look.EighthAngle * Math.PI / 180, ux = Math.Round(Math.Sin(angle), 12), uy = Math.Round(-Math.Cos(angle), 12);
        const double eps = 1e-9;
        double ahead = d.X * ux + d.Y * uy, side = Math.Abs(d.X * uy - d.Y * ux);
        return ahead > eps && ahead <= reach + eps && side <= (box ? 1 : Math.Min(1, ahead / 2)) + eps;
    }

    private bool HasLineOfSight(Cell a, Cell b, bool screened)
    {
        int dx = Math.Abs(b.X - a.X), dy = Math.Abs(b.Y - a.Y);
        int sx = a.X < b.X ? 1 : -1, sy = a.Y < b.Y ? 1 : -1;
        int err = dx - dy, x = a.X, y = a.Y;
        while (x != b.X || y != b.Y)
        {
            int e2 = 2 * err;
            bool stepX = e2 > -dy, stepY = e2 < dx;
            // A diagonal step needs both cells beside it open: no peeking around a corner or through a gap.
            if (stepX && stepY && (!SeeThrough(new Cell(x + sx, y), screened) || !SeeThrough(new Cell(x, y + sy), screened))) return false;
            if (stepX) { err -= dy; x += sx; }
            if (stepY) { err += dx; y += sy; }
            if (!SeeThrough(new Cell(x, y), screened)) return false;
        }
        return true;
    }

    private void UpdateVision()
    {
        _vision.Clear();
        _alertVision.Clear();
        foreach (var g in Guards)
            foreach (var c in VisibleCells(g))
            {
                _vision.Add(c);
                if (InAlertSight(g, c)) _alertVision.Add(c);
            }
    }

    /// <summary>The segment nearest the head that the guard can see, the head aside. None while the snake is hidden.</summary>
    private Cell? TailSeenBy(Guard g)
    {
        if (Hidden) return null;
        var seen = VisibleCells(g).ToHashSet();
        foreach (var c in _snake)
            if (c != Head && seen.Contains(c)) return c;
        return null;
    }

    /// <summary>World steps an alerted guard waits on others in its way before it gives up.</summary>
    private const int BlockedSteps = 3;

    /// <summary>
    /// Whether a standing alerted guard has got as far as it is going: onto the cell it last saw the head in,
    /// beside it where another guard stands on it, or nowhere, with no way there or others holding it up too long.
    /// </summary>
    private bool RunIsOver(Guard g, bool worldStepped)
    {
        var mark = g.LastSeen;
        if (g.Position == mark || !IsOpen(mark) || !Distances(g, mark, null).ContainsKey(g.Position)) return true;
        if (NextStep(g, mark) is not null)
        {
            g.Blocked = 0;
            return false;
        }
        if (Math.Abs(g.Position.X - mark.X) + Math.Abs(g.Position.Y - mark.Y) == 1 && Guards.Any(o => o != g && o.Position == mark)) return true;
        if (worldStepped) g.Blocked++;
        return g.Blocked >= BlockedSteps;
    }

    /// <summary>
    /// Guards that see the head in their inner sight are alerted and chase it; in their outer sight they suss.
    /// Sussing and chasing guards turn to keep it in view, and remember the last cell they saw it in. One whose
    /// run there is over with nothing in sight stands looking.
    /// </summary>
    /// <param name="worldStepped">Whether the world took a step, so guards turn and count the steps they are held up.</param>
    private void UpdateAlerts(bool worldStepped)
    {
        bool headSeen = !Hidden && _vision.Contains(Head), turned = false;
        foreach (var g in Guards.ToList())
        {
            if (!IsAwake(g)) continue;
            // Stunned, it loses track: nothing seen before counts once it comes round.
            if (g.IsStunned) { g.SawHead = false; continue; }
            bool sees = headSeen && VisibleCells(g).Contains(Head);
            if (sees && g.Mode != GuardMode.Chase && InAlertSight(g, Head))
            {
                Alert(g);
                turned = true;
            }
            else if (sees && g.Mode is GuardMode.Patrol or GuardMode.Search or GuardMode.Return)
            {
                Spot(g, Head);
                turned = true;
            }
            else if (!sees && !g.IsAlerted && g.Mode != GuardMode.Search && Config.TailSuss && TailSeenBy(g) is { } tail)
            {
                Spot(g, tail);
                turned = true;
            }
            else if (g.IsAlerted)
            {
                // Standing, an alerted guard turns to keep the head in view: towards it, or, once it has slipped
                // out of sight, towards where it was last seen.
                // The step the head slips out of view, a chaser sees where it went. A sussing guard does not.
                bool slipped = !sees && !Hidden && g.SawHead && g.Mode == GuardMode.Chase
                    && Math.Abs(Head.X - g.LastSeen.X) + Math.Abs(Head.Y - g.LastSeen.Y) == 1;
                if (slipped) g.LastSeen = Head;
                var aim = sees ? Head : g.LastSeen;
                // A guard that has just spotted the head turns on its next world step, not before.
                if (g.HoldFacing && worldStepped) g.HoldFacing = false;
                if (!g.HoldFacing && (g.StepClock == 0 || slipped) && aim != g.Position && Aim(g, aim - g.Position).EighthAngle != g.FacingAngle)
                {
                    Face(g, aim);
                    turned = true;
                    sees = !Hidden && VisibleCells(g).Contains(Head);
                }
                if (sees)
                {
                    // Turning to look, a sussing guard may find the head close: alerted.
                    if (g.Mode == GuardMode.Suss && InAlertSight(g, Head)) Alert(g);
                    g.LastSeen = Head;
                    g.Blocked = 0;
                }
                else if (!g.HoldFacing && g.AttackAt == null && g.ModeClock == 0 && g.Rattled == 0 && g.StepClock == 0 && RunIsOver(g, worldStepped))
                {
                    g.Mode = GuardMode.Search;
                    g.ModeClock = Math.Max(1, Config.LookSteps);
                    turned = true;
                }
            }
            g.SawHead = sees;
        }
        // A guard that spotted the head turned to face it: draw its cone the way it now looks.
        if (turned) UpdateVision(); // also clears the cone of a guard Auto Sentry shot
    }
}
