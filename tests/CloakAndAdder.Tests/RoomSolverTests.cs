using CloakAndAdder.Core;
using CloakAndAdder.PoolTool;
using Xunit;

public class RoomSolverTests
{
    /// <summary>An empty room with a north and a south door, cut in two by a wall with a gap at (5, 8).</summary>
    private static RoomDef Split(bool gate = false, bool button = false)
    {
        var tiles = Enumerable.Range(0, RoomDef.Height).Select(y => Enumerable.Range(0, RoomDef.Width).Select(x =>
            x == 0 || y == 0 || x == RoomDef.Width - 1 || y == RoomDef.Height - 1 || (y == 8 && !(gate && x == 5)) ? '#' : '.').ToArray())
            .Select(row => new string(row));
        var json = $$"""
            {"id": "split", "doors": "NS", "tiles": ["{{string.Join("\",\"", tiles)}}"],
             "gates": [{{(gate ? "{\"at\": [5, 8]}" : "")}}],
             "buttons": [{{(button ? "{\"at\": [5, 12], \"links\": [[5, 8]]}" : "")}}]}
            """;
        return RoomDef.FromJson(System.Text.Json.JsonDocument.Parse(json).RootElement);
    }

    [Fact]
    public void AWalledOffDoorIsRefused() => Assert.Contains("cannot be reached", RoomSolver.Problem(Split()));

    [Fact]
    public void AShutDoorNoButtonOpensCountsAsWall() => Assert.Contains("cannot be reached", RoomSolver.Problem(Split(gate: true)));

    // From the north the button is on the far side of its own door.
    [Fact]
    public void WhatLiesBehindAShutButtonDoorIsNotAskedFor() => Assert.Null(RoomSolver.Problem(Split(gate: true, button: true)));
}
