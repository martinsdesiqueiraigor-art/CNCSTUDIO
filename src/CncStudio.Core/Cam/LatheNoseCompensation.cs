namespace CncStudio.Core.Cam;

/// <summary>
/// Compensação do raio da ponta no torneamento de perfil (TORNO-TNR-01, decisão 5a do Igor). Referência: Fusion, Mastercam e BobCAD.
/// <list type="bullet">
/// <item><see cref="Computer"/>: o CAM desloca o percurso pelo raio da ponta (padrão da operação nova).</item>
/// <item><see cref="Controller"/>: o programa sai com o perfil da peça e G41/G42 só no acabamento (o raio vai no corretor).</item>
/// <item><see cref="None"/>: o programa de antes; cone e arco saem fora da medida (com aviso).</item>
/// </list>
/// </summary>
public enum NoseCompensation
{
    None,
    Computer,
    Controller,
}

/// <summary>Nomes no arquivo e na tela da compensação do raio da ponta.</summary>
public static class NoseCompensations
{
    public static string Code(NoseCompensation c) => c switch
    {
        NoseCompensation.Computer => "computador",
        NoseCompensation.Controller => "comando",
        _ => "nenhuma",
    };

    public static NoseCompensation? From(string code) => code switch
    {
        "computador" => NoseCompensation.Computer,
        "comando" => NoseCompensation.Controller,
        "nenhuma" => NoseCompensation.None,
        _ => null,
    };

    public static string Label(NoseCompensation c) => c switch
    {
        NoseCompensation.Computer => "No computador",
        NoseCompensation.Controller => "No comando",
        _ => "Nenhuma",
    };

    /// <summary>
    /// Linha Info da operação (tela Torno-Operacao): "compensação no computador R0,8 (ponta teórica)", "compensação no comando (G42, R0,4
    /// no corretor)" ou "sem compensação do raio da ponta". O raio e a referência vêm da cópia da ferramenta; o que falta não aparece.
    /// </summary>
    public static string Info(NoseCompensation c, LatheTool tool, bool isInternal)
    {
        ArgumentNullException.ThrowIfNull(tool);
        string r = tool.NoseRadius is { } nr ? "R" + nr.ToString("0.###", System.Globalization.CultureInfo.GetCultureInfo("pt-BR")) : "";
        return c switch
        {
            NoseCompensation.Computer when tool.NoseRadius is null || tool.Reference is null =>
                "compensação no computador: falta o raio da ponta ou a referência da ferramenta (escolha no banco)",
            NoseCompensation.Computer => $"compensação no computador {r} ({LatheToolCodes.Label(tool.Reference!.Value).ToLowerInvariant()})",
            NoseCompensation.Controller => $"compensação no comando ({(isInternal ? "G41" : "G42")}{(r.Length > 0 ? ", " + r : "")} no corretor, só no acabamento)",
            _ => "sem compensação do raio da ponta: cone e arco fora da medida",
        };
    }

    /// <summary>Direção da ponta no corretor do Fanuc: 3 no externo (rumo à placa), 2 no interno.</summary>
    public static int TipDirection(bool isInternal) => isInternal ? 2 : 3;
}

/// <summary>Perfil programado com a compensação no computador; sem perfil, <see cref="Error"/> diz o motivo.</summary>
public sealed record NoseCompensationResult(LatheProfile? Profile, string? Error);

/// <summary>
/// TORNO-TNR-01: compensação do raio da ponta no computador. O centro do raio da ponta anda a R do perfil, do lado de fora do material
/// (externo: raio maior; interno: raio menor), contornando os cantos convexos com arco de raio R e encontrando-se nos côncavos. O
/// programa leva o ponto de referência da ferramenta: o próprio centro, ou a ponta teórica (o centro deslocado de R para a placa e de R
/// para o material no raio: quadrante 3 no externo, 2 no interno). Na ponta teórica, reta paralela ao eixo e face ficam iguais ao
/// perfil; muda cone e arco. Perfil em (Z, raio), como <see cref="LatheProfile"/>.
/// </summary>
public static class LatheNoseCompensation
{
    private const double Eps = 1e-7;

    public static NoseCompensationResult Apply(LatheProfile profile, double noseRadius, bool isInternal, LatheToolReference reference)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (!double.IsFinite(noseRadius) || noseRadius < 0)
        {
            return new NoseCompensationResult(null, "O raio da ponta precisa ser um número maior ou igual a zero.");
        }

        if (reference is not (LatheToolReference.TheoreticalTip or LatheToolReference.NoseCenter))
        {
            return new NoseCompensationResult(null, "Na compensação do raio da ponta a referência da ferramenta é a ponta teórica ou o centro do raio.");
        }

        if (noseRadius < Eps)
        {
            return new NoseCompensationResult(profile, null);
        }

        NoseCompensationResult center = CenterPath(profile, noseRadius, isInternal);
        if (center.Profile is not { } path || reference == LatheToolReference.NoseCenter)
        {
            return center;
        }

