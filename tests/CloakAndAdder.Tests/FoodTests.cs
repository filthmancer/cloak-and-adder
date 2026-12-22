using CloakAndAdder.Core;
using Xunit;

public class FoodTests
{
    [Fact]
    public void RationsAreAMeal()
    {
        var level = Open();
        level.Rations.Add(new Cell(5, 2));
        var game = new Game(level, length: 3);
        for (int i = 0; i < 4; i++) game.Step(Dir.S);
        Assert.Equal((0, 1), (game.Rations.Count, game.Food));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void PickpocketLiftsOneMealFromAGuardItsSegmentPasses(int upgrade, bool stunned)
    {
        var level = Open();
        var post = new Cell(6, 4);
        level.Guards.Add(new GuardSpawn(new[] { post }, new[] { 16 }, new[] { new Cell(1, 0) }, false));
        var game = new Game(level, length: 3, powerups: new Dictionary<int, PowerupKind> { [1] = PowerupKind.Pickpocket },
            upgrades: new Dictionary<PowerupKind, int> { [PowerupKind.Pickpocket] = upgrade });
        // The head passes first: nothing until the segment behind it is beside the guard.
        for (int i = 0; i < 3; i++) game.Step(Dir.S);
        Assert.Equal(0, game.Food + game.Digests.Count);
        game.Step(Dir.S);
        Assert.Equal((1, stunned), (game.Food + game.Digests.Count, game.Guards[0].IsStunned));
        for (int i = 0; i < 4; i++) game.Step(Dir.S);
        Assert.Equal(1, game.Food + game.Digests.Count);
    }

    [Fact]
    public void ACleanLevelEarnsASegment()
    {
        var level = Open();
        level[new Cell(5, 3)] = Tile.Exit;
        var game = new Game(level, length: 3);
        game.Step(Dir.S);
        game.Step(Dir.S);
        Assert.Equal((true, 4), (game.GhostBonus, game.CarriedLength));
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
