using CloakAndAdder.Core;
using Xunit;

public class TimedButtonTests
{
    private static readonly Cell Button = new(3, 2), Gate = new(8, 8);

    private static Game NewGame(int timer)
    {
        var level = new Level(RoomDef.Width, RoomDef.Height) { Spawn = new Cell(2, 2) };
        for (int x = 0; x < level.Width; x++)
            for (int y = 0; y < level.Height; y++)
                level[new Cell(x, y)] = x == 0 || y == 0 || x == level.Width - 1 || y == level.Height - 1 ? Tile.Wall : Tile.Floor;
        level.Buttons[Button] = new[] { Gate };
        level.Gates[Gate] = false;
        if (timer > 0) level.ButtonTimers[Button] = timer;
        return new Game(level, new GameConfig(), length: 1);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(5)]
    public void AButtonStaysPressedForItsTimerAfterItIsLeft(int timer)
    {
        var game = NewGame(timer);
        game.Step(Dir.E);
        Assert.True(game.IsGateOpen(Gate));
        for (int i = 0; i < timer; i++)
        {
            game.Step(Dir.E);
            Assert.True(game.IsGateOpen(Gate));
        }
        game.Step(Dir.E);
        Assert.False(game.IsGateOpen(Gate));
        Assert.False(game.IsPressed(Button));
    }

    [Fact]
    public void ARunningTimerIsSavedAndLoaded()
    {
        var game = NewGame(2);
        game.Step(Dir.E);
        game.Step(Dir.E);
        var saved = game.Save();
        game.Step(Dir.E);
        game.Step(Dir.E);
        Assert.False(game.IsGateOpen(Gate));
        game.Load(saved);
        game.Step(Dir.E);
        Assert.True(game.IsGateOpen(Gate));
        game.Step(Dir.E);
        Assert.False(game.IsGateOpen(Gate));
    }

    [Fact]
    public void TheTimerIsReadFromRoomData()
    {
        var floor = new string('.', RoomDef.Width - 2);
        var tiles = Enumerable.Range(0, RoomDef.Height)
            .Select(y => y == 0 || y == RoomDef.Height - 1 ? new string('#', RoomDef.Width) : $"#{floor}#");
        var json = $$"""
            {"id": "t", "doors": "NS", "tiles": ["{{string.Join("\",\"", tiles)}}"], "gates": [{"at": [5, 8]}],
             "buttons": [{"at": [5, 12], "links": [[5, 8]], "timer": 99}]}
            """;
        var room = RoomDef.FromJson(System.Text.Json.JsonDocument.Parse(json).RootElement);
        Assert.Equal(ButtonDef.MaxTimer, Assert.Single(room.Buttons).Timer);
    }
}
