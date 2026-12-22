namespace CloakAndAdder.Core;

/// <summary>Points for clearing a level quickly: moves (waits included) against par.</summary>
public static class MoveScore
{
    /// <summary>
    /// The most moves, as a percentage of par, that earn +100, +75, +50 and +25.
    /// Anything slower earns none of these, and no count loses points. Par or better adds <see cref="OnPar"/> on top. These are the numbers to tune.
    /// </summary>
    private static readonly int[] Bands = { 60, 70, 80, 90 };

    private const int OnPar = 50;

    public static int Points(int moves, int par)
    {
        int band = Array.FindIndex(Bands, b => moves * 100 <= par * b);
        return 100 - 25 * (band < 0 ? Bands.Length : band) + (moves <= par ? OnPar : 0);
    }

    /// <summary>Moves par allows for each room of the level. Tune this first.</summary>
    private const int MovesPerRoom = 40;

    public static int Par(Level level) => MovesPerRoom * level.Rooms.Count;

    /// <summary>Points for clearing a level with more rooms than is standard for it, or against it for fewer.</summary>
    public static int SizePoints(Level level, int levelNumber) => 20 * (level.Rooms.Count - LevelGenerator.StandardRooms(levelNumber));
}
