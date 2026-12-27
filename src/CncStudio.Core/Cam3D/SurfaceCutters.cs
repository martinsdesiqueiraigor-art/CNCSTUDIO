using CncStudio.Core.Geometry;

namespace CncStudio.Core.Cam3D;

/// <summary>CAM-3D-01: forma da ponta da ferramenta no 3D.</summary>
public enum CutterShape { Flat, BullNose, Ball }

/// <summary>Altura mínima da ponta (o ponto mais baixo da ferramenta) que encosta na malha em (x, y); null = nada ao alcance.</summary>
public interface ITipCutter
{
    double? TipHeight(double x, double y);
}

/// <summary>
/// CAM-3D-01: o contato da ferramenta com a malha (drop-cutter) para fresa de topo, toroidal e esférica. Esférica: <see cref="DropCutter"/>.
/// Topo: exato (vértice dentro do disco, face no ponto mais alto do disco, aresta cortada pelo círculo). Toroidal: disco central de
/// raio R − rc mais um anel de esferas de raio rc amostrado em <see cref="RingSamples"/> pontos (a amostra fica um pouco abaixo do
/// toro entre dois pontos; o teste mede essa folga).
/// </summary>
public static class SurfaceCutters
{
    public const int RingSamples = 72;

    public static ITipCutter Create(TriangleMesh mesh, CutterShape shape, double radius, double cornerRadius = 0) => shape switch
    {
        CutterShape.Ball => new DropCutter(mesh, radius),
        CutterShape.Flat => new FlatCutter(mesh, radius),
        _ when cornerRadius <= 1e-9 => new FlatCutter(mesh, radius),
        _ when cornerRadius >= radius - 1e-9 => new DropCutter(mesh, radius),
        _ => new BullCutter(mesh, radius, cornerRadius),
    };

    private sealed class BullCutter(TriangleMesh mesh, double radius, double corner) : ITipCutter
    {
        private readonly FlatCutter _core = new(mesh, radius - corner);
        private readonly DropCutter _ring = new(mesh, corner);
        private readonly double _ringRadius = radius - corner;

        public double? TipHeight(double x, double y)
        {
            double? best = _core.TipHeight(x, y);
            for (int k = 0; k < RingSamples; k++)
            {
                double a = 2 * Math.PI * k / RingSamples;
                if (_ring.TipHeight(x + (_ringRadius * Math.Cos(a)), y + (_ringRadius * Math.Sin(a))) is { } z && (best is null || z > best))
                {
                    best = z;
                }
            }

            return best;
        }
    }
}

/// <summary>CAM-3D-01: fresa de topo (disco plano de raio R) caindo sobre a malha.</summary>
public sealed class FlatCutter : ITipCutter
{
    private readonly TriangleMesh _mesh;
    private readonly double _r;
    private readonly CutterGrid _grid;

    public FlatCutter(TriangleMesh mesh, double radius)
    {
        if (radius <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(radius), "O raio precisa ser maior que zero.");
        }

        _mesh = mesh;
        _r = radius;
        _grid = new CutterGrid(mesh, radius);
    }

    public double? TipHeight(double x, double y)
    {
        if (_grid.Misses(x, y))
        {
            return null;
        }

        double best = double.NegativeInfinity;
        CutterGrid.Search search = _grid.At(x, y, round: false);
        for (int t = search.Next(best); t >= 0; t = search.Next(best))
        {
            best = Math.Max(best, Height(t, x, y));
        }

        return double.IsNegativeInfinity(best) ? null : best;
    }

    /// <summary>Maior Z do triângulo dentro do disco de raio R em volta de (x, y); −∞ se ele não toca o disco.</summary>
    private double Height(int index, double x, double y)
    {
        (Point3 a, Point3 b, Point3 c) = _mesh.Triangle(index);
        double best = double.NegativeInfinity;
        best = Math.Max(best, Vertex(a, x, y));
        best = Math.Max(best, Vertex(b, x, y));
        best = Math.Max(best, Vertex(c, x, y));
        best = Math.Max(best, Edge(a, b, x, y));
        best = Math.Max(best, Edge(b, c, x, y));
        best = Math.Max(best, Edge(c, a, x, y));

        // face: o ponto mais alto do disco no plano fica na borda, do lado em que o plano sobe (ou no centro, se o plano é horizontal)
        Point3 n = Cross(b - a, c - a);
        if (Math.Abs(n.Z) > 1e-12)
        {
            double gx = -n.X / n.Z, gy = -n.Y / n.Z; // z = z0 + gx·(px − a.X) + gy·(py − a.Y)
            double g = Math.Sqrt((gx * gx) + (gy * gy));
            double px = x, py = y;
            if (g > 1e-12)
            {
                px += _r * gx / g;
                py += _r * gy / g;
            }

            if (InsideXY(a, b, c, px, py))
            {
                best = Math.Max(best, a.Z + (gx * (px - a.X)) + (gy * (py - a.Y)));
            }
        }

        return best;
    }

    private double Vertex(Point3 v, double x, double y)
    {
        double dx = v.X - x, dy = v.Y - y;
        return (dx * dx) + (dy * dy) <= _r * _r ? v.Z : double.NegativeInfinity;
    }

    // aresta: o trecho dentro do disco (no plano XY); Z é linear ao longo dela, então o máximo fica numa ponta do trecho
    private double Edge(Point3 p0, Point3 p1, double x, double y)
    {
        double ex = p1.X - p0.X, ey = p1.Y - p0.Y;
        double qa = (ex * ex) + (ey * ey);
        if (qa < 1e-18)
        {
            return double.NegativeInfinity;
        }

        double fx = p0.X - x, fy = p0.Y - y;
        double qb = 2 * ((fx * ex) + (fy * ey));
        double qc = (fx * fx) + (fy * fy) - (_r * _r);
        double disc = (qb * qb) - (4 * qa * qc);
        if (disc < 0)
        {
            return double.NegativeInfinity;
        }

        double sq = Math.Sqrt(disc);
        double t0 = Math.Max(0, (-qb - sq) / (2 * qa)), t1 = Math.Min(1, (-qb + sq) / (2 * qa));
        if (t0 > t1)
        {
            return double.NegativeInfinity;
        }

        double z0 = p0.Z + ((p1.Z - p0.Z) * t0), z1 = p0.Z + ((p1.Z - p0.Z) * t1);
        return Math.Max(z0, z1);
    }

    private static Point3 Cross(Point3 a, Point3 b) =>
        new((a.Y * b.Z) - (a.Z * b.Y), (a.Z * b.X) - (a.X * b.Z), (a.X * b.Y) - (a.Y * b.X));

    private static bool InsideXY(Point3 a, Point3 b, Point3 c, double x, double y)
    {
        double d1 = ((x - b.X) * (a.Y - b.Y)) - ((a.X - b.X) * (y - b.Y));
        double d2 = ((x - c.X) * (b.Y - c.Y)) - ((b.X - c.X) * (y - c.Y));
        double d3 = ((x - a.X) * (c.Y - a.Y)) - ((c.X - a.X) * (y - a.Y));
        bool neg = d1 < -1e-12 || d2 < -1e-12 || d3 < -1e-12;
        bool pos = d1 > 1e-12 || d2 > 1e-12 || d3 > 1e-12;
        return !(neg && pos);
    }
}
