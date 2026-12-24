namespace CloakAndAdder.Core.Hex;

/// <summary>The hex grid's <see cref="Dir"/>: east, then anticlockwise in sixths of a turn.</summary>
public enum HexDir { E, NE, NW, W, SW, SE }

public static class HexDirExtensions
{
    public static readonly HexDir[] All = { HexDir.E, HexDir.NE, HexDir.NW, HexDir.W, HexDir.SW, HexDir.SE };

    /// <summary>The angle on screen (y points down), in degrees clockwise from east.</summary>
    public static int Angle(this HexDir d) => -60 * (int)d;

    /// <summary>How many sixths of a turn apart two directions are, 0 to 3.</summary>
    public static int SixthsTo(this HexDir a, HexDir b)
    {
        int turn = Math.Abs((int)a - (int)b);
        return Math.Min(turn, 6 - turn);
    }

    /// <summary>The direction nearest to an offset on screen (y points down).</summary>
    public static HexDir Nearest(double dx, double dy) => (HexDir)(((int)Math.Round(Math.Atan2(-dy, dx) * 3 / Math.PI) + 6) % 6);
}
