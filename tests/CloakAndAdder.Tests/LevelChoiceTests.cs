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
    [InlineData(1, 3, 5)]
    [InlineData(2, 4, 6)]
    [InlineData(3, 4, 8)]
    [InlineData(4, 5, 9)]
    public void ThreeLevelsOfRandomSizesAroundTheStandard(int number, int fewest, int most)
    {
        var pool = Pool();
        var seen = new HashSet<int>();
        bool repeated = false;
        for (int seed = 0; seed < 60; seed++)
        {
            var choices = LevelGenerator.Choices(pool, new Random(seed), number, intel: 3 + number);
            Assert.Equal(3, choices.Count);
            var words = choices.Select(l => l.Name.Split(' ')).ToList();
            Assert.Equal(3, words.Select(w => w[0]).Distinct().Count());
            Assert.Equal(3, words.Select(w => w[1]).Distinct().Count());
            repeated |= choices.Select(l => l.Rooms.Count).Distinct().Count() < 3;
            seen.UnionWith(choices.Select(l => l.Rooms.Count));
            Assert.All(choices, l =>
            {
                Assert.InRange(l.Rooms.Count, fewest, most);
                Assert.Equal(20 * (l.Rooms.Count - 3 - number), MoveScore.SizePoints(l, number));
            });
        }
        Assert.True(repeated);
        Assert.Equal(Enumerable.Range(fewest, most - fewest + 1), seen.Order());
    }

    [Fact]
    public void TheSmallestLevelsCanMeetEveryObjectiveTheyOffer()
    {
        var pool = Pool();
        var offered = new HashSet<Objective>();
        for (int seed = 0; seed < 2000; seed++)
        {
            var level = LevelGenerator.GenerateSized(pool, seed, 3, intel: 4);
            Assert.Equal(2, level.Objectives.Distinct().Count());
            offered.UnionWith(level.Objectives);
            Assert.False(level.Objectives.Contains(Objective.EatAllGuards) && level.Objectives.Contains(Objective.NoAlerts), $"banned pair, seed {seed}");
            Assert.False(level.Objectives.Contains(Objective.EatAllGuards) && level.Objectives.Contains(Objective.NoTrace), $"banned pair, seed {seed}");
            // Locked doors count as open: each has its keycard before it.
            var reach = level.Reachable(level.Spawn, _ => false);
            if (level.Objectives.Contains(Objective.CollectAllIntel))
                Assert.True(level.Intel.Count > 0 && level.Intel.All(reach.Contains), $"intel, seed {seed}");
            if (level.Objectives.Contains(Objective.RetrieveBriefcase))
                Assert.True(level.Briefcase is { } at && reach.Contains(at) && !level.Intel.Contains(at) && !level.Keycards.ContainsKey(at), $"briefcase, seed {seed}");
            if (level.Objectives.Contains(Objective.NoAlerts) || level.Objectives.Contains(Objective.EatAllGuards) || level.Objectives.Contains(Objective.NoTrace))
                Assert.True(level.Guards.Count > 0, $"no guards, seed {seed}");
            if (level.Objectives.Contains(Objective.EatAllGuards))
                Assert.True(level.Guards.All(g => !g.IsTank && g.Route.Any(reach.Contains)), $"guards, seed {seed}");
        }
        Assert.Equal(5, offered.Count);
    }

    [Fact]
    public void EverySizeARunCanOfferIsBuiltInFull()
    {
        var pool = Pool();
        for (int rooms = 3; rooms <= 10; rooms++)
            for (int seed = 0; seed < 20; seed++)
                Assert.Equal(rooms, LevelGenerator.GenerateSized(pool, seed, rooms).Rooms.Count);
    }
}
