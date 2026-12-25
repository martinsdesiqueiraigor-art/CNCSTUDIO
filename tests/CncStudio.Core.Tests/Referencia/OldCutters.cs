using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;

namespace CncStudio.Core.Tests.Referencia;

/// <summary>
/// CAM-DESEMPENHO-01: a conta de antes, sem descartes, guardada só para o teste comparar bit a bit com a de hoje.
/// "Drop cutter" para fresa esférica: dado um ponto (X, Y), acha a menor altura da ponta da ferramenta
/// em que a esfera não penetra o modelo (testa as faces, as arestas e os vértices dos triângulos).
/// Considera só a esfera (a haste não é verificada). Triângulos ficam numa grade para ser rápido.
/// </summary>
internal sealed class OldDropCutter : ITipCutter
{
    private readonly TriangleMesh _mesh;
    private readonly double _r;
    private readonly double _cell;
    private readonly double _minX, _minY;
    private readonly int _cols, _rows;
    private readonly List<int>?[] _grid;

    public OldDropCutter(TriangleMesh mesh, double ballRadius)
    {
        if (ballRadius <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(ballRadius), "O raio precisa ser maior que zero.");
        }

        _mesh = mesh;
        _r = ballRadius;
        _minX = mesh.Bounds.Min.X;
        _minY = mesh.Bounds.Min.Y;
        Point3 size = mesh.Size;
        _cell = Math.Max(Math.Max(ballRadius, 0.5), Math.Max(size.X, size.Y) / 128);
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

