using CloakAndAdder.Core;
using Xunit;

public class GuardAlertTests
{
    /// <summary>
    /// One empty room with a guard standing at <paramref name="guardAt"/> (default (5, 3)) looking along
    /// <paramref name="look"/> (default south), and the snake spawning at <paramref name="spawn"/> (default (5, 7), in its sight).
    /// </summary>
    private static Game NewGame(GameConfig config, Cell? guardAt = null, Cell? look = null, Cell? spawn = null, bool spin = false, int length = 5)
    {
        var level = new Level(RoomDef.Width, RoomDef.Height) { Spawn = spawn ?? new Cell(5, 7) };
        for (int x = 0; x < level.Width; x++)
            for (int y = 0; y < level.Height; y++)
                level[new Cell(x, y)] = x == 0 || y == 0 || x == level.Width - 1 || y == level.Height - 1 ? Tile.Wall : Tile.Floor;
        var at = guardAt ?? new Cell(5, 3);
        var face = look ?? new Cell(0, 1);
        // A spinning guard is four waypoints on one cell: it starts facing the first's way and turns a quarter
        // clockwise to the next one's every 16 ticks.
        level.Guards.Add(spin
            ? new GuardSpawn(new[] { at, at, at, at }, new[] { 16, 16, 16, 16 }, new[] { face, face.Clockwise(1), face.Clockwise(2), face.Clockwise(3) }, false)
            : new GuardSpawn(new[] { at }, new[] { 16 }, new[] { face }, false));
        config.TurnBased = false;
        return new Game(level, config, length: length, powerups: length > 1 ? new Dictionary<int, PowerupKind> { [1] = PowerupKind.Gorge } : null);
    }

