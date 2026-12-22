namespace CncStudio.Core.Cam;

/// <summary>
/// ASSIST-STEP-01: a malha do STEP entrega o canto arredondado em facetas, e o CAM não consegue deslocar facetas pelo raio da fresa: a volta
/// na parede some e sobra uma casca. Aqui cada canto entre duas retas volta a ser um arco tangente às duas.
/// CAM-PAREDE-01: o desbaste adaptativo usa o mesmo conserto (<see cref="ForPass"/>), só para calcular a volta.
/// </summary>
internal static class StepCorners
{
    /// <summary>
    /// Folga somada ao raio lido (mm). Com ela a fresa de raio igual ao do canto ainda faz a volta na parede; no canto de 90° sobram
    /// 0,004 mm, menos que a faceta da malha.
    /// </summary>
    public const double RadiusSlack = 0.01;

    /// <summary>Os vértices da malha precisam ficar a menos disto do arco (mm).</summary>
    private const double FitTolerance = 0.02;

    /// <summary>O arco refeito não pode se afastar mais que isto do contorno (mm): faceta grossa pode ser forma desenhada, não malha (a do STEP desvia até 0,05).</summary>
    private const double MaxDeviation = 0.06;

    /// <summary>
    /// Contorno para a volta de uma fresa a <paramref name="distance"/> da parede (bolsão) ou da ilha. É o próprio contorno quando a volta já
    /// sai dele; senão, o de cantos refeitos com a folga, se com ele a volta sai; senão null.
    /// </summary>
    public static Contour? ForPass(Contour contour, double distance, bool island)
    {
        double d = island ? distance : -distance;
        if (contour.OffsetOutside(d).Ok)
        {
            return contour;
        }

        // o canto justo da ilha é a reentrância: no sentido horário ela vira à esquerda, como o canto do bolsão
        Contour left = contour.IsCounterClockwise != island ? contour : contour.Reversed();
        Contour restored = left.Segments.Any(s => s.IsArc) ? Loosen(left, distance) : RestoreLeft(left);
        if (ReferenceEquals(restored, left) || !restored.OffsetOutside(d).Ok || !StaysNear(restored, contour))
        {
            return null;
        }

        return restored.IsCounterClockwise == contour.IsCounterClockwise ? restored : restored.Reversed();
    }

    private static bool StaysNear(Contour restored, Contour original)
    {
        List<Point2> poly = original.Sample(0.001);
        return restored.Segments.Where(s => s.IsArc).SelectMany(s => s.Sample(0.001)).All(q =>
            Enumerable.Range(0, poly.Count).Any(i => SegmentDistance(q, poly[i], poly[(i + 1) % poly.Count]) <= MaxDeviation));
    }

    private static double SegmentDistance(Point2 p, Point2 a, Point2 b)
    {
        Point2 e = b - a;
        double l2 = e.Dot(e);
        return p.DistanceTo(l2 < 1e-12 ? a : a + (e * Math.Clamp((p - a).Dot(e) / l2, 0, 1)));
    }

    /// <summary>Canto que já é arco, com o raio da fresa: ganha a mesma folga, tangente às duas retas vizinhas.</summary>
    private static Contour Loosen(Contour c, double distance)
    {
        List<Segment2> s = [.. c.Segments];
        int n = s.Count;
        bool changed = false;
        for (int i = 0; i < n; i++)
        {
            Segment2 arc = s[i], before = s[(i + n - 1) % n], after = s[(i + 1) % n];
            if (!arc.IsArc || !arc.Ccw || before.IsArc || after.IsArc || arc.Radius < distance - (RadiusSlack / 2) || arc.Radius >= distance + RadiusSlack
                || before.EndTangent.Dot(arc.StartTangent) < 0.9999 || arc.EndTangent.Dot(after.StartTangent) < 0.9999
                || Fillet(before.Start, before.End, after.Start, after.End, arc.Radius + RadiusSlack) is not { } wider)
            {
                continue;
            }

            s[(i + n - 1) % n] = Segment2.Line(before.Start, wider.Start);
            s[i] = wider;
            s[(i + 1) % n] = Segment2.Line(wider.End, after.End);
            changed = true;
        }

        var loose = new Contour(s);
        return changed && loose.IsClosed && !loose.SelfIntersects() ? loose : c;
    }

