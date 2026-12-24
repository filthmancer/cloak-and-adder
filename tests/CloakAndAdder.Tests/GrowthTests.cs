using CloakAndAdder.Core;
using Xunit;

public class GrowthTests
{
    [Theory]
    [InlineData(2, 3)]
    [InlineData(3, 3)]
    [InlineData(3, 4)]
    public void GrowingTakesAMealForEveryTailSegmentAndOneForTheHead(int food, int length)
    {
        var game = new Game(Open(), length: length, food: food);
        Assert.Equal(food >= length ? (length + 1, 0) : (length, food), (game.Length, game.Food));
    }

    private static Level Open()
    {
        var level = new Level(RoomDef.Width, RoomDef.Height) { Spawn = new Cell(5, 1) };
        for (int x = 1; x < level.Width - 1; x++)
            for (int y = 1; y < level.Height - 1; y++)
                level[new Cell(x, y)] = Tile.Floor;
        return level;
    }
}
