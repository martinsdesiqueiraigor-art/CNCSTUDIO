using System.Globalization;
using CncStudio.Core.Cam;

namespace CncStudio.Core.Assist;

/// <summary>Operação que o Assist sabe tirar do perfil do torno, na ordem de máquina.</summary>
public enum LathePlanKind { Facing, RoughOutside, FinishOutside, CenterDrill, Drill, Inside, FaceGroove, Parting }

/// <summary>Como o furo termina: ponta da broca no perfil, fundo plano ou passante.</summary>
public enum LatheHoleEnd { Cone, Flat, Through }

/// <summary>
/// Uma operação sugerida, só com o que vem da geometria (sem ferramenta nem dado de corte). Só valem os campos do <see cref="Kind"/>.
/// </summary>
public sealed record LathePlanStep(LathePlanKind Kind)
{
    /// <summary>Ø de início: barra (externo, face, sangramento), furo da broca (furo, interno) ou parede de fora (canal de face).</summary>
    public double Diameter { get; init; }

    /// <summary>Canal de face: Ø da parede de dentro.</summary>
    public double InnerDiameter { get; init; }

    public double TopZ { get; init; }

    /// <summary>Fundo: face pronta, fim do furo, fundo do canal ou Z do corte. No furo passante é o fim da peça (a ponta da broca passa dele).</summary>
    public double BottomZ { get; init; }

    public LatheHoleEnd HoleEnd { get; init; }

    /// <summary>Ângulo da ponta desenhada no fundo do furo (graus); null = sem ponta no perfil.</summary>
    public double? TipAngle { get; init; }

    /// <summary>Interno: trechos do furo até a parede da broca.</summary>
    public LatheRegion? Region { get; init; }
}

/// <summary>
/// O que o perfil, a barra e a face do Trabalho torno permitem sugerir. <see cref="Missing"/>: dado do Trabalho que falta (impede aplicar);
/// <see cref="LeftOut"/>: o que a peça tem e o plano não cobre.
/// </summary>
public sealed record LathePlanShape(IReadOnlyList<LathePlanStep> Steps, IReadOnlyList<string> Missing, IReadOnlyList<string> LeftOut);

/// <summary>ASSIST-TORNO-01 S2: operações do torno e a ordem delas, a partir do perfil que já está no CAM. Nada é suposto.</summary>
public static class LathePlanShapes
{
    private const double Eps = 1e-3;
    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>Aviso fixo: o perfil não mostra rosca, e o canal de alívio costuma ficar fora do desenho (decisão do Igor, 22/12).</summary>
    public const string ThreadNote = "Rosca e canal de alívio: o perfil não mostra e o Assist não verifica. Acrescente no CAM, antes do sangramento.";

    public static LathePlanShape Read(LatheJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        var steps = new List<LathePlanStep>();
        var missing = new List<string>();
        var left = new List<string>();
        if (job.Profile is not { Segments.Count: > 0 } outside)
        {
            return new LathePlanShape([], ["Perfil da peça: abra em CAM › Trabalho torno › Preparação."], []);
        }

        if (job.Stock is { Tube: true })
        {
            return new LathePlanShape([], ["Bruto em tubo: o plano do torno só trabalha com barra maciça."], []);
        }

        double? bar = Known(job.Stock?.Diameter, "Ø da barra"), length = Known(job.Stock?.Length, "comprimento da barra"), stockFace = Known(job.Stock?.FaceZ, "Z da face do bruto");
        double face = outside.Start.X, back = outside.End.X, largest = outside.Segments.SelectMany(s => s.Sample(0.01)).Max(p => p.Y) * 2;
        if (bar is { } b && b < largest - Eps)
        {
            missing.Add($"Barra: Ø{N(b)} é menor que a peça (Ø{N(largest)}).");
        }

        if (stockFace is { } f0 && f0 < face - Eps)
        {
            missing.Add($"Barra: a face do bruto (Z{N(f0)}) está atrás da face da peça (Z{N(face)}).");
        }

        if (stockFace is { } f1 && length is { } l1 && f1 - l1 > back + Eps)
        {
            missing.Add($"Barra: acaba em Z{N(f1 - l1)}, antes do fim da peça (Z{N(back)}).");
        }

        if (bar is not { } diameter || length is not { } total || stockFace is not { } top || missing.Count > 0)
        {
            return new LathePlanShape([], missing, []);
        }

        if (top > face + Eps)
        {
            steps.Add(new LathePlanStep(LathePlanKind.Facing) { Diameter = diameter, TopZ = top, BottomZ = face });
        }

        steps.Add(new LathePlanStep(LathePlanKind.RoughOutside) { Diameter = diameter, TopZ = face, BottomZ = back });
        steps.Add(new LathePlanStep(LathePlanKind.FinishOutside) { Diameter = diameter, TopZ = face, BottomZ = back });
        if (job.Bore is { Segments.Count: > 0 } bore)
        {
            AddHole(bore, face, back, steps, left);
        }

        if (job.FaceProfile is { Segments.Count: > 0 } front)
        {
            AddFaceGrooves(front, face, steps, left);
        }

        if (top - total < back - Eps)
        {
            steps.Add(new LathePlanStep(LathePlanKind.Parting) { Diameter = diameter, TopZ = back, BottomZ = back });
        }
        else
        {
            left.Add("Sangramento: a barra acaba no fim da peça, não há o que cortar.");
        }

        left.Add(ThreadNote);
        return new LathePlanShape(steps, [], left);

        double? Known(double? value, string name)
        {
            if (value is null)
            {
                missing.Add($"Barra: {name} (CAM › Trabalho torno › Preparação).");
            }

            return value;
        }
    }

