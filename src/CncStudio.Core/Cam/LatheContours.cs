using System.Globalization;

namespace CncStudio.Core.Cam;

/// <summary>TORNO-PERFIL-01: os contornos da peça de torno no Trabalho.</summary>
public enum LatheContourKind { Outside, Bore, Face }

/// <summary>Contornos lidos de um desenho (null = não há) e os avisos da leitura.</summary>
public sealed record LatheContourSet(LatheProfile? Outside, LatheProfile? Bore, LatheProfile? Face, IReadOnlyList<string> Warnings);

/// <summary>
/// TORNO-PERFIL-01: separa o desenho do torno em contorno de fora, furo e face (por camada ou pela face da frente da meia seção) e
/// dá nome aos trechos ("Cilindro Ø30", "Cone Ø40 → Ø46"...), como a lista da aba Geometria.
/// </summary>
public static class LatheContours
{
    private const double Eps = 1e-6;
    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
    private static readonly string[] OutsideLayers = ["FORA", "EXTERNO", "PERFIL"];
    private static readonly string[] BoreLayers = ["FURO", "INTERNO"];
    private static readonly string[] FaceLayers = ["FACE"];

    /// <summary>Lê o DXF (em mm pela unidade do cabeçalho). <paramref name="yIsDiameter"/>: o Y do desenho é o diâmetro.</summary>
    public static LatheContourSet? FromDxf(string dxfText, bool yIsDiameter, out string? error) =>
        FromChains(DxfImporter.OpenChainsByLayer(dxfText), yIsDiameter, out error);

    /// <summary>
    /// Camadas FORA/EXTERNO/PERFIL, FURO/INTERNO e FACE têm prioridade (sem diferença de maiúsculas). Sem elas: a cadeia mais longa,
    /// dividida na face da frente quando é uma meia seção (furo, face e contorno de fora); senão, ela inteira é o contorno de fora.
    /// </summary>
    public static LatheContourSet? FromChains(IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyList<Segment2>>> byLayer, bool yIsDiameter, out string? error)
    {
        ArgumentNullException.ThrowIfNull(byLayer);
        error = null;
        var warnings = new List<string>();
        List<Segment2>? outside = null, bore = null, face = null;
        if (byLayer.Keys.Any(k => KindOfLayer(k) is not null))
        {
            foreach (string layer in byLayer.Keys.Where(k => KindOfLayer(k) is null))
            {
                warnings.Add($"Camada {layer} ignorada.");
            }

            List<Segment2>? Pick(LatheContourKind kind)
            {
                var chains = byLayer.Where(kv => KindOfLayer(kv.Key) == kind).SelectMany(kv => kv.Value.Select(c => (kv.Key, Chain: c))).ToList();
                if (chains.Count == 0)
                {
                    return null;
                }

                if (chains.Count > 1)
                {
                    warnings.Add($"Camada {chains[0].Key} com {chains.Count} cadeias: usada a mais longa.");
                }

                return Prepare(chains.OrderByDescending(c => c.Chain.Sum(s => s.Length)).First().Chain, yIsDiameter);
            }

            outside = Pick(LatheContourKind.Outside);
            bore = Pick(LatheContourKind.Bore);
            face = Pick(LatheContourKind.Face);
        }
        else
        {
            IReadOnlyList<Segment2>? longest = byLayer.Values.SelectMany(x => x).OrderByDescending(c => c.Sum(s => s.Length)).FirstOrDefault();
            if (longest is not null)
            {
                List<Segment2> chain = Prepare(longest, yIsDiameter);
                if (SplitHalfSection(chain) is { } split)
                {
                    (outside, face, bore) = split;
                }
                else
                {
                    outside = chain;
                }
            }
        }

        if (outside is null || outside.Count == 0)
        {
            error = "O DXF não tem um perfil aberto (linhas e arcos encadeados). Desenhe só o perfil, sem fechar pelo eixo.";
            return null;
        }

        LatheProfile? Make(List<Segment2>? chain, string what, out string? e)
        {
            e = null;
            if (chain is null || chain.Count == 0)
            {
                return null;
            }

            LatheProfile? p = LatheProfile.From(chain, out string? err);
            if (p is null)
            {
                e = $"{what}: {err}";
            }

            return p;
        }

        LatheProfile? o = Make(outside, "Contorno de fora", out error);
        if (o is null)
        {
            return null;
        }

        LatheProfile? b = Make(bore, "Furo", out error);
        if (error is not null)
        {
            return null;
        }

        LatheProfile? f = Make(face, "Face", out error);
        if (error is not null)
        {
            return null;
        }

        // a face anda do contorno de fora para o furo (raio diminuindo)
        if (f is not null && f.Start.Y < f.End.Y)
        {
            f = new LatheProfile(Reversed(f.Segments));
        }

        return new LatheContourSet(o, b, f, warnings);
    }

