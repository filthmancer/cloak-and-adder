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
        Assert.Equal(GuardMode.Alert, guard.Mode);

        for (int t = 0; t < 100 && game.Length == 5; t++) game.Tick(null);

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
        config.GuardSight = 0; // blind from now on, so the head is never seen again

        var modes = new List<GuardMode> { guard.Mode };
        for (int t = 0; t < 300 && !(guard.Mode == GuardMode.Patrol && modes.Count > 1); t++)
        {
            game.Tick(null);
            if (guard.Mode != modes[^1]) modes.Add(guard.Mode);
        }

        Assert.Equal(new[] { GuardMode.Alert, GuardMode.Chase, GuardMode.Search, GuardMode.Return, GuardMode.Patrol }, modes);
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
            game.Tick(game.Head.X > 5 ? Dir.W : null);
            Assert.Equal(7, guard.Position.Y);
        }
        Assert.Equal(4, game.Length);
    }

    [Fact]
    public void ChasingGuardStepsAlongTheLongerAxisFirst()
    {
        // Head 6 east and 1 south of the guard: of the equally short ways, the first step should be east.
        var game = NewGame(new GameConfig { GuardSight = 10 }, guardAt: new Cell(2, 7), look: new Cell(1, 0), spawn: new Cell(8, 8));
        var guard = game.Guards.Single();
        Assert.Equal(GuardMode.Alert, guard.Mode);
        for (int t = 0; t < 100 && guard.Position == new Cell(2, 7); t++) game.Tick(null);
        Assert.Equal(new Cell(3, 7), guard.Position);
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
            game.Tick(null);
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
            game.Tick(null);
            Assert.True(back.Position.Y >= lowest, $"the guard behind backed off to {back.Position}");
            lowest = Math.Max(lowest, back.Position.Y);
            Assert.NotEqual(game.Guards[0].Position, back.Position);
        }
    }

    [Fact]
    public void StepsKeepTheOldPaceAndNeverGoBelowOne()
    {
        var c = new GameConfig();
        Assert.Equal(8, c.TicksPerMove);
        Assert.Equal(8, c.Ticks(c.GuardSpeed));
        Assert.Equal(16, c.Ticks(c.TankSpeed));
        Assert.Equal(4, c.Ticks(0));
    }

    [Fact]
    public void TwoBitesHeadOnKillAnAlertedGuard()
    {
        // The guard at (5, 5) looks south straight at the head on (5, 6) and stays on alert the whole time.
        var game = NewGame(new GameConfig { AlertSteps = 50 }, guardAt: new Cell(5, 5), spawn: new Cell(5, 6));
        var guard = game.Guards.Single();
        Assert.Equal(GuardMode.Alert, guard.Mode);

        for (int t = 0; t < 40 && game.Guards.Count > 0; t++)
        {
            game.Tick(Dir.N);
            if (game.Guards.Count > 0) Assert.Equal(new Cell(5, 6), game.Head);
        }

        Assert.Empty(game.Guards);
        Assert.Equal(2, guard.Hits);
        Assert.Equal(2, game.Bites);
        // The first bite gets hit back (one segment lost); the kill is still being digested, so no growth yet.
        Assert.Equal(4, game.Length);
        for (int t = 0; t < 8; t++) game.Tick(null);   // let the killing move finish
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
        var game = new Game(level, new GameConfig { TurnBased = false, AlertSteps = 1 }, length: 5);
        var guard = game.Guards.Single();
        Assert.Equal(GuardMode.Alert, guard.Mode);

        // Let the guard come after the snake, then slip east into the next room.
        for (int t = 0; t < 24; t++) game.Tick(null);
        Assert.NotEqual(new Cell(5, 3), guard.Position);
        for (int t = 0; t < 200 && game.Head.X < 11; t++) game.Tick(Dir.E);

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
        for (int t = 0; t < 14; t++) game.Tick(null);
        Assert.Equal(new Cell(0, -1), guard.Look);

        for (int t = 0; t < 8; t++) game.Tick(t == 0 ? Dir.W : null);

        Assert.Empty(game.Guards);
        Assert.Equal(new Cell(5, 5), game.Head);
        Assert.Equal(1, game.GuardsEaten);
    }

    [Fact]
    public void ChainedButtonsOpenADoorOnlyWhileBothArePressed()
    {
        // Button A (the spawn) links to button B, which links to a shut door. No guards.
        var level = new Level(RoomDef.Width, RoomDef.Height) { Spawn = new Cell(5, 7) };
        for (int x = 0; x < level.Width; x++)
            for (int y = 0; y < level.Height; y++)
                level[new Cell(x, y)] = x == 0 || y == 0 || x == level.Width - 1 || y == level.Height - 1 ? Tile.Wall : Tile.Floor;
        Cell a = new(5, 7), b = new(5, 6), door = new(9, 3);
        level.Buttons[a] = new[] { b };
        level.Buttons[b] = new[] { door };
        level.Gates[door] = false;
        var game = new Game(level, new GameConfig { TurnBased = false }, length: 5);
        void Move(Dir d) { for (int t = 0; t < game.Config.TicksPerMove; t++) game.Tick(d); }

        game.Tick(null);
        Assert.True(game.IsPressed(a));
        Assert.False(game.IsActive(b));   // B, the end of the chain, is not pressed yet
        Assert.False(game.IsGateOpen(door));
        Assert.False(game.IsOpen(door));

        Move(Dir.N);   // head on B, tail still on A
        Assert.True(game.IsActive(b));
        Assert.True(game.IsGateOpen(door));

        for (int i = 0; i < 3; i++) Move(Dir.N);
        Move(Dir.E);   // the tail end leaves A
        Assert.False(game.IsPressed(a));
        Assert.True(game.IsPressed(b));
        Assert.False(game.IsGateOpen(door));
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
        for (int t = 0; t < 16; t++) game.Tick(null);
        Assert.Equal(new Cell(2, 3), guard.Position);   // waited its 16 ticks on the first node
        Assert.Equal(new Cell(1, 0), guard.Look);
        for (int t = 0; t < 200 && guard.Position != new Cell(2, 9); t++) game.Tick(null);
        Assert.Equal(new Cell(1, 0), guard.Look);   // still facing the way it walked in on the step it arrives
        for (int t = 0; t < 8; t++) game.Tick(null);
        Assert.Equal(new Cell(-1, 0), guard.Look);   // took the second node's facing on the step after
    }
}
