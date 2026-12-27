using CncStudio.Core.Cam;
using CncStudio.Core.Geometry;

namespace CncStudio.Core.Cam3D;

/// <summary>Grupo de furos verticais iguais da peça (mesmo diâmetro, mesmo topo e mesmo fundo): vira uma operação de Furação.</summary>
public sealed record HoleGroup(double Diameter, double TopZ, double BottomZ, bool Through, IReadOnlyList<MeshFace> Faces)
{
    /// <summary>Profundidade do furo (topo menos fundo).</summary>
    public double Depth => TopZ - BottomZ;

    /// <summary>Furo profundo (mais de 3 vezes o diâmetro): só gera uma nota; nenhum campo é mudado.</summary>
    public bool Deep => Depth > 3 * Diameter;
}

/// <summary>Furo achado na peça que não vira furação automática, com a razão em texto (CAM-FURO-01).</summary>
public sealed record HoleRejected(MeshFace Face, string Reason);

/// <summary>Resultado do reconhecimento: grupos prontos e furos de fora, na ordem do maior para o menor diâmetro.</summary>
public sealed record HoleReport(IReadOnlyList<HoleGroup> Groups, IReadOnlyList<HoleRejected> Rejected);

/// <summary>
/// CAM-FURO-01. Acha os furos verticais da malha da peça (faces <see cref="FaceKind.Hole"/>) e os agrupa. Só informa: nada é
/// suposto (profundidade vem do furo, ferramenta e ciclo ficam vazios) e nada vai para o arquivo. Furo com degrau, inclinado,
/// fechado por cima ou de fundo cônico fica de fora com a razão; rebaixo com forma dentro também (CAM-ACHADOS-02).
/// </summary>
public static class HoleRecognizer
{
    private const double Tolerance = 0.01;

    /// <summary>Centro de furos "da mesma linha" (para achar degrau) e do mesmo furo já criado.</summary>
    private const double AxisTolerance = 0.05;

    public static HoleReport Recognize(MeshFeatures features, TriangleMesh part)
    {
        double partBottom = part.Bounds.Min.Z;
        var holes = features.Faces.Where(f => f.Kind == FaceKind.Hole).ToList();
        var rejected = new List<HoleRejected>();
        var ready = new List<MeshFace>();
        foreach (MeshFace h in holes)
        {
            if (h.Axis is not { } a || Math.Abs(a.Z) < 0.99)
            {
                rejected.Add(new HoleRejected(h, "Furo inclinado: só furos verticais viram furação."));
                continue;
            }

            MeshFace? other = holes.FirstOrDefault(o => o.Id != h.Id && o.Axis is { } oa && Math.Abs(oa.Z) >= 0.99
                && Math.Abs(o.Center.X - h.Center.X) < AxisTolerance && Math.Abs(o.Center.Y - h.Center.Y) < AxisTolerance
                && Math.Abs(o.Diameter - h.Diameter) > Tolerance);
            if (other is not null)
            {
                rejected.Add(new HoleRejected(h, $"Furo com degrau (Ø{h.Diameter:0.##} e Ø{other.Diameter:0.##}): fica para bolsão ou contorno."));
                continue;
            }

            if (!OpensAbove(part, h))
            {
                rejected.Add(new HoleRejected(h, ClosedAbove));
                continue;
            }

            if (ShapeInside(features, h))
            {
                rejected.Add(new HoleRejected(h, "Rebaixo com forma dentro: fica para bolsão ou 3D."));
                continue;
            }

            bool through = h.Box.Min.Z <= partBottom + Tolerance;
            if (!through && ConeBelow(features, h))
            {
                rejected.Add(new HoleRejected(h, "Furo com fundo cônico: não vira furação nesta versão."));
                continue;
            }

            ready.Add(h);
        }

        var groups = new List<(MeshFace First, List<MeshFace> Faces)>();
        foreach (MeshFace h in ready.OrderByDescending(f => f.Diameter).ThenByDescending(f => f.Box.Max.Z).ThenBy(f => f.Id))
        {
            (MeshFace First, List<MeshFace> Faces) g = groups.FirstOrDefault(x => Same(x.First, h));
            if (g.Faces is null)
            {
                groups.Add((h, [h]));
            }
            else
            {
                g.Faces.Add(h);
            }
        }

        return new HoleReport(
            [.. groups.Select(g => new HoleGroup(g.First.Diameter, g.First.Box.Max.Z, g.First.Box.Min.Z, g.First.Box.Min.Z <= partBottom + Tolerance, g.Faces))],
            rejected);
    }

    /// <summary>Razão do furo que não abre por cima, no painel dos furos e na furação pelo 3D.</summary>
    public const string ClosedAbove = "Furo fechado por cima: há material da peça acima dele e a broca só chega pelo outro lado. Vire a peça e fure noutra fixação.";

