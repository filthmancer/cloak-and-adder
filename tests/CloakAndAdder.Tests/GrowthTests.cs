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

    /// <summary>Two tail segments, a chasing guard: a segment lost to the first bite is not won back by the kill.</summary>
    [Theory]
    [InlineData(0, 2, 1)]
    // With the whole tail already full, the kill still wins it back, once: both stored meals are spent.
    [InlineData(2, 3, 0)]
    public void KillingTheGuardThatBitYouNoLongerWinsTheSegmentBack(int food, int length, int left)
    {
        var level = Open();
        level.Guards.Add(new GuardSpawn(new[] { new Cell(5, 4) }, new[] { 16 }, new[] { new Cell(0, -1) }, false));
        var game = new Game(level, new GameConfig { GuardAlertSight = 3, GuardSussSight = 3 }, length: 3, food: food,
            powerups: new Dictionary<int, PowerupKind> { [1] = PowerupKind.Gorge });
        for (int i = 0; i < 20 && game.Guards.Count > 0; i++) game.Step(Dir.S);
        // The meal fills the tail once the snake has slid on over it.
        game.Step(Dir.E);
        game.Step(Dir.E);
        Assert.Equal((0, length, left, false), (game.Guards.Count, game.Length, game.Food, game.Growing));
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
