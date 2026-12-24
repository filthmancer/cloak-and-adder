using CloakAndAdder.Core.Hex;

namespace CloakAndAdder.Web.Hex;

internal static class HexShape
{
    /// <summary>A hex's corners for an SVG polygon, a little inside the cell so the grid shows.</summary>
    public static string Outline(HexCell c, double scale = 1)
    {
        double r = HexCell.Radius * scale * .96;
        return string.Join(" ", Enumerable.Range(0, 6).Select(i =>
        {
            double a = Math.PI / 6 + i * Math.PI / 3;
            return FormattableString.Invariant($"{c.X + r * Math.Cos(a):0.###},{c.Y + r * Math.Sin(a):0.###}");
        }));
    }
}
