using System.Globalization;
using CncStudio.Core.Cam;
using CncStudio.Core.Geometry;

namespace CncStudio.Core.Assist;

/// <summary>Sentido do aperto da morsa: os mordentes encostam nas faces do bruto deste eixo.</summary>
public enum ViseAxis { X, Y }

/// <summary>Linha da conferência da morsa. <see cref="Kind"/>: "ok", "pending" (conferir) ou "bad" (não serve).</summary>
public sealed record ViseLine(string Kind, string Text);

/// <summary>Conferência da morsa: o que falta para conferir ou as linhas do resultado (nunca os dois).</summary>
public sealed record ViseReport(IReadOnlyList<string> Missing, IReadOnlyList<ViseLine> Lines);

/// <summary>
/// ASSIST-FIXAR-01: confere as medidas da morsa contra o bruto e o plano: abertura, pega, comprimento do mordente e operações que
/// descem abaixo do topo dele do lado do aperto. Morsa centrada no bruto, com os mordentes encostados. É só medida: não diz que a peça está
/// segura e não olha força, calço, corpo da morsa nem suporte da ferramenta. Só avisa; não trava o Aplicar.
/// </summary>
public static class ViseCheck
{
    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>Passo da varredura do percurso (mm).</summary>
    private const double SampleStep = 0.5;

    private const double Tolerance = 0.01;

    private static string N(double v) => v.ToString("0.##", Br);

    /// <summary>Texto da fixação que vai para o Trabalho (tipo "morsa"), dentro do limite da descrição.</summary>
    public static JobFixture Fixture(ViseEntry vise, ViseAxis axis, double grip)
    {
        string tail = $", aperto em {axis}, pega {N(grip)} mm";
        return new JobFixture("morsa", vise.Name[..Math.Min(vise.Name.Length, JobFixture.MaxDescription - tail.Length)] + tail);
    }

    /// <summary>
    /// <paramref name="depths"/>: profundidades já revisadas (chave de <see cref="PlanReview.DepthsOf"/>). <paramref name="topZ"/>: topo da
    /// peça digitado. Null em qualquer dado = entra em <see cref="ViseReport.Missing"/>; nada é suposto.
    /// </summary>
    public static ViseReport Run(ViseEntry? vise, ViseAxis? axis, double? grip, StockSolid? stock, PlanResult plan, IReadOnlyList<Contour> contours,
        IReadOnlyDictionary<int, double> depths, ReleaseStrategy release, double? topZ)
    {
        int omitted = release == ReleaseStrategy.OmitContour ? PlanReview.ReleaseOperationIndex(plan) : -1;
        List<PlanDepth> groups = [.. PlanReview.DepthsOf(plan).Where(d => !d.OperationIndexes.Contains(omitted))];
        var missing = new List<string>();
        if (vise is null)
        {
            missing.Add("a morsa");
        }

        if (axis is null)
        {
            missing.Add("o sentido do aperto");
        }

        if (grip is not > 0)
        {
            missing.Add("a altura de pega");
        }

        if (stock is null)
        {
            missing.Add("o bruto no Trabalho fresa");
        }
        else if (stock.Kind != StockSolidKind.Box)
        {
            missing.Add("um bruto em bloco no Trabalho fresa (cilindro, tubo e STEP não são conferidos)");
        }

        if (topZ is null)
        {
            missing.Add("o topo da peça, nas alturas Z");
        }

        if (groups.Any(d => !depths.ContainsKey(d.Key)))
        {
            missing.Add("as profundidades das operações");
        }

        if (missing.Count > 0)
        {
            return new ViseReport(missing, []);
        }

        return new ViseReport([], Lines(vise!, axis!.Value, grip!.Value, stock!, plan, contours, groups, depths, topZ!.Value));
    }

    private static List<ViseLine> Lines(ViseEntry vise, ViseAxis axis, double grip, StockSolid stock, PlanResult plan, IReadOnlyList<Contour> contours,
        List<PlanDepth> groups, IReadOnlyDictionary<int, double> depths, double topZ)
    {
        (double across, double along) = axis == ViseAxis.X ? (stock.SizeX, stock.SizeY) : (stock.SizeY, stock.SizeX);
        var lines = new List<ViseLine>();
        bool opens = across <= vise.MaxOpening + 1e-9;
        lines.Add(opens
            ? new ViseLine("ok", $"Abertura: o bruto de {N(across)} mm cabe (máxima {N(vise.MaxOpening)} mm).")
            : new ViseLine("bad", $"Abertura: o bruto de {N(across)} mm não cabe (máxima {N(vise.MaxOpening)} mm)."));
        double jawTop = stock.MinZ + grip;
        string? badGrip = grip > vise.JawHeight + 1e-9 ? $"passa da altura do mordente ({N(vise.JawHeight)} mm)"
            : grip >= stock.SizeZ ? $"cobre a altura toda do bruto ({N(stock.SizeZ)} mm)" : null;
        lines.Add(badGrip is null
            ? new ViseLine("ok", $"Pega: {N(grip)} mm. O topo do mordente fica em Z{N(jawTop)}.")
            : new ViseLine("bad", $"Pega: {N(grip)} mm {badGrip}."));
        if (along > vise.JawLength + 1e-9)
        {
            lines.Add(new ViseLine("pending", $"Comprimento: o bruto de {N(along)} mm sobra para fora do mordente de {N(vise.JawLength)} mm."));
        }

        if (!opens || badGrip is not null)
        {
            return lines;
        }

        bool hit = false;
        foreach (PlanDepth d in groups)
        {
            double depth = depths[d.Key];
            double into = d.OperationIndexes.Max(i => Into(plan.Operations[i], depth, topZ, contours, axis, stock, vise.JawLength, jawTop));
            if (into <= Tolerance)
            {
                continue;
            }

            hit = true;
            double max = topZ - jawTop;
            string outer = d.OperationIndexes.Contains(PlanReview.ReleaseOperationIndex(plan)) ? " ou tire o contorno do plano" : "";
            lines.Add(new ViseLine("pending", $"\"{d.Label}\" entra {N(into)} mm no mordente. "
                + (max > 0 ? $"Digite até {N(Math.Floor((max * 100) + 1e-6) / 100)} mm de profundidade, diminua a pega{outer}." : $"Diminua a pega{outer}.")));
        }

        if (!hit)
        {
            // C5: o degrau de borda aberta passa por fora do bruto e não é visto aqui; sem conferir, não se diz que está livre
            lines.Add(new ViseLine("pending", "Entrada no mordente: não conferida. Confira se a ferramenta passa livre da morsa."));
        }

        return lines;
    }