    /// <summary>Furo pela frente: broca no menor Ø (último trecho paralelo ao eixo) e interno nos trechos antes dele.</summary>
    private static void AddHole(LatheProfile bore, double face, double back, List<LathePlanStep> steps, List<string> left)
    {
        IReadOnlyList<Segment2> segs = bore.Segments;
        if (Math.Abs(bore.Start.X - face) > Eps)
        {
            left.Add("Furo: não começa na face da frente; faça no CAM.");
            return;
        }

        List<Point2> points = [.. segs.SelectMany(s => s.Sample(0.01))];
        if (Enumerable.Range(1, points.Count - 1).Any(i => points[i].Y > points[i - 1].Y + Eps || points[i].X > points[i - 1].X + Eps))
        {
            left.Add("Furo: tem rebaixo (abre para dentro); faça no CAM.");
            return;
        }

        int k = segs.Count - 1;
        while (k >= 0 && (segs[k].IsArc || Math.Abs(segs[k].Start.Y - segs[k].End.Y) > Eps || segs[k].Start.X - segs[k].End.X < Eps))
        {
            k--;
        }

        if (k < 0)
        {
            left.Add("Furo: não tem parede reta para a broca; faça no CAM.");
            return;
        }

        double r = segs[k].Start.Y, full = segs[k].End.X;
        var rest = segs.Skip(k + 1).ToList();
        LatheHoleEnd end;
        double? tip = null;
        if (rest.Count == 0 && Math.Abs(full - back) < Eps)
        {
            end = LatheHoleEnd.Through;
        }
        else if (rest is [{ IsArc: false } one] && Math.Abs(one.End.Y) < Eps)
        {
            double height = one.Start.X - one.End.X;
            end = height < Eps ? LatheHoleEnd.Flat : LatheHoleEnd.Cone;
            tip = height < Eps ? null : 2 * Math.Atan(r / height) * 180 / Math.PI;
        }
        else if (rest.Count == 0)
        {
            end = LatheHoleEnd.Flat; // o desenho acaba na parede, sem o fundo
        }
        else
        {
            left.Add("Furo: o fundo não é ponta de broca nem plano; faça no CAM.");
            return;
        }

        double bottom = end == LatheHoleEnd.Cone ? bore.End.X : full;
        var hole = new LathePlanStep(LathePlanKind.Drill) { Diameter = r * 2, TopZ = face, BottomZ = bottom, HoleEnd = end, TipAngle = tip };
        steps.Add(hole with { Kind = LathePlanKind.CenterDrill });
        steps.Add(hole);
        if (end == LatheHoleEnd.Flat)
        {
            left.Add($"Fundo do furo Ø{N(r * 2)}: a broca para com a ponta em Z{N(bottom)} e deixa o cone; o fundo plano fica para o CAM.");
        }

        if (k > 0)
        {
            steps.Add(new LathePlanStep(LathePlanKind.Inside) { Diameter = r * 2, TopZ = face, BottomZ = segs[k - 1].End.X, Region = new LatheRegion(1, k) });
        }
    }

    /// <summary>Canal de face: fundo paralelo à face entre duas paredes paralelas ao eixo.</summary>
    private static void AddFaceGrooves(LatheProfile front, double face, List<LathePlanStep> steps, List<string> left)
    {
        IReadOnlyList<Segment2> s = front.Segments;
        static bool Wall(Segment2 g) => !g.IsArc && Math.Abs(g.Start.Y - g.End.Y) < Eps;
        static bool Flat(Segment2 g) => !g.IsArc && Math.Abs(g.Start.X - g.End.X) < Eps;
        bool AtFace(double z) => Math.Abs(z - face) < Eps;
        var known = new HashSet<int>();
        for (int i = 0; i < s.Count; i++)
        {
            if (Flat(s[i]) && AtFace(s[i].Start.X))
            {
                known.Add(i);
            }
            else if (i > 0 && i + 1 < s.Count && Flat(s[i]) && s[i].Start.X < face - Eps && Wall(s[i - 1]) && AtFace(s[i - 1].Start.X) && Wall(s[i + 1]) && AtFace(s[i + 1].End.X))
            {
                double a = s[i - 1].Start.Y * 2, b = s[i + 1].Start.Y * 2;
                steps.Add(new LathePlanStep(LathePlanKind.FaceGroove) { Diameter = Math.Max(a, b), InnerDiameter = Math.Min(a, b), TopZ = face, BottomZ = s[i].Start.X });
                known.UnionWith([i - 1, i, i + 1]);
            }
        }

        if (known.Count < s.Count)
        {
            left.Add("Face: tem forma que não é canal de paredes retas; faça no CAM.");
        }
    }

    internal static string N(double v) => (Math.Abs(v) < 5e-4 ? 0 : v).ToString("0.###", Br);
}
