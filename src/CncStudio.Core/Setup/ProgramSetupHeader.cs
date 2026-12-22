using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CncStudio.Core.Cam;
using CncStudio.Core.Execution;

namespace CncStudio.Core.Setup;

/// <summary>
/// SETUP-PROGRAMA-01: as ferramentas que o programa chama, para o setup listar sozinho, e o cabeçalho (BRUTO e FERRAMENTA) que o setup
/// escreve no programa, no mesmo formato do CAM (<see cref="CamHandoffProgram"/>), para o programa levar o setup junto.
/// Nada suposto: o tipo só vem do cabeçalho; sem ele, a ferramenta volta sem tipo (o usuário escolhe).
/// </summary>
public static partial class ProgramSetupHeader
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Primeira linha do cabeçalho escrito pelo setup; também faz o programa ser lido como o do CAM.</summary>
    public const string Marker = "SETUP DO CASILLAS CODE - CONFIRA ANTES DE RODAR NA MAQUINA";

    /// <summary>Ferramenta chamada pelo programa. <paramref name="Tool"/> = dados do cabeçalho (null sem cabeçalho ou tipo desconhecido).</summary>
    public sealed record ProgramTool(int Number, SetupTool? Tool, string? Comment);

    /// <summary>
    /// T chamados pelo programa (números e linhas das trocas, 1ª ocorrência) mais os T do cabeçalho, em ordem de número.
    /// </summary>
    public static IReadOnlyList<ProgramTool> Detect(string program, IEnumerable<(int Number, int Line)> used)
    {
        program ??= "";
        string[] lines = program.Replace("\r\n", "\n").Split('\n');
        Dictionary<int, HandoffTool> header = CamHandoffProgram.Read(program)?.Tools.ToDictionary(t => t.Number) ?? [];
        var comments = new Dictionary<int, string?>();
        foreach ((int number, int line) in used)
        {
            if (number > 0 && !comments.ContainsKey(number))
            {
                comments[number] = CallComment(lines, number, line);
            }
        }

        foreach (int number in header.Keys.Where(n => n > 0 && !comments.ContainsKey(n)))
        {
            comments[number] = null;
        }

        return [.. comments.OrderBy(c => c.Key).Select(c => new ProgramTool(c.Key, header.TryGetValue(c.Key, out HandoffTool? h) ? FromHeader(h) : null, c.Value))];
    }

    /// <summary>Ferramenta do setup pela linha FERRAMENTA; só os campos escritos (o resto fica no padrão do modelo e a tela pede).</summary>
    public static SetupTool? FromHeader(HandoffTool h)
    {
        ArgumentNullException.ThrowIfNull(h);
        if (h.Type is not { } code || BankToolTypes.FromCode(code) is not { } type)
        {
            return null;
        }

        // TORNO-BANCO-01: a broca de centro é simulada como broca (o banco a guarda só como cadastro)
        ToolKind? found = type == BankToolType.CenterDrill ? ToolKind.Drill : BankToolTypes.ToToolKind(type);
        if (found is not { } kind)
        {
            return null;
        }

        var tool = new SetupTool { Kind = kind, Number = h.Number, IsoCode = h.IsoCode, HolderCode = h.Holder };
        if (h.Diameter > 0)
        {
            tool.Diameter = h.Diameter;
        }

        if ((tool.IsLathe ? h.NoseRadius : h.CornerRadius) is > 0 and var r)
        {
            tool.CornerRadius = r;
        }

        if (h.TipAngle is > 0 and var a)
        {
            tool.TipAngle = a;
        }

        if (h.CutLength is > 0 and var cut)
        {
            tool.CuttingLength = cut;
        }

        if (h.InsertWidth is > 0 and var w)
        {
            tool.InsertWidth = w;
        }

        return tool;
    }

    /// <summary>Campos que a linha FERRAMENTA trouxe (para a tela não mostrar padrão do modelo como se fosse do programa).</summary>
    public static IReadOnlyList<string> KnownFields(HandoffTool h)
    {
        ArgumentNullException.ThrowIfNull(h);
        var known = new List<string>();
        if (h.Diameter > 0) known.Add(nameof(SetupTool.Diameter));
        if ((h.NoseRadius ?? h.CornerRadius) is > 0) known.Add(nameof(SetupTool.CornerRadius));
        if (h.TipAngle is > 0) known.Add(nameof(SetupTool.TipAngle));
        if (h.CutLength is > 0) known.Add(nameof(SetupTool.CuttingLength));
        if (h.InsertWidth is > 0) known.Add(nameof(SetupTool.InsertWidth));
        return known;
    }

    /// <summary>
    /// Programa com o cabeçalho do setup logo depois do número do programa (%, O…): marca, BRUTO e uma linha por ferramenta. Linhas
    /// só de comentário que o leitor do cabeçalho reconhece (BRUTO … EM, FERRAMENTA T…, a marca) saem antes, então escrever de novo troca.
    /// </summary>
    public static string Write(string program, MachiningSetup setup, MachineKind machine, bool siemens)
    {
        ArgumentNullException.ThrowIfNull(setup);
        program ??= "";
        string newline = program.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        List<string> lines = [.. program.Replace("\r\n", "\n").Split('\n')];
        (string? oldStock, Dictionary<int, string> oldTools) = KeepableLines(lines, machine);
        lines.RemoveAll(IsHeaderLine);
        string C(string text) => siemens ? "; " + text : "(" + text + ")";

        // SETUP-DESK-01 S5: linha antiga que diz o mesmo que a nova fica como estava (o CAM escreve mais: DIR, REF, SUP...)
        var header = new List<string> { C(Marker) };
        if (StockNote(setup.Stock, machine) is { } stock)
        {
            header.Add(oldStock is not null && StockNote(StockOf(oldStock, machine), machine) == stock ? oldStock : C(stock));
        }

        foreach (SetupTool t in setup.Tools.OrderBy(t => t.Number))
        {
            if (ToolNote(t, machine) is { } note)
            {
                header.Add(oldTools.TryGetValue(t.Number, out string? old) && SameTool(old, note, machine) ? old : C(note));
            }
        }

        int at = 0;
        while (at < lines.Count && IsProgramStart(lines[at]))
        {
            at++;
        }

        lines.InsertRange(at, header);
        return string.Join(newline, lines);
    }

    // Linhas BRUTO e FERRAMENTA que já estão no programa (texto original, sem espaço nas pontas), para guardar as que não mudam
    private static (string? Stock, Dictionary<int, string> Tools) KeepableLines(List<string> lines, MachineKind machine)
    {
        string? stock = null;
        var tools = new Dictionary<int, string>();
        foreach (string raw in lines)
        {
            string line = raw.Trim();
            if (!IsHeaderLine(line))
            {
                continue;
            }

            if (ToolLineRegex().IsMatch(line))
            {
                if (CamHandoffProgram.Read(Alone(line))?.Tools is [var only])
                {
                    tools.TryAdd(only.Number, line);
                }
            }
            else if (!line.Contains(Marker, StringComparison.Ordinal))
            {
                stock ??= line;
            }
        }

        return (stock, tools);
    }

    // Bruto que uma linha BRUTO antiga descreve (null se não for desta máquina)
    private static SetupStock? StockOf(string line, MachineKind machine) => ProgramStock.Read(Alone(line), machine, Geometry.Bounds3.Empty);

    // Uma linha só, com a marca do cabeçalho na frente (o leitor só lê programa do CAM ou do setup)
    private static string Alone(string line) => "(" + Marker + ")\n" + line;

    // A linha antiga, lida e escrita de novo, dá a mesma linha nova?
    private static bool SameTool(string oldLine, string note, MachineKind machine) =>
        CamHandoffProgram.Read(Alone(oldLine))?.Tools is [var h] && FromHeader(h) is { } t && ToolNote(t, machine) == note;

    /// <summary>"BRUTO 124 X 94 X 42 EM X-62 Y-47 Z-40"; torno: "BRUTO D50 X 90 EM Z0". Null sem bruto que o cabeçalho descreva.</summary>
    public static string? StockNote(SetupStock? s, MachineKind machine)
    {
        if (s is null || s.IsLying)
        {
            return null;
        }

        HandoffStock? h = s.Kind switch
        {
            SetupStockKind.Prism => new HandoffStock(HandoffStockKind.Prism) { X = s.X, Y = s.Y, Z = s.Z, Width = s.Width, Depth = s.Depth, Height = s.Height },
            SetupStockKind.Round => new HandoffStock(HandoffStockKind.Round) { X = s.X, Y = s.Y, Z = s.Z, Diameter = s.Diameter, Height = s.Height },
            SetupStockKind.Tube when machine != MachineKind.Lathe =>
                new HandoffStock(HandoffStockKind.Tube) { X = s.X, Y = s.Y, Z = s.Z, Diameter = s.Diameter, InnerDiameter = s.InnerDiameter, Height = s.Height },
            _ => null,
        };
        return machine == MachineKind.Lathe ? CamHandoffProgram.LatheStockNote(h) : CamHandoffProgram.StockNote(h);
    }

    /// <summary>Linha FERRAMENTA da ferramenta do setup (torno no formato do CAM do torno; pastilha das listas como PASTILHA-D11).</summary>
    public static string? ToolNote(SetupTool t, MachineKind machine)
    {
        ArgumentNullException.ThrowIfNull(t);
        BankToolType type = BankToolTypes.FromToolKind(t.Kind);
        if (!t.IsLathe && t.Kind != ToolKind.Drill)
        {
            return CamHandoffProgram.ToolNote(new HandoffTool(t.Number, t.Diameter, "", 0, 0, 0)
            {
                Type = BankToolTypes.Code(type),
                CornerRadius = t.Kind == ToolKind.BullNoseEndMill && t.CornerRadius > 0 ? t.CornerRadius : null,
                TipAngle = null,
                CutLength = t.CuttingLength > 0 ? t.CuttingLength : null,
            });
        }

        if (!t.IsLathe)
        {
            return CamHandoffProgram.ToolNote(new HandoffTool(t.Number, t.Diameter, "", 0, 0, 0)
            {
                Type = BankToolTypes.Code(type),
                TipAngle = t.TipAngle > 0 ? t.TipAngle : null,
                // TORNO-BANCO-01: o Setup só salva a broca com o comprimento de corte informado, então ele volta também no torno
                CutLength = t.CuttingLength > 0 ? t.CuttingLength : null,
            });
        }

        bool turning = t.Kind is ToolKind.TurnExternal or ToolKind.TurnInternal;
        bool thread = t.Kind is ToolKind.ThreadExternal or ToolKind.ThreadInternal; // CODE-ROSCA-01: SUP e pastilha (16ER) da rosca
        string? shortIso = turning && Scene.InsertIso.Parse(t.IsoCode) is { } iso && ShortIsoRegex().IsMatch(iso.Code) ? iso.Code : null;
        string? note = CamHandoffProgram.LatheToolNote(new LatheTool(t.Number)
        {
            Type = type,
            IsoCode = (turning && shortIso is null) || (thread && Scene.ThreadHolder.InsertSizeOf(t.IsoCode) is not null) ? t.IsoCode : null,
            NoseRadius = (turning || t.Kind is ToolKind.PartExternal or ToolKind.PartInternal or ToolKind.PartFace) && t.CornerRadius > 0 ? t.CornerRadius : null, // CODE-BEDAME-RAIO-01: R do bedame
            TipAngle = thread && t.TipAngle > 0 ? t.TipAngle : null, // SETUP-DESK-01 S5: o ângulo da rosca (A60) também volta
            InsertWidth = t.Kind is ToolKind.PartExternal or ToolKind.PartInternal or ToolKind.PartFace ? t.InsertWidth : null,
            // SETUP-DESK-01 S5: o suporte do bedame (SUP MGEHR2525-3 do CAM) também volta ao cabeçalho
            HolderCode = turning || thread || t.Kind is ToolKind.PartExternal or ToolKind.PartInternal or ToolKind.PartFace ? t.HolderCode : null,
        });
        return shortIso is null ? note : InsertAfterType(note!, "PASTILHA-" + shortIso);
    }

    // A palavra da pastilha curta vai logo depois do tipo (onde o CAM põe o código ISO)
    private static string InsertAfterType(string note, string word)
    {
        string[] parts = note.Split(' ');
        return string.Join(' ', parts.Take(3).Append(word).Concat(parts.Skip(3)));
    }

    /// <summary>Linha só de comentário que o cabeçalho escreve (marca, BRUTO … EM …, FERRAMENTA T…).</summary>
    private static bool IsHeaderLine(string raw)
    {
        string line = raw.Trim();
        bool comment = line.StartsWith('(') && line.EndsWith(')') || line.StartsWith(';');
        if (!comment)
        {
            return false;
        }

        return line.Contains(Marker, StringComparison.Ordinal)
            || ToolLineRegex().IsMatch(line)
            || CamHandoffProgram.StockAt(line) is not null
            || CamHandoffProgram.LatheStockAt(line) is not null;
    }

    // %, número do programa (O1234, O1234 (NOME), :1234) e linhas vazias do começo
    private static bool IsProgramStart(string raw)
    {
        string line = raw.Trim();
        return line.Length == 0 || line.StartsWith('%') || ProgramNumberRegex().IsMatch(line);
    }

    // Comentário da linha que chama o T (T1, T01, T0101), procurando para trás a partir da linha da troca (a troca fica no 1º movimento)
    private static string? CallComment(string[] lines, int number, int line)
    {
        var call = new Regex(@"(?<![A-Z0-9#])T0*" + number.ToString(Inv) + @"(?:\d\d)?(?!\d)", RegexOptions.IgnoreCase);
        for (int i = Math.Min(line, lines.Length) - 1; i >= 0 && i >= line - 40; i--)
        {
            string code = lines[i].Split('(', ';')[0];
            if (call.IsMatch(code))
            {
                return Comment(lines[i]);
            }
        }

        return null;
    }

    // Texto do comentário da linha (Fanuc entre parênteses, Siemens depois do ";")
    private static string? Comment(string line)
    {
        int open = line.IndexOf('(');
        if (open >= 0)
        {
            int close = line.IndexOf(')', open + 1);
            string text = (close > open ? line[(open + 1)..close] : line[(open + 1)..]).Trim();
            return text.Length > 0 ? text : null;
        }

        int semi = line.IndexOf(';');
        return semi >= 0 && line[(semi + 1)..].Trim() is { Length: > 0 } s ? s : null;
    }

    [GeneratedRegex(@"^[CDKRSTVW]\d{2}$")]
    private static partial Regex ShortIsoRegex();

    [GeneratedRegex(@"FERRAMENTA\s+T\d+", RegexOptions.IgnoreCase)]
    private static partial Regex ToolLineRegex();

    [GeneratedRegex(@"^[O:]\d+")]
    private static partial Regex ProgramNumberRegex();
}
