using CloakAndAdder.Core;
using Xunit;

public class TapPowerupTests
{
    private static Level OpenRoom()
    {
        var level = new Level(RoomDef.Width, RoomDef.Height) { Spawn = new Cell(5, 8) };
        for (int x = 1; x < level.Width - 1; x++)
            for (int y = 1; y < level.Height - 1; y++)
                level[new Cell(x, y)] = Tile.Floor;
        return level;
    }

    [Fact]
    public void RattleTurnsGuardsToItsSegmentOncePerCopy()
    {
        var level = OpenRoom();
        level.Guards.Add(new GuardSpawn(new[] { new Cell(2, 2) }, new[] { 16 }, new[] { new Cell(0, -1) }, false));
        var game = new Game(level, length: 4, powerups: new Dictionary<int, PowerupKind> { [1] = PowerupKind.Rattle, [3] = PowerupKind.Rattle });
        for (int i = 0; i < 3; i++) game.Step(Dir.E);

        Assert.True(game.UseRattle(3));
        Assert.Equal(game.Snake[3] - game.Guards[0].Position, game.Guards[0].Look);
        Assert.False(game.UseRattle(3));
        Assert.True(game.IsSpent(3));
        Assert.False(game.IsSpent(1));
        Assert.False(game.Toggle(1));
    }

    [Fact]
    public void ASwitchedOffPassiveDoesNothing()
    {
        var game = new Game(OpenRoom(), length: 3, powerups: new Dictionary<int, PowerupKind> { [1] = PowerupKind.LowProfile });
        int shortened = game.Sight;
        Assert.True(game.Toggle(1));
        Assert.Equal((0, shortened + 1), (game.CountOf(PowerupKind.LowProfile), game.Sight));
        Assert.True(game.Toggle(1));
        Assert.Equal(shortened, game.Sight);
    }

    [Fact]
    public void ASwitchedOffSledgehammerIsNotATrap()
    {
        var level = new Level(RoomDef.Width, RoomDef.Height) { Spawn = new Cell(5, 1) };
        for (int x = 0; x < level.Width; x++)
            for (int y = 0; y < level.Height; y++)
                level[new Cell(x, y)] = x == 5 && y is > 0 and < 4 ? Tile.Floor : Tile.Wall;
        level.Breakables.Add(new Cell(5, 4));
        var game = new Game(level, length: 3, powerups: new Dictionary<int, PowerupKind> { [1] = PowerupKind.Sledgehammer }, off: new[] { 1 });
        game.Step(Dir.S);
        game.Step(Dir.S);

        Assert.Equal(GameStatus.Playing, game.Status);
        Assert.False(game.CanMove(Dir.S));
        Assert.True(game.Toggle(1));
        Assert.True(game.CanMove(Dir.S));
    }

    [Fact]
    public void ARattleSegmentOffToTheSideFreesTheSnake()
    {
        // Up and round to the right; the only way on is down, into a guard facing up.
        var level = new Level(RoomDef.Width, RoomDef.Height) { Spawn = new Cell(3, 6) };
        for (int x = 0; x < level.Width; x++)
            for (int y = 0; y < level.Height; y++)
                level[new Cell(x, y)] = Tile.Wall;
        foreach (var c in new Cell[] { new(3, 6), new(3, 5), new(3, 4), new(3, 3), new(4, 3), new(5, 3), new(5, 4) })
            level[c] = Tile.Floor;
        level.Guards.Add(new GuardSpawn(new[] { new Cell(5, 4) }, new[] { 16 }, new[] { new Cell(0, -1) }, false));
        var game = new Game(level, new GameConfig { GuardAlertSight = 0, GuardSussSight = 0 }, length: 6,
            powerups: new Dictionary<int, PowerupKind> { [3] = PowerupKind.Rattle });
        foreach (var d in new[] { Dir.N, Dir.N, Dir.N, Dir.E, Dir.E }) game.Step(d);

        Assert.Equal(GameStatus.Playing, game.Status);
        Assert.False(game.CanMove(Dir.S));
        Assert.True(game.UseRattle(3));
        Assert.True(game.CanMove(Dir.S));
    }

    [Fact]
    public void ARattledGuardStandsAndLooksForThreeTurns()
    {
        var level = OpenRoom();
        level.Guards.Add(new GuardSpawn(new[] { new Cell(2, 2), new Cell(2, 6) }, new[] { 0, 0 }, new[] { new Cell(0, 1), new Cell(0, -1) }, false));
        var game = new Game(level, new GameConfig { GuardAlertSight = 0, GuardSussSight = 0 }, length: 3,
            powerups: new Dictionary<int, PowerupKind> { [1] = PowerupKind.Rattle });
        game.Step(Dir.E);
        var guard = game.Guards[0];
        var (at, before) = (guard.Position, guard.Look);

        Assert.True(game.UseRattle());
        var look = guard.Look;
        Assert.NotEqual(before, look);
        Assert.Empty(game.NextGuardCells());
        foreach (var d in new[] { Dir.E, Dir.E, Dir.E })
        {
            game.Step(d);
            Assert.Equal((at, look), (guard.Position, guard.Look));
        }
        game.Step(Dir.N);
        Assert.NotEqual(at, guard.Position);
    }
}
