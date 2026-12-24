using CloakAndAdder.Core;
using Xunit;

public class GuardHomeTests
{
    // Two rooms side by side, sharing the wall at x = 10 with a doorway at (10, 7).
    private static Level Rooms(Cell spawn, params Cell[] route)
    {
        var level = new Level(Level.RoomStrideX * 2 + 1, RoomDef.Height) { Spawn = spawn };
        for (int x = 0; x < level.Width; x++)
            for (int y = 0; y < level.Height; y++)
                level[new Cell(x, y)] = x % Level.RoomStrideX == 0 || y == 0 || y == level.Height - 1 ? Tile.Wall : Tile.Floor;
        level[new Cell(10, 7)] = Tile.Floor;
        level.Guards.Add(new GuardSpawn(route, route.Select(_ => 16).ToArray(), route.Select(_ => new Cell(0, 1)).ToArray(), false));
        return level;
    }

    private static void Walk(Game game, Dir dir, int x)
    {
        for (int t = 0; t < 20 && game.Head.X != x; t++) game.Step(dir);
        Assert.Equal(x, game.Head.X);
    }

    [Fact]
    public void AChaserIsHomeWatchingTheDoorWhenTheSnakeComesBack()
    {
        // The head three cells ahead of the guard: chased from the start.
        var game = new Game(Rooms(new Cell(8, 7), new Cell(8, 4)), new GameConfig { GuardAlertSight = 3, GuardSussSight = 3 }, length: 3);
        var guard = game.Guards.Single();
        Assert.Equal(GuardMode.Chase, guard.Mode);
        Walk(game, Dir.E, 11);

        Assert.Equal((new Cell(8, 4), GuardMode.Search), (guard.Position, guard.Mode));
        Assert.Equal((new Cell(10, 7) - guard.Position).EighthAngle, guard.FacingAngle);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AGuardShutAwayFromItsPostStaysOnItsSide(bool nodeOnItsSide)
    {
        // A chaser leaves its post at (2, 7) for the head, then a column of crates comes down behind it.
        var route = nodeOnItsSide
            ? new[] { 2, 3, 4, 5, 4, 3 }.Select(x => new Cell(x, 7)).ToArray()
            : new[] { new Cell(2, 7) };
        var level = Rooms(new Cell(8, 7), route);
        level.Guards[0] = level.Guards[0] with { Looks = route.Select(_ => new Cell(1, 0)).ToArray(), IsNode = route.Select(c => c.X is 2 or 5).ToArray() };
        var game = new Game(level, new GameConfig { GuardAlertSight = 10, TurnBased = false }, length: 1);
        var guard = game.Guards.Single();
        for (int t = 0; t < 2; t++) game.Step(null);   // the head waits, so the guard comes straight along the row
        Assert.InRange(guard.Position.X, 4, 7);
        game.Load(game.Save() with { Snake = new[] { new Cell(8, 7) }, Heading = Dir.E, Crates = Enumerable.Range(1, RoomDef.Height - 2).Select(y => new Cell(3, y)).ToArray() });
        Walk(game, Dir.E, 11);

        // With a node on its side it takes it; without one it stays where it was, short of the crates.
        if (nodeOnItsSide) Assert.Equal(new Cell(5, 7), guard.Position);
        else Assert.InRange(guard.Position.X, 4, 9);
    }

    [Fact]
    public void NobodyStandsBesideTheDoorTheSnakeComesBackThrough()
    {
        // The post is just inside the second room; the snake's first visit is from the first.
        var route = new[] { new Cell(11, 7), new Cell(12, 7), new Cell(13, 7), new Cell(12, 7) };
        var level = Rooms(new Cell(13, 3), route);
        level[new Cell(10, 3)] = Tile.Floor;
        var game = new Game(level, new GameConfig { GuardAlertSight = 0, GuardSussSight = 0, GuardSpeed = 100 }, length: 3);
        var guard = game.Guards.Single();
        // Out of the second room by another doorway, then round to the one beside the post.
        Walk(game, Dir.W, 9);
        for (int i = 0; i < 4; i++) game.Step(Dir.S);
        Assert.Equal(route[0], guard.Position);
        Walk(game, Dir.E, 10);

        Assert.Equal(route[2], guard.Position);
    }
}
