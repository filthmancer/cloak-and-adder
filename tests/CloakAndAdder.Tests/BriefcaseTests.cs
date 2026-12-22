using CloakAndAdder.Core;
using Xunit;

public class BriefcaseTests
{
    /// <summary>An open room with the briefcase just below the spawn.</summary>
    private static Game NewGame(int length = 4, params int[] taken)
    {
        var level = new Level(RoomDef.Width, RoomDef.Height) { Spawn = new Cell(5, 1), Objectives = new() { Objective.RetrieveBriefcase }, Briefcase = new Cell(5, 2) };
        for (int x = 0; x < level.Width; x++)
            for (int y = 0; y < level.Height; y++)
                level[new Cell(x, y)] = x == 0 || y == 0 || x == level.Width - 1 || y == level.Height - 1 ? Tile.Wall : Tile.Floor;
        return new Game(level, new GameConfig(), length: length, powerups: taken.ToDictionary(s => s, s => s == 1 ? PowerupKind.LowProfile : PowerupKind.ColdBlood));
    }

    private static void Walk(Game game, params Dir[] moves)
    {
        foreach (var d in moves) game.Step(d);
    }

    [Fact]
    public void TheHeadPutsItOnTheFirstEmptySegment()
    {
        var game = NewGame(4, 1);
        Walk(game, Dir.S);
        Assert.Equal((2, (Cell?)null, true), (game.BriefcaseSlot, game.Briefcase, game.IsDone(Objective.RetrieveBriefcase)));
    }

    [Fact]
    public void WithNoEmptySegmentItStaysWhereItIs()
    {
        var game = NewGame(2, 1);
        Walk(game, Dir.S);
        Assert.Equal(((int?)null, new Cell(5, 2), game.StepCount), (game.BriefcaseSlot, game.Briefcase!.Value, game.BriefcaseRefusedStep));
    }

    [Fact]
    public void DroppedItLiesThereUntilTheHeadWalksOverItAgain()
    {
        var game = NewGame();
        Walk(game, Dir.S, Dir.S);
        Assert.True(game.DropBriefcase());
        Assert.Equal((new Cell(5, 2), false), (game.Briefcase!.Value, game.IsDone(Objective.RetrieveBriefcase)));
        // Round in a loop and back onto it.
        Walk(game, Dir.S, Dir.E, Dir.N, Dir.N, Dir.W);
        Assert.Equal(1, game.BriefcaseSlot);
    }

    [Fact]
    public void LosingItsSegmentDestroysIt()
    {
        var game = NewGame(4, 1, 2);
        Walk(game, Dir.S);
        Assert.Equal(3, game.BriefcaseSlot);
        game.SetTailSegments(2);
        Assert.Equal((true, (int?)null, (Cell?)null, false), (game.BriefcaseLost, game.BriefcaseSlot, game.Briefcase, game.IsDone(Objective.RetrieveBriefcase)));
    }
}