    /// <summary>Quantos mm a operação desce abaixo do topo do mordente, com a fresa sobre ele; 0 = não encosta.</summary>
    private static double Into(CamOperationSpec op, double depth, double topZ, IReadOnlyList<Contour> contours, ViseAxis axis, StockSolid stock, double jawLength, double jawTop)
    {
        double bottom = topZ - depth;
        if (bottom >= jawTop)
        {
            return 0;
        }

        double radius = op.Tool.Diameter / 2;
        (double lo, double hi, double mid) = axis == ViseAxis.X ? (stock.MinX, stock.MaxX, (stock.MinY + stock.MaxY) / 2) : (stock.MinY, stock.MaxY, (stock.MinX + stock.MaxX) / 2);

        // distância do centro da fresa ao mordente (que vai da face do bruto para fora, no comprimento dele)
        bool Over(double x, double y)
        {
            (double a, double l) = axis == ViseAxis.X ? (x, y) : (y, x);
            double beside = Math.Max(0, Math.Abs(l - mid) - (jawLength / 2));
            double before = Math.Max(0, Math.Min(a - lo, hi - a));
            return Math.Sqrt((beside * beside) + (before * before)) < radius - Tolerance;
        }

        if (op.Kind is JobOpKind.Pocket or JobOpKind.Drilling)
        {
            // corta só dentro do contorno: basta saber se ele chega na face do bruto
            (double x0, double y0, double x1, double y1) = contours[op.ContourIndex].BoundsXY();
            (double min, double max) = axis == ViseAxis.X ? (x0, x1) : (y0, y1);
            return min < lo - Tolerance || max > hi + Tolerance ? jawTop - bottom : 0;
        }

        CamLevels old = op.Levels;
        double shift = topZ - old.TopZ;
        var job = new CamJob();
        job.Contours.AddRange(contours);
        job.Operations.Add(op with { Levels = old with { SafeZ = old.SafeZ + shift, ClearanceZ = old.ClearanceZ + shift, TopZ = topZ, BottomZ = bottom } });
        if (CamJobBuilder.BuildOperations(job, null)[0].Result?.Operation is not { } built)
        {
            return 0; // a operação nem gera: o CAM diz o motivo
        }

        double lowest = jawTop;
        ToolMove? last = null;
        foreach (ToolMove m in built.Moves)
        {
            if (last is { } from && Math.Min(from.Z, m.Z) < lowest)
            {
                foreach ((double x, double y, double z) in Samples(from, m))
                {
                    if (z < lowest && Over(x, y))
                    {
                        lowest = z;
                    }
                }
            }

            last = m;
        }

        return jawTop - lowest;
    }

    private static IEnumerable<(double X, double Y, double Z)> Samples(ToolMove a, ToolMove b)
    {
        if (!b.IsArc)
        {
            double length = a.XY.DistanceTo(b.XY);
            int n = Math.Max(1, (int)Math.Ceiling(length / SampleStep));
            for (int i = 0; i <= n; i++)
            {
                double t = (double)i / n;
                yield return (a.X + ((b.X - a.X) * t), a.Y + ((b.Y - a.Y) * t), a.Z + ((b.Z - a.Z) * t));
            }

            yield break;
        }

        double r = b.Center.DistanceTo(a.XY);
        double start = Math.Atan2(a.Y - b.Center.Y, a.X - b.Center.X);
        double sweep = Math.Atan2(b.Y - b.Center.Y, b.X - b.Center.X) - start;
        if (b.Kind == MoveKind.ArcCcw && sweep <= 1e-9)
        {
            sweep += 2 * Math.PI;
        }
        else if (b.Kind == MoveKind.ArcCw && sweep >= -1e-9)
        {
            sweep -= 2 * Math.PI;
        }

        int steps = Math.Max(1, (int)Math.Ceiling(Math.Abs(sweep) * r / SampleStep));
        for (int i = 0; i <= steps; i++)
        {
            double t = (double)i / steps, angle = start + (sweep * t);
            yield return (b.Center.X + (r * Math.Cos(angle)), b.Center.Y + (r * Math.Sin(angle)), a.Z + ((b.Z - a.Z) * t));
        }
    }
}
