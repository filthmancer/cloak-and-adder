namespace CloakAndAdder.Core;

public enum Medal { Bronze, Silver, Gold }

/// <summary>The medal for clearing a level quickly: moves (coils included) against par.</summary>
public static class MoveScore
{
    /// <summary>How many moves one coil counts as.</summary>
    public const int CoilMoves = 3;

    /// <summary>The most moves, as a percentage of par, that earn gold and silver. Anything slower is bronze. Tune these.</summary>
    private const int GoldPercent = 60, SilverPercent = 90;

    /// <summary>The most moves that still earn gold.</summary>
    public static int GoldLimit(int par) => par * GoldPercent / 100;

    /// <summary>The most moves that still earn silver.</summary>
    public static int SilverLimit(int par) => par * SilverPercent / 100;

    public static Medal MedalFor(int moves, int par) =>
        moves <= GoldLimit(par) ? Medal.Gold : moves <= SilverLimit(par) ? Medal.Silver : Medal.Bronze;

    public static int Points(Medal medal) => medal switch { Medal.Gold => 100, Medal.Silver => 50, _ => 0 };

    public static int Points(int moves, int par) => Points(MedalFor(moves, par));

    /// <summary>Moves par allows for each room of the level. Tune this first.</summary>
    private const int MovesPerRoom = 50;
    /// <summary>Moves par allows on top of the rooms' share.</summary>
    private const int BaseMoves = 25;

    public static int Par(Level level) => BaseMoves + MovesPerRoom * level.Rooms.Count;

    /// <summary>Points for clearing a level with more rooms than is standard for it, or against it for fewer.</summary>
    public static int SizePoints(Level level, int levelNumber) => 20 * (level.Rooms.Count - LevelGenerator.StandardRooms(levelNumber));
}
