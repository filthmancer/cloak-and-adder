using CloakAndAdder.Core;
using Xunit;

public class MoveScoreTests
{
    [Theory]
    [InlineData(20, 100)]
    [InlineData(24, 100)]
    [InlineData(25, 50)]
    [InlineData(36, 50)]
    [InlineData(37, 0)]
    [InlineData(999, 0)]
    public void GoldSilverAndBronze(int moves, int points) => Assert.Equal(points, MoveScore.Points(MoveScore.MedalFor(moves, MoveScore.GoldLimit(40, null), MoveScore.SilverLimit(40, null))));

    [Fact]
    public void ParGoesByTheRoomsAndACoilCountsAsThreeMoves()
    {
        var level = new Level(RoomDef.Width, RoomDef.Height) { Spawn = new Cell(1, 1) };
        for (int x = 1; x < level.Width - 1; x++)
            for (int y = 1; y < level.Height - 1; y++)
                level[new Cell(x, y)] = Tile.Floor;
        for (int i = 0; i < 4; i++) level.Rooms.Add(new PlacedRoom(RoomPool.Fallback(), new Cell(0, 0)));
        Assert.Equal(225, MoveScore.Par(level));

        var game = new Game(level, length: 3);
        game.Step(Dir.S);
        game.Step(null, coil: true);
        Assert.Equal(1 + MoveScore.CoilMoves, game.Moves);
    }
}
