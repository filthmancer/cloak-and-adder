using CloakAndAdder.Core;
using Xunit;

public class GuardAlertTests
{
    /// <summary>
    /// One empty room with a guard standing at <paramref name="guardAt"/> (default (5, 3)) looking along
    /// <paramref name="look"/> (default south), and the snake spawning at <paramref name="spawn"/> (default (5, 7), in its sight).
    /// </summary>
    private static Game NewGame(GameConfig config, Cell? guardAt = null, Cell? look = null, Cell? spawn = null, bool spin = false)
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
        return new Game(level, config, length: 5);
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
    public void GuardThatLosesSightSearchesThenReturnsToItsRoute()
    {
        var config = new GameConfig { LoseSightSteps = 1 };
        var game = NewGame(config);
        var guard = game.Guards.Single();
        var modes = new List<GuardMode> { guard.Mode };
        while (guard.Mode == GuardMode.Suss) game.Step(null);
        modes.Add(guard.Mode);
        config.GuardSight = 0; // blind from now on (it is chasing), so the head is never seen again

        for (int t = 0; t < 300 && !(guard.Mode == GuardMode.Patrol && modes.Count > 1); t++)
        {
            game.Step(null);
            if (guard.Mode != modes[^1]) modes.Add(guard.Mode);
        }

        Assert.Equal(new[] { GuardMode.Suss, GuardMode.Chase, GuardMode.Search, GuardMode.Return, GuardMode.Patrol }, modes);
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
        var game = NewGame(new GameConfig { GuardSight = 10 }, guardAt: new Cell(2, 7), look: new Cell(1, 0), spawn: new Cell(8, 8));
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
        var game = GameWithGuards(new GameConfig { GuardSight = 10 }, new Cell(5, 9), new[] { new Cell(4, 3), new Cell(6, 3), new Cell(5, 2) });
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
        var game = GameWithGuards(new GameConfig { GuardSight = 10 }, new Cell(5, 11), new[] { new Cell(5, 5), new Cell(5, 4) }, walls);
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
    public void TheStepIsTheUnitOfTimeAndAMoveIsNeverBelowOne()
    {
        // The step is the one unit of time: a snake move is two of them, and never less than one.
        var c = new GameConfig();
        Assert.Equal(2, c.StepsPerMove);
        Assert.Equal(2, c.GuardSpeed);
        Assert.Equal(4, c.TankSpeed);
        c.SnakeSpeed = 0;
        Assert.Equal(1, c.StepsPerMove);
    }

    [Fact]
    public void TwoBitesHeadOnKillAnAlertedGuard()
    {
        // The guard at (5, 5) looks south straight at the head on (5, 6) and stays on alert the whole time.
        var game = NewGame(new GameConfig { SussSteps = 50 }, guardAt: new Cell(5, 5), spawn: new Cell(5, 6));
        var guard = game.Guards.Single();
        Assert.Equal(GuardMode.Suss, guard.Mode);

        for (int t = 0; t < 40 && game.Guards.Count > 0; t++)
        {
            game.Step(Dir.N);
            if (game.Guards.Count > 0) Assert.Equal(new Cell(5, 6), game.Head);
        }

        Assert.Empty(game.Guards);
        Assert.Equal(2, guard.Hits);
        Assert.Equal(2, game.Bites);
        // Still in its first alert, the guard does not strike back (no segment lost); the kill is still being
        // digested, so no growth yet.
        Assert.Equal(5, game.Length);
        for (int t = 0; t < 8; t++) game.Step(null);   // let the killing move finish
        Assert.Equal(new Cell(5, 5), game.Head);          // the kill moved the head into the guard's cell
        Assert.Contains(game.Head, game.Digests);
        Assert.Contains(new Cell(5, 5), game.Splatters);
        Assert.Equal(GameStatus.Playing, game.Status);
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
        var game = new Game(level, new GameConfig { TurnBased = false, SussSteps = 1 }, length: 5);
        var guard = game.Guards.Single();
        Assert.Equal(GuardMode.Suss, guard.Mode);

        // Let the guard come after the snake, then slip east into the next room.
        for (int t = 0; t < 24; t++) game.Step(null);
        Assert.NotEqual(new Cell(5, 3), guard.Position);
        for (int t = 0; t < 200 && game.Head.X < 11; t++) game.Step(Dir.E);

        Assert.Equal(new Cell(11, 7), game.Head);
        Assert.Equal(new Cell(5, 3), guard.Position);
        Assert.Equal(GuardMode.Patrol, guard.Mode);
        Assert.Equal(new Cell(0, 1), guard.Look);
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
        if (hold) level.HoldGates.Add(door);
        var game = new Game(level, new GameConfig { TurnBased = false }, length: 5);
        void Move(Dir d) { for (int t = 0; t < game.Config.StepsPerMove; t++) game.Step(d); }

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
        for (int t = 0; t < 16; t++) game.Step(null);
        Assert.Equal(new Cell(2, 3), guard.Position);   // waited its 16 ticks on the first node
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
        var game = NewGame(new GameConfig(), guardAt: new Cell(2, 2), spawn: new Cell(5, 12));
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
        Assert.Equal(GuardMode.Suss, guard.Mode);
        Assert.Equal(3, game.Length);   // alerted, not attacked
    }

    [Fact]
    public void SussingGuardThatLosesTheHeadWatchesWhereItWasThenHeadsBack()
    {
        // The guard at (6, 3) looks south at the head on (6, 6), which then runs east, out of its sight range.
        var game = NewGame(new GameConfig { SussSteps = 50, SussLoseSightSteps = 6 }, guardAt: new Cell(6, 3), spawn: new Cell(6, 6));
        var guard = game.Guards.Single();
        Assert.Equal(GuardMode.Suss, guard.Mode);
        int lostAt = -1;
        Cell lastSeen = default;
        for (int t = 0; t < 80 && guard.Mode == GuardMode.Suss; t++)
        {
            game.Step(Dir.E);
            if (lostAt < 0 && !game.Vision.Contains(game.Head)) { lostAt = t; lastSeen = guard.LastSeen; }
            if (lostAt >= 0 && guard.Mode == GuardMode.Suss)
            {
                Assert.Equal(new Cell(6, 3), guard.Position);   // stands where it is
                Assert.Equal(lastSeen, guard.LastSeen);         // watching where it last saw the head
            }
            if (guard.Mode != GuardMode.Suss)
            {
                Assert.Equal(GuardMode.Return, guard.Mode);     // gave up: back to its route
                Assert.Equal(game.Config.SussLoseSightSteps, t - lostAt);   // watched for the full time
            }
        }
        Assert.True(lostAt >= 0);
        Assert.Equal(GuardMode.Return, guard.Mode);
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
        var game = new Game(level, new GameConfig { TurnBased = false, SussSteps = 1, GuardSight = 6 }, length: 2);
        var guard = game.Guards.Single();
        Assert.Equal(GuardMode.Suss, guard.Mode);
        for (int t = 0; t < 4; t++) game.Step(null);   // its suss runs out while the head waits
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
        var game = new Game(level, new GameConfig { TurnBased = false, SussSteps = 1 }, length: 4);
        var guard = game.Guards.Single();
        var turns = new List<(int Tick, int Angle)>();
        for (int t = 0; t < 80 && game.Status == GameStatus.Playing; t++)
        {
            game.Step(Dir.N);
            if (guard.Mode != GuardMode.Chase || (turns.Count > 0 && turns[^1].Angle == guard.FacingAngle)) continue;
            turns.Add((t, guard.FacingAngle));
            if (turns.Count >= 3)
                Assert.False(turns[^1].Angle == turns[^3].Angle && turns[^1].Tick - turns[^3].Tick <= game.Config.StepsPerMove,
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
                Assert.Equal(GuardMode.Suss, guard.Mode);
                var first = game.PathOf(guard)[0];
                if (first == new Cell(x + 1, y)) across++;
                else if (first == new Cell(x, y + 1)) down++;
            }
        Assert.Equal(50, across + down);
        Assert.InRange(across, 15, 35);
    }

    [Fact]
    public void LevelsAreToppedUpToTheirCoinCountAndTheHeadCollectsCoins()
    {
        var pool = RoomPool.Parse(System.IO.File.ReadAllText(RoomsJson()));
        var config = new GameConfig();
        Assert.Equal(3 + 4 * 1, config.CoinsForLevel(4));
        for (int seed = 1; seed <= 20; seed++)
        {
            var level = LevelGenerator.Generate(pool, seed, 4, config.CoinsForLevel(4));
            Assert.True(level.Coins.Count >= 7);
            // Topped-up coins only go in rooms without coins in reward spots of their own.
            var roomCoins = level.Coins.Where(c => level.RewardSpots.Any(r => r.At == c)).ToHashSet();
            var ownRooms = roomCoins.Select(Level.RoomOriginOf).ToHashSet();
            Assert.All(level.Coins.Where(c => !roomCoins.Contains(c)), c => Assert.DoesNotContain(Level.RoomOriginOf(c), ownRooms));
            Assert.All(level.Coins, c =>
            {
                Assert.Equal(Tile.Floor, level[c]);
                Assert.False(Level.IsOnRoomBorder(c));
                Assert.NotEqual(level.Spawn, c);
                Assert.DoesNotContain(c, level.Crates);
                Assert.False(level.Keycards.ContainsKey(c));
            });
        }

        // A coin right ahead of the head is picked up when the head moves onto it.
        var game = NewGame(new GameConfig());
        var level2 = game.Level;
        var ahead = game.Head.Step(Dir.N);
        level2.Coins.Add(ahead);
        game = new Game(level2, new GameConfig { TurnBased = false }, length: 3);
        for (int t = 0; t < 4; t++) game.Step(Dir.N);
        Assert.Equal(1, game.CoinsCollected);
        Assert.Empty(game.Coins);
    }

    private static string RoomsJson([System.Runtime.CompilerServices.CallerFilePath] string here = "") =>
        System.IO.Path.Combine(System.IO.Path.GetDirectoryName(here)!, "..", "..", "src", "CloakAndAdder.Web", "wwwroot", "rooms.json");
}