    /// <summary>
    /// CAM-CRITICOS-02 (C2, C3): a broca chega ao furo por cima, sem material da peça acima da boca dele. O furo que só abre por baixo tem
    /// o teto no topo dele; furar dali é descer em rápido dentro da peça. Parede em pé acima da boca não conta (o furo continua ou há um
    /// rebaixo em volta), nem o que toca só a beirada (chanfro, facetas da malha).
    /// </summary>
    public static bool OpensAbove(TriangleMesh part, MeshFace hole)
    {
        double z = hole.Box.Max.Z + 0.05, radius = hole.Diameter / 2 * 0.9;
        for (int t = 0; t < part.TriangleCount; t++)
        {
            (Point3 a, Point3 b, Point3 c) = part.Triangle(t);
            if (Math.Max(a.Z, Math.Max(b.Z, c.Z)) <= z)
            {
                continue;
            }

            // área vista de cima: triângulo em pé não tampa
            double seen = Math.Abs(((b.X - a.X) * (c.Y - a.Y)) - ((c.X - a.X) * (b.Y - a.Y)));
            Point3 u = b - a, v = c - a;
            var n = new Point3((u.Y * v.Z) - (u.Z * v.Y), (u.Z * v.X) - (u.X * v.Z), (u.X * v.Y) - (u.Y * v.X));
            if (seen <= 0.02 * Math.Sqrt(n.Dot(n)))
            {
                continue;
            }

            if (Covers(AboveZ([a, b, c], z), hole.Center.X, hole.Center.Y, radius))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Parte do triângulo acima de <paramref name="z"/>.</summary>
    private static List<Point3> AboveZ(Point3[] triangle, double z)
    {
        var kept = new List<Point3>(4);
        for (int i = 0; i < 3; i++)
        {
            Point3 p = triangle[i], q = triangle[(i + 1) % 3];
            if (p.Z > z)
            {
                kept.Add(p);
            }

            if (p.Z > z != q.Z > z)
            {
                double k = (z - p.Z) / (q.Z - p.Z);
                kept.Add(new Point3(p.X + (k * (q.X - p.X)), p.Y + (k * (q.Y - p.Y)), z));
            }
        }

        return kept;
    }

    /// <summary>O polígono convexo, visto de cima, passa por dentro do círculo.</summary>
    private static bool Covers(List<Point3> polygon, double cx, double cy, double radius)
    {
        bool left = false, right = false;
        for (int i = 0; i < polygon.Count; i++)
        {
            Point3 p = polygon[i], q = polygon[(i + 1) % polygon.Count];
            double dx = q.X - p.X, dy = q.Y - p.Y, length = (dx * dx) + (dy * dy);
            double k = length > 1e-18 ? Math.Clamp((((cx - p.X) * dx) + ((cy - p.Y) * dy)) / length, 0, 1) : 0;
            double ex = p.X + (k * dx) - cx, ey = p.Y + (k * dy) - cy;
            if ((ex * ex) + (ey * ey) < radius * radius)
            {
                return true;
            }

            double side = (dx * (cy - p.Y)) - (dy * (cx - p.X));
            left |= side > 0;
            right |= side < 0;
        }

        return polygon.Count > 2 && left != right; // nenhuma aresta perto: o centro está dentro ou fora do polígono inteiro
    }

    private static bool Same(MeshFace a, MeshFace b) =>
        Math.Abs(a.Diameter - b.Diameter) <= Tolerance && Math.Abs(a.Box.Max.Z - b.Box.Max.Z) <= Tolerance && Math.Abs(a.Box.Min.Z - b.Box.Min.Z) <= Tolerance;

    /// <summary>
    /// CAM-ACHADOS-02: outra face da peça dentro do círculo do furo que sobe acima do fundo dele (calota, pino, ressalto): é um
    /// rebaixo com forma dentro, não um furo (o fundo plano e o cone de broca ficam na altura do fundo e não contam).
    /// </summary>
    private static bool ShapeInside(MeshFeatures features, MeshFace h)
    {
        double radius = h.Diameter / 2;
        return features.Faces.Any(f => f.Id != h.Id
            && f.Box.Max.Z > h.Box.Min.Z + 0.05 && f.Box.Min.Z >= h.Box.Min.Z - 0.05
            && f.Box.Min.X >= h.Center.X - radius + 0.05 && f.Box.Max.X <= h.Center.X + radius - 0.05
            && f.Box.Min.Y >= h.Center.Y - radius + 0.05 && f.Box.Max.Y <= h.Center.Y + radius - 0.05);
    }

    /// <summary>Superfície livre (cone) logo abaixo do furo, dentro do diâmetro dele: fundo de broca.</summary>
    private static bool ConeBelow(MeshFeatures features, MeshFace h)
    {
        double radius = h.Diameter / 2;
        return features.Faces.Any(f => f.Kind == FaceKind.Free
            && Math.Abs(f.Box.Max.Z - h.Box.Min.Z) <= 0.05
            && f.Box.Min.X >= h.Center.X - radius - 0.05 && f.Box.Max.X <= h.Center.X + radius + 0.05
            && f.Box.Min.Y >= h.Center.Y - radius - 0.05 && f.Box.Max.Y <= h.Center.Y + radius + 0.05);
    }

    /// <summary>O grupo já tem Furação no trabalho: todos os furos dele estão (centro e diâmetro) nos círculos de uma operação de furação.</summary>
    public static bool IsCovered(CamJob job, HoleGroup group)
    {
        foreach (CamOperationSpec op in job.Operations)
        {
            if (op.Kind != JobOpKind.Drilling || op.ContourIndices is not { Count: > 0 } chosen)
            {
                continue;
            }

            IReadOnlyList<DrillHole> have = CamOperations.HolesFromCircles(chosen.Where(i => i >= 0 && i < job.Contours.Count).Select(i => job.Contours[i]));
            if (group.Faces.All(f => have.Any(h => Math.Abs(h.Center.X - f.Center.X) < AxisTolerance && Math.Abs(h.Center.Y - f.Center.Y) < AxisTolerance
                && Math.Abs(h.Diameter - f.Diameter) < 0.02)))
            {
                return true;
            }
        }

        return false;
    }
}
