namespace CloakAndAdder.Core;

/// <summary>Points for clearing a level quickly, or against it for dawdling: moves (waits included) against par.</summary>
public static class MoveScore
{
    /// <summary>
    /// The most moves, as a percentage of par, that earn +100, +75 and so on down to -75, in steps of 25.
    /// Anything slower is -100. These are the numbers to tune.
    /// </summary>
    private static readonly int[] Bands = { 60, 70, 80, 90, 110, 120, 130, 140 };

    public static int Points(int moves, int par)
    {
        int band = Array.FindIndex(Bands, b => moves * 100 <= par * b);
        return 100 - 25 * (band < 0 ? Bands.Length : band);
    }

    /// <summary>Moves par allows for each room of the level. Tune this first.</summary>
    private const int MovesPerRoom = 75;

    public static int Par(Level level) => MovesPerRoom * level.Rooms.Count;

    /// <summary>Points for clearing a level with more rooms than is standard for it, or against it for fewer.</summary>
    public static int SizePoints(Level level, int levelNumber) => 20 * (level.Rooms.Count - LevelGenerator.StandardRooms(levelNumber));
}
