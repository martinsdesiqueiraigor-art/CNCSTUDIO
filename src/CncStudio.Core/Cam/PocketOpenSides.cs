using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;

namespace CncStudio.Core.Cam;

/// <summary>
/// CAM-ABERTO-01: bolsão cuja borda de fora tem parede em parte e é aberta em parte ("limite misto"). Ao gerar, cada trecho da borda
/// é conferido na malha da peça: sem material acima do fundo logo do lado de fora = trecho aberto. Os trechos abertos são empurrados
/// para fora, na normal deles, até passar o bruto (já aumentado do raio da fresa + folga); os trechos com parede continuam limite.
/// </summary>
public static class PocketOpenSides
{
    public const string NeedsMesh = "Borda parcialmente aberta: abra a peça 3D do Trabalho (os trechos sem parede vêm da malha).";

    public const string Blocked = "Borda parcialmente aberta: do lado aberto há material da peça acima do fundo; desenhe o contorno do bolsão.";

    public const string NoOpenSide = "Borda parcialmente aberta: nenhum trecho sem parede foi achado na malha; escolha Todos ou Só o de fora.";

    /// <summary>Distância (mm) do lado de fora da borda em que a malha é conferida.</summary>
    private const double Probe = 0.3;

    /// <summary>Folga acima do fundo (mm) para contar como material.</summary>
    private const double Tolerance = 0.01;

    /// <summary>Trechos abertos da borda (na ordem dos vértices, anti-horário): true = sem parede logo do lado de fora.</summary>
    public static (List<Point2> Points, bool[] Open) Sides(Contour part, TriangleMesh mesh, double floorZ)
    {
        Contour ccw = part.IsCounterClockwise ? part : part.Reversed();
        List<Point2> pts = [.. ccw.Segments.Select(s => s.Start)];
        var probe = new DropCutter(mesh, 0.05);
        var open = new bool[pts.Count];
        for (int i = 0; i < pts.Count; i++)
        {
            Point2 a = pts[i], b = pts[(i + 1) % pts.Count];
            Point2 n = Outward(a, b);
            open[i] = true;
            foreach (double t in (double[])[0.25, 0.5, 0.75])
            {
                Point2 q = a + ((b - a) * t) + (n * Probe);
                if (probe.TipHeight(q.X, q.Y) is { } h && h > floorZ + Tolerance)
                {
                    open[i] = false;
                    break;
                }
            }
        }

        return (pts, open);
    }

    /// <summary>
    /// Limite do bolsão com os trechos abertos levados até passar <paramref name="stockGrown"/> (o corte do bruto no fundo, já
    /// aumentado do raio da fresa + folga). Null e o motivo quando não dá.
    /// </summary>
    public static (Contour? Boundary, string? Error) Extend(Contour part, TriangleMesh mesh, double floorZ, Contour stockGrown)
    {
        (List<Point2> pts, bool[] open) = Sides(part, mesh, floorZ);
        int n = pts.Count;
        if (!open.Any(o => o))
        {
            return (null, NoOpenSide);
        }

        if (open.All(o => o))
        {
            return (stockGrown, null);
        }

        // quanto empurrar: o bastante para todo vértice de trecho aberto passar o bruto aumentado
        List<Point2> stock = stockGrown.Sample(0.05);
        double push = 0;
        for (int i = 0; i < n; i++)
        {
            if (!open[i])
            {
                continue;
            }

            Point2 dir = Outward(pts[i], pts[(i + 1) % n]);
            push = Math.Max(push, Math.Max(Exit(stock, pts[i], dir), Exit(stock, pts[(i + 1) % n], dir)));
        }

        push += 0.5;
        var list = new List<Point2>();
        for (int k = 0; k < n; k++)
        {
            bool before = open[(k - 1 + n) % n], after = open[k];
            Point2 v = pts[k];
            Point2 nBefore = Outward(pts[(k - 1 + n) % n], v), nAfter = Outward(v, pts[(k + 1) % n]);
            if (!before && !after)
            {
                list.Add(v);
            }
            else if (before && after)
            {
                Point2 mean = (nBefore + nAfter).Normalized();
                double cos = Math.Max(0.2, mean.Dot(nAfter));
                list.Add(v + (mean * (push / cos)));
            }
            else if (after)
            {
                list.Add(v);
                list.Add(v + (nAfter * push));
            }
            else
            {
                list.Add(v + (nBefore * push));
                list.Add(v);
            }
        }

        // o lado aberto não pode ter material da peça acima do fundo
        var probe = new DropCutter(mesh, 0.05);
        for (int i = 0; i < n; i++)
        {
            if (!open[i])
            {
                continue;
            }

            Point2 a = pts[i], b = pts[(i + 1) % n], dir = Outward(a, b);
            int across = Math.Max(2, (int)Math.Ceiling(a.DistanceTo(b) / 1.0));
            for (int u = 1; u < across; u++)
            {
                Point2 edge = a + ((b - a) * ((double)u / across));
                for (double s = Probe; s <= push; s += 1.0)
                {
                    Point2 q = edge + (dir * s);
                    if (probe.TipHeight(q.X, q.Y) is { } h && h > floorZ + Tolerance)
                    {
                        return (null, Blocked);
                    }
                }
            }
        }

        // corta o que passou demais (vértices de canto aberto) no bruto aumentado, que é convexo (retângulo ou círculo)
        List<Point2> clipped = Clip(list, stock);
        return clipped.Count < 3 ? (null, NoOpenSide) : (Contour.FromPoints(clipped), null);
    }

