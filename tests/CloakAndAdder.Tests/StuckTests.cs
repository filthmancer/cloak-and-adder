using CloakAndAdder.Core;
using Xunit;

public class StuckTests
{
    private static Level Room(Cell spawn, Func<Cell, bool> floor)
    {
        var level = new Level(RoomDef.Width, RoomDef.Height) { Spawn = spawn };
        for (int x = 0; x < level.Width; x++)
            for (int y = 0; y < level.Height; y++)
                level[new Cell(x, y)] = floor(new Cell(x, y)) ? Tile.Floor : Tile.Wall;
        return level;
    }

    [Fact]
    public void WaitingOnALitGrateBurns()
    {
        var level = Room(new Cell(5, 1), c => c.X is > 0 and < 10 && c.Y is > 0 and < 10);
        level.Grates.Add(new GrateDef(new Cell(5, 3), 0, 0));
        var game = new Game(level, length: 4);
        game.Step(Dir.S);
        game.Step(Dir.S);
        int burns = game.TimesBurned;
        for (int i = 0; i < 3 && game.Status == GameStatus.Playing; i++) game.Step(null, coil: true);
        Assert.True(game.TimesBurned > burns);
    }

    /// <summary>A dead end with a blind guard in the way that turns round: the folded snake passes turns until it can bite.</summary>
    [Fact]
    public void AStuckSnakePassesTurnsUntilTheWorldLetsItOut()
    {
        var level = Room(new Cell(5, 3), c => c.X == 5 && c.Y is >= 3 and < 9);
        var at = new Cell(5, 4);
        level.Guards.Add(new GuardSpawn(new[] { at, at }, new[] { 3, 3 }, new[] { new Cell(0, -1), new Cell(0, 1) }, false));
        var game = new Game(level, new GameConfig { GuardAlertSight = 0, GuardSussSight = 0 }, length: 3,
            powerups: new Dictionary<int, PowerupKind> { [2] = PowerupKind.Gorge });
        game.Step(Dir.S);
        Assert.Equal((GameStatus.Playing, true, true), (game.Status, game.IsStuck, game.CanCoil));
        for (int i = 0; i < 10 && game.IsStuck; i++) game.Step(null, coil: true);
        Assert.Equal((false, true), (game.IsStuck, game.CanMove(Dir.S)));
    }
}
