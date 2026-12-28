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

        if (t.F is { } f)
        {
            parts.Add("F" + f.ToString(Inv)); // BANCO-T-01: no fim, só quando há F (programa sem F sai como antes)
        }

        return string.Join(' ', parts);
    }

    /// <summary>
    /// TORNO-FERR-01: linha da ferramenta de torno, da cópia do trabalho, só com os campos conhecidos, nesta ordem: tipo, código ISO
    /// (sem espaços), Ø (broca), R (raio da ponta), A (ângulo da ponta), L (largura do bedame), DIR/ESQ, REF e SUP.
    /// Ex.: "FERRAMENTA T2 DESBASTE-EXTERNO VNMG160404 R0.4 DIR SUP MVJNR2525M16", "FERRAMENTA T6 BROCA D12 A118",
    /// "FERRAMENTA T3 BEDAME-EXTERNO L3 REF FRENTE". Null quando a cópia não tem nada além do T (trabalho antigo: a linha não sai).
    /// </summary>
    public static string? LatheToolNote(LatheTool t)
    {
        ArgumentNullException.ThrowIfNull(t);
        var parts = new List<string> { "FERRAMENTA", $"T{t.Number}" };
        if (t.Type is { } type)
        {
            parts.Add(BankToolTypes.Code(type).ToUpperInvariant());
        }

        if (Word(t.IsoCode) is { } iso)
        {
            parts.Add(iso);
        }

        if (t.Diameter is > 0 and var d)
        {
            parts.Add("D" + N(d));
        }

        // TORNO-BANCO-01: logo depois do Ø, onde a linha é lida como a da fresa
        if (t.CuttingLength is > 0 and var cut)
        {
            parts.Add("CORTE" + N(cut));
        }

        if (t.NoseRadius is { } r)
        {
            parts.Add("R" + N(r));
        }

        if (t.TipAngle is > 0 and var a)
        {
            parts.Add("A" + N(a));
        }

        if (t.InsertWidth is > 0 and var w)
        {
            parts.Add("L" + N(w));
        }

        if (t.Hand is { } h)
        {
            parts.Add(LatheToolCodes.Note(h));
        }

        if (t.Reference is { } rf)
        {
            parts.Add("REF " + LatheToolCodes.Note(rf));
        }

        if (Word(t.HolderCode) is { } holder)
        {
            parts.Add("SUP " + holder);
        }

        if (t.F is { } f)
        {
            parts.Add("F" + f.ToString(Inv));
        }

        return parts.Count > 2 ? string.Join(' ', parts) : null;
    }

    /// <summary>Texto do banco numa palavra só do cabeçalho: sem espaços, maiúsculo, só letras, números, ponto e hífen.</summary>
    private static string? Word(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        string w = new([.. text.ToUpperInvariant().Where(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-')]);
        return w.Length > 0 ? w : null;
    }

    /// <summary>
    /// TORNO-FERR-01 (achado 3 da T1): barra do torno com a posição da face no referencial do programa: "BRUTO D50 X 90 EM Z1"
    /// (Z da face do lado de fora; a barra vai até Z − comprimento). TORNO-PERFIL-02: tubo "BRUTO D50 X D20 X 90 EM Z1". Null sem barra.
    /// </summary>
    public static string? LatheStockNote(HandoffStock? s) =>
        s is { Kind: HandoffStockKind.Round or HandoffStockKind.Tube, Axis: StockAxis.Z } && s.CommentText() is { } text ? $"{text} EM Z{N(s.Z + s.Height)}" : null;

    /// <summary>
    /// Bruto com a posição no referencial do programa: "BRUTO 70 X 50 X 20 EM X-35 Y-25 Z-20" (prisma: menor canto; redondo e tubo em pé:
    /// centro da base). Sem forma escrita (deitado, STEP): null, como antes.
    /// </summary>
    public static string? StockNote(HandoffStock? s) =>
        s?.CommentText() is { } text ? $"{text} EM X{N(s.X)} Y{N(s.Y)} Z{N(s.Z)}" : null;

    /// <summary>A ferramenta de uma linha "FERRAMENTA T1 TOPO D10 ..."; null quando a linha não é uma.</summary>
    public static HandoffTool? ToolAt(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (ToolRegex().Match(line) is not { Success: true } m || !int.TryParse(m.Groups["t"].Value, NumberStyles.None, Inv, out int number))
        {
            return null;
        }

        var tool = new HandoffTool(number, Num(m, "d") ?? 0, "", 0, 0, 0)
        {
            Type = m.Groups["type"].Success ? m.Groups["type"].Value.ToLowerInvariant() : null,
            CornerRadius = Num(m, "rc"),
            TipAngle = Num(m, "ang"),
            CutLength = Num(m, "corte"),
            F = Num(m, "f") is { } f ? (int)f : null,
        };
        return WithLatheWords(tool, line[(m.Index + m.Length)..]);
    }

    /// <summary>
    /// Pacote montado dos comentários de um programa do CAM (sem arquivo ao lado). Null quando o programa não é do CAM ou não traz nem
    /// ferramenta nem bruto com posição. Torno: o cabeçalho do pós do torno (plano G18).
    /// </summary>
    public static CamHandoff? Read(string program)
    {
        program ??= "";
        // SETUP-PROGRAMA-01: o cabeçalho que o setup do Code escreve tem o mesmo formato
        if (!program.Contains(Signature, StringComparison.Ordinal) && !program.Contains(Setup.ProgramSetupHeader.Marker, StringComparison.Ordinal))
        {
            return null;
        }

        string[] lines = program.Replace("\r\n", "\n").Split('\n');
        var tools = new List<HandoffTool>();
        HandoffStock? stock = null;
        foreach (string raw in lines)
        {
            string line = raw.Trim();
            if (ToolAt(line) is { } tool)
            {
                if (!tools.Any(t => t.Number == tool.Number))
                {
                    tools.Add(tool);
                }
            }
            else if (stock is null && (StockAt(line) ?? LatheStockAt(line)) is { } at)
            {
                stock = at;
            }
        }

        if (tools.Count == 0 && stock is null)
        {
            return null;
        }

        // linhas só de comentário (o cabeçalho) não contam para achar o G18 do começo
        bool lathe = lines.Where(l => !l.TrimStart().StartsWith('(') && !l.TrimStart().StartsWith(';')).Take(8)
            .Any(l => l.Contains(" G18 ", StringComparison.Ordinal));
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

    /// <summary>Barra do torno escrita com "EM Z" (a face): redonda (ou tubo, TORNO-PERFIL-02) no eixo Z, de Z − comprimento até a face. Null sem posição.</summary>
    public static HandoffStock? LatheStockAt(string line)
    {
        if (LatheStockRegex().Match(line) is not { Success: true } m)
        {
            return null;
        }

        double h = D(m.Groups["h"].Value);
        return m.Groups["id"].Success
            ? new HandoffStock(HandoffStockKind.Tube) { Axis = StockAxis.Z, Diameter = D(m.Groups["od"].Value), InnerDiameter = D(m.Groups["id"].Value), Height = h, X = 0, Y = 0, Z = D(m.Groups["z"].Value) - h }
            : new HandoffStock(HandoffStockKind.Round) { Axis = StockAxis.Z, Diameter = D(m.Groups["od"].Value), Height = h, X = 0, Y = 0, Z = D(m.Groups["z"].Value) - h };
    }

    /// <summary>
    /// TORNO-FERR-01: palavras do torno depois das da fresa na linha da ferramenta (R, A, L, DIR/ESQ, REF, SUP e o código ISO).
    /// Palavra que não conhece fica de fora.
    /// </summary>
    private static HandoffTool WithLatheWords(HandoffTool tool, string rest)
    {
        string[] words = rest.Replace(")", " ").Replace(";", " ").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < words.Length; i++)
        {
            string w = words[i];
            string up = w.ToUpperInvariant();
            if (up is "REF" or "SUP" && i + 1 < words.Length)
            {
                string next = words[++i];
                tool = up == "SUP" ? tool with { Holder = next }
                    : LatheToolCodes.ReferenceFromNote(next) is { } r ? tool with { Reference = LatheToolCodes.Code(r) } : tool;
            }
            else if (up.Length > 1 && up[0] == 'F' && int.TryParse(up.AsSpan(1), NumberStyles.None, Inv, out int armario))
            {
                tool = tool with { F = armario };
            }
            else if (LatheToolCodes.HandFromNote(up) is { } h)
            {
                tool = tool with { Hand = LatheToolCodes.Code(h) };
            }
            else if (LatheWordRegex().Match(w) is { Success: true } m)
            {
                double v = D(m.Groups["v"].Value);
                tool = char.ToUpperInvariant(m.Groups["k"].Value[0]) switch
                {
                    'R' => tool with { NoseRadius = v },
                    'A' => tool with { TipAngle = v },
                    _ => tool with { InsertWidth = v },
                };
            }
            else if (tool.IsoCode is null && up.StartsWith("PASTILHA-", StringComparison.Ordinal) && up.Length == 12)
            {
                tool = tool with { IsoCode = up["PASTILHA-".Length..] }; // SETUP-PROGRAMA-01: pastilha das listas (D11)
            }
            else if (tool.IsoCode is null && (IsoRegex().IsMatch(w) || ThreadInsertRegex().IsMatch(w)))
            {
                tool = tool with { IsoCode = up };
            }
        }

        return tool;
    }

    private static double D(string v) => double.Parse(v, Inv);

    private static double? Num(Match m, string group) => m.Groups[group].Success ? D(m.Groups[group].Value) : null;

    private const string Number = @"-?\d+(?:\.\d+)?";

    [GeneratedRegex(@"FERRAMENTA\s+T(?<t>\d+)(?:\s+(?<type>[A-Za-z][A-Za-z\-]*)(?![\w.]))?(?:\s+D(?<d>" + Number + @"))?(?:\s+RC(?<rc>" + Number + @"))?(?:\s+ANG(?<ang>" + Number + @"))?(?:\s+CORTE(?<corte>" + Number + @"))?(?:\s+F(?<f>\d+)\b)?", RegexOptions.IgnoreCase)]
    private static partial Regex ToolRegex();

    [GeneratedRegex(@"BRUTO\s+(?:D(?<od>" + Number + @")\s+X\s+(?:D(?<id>" + Number + @")\s+X\s+)?(?<h>" + Number + @")|(?<w>" + Number + @")\s+X\s+(?<dp>" + Number + @")\s+X\s+(?<ph>" + Number + @"))\s+EM\s+X(?<x>" + Number + @")\s+Y(?<y>" + Number + @")\s+Z(?<z>" + Number + @")", RegexOptions.IgnoreCase)]
    private static partial Regex StockRegex();

    [GeneratedRegex(@"BRUTO\s+D(?<od>" + Number + @")\s+X\s+(?:D(?<id>" + Number + @")\s+X\s+)?(?<h>" + Number + @")\s+EM\s+Z(?<z>" + Number + @")", RegexOptions.IgnoreCase)]
    private static partial Regex LatheStockRegex();

    [GeneratedRegex(@"^(?<k>[RAL])(?<v>" + Number + @")$", RegexOptions.IgnoreCase)]
    private static partial Regex LatheWordRegex();

    /// <summary>Código ISO de pastilha: 4 letras seguidas de números (VNMG160404, DCMT11T308).</summary>
    [GeneratedRegex(@"^[A-Za-z]{4}\d[0-9A-Za-z.]*$")]
    private static partial Regex IsoRegex();

    /// <summary>CODE-ROSCA-01: pastilha de rosca deitada: tamanho e tipo (16ER, 11NR, 16ERAG60).</summary>
    [GeneratedRegex(@"^\d{2}[EeNn][RrLl][0-9A-Za-z.]*$")]
    private static partial Regex ThreadInsertRegex();
}