    /// <summary>Nome do trecho para a lista da aba Geometria (com acento; nunca vai ao G-code).</summary>
    public static string SegmentName(Segment2 s, LatheContourKind kind)
    {
        double dz = s.End.X - s.Start.X;
        double dr = s.End.Y - s.Start.Y;
        string a = F(2 * s.Start.Y), b = F(2 * s.End.Y);
        if (s.IsArc)
        {
            return $"Raio R{F(s.Radius)}";
        }

        if (Math.Abs(dr) < Eps)
        {
            return $"Cilindro Ø{a}";
        }

        if (Math.Abs(dz) < Eps)
        {
            return $"{(kind == LatheContourKind.Face ? "Face" : "Ombro")} Ø{a} → Ø{b}";
        }

        if (Math.Abs(dz) <= 2 + Eps && Math.Abs(dr) <= 2 + Eps)
        {
            double angle = Math.Round(Math.Atan2(Math.Abs(dr), Math.Abs(dz)) * 180 / Math.PI);
            return $"Chanfro {F(Math.Abs(dz))} × {angle.ToString("0", Br)}°";
        }

        return $"Cone Ø{a} → Ø{b}";
    }

    public static IReadOnlyList<string> SegmentNames(LatheProfile p, LatheContourKind kind)
    {
        ArgumentNullException.ThrowIfNull(p);
        return [.. p.Segments.Select(s => SegmentName(s, kind))];
    }

    /// <summary>Linha da árvore: "Contorno de fora (7 trechos)", "Furo (5 trechos)" ou "Face".</summary>
    public static string TitleOf(LatheContourKind kind, LatheProfile p)
    {
        ArgumentNullException.ThrowIfNull(p);
        string n = p.Segments.Count == 1 ? "1 trecho" : $"{p.Segments.Count} trechos";
        return kind switch
        {
            LatheContourKind.Outside => $"Contorno de fora ({n})",
            LatheContourKind.Bore => $"Furo ({n})",
            _ => "Face",
        };
    }

    private static LatheContourKind? KindOfLayer(string layer)
    {
        string l = layer.Trim().ToUpperInvariant();
        return OutsideLayers.Contains(l) ? LatheContourKind.Outside
            : BoreLayers.Contains(l) ? LatheContourKind.Bore
            : FaceLayers.Contains(l) ? LatheContourKind.Face
            : null;
    }

    /// <summary>Y em diâmetro vira raio; trechos sobre o eixo (raio 0 nas duas pontas) nas pontas da cadeia saem.</summary>
    private static List<Segment2> Prepare(IReadOnlyList<Segment2> chain, bool yIsDiameter)
    {
        var list = chain.Select(s => yIsDiameter
            ? s with { Start = new Point2(s.Start.X, s.Start.Y / 2), End = new Point2(s.End.X, s.End.Y / 2), Center = new Point2(s.Center.X, s.Center.Y / 2) }
            : s).ToList();
        static bool OnAxis(Segment2 s) => !s.IsArc && Math.Abs(s.Start.Y) < Eps && Math.Abs(s.End.Y) < Eps;
        while (list.Count > 0 && OnAxis(list[0]))
        {
            list.RemoveAt(0);
        }

        while (list.Count > 0 && OnAxis(list[^1]))
        {
            list.RemoveAt(list.Count - 1);
        }

        return list;
    }

    /// <summary>
    /// Meia seção numa cadeia só: a face é o trecho entre a primeira e a última reta radial no Z maior (o canal de face fica nela);
    /// o lado que encosta na face com raio maior é o contorno de fora, o outro é o furo (pode faltar).
    /// </summary>
    private static (List<Segment2> Outside, List<Segment2> Face, List<Segment2>? Bore)? SplitHalfSection(List<Segment2> chain)
    {
        double zMax = chain.SelectMany(s => new[] { s.Start.X, s.End.X }).Max();
        bool Radial(Segment2 s) => !s.IsArc && Math.Abs(s.Start.X - zMax) < Eps && Math.Abs(s.End.X - zMax) < Eps && Math.Abs(s.End.Y - s.Start.Y) > Eps;
        int i0 = chain.FindIndex(Radial);
        int i1 = chain.FindLastIndex(Radial);
        if (i0 < 0)
        {
            return null;
        }

        List<Segment2> before = chain.GetRange(0, i0);
        List<Segment2> faceSeg = chain.GetRange(i0, i1 - i0 + 1);
        List<Segment2> after = chain.GetRange(i1 + 1, chain.Count - i1 - 1);
        bool beforeIsOutside = chain[i0].Start.Y > chain[i1].End.Y;
        List<Segment2> outside = beforeIsOutside ? before : after;
        List<Segment2> bore = beforeIsOutside ? after : before;
        if (outside.Count == 0)
        {
            return null;
        }

        // a face anda do contorno de fora para o furo
        List<Segment2> face = beforeIsOutside ? faceSeg : Reversed(faceSeg);
        return (outside, face, bore.Count == 0 ? null : bore);
    }

    private static List<Segment2> Reversed(IReadOnlyList<Segment2> segments) =>
        [.. segments.Reverse().Select(s => s.IsArc ? Segment2.Arc(s.End, s.Start, s.Center, !s.Ccw) : Segment2.Line(s.End, s.Start))];

    private static string F(double v) => v.ToString("0.##", Br);
}
