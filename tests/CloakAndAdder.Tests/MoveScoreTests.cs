using CloakAndAdder.Core;
using Xunit;

public class MoveScoreTests
{
    [Theory]
    [InlineData(40, 100)]
    [InlineData(44, 100)]
    [InlineData(45, 75)]
    [InlineData(72, 0)]
    [InlineData(104, -75)]
    [InlineData(105, -100)]
    [InlineData(999, -100)]
    public void FallsInStepsOfTwentyFive(int moves, int points) => Assert.Equal(points, MoveScore.Points(moves, 40));

    [Fact]
    public void ParGoesByTheObjectivesTargetsAndWaitsCountAsMoves()
    {
        var level = new Level(RoomDef.Width, RoomDef.Height) { Spawn = new Cell(1, 1), Objective = Objective.CollectAllCoins };
        for (int x = 1; x < level.Width - 1; x++)
            for (int y = 1; y < level.Height - 1; y++)
                level[new Cell(x, y)] = Tile.Floor;
        level[new Cell(5, 1)] = Tile.Exit;
        level.Coins.Add(new Cell(1, 4));
        Assert.Equal(3 + 7, MoveScore.Par(level));

        var game = new Game(level, length: 3);
        game.Step(Dir.S);
        game.Step(null, wait: true);
        Assert.Equal(2, game.Moves);
    }
}
