using CloakAndAdder.Core;
using Xunit;

public class AttackTests
{
    /// <summary>One empty room, a guard or tank looking south, and the snake spawning straight below it, alerting it at once.</summary>
    private static Game NewGame(Cell spawn, bool tank = false)
    {
        var level = new Level(RoomDef.Width, RoomDef.Height) { Spawn = spawn };
        for (int x = 0; x < level.Width; x++)
            for (int y = 0; y < level.Height; y++)
                level[new Cell(x, y)] = x == 0 || y == 0 || x == level.Width - 1 || y == level.Height - 1 ? Tile.Wall : Tile.Floor;
        var at = new Cell(5, 2);
        level.Guards.Add(new GuardSpawn(new[] { at }, new[] { 16 }, new[] { new Cell(0, 1) }, tank));
        return new Game(level, new GameConfig { TurnBased = false, GuardAlertSight = 6 }, length: 5);
    }

    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 6)]
    public void TwoStepsInReachMarkTheHeadsCellAndTheNextStrikesIt(bool tank, int y)
    {
        var game = NewGame(new Cell(5, y), tank);
        var guard = game.Guards.Single();

        game.Step(null);
        Assert.Null(guard.AttackAt);
        game.Step(null);
        Assert.Equal(game.Head, guard.AttackAt);
        Assert.Equal(5, game.Length);
        game.Step(null);
        Assert.Null(guard.AttackAt);
        Assert.Equal(4, game.Length);
    }

    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 6)]
    public void MovingOffTheMarkedCellDodgesTheStrike(bool tank, int y)
    {
        var game = NewGame(new Cell(5, y), tank);
        var guard = game.Guards.Single();
        game.Step(null);
        game.Step(null);
        var marked = guard.AttackAt;

        game.Step(Dir.E);

        Assert.Equal(marked, guard.StruckAt);
        Assert.Equal(game.Turn, guard.StrikeTurn);
        Assert.Equal(5, game.Length);
    }

    [Fact]
    public void AGuardNotBesideTheHeadNeverMarks()
    {
        var game = NewGame(new Cell(5, 7));
        var guard = game.Guards.Single();
        // It is still on its way over.
        game.Step(null);
        Assert.Null(guard.AttackAt);
    }
}