    /// <summary>O contorno (só retas) com os cantos internos em facetas trocados por arcos; o que não encaixa fica como está.</summary>
    public static Contour Restore(Contour polygon)
    {
        if (!polygon.IsClosed || polygon.Segments.Any(s => s.IsArc))
        {
            return polygon;
        }

        Contour c = polygon.IsCounterClockwise ? polygon : polygon.Reversed();
        Contour restored = RestoreLeft(c);
        return ReferenceEquals(restored, c) ? polygon : restored;
    }

    /// <summary>Refaz os cantos que viram à esquerda no sentido de percurso; devolve o mesmo objeto se nenhum encaixa.</summary>
    private static Contour RestoreLeft(Contour c)
    {
        List<Point2> v = [.. c.Segments.Select(s => s.Start)];
        int n = v.Count;
        Point2 At(int i) => v[((i % n) + n) % n];

        var corners = new List<(int First, int Last, Segment2 Arc)>();
        for (int i = 0; i < n; i++)
        {
            if (Circle(At(i), At(i + 1), At(i + 2)) is not { } circle || On(circle, At(i - 1)))
            {
                continue;
            }

            int last = i + 2;
            while (last < i + n - 2 && On(circle, At(last + 1)))
            {
                last++;
            }

            if (last < i + n - 1 && Fillet(At(i - 1), At(i), At(last), At(last + 1), circle.Radius + RadiusSlack) is { } arc
                && Enumerable.Range(i, last - i + 1).All(k => Math.Abs(At(k).DistanceTo(arc.Center) - arc.Radius) <= FitTolerance))
            {
                corners.Add((i, last, arc));
                i = last - 1;
            }
        }

        if (corners.Count == 0)
        {
            return c;
        }

        // do fim de um canto ao começo do próximo ficam os vértices do meio, que não são de canto nenhum
        var segments = new List<Segment2>();
        for (int k = 0; k < corners.Count; k++)
        {
            (int _, int last, Segment2 arc) = corners[k];
            (int first, int _, Segment2 next) = corners[(k + 1) % corners.Count];
            int until = k + 1 < corners.Count ? first : first + n;
            segments.Add(arc);
            Point2 from = arc.End;
            for (int i = last + 1; i < until; i++)
            {
                segments.Add(Segment2.Line(from, At(i)));
                from = At(i);
            }

            // o arco maior que o lido recua os dois pontos de tangência: a reta entre os cantos precisa sobrar
            if ((next.Start - from).Dot(At(until) - At(until - 1)) <= 1e-6)
            {
                return c;
            }

            segments.Add(Segment2.Line(from, next.Start));
        }

        var restored = new Contour(segments);
        return restored.IsClosed && !restored.SelfIntersects() ? restored : c;
    }

    private static bool On((Point2 Center, double Radius) circle, Point2 p) => Math.Abs(p.DistanceTo(circle.Center) - circle.Radius) <= FitTolerance / 2;

    /// <summary>Círculo por três vértices que viram à esquerda com giro de faceta; null em reta ou canto vivo.</summary>
    private static (Point2 Center, double Radius)? Circle(Point2 a, Point2 b, Point2 c)
    {
        Point2 u = b - a, w = c - b;
        double cross = u.Cross(w), turn = Math.Atan2(cross, u.Dot(w));
        if (turn < 1e-3 || turn > Math.PI / 4)
        {
            return null;
        }

        Point2 ac = c - a;
        double d = 2 * u.Cross(ac), u2 = u.Dot(u), ac2 = ac.Dot(ac);
        var center = new Point2(a.X + (((ac.Y * u2) - (u.Y * ac2)) / d), a.Y + (((u.X * ac2) - (ac.X * u2)) / d));
        return (center, center.DistanceTo(a));
    }

    /// <summary>Arco de raio <paramref name="r"/> tangente às retas a→b e c→d (canto à esquerda); null se elas são paralelas.</summary>
    private static Segment2? Fillet(Point2 a, Point2 b, Point2 c, Point2 d, double r)
    {
        Point2 u = (b - a).Normalized(), w = (d - c).Normalized();
        double cross = u.Cross(w), turn = Math.Atan2(cross, u.Dot(w));
        if (turn < 0.05 || turn > Math.PI - 0.2)
        {
            return null;
        }

        Point2 corner = a + (u * ((c - a).Cross(w) / cross));
        double t = r * Math.Tan(turn / 2);
        Point2 start = corner - (u * t);
        // os pontos de tangência têm de cair dentro das duas retas
        return (start - a).Dot(u) <= 1e-6 || (d - (corner + (w * t))).Dot(w) <= 1e-6 ? null
            : Segment2.Arc(start, corner + (w * t), start + (new Point2(-u.Y, u.X) * r), true);
    }
}
