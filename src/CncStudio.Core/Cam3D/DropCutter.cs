using CncStudio.Core.Geometry;

namespace CncStudio.Core.Cam3D;

/// <summary>
/// "Drop cutter" para fresa esférica: dado um ponto (X, Y), acha a menor altura da ponta da ferramenta
/// em que a esfera não penetra o modelo (testa as faces, as arestas e os vértices dos triângulos).
/// Considera só a esfera (a haste não é verificada). Triângulos ficam numa grade para ser rápido.
/// </summary>
public sealed class DropCutter : ITipCutter
{
    private readonly TriangleMesh _mesh;
    private readonly double _r;
    private readonly CutterGrid _grid;

    public DropCutter(TriangleMesh mesh, double ballRadius)
    {
        if (ballRadius <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(ballRadius), "O raio precisa ser maior que zero.");
        }

        _mesh = mesh;
        _r = ballRadius;
        _grid = new CutterGrid(mesh, ballRadius);
    }

    /// <summary>Altura mínima da ponta (Z) em (x, y), ou null se nenhum triângulo fica ao alcance da esfera.</summary>
    public double? TipHeight(double x, double y)
    {
        if (_grid.Misses(x, y))
        {
            return null;
        }

        double best = double.NegativeInfinity;
        CutterGrid.Search search = _grid.At(x, y, round: true);
        for (int t = search.Next(best); t >= 0; t = search.Next(best))
        {
            best = Math.Max(best, CenterHeight(t, x, y));
        }

        return double.IsNegativeInfinity(best) ? null : best - _r;
    }

    /// <summary>
    /// CAM-FACE3D-01: como a esfera encosta na peça em (x, y): a altura da ponta, se o contato é numa das faces escolhidas (as de
    /// <see cref="Choose"/>) e o Z do ponto de contato. Na aresta entre a face escolhida e a vizinha, só conta enquanto a esfera ainda está de lado
    /// inteiro na face: rolar por cima da borda já é fora dela. Null se nenhum triângulo escolhido fica por perto.
    /// </summary>
    public (double Tip, bool OnFaces, double ContactZ)? Contact(double x, double y, ChosenFaces chosen)
    {
        if (!_grid.Near(chosen.Cells, x, y) || TipHeight(x, y) is not { } tip)
        {
            return null;
        }

        var center = new Point3(x, y, tip + _r);
        bool onFace = false, outside = false;
        int touching = 0;
        double contact = double.PositiveInfinity;
        // com a altura final, só passa quem ainda poderia chegar nela
        CutterGrid.Search search = _grid.At(x, y, round: true);
        for (int t = search.Next(center.Z); t >= 0; t = search.Next(center.Z))
        {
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

            if (!chosen.Triangles[t])
            {
                outside = true;
                continue;
            }

            touching++;
            contact = Math.Min(contact, center.Z - arm.Z);
            onFace |= Math.Abs(arm.Dot(n)) / size >= _r - FaceTolerance;
        }

        // entre dois triângulos escolhidos (a superfície curva é facetada) a esfera pode apoiar na aresta deles
        return (tip, onFace || (touching > 1 && !outside), contact);
    }

    /// <summary>
    /// Faces escolhidas para <see cref="Contact"/> (um marcador por triângulo). Uma vez por operação; depois só é lido, e vale em qualquer
    /// thread.
    /// </summary>
    public ChosenFaces Choose(IReadOnlyList<bool> faces) => new(faces, _grid.CellsWith(faces));

    /// <summary>As faces escolhidas e as células da grade com alguma delas: longe delas nem vale fazer a conta.</summary>
    public sealed class ChosenFaces
    {
        internal ChosenFaces(IReadOnlyList<bool> triangles, bool[] cells) => (Triangles, Cells) = (triangles, cells);

        internal IReadOnlyList<bool> Triangles { get; }

        internal bool[] Cells { get; }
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
        best = Math.Max(best, VertexHeight(a, x, y));
        best = Math.Max(best, VertexHeight(b, x, y));
        best = Math.Max(best, VertexHeight(c, x, y));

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

    private double VertexHeight(Point3 v, double x, double y)
    {
        double dx = x - v.X, dy = y - v.Y, d2 = (dx * dx) + (dy * dy);
        return d2 <= _r * _r ? v.Z + Math.Sqrt((_r * _r) - d2) : double.NegativeInfinity;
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
