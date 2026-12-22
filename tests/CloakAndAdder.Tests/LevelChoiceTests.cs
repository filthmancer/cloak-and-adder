using CloakAndAdder.Core;
using Xunit;

public class LevelChoiceTests
{
    private static RoomPool Pool()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir!.FullName, "CloakAndAdder.sln"))) dir = dir.Parent;
        return RoomPool.Parse(File.ReadAllText(Path.Combine(dir.FullName, "src/CloakAndAdder.Web/wwwroot/rooms.json")));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void ThreeLevelsOfDifferentSizesAroundTheStandard(int number)
    {
        var pool = Pool();
        for (int seed = 0; seed < 20; seed++)
        {
            var choices = LevelGenerator.Choices(pool, new Random(seed), number, coins: 3 + number);
            Assert.Equal(3, choices.Select(l => l.Rooms.Count).Distinct().Count());
            Assert.All(choices, l =>
            {
                Assert.InRange(l.Rooms.Count, 4 * number - number - 1, 4 * number + number + 1);
                Assert.Equal(10 * (l.Rooms.Count - 4 * number), MoveScore.SizePoints(l, number));
            });
        }
    }

    [Fact]
    public void EverySizeARunCanOfferIsBuiltInFull()
    {
        var pool = Pool();
        for (int rooms = 2; rooms <= 21; rooms++)
            for (int seed = 0; seed < 20; seed++)
                Assert.Equal(rooms, LevelGenerator.GenerateSized(pool, seed, rooms).Rooms.Count);
    }
}
