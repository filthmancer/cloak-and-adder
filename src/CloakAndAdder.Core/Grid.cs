namespace CloakAndAdder.Core;

public enum Dir { N, E, S, W }

public readonly record struct Cell(int X, int Y)
{
    public Cell Step(Dir d) => new(X + d.Dx(), Y + d.Dy());
    public static Cell operator +(Cell a, Cell b) => new(a.X + b.X, a.Y + b.Y);
}

public static class DirExtensions
{
    public static readonly Dir[] All = { Dir.N, Dir.E, Dir.S, Dir.W };

    public static int Dx(this Dir d) => d == Dir.E ? 1 : d == Dir.W ? -1 : 0;
    public static int Dy(this Dir d) => d == Dir.S ? 1 : d == Dir.N ? -1 : 0;
    public static Dir Opposite(this Dir d) => (Dir)(((int)d + 2) % 4);
    public static Dir Clockwise(this Dir d, int quarterTurns = 1) => (Dir)((((int)d + quarterTurns) % 4 + 4) % 4);
    public static char Letter(this Dir d) => "NESW"[(int)d];

    public static Dir? Parse(char c) => char.ToUpperInvariant(c) switch
    {
        'N' => Dir.N, 'E' => Dir.E, 'S' => Dir.S, 'W' => Dir.W, _ => null
    };

    /// <summary>Direction of travel from one cell to an orthogonally adjacent one.</summary>
    public static Dir Between(Cell from, Cell to) =>
        to.X > from.X ? Dir.E : to.X < from.X ? Dir.W : to.Y > from.Y ? Dir.S : Dir.N;
}
