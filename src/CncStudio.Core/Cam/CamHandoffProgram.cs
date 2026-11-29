using System.Globalization;
using System.Text.RegularExpressions;

namespace CncStudio.Core.Cam;

/// <summary>
/// CODE-CAM-01: o próprio programa do CAM leva o bruto (com a posição) e as ferramentas (tipo e medidas) em comentários do cabeçalho,
/// para o Code simular com os dados do CAM mesmo sem o pacote <c>.casillas-cam</c> ao lado (programa copiado, levado sozinho num
/// pendrive). Referência: Fusion e Mastercam escrevem a lista de ferramentas no cabeçalho. Nada suposto: dado ausente não sai.
/// </summary>
public static partial class CamHandoffProgram
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Marca do cabeçalho de todo programa do CAM.</summary>
    public const string Signature = "GERADO PELO CASILLAS CAM";

    private static string N(double v) => Math.Round(v, 3).ToString("0.###", Inv);

    /// <summary>"FERRAMENTA T1 TOPO D20 RC1 ANG118 CORTE30": só os campos conhecidos (Ø 0 = torno, sem Ø).</summary>
    public static string ToolNote(HandoffTool t)
    {
        ArgumentNullException.ThrowIfNull(t);
        var parts = new List<string> { "FERRAMENTA", $"T{t.Number}" };
        if (t.Type is { Length: > 0 } type)
        {
            parts.Add(type.ToUpperInvariant());
        }

        if (t.Diameter > 0)
        {
            parts.Add("D" + N(t.Diameter));
        }

        if (t.CornerRadius is > 0 and var rc)
        {
            parts.Add("RC" + N(rc));
        }

        if (t.TipAngle is > 0 and var angle)
        {
            parts.Add("ANG" + N(angle));
        }

        if (t.CutLength is > 0 and var cut)
        {
            parts.Add("CORTE" + N(cut));
        }

        return string.Join(' ', parts);
    }

    /// <summary>
    /// Bruto com a posição no referencial do programa: "BRUTO 70 X 50 X 20 EM X-35 Y-25 Z-20" (prisma: menor canto; redondo e tubo em pé:
    /// centro da base). Sem forma escrita (deitado, STEP): null, como antes.
    /// </summary>
    public static string? StockNote(HandoffStock? s) =>
        s?.CommentText() is { } text ? $"{text} EM X{N(s.X)} Y{N(s.Y)} Z{N(s.Z)}" : null;

    /// <summary>
    /// Pacote montado dos comentários de um programa do CAM (sem arquivo ao lado). Null quando o programa não é do CAM ou não traz nem
    /// ferramenta nem bruto com posição. Torno: o cabeçalho do pós do torno (plano G18).
    /// </summary>
    public static CamHandoff? Read(string program)
    {
        program ??= "";
        if (!program.Contains(Signature, StringComparison.Ordinal))
        {
            return null;
        }

        string[] lines = program.Replace("\r\n", "\n").Split('\n');
        var tools = new List<HandoffTool>();
        HandoffStock? stock = null;
        foreach (string raw in lines)
        {
            string line = raw.Trim();
            if (ToolRegex().Match(line) is { Success: true } m)
            {
                int number = int.Parse(m.Groups["t"].Value, Inv);
                if (tools.Any(t => t.Number == number))
                {
                    continue;
                }

                tools.Add(new HandoffTool(number, Num(m, "d") ?? 0, "", 0, 0, 0)
                {
                    Type = m.Groups["type"].Success ? m.Groups["type"].Value.ToLowerInvariant() : null,
                    CornerRadius = Num(m, "rc"),
                    TipAngle = Num(m, "ang"),
                    CutLength = Num(m, "corte"),
                });
            }
            else if (stock is null && StockAt(line) is { } at)
            {
                stock = at;
            }
        }

        if (tools.Count == 0 && stock is null)
        {
            return null;
        }

        bool lathe = lines.Take(8).Any(l => l.Contains(" G18 ", StringComparison.Ordinal));
        bool siemens = lines.Any(l => l.TrimStart().StartsWith(';')) && !lines.Any(l => l.TrimStart().StartsWith('%'));
        return new CamHandoff(CamHandoff.Hash(program), siemens ? CamDialect.Siemens : CamDialect.Fanuc)
        {
            Machine = lathe ? CamHandoff.Lathe : CamHandoff.Mill,
            Stock = stock,
            Tools = [.. tools.OrderBy(t => t.Number)],
        };
    }

    /// <summary>Bruto escrito com "EM X Y Z" (prisma, redondo ou tubo em pé); null sem posição.</summary>
    public static HandoffStock? StockAt(string line)
    {
        if (StockRegex().Match(line) is not { Success: true } m)
        {
            return null;
        }

        double x = D(m.Groups["x"].Value), y = D(m.Groups["y"].Value), z = D(m.Groups["z"].Value);
        if (m.Groups["od"].Success)
        {
            double od = D(m.Groups["od"].Value);
            return m.Groups["id"].Success
                ? new HandoffStock(HandoffStockKind.Tube) { Diameter = od, InnerDiameter = D(m.Groups["id"].Value), Height = D(m.Groups["h"].Value), X = x, Y = y, Z = z }
                : new HandoffStock(HandoffStockKind.Round) { Diameter = od, Height = D(m.Groups["h"].Value), X = x, Y = y, Z = z };
        }

        return m.Groups["w"].Success
            ? new HandoffStock(HandoffStockKind.Prism) { Width = D(m.Groups["w"].Value), Depth = D(m.Groups["dp"].Value), Height = D(m.Groups["ph"].Value), X = x, Y = y, Z = z }
            : null;
    }

    private static double D(string v) => double.Parse(v, Inv);

    private static double? Num(Match m, string group) => m.Groups[group].Success ? D(m.Groups[group].Value) : null;

    private const string Number = @"-?\d+(?:\.\d+)?";

    [GeneratedRegex(@"FERRAMENTA\s+T(?<t>\d+)(?:\s+(?<type>[A-Za-z][A-Za-z\-]*)(?![\d.]))?(?:\s+D(?<d>" + Number + @"))?(?:\s+RC(?<rc>" + Number + @"))?(?:\s+ANG(?<ang>" + Number + @"))?(?:\s+CORTE(?<corte>" + Number + @"))?", RegexOptions.IgnoreCase)]
    private static partial Regex ToolRegex();

    [GeneratedRegex(@"BRUTO\s+(?:D(?<od>" + Number + @")\s+X\s+(?:D(?<id>" + Number + @")\s+X\s+)?(?<h>" + Number + @")|(?<w>" + Number + @")\s+X\s+(?<dp>" + Number + @")\s+X\s+(?<ph>" + Number + @"))\s+EM\s+X(?<x>" + Number + @")\s+Y(?<y>" + Number + @")\s+Z(?<z>" + Number + @")", RegexOptions.IgnoreCase)]
    private static partial Regex StockRegex();
}