    [Fact]
    public void TrajectoryAnalysisMatchesTheNextStepAndChangesNothing()
    {
        var game = NewGame(new GameConfig());
        var guard = game.Guards.Single();
        int predicted = 0;
        for (int t = 0; t < 40 && game.Status == GameStatus.Playing; t++)
        {
            var (at, turn, length) = (guard.Position, game.Turn, game.Length);
            var next = game.NextGuardCells();
            Assert.Equal((at, turn, length), (guard.Position, game.Turn, game.Length));
            game.Step(null);
            Assert.Equal(next.Count > 0 ? next[0].To : at, guard.Position);
            predicted += next.Count;
        }
        Assert.True(predicted > 0);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    public void AutoSentryShootsAGuardAsItStartsChasing(int sentries)
    {
        var level = NewGame(new GameConfig()).Level;
        var powerups = Enumerable.Range(1, sentries).ToDictionary(i => i, _ => PowerupKind.AutoSentry);
        // The head three cells ahead of the guard, in its inner sight: alerted from the start.
        level.Spawn = new Cell(5, 6);
        var game = new Game(level, new GameConfig { TurnBased = false, GuardAlertSight = 3, GuardSussSight = 3 }, length: 5, powerups: powerups);

        Assert.Equal(1 - sentries, game.Guards.Count);
        Assert.Equal(sentries, game.Shots.Count);
        Assert.True(game.Alerted);
        Assert.Equal(sentries == 0, game.Vision.Count > 0);
    }

    [Fact]
    public void SpottedSnakeIsChasedAndHitInsteadOfCaught()
    {
        var game = NewGame(new GameConfig());
        var guard = game.Guards.Single();
        Assert.Equal(GuardMode.Suss, guard.Mode);

        for (int t = 0; t < 100 && game.Length == 5; t++) game.Step(null);

        Assert.Equal(GameStatus.Playing, game.Status);
        Assert.Equal(4, game.Length);
        Assert.Equal(GuardMode.Chase, guard.Mode);
        Assert.Equal(new Cell(5, 6), guard.Position);
    }

    [Fact]
    public void GuardThatLosesSightRunsToTheMarkLooksAndReturns()
    {
        // The head three cells ahead, in the guard's inner sight: it is alerted at once.
        var config = new GameConfig { GuardAlertSight = 3, GuardSussSight = 3 };
        var game = NewGame(config, spawn: new Cell(5, 6));
        var guard = game.Guards.Single();
        var modes = new List<GuardMode> { guard.Mode };
        config.GuardAlertSight = config.GuardSussSight = 0; // blind from now on (it is chasing), so the head is never seen again
        game.Step(Dir.E);   // it sees the head step out of its sight, and makes for that cell
        game.Step(Dir.E);   // off the cell it is making for

        for (int t = 0; t < 300 && !(guard.Mode == GuardMode.Patrol && modes.Count > 1); t++)
        {
            game.Step(null);
            if (guard.Mode != modes[^1]) modes.Add(guard.Mode);
        }

        Assert.Equal(new[] { GuardMode.Chase, GuardMode.Search, GuardMode.Return, GuardMode.Patrol }, modes);
        Assert.Equal(new Cell(5, 3), guard.Position);
        Assert.Equal(5, game.Length);
    }

    [Fact]
    public void ChasingGuardWalksOverTheTail()
    {
        // The snake heads west from (8, 7) towards a guard's sight; the guard at (9, 7) follows it along its tail.
        var game = NewGame(new GameConfig(), guardAt: new Cell(9, 7), look: new Cell(-1, 0), spawn: new Cell(8, 7));
        var guard = game.Guards.Single();
        for (int t = 0; t < 300 && game.Length == 5; t++)
        {
            game.Step(game.Head.X > 5 ? Dir.W : null);
            Assert.Equal(7, guard.Position.Y);
        }
        Assert.Equal(4, game.Length);
    }

    [Fact]
    public void ChasingGuardTakesAShortestWay()
    {
        // Head 6 east and 1 south of the guard: its first step is on a shortest way, east or south.
        var game = NewGame(new GameConfig { GuardSussSight = 10 }, guardAt: new Cell(2, 7), look: new Cell(1, 0), spawn: new Cell(8, 8));
        var guard = game.Guards.Single();
        Assert.Equal(GuardMode.Suss, guard.Mode);
        for (int t = 0; t < 100 && guard.Position == new Cell(2, 7); t++) game.Step(null);
        Assert.Contains(guard.Position, new[] { new Cell(3, 7), new Cell(2, 8) });
    }

    /// <summary>An empty room with standing guards at <paramref name="guards"/>, all looking south, and walls at <paramref name="walls"/>.</summary>
    private static Game GameWithGuards(GameConfig config, Cell spawn, Cell[] guards, IEnumerable<Cell>? walls = null)
    {
        var level = new Level(RoomDef.Width, RoomDef.Height) { Spawn = spawn };
        for (int x = 0; x < level.Width; x++)
            for (int y = 0; y < level.Height; y++)
                level[new Cell(x, y)] = x == 0 || y == 0 || x == level.Width - 1 || y == level.Height - 1 ? Tile.Wall : Tile.Floor;
        foreach (var w in walls ?? Array.Empty<Cell>()) level[w] = Tile.Wall;
        foreach (var at in guards)
            level.Guards.Add(new GuardSpawn(new[] { at }, new[] { 16 }, new[] { new Cell(0, 1) }, false));
        config.TurnBased = false;
        return new Game(level, config, length: 8);
    }

    [Fact]
    public void ChasingGuardsNeverShareATile()
    {
        var game = GameWithGuards(new GameConfig { GuardSussSight = 10 }, new Cell(5, 9), new[] { new Cell(4, 3), new Cell(6, 3), new Cell(5, 2) });
        for (int t = 0; t < 400 && game.Status == GameStatus.Playing; t++)
        {
            game.Step(null);
            Assert.Equal(game.Guards.Count, game.Guards.Select(g => g.Position).Distinct().Count());
        }
        Assert.True(game.Length < 8, "the guards should still reach the snake");
    }

    [Fact]
    public void GuardBehindAnotherInACorridorWaitsRatherThanBackingOff()
    {
        // A one-wide corridor down x = 5, open at the top so there is a long way round.
        var walls = Enumerable.Range(4, 9).SelectMany(y => new[] { new Cell(4, y), new Cell(6, y) });
        var game = GameWithGuards(new GameConfig { GuardSussSight = 10 }, new Cell(5, 11), new[] { new Cell(5, 5), new Cell(5, 4) }, walls);
        var back = game.Guards[1];
        int lowest = back.Position.Y;
        for (int t = 0; t < 200; t++)
        {
            game.Step(null);
            Assert.True(back.Position.Y >= lowest, $"the guard behind backed off to {back.Position}");
            lowest = Math.Max(lowest, back.Position.Y);
            Assert.NotEqual(game.Guards[0].Position, back.Position);
        }
    }

    [Fact]
    public void TheStepIsOneSnakeMoveAndTheWorldKeepsPace()
    {
        // The step is the one unit of time, one snake move; guards walk a cell a step, tanks every other step,
        // and the world steps with the snake unless the environment factor slows it.
        var c = new GameConfig();
        Assert.Equal(1, c.GuardSpeed);
        Assert.Equal(2, c.TankSpeed);
        Assert.Equal(1, c.EnvironmentFactor);
    }

    [Fact]
    public void OneBiteHeadOnEatsASussingGuard()
    {
        // The guard at (5, 5) looks south straight at the head on (5, 6). No inner sight, so it only susses.
        var game = NewGame(new GameConfig { SussPauseSteps = 50, GuardAlertSight = 0 }, guardAt: new Cell(5, 5), spawn: new Cell(5, 6));
        Assert.Equal(GuardMode.Suss, game.Guards.Single().Mode);
        Assert.False(game.WouldBite(Dir.N));

        game.Step(Dir.N);

        Assert.Empty(game.Guards);
        Assert.Equal(new Cell(5, 5), game.Head);
        Assert.Equal(5, game.Length);
        Assert.Null(game.LastStrike);
    }

    [Theory]
    [InlineData(5, 4, GameStatus.Playing)]
    // The hit takes the last tail segment: the run ends and the guard is not eaten.
    [InlineData(2, 1, GameStatus.Caught)]
    public void AChasingGuardHitsBeforeItIsEaten(int start, int left, GameStatus status)
    {
        var game = NewGame(new GameConfig(), guardAt: new Cell(5, 5), spawn: new Cell(5, 6), length: start);
        var guard = game.Guards.Single();
        Assert.Equal(GuardMode.Chase, guard.Mode);
        Assert.True(game.WouldBite(Dir.N));

        game.Step(Dir.N);

        bool eaten = status == GameStatus.Playing;
        Assert.Equal((left, status, eaten), (game.Length, game.Status, game.Guards.Count == 0));
        Assert.Equal(eaten ? new Cell(5, 5) : new Cell(5, 6), game.Head);
        Assert.Equal((guard, game.StepCount), game.LastStrike);
    }

    [Fact]
    public void LeavingARoomSendsItsGuardsBackToTheirStart()
    {
        // Two rooms side by side, sharing the wall at x = 10 with a doorway at (10, 7).
        var level = new Level(Level.RoomStrideX * 2 + 1, RoomDef.Height) { Spawn = new Cell(7, 7) };
        for (int x = 0; x < level.Width; x++)
            for (int y = 0; y < level.Height; y++)
                level[new Cell(x, y)] = x % Level.RoomStrideX == 0 || y == 0 || y == level.Height - 1 ? Tile.Wall : Tile.Floor;
        level[new Cell(10, 7)] = Tile.Floor;
        level.Guards.Add(new GuardSpawn(new[] { new Cell(5, 3) }, new[] { 16 }, new[] { new Cell(0, 1) }, false));
        var game = new Game(level, new GameConfig { TurnBased = false, SussPauseSteps = 1 }, length: 5);
        var guard = game.Guards.Single();
        Assert.Equal(GuardMode.Suss, guard.Mode);

        // Let the guard come after the snake, then slip east into the next room.
        for (int t = 0; t < 12; t++) game.Step(null);
        Assert.NotEqual(new Cell(5, 3), guard.Position);
        for (int t = 0; t < 200 && game.Head.X < 11; t++) game.Step(Dir.E);

        Assert.Equal(new Cell(11, 7), game.Head);
        Assert.Equal(new Cell(5, 3), guard.Position);
    }

    [Fact]
    public void GuardAboutToBeEatenDoesNotTurnFirst()
    {
        // A guard at (5, 5) looks north and turns clockwise every 16 ticks; the snake waits on its
        // east side, then sets off west into it two ticks before the spin would turn it to face the snake.
        var game = NewGame(new GameConfig(), guardAt: new Cell(5, 5), look: new Cell(0, -1), spawn: new Cell(6, 5), spin: true);
        var guard = game.Guards.Single();
        for (int t = 0; t < 14; t++) game.Step(null);
        Assert.Equal(new Cell(0, -1), guard.Look);

        for (int t = 0; t < 8; t++) game.Step(t == 0 ? Dir.W : null);

        Assert.Empty(game.Guards);
        Assert.Equal(new Cell(5, 5), game.Head);
        Assert.Equal(1, game.GuardsEaten);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADoorTriggersOnlyWhileAllItsButtonsArePressedOrHoldsOnceTriggered(bool hold)
    {
        // Buttons A (the spawn) and B both link to a shut door. No guards.
        var level = new Level(RoomDef.Width, RoomDef.Height) { Spawn = new Cell(5, 7) };
        for (int x = 0; x < level.Width; x++)
            for (int y = 0; y < level.Height; y++)
                level[new Cell(x, y)] = x == 0 || y == 0 || x == level.Width - 1 || y == level.Height - 1 ? Tile.Wall : Tile.Floor;
        Cell a = new(5, 7), b = new(5, 6), door = new(9, 3);
        level.Buttons[a] = new[] { door };
        level.Buttons[b] = new[] { door };
        level.Gates[door] = false;
        if (hold) level.Holds.Add(door);
        var game = new Game(level, new GameConfig { TurnBased = false }, length: 5);
        void Move(Dir d) => game.Step(d);

        game.Step(null);
        Assert.True(game.IsPressed(a));
        Assert.False(game.IsPressed(b));
        Assert.False(game.IsGateOpen(door));   // one of its two buttons is not enough
        Assert.False(game.IsOpen(door));

        Move(Dir.N);   // head on B, tail still on A
        Assert.True(game.IsPressed(b));
        Assert.True(game.IsGateOpen(door));

        for (int i = 0; i < 3; i++) Move(Dir.N);
        Move(Dir.E);   // the snake has left A
        Assert.Equal(hold, game.IsPressed(a));   // a held door keeps its buttons down
        Assert.Equal(hold, game.IsGateOpen(door));
    }

    [Fact]
    public void ButtonLinksToOtherButtonsAreDropped()
    {
        var room = RoomPool.Parse("""
            {"rooms":[{"id":"r","doors":"N","tiles":["###########","#.........#","#.........#","#.........#","#.........#","#.........#","#.........#","#.........#","#.........#","#.........#","#.........#","#.........#","#.........#","#.........#","#.........#","#.........#","###########"],
              "gates":[{"at":[5,3],"hold":true}],"buttons":[{"at":[2,2],"links":[[3,3],[5,3]]},{"at":[3,3],"links":[[5,3]]}]}]}
            """).Rooms[0];
        Assert.True(room.Gates.Single().Hold);
        Assert.Equal(new[] { new Cell(5, 3) }, room.Buttons.First().Links);
    }

    [Fact]
    public void PatrollingGuardStartsOnItsFirstNodesFacingAndTakesEachNodesFacingTheStepAfterArriving()
    {
        // Two nodes, (2, 3) facing east and (2, 9) facing west, back and forth; the snake waits out of sight.
        var level = new Level(RoomDef.Width, RoomDef.Height) { Spawn = new Cell(9, 14) };
        for (int x = 0; x < level.Width; x++)
            for (int y = 0; y < level.Height; y++)
                level[new Cell(x, y)] = x == 0 || y == 0 || x == level.Width - 1 || y == level.Height - 1 ? Tile.Wall : Tile.Floor;
        var route = Enumerable.Range(3, 7).Select(y => new Cell(2, y)).Concat(Enumerable.Range(4, 5).Reverse().Select(y => new Cell(2, y))).ToList();
        var waits = route.Select((c, i) => i == 0 || i == 6 ? 16 : 0).ToList();
        var looks = route.Select((c, i) => i < 6 ? new Cell(1, 0) : new Cell(-1, 0)).ToList();
        level.Guards.Add(new GuardSpawn(route, waits, looks, false));
        var game = new Game(level, new GameConfig { TurnBased = false }, length: 1);
        var guard = game.Guards.Single();

        Assert.Equal(new Cell(1, 0), guard.Look);   // first node's facing, not the last cell's
        game.Step(null);
        Assert.NotEqual(new Cell(2, 3), guard.WalkTo);   // sets off at once, without its first node's wait
        Assert.Equal(new Cell(1, 0), guard.Look);
        for (int t = 0; t < 200 && guard.Position != new Cell(2, 9); t++) game.Step(null);
        Assert.Equal(new Cell(1, 0), guard.Look);   // still facing the way it walked in on the step it arrives
        for (int t = 0; t < 8; t++) game.Step(null);
        Assert.Equal(new Cell(-1, 0), guard.Look);   // took the second node's facing on the step after
    }

    [Fact]
    public void TestRoomStartsOnASpawnOrADoorway()
    {
        var withSpawn = RoomPool.Parse(System.IO.File.ReadAllText(RoomsJson())).Rooms.First(r => r.HasSpawn);
        var level = LevelGenerator.TestRoom(withSpawn, 1);
        Assert.Equal('S', withSpawn[level.Spawn.X, level.Spawn.Y]);

        var noSpawn = RoomPool.Parse(System.IO.File.ReadAllText(RoomsJson())).Rooms.First(r => !r.HasSpawn && r.Doors.Any());
        level = LevelGenerator.TestRoom(noSpawn, 1);
        Assert.True(Level.IsOnRoomBorder(level.Spawn));   // in a doorway on the room's edge
        Assert.True(level.IsWalkable(level.Spawn));
        Assert.Equal(GameStatus.Playing, new Game(level, new GameConfig()).Status);

        // Whichever doorway it starts in, right and bottom walls included, the snake is in this room.
        for (int seed = 0; seed < 40; seed++)
            Assert.Equal(new Cell(0, 0), new Game(LevelGenerator.TestRoom(noSpawn, seed), new GameConfig()).ActiveRoom);
    }

    [Fact]
    public void DebugTailSegmentsShrinkAtOnceAndGrowAsTheSnakeMoves()
    {
        var game = NewGame(new GameConfig { GuardAlertSight = 0, GuardSussSight = 0 }, guardAt: new Cell(2, 2), spawn: new Cell(5, 12));
        game.SetTailSegments(1);
        Assert.Equal(2, game.Length);
        Assert.True(game.Snake.Count <= 2);
        game.SetTailSegments(3);
        Assert.Equal(4, game.Length);
        for (int t = 0; t < 40; t++) game.Step(Dir.N);
        Assert.Equal(4, game.Snake.Count);
    }

    [Fact]
    public void PatrollingGuardThatWalksIntoTheHeadIsAlertedInsteadOfAttacking()
    {
        // Walking south from (2, 3) to (2, 9) looking east, so it never sees the head waiting at (2, 6).
        var level = new Level(RoomDef.Width, RoomDef.Height) { Spawn = new Cell(2, 6) };
        for (int x = 0; x < level.Width; x++)
            for (int y = 0; y < level.Height; y++)
                level[new Cell(x, y)] = x == 0 || y == 0 || x == level.Width - 1 || y == level.Height - 1 ? Tile.Wall : Tile.Floor;
        var route = Enumerable.Range(3, 7).Select(y => new Cell(2, y)).ToList();
        level.Guards.Add(new GuardSpawn(route, route.Select(_ => 0).ToList(), route.Select(_ => new Cell(1, 0)).ToList(), false));
        var game = new Game(level, new GameConfig { TurnBased = false }, length: 3);
        var guard = game.Guards.Single();

        for (int t = 0; t < 100 && guard.Mode == GuardMode.Patrol; t++) game.Step(null);
        Assert.Equal(GuardMode.Chase, guard.Mode);
        Assert.Equal(3, game.Length);   // alerted, not attacked
    }

    [Fact]
    public void SussingGuardWalksOverToLookThenHeadsBack()
    {
        // The guard at (6, 3) looks south and sees the head on (6, 8), in its outer sight. Blinded from then on,
        // it stands a step, walks to where it saw the head (the head having moved on), looks a step, and goes back.
        var config = new GameConfig { GuardAlertSight = 3, GuardSussSight = 3 };
        var game = NewGame(config, guardAt: new Cell(6, 3), spawn: new Cell(6, 8));
        var guard = game.Guards.Single();
        Assert.Equal(GuardMode.Suss, guard.Mode);
        config.GuardAlertSight = config.GuardSussSight = 0;
        game.Step(Dir.E);   // off the cell it is making for
        var trail = new List<(GuardMode Mode, Cell At)> { (guard.Mode, guard.Position) };
        for (int t = 0; t < 60 && !(trail.Count > 0 && guard.Mode == GuardMode.Patrol); t++)
        {
            game.Step(null);
            trail.Add((guard.Mode, guard.Position));
        }
        Assert.Equal((GuardMode.Suss, new Cell(6, 3)), trail[0]);   // the pause on spotting
        Assert.Equal((GuardMode.Search, new Cell(6, 8)), trail.First(s => s.Mode != GuardMode.Suss));   // on the mark, looking
        Assert.Single(trail, s => s.Mode == GuardMode.Search);
        Assert.Equal(GuardMode.Patrol, guard.Mode);
        Assert.Equal(new Cell(6, 3), guard.Position);
        Assert.Equal(5, game.Length);
        Assert.False(game.Alerted);
    }

    [Fact]
    public void ChasingGuardTurnsDiagonallyToTheHeadAsItLeavesView()
    {
        // A chaser at (2, 2) looking south at the head on (2, 7). The head runs east along row 7 and slips
        // behind a wall at (5, 4..6); the guard turns (diagonally) to the cell it went to.
        var level = new Level(RoomDef.Width, RoomDef.Height) { Spawn = new Cell(2, 7) };
        for (int x = 0; x < level.Width; x++)
            for (int y = 0; y < level.Height; y++)
                level[new Cell(x, y)] = x == 0 || y == 0 || x == level.Width - 1 || y == level.Height - 1 || (x == 4 && y is >= 3 and <= 6) ? Tile.Wall : Tile.Floor;
        level.Guards.Add(new GuardSpawn(new[] { new Cell(2, 2) }, new[] { 16 }, new[] { new Cell(0, 4) }, false));
        // Inner sight out to 6 cells: the head 5 cells away alerts it at once.
        var game = new Game(level, new GameConfig { TurnBased = false, GuardAlertSight = 6, GuardSussSight = 0 }, length: 2);
        var guard = game.Guards.Single();
        for (int t = 0; t < 3; t++) game.Step(null);   // it comes after the head while the head waits
        Assert.Equal(GuardMode.Chase, guard.Mode);
        bool slipped = false;
        for (int t = 0; t < 80 && !slipped && game.Status == GameStatus.Playing; t++)
        {
            bool seen = game.Vision.Contains(game.Head);
            game.Step(Dir.E);
            if (seen && !game.Vision.Contains(game.Head))
            {
                slipped = true;
                Assert.Equal(game.Head, guard.LastSeen);
                var to = game.Head - guard.Position;
                Assert.True(to.X != 0 && to.Y != 0);   // a diagonal turn
                Assert.Equal(to.EighthAngle, guard.FacingAngle);
            }
        }
        Assert.True(slipped);
    }

    [Fact]
    public void HeadInAOneCellCorridorDoesNotSendAChaserTheLongWayRound()
    {
        // The guard-test room: a one-cell corridor up the middle (x = 5, rows 4 to 6) with open ways round it.
        // The guard below chases the head up the corridor and keeps straight behind it as it comes out the
        // top, instead of stepping aside to go round as if the head blocked the corridor.
        string[] tiles =
        {
            "###########", "#.........#", "#.........#", "#.........#", "#...#.#...#", "#..##.##..#", "#...#.#...#",
            "#.........#", "#.........#", "#.........#", "#.........#", "#.........#", "#.........#", "#.........#",
            "#.........#", "#.........#", "###########",
        };
        var level = new Level(RoomDef.Width, RoomDef.Height) { Spawn = new Cell(5, 10) };
        for (int x = 0; x < level.Width; x++)
            for (int y = 0; y < level.Height; y++)
                level[new Cell(x, y)] = tiles[y][x] == '#' ? Tile.Wall : Tile.Floor;
        level.Guards.Add(new GuardSpawn(new[] { new Cell(5, 13) }, new[] { 16 }, new[] { new Cell(0, -4) }, false));
        var game = new Game(level, new GameConfig { TurnBased = false }, length: 4);
        var guard = game.Guards.Single();

        for (int t = 0; t < 70; t++)
        {
            game.Step(Dir.N);
            Assert.Equal(5, guard.Position.X);
            Assert.Equal(5, guard.WalkTo.X);
        }
        Assert.Equal(new Cell(5, 1), game.Head);
        Assert.True(guard.Position.Y <= 6);   // it followed up the corridor
    }

    [Fact]
    public void ChaserNeverFlipsBackToAFacingItJustLeft()
    {
        // The guard-test room: a chaser at (5, 13) and the head at (6, 11), north-east of it, running north.
        // The way to the head rounds to north one moment and north-east the next; the guard keeps facing
        // north-east as it follows, instead of flipping between the two every few ticks.
        string[] tiles =
        {
            "###########", "#.........#", "#.........#", "#.........#", "#...#.#...#", "#..##.##..#", "#...#.#...#",
            "#.........#", "#.........#", "#.........#", "#.........#", "#.........#", "#.........#", "#.........#",
            "#.........#", "#.........#", "###########",
        };
        var level = new Level(RoomDef.Width, RoomDef.Height) { Spawn = new Cell(6, 11) };
        for (int x = 0; x < level.Width; x++)
            for (int y = 0; y < level.Height; y++)
                level[new Cell(x, y)] = tiles[y][x] == '#' ? Tile.Wall : Tile.Floor;
        level.Guards.Add(new GuardSpawn(new[] { new Cell(5, 13) }, new[] { 16 }, new[] { new Cell(0, -4) }, false));
        var game = new Game(level, new GameConfig { TurnBased = false, SussPauseSteps = 1 }, length: 4);
        var guard = game.Guards.Single();
        var turns = new List<(int Tick, int Angle)>();
        for (int t = 0; t < 80 && game.Status == GameStatus.Playing; t++)
        {
            game.Step(Dir.N);
            if (guard.Mode != GuardMode.Chase || (turns.Count > 0 && turns[^1].Angle == guard.FacingAngle)) continue;
            turns.Add((t, guard.FacingAngle));
            if (turns.Count >= 3)
                Assert.False(turns[^1].Angle == turns[^3].Angle && turns[^1].Tick - turns[^3].Tick <= 1,
                    $"flipped back to {turns[^1].Angle} at tick {turns[^1].Tick}");
        }
        Assert.NotEmpty(turns);
    }

    [Fact]
    public void ChasersSplitEvenlyBetweenEquallyShortFirstSteps()
    {
        // A sussing guard that sees the head two cells across and two down can head off east or south: both
        // are on a shortest way. Over many places in the room it should pick each about as often.
        int across = 0, down = 0;
        for (int x = 2; x <= 6; x++)
            for (int y = 2; y <= 11; y++)
            {
                var game = NewGame(new GameConfig(), guardAt: new Cell(x, y), look: new Cell(1, 1), spawn: new Cell(x + 2, y + 2));
                var guard = game.Guards.Single();
                Assert.True(guard.IsAlerted);
                var first = game.PathOf(guard)[0];
                if (first == new Cell(x + 1, y)) across++;
                else if (first == new Cell(x, y + 1)) down++;
            }
        Assert.Equal(50, across + down);
        Assert.InRange(across, 15, 35);
    }

    [Fact]
    public void LevelsAreToppedUpToTheirIntelCountAndTheHeadCollectsIntel()
    {
        var pool = RoomPool.Parse(System.IO.File.ReadAllText(RoomsJson()));
        var config = new GameConfig();
        Assert.Equal(3 + 4 * 1, config.IntelForLevel(4));
        for (int seed = 1; seed <= 20; seed++)
        {
            var level = LevelGenerator.Generate(pool, seed, 4, config.IntelForLevel(4));
            Assert.True(level.Intel.Count >= 7);
            // Topped-up intel only go in rooms without intel in reward spots of their own.
            var roomIntel = level.Intel.Where(c => level.RewardSpots.Any(r => r.At == c)).ToHashSet();
            var ownRooms = roomIntel.Select(Level.RoomOriginOf).ToHashSet();
            Assert.All(level.Intel.Where(c => !roomIntel.Contains(c)), c => Assert.DoesNotContain(Level.RoomOriginOf(c), ownRooms));
            Assert.All(level.Intel, c =>
            {
                Assert.Equal(Tile.Floor, level[c]);
                Assert.False(Level.IsOnRoomBorder(c));
                Assert.NotEqual(level.Spawn, c);
                Assert.DoesNotContain(c, level.Crates);
                Assert.False(level.Keycards.ContainsKey(c));
            });
        }

        // Intel right ahead of the head is picked up when the head moves onto it.
        var game = NewGame(new GameConfig());
        var level2 = game.Level;
        var ahead = game.Head.Step(Dir.N);
        level2.Intel.Add(ahead);
        game = new Game(level2, new GameConfig { TurnBased = false }, length: 3);
        for (int t = 0; t < 4; t++) game.Step(Dir.N);
        Assert.Equal(1, game.IntelCollected);
        Assert.Empty(game.Intel);
    }

    private static string RoomsJson([System.Runtime.CompilerServices.CallerFilePath] string here = "") =>
        System.IO.Path.Combine(System.IO.Path.GetDirectoryName(here)!, "..", "..", "src", "CloakAndAdder.Web", "wwwroot", "rooms.json");

    [Fact]
    public void SledgehammerBreaksOnlyDestructibleWalls()
    {
        var level = new Level(7, 7) { Spawn = new Cell(3, 3) };
        for (int y = 0; y < 7; y++)
            for (int x = 0; x < 7; x++)
                level[new Cell(x, y)] = x == 0 || y == 0 || x == 6 || y == 6 ? Tile.Wall : Tile.Floor;
        level[new Cell(3, 2)] = level[new Cell(2, 3)] = Tile.Wall;
        level.Breakables.Add(new Cell(3, 2));

        Assert.False(new Game(level).CanMove(Dir.N));
        var game = new Game(level, powerups: new Dictionary<int, PowerupKind> { [1] = PowerupKind.Sledgehammer });
        Assert.False(game.CanMove(Dir.W));
        game.Step(Dir.N);
        Assert.Equal(new Cell(3, 2), game.Head);
        Assert.Contains(new Cell(3, 2), game.Broken);
        Assert.True(game.IsOpen(new Cell(3, 2)));
    }
}

public class GuardButtonTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GuardPressesAButtonOnTheStepItWalksOnOrOff(bool hold)
    {
        var level = new Level(RoomDef.Width, RoomDef.Height) { Spawn = new Cell(1, 14) };
        for (int x = 0; x < level.Width; x++)
            for (int y = 0; y < level.Height; y++)
                level[new Cell(x, y)] = x == 0 || y == 0 || x == level.Width - 1 || y == level.Height - 1 ? Tile.Wall : Tile.Floor;
        Cell button = new(6, 2), gate = new(8, 8), a = new(5, 2), c = new(7, 2);
        level.Buttons[button] = new[] { gate };
        level.Gates[gate] = false;
        if (hold) level.Holds.Add(gate);
        var north = new Cell(0, -1);
        level.Guards.Add(new GuardSpawn(new[] { a, button, c, button }, new[] { 1, 1, 1, 1 }, new[] { north, north, north, north }, false));
        var game = new Game(level, new GameConfig { TurnBased = false });
        var guard = game.Guards.Single();
        Assert.False(game.IsGateOpen(gate));

        bool been = false;
        for (int t = 0; t < 12; t++)
        {
            game.Step(null);
            bool on = guard.Position == button;
            been |= on;
            Assert.Equal(on || hold && been, game.IsPressed(button));
            Assert.Equal(on || hold && been, game.IsGateOpen(gate));
        }
        Assert.True(been);
    }
}

public class GuardLookAtNodeTests
{
    [Fact]
    public void AWaypointCanLookTowardsAnother()
    {
        var floor = "#" + new string('.', RoomDef.Width - 2) + "#";
        var wall = new string('#', RoomDef.Width);
        var tiles = Enumerable.Repeat(floor, RoomDef.Height - 2).Prepend(wall).Append(wall);
        // Node 0 looks at node 1; node 1 at node 2, which shares its cell, so on to node 0.
        var json = $$"""{"id":"t","v":7,"tiles":[{{string.Join(",", tiles.Select(t => $"\"{t}\""))}}],"guards":[{"path":[[2,2,4,1],[6,5,4,2],[6,5,4,0]]}]}""";
        using var doc = System.Text.Json.JsonDocument.Parse(json);

        var guard = RoomDef.FromJson(doc.RootElement).Guards.Single();

        Assert.Equal(new[] { new Cell(4, 3), new Cell(-4, -3), new Cell(-4, -3) }, guard.Looks);
        Assert.Equal(guard.Looks, guard.BackLooks);
    }
}

public class EditorSettingsTests
{
    [Fact]
    public void EditorDefaultsAreTheGames()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(dir.FullName, "src"))) dir = dir.Parent!;
        var html = File.ReadAllText(Path.Combine(dir.FullName, "src/CloakAndAdder.Web/wwwroot/editor/index.html"));
        var line = System.Text.RegularExpressions.Regex.Match(html, @"const DEFAULT_SETTINGS = (\{.*\});").Groups[1].Value;
        var editor = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, int>>(line)!;
        editor.Remove("MoveMs"); // the view's, not GameConfig's

        var config = new GameConfig();
        Assert.All(editor, s => Assert.Equal(Convert.ToInt32(typeof(GameConfig).GetProperty(s.Key)!.GetValue(config)), s.Value));
    }
}

