using CloakAndAdder.Core;
using Xunit;

public class RestartRoomTests
{
    /// <summary>A walled room with intel, a crate and a blind guard that is facing away from the snake.</summary>
    private static Game NewGame(int length = 4)
    {
        var level = new Level(RoomDef.Width, RoomDef.Height) { Spawn = new Cell(5, 1) };
        for (int x = 0; x < level.Width; x++)
            for (int y = 0; y < level.Height; y++)
                level[new Cell(x, y)] = x == 0 || y == 0 || x == level.Width - 1 || y == level.Height - 1 ? Tile.Wall : Tile.Floor;
        level.Intel.Add(new Cell(5, 2));
        level.Crates.Add(new Cell(5, 3));
        level.Guards.Add(new GuardSpawn(new[] { new Cell(5, 6) }, new[] { 16 }, new[] { new Cell(0, 1) }, false));
        var config = new GameConfig { GuardAlertSight = 0, GuardSussSight = 0 };
        return new Game(level, config, length: length, powerups: length > 1 ? new Dictionary<int, PowerupKind> { [length - 1] = PowerupKind.LowProfile } : null);
    }

    [Fact]
    public void RestartPutsTheRoomBackForATailSegment()
    {
        var game = NewGame();
        // Takes the intel, pushes the crate, then goes round and eats the guard from the side.
        foreach (var d in new[] { Dir.S, Dir.S, Dir.E, Dir.S, Dir.S, Dir.S, Dir.W }) game.Step(d);
        Assert.Empty(game.Guards);

        for (int length = 3; length >= 1; length--)
        {
            Assert.True(game.RestartRoom());
            Assert.Equal((length, new Cell(5, 1), 0, 0), (game.Length, game.Head, game.IntelCollected, game.GuardsEaten));
            Assert.Equal(new Cell(5, 6), Assert.Single(game.Guards).Position);
            Assert.Equal(new Cell(5, 3), Assert.Single(game.Crates));
            Assert.Single(game.Intel);
            Assert.Empty(game.Splatters);
            Assert.Empty(game.Powerups);
        }
        Assert.False(game.RestartRoom());
    }

    [Fact]
    public void TailLostInTheRoomStaysLost()
    {
        var game = NewGame();
        game.SetTailSegments(2);
        Assert.True(game.RestartRoom());
        Assert.Equal(2, game.Length);
    }

    [Fact]
    public void TheSecondRoomRestartsFromItsDoorway()
    {
        var level = new Level(2 * Level.RoomStrideX + 1, RoomDef.Height) { Spawn = new Cell(Level.RoomStrideX - 2, 3) };
        for (int x = 1; x < level.Width - 1; x++) level[new Cell(x, 3)] = Tile.Floor;
        var game = new Game(level, new GameConfig(), length: 4);
        for (int i = 0; i < 4; i++) game.Step(Dir.E);
        Assert.True(game.RestartRoom());
        Assert.Equal((new Cell(Level.RoomStrideX + 1, 3), 3), (game.Head, game.Length));
    }
}
