using CloakAndAdder.Core;
using Xunit;

public class ConveyorTests
{
    private static Level Open()
    {
        var level = new Level(RoomDef.Width, RoomDef.Height) { Spawn = new Cell(2, 5) };
        for (int x = 0; x < level.Width; x++)
            for (int y = 0; y < level.Height; y++)
                level[new Cell(x, y)] = x == 0 || y == 0 || x == level.Width - 1 || y == level.Height - 1 ? Tile.Wall : Tile.Floor;
        return level;
    }

    private static void Belt(Level level, Cell at, Dir dir, bool on = true) => level.Conveyors[at] = new ConveyorDef(at, dir, on);

    private static GuardSpawn Post(Cell at) => new(new[] { at }, new[] { 2 }, new[] { new Cell(0, 2) }, false);

    [Fact]
    public void TheHeadIsCarriedOnTheStepItMovesOnAndTheTailFollows()
    {
        var level = Open();
        Belt(level, new Cell(3, 5), Dir.S);
        var game = new Game(level, new GameConfig());
        game.Step(Dir.E);
        Assert.Equal(new[] { new Cell(3, 6), new Cell(3, 5), new Cell(2, 5) }, game.Snake);
        Assert.Equal(Dir.S, game.Heading);
        Assert.Equal(1, game.Moves);
    }

    [Fact]
    public void ARideRecordsWhereThingsWereBeforeTheBeltMovedThem()
    {
        var level = Open();
        Belt(level, new Cell(3, 5), Dir.S);
        var game = new Game(level, new GameConfig());
        game.Step(Dir.E);
        var ride = game.LastRide!;
        Assert.Equal(game.StepCount, ride.Step);
        Assert.Equal(new Cell(3, 5), ride.Segments[0]);
        Assert.Equal(Dir.E, ride.Heading);
        game.Step(Dir.S);
        Assert.NotEqual(game.StepCount, game.LastRide!.Step);
    }

    [Fact]
    public void ABeltDoesNotPushTheHeadBackIntoItsNeck()
    {
        var level = Open();
        Belt(level, new Cell(3, 5), Dir.W);
        var game = new Game(level, new GameConfig());
        game.Step(Dir.E);
        Assert.Equal(new Cell(3, 5), game.Head);
    }

    [Fact]
    public void CratesAndGuardsRideOneCellAStep()
    {
        var level = Open();
        for (int x = 4; x <= 8; x++) Belt(level, new Cell(x, 9), Dir.E);
        level.Crates.Add(new Cell(4, 9));
        level.Guards.Add(Post(new Cell(5, 9)));
        var game = new Game(level, new GameConfig());
        game.Step(Dir.E);
        // The guard goes first, so the crate behind it can too.
        Assert.Equal(new Cell(6, 9), game.Guards[0].Position);
        Assert.Contains(new Cell(5, 9), game.Crates);
    }

    [Fact]
    public void AGuardCarriedOffItsPostWalksBack()
    {
        var level = Open();
        Belt(level, new Cell(5, 9), Dir.E, on: false);
        Belt(level, new Cell(6, 9), Dir.E);
        level.Guards.Add(Post(new Cell(6, 9)));
        var game = new Game(level, new GameConfig());
        game.Step(Dir.E);
        Assert.Equal(new Cell(7, 9), game.Guards[0].Position);
        Assert.Equal(GuardMode.Return, game.Guards[0].Mode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AButtonSwapsABeltAndItCanRemainActivated(bool hold)
    {
        var level = Open();
        var belt = new Cell(7, 9);
        Belt(level, belt, Dir.E, on: false);
        level.Buttons[new Cell(3, 5)] = new[] { belt };
        if (hold) level.Holds.Add(belt);
        var game = new Game(level, new GameConfig(), length: 1);
        Assert.False(game.IsRunning(level.Conveyors[belt]));
        game.Step(Dir.E);
        Assert.True(game.IsRunning(level.Conveyors[belt]));
        game.Step(Dir.E);
        Assert.Equal(hold, game.IsRunning(level.Conveyors[belt]));
    }

    [Theory]
    [InlineData(GrateMode.On, true)]
    [InlineData(GrateMode.Off, false)]
    [InlineData(GrateMode.Cycle, true)]
    public void AGrateIsSwappedByItsButtonByMode(GrateMode mode, bool litBeforeAtSomePoint)
    {
        var level = Open();
        var grate = new GrateDef(new Cell(7, 9), 1, 0, mode);
        level.Grates.Add(grate);
        level.Buttons[new Cell(3, 5)] = new[] { grate.At };
        level.Buttons[new Cell(2, 5)] = Array.Empty<Cell>();
        var game = new Game(level, new GameConfig(), length: 1);
        bool before = game.IsLit(grate);
        Assert.Equal(litBeforeAtSomePoint, before);
        game.Step(Dir.E);
        Assert.Equal(mode == GrateMode.Off, game.IsLit(grate));
    }

    [Fact]
    public void ModesBeltsAndHoldAreReadFromRoomData()
    {
        var floor = new string('.', RoomDef.Width - 2);
        var tiles = Enumerable.Range(0, RoomDef.Height)
            .Select(y => y == 0 || y == RoomDef.Height - 1 ? new string('#', RoomDef.Width) : $"#{floor}#");
        var json = $$"""
            {"id": "t", "doors": "NS", "tiles": ["{{string.Join("\",\"", tiles)}}"],
             "grates": [{"at": [5, 8], "mode": "off", "hold": true}, {"at": [6, 8]}],
             "conveyors": [{"at": [2, 3], "dir": "E", "on": false}],
             "buttons": [{"at": [5, 12], "links": [[5, 8], [2, 3]]}]}
            """;
        var room = RoomDef.FromJson(System.Text.Json.JsonDocument.Parse(json).RootElement);
        Assert.Equal((GrateMode.Off, true), (room.Grates[0].Mode, room.Grates[0].Hold));
        Assert.Equal(GrateMode.Cycle, room.Grates[1].Mode);
        Assert.Equal((Dir.E, false), (room.Conveyors[0].Dir, room.Conveyors[0].On));
        Assert.Equal(2, room.Buttons[0].Links.Count);
        var mirrored = room.Variants().ElementAt(1);
        Assert.Equal((Dir.W, new Cell(8, 3)), (mirrored.Conveyors[0].Dir, mirrored.Conveyors[0].At));
    }
}
