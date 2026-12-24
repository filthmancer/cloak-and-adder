namespace CloakAndAdder.Core.Hex;

/// <summary>What a guard sees on the hex grid: a sixth of a turn ahead of it, not through walls or cover.</summary>
public static class HexSight
{
    public static IEnumerable<HexCell> Cells(HexRoom room, HexCell from, HexDir facing, int sight)
    {
        double look = Math.PI / 2 + (int)facing * Math.PI / 3;
        foreach (var c in room.Cells)
        {
            int distance = from.DistanceTo(c);
            if (distance == 0 || distance > sight || !room.IsOpen(c)) continue;
            double angle = Math.Atan2(from.Y - c.Y, c.X - from.X) - look;
            if (Math.Cos(angle) >= Math.Cos(Math.PI / 6) - 1e-9 && Clear(room, from, c)) yield return c;
        }
    }

    /// <summary>Whether the line between the two centres crosses only open cells; along an edge, both sides must be.</summary>
    private static bool Clear(HexRoom room, HexCell a, HexCell b)
    {
        int samples = a.DistanceTo(b) * 8;
        double dx = b.X - a.X, dy = b.Y - a.Y, length = Math.Sqrt(dx * dx + dy * dy);
        double nx = -dy / length * .02, ny = dx / length * .02;
        for (int i = 1; i < samples; i++)
        {
            double x = a.X + dx * i / samples, y = a.Y + dy * i / samples;
            if (!room.IsOpen(HexCell.Containing(x + nx, y + ny)) || !room.IsOpen(HexCell.Containing(x - nx, y - ny))) return false;
        }
        return true;
    }
}
