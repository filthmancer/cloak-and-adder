namespace CloakAndAdder.Core.Hex;

/// <summary>
/// The hex grid's <see cref="Cell"/>, in offset coordinates: hexes are pointy-topped, in rows, with the odd rows
/// half a cell to the right.
/// </summary>
public readonly record struct HexCell(int Col, int Row)
{
    public const double RowHeight = 0.8660254037844386, Radius = 0.5773502691896258;

    /// <summary>The centre, in cell widths.</summary>
    public double X => Col + (Row & 1) * .5 + .5;
    public double Y => Row * RowHeight + Radius;

    public HexCell Step(HexDir d)
    {
        int odd = Row & 1;
        return d switch
        {
            HexDir.E => new(Col + 1, Row),
            HexDir.NE => new(Col + odd, Row - 1),
            HexDir.NW => new(Col - 1 + odd, Row - 1),
            HexDir.W => new(Col - 1, Row),
            HexDir.SW => new(Col - 1 + odd, Row + 1),
            _ => new(Col + odd, Row + 1),
        };
    }

    public int DistanceTo(HexCell o)
    {
        int q = Col - (Row - (Row & 1)) / 2, oq = o.Col - (o.Row - (o.Row & 1)) / 2;
        int dq = q - oq, dr = Row - o.Row;
        return (Math.Abs(dq) + Math.Abs(dr) + Math.Abs(dq + dr)) / 2;
    }

    /// <summary>The cell a point is in: the one with the nearest centre.</summary>
    public static HexCell Containing(double x, double y)
    {
        int row = (int)Math.Round((y - Radius) / RowHeight);
        HexCell best = default;
        double bestDistance = double.MaxValue;
        for (int r = row - 1; r <= row + 1; r++)
        {
            var c = new HexCell((int)Math.Round(x - .5 - (r & 1) * .5), r);
            double d = (c.X - x) * (c.X - x) + (c.Y - y) * (c.Y - y);
            if (d < bestDistance) (best, bestDistance) = (c, d);
        }
        return best;
    }
}
