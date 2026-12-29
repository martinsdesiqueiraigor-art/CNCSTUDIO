using System.Globalization;
using System.Text;
using CncStudio.Core.Geometry;

namespace CncStudio.Core.Cam;

/// <summary>
/// Folha de setup do trabalho do CAM (CAM-FOLHA-01): o papel que o operador leva para a máquina, em HTML para imprimir ou salvar em
/// PDF. Só lê o trabalho, o armário e o que a tela já calculou (tempos e Validar); campo sem valor sai "não informado".
/// </summary>
public static partial class CamSetupSheet
{
    public const string NotInformed = "não informado";

    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    private static string N(double v) => v.ToString("0.###", Br);

    /// <summary>Folha da fresa. <paramref name="times"/>: tempo estimado por índice de operação (o que faltar sai sem tempo).</summary>
    public static string Mill(CamJob job, ToolBank? bank, MachineProfile? machine, IReadOnlyDictionary<int, TimeSpan?> times,
        IReadOnlyList<LatheCheckItem> checks, DateTime generated)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(times);
        ArgumentNullException.ThrowIfNull(checks);
        var on = job.Operations.Select((s, i) => (Spec: s, Index: i)).Where(o => o.Spec.Enabled).ToList();

        HandoffStock? stock = HandoffStock.InProgram(job);
        List<(string, string?)> part =
        [
            ("Bruto", StockText(stock)),
            ("Material", null),
            ("Máquina", machine?.Name),
            ("Fixação", job.Fixture is { } f ? CamJobInfo.FixtureTitle(f)["Fixação: ".Length..] : null),
            ("Zero", CamJobInfo.OriginTitle(job)),
            .. CamRotaryCenter.Tilted(job) ? [] : CamRotaryCenter.Axes(job).Select(a => CamRotaryCenter.State(job, a, machine))
                .Select(c => ($"Centro do giro {c.Axis}", (string?)$"{CamRotaryCenter.Text(c)} ({CamRotaryCenter.StateText(c).Text})")),
            .. !job.SideZeros ? [] : Enumerable.Range(1, job.Sides.Count).Select(i => (CamJobSides.Title(job, i), (string?)(CamJobSides.ValueText(job, i) is { } value ? value + ", eixo rotativo igual" : "não calculado"))),
            ("Tempo", Total(on.Select(o => times.GetValueOrDefault(o.Index)))),
        ];

        var tools = new List<string?[]>();
        foreach (CamTool t in on.Select(o => o.Spec.Tool).DistinctBy(t => (t.Number, t.F, t.Name)).OrderBy(t => t.Number))
        {
            BankTool? b = t.F is { } armario ? bank?.Tools.FirstOrDefault(x => x.Number == armario) : null;
            tools.Add(["T" + t.Number, t.F is { } a ? "F" + a : null, Some(t.Name), N(t.Diameter), Opt(b?.CuttingLength), Opt(b?.StickOut), Opt(b?.HolderDiameter)]);
        }

        var ops = on.Select((o, n) => new string?[]
        {
            (n + 1).ToString(Br), o.Spec.Label.Length > 0 ? o.Spec.Label : CamJobInfo.KindName(o.Spec), "T" + o.Spec.Tool.Number,
            N(o.Spec.Tool.SpindleRpm), N(o.Spec.Tool.FeedXY), N(o.Spec.Tool.FeedZ), N(o.Spec.Levels.BottomZ), Time(times.GetValueOrDefault(o.Index)),
        });

