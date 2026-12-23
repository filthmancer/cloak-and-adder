using CloakAndAdder.Core;
using Xunit;

public class CoilTests
{
    private static Game Walked()
    {
        var level = new Level(RoomDef.Width, RoomDef.Height) { Spawn = new Cell(5, 8) };
        for (int x = 1; x < level.Width - 1; x++)
            for (int y = 1; y < level.Height - 1; y++)
                level[new Cell(x, y)] = Tile.Floor;
        var game = new Game(level, length: 4, powerups: new Dictionary<int, PowerupKind> { [3] = PowerupKind.LowProfile });
        for (int i = 0; i < 3; i++) game.Step(Dir.E);
        return game;
    }

    [Fact]
    public void EachCoilPullsASegmentInUntilNoneAreOut()
    {
        var game = Walked();
        int turn = game.Turn;
        for (int left = 3; left >= 1; left--)
        {
            Assert.True(game.CanCoil);
            game.Step(null, coil: true);
            Assert.Equal(left, game.Snake.Count);
        }
        Assert.Equal((false, 4, turn + 3, 1), (game.CanCoil, game.Length, game.Turn, game.Powerups.Count));
        game.Step(null, coil: true);
        Assert.Equal(turn + 3, game.Turn);

        // No neck: it may turn back, and the tail comes out again.
        game.Step(Dir.W);
        Assert.Equal((2, 4), (game.Snake.Count, game.Length));
    }

    [Fact]
    public void ASegmentLostWhileCoiledIsGoneWithItsPowerup()
    {
        var game = Walked();
        game.Step(null, coil: true);
        game.SetTailSegments(2);
        Assert.Equal((3, 2, 0), (game.Length, game.Snake.Count, game.Powerups.Count));
        Assert.Single(game.Effects);
    }
}
