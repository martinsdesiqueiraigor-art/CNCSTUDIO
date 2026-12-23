using CncStudio.Core.Geometry;
using CncStudio.Core.Simulation;

namespace CncStudio.Core.Rendering;

/// <summary>
/// SIM-LEVE-01: desenho da peça do torno com o perfil simplificado. Fatias seguidas cujo raio segue em reta dentro da
/// tolerância viram um tronco de cone só (antes: um degrau por fatia de 0,05 mm, centenas de anéis num cone ou raio).
/// Só o desenho muda; o material simulado (<see cref="TurningStock"/>) é o mesmo. Com tolerância 0 vale o desenho de antes.
/// </summary>
public static partial class LatheSolidRenderer
{
    /// <summary>Divisões da volta completa na malha leve (arrasto e play), múltiplo de 12 (acerta o sextavado).</summary>
    public const int LightSegments = 24;

    /// <summary>Degrau entre duas fatias vizinhas acima disto (em fatias) é parede, nunca parte de um cone.</summary>
    private const double MaxStepPerSlice = 4;

    /// <summary>Mudança de inclinação do perfil (graus) que vira aresta marcada.</summary>
    private const double EdgeAngleDegrees = 20;

    /// <summary>Trecho do perfil: fatias [A, B) com raios em reta (externo e furo) da ponta Z0 à ponta Z1.</summary>
    private readonly record struct Run(int A, int B, double Outer0, double Outer1, double Inner0, double Inner1, bool Empty, bool Gap);

