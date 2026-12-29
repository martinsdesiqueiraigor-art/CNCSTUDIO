using System.Globalization;
using System.Text.RegularExpressions;
using CncStudio.Core.Trajectory;

namespace CncStudio.Core.Scene;

/// <summary>
/// CODE-4EIXO-01: o programa leva, num comentário do cabeçalho, onde fica o centro do 4º eixo na mesa
/// ("4O EIXO B NA MESA CENTRO X0 Z-20 INVERTIDO"), para o Code desfazer o giro da mesa ao reabrir o arquivo salvo
/// (antes a informação só existia no formulário do CAM, na hora de gerar). Programa sem a linha, mas com A/B girados:
/// <see cref="Supposed"/> põe o centro no zero da peça e quem chama avisa que é suposição.
/// </summary>
public static partial class RotaryProgramHeader
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static string N(double v) => Math.Round(v, 3).ToString("0.###", Inv);

    /// <summary>
    /// Texto da linha (sem parênteses nem ";"): A tem centro em Y e Z, B em X e Z, C (giratório do 3+2) em X e Y.
    /// <paramref name="horizontal"/> e <paramref name="z"/> são as duas medidas do centro, nessa ordem.
    /// </summary>
    public static string Note(string letter, double horizontal, double z, bool reversed)
    {
        (string axis, string h, string v) = letter switch { "B" => ("B", "X", "Z"), "C" => ("C", "X", "Y"), _ => ("A", "Y", "Z") };
        return $"4O EIXO {axis} NA MESA CENTRO {h}{N(horizontal)} {v}{N(z)}" + (reversed ? " INVERTIDO" : "");
    }

    /// <summary>SIM-UNICA-01: uma linha para cada eixo da mesa que as operações usam, com o centro do perfil; vazio = nada gira.</summary>
    /// <param name="confirmed">Eixos com o centro confirmado no trabalho (lote B2): a linha diz isso, e o Code não estranha um perfil diferente.</param>
    public static IReadOnlyList<string> Notes(IReadOnlyList<Cam.CamOperation> operations, Cam.MachineProfile? machine, IReadOnlyList<string>? confirmed = null)
    {
        ArgumentNullException.ThrowIfNull(operations);
        HashSet<string> used = [.. operations.SelectMany(o => o.Moves.Select(m => m.RotaryLetter).Append(o.Drill?.RotaryLetter).Append(o.Drill?.RotaryLetter2)).OfType<string>()];
        return [.. (machine?.Axes ?? []).Where(a => a.Carrier == Cam.RotaryCarrier.Table && used.Contains(a.Letter) && a.Letter is "A" or "B" or "C")
            .Select(a => Note(a.Letter, a.Letter == "A" ? a.PivotY : a.PivotX, a.Letter == "C" ? a.PivotY : a.PivotZ, a.Reversed) + (confirmed?.Contains(a.Letter) == true ? " CONFIRMADO" : ""))];
    }

    /// <summary>A linha do eixo diz que o centro foi confirmado no trabalho.</summary>
    internal static bool Confirmed(string program, string letter) =>
        NotePattern().Matches(program).FirstOrDefault(m => m.Groups["axis"].Value == letter)?.Groups["ok"].Success == true;

    /// <summary>Lê as linhas "4O EIXO ..." dos comentários do programa, uma por eixo; null se não há (ou se uma letra não casa com o centro).</summary>
    public static RotaryPartFrame? Read(string program)
    {
        ArgumentNullException.ThrowIfNull(program);
        RotaryPartFrame? frame = null;
        foreach (Match m in NotePattern().Matches(program))
        {
            string letter = m.Groups["axis"].Value;
            (string h, string v) = letter switch { "A" => ("Y", "Z"), "B" => ("X", "Z"), _ => ("X", "Y") };
            if (m.Groups["h"].Value != h || m.Groups["v"].Value != v
                || !double.TryParse(m.Groups["hv"].Value, NumberStyles.Float, Inv, out double first)
                || !double.TryParse(m.Groups["vv"].Value, NumberStyles.Float, Inv, out double second))
            {
                return null;
            }

            frame ??= new RotaryPartFrame(0, 0, false, 0, 0, false) { HasA = false, HasB = false };
            bool reversed = m.Groups["rev"].Success;
            // eixo repetido: vale a primeira linha dele
            frame = letter switch
            {
                "A" when !frame.HasA => frame with { HasA = true, AY = first, AZ = second, AReversed = reversed },
                "B" when !frame.HasB => frame with { HasB = true, BX = first, BZ = second, BReversed = reversed },
                "C" when !frame.HasC => frame with { HasC = true, CX = first, CY = second, CReversed = reversed },
                _ => frame,
            };
        }

        return frame;
    }

    /// <summary>
    /// Sem linha no programa: se A ou B giram (fresa), centro no zero da peça, sentido normal. Null se nada gira em A/B
    /// (C sozinho não conta: sem perfil de máquina não há como saber se está na mesa).
    /// </summary>
    public static RotaryPartFrame? Supposed(ToolPath path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (path.Machine != Execution.MachineKind.Mill)
        {
            return null;
        }

        bool a = path.Modals.Any(m => Math.Abs(m.Rotary.A) > 1e-9);
        bool b = path.Modals.Any(m => Math.Abs(m.Rotary.B) > 1e-9);
        return a || b ? new RotaryPartFrame(0, 0, false, 0, 0, false) { HasA = a, HasB = b } : null;
    }

    /// <summary>Aviso de que o centro do eixo foi suposto, na primeira linha que gira A ou B (linha 1 se não achar).</summary>
    public static Parsing.ParseDiagnostic SupposedWarning(ToolPath path) => Warning(path, SupposedText);

    /// <summary>Aviso sobre o centro do eixo, na primeira linha que gira a peça.</summary>
    internal static Parsing.ParseDiagnostic Warning(ToolPath path, string text) => new(FirstTurn(path), 0, 0, Parsing.DiagnosticSeverity.Warning, text);

    private static int FirstTurn(ToolPath path)
    {
        ArgumentNullException.ThrowIfNull(path);
        int line = 1;
        for (int i = 0; i < path.Moves.Count; i++)
        {
            Execution.RotaryAngles r = path.RotaryAt(i);
            if (r.IsRotated)
            {
                line = path.Moves[i].LineNumber;
                break;
            }
        }

        return line;
    }

    internal const string SupposedText = "4º eixo: o programa não diz onde fica o centro do eixo (linha \"4O EIXO\" do CAM). A simulação supõe o centro no zero da peça; confira.";

    /// <summary>Põe a linha logo depois da marca "GERADO PELO CASILLAS CAM" (no começo, se não houver), no estilo de comentário do comando.</summary>
    public static string Insert(string program, string note, bool fanuc)
    {
        ArgumentNullException.ThrowIfNull(program);
        string newline = program.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        string line = fanuc ? $"({note})" : $"; {note}";
        int mark = program.IndexOf(Cam.CamHandoffProgram.Signature, StringComparison.Ordinal);
        if (mark < 0)
        {
            return line + newline + program;
        }

        int end = program.IndexOf('\n', mark);
        return end < 0 ? program + newline + line : program.Insert(end + 1, line + newline);
    }

    [GeneratedRegex(@"(?m)^[ \t]*(?:\(|;)[ \t]*4O EIXO (?<axis>[ABC]) NA MESA CENTRO (?<h>[XY])(?<hv>-?\d+(?:\.\d+)?) (?<v>[YZ])(?<vv>-?\d+(?:\.\d+)?)(?<rev> INVERTIDO)?(?<ok> CONFIRMADO)?")]
    private static partial Regex NotePattern();
}