public class DoorTests
{
    // A guard walking east from (5,2) through the door at (6,2) and back; the door is worked by the button at the spawn or nowhere near.
    private static Level Room(bool open, Cell button)
    {
        var level = new Level(RoomDef.Width, RoomDef.Height) { Spawn = new Cell(1, 14) };
        for (int x = 0; x < level.Width; x++)
            for (int y = 0; y < level.Height; y++)
                level[new Cell(x, y)] = x == 0 || y == 0 || x == level.Width - 1 || y == level.Height - 1 ? Tile.Wall : Tile.Floor;
        var gate = new Cell(6, 2);
        level.Buttons[button] = new[] { gate };
        level.Gates[gate] = open;
        return level;
    }

    private static Game WithGuard(Level level, int speed)
    {
        var east = new Cell(1, 0);
        level.Guards.Add(new GuardSpawn(new Cell[] { new(5, 2), new(6, 2), new(7, 2), new(6, 2) }, new[] { 0, 0, 0, 0 }, new[] { east, east, east, east }, false));
        return new Game(level, new GameConfig { TurnBased = false, GuardSpeed = speed });
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void AShutDoorHoldsAPatrollingGuard(int speed)
    {
        var game = WithGuard(Room(open: false, new Cell(9, 9)), speed);
        for (int t = 0; t < 12; t++)
        {
            game.Step(null);
            Assert.NotEqual(new Cell(6, 2), game.Guards[0].Position);
            Assert.False(game.IsGateOpen(new Cell(6, 2)));
        }
    }

    [Fact]
    public void AGuardWhoseWayIsShutWalksToTheNextNodeInItsList()
    {
        // A corridor along y = 2 with a shut door at (6, 2); nodes in order: (3, 2), (8, 2) behind it, (1, 2).
        var level = Room(open: false, new Cell(9, 9));
        for (int x = 1; x < 10; x++) level[new Cell(x, 1)] = level[new Cell(x, 3)] = Tile.Wall;
        var route = new[] { 3, 4, 5, 6, 7, 8, 7, 6, 5, 4, 3, 2, 1, 2 }.Select(x => new Cell(x, 2)).ToArray();
        var nodes = route.Select(c => c.X is 3 or 8 or 1).ToArray();
        level.Guards.Add(new GuardSpawn(route, new int[route.Length], route.Select(_ => new Cell(0, 1)).ToArray(), false, nodes));
        var game = new Game(level, new GameConfig { TurnBased = false, GuardSpeed = 1 });
        var seen = new List<int>();
        for (int t = 0; t < 12; t++) { game.Step(null); seen.Add(game.Guards[0].Position.X); }
        Assert.Equal(new[] { 4, 5, 4, 3, 2, 1, 2, 3, 4, 5, 4, 3 }, seen);
    }

    [Fact]
    public void AnOpenDoorWaitsForAGuardToLeaveBeforeShutting()
    {
        // The button shuts the open door; a crate keeps it pressed from the start.
        var level = Room(open: true, new Cell(9, 9));
        var game = WithGuard(level, 1);
        game.Step(null);
        Assert.Equal(new Cell(6, 2), game.Guards[0].Position);
        game.Load(game.Save() with { Crates = new Cell[] { new(9, 9) } });
        game.Step(null);   // the guard walks on: the door shuts behind it
        Assert.Equal(new Cell(7, 2), game.Guards[0].Position);
        Assert.False(game.IsGateOpen(new Cell(6, 2)));
    }
}

public class GuardCrowdTests
{
    // Guards pacing a one-cell-wide corridor along y = 2.
    private static Game Corridor(params (int From, int To)[] beats)
    {
        var level = new Level(RoomDef.Width, RoomDef.Height) { Spawn = new Cell(1, 14) };
        for (int x = 0; x < level.Width; x++)
            for (int y = 0; y < level.Height; y++)
                level[new Cell(x, y)] = y == 2 && x is > 0 and < 10 || y == 14 && x is > 0 and < 10 ? Tile.Floor : Tile.Wall;
        foreach (var (from, to) in beats)
        {
            int step = Math.Sign(to - from);
            var there = Enumerable.Range(0, Math.Abs(to - from) + 1).Select(i => new Cell(from + i * step, 2)).ToList();
            var route = there.Concat(there.Skip(1).SkipLast(1).Reverse()).ToArray();
            level.Guards.Add(new GuardSpawn(route, new int[route.Length], route.Select(_ => new Cell(0, 1)).ToArray(), false));
        }
        return new Game(level, new GameConfig { TurnBased = false });
    }