    /// <summary>
    /// Igual ao <see cref="EmitQuads(TurningStock, bool, Action{Point3, Point3, Point3, Point3, Point3, LatheSurface, int}, int)"/>,
    /// com o perfil simplificado dentro de <paramref name="tolerance"/> (mm) e as arestas marcadas informadas em <paramref name="edge"/>
    /// (quinas do perfil e contorno da meia seção). Tolerância 0 e sem arestas = o desenho de antes, idêntico.
    /// </summary>
    public static void EmitQuads(TurningStock stock, bool quarterSection, Action<Point3, Point3, Point3, Point3, Point3, LatheSurface, int> quad,
        int fullSegments, double tolerance, Action<Point3, Point3>? edge)
    {
        if (tolerance <= 0 && edge is null)
        {
            EmitQuads(stock, quarterSection, quad, fullSegments);
            return;
        }

        double start = quarterSection ? Math.PI / 2 : 0;
        int segments = quarterSection ? fullSegments * 3 / 4 : fullSegments;
        double step = (2 * Math.PI - start) / segments;
        double length = stock.SliceLength;
        List<Run> runs = Runs(stock, Math.Max(0, tolerance));

        foreach (Run run in runs)
        {
            if (run.Empty)
            {
                continue;
            }

            double z0 = stock.MinZ + run.A * length, z1 = stock.MinZ + run.B * length;
            int first = run.A;
            bool machined = Math.Min(run.Outer0, run.Outer1) < stock.InitialOuter - 1e-4;
            Frustum(quad, z0, z1, run.Outer0, run.Outer1, stock, start, step, segments, machined ? LatheSurface.Machined : LatheSurface.Stock,
                stock.OuterTool[first], outward: true);
            if (Math.Max(run.Inner0, run.Inner1) > 0)
            {
                Frustum(quad, z0, z1, run.Inner0, run.Inner1, null, start, step, segments, LatheSurface.Machined, stock.InnerTool[first], outward: false);
            }

            double gi = 0, go = 0;
            if (run.Gap)
            {
                gi = stock.GapInner[first];
                go = stock.GapOuter[first];
                Frustum(quad, z0, z1, go, go, null, start, step, segments, LatheSurface.Machined, stock.GapTool[first], outward: false);
                Frustum(quad, z0, z1, gi, gi, null, start, step, segments, LatheSurface.Machined, stock.GapTool[first], outward: true);
            }

            if (quarterSection)
            {
                foreach (double angle in new[] { 0, Math.PI / 2 })
                {
                    double o0 = Clip(stock, run.Outer0, angle), o1 = Clip(stock, run.Outer1, angle);
                    var normal = angle == 0 ? new Point3(0, 1, 0) : new Point3(1, 0, 0);
                    var bands = run.Gap ? new[] { (run.Inner0, gi, run.Inner1, gi), (go, o0, go, o1) } : [(run.Inner0, o0, run.Inner1, o1)];
                    // A face cortada passa um pouco do trecho para os dois lados: a emenda com o vizinho (que tem outra altura)
                    // não deixa fresta de pixel (mesma cor e mesmo plano, a sobra não aparece)
                    double pad = 0.2 * length, e0 = z0 - pad, e1 = z1 + pad;
                    double Out(double r0, double r1, double z) => r0 + ((r1 - r0) * (z - z0) / (z1 - z0)); // na mesma reta
                    foreach ((double a0, double b0, double a1, double b1) in bands)
                    {
                        quad(At(Math.Max(0, Out(a0, a1, e0)), angle, e0), At(Out(b0, b1, e0), angle, e0), At(Out(b0, b1, e1), angle, e1),
                            At(Math.Max(0, Out(a0, a1, e1)), angle, e1), normal, LatheSurface.Section, 0);
                        if (edge is not null)
                        {
                            edge(At(b0, angle, z0), At(b1, angle, z1));
                            if (Math.Max(a0, a1) > 0)
                            {
                                edge(At(a0, angle, z0), At(a1, angle, z1));
                            }
                        }
                    }
                }
            }
        }

        // Faces planas (anéis) entre trechos e nas pontas
        for (int r = 0; r <= runs.Count; r++)
        {
            int i = r < runs.Count ? runs[r].A : stock.Slices;
            Run? left = r > 0 ? runs[r - 1] : null, right = r < runs.Count ? runs[r] : null;
            double z = stock.MinZ + i * length;
            if (left is { Gap: true } || right is { Gap: true })
            {
                GapRings(stock, i, start, step, segments, quad, edge is null ? null : (zz, radius) =>
                {
                    if (radius > 0)
                    {
                        Circle(edge, stock, zz, radius, start, step, segments);
                    }
                });
                continue;
            }

            double leftOuter = left is { Empty: false } l ? l.Outer1 : 0, leftInner = left is { Empty: false } l2 ? l2.Inner1 : 0;
            double rightOuter = right is { Empty: false } rr ? rr.Outer0 : 0, rightInner = right is { Empty: false } rr2 ? rr2.Inner0 : 0;
            int n = stock.Slices;
            ReadOnlySpan<float> outer = stock.Outer, inner = stock.Inner;
            ReadOnlySpan<ushort> outerTool = stock.OuterTool, innerTool = stock.InnerTool;
            int leftTool = i > 0 ? SliceTool(stock, i - 1) : 0, rightTool = i < n ? SliceTool(stock, i) : 0;
            int outerRingTool = leftOuter < rightOuter ? (i > 0 && outer[i - 1] > inner[i - 1] ? outerTool[i - 1] : leftTool)
                : (i < n && outer[i] > inner[i] ? outerTool[i] : rightTool);
            int innerRingTool = leftInner > rightInner ? (i > 0 ? innerTool[i - 1] : 0) : (i < n ? innerTool[i] : 0);
            if (leftOuter <= 0 != rightOuter <= 0)
            {
                // CAM-TORNO-PADRAO-01: ponta da peça ao lado de fatia vazia: o anel vai do furo ao contorno (antes um disco tampava o furo)
                bool endLeft = leftOuter > 0;
                Ring(quad, z, endLeft ? leftInner : rightInner, endLeft ? leftOuter : rightOuter, start, step, segments, endLeft ? 1 : -1, stock, outerRingTool);
            }
            else
            {
                Ring(quad, z, Math.Min(leftOuter, rightOuter), Math.Max(leftOuter, rightOuter), start, step, segments, leftOuter > rightOuter ? 1 : -1, stock, outerRingTool);
                Ring(quad, z, Math.Min(leftInner, rightInner), Math.Max(leftInner, rightInner), start, step, segments, leftInner < rightInner ? 1 : -1, stock, innerRingTool);
            }

            if (edge is null)
            {
                continue;
            }

            // Arestas: degrau (anel) dos dois lados, ou dobra do perfil acima do ângulo
            BoundaryEdges(edge, stock, z, leftOuter, rightOuter, Slope(left, outer: true), Slope(right, outer: true), start, step, segments, quarterSection);
            BoundaryEdges(edge, stock, z, leftInner, rightInner, Slope(left, outer: false), Slope(right, outer: false), start, step, segments, quarterSection);
        }
    }

