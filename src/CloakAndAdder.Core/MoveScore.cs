namespace CloakAndAdder.Core;

public enum Medal { Bronze, Silver, Gold }

/// <summary>The medal for clearing a level quickly: moves (coils included) against par.</summary>
public static class MoveScore
{
    /// <summary>How many moves one coil counts as.</summary>
    public const int CoilMoves = 3;

    /// <summary>
    /// The most moves, as a percentage of par, that earn gold and silver before the level's route is looked at.
    /// Anything slower than silver is bronze. Tune these.
    /// </summary>
    private const int GoldPercent = 60, SilverPercent = 90;
    /// <summary>Gold also allows this percentage of the level's estimated route, if that is more. Tune this too.</summary>
    private const int RoutePercent = 120;

    /// <summary>
    /// The most moves that still earn gold: the larger of the share of par and the estimated route with its spare,
    /// so a level with long objectives keeps gold in reach. With no route, the share of par.
    /// </summary>
    public static int GoldLimit(int par, int? route) =>
        Math.Max(par * GoldPercent / 100, route is { } moves ? (moves * RoutePercent + 99) / 100 : 0);

    /// <summary>The most moves that still earn silver: as far above gold as the two shares of par are apart.</summary>
    public static int SilverLimit(int par, int? route) => GoldLimit(par, route) + par * SilverPercent / 100 - par * GoldPercent / 100;

    public static int GoldLimit(Level level) => GoldLimit(Par(level), level.RouteMoves);

    public static int SilverLimit(Level level) => SilverLimit(Par(level), level.RouteMoves);

    public static Medal MedalFor(int moves, int gold, int silver) =>
        moves <= gold ? Medal.Gold : moves <= silver ? Medal.Silver : Medal.Bronze;

    public static Medal MedalFor(int moves, Level level) => MedalFor(moves, GoldLimit(level), SilverLimit(level));

    public static int Points(Medal medal) => medal switch { Medal.Gold => 100, Medal.Silver => 50, _ => 0 };

    /// <summary>Moves par allows for each room of the level. Tune this first.</summary>
    private const int MovesPerRoom = 50;
    /// <summary>Moves par allows on top of the rooms' share.</summary>
    private const int BaseMoves = 25;

    public static int Par(Level level) => BaseMoves + MovesPerRoom * level.Rooms.Count;

    /// <summary>Points for clearing a level with more rooms than is standard for it, or against it for fewer.</summary>
    public static int SizePoints(Level level, int levelNumber) => 20 * (level.Rooms.Count - LevelGenerator.StandardRooms(levelNumber));
}
