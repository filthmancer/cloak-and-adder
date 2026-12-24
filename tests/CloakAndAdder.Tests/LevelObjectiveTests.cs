using CloakAndAdder.Core;
using Xunit;

public class LevelObjectiveTests
{
    private static RoomPool Pool()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir!.FullName, "CloakAndAdder.sln"))) dir = dir.Parent;
        return RoomPool.Parse(File.ReadAllText(Path.Combine(dir.FullName, "src/CloakAndAdder.Web/wwwroot/rooms.json")));
    }

    [Fact]
    public void TheSmallestLevelsCanMeetEveryObjectiveTheyShow()
    {
        var pool = Pool();
        var shown = new HashSet<Objective>();
        for (int seed = 0; seed < 2000; seed++)
        {
            var level = LevelGenerator.GenerateSized(pool, seed, 4, intel: 4);
            shown.UnionWith(level.Objectives);
            // Locked doors count as open: each has its keycard before it.
            var reach = level.Reachable(level.Spawn, _ => false);
            Assert.Equal(level.Intel.Count > 0, level.Objectives.Contains(Objective.CollectAllIntel));
            Assert.Equal(level.Briefcase != null, level.Objectives.Contains(Objective.RetrieveBriefcase));
            Assert.Equal(level.Guards.Count > 0, level.Objectives.Contains(Objective.NoTrace));
            Assert.True(level.Intel.All(reach.Contains), $"intel, seed {seed}");
            if (level.Briefcase is { } at)
                Assert.True(reach.Contains(at) && !level.Intel.Contains(at) && !level.Keycards.ContainsKey(at), $"briefcase, seed {seed}");
        }
        Assert.Equal(3, shown.Count);
    }

    [Fact]
    public void EverySizeARunCanBeIsBuiltInFull()
    {
        var pool = Pool();
        for (int rooms = LevelGenerator.StandardRooms(1); rooms <= LevelGenerator.StandardRooms(4); rooms++)
            for (int seed = 0; seed < 20; seed++)
                Assert.Equal(rooms, LevelGenerator.GenerateSized(pool, seed, rooms).Rooms.Count);
    }
}
