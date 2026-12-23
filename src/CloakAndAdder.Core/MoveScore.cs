namespace CloakAndAdder.Core;

/// <summary>Points for clearing a level quickly: moves (coils included) against par.</summary>
public static class MoveScore
{
    /// <summary>How many moves one coil counts as.</summary>
    public const int CoilMoves = 3;

    /// <summary>
    /// The most moves, as a percentage of par, that earn +100, +75, +50 and +25.
    /// Anything slower earns nothing, and no count loses points. These are the numbers to tune.
    /// </summary>
    private static readonly int[] Bands = { 60, 70, 80, 90 };

    public static int Points(int moves, int par)
    {
        int band = Array.FindIndex(Bands, b => moves * 100 <= par * b);
        return 100 - 25 * (band < 0 ? Bands.Length : band);
    }

    /// <summary>Moves par allows for each room of the level. Tune this first.</summary>
    private const int MovesPerRoom = 50;
    /// <summary>Moves par allows on top of the rooms' share.</summary>
    private const int BaseMoves = 25;

    public static int Par(Level level) => BaseMoves + MovesPerRoom * level.Rooms.Count;

    /// <summary>Points for clearing a level with more rooms than is standard for it, or against it for fewer.</summary>
    public static int SizePoints(Level level, int levelNumber) => 20 * (level.Rooms.Count - LevelGenerator.StandardRooms(levelNumber));
}
