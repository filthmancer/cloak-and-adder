using CloakAndAdder.Core;
using Xunit;

public class TrappedTests
{
    /// <summary>A one-wide dead-end corridor with a blind guard posted down it, facing the snake.</summary>
    private static Game MoveUpToAGuard(bool tank, bool turnBased, PowerupKind? powerup = null, int spawnY = 1)
    {
        var level = new Level(RoomDef.Width, RoomDef.Height) { Spawn = new Cell(5, spawnY) };
        for (int x = 0; x < level.Width; x++)
            for (int y = 0; y < level.Height; y++)
                level[new Cell(x, y)] = x == 5 && y is > 0 and < 9 ? Tile.Floor : Tile.Wall;
        level.Guards.Add(new GuardSpawn(new[] { new Cell(5, 4) }, new[] { 16 }, new[] { new Cell(0, -1) }, tank));
        var config = new GameConfig { TurnBased = turnBased, GuardAlertSight = 0, GuardSussSight = 0 };
        var powerups = powerup is { } p ? new Dictionary<int, PowerupKind> { [1] = p } : null;
        var game = new Game(level, config, length: 3, powerups: powerups);
        for (int y = spawnY; y < 3; y++) game.Step(Dir.S);
        Assert.Equal(new Cell(5, 3), game.Head);
        return game;
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void AGuardThatWillNeverMoveOffTraps(bool tank, bool turnBased) =>
        Assert.Equal(GameStatus.Trapped, MoveUpToAGuard(tank, turnBased).Status);

    [Fact]
    public void InRealTimeAGuardThatIsNotAPostedTankDoesNotTrap() =>
        Assert.Equal(GameStatus.Playing, MoveUpToAGuard(tank: false, turnBased: false).Status);

    [Fact]
    public void OuroborosLetsTheSnakeOutIfTheOtherEndHasRoom()
    {
        // Spawned a cell down, the tail tip has a free cell behind it; from the end of the corridor it has none.
        var game = MoveUpToAGuard(tank: true, turnBased: true, PowerupKind.Ouroboros, spawnY: 2);
        Assert.Equal(GameStatus.Playing, game.Status);
        Assert.True(game.UseOuroboros());
        Assert.Equal(GameStatus.Playing, game.Status);
        Assert.Equal(GameStatus.Trapped, MoveUpToAGuard(tank: true, turnBased: true, PowerupKind.Ouroboros).Status);
    }

    [Fact]
    public void RattleCountsOnlyAgainstAGuardItCanTurn()
    {
        Assert.Equal(GameStatus.Trapped, MoveUpToAGuard(tank: true, turnBased: true, PowerupKind.Rattle).Status);
        var game = MoveUpToAGuard(tank: false, turnBased: true, PowerupKind.Rattle);
        Assert.Equal(GameStatus.Playing, game.Status);
        Assert.True(game.UseRattle(Dir.S));
        Assert.True(game.CanMove(Dir.S));
    }
}
