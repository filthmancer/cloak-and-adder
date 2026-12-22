using CloakAndAdder.Core;
using Xunit;

public class SussToggleTests
{
    /// <summary>An empty room with a guard at (5, 3) looking south.</summary>
    private static Game NewGame(GameConfig config, Cell spawn)
    {
        var level = new Level(RoomDef.Width, RoomDef.Height) { Spawn = spawn };
        for (int x = 0; x < level.Width; x++)
            for (int y = 0; y < level.Height; y++)
                level[new Cell(x, y)] = x == 0 || y == 0 || x == level.Width - 1 || y == level.Height - 1 ? Tile.Wall : Tile.Floor;
        level.Guards.Add(new GuardSpawn(new[] { new Cell(5, 3) }, new[] { 16 }, new[] { new Cell(0, 1) }, false));
        config.TurnBased = false;
        return new Game(level, config, length: 5);
    }

    [Theory]
    [InlineData(false, GuardMode.Patrol)]
    [InlineData(true, GuardMode.Suss)]
    public void ATailInSightOnlyEverMakesAGuardSuss(bool on, GuardMode expected)
    {
        // Blind while the snake crawls out, then the head is off to the side and the tail crosses the inner sight.
        var config = new GameConfig { GuardAlertSight = 0, GuardSussSight = 0, TailSuss = on };
        var game = NewGame(config, new Cell(3, 5));
        var guard = game.Guards.Single();
        for (int i = 0; i < 4; i++) game.Step(Dir.E);
        config.GuardAlertSight = 3;
        game.Step(Dir.E);

        Assert.DoesNotContain(game.Head, game.VisibleCells(guard));
        Assert.Equal(expected, guard.Mode);
        Assert.False(game.Alerted);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AHeldTargetStaysOnceTheHeadHasLeftSight(bool hold)
    {
        // The head in the outer sight, then out of sight (the guard blinded), then back in it somewhere else.
        var config = new GameConfig { GuardAlertSight = 0, GuardSussSight = 10, SussPauseSteps = 20, HoldSussTarget = hold };
        var game = NewGame(config, new Cell(5, 8));
        var guard = game.Guards.Single();
        config.GuardSussSight = 0;
        game.Step(Dir.E);
        config.GuardSussSight = 10;
        game.Step(Dir.E);

        Assert.Equal(GuardMode.Suss, guard.Mode);
        Assert.Equal(hold ? new Cell(5, 8) : game.Head, game.TargetOf(guard));
    }
}