    [Theory]
    [InlineData(1, 9, 9, 1)]   // head on, a gap of odd length
    [InlineData(1, 8, 8, 1)]   // and of even
    [InlineData(1, 9, 5, 5)]   // one that never moves, in the way
    public void PatrolsNeverShareACellOrLockUp(int a, int b, int c, int d)
    {
        var game = Corridor((a, b), (c, d));
        var moved = new[] { 0, 0 };
        for (int t = 0; t < 200; t++)
        {
            var before = game.Guards.Select(g => g.Position).ToList();
            game.Step(null);
            Assert.NotEqual(game.Guards[0].Position, game.Guards[1].Position);
            Assert.False(game.Guards[0].Position == before[1] && game.Guards[1].Position == before[0], "passed through");
            if (t >= 150) for (int i = 0; i < 2; i++) if (game.Guards[i].Position != before[i]) moved[i]++;
        }
        Assert.True(moved[0] > 10);
        if (c != d) Assert.True(moved[1] > 10);
    }

    [Fact]
    public void TrajectoryAnalysisFollowsGuardsThatBlockEachOther()
    {
        var game = Corridor((1, 9), (5, 1), (9, 3));
        for (int t = 0; t < 300; t++)
        {
            var next = game.NextGuardCells().ToDictionary(n => n.Guard, n => n.To);
            var expected = game.Guards.Select(g => next.GetValueOrDefault(g, g.Position)).ToList();
            game.Step(null);
            Assert.Equal(expected, game.Guards.Select(g => g.Position));
        }
    }

    [Fact]
    public void ThreeInACorridorKeepMoving()
    {
        var game = Corridor((1, 9), (5, 1), (9, 3));
        int moved = 0;
        for (int t = 0; t < 300; t++)
        {
            var before = game.Guards.Select(g => g.Position).ToList();
            game.Step(null);
            Assert.Equal(3, game.Guards.Select(g => g.Position).Distinct().Count());
            if (t >= 250) moved += game.Guards.Where((g, i) => g.Position != before[i]).Count();
        }
        Assert.True(moved > 30);
    }
}