    /// <summary>Altura mínima da ponta (Z) em (x, y), ou null se nenhum triângulo fica ao alcance da esfera.</summary>
    public double? TipHeight(double x, double y)
    {
        int c0 = Col(x - _r), c1 = Col(x + _r), r0 = Row(y - _r), r1 = Row(y + _r);
        if (x + _r < _minX || x - _r > _minX + (_cols * _cell) || y + _r < _minY || y - _r > _minY + (_rows * _cell))
        {
            return null;
        }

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
                        best = Math.Max(best, CenterHeight(t, x, y));
                    }
                }
            }
        }

        return double.IsNegativeInfinity(best) ? null : best - _r;
    }

    /// <summary>
    /// CAM-FACE3D-01: como a esfera encosta na peça em (x, y): a altura da ponta, se o contato é numa das faces escolhidas (um marcador por
    /// triângulo) e o Z do ponto de contato. Na aresta entre a face escolhida e a vizinha, só conta enquanto a esfera ainda está de lado
    /// inteiro na face: rolar por cima da borda já é fora dela. Null se nenhum triângulo escolhido fica por perto.
    /// </summary>
    public (double Tip, bool OnFaces, double ContactZ)? Contact(double x, double y, IReadOnlyList<bool> faces)
    {
        if (!Near(faces, x, y) || TipHeight(x, y) is not { } tip)
        {
            return null;
        }

        var center = new Point3(x, y, tip + _r);
        bool onFace = false, outside = false;
        int touching = 0;
        double contact = double.PositiveInfinity;
        var seen = new HashSet<int>();
        for (int row = Row(y - _r); row <= Row(y + _r); row++)
        {
            for (int col = Col(x - _r); col <= Col(x + _r); col++)
            {
                foreach (int t in _grid[(row * _cols) + col] ?? [])
                {
                    if (!seen.Add(t))
                    {
                        continue;
                    }

                    (Point3 a, Point3 b, Point3 c) = _mesh.Triangle(t);
                    Point3 n = Cross(b - a, c - a);
                    double size = Math.Sqrt(n.Dot(n));
                    if (size < 1e-12)
                    {
                        continue;
                    }

                    Point3 arm = center - Closest(a, b, c, center);
                    if (Math.Sqrt(arm.Dot(arm)) > _r + ContactTolerance)
                    {
                        continue;
                    }

                    if (!faces[t])
                    {
                        outside = true;
                        continue;
                    }

                    touching++;
                    contact = Math.Min(contact, center.Z - arm.Z);
                    onFace |= Math.Abs(arm.Dot(n)) / size >= _r - FaceTolerance;
                }
            }
        }

        // entre dois triângulos escolhidos (a superfície curva é facetada) a esfera pode apoiar na aresta deles
        return (tip, onFace || (touching > 1 && !outside), contact);
    }

    /// <summary>Células da grade com alguma face escolhida: longe delas nem vale fazer a conta.</summary>
    private (IReadOnlyList<bool>? Faces, bool[] Cells) _chosen = (null, []);

    private bool Near(IReadOnlyList<bool> faces, double x, double y)
    {
        if (!ReferenceEquals(_chosen.Faces, faces))
        {
            _chosen = (faces, [.. _grid.Select(list => list is not null && list.Exists(t => faces[t]))]);
        }

        for (int row = Row(y - _r); row <= Row(y + _r); row++)
        {
            for (int col = Col(x - _r); col <= Col(x + _r); col++)
            {
                if (_chosen.Cells[(row * _cols) + col])
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Folga para dizer que a esfera toca o triângulo (mm).</summary>
    private const double ContactTolerance = 1e-6;

    /// <summary>Folga para dizer que ela está de lado inteiro na face, e não rolando na borda (mm).</summary>
    private const double FaceTolerance = 1e-3;

    /// <summary>Ponto do triângulo mais perto de p.</summary>
    private static Point3 Closest(Point3 a, Point3 b, Point3 c, Point3 p)
    {
        Point3 ab = b - a, ac = c - a, ap = p - a;
        double d1 = ab.Dot(ap), d2 = ac.Dot(ap);
        if (d1 <= 0 && d2 <= 0)
        {
            return a;
        }

        Point3 bp = p - b;
        double d3 = ab.Dot(bp), d4 = ac.Dot(bp);
        if (d3 >= 0 && d4 <= d3)
        {
            return b;
        }

        double vc = (d1 * d4) - (d3 * d2);
        if (vc <= 0 && d1 >= 0 && d3 <= 0)
        {
            return Along(a, ab, d1 / (d1 - d3));
        }

        Point3 cp = p - c;
        double d5 = ab.Dot(cp), d6 = ac.Dot(cp);
        if (d6 >= 0 && d5 <= d6)
        {
            return c;
        }

        double vb = (d5 * d2) - (d1 * d6);
        if (vb <= 0 && d2 >= 0 && d6 <= 0)
        {
            return Along(a, ac, d2 / (d2 - d6));
        }

        double va = (d3 * d6) - (d5 * d4);
        if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0)
        {
            return Along(b, c - b, (d4 - d3) / (d4 - d3 + (d5 - d6)));
        }

        double sum = va + vb + vc;
        return Along(Along(a, ab, vb / sum), ac, vc / sum);
    }

    private static Point3 Along(Point3 p, Point3 v, double t) => new(p.X + (v.X * t), p.Y + (v.Y * t), p.Z + (v.Z * t));

    /// <summary>Altura do centro da esfera que encosta no triângulo (−∞ se ele não limita nesse ponto).</summary>
    private double CenterHeight(int index, double x, double y)
    {
        (Point3 a, Point3 b, Point3 c) = _mesh.Triangle(index);
        double best = double.NegativeInfinity;

        // Vértices
        foreach (Point3 v in new[] { a, b, c })
        {
            double dx = x - v.X, dy = y - v.Y, d2 = (dx * dx) + (dy * dy);
            if (d2 <= _r * _r)
            {
                best = Math.Max(best, v.Z + Math.Sqrt((_r * _r) - d2));
            }
        }

        // Arestas
        best = Math.Max(best, EdgeHeight(a, b, x, y));
        best = Math.Max(best, EdgeHeight(b, c, x, y));
        best = Math.Max(best, EdgeHeight(c, a, x, y));

        // Face (só as que olham para cima limitam por baixo da esfera)
        Point3 n = Cross(b - a, c - a);
        double len = Math.Sqrt((n.X * n.X) + (n.Y * n.Y) + (n.Z * n.Z));
        if (len > 1e-12)
        {
            n = new Point3(n.X / len, n.Y / len, n.Z / len);
            if (n.Z < 0)
            {
                n = new Point3(-n.X, -n.Y, -n.Z); // triângulo com a normal invertida: usa o lado de cima
            }

            if (n.Z > 1e-9)
            {
                double d = (n.X * a.X) + (n.Y * a.Y) + (n.Z * a.Z);
                double cz = (d + _r - (n.X * x) - (n.Y * y)) / n.Z;
                // ponto de contato = centro − R·n; precisa cair dentro do triângulo (no plano XY)
                double px = x - (_r * n.X), py = y - (_r * n.Y);
                if (InsideXY(a, b, c, px, py))
                {
                    best = Math.Max(best, cz);
                }
            }
        }

        return best;
    }

    private double EdgeHeight(Point3 p0, Point3 p1, double x, double y)
    {
        Point3 e = p1 - p0;
        double length = Math.Sqrt((e.X * e.X) + (e.Y * e.Y) + (e.Z * e.Z));
        if (length < 1e-12)
        {
            return double.NegativeInfinity;
        }

        var u = new Point3(e.X / length, e.Y / length, e.Z / length);
        // distância² do centro (x, y, cz) à reta: |w|² − (w·u)², com w = centro − p0, w = (wx, wy, cz − p0.Z)
        double wx = x - p0.X, wy = y - p0.Y;
        // Em função de s = cz − p0.Z: |w|² = wx²+wy²+s²; w·u = wx·ux + wy·uy + s·uz
        double k = (wx * u.X) + (wy * u.Y);
        double qa = 1 - (u.Z * u.Z);
        if (qa < 1e-12)
        {
            return double.NegativeInfinity; // aresta vertical: já coberta pelos vértices
        }

        double qb = -2 * k * u.Z;
        double qc = (wx * wx) + (wy * wy) - (k * k) - (_r * _r);
        double disc = (qb * qb) - (4 * qa * qc);
        if (disc < 0)
        {
            return double.NegativeInfinity;
        }

        double s = (-qb + Math.Sqrt(disc)) / (2 * qa);
        double t = k + (s * u.Z); // posição do ponto de contato ao longo da aresta
        return t >= 0 && t <= length ? p0.Z + s : double.NegativeInfinity;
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

/// <summary>CAM-3D-01: fresa de topo (disco plano de raio R) caindo sobre a malha.</summary>
internal sealed class OldFlatCutter : ITipCutter
{
    private readonly TriangleMesh _mesh;
    private readonly double _r;
    private readonly double _cell;
    private readonly double _minX, _minY;
    private readonly int _cols, _rows;
    private readonly List<int>?[] _grid;

    public OldFlatCutter(TriangleMesh mesh, double radius)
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