    // Sutherland–Hodgman: polígono recortado por um polígono convexo
    private static List<Point2> Clip(List<Point2> subject, List<Point2> convex)
    {
        double area = 0;
        for (int i = 0; i < convex.Count; i++)
        {
            area += convex[i].Cross(convex[(i + 1) % convex.Count]);
        }

        List<Point2> clip = area > 0 ? convex : [.. convex.AsEnumerable().Reverse()];
        List<Point2> output = subject;
        for (int i = 0; i < clip.Count && output.Count > 0; i++)
        {
            Point2 a = clip[i], b = clip[(i + 1) % clip.Count];
            bool Inside(Point2 p) => (b - a).Cross(p - a) >= -1e-9;
            List<Point2> input = output;
            output = [];
            for (int k = 0; k < input.Count; k++)
            {
                Point2 cur = input[k], prev = input[(k - 1 + input.Count) % input.Count];
                bool ci = Inside(cur), pi = Inside(prev);
                if (ci != pi)
                {
                    Point2 d = cur - prev, e = b - a;
                    double t = (a - prev).Cross(e) / d.Cross(e);
                    output.Add(prev + (d * t));
                }

                if (ci)
                {
                    output.Add(cur);
                }
            }
        }

        // tira pontos repetidos
        var clean = new List<Point2>();
        foreach (Point2 p in output)
        {
            if (clean.Count == 0 || clean[^1].DistanceTo(p) > 1e-6)
            {
                clean.Add(p);
            }
        }

        if (clean.Count > 1 && clean[0].DistanceTo(clean[^1]) <= 1e-6)
        {
            clean.RemoveAt(clean.Count - 1);
        }

        return clean;
    }

    // normal para fora de um trecho de um laço anti-horário (à direita do sentido)
    private static Point2 Outward(Point2 a, Point2 b)
    {
        Point2 d = (b - a).Normalized();
        return new Point2(d.Y, -d.X);
    }

    // distância, a partir de p na direção dir, até sair do polígono (0 se p já está fora)
    private static double Exit(List<Point2> poly, Point2 p, Point2 dir)
    {
        double best = 0;
        for (int i = 0; i < poly.Count; i++)
        {
            Point2 a = poly[i], b = poly[(i + 1) % poly.Count];
            Point2 e = b - a;
            double den = dir.Cross(e);
            if (Math.Abs(den) < 1e-12)
            {
                continue;
            }

            Point2 w = a - p;
            double t = w.Cross(e) / den, u = w.Cross(dir) / den;
            if (t > 0 && u >= 0 && u <= 1)
            {
                best = Math.Max(best, t);
            }
        }

        return best;
    }
}
