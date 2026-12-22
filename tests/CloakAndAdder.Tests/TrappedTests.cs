using CloakAndAdder.Core;
using Xunit;

public class TrappedTests
{
    /// <summary>A one-wide dead-end corridor from <paramref name="top"/> down, with a blind guard posted down it, facing the snake.</summary>
    private static Game MoveUpToAGuard(bool tank, bool turnBased, PowerupKind? powerup = null, int top = 1)
    {
        var level = new Level(RoomDef.Width, RoomDef.Height) { Spawn = new Cell(5, top) };
        for (int x = 0; x < level.Width; x++)
            for (int y = 0; y < level.Height; y++)
                level[new Cell(x, y)] = x == 5 && y >= top && y < 9 ? Tile.Floor : Tile.Wall;
        level.Guards.Add(new GuardSpawn(new[] { new Cell(5, 4) }, new[] { 16 }, new[] { new Cell(0, -1) }, tank));
        var config = new GameConfig { TurnBased = turnBased, GuardAlertSight = 0, GuardSussSight = 0 };
        var powerups = powerup is { } p ? new Dictionary<int, PowerupKind> { [1] = p } : null;
        var game = new Game(level, config, length: 3, powerups: powerups);
        for (int y = top; y < 3; y++) game.Step(Dir.S);
        // Walled in from the start, the snake only has to try the guard.
        if (top == 3) game.Step(Dir.S);
        Assert.Equal(new Cell(5, 3), game.Head);
        return game;
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void AGuardThatWillNeverMoveOffTrapsASnakeWithNoWayBack(bool tank, bool turnBased) =>
        Assert.Equal(GameStatus.Trapped, MoveUpToAGuard(tank, turnBased, top: 3).Status);

    [Fact]
    public void InRealTimeAGuardThatIsNotAPostedTankDoesNotTrap() =>
        Assert.Equal(GameStatus.Playing, MoveUpToAGuard(tank: false, turnBased: false, top: 3).Status);

    [Fact]
    public void ASnakeInADeadEndCanWaitItsTailInAndTurnBack()
    {
        var game = MoveUpToAGuard(tank: true, turnBased: true);
        Assert.Equal(GameStatus.Playing, game.Status);
        Assert.False(game.CanMove(Dir.N));
        game.Step(null, wait: true);
        game.Step(null, wait: true);
        Assert.Equal(GameStatus.Playing, game.Status);
        game.Step(Dir.N);
        Assert.Equal(new Cell(5, 2), game.Head);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RattleBehindTheSnakeDoesNotHelpWithNoWayBack(bool tank) =>
        Assert.Equal(GameStatus.Trapped, MoveUpToAGuard(tank, turnBased: true, PowerupKind.Rattle, top: 3).Status);
}