        // ponta teórica: R para a placa (Z menor) e R para o material no raio (externo: para dentro; interno: para fora)
        var shift = new Point2(-noseRadius, isInternal ? noseRadius : -noseRadius);
        return new NoseCompensationResult(new LatheProfile([.. path.Segments.Select(s => Shift(s, shift))]), null);
    }

    /// <summary>
    /// Percurso do centro do raio: cada trecho deslocado de R para fora do material; cantos convexos com arco de raio R em volta da
    /// quina; cantos côncavos no encontro dos dois trechos deslocados. A primeira e a última reta se prolongam por R (a ferramenta
    /// entra e sai inteira).
    /// </summary>
    public static NoseCompensationResult CenterPath(LatheProfile profile, double noseRadius, bool isInternal)
    {
        ArgumentNullException.ThrowIfNull(profile);
        // O perfil anda rumo à placa (Z diminuindo); o normal da esquerda aponta para o raio menor. Externo: fora do material = direita.
        double d = isInternal ? noseRadius : -noseRadius;
        IReadOnlyList<Segment2> source = Extended(profile.Segments, noseRadius);
        int n = source.Count;
        var off = new List<Segment2>(n);
        foreach (Segment2 s in source)
        {
            if (s.Start.DistanceTo(s.End) < Eps && !s.IsArc)
            {
                continue;
            }

            if (Contour.OffsetSegment(s, d) is not { } o)
            {
                return new NoseCompensationResult(null,
                    $"A pastilha não entra no arco R{F(s.Radius)} do perfil com raio da ponta R{F(noseRadius)}: use uma ferramenta de raio menor.");
            }

            off.Add(o);
        }

        var original = source.Where(s => s.IsArc || s.Start.DistanceTo(s.End) >= Eps).ToList();
        var joins = new Segment2?[off.Count];
        for (int i = 0; i + 1 < off.Count; i++)
        {
            Point2 pivot = original[i].End;
            Point2 t0 = original[i].EndTangent;
            Point2 t1 = original[i + 1].StartTangent;
            double cross = t0.Cross(t1);
            if (Math.Abs(cross) < 1e-9 && t0.Dot(t1) > 0)
            {
                continue; // tangentes: as pontas deslocadas já se encontram
            }

            if (Math.Abs(cross) < 1e-9 || cross * d < 0)
            {
                // canto convexo (visto da ferramenta): contorna a quina com arco de raio R
                if (off[i].End.DistanceTo(off[i + 1].Start) > Eps)
                {
                    joins[i] = Segment2.Arc(off[i].End, off[i + 1].Start, pivot, ccw: d < 0);
                }

                continue;
            }

            // canto côncavo: os dois trechos deslocados se encontram
            if (Contour.IntersectNear(off[i], off[i + 1], pivot) is not { } x)
            {
                return new NoseCompensationResult(null, $"O raio da ponta R{F(noseRadius)} não cabe num canto do perfil (Z{F(pivot.X)}).");
            }

            off[i] = off[i] with { End = x };
            off[i + 1] = off[i + 1] with { Start = x };
        }

        // cada trecho continua andando no mesmo sentido (senão o raio da ponta comeu o trecho: a pastilha não cabe ali)
        for (int i = 0; i < off.Count; i++)
        {
            Segment2 o = off[i], orig = original[i];
            bool eaten = o.IsArc
                ? o.Length < Eps || Math.Abs(o.Sweep) > Math.Abs(orig.Sweep) + 1e-6
                : o.Start.DistanceTo(o.End) < Eps || (o.End - o.Start).Dot(orig.End - orig.Start) <= 0;
            if (eaten)
            {
                return new NoseCompensationResult(null, $"O raio da ponta R{F(noseRadius)} é grande demais para um trecho do perfil (perto de Z{F(orig.Start.X)}).");
            }
        }

        var result = new List<Segment2>();
        for (int i = 0; i < off.Count; i++)
        {
            result.Add(off[i]);
            if (joins[i] is { } join)
            {
                result.Add(join);
            }
        }

        var points = result.SelectMany(s => s.Sample(0.02)).ToList();
        for (int i = 1; i < points.Count; i++)
        {
            if (points[i].X > points[i - 1].X + 1e-5)
            {
                return new NoseCompensationResult(null, $"Com o raio da ponta R{F(noseRadius)} o percurso volta para trás em Z perto de Z{F(points[i].X)}: o perfil tem um canto que a pastilha não alcança.");
            }

            if (!isInternal && points[i].Y < -1e-9)
            {
                return new NoseCompensationResult(null, "Com o raio da ponta o percurso passa abaixo da linha de centro.");
            }
        }

        return new NoseCompensationResult(new LatheProfile(result), null);
    }

    /// <summary>Prolonga a primeira e a última reta por <paramref name="length"/> (arco nas pontas fica como está).</summary>
    private static IReadOnlyList<Segment2> Extended(IReadOnlyList<Segment2> segments, double length)
    {
        var list = segments.ToList();
        if (list.Count == 0)
        {
            return list;
        }

        if (!list[0].IsArc && list[0].Start.DistanceTo(list[0].End) > Eps)
        {
            Point2 dir = (list[0].End - list[0].Start).Normalized();
            list[0] = list[0] with { Start = list[0].Start - (dir * length) };
        }

        if (!list[^1].IsArc && list[^1].Start.DistanceTo(list[^1].End) > Eps)
        {
            Point2 dir = (list[^1].End - list[^1].Start).Normalized();
            list[^1] = list[^1] with { End = list[^1].End + (dir * length) };
        }

        return list;
    }

    private static Segment2 Shift(Segment2 s, Point2 by) => s with { Start = s.Start + by, End = s.End + by, Center = s.IsArc ? s.Center + by : s.Center };

    private static string F(double v) => v.ToString("0.###", System.Globalization.CultureInfo.GetCultureInfo("pt-BR"));
}
