namespace CloakAndAdder.Core;

public enum Medal { None, Bronze, Silver, Gold }

/// <summary>The medal for clearing a level quickly: moves (coils included) against par.</summary>
public static class MoveScore
{
    /// <summary>How many moves one coil counts as.</summary>
    public const int CoilMoves = 3;

    /// <summary>
    /// How much further silver's limit is than gold's, and bronze's than silver's, as a percentage. Gold's is par.
    /// Tune this.
    /// </summary>
    private const int StepPercent = 130;

    /// <summary>The most moves that still earn gold.</summary>
    public static int GoldLimit(int par) => par;

    /// <summary>The most moves that still earn silver, rounded down.</summary>
    public static int SilverLimit(int par) => GoldLimit(par) * StepPercent / 100;

    /// <summary>The most moves that still earn bronze, rounded down. Anything slower earns no medal.</summary>
    public static int BronzeLimit(int par) => SilverLimit(par) * StepPercent / 100;

    public static Medal MedalFor(int moves, int par) =>
        moves <= GoldLimit(par) ? Medal.Gold
        : moves <= SilverLimit(par) ? Medal.Silver
        : moves <= BronzeLimit(par) ? Medal.Bronze
        : Medal.None;

    public static int Points(Medal medal) => medal switch { Medal.Gold => 150, Medal.Silver => 100, Medal.Bronze => 50, _ => 0 };

    /// <summary>Moves par allows for each room of the level. Tune this first.</summary>
    private const int MovesPerRoom = 35;
    /// <summary>Moves par allows on top of the rooms' share.</summary>
    private const int BaseMoves = 35;

    public static int Par(Level level) => BaseMoves + MovesPerRoom * level.Rooms.Count;

    /// <summary>Points for clearing a level with more rooms than is standard for it, or against it for fewer.</summary>
    public static int SizePoints(Level level, int levelNumber) => 20 * (level.Rooms.Count - LevelGenerator.StandardRooms(levelNumber));
}
