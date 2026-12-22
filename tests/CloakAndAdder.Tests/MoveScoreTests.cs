using CloakAndAdder.Core;
using Xunit;

public class MoveScoreTests
{
    [Theory]
    [InlineData(24, 150)]
    [InlineData(25, 125)]
    [InlineData(36, 75)]
    [InlineData(37, 50)]
    [InlineData(40, 50)]
    [InlineData(41, 0)]
    [InlineData(999, 0)]
    public void FallsInStepsOfTwentyFive(int moves, int points) => Assert.Equal(points, MoveScore.Points(moves, 40));

    [Fact]
    public void ParGoesByTheRoomsAndWaitsCountAsMoves()
    {
        var level = new Level(RoomDef.Width, RoomDef.Height) { Spawn = new Cell(1, 1) };
        for (int x = 1; x < level.Width - 1; x++)
            for (int y = 1; y < level.Height - 1; y++)
                level[new Cell(x, y)] = Tile.Floor;
        for (int i = 0; i < 4; i++) level.Rooms.Add(new PlacedRoom(RoomPool.Fallback(), new Cell(0, 0)));
        Assert.Equal(160, MoveScore.Par(level));

        var game = new Game(level, length: 3);
        game.Step(Dir.S);
        game.Step(null, wait: true);
        Assert.Equal(2, game.Moves);
    }
}
