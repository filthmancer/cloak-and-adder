using CloakAndAdder.Core;
using Xunit;

public class MoveScoreTests
{
    [Theory]
    [InlineData(20, 100)]
    [InlineData(24, 100)]
    [InlineData(25, 75)]
    [InlineData(40, 0)]
    [InlineData(44, 0)]
    [InlineData(45, -25)]
    [InlineData(56, -75)]
    [InlineData(57, -100)]
    [InlineData(999, -100)]
    public void FallsInStepsOfTwentyFive(int moves, int points) => Assert.Equal(points, MoveScore.Points(moves, 40));

    [Fact]
    public void ParGoesByTheRoomsAndWaitsCountAsMoves()
    {
        var level = new Level(RoomDef.Width, RoomDef.Height) { Spawn = new Cell(1, 1) };
        for (int x = 1; x < level.Width - 1; x++)
            for (int y = 1; y < level.Height - 1; y++)
                level[new Cell(x, y)] = Tile.Floor;
        for (int i = 0; i < 4; i++) level.Rooms.Add(new PlacedRoom(RoomPool.Fallback(), new Cell(0, 0)));
        Assert.Equal(300, MoveScore.Par(level));

        var game = new Game(level, length: 3);
        game.Step(Dir.S);
        game.Step(null, wait: true);
        Assert.Equal(2, game.Moves);
    }
}
