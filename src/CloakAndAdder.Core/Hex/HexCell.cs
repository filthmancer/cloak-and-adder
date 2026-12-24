namespace CloakAndAdder.Core.Hex;

/// <summary>
/// The hex grid's <see cref="Cell"/>, in offset coordinates: hexes are flat-topped, in upright columns, with the odd
/// columns half a cell down.
/// </summary>
public readonly record struct HexCell(int Col, int Row)
{
    public const double ColumnWidth = 0.8660254037844386, Radius = 0.5773502691896258;

    /// <summary>The centre, in cell heights.</summary>
    public double X => Col * ColumnWidth + Radius;
    public double Y => Row + (Col & 1) * .5 + .5;

    public HexCell Step(HexDir d)
    {
        int odd = Col & 1;
        return d switch
        {
            HexDir.N => new(Col, Row - 1),
            HexDir.NW => new(Col - 1, Row - 1 + odd),
            HexDir.SW => new(Col - 1, Row + odd),
            HexDir.S => new(Col, Row + 1),
            HexDir.SE => new(Col + 1, Row + odd),
            _ => new(Col + 1, Row - 1 + odd),
        };
    }

    public int DistanceTo(HexCell o)
    {
        int r = Row - (Col - (Col & 1)) / 2, or = o.Row - (o.Col - (o.Col & 1)) / 2;
        int dq = Col - o.Col, dr = r - or;
        return (Math.Abs(dq) + Math.Abs(dr) + Math.Abs(dq + dr)) / 2;
    }

    /// <summary>The cell a point is in: the one with the nearest centre.</summary>
    public static HexCell Containing(double x, double y)
    {
        int col = (int)Math.Round((x - Radius) / ColumnWidth);
        HexCell best = default;
        double bestDistance = double.MaxValue;
        for (int i = col - 1; i <= col + 1; i++)
        {
            var c = new HexCell(i, (int)Math.Round(y - .5 - (i & 1) * .5));
            double d = (c.X - x) * (c.X - x) + (c.Y - y) * (c.Y - y);
            if (d < bestDistance) (best, bestDistance) = (c, d);
        }
        return best;
    }
}