        string subtitle = $"Fresa · {job.Dialect} · programa {job.ProgramNumber?.ToString(CultureInfo.InvariantCulture) ?? NotInformed} · {CamJobInfo.WorkOffsetName(job)}";
        return Page(job.Name, subtitle, part, MillDrawing(job),
            ["T", "F", "Ferramenta", "Ø", "Corte", "Balanço", "Ø do porta"], tools,
            ["#", "Operação", "T", "rpm", "Avanço", "Avanço Z", "Fundo Z", "Tempo"], ops, checks, generated);
    }

    /// <summary>"124 × 94 × 42 mm · em X-62 Y-47 Z-40" (bloco) ou "Ø50 × 90 mm · …" (redondo e tubo), no referencial do programa.</summary>
    private static string? StockText(HandoffStock? s)
    {
        if (CamHandoffProgram.StockNote(s) is not { } note)
        {
            return null;
        }

        string text = note["BRUTO ".Length..];
        int at = text.IndexOf(" EM ", StringComparison.Ordinal);
        string size = at < 0 ? text : text[..at];
        return size.Replace("D", "Ø").Replace(" X ", " × ") + " mm" + (at < 0 ? "" : " · em " + text[(at + 4)..]);
    }

    /// <summary>Contornos do desenho vistos de cima, com o zero da peça marcado; sem contorno, sem desenho.</summary>
    private static string MillDrawing(CamJob job)
    {
        if (job.Contours.Count == 0)
        {
            return "";
        }

        var lines = job.Contours.Select(c => c.Segments.SelectMany(s => s.Sample(0.05)).Select(p => (p.X, p.Y)).ToList()).ToList();
        Point3? zero = CamJobZero.Position(job);
        return Drawing(lines, zero is { } z ? (z.X, z.Y) : null, CamJobInfo.WorkOffsetName(job));
    }

    private static string Drawing(IReadOnlyList<List<(double X, double Y)>> lines, (double X, double Y)? zero, string zeroName)
    {
        var all = lines.SelectMany(l => l).Concat(zero is { } z0 ? [z0] : []).ToList();
        double minX = all.Min(p => p.X), maxX = all.Max(p => p.X), minY = all.Min(p => p.Y), maxY = all.Max(p => p.Y);
        double size = Math.Max(Math.Max(maxX - minX, maxY - minY), 1), pad = size * 0.08, mark = size * 0.08;
        if (zero is { } label)
        {
            maxX = Math.Max(maxX, label.X + (mark * 2)); // o nome do zero não pode sair cortado
        }

        string C(double v) => Math.Round(v, 3).ToString(CultureInfo.InvariantCulture);
        var svg = new StringBuilder($"<svg class=\"d\" viewBox=\"{C(minX - pad)} {C(-maxY - pad)} {C(maxX - minX + (2 * pad))} {C(maxY - minY + (2 * pad))}\">");
        foreach (List<(double X, double Y)> line in lines)
        {
            svg.Append("<polyline fill=\"none\" stroke=\"#333\" stroke-width=\"1.2\" vector-effect=\"non-scaling-stroke\" points=\"")
                .AppendJoin(' ', line.Select(p => C(p.X) + "," + C(-p.Y))).Append("\"/>");
        }

        if (zero is { } at)
        {
            double x = at.X, y = -at.Y;
            svg.Append($"<path d=\"M{C(x)} {C(y)}h{C(mark)}M{C(x)} {C(y)}v{C(-mark)}\" stroke=\"#d60\" stroke-width=\"2\" vector-effect=\"non-scaling-stroke\"/>")
                .Append($"<circle cx=\"{C(x)}\" cy=\"{C(y)}\" r=\"{C(mark / 6)}\" fill=\"#d60\"/>")
                .Append($"<text x=\"{C(x + (mark / 5))}\" y=\"{C(y + (mark / 1.5))}\" font-size=\"{C(mark / 1.8)}\" fill=\"#d60\">{Html(zeroName)}</text>");
        }

        return svg.Append("</svg>").ToString();
    }

    // só o que o HTML exige: os acentos ficam como estão (a página é UTF-8)
    private static string Html(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");

    private static string? Some(string s) => s.Length > 0 ? s : null;

    private static string? Opt(double? v) => v is { } x ? N(x) : null;

    private static string Time(TimeSpan? t) => t is not { } v ? "sem tempo"
        : "≈ " + (v.TotalSeconds < 60 ? $"{Math.Max(1, (int)Math.Round(v.TotalSeconds))} s" : $"{(int)v.TotalMinutes} min {v.Seconds:00} s");

    /// <summary>Soma das operações; faltando o tempo de alguma, diz que é parcial (nada inventado).</summary>
    private static string Total(IEnumerable<TimeSpan?> times)
    {
        var list = times.ToList();
        var known = list.OfType<TimeSpan>().ToList();
        return known.Count == 0 ? "sem tempo"
            : Time(known.Aggregate(TimeSpan.Zero, (a, b) => a + b)) + (known.Count < list.Count ? " (parcial: há operação sem tempo)" : " (estimado)");
    }

    private static string Page(string name, string subtitle, IReadOnlyList<(string Label, string? Value)> part, string drawing,
        string[] toolHead, IEnumerable<string?[]> tools, string[] opHead, IEnumerable<string?[]> ops, IReadOnlyList<LatheCheckItem> checks, DateTime generated)
    {
        static string Cell(string? v) => v is null ? $"<td class=\"na\">{NotInformed}</td>" : $"<td>{Html(v)}</td>";

        static void Table(StringBuilder sb, string[] head, IEnumerable<string?[]> rows)
        {
            sb.Append("<table><thead><tr>").Append(string.Concat(head.Select(h => $"<th>{Html(h)}</th>"))).Append("</tr></thead><tbody>");
            foreach (string?[] row in rows)
            {
                sb.Append("<tr>").Append(string.Concat(row.Select(Cell))).Append("</tr>");
            }

            sb.Append("</tbody></table>");
        }

        var sb = new StringBuilder("<!doctype html><html lang=\"pt-BR\"><head><meta charset=\"utf-8\">");
        sb.Append("<title>Folha de setup · ").Append(Html(name)).Append("</title><style>")
            .Append("@page{size:A4;margin:12mm}body{font:12px Arial,sans-serif;color:#111;background:#fff;max-width:186mm;margin:12px auto}")
            .Append("h1{font-size:20px;margin:0}h2{font-size:13px;border-bottom:2px solid #222;margin:14px 0 5px}table{border-collapse:collapse;width:100%}")
            .Append("thead{display:table-header-group}tr{break-inside:avoid}td,th{border:1px solid #bbb;padding:2px 6px;text-align:left}th{background:#eee}")
            .Append(".na{color:#888}.g{display:flex;gap:16px;align-items:flex-start}.g>div{flex:1}.k td:first-child{color:#555;width:80px}")
            .Append(".d{width:70mm;max-height:60mm}.note{color:#666;font-size:10px}</style></head><body>")
            .Append("<h1>Folha de setup · ").Append(Html(name)).Append("</h1><div>").Append(Html(subtitle))
            .Append(" · gerada em ").Append(generated.ToString("dd/MM/yyyy HH:mm", Br)).Append("</div>")
            .Append("<div class=\"g\"><div><h2>Peça, fixação e zero</h2><table class=\"k\">");
        foreach ((string label, string? value) in part)
        {
            sb.Append("<tr><td>").Append(Html(label)).Append("</td>").Append(Cell(value)).Append("</tr>");
        }

        sb.Append("</table></div>").Append(drawing).Append("</div><h2>Ferramentas</h2>");
        Table(sb, toolHead, tools);
        sb.Append("<h2>Operações, na ordem</h2>");
        Table(sb, opHead, ops);
        sb.Append("<h2>Conferência (Validar)</h2>");
        foreach (LatheCheckItem item in checks)
        {
            string icon = item.State switch { LatheCheckState.Ok => "✓", LatheCheckState.Error => "✗", LatheCheckState.Info => "i", _ => "!" };
            sb.Append("<div>").Append(icon).Append(' ').Append(Html(item.Text)).Append("</div>");
        }

        return sb.Append("<p class=\"note\">Simulação é verificação, não garantia. Confira zero, ferramentas e fixação na máquina.</p></body></html>").ToString();
    }
}
