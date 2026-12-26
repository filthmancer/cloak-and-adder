using CloakAndAdder.Core;
using Xunit;

public class MoveScoreTests
{
    [Theory]
    [InlineData(20, 100)]
    [InlineData(225, 100)]
    [InlineData(226, 50)]
    [InlineData(292, 50)]
    [InlineData(293, 20)]
    [InlineData(379, 20)]
    [InlineData(380, 0)]
    public void GoldSilverBronzeAndNone(int moves, int points) => Assert.Equal(points, MoveScore.Points(MoveScore.MedalFor(moves, 225)));

    [Fact]
    public void ParGoesByTheRoomsAndACoilCountsAsThreeMoves()
    {
        var level = new Level(RoomDef.Width, RoomDef.Height) { Spawn = new Cell(1, 1) };
        for (int x = 1; x < level.Width - 1; x++)
            for (int y = 1; y < level.Height - 1; y++)
                level[new Cell(x, y)] = Tile.Floor;
        for (int i = 0; i < 4; i++) level.Rooms.Add(new PlacedRoom(RoomPool.Fallback(), new Cell(0, 0)));
        Assert.Equal(175, MoveScore.Par(level));

        var game = new Game(level, length: 3);
        game.Step(Dir.S);
        game.Step(null, coil: true);
        Assert.Equal(1 + new GameConfig().CoilMoves, game.Moves);
    }
}
