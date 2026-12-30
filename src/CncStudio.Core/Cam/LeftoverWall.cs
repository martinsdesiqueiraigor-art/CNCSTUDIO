using CncStudio.Core.Geometry;

namespace CncStudio.Core.Cam;

/// <summary>
/// SOBRA-FIXACAO-01: até onde um contorno por fora deixou o material num lado da peça, com o sobremetal digitado. A grade da simulação não
/// enxerga um sobremetal menor que duas células; o programa sabe a medida. Coordenadas do trabalho de uma fixação.
/// </summary>
/// <param name="Side">Direção do lado, para fora da peça.</param>
/// <param name="At">Medida do lado nessa direção: a parede que ficou.</param>
/// <param name="Up">De onde a ferramenta veio.</param>
/// <param name="From">O corte vale desta altura para cima (na direção <paramref name="Up"/>).</param>
internal sealed record LeftoverWall(Point3 Side, double At, Point3 Up, double From)
{
    private const double Slack = 0.01;

    /// <summary>Os lados que os contornos desta fixação cortaram, mais os que vieram com a sobra da anterior.</summary>
    public static IReadOnlyList<LeftoverWall> Of(CamJob job)
    {
        var walls = new List<LeftoverWall>(job.Carried?.Walls ?? []);
        if (job.PartStep?.Summary is not { } part)
        {
            return walls;
        }

        foreach (CamOperationSpec o in job.Operations.Where(o => o.Enabled && o.Kind == JobOpKind.Contour))
        {
            if (o.ContourParams is not { Side: ContourSide.Outside } p || o.ContourIndex < 0 || o.ContourIndex >= job.Contours.Count || !job.Contours[o.ContourIndex].IsClosed)
            {
                continue;
            }

            (double x0, double y0, double x1, double y1) = job.Contours[o.ContourIndex].BoundsXY();
            // o contorno tem de passar pelo lado inteiro: um pedaço dele não diz a medida do lado
            bool alongX = x0 <= part.MinX + Slack && x1 >= part.MaxX - Slack, alongY = y0 <= part.MinY + Slack && y1 >= part.MaxY - Slack;
            void Add(bool whole, Point3 side, double at, double finished)
            {
                if (whole && at >= finished - Slack)
                {
                    walls.Add(new LeftoverWall(side, Math.Max(at, finished), new Point3(0, 0, 1), o.Levels.BottomZ));
                }
            }

            Add(alongY, new Point3(-1, 0, 0), p.Allowance - x0, -part.MinX);
            Add(alongY, new Point3(1, 0, 0), x1 + p.Allowance, part.MaxX);
            Add(alongX, new Point3(0, -1, 0), p.Allowance - y0, -part.MinY);
            Add(alongX, new Point3(0, 1, 0), y1 + p.Allowance, part.MaxY);
        }

        return walls;
    }

    /// <summary>
    /// A medida do lado: a menor parede que, somada às que ficaram mais para dentro, foi cortada na altura toda do material entre
    /// <paramref name="low"/> e <paramref name="high"/>. Null = nenhuma perto da medida simulada <paramref name="seen"/>.
    /// </summary>
    public static double? Reach(IReadOnlyList<LeftoverWall> walls, Point3 side, double seen, double near, Point3 low, Point3 high)
    {
        LeftoverWall[] mine = [.. walls.Where(w => w.Side.DistanceTo(side) < 1e-6)];
        foreach (double at in mine.Select(w => w.At).Distinct().Order())
        {
            if (Math.Abs(at - seen) <= near && Covered(mine.Where(w => w.At <= at + 1e-9), low, high))
            {
                return at;
            }
        }

        return null;
    }

    /// <summary>A mesma parede depois de a peça virar: <paramref name="turn"/> gira a direção e o meio da peça vai de um ponto ao outro.</summary>
    public LeftoverWall Moved(Func<Point3, Point3> turn, Point3 from, Point3 to)
    {
        Point3 side = turn(Side), up = turn(Up);
        return new LeftoverWall(side, At - Dot(from, Side) + Dot(to, side), up, From - Dot(from, Up) + Dot(to, up));
    }

    // cada corte vale de uma altura para cima; dois opostos (peça virada) podem fechar a altura juntos
    private static bool Covered(IEnumerable<LeftoverWall> walls, Point3 low, Point3 high) => walls.GroupBy(w => Math.Abs(w.Up.X) > 0.5 ? 0 : Math.Abs(w.Up.Y) > 0.5 ? 1 : 2).Any(g =>
    {
        (double a, double b) = g.Key switch { 0 => (low.X, high.X), 1 => (low.Y, high.Y), _ => (low.Z, high.Z) };
        double Sign(LeftoverWall w) => w.Up.X + w.Up.Y + w.Up.Z;
        double up = g.Where(w => Sign(w) > 0).Select(w => w.From).DefaultIfEmpty(double.MaxValue).Min();
        double down = g.Where(w => Sign(w) < 0).Select(w => -w.From).DefaultIfEmpty(double.MinValue).Max();
        return up <= a + Slack || down >= b - Slack || up <= down + Slack;
    });

    private static double Dot(Point3 a, Point3 b) => (a.X * b.X) + (a.Y * b.Y) + (a.Z * b.Z);
}
