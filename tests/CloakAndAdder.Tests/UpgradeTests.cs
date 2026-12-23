using CloakAndAdder.Core;
using Xunit;

public class UpgradeTests
{
    private static Level OpenRoom()
    {
        var level = new Level(RoomDef.Width, RoomDef.Height) { Spawn = new Cell(5, 8) };
        for (int x = 0; x < level.Width; x++)
            for (int y = 0; y < level.Height; y++)
                level[new Cell(x, y)] = x > 0 && y > 0 && x < level.Width - 1 && y < level.Height - 1 ? Tile.Floor : Tile.Wall;
        return level;
    }

    private static Dictionary<int, PowerupKind> On(PowerupKind kind, int slot = 1) => new() { [slot] = kind };
    private static Dictionary<PowerupKind, int> At(PowerupKind kind, int level) => new() { [kind] = level };

    [Fact]
    public void OnlyBodyArmourStacksAndALostSegmentTakesItsUpgrades()
    {
        var game = new Game(OpenRoom(), length: 5,
            powerups: new Dictionary<int, PowerupKind> { [1] = PowerupKind.BodyArmour, [2] = PowerupKind.BodyArmour, [3] = PowerupKind.Gorge, [4] = PowerupKind.Gorge },
            upgrades: At(PowerupKind.Gorge, 1));
        Assert.Equal((2, 1, 1), (game.CountOf(PowerupKind.BodyArmour), game.CountOf(PowerupKind.Gorge), game.LevelOf(PowerupKind.Gorge)));
        game.SetTailSegments(2);
        Assert.Equal((0, 0), (game.CountOf(PowerupKind.Gorge), game.LevelOf(PowerupKind.Gorge)));
        Assert.Equal(200, Powerups.Get(PowerupKind.Ouroboros).SellPrice(1));
    }

    [Fact]
    public void UpgradesAddUses()
    {
        var game = new Game(OpenRoom(), length: 4, powerups: On(PowerupKind.Rattle), upgrades: At(PowerupKind.Rattle, 1));
        Assert.True(game.UseRattle());
        Assert.True(game.UseRattle());
        Assert.False(game.UseRattle());
    }

    [Fact]
    public void ColdBloodHidesACoiledSnakeAndAMoveMoreUpgraded()
    {
        var game = new Game(OpenRoom(), length: 4, powerups: On(PowerupKind.ColdBlood, 3), upgrades: At(PowerupKind.ColdBlood, 1));
        game.Step(Dir.E);
        game.Step(Dir.E);
        game.Step(Dir.E);
        Assert.False(game.Hidden);
        game.Step(null, coil: true);
        Assert.True(game.Hidden);
        game.Step(Dir.N);
        Assert.True(game.Hidden);
        game.Step(Dir.N);
        Assert.False(game.Hidden);
    }

    [Fact]
    public void CoilingColdBloodInEndsItsStealthForTheNextMoveToo()
    {
        var game = new Game(OpenRoom(), length: 3, powerups: On(PowerupKind.ColdBlood, 2), upgrades: At(PowerupKind.ColdBlood, 1));
        game.Step(Dir.E);
        game.Step(Dir.E);
        // The first coil takes in the segment ahead of Cold Blood's, the second its own.
        game.Step(null, coil: true);
        Assert.True(game.Hidden);
        game.Step(null, coil: true);
        Assert.False(game.Hidden);
        game.Step(Dir.N);
        Assert.False(game.Hidden);
    }

    [Fact]
    public void AnUpgradedSledgehammerSmashesOnePlainWallInsideTheRoom()
    {
        var level = OpenRoom();
        level[new Cell(5, 7)] = level[new Cell(5, 6)] = Tile.Wall;
        var game = new Game(level, length: 3, powerups: On(PowerupKind.Sledgehammer), upgrades: At(PowerupKind.Sledgehammer, 1));
        game.Step(Dir.N);
        Assert.Contains(new Cell(5, 7), game.Broken);
        Assert.False(game.CanMove(Dir.N));

        level = OpenRoom();
        level.Spawn = new Cell(5, 1);
        game = new Game(level, length: 3, powerups: On(PowerupKind.Sledgehammer), upgrades: At(PowerupKind.Sledgehammer, 2));
        Assert.False(game.CanMove(Dir.N));
    }
}
