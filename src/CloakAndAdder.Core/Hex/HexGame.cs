namespace CloakAndAdder.Core.Hex;

/// <summary>
/// The hex grid's <see cref="Game"/>, as a prototype: one closed room and one patrolling guard. It borrows the
/// guard rules and settings that matter for feel, and nothing that works on square cells.
/// </summary>
public sealed class HexGame
{
    private readonly GameConfig _config;
    private readonly List<HexCell> _snake = new();
    private readonly HashSet<HexCell> _vision = new(), _alertVision = new();

    public HexRoom Room { get; } = new();
    public IReadOnlyList<HexCell> Snake => _snake;
    public HexCell Head => _snake[0];
    public HexDir Heading { get; private set; } = HexDir.N;
    /// <summary>Null once eaten.</summary>
    public HexGuard? Guard { get; private set; }
    public bool Caught { get; private set; }
    public int Moves { get; private set; }
    public IReadOnlySet<HexCell> Vision => _vision;
    public IReadOnlySet<HexCell> AlertVision => _alertVision;

    public HexGame(GameConfig config)
    {
        _config = config;
        Guard = new HexGuard(Room.GuardStart) { Facing = HexDir.SE };
        for (int i = 0; i < Math.Max(2, config.SnakeLength); i++) _snake.Add(Room.SnakeStart);
        UpdateVision();
    }

    public bool CanMove(HexDir dir)
    {
        var to = Head.Step(dir);
        if (!Room.IsOpen(to)) return false;
        // Not back onto the neck.
        if (_snake.Count > 1 && to == _snake[1] && to != Head) return false;
        // An alerted guard can be hit from any side; otherwise only from its side or back.
        return Guard is not { } g || to != g.Position || g.IsAlerted || dir.SixthsTo(g.Facing) <= 1;
    }

    /// <summary>One turn: the snake moves in <paramref name="dir"/>, or waits if it is null, then the guard acts.</summary>
    public void Step(HexDir? dir)
    {
        if (Caught) return;
        if (dir is { } d)
        {
            if (!CanMove(d)) return;
            var to = Head.Step(d);
            if (Guard is { } bitten && bitten.Position == to)
            {
                // A chaser gets its hit in first.
                if (bitten.Mode == GuardMode.Chase && !Hit(bitten)) return;
                Guard = null;
            }
            _snake.Insert(0, to);
            _snake.RemoveAt(_snake.Count - 1);
            Heading = d;
        }
        Moves++;
        if (Guard is { } g) Act(g);
        UpdateVision();
        if (Guard is { } after && !Caught) Watch(after);
    }

    private void Act(HexGuard g)
    {
        switch (g.Mode)
        {
            case GuardMode.Patrol:
            case GuardMode.Return:
                if (g.Position == Room.Patrol[g.PatrolIndex])
                {
                    g.PatrolIndex = (g.PatrolIndex + 1) % Room.Patrol.Count;
                    g.Mode = GuardMode.Patrol;
                }
                Walk(g, Room.Patrol[g.PatrolIndex]);
                break;
            case GuardMode.Suss:
                if (g.Clock > 0) g.Clock--;
                else Walk(g, g.LastSeen);
                break;
            case GuardMode.Chase:
                if (g.Clock > 0 && --g.Clock > 0) break;
                Walk(g, g.LastSeen);
                break;
            case GuardMode.Search:
                if (--g.Clock <= 0) g.Mode = GuardMode.Return;
                break;
        }
    }

    private void Walk(HexGuard g, HexCell target)
    {
        if (Room.NextStep(g.Position, target) is not { } next) return;
        Face(g, next);
        // Running into the head: a hit, from where it stands.
        if (next == Head) Hit(g);
        else g.Position = next;
    }

    /// <summary>The guard hits the head. False if that ended the run.</summary>
    private bool Hit(HexGuard g)
    {
        for (int i = 0; i < Math.Max(1, _config.GuardDamage) && _snake.Count > 1; i++) _snake.RemoveAt(_snake.Count - 1);
        g.Mode = GuardMode.Chase;
        g.Clock = Math.Max(1, _config.HitWaitSteps);
        g.LastSeen = Head;
        Face(g, Head);
        Caught = _snake.Count <= 1;
        return !Caught;
    }

    /// <summary>The guard reacts to what it can now see.</summary>
    private void Watch(HexGuard g)
    {
        bool sees = _vision.Contains(Head);
        if (sees && g.Mode != GuardMode.Chase && _alertVision.Contains(Head))
        {
            g.Mode = GuardMode.Chase;
            g.Clock = 0;
            g.LastSeen = Head;
        }
        else if (sees && g.Mode is GuardMode.Patrol or GuardMode.Return or GuardMode.Search)
        {
            g.Mode = GuardMode.Suss;
            g.Clock = Math.Max(1, _config.SussPauseSteps);
            g.LastSeen = Head;
        }
        else if (sees)
        {
            g.LastSeen = Head;
            Face(g, Head);
            UpdateVision();
        }
        else if (g.Mode is GuardMode.Suss or GuardMode.Chase)
        {
            // The step the head slips out of view, a chaser sees where it went.
            if (g.SawHead && g.Mode == GuardMode.Chase && Head.DistanceTo(g.LastSeen) == 1) g.LastSeen = Head;
            // At the mark, or as near as it can get, it stands and looks.
            if (g.Clock == 0 && Room.NextStep(g.Position, g.LastSeen) is null)
            {
                g.Mode = GuardMode.Search;
                g.Clock = Math.Max(1, _config.LookSteps);
            }
        }
        g.SawHead = sees;
    }

    private static void Face(HexGuard g, HexCell at)
    {
        if (at != g.Position) g.Facing = HexDirExtensions.Nearest(at.X - g.Position.X, at.Y - g.Position.Y);
    }

    private void UpdateVision()
    {
        _vision.Clear();
        _alertVision.Clear();
        if (Guard is not { } g) return;
        int alert = Math.Max(0, _config.GuardAlertSight);
        foreach (var c in HexSight.Cells(Room, g.Position, g.Facing, alert + Math.Max(0, _config.GuardSussSight)))
        {
            _vision.Add(c);
            if (g.Position.DistanceTo(c) <= alert) _alertVision.Add(c);
        }
    }
}
