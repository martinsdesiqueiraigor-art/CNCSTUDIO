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

    /// <summary>Texto da linha (sem parênteses nem ";"): A tem centro em Y e Z, B em X e Z.</summary>
    public static string Note(string letter, double horizontal, double z, bool reversed)
    {
        string axis = letter == "B" ? "B" : "A";
        string h = axis == "B" ? "X" : "Y";
        return $"4O EIXO {axis} NA MESA CENTRO {h}{N(horizontal)} Z{N(z)}" + (reversed ? " INVERTIDO" : "");
    }

    /// <summary>Lê a primeira linha "4O EIXO ..." de um comentário do programa; null se não há (ou se a letra não casa com o centro).</summary>
    public static RotaryPartFrame? Read(string program)
    {
        ArgumentNullException.ThrowIfNull(program);
        Match m = NotePattern().Match(program);
        if (!m.Success)
        {
            return null;
        }

        string letter = m.Groups["axis"].Value;
        string h = m.Groups["h"].Value;
        if ((letter == "A") != (h == "Y")
            || !double.TryParse(m.Groups["hv"].Value, NumberStyles.Float, Inv, out double horizontal)
            || !double.TryParse(m.Groups["zv"].Value, NumberStyles.Float, Inv, out double z))
        {
            return null;
        }

        bool reversed = m.Groups["rev"].Success;
        return letter == "B"
            ? new RotaryPartFrame(0, 0, false, horizontal, z, reversed) { HasA = false }
            : new RotaryPartFrame(horizontal, z, reversed, 0, 0, false) { HasB = false };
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
    public static Parsing.ParseDiagnostic SupposedWarning(ToolPath path)
    {
        ArgumentNullException.ThrowIfNull(path);
        int line = 1;
        for (int i = 0; i < path.Moves.Count; i++)
        {
            Execution.RotaryAngles r = path.RotaryAt(i);
            if (Math.Abs(r.A) > 1e-9 || Math.Abs(r.B) > 1e-9)
            {
                line = path.Moves[i].LineNumber;
                break;
            }
        }

        return new Parsing.ParseDiagnostic(line, 0, 0, Parsing.DiagnosticSeverity.Warning,
            "4º eixo: o programa não diz onde fica o centro do eixo (linha \"4O EIXO\" do CAM). A simulação supõe o centro no zero da peça; confira.");
    }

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

    [GeneratedRegex(@"(?m)^[ \t]*(?:\(|;)[ \t]*4O EIXO (?<axis>[AB]) NA MESA CENTRO (?<h>[XY])(?<hv>-?\d+(?:\.\d+)?) Z(?<zv>-?\d+(?:\.\d+)?)(?<rev> INVERTIDO)?")]
    private static partial Regex NotePattern();
}