    /// <summary>Divide o perfil em trechos: vão e fatia vazia só juntam fatias iguais; o resto junta o que cabe numa reta.</summary>
    private static List<Run> Runs(TurningStock stock, double tolerance)
    {
        ReadOnlySpan<float> outer = stock.Outer, inner = stock.Inner, gapIn = stock.GapInner, gapOut = stock.GapOuter;
        ReadOnlySpan<ushort> outerTool = stock.OuterTool, innerTool = stock.InnerTool, gapTool = stock.GapTool;
        int n = stock.Slices;
        double maxStep = MaxStepPerSlice * stock.SliceLength;
        float stockLimit = stock.InitialOuter - 1e-4f;
        var runs = new List<Run>();
        int a = 0;
        while (a < n)
        {
            bool empty = outer[a] <= inner[a], gap = !empty && gapOut[a] > gapIn[a];
            int b = a + 1;
            if (empty || gap)
            {
                while (b < n && outer[b] == outer[a] && inner[b] == inner[a] && outerTool[b] == outerTool[a] && innerTool[b] == innerTool[a]
                    && gapIn[b] == gapIn[a] && gapOut[b] == gapOut[a] && gapTool[b] == gapTool[a])
                {
                    b++;
                }

                runs.Add(new Run(a, b, outer[a], outer[a], inner[a], inner[a], empty, gap));
                a = b;
                continue;
            }

            bool exact = true;
            bool onStock = outer[a] >= stockLimit;
            while (b < n && outer[b] > inner[b] && gapOut[b] <= gapIn[b] && outerTool[b] == outerTool[a] && innerTool[b] == innerTool[a]
                && (outer[b] >= stockLimit) == onStock)
            {
                bool same = outer[b] == outer[a] && inner[b] == inner[a];
                if (!(exact && same))
                {
                    if (tolerance <= 0 || Math.Abs(outer[b] - outer[b - 1]) > maxStep || Math.Abs(inner[b] - inner[b - 1]) > maxStep
                        || !Fits(outer, a, b + 1, tolerance) || !Fits(inner, a, b + 1, tolerance))
                    {
                        break;
                    }

                    exact = false;
                }

                b++;
            }

            (double o0, double o1) = Ends(outer, a, b, stock.SliceLength);
            (double i0, double i1) = Ends(inner, a, b, stock.SliceLength);
            runs.Add(new Run(a, b, o0, o1, Math.Max(0, i0), Math.Max(0, i1), Empty: false, Gap: false));
            a = b;
        }

        // Trechos vizinhos que quase se encontram (diferença dentro da tolerância) ficam emendados no meio: sem anel minúsculo
        // nem fresta entre eles. Degrau de verdade (acima da tolerância) continua parede.
        double join = tolerance;
        for (int r = 1; r < runs.Count && join > 0; r++)
        {
            Run left = runs[r - 1], right = runs[r];
            if (left.Empty || left.Gap || right.Empty || right.Gap)
            {
                continue;
            }

            if (Math.Abs(left.Outer1 - right.Outer0) <= join)
            {
                double mid = (left.Outer1 + right.Outer0) / 2;
                left = left with { Outer1 = mid };
                right = right with { Outer0 = mid };
            }

            if (Math.Abs(left.Inner1 - right.Inner0) <= join)
            {
                double mid = (left.Inner1 + right.Inner0) / 2;
                left = left with { Inner1 = mid };
                right = right with { Inner0 = mid };
            }

            runs[r - 1] = left;
            runs[r] = right;
        }

        return runs;
    }

