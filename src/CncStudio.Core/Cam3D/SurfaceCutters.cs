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
    private readonly double _cell;
    private readonly double _minX, _minY;
    private readonly int _cols, _rows;
    private readonly List<int>?[] _grid;

    public FlatCutter(TriangleMesh mesh, double radius)
    {
        if (radius <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(radius), "O raio precisa ser maior que zero.");
        }

        _mesh = mesh;
        _r = radius;
        _minX = mesh.Bounds.Min.X;
        _minY = mesh.Bounds.Min.Y;
        Point3 size = mesh.Size;
        _cell = Math.Max(Math.Max(radius, 0.5), Math.Max(size.X, size.Y) / 128);
        _cols = (int)(size.X / _cell) + 1;
        _rows = (int)(size.Y / _cell) + 1;
        _grid = new List<int>?[_cols * _rows];
        for (int i = 0; i < mesh.TriangleCount; i++)
        {
            (Point3 a, Point3 b, Point3 c) = mesh.Triangle(i);
            int c0 = Col(Math.Min(a.X, Math.Min(b.X, c.X))), c1 = Col(Math.Max(a.X, Math.Max(b.X, c.X)));
            int r0 = Row(Math.Min(a.Y, Math.Min(b.Y, c.Y))), r1 = Row(Math.Max(a.Y, Math.Max(b.Y, c.Y)));
            for (int row = r0; row <= r1; row++)
            {
                for (int col = c0; col <= c1; col++)
                {
                    (_grid[(row * _cols) + col] ??= []).Add(i);
                }
            }
        }
    }

    private int Col(double x) => Math.Clamp((int)Math.Floor((x - _minX) / _cell), 0, _cols - 1);

    private int Row(double y) => Math.Clamp((int)Math.Floor((y - _minY) / _cell), 0, _rows - 1);

    public double? TipHeight(double x, double y)
    {
        if (x + _r < _minX || x - _r > _minX + (_cols * _cell) || y + _r < _minY || y - _r > _minY + (_rows * _cell))
        {
            return null;
        }

        int c0 = Col(x - _r), c1 = Col(x + _r), r0 = Row(y - _r), r1 = Row(y + _r);
        double best = double.NegativeInfinity;
        var seen = new HashSet<int>();
        for (int row = r0; row <= r1; row++)
        {
            for (int col = c0; col <= c1; col++)
            {
                if (_grid[(row * _cols) + col] is not { } list)
                {
                    continue;
                }

                foreach (int t in list)
                {
                    if (seen.Add(t))
                    {
                        best = Math.Max(best, Height(t, x, y));
                    }
                }
            }
        }

        return double.IsNegativeInfinity(best) ? null : best;
    }

    /// <summary>Maior Z do triângulo dentro do disco de raio R em volta de (x, y); −∞ se ele não toca o disco.</summary>
    private double Height(int index, double x, double y)
    {
        (Point3 a, Point3 b, Point3 c) = _mesh.Triangle(index);
        double best = double.NegativeInfinity;
        double r2 = _r * _r;
        foreach (Point3 v in new[] { a, b, c })
        {
            double dx = v.X - x, dy = v.Y - y;
            if ((dx * dx) + (dy * dy) <= r2)
            {
                best = Math.Max(best, v.Z);
            }
        }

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