    /// <summary>Os raios das fatias [a, b) ficam a menos de "tolerance" da reta pelo meio da primeira e da última fatia.</summary>
    private static bool Fits(ReadOnlySpan<float> radius, int a, int b, double tolerance)
    {
        int last = b - 1;
        if (last - a < 2)
        {
            return true;
        }

        double r0 = radius[a], slope = (radius[last] - r0) / (last - a);
        for (int k = a + 1; k < last; k++)
        {
            if (Math.Abs(radius[k] - (r0 + (slope * (k - a)))) > tolerance)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Raio nas pontas do trecho [a, b) pela reta do meio da primeira ao meio da última fatia.</summary>
    private static (double Start, double End) Ends(ReadOnlySpan<float> radius, int a, int b, double sliceLength)
    {
        int last = b - 1;
        if (last == a)
        {
            return (radius[a], radius[a]);
        }

        double perSlice = (radius[last] - radius[a]) / (last - a);
        return (radius[a] - (perSlice / 2), radius[last] + (perSlice / 2));
    }

    /// <summary>Inclinação (graus) do raio do trecho; trecho vazio ou ausente = sem inclinação.</summary>
    private static double Slope(Run? run, bool outer)
    {
        if (run is not { Empty: false } r || r.B <= r.A)
        {
            return 0;
        }

        double dr = outer ? r.Outer1 - r.Outer0 : r.Inner1 - r.Inner0;
        return Math.Atan2(dr, r.B - r.A) * 180 / Math.PI; // em fatias: basta para comparar dobras entre trechos
    }

    private static void BoundaryEdges(Action<Point3, Point3> edge, TurningStock stock, double z, double left, double right, double leftSlope, double rightSlope,
        double start, double step, int segments, bool quarterSection)
    {
        if (Math.Abs(left - right) > 1e-6)
        {
            foreach (double radius in new[] { left, right })
            {
                if (radius > 0)
                {
                    Circle(edge, stock, z, radius, start, step, segments);
                }
            }

            if (quarterSection)
            {
                foreach (double angle in new[] { 0, Math.PI / 2 })
                {
                    edge(At(Clip(stock, left, angle), angle, z), At(Clip(stock, right, angle), angle, z));
                }
            }
        }
        else if (left > 0 && Math.Abs(leftSlope - rightSlope) > EdgeAngleDegrees)
        {
            Circle(edge, stock, z, left, start, step, segments);
        }
    }

    private static void Circle(Action<Point3, Point3> edge, TurningStock stock, double z, double radius, double start, double step, int segments)
    {
        for (int k = 0; k < segments; k++)
        {
            double a0 = start + (k * step), a1 = a0 + step;
            edge(At(Clip(stock, radius, a0), a0, z), At(Clip(stock, radius, a1), a1, z));
        }
    }

    private static Point3 At(double radius, double angle, double z) => new(radius * Math.Cos(angle), radius * Math.Sin(angle), z);

    /// <summary>Tronco de cone do raio r0 (em z0) ao r1 (em z1); com "clip", limitado pela barra quadrada ou sextavada.</summary>
    private static void Frustum(Action<Point3, Point3, Point3, Point3, Point3, LatheSurface, int> quad, double z0, double z1, double r0, double r1,
        TurningStock? clip, double start, double step, int segments, LatheSurface surface, int tool, bool outward)
    {
        double dz = Math.Max(z1 - z0, 1e-12);
        double sign = outward ? 1 : -1;
        for (int k = 0; k < segments; k++)
        {
            double a0 = start + (k * step), a1 = a0 + step;
            double r00 = clip is null ? r0 : Clip(clip, r0, a0), r01 = clip is null ? r0 : Clip(clip, r0, a1);
            double r10 = clip is null ? r1 : Clip(clip, r1, a0), r11 = clip is null ? r1 : Clip(clip, r1, a1);
            Point3 p0 = At(r00, a0, z0), p1 = At(r01, a1, z0), p2 = At(r11, a1, z1), p3 = At(r10, a0, z1);

            // Normal: a da corda no plano XY (redonda = radial; face plana do sextavado = a da face), inclinada pelo cone
            double rm0 = (r00 + r01) / 2, rm1 = (r10 + r11) / 2;
            bool farEnd = rm1 > rm0; // a corda da ponta de raio maior (na ponta com raio 0 ela some)
            double cx = farEnd ? p2.X - p3.X : p1.X - p0.X, cy = farEnd ? p2.Y - p3.Y : p1.Y - p0.Y;
            double nx = cy, ny = -cx;
            double len = Math.Sqrt((nx * nx) + (ny * ny));
            double am = a0 + (step / 2);
            (nx, ny) = len < 1e-12 ? (Math.Cos(am), Math.Sin(am)) : (nx / len, ny / len);
            double nz = -(rm1 - rm0) / dz;
            double norm = Math.Sqrt(1 + (nz * nz));
            quad(p0, p1, p2, p3, new Point3(sign * nx / norm, sign * ny / norm, sign * nz / norm), surface, tool);
        }
    }
}
