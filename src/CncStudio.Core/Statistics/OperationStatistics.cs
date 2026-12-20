using CncStudio.Core.Execution;
using CncStudio.Core.Trajectory;

namespace CncStudio.Core.Statistics;

/// <summary>Tempo de uma operação do programa, delimitada pelos comentários de linha inteira.</summary>
/// <param name="Name">Texto do comentário (sem os parênteses ou o ponto e vírgula), como o programador escreveu.</param>
/// <param name="Line">Linha do comentário (1 = primeira linha do programa).</param>
/// <param name="Tool">Ferramenta do primeiro movimento da operação (0 = a operação não tem movimento).</param>
public sealed record OperationStatistics(string Name, int Line, int Tool, TimeSpan Time);

/// <summary>
/// DESK-ESTAT-01: tempo por operação. Cada comentário de linha inteira depois do primeiro movimento abre uma operação, que vai
/// até o próximo comentário. Nada é suposto: sem comentário, não há operação; comentário sem movimento aparece com 0:00.
/// O tempo usa a mesma conta de <see cref="ProgramStatistics"/> (corte = comprimento / avanço, rápido = comprimento / rápido, esperas).
/// </summary>
public static class OperationTimes
{
    /// <summary>Operações do programa (na ordem das linhas). Lista vazia se não há movimento ou comentário.</summary>
    public static IReadOnlyList<OperationStatistics> Compute(string programText, ToolPath path, double rapidRate)
    {
        ArgumentNullException.ThrowIfNull(programText);
        ArgumentNullException.ThrowIfNull(path);
        if (!(rapidRate > 0))
        {
            throw new ArgumentOutOfRangeException(nameof(rapidRate), "A velocidade de rápido deve ser maior que zero.");
        }

        if (path.Moves.Count == 0)
        {
            return [];
        }

        // Âncora: a primeira chamada de ferramenta (T) ou, sem ela, o primeiro movimento. Os comentários do cabeçalho (bruto,
        // ferramentas, zero) ficam antes dela e não são operação; entra só o comentário mais próximo acima da âncora (o do
        // primeiro "FACEAR", "DESBASTE"...) e todos os de depois.
        string[] lines = programText.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        int anchor = path.Moves.Min(m => m.LineNumber);
        for (int i = 0; i < lines.Length && i + 1 < anchor; i++)
        {
            if (CommentName(lines[i]) is null && HasToolCall(lines[i]))
            {
                anchor = i + 1;
                break;
            }
        }

        int begin = anchor - 1;
        for (int i = anchor - 2; i >= 0; i--)
        {
            if (CommentName(lines[i]) is not null)
            {
                begin = i;
                break;
            }
        }

        var starts = new List<(string Name, int Line)>();
        for (int i = Math.Max(0, begin); i < lines.Length; i++)
        {
            string? name = CommentName(lines[i]);
            if (name is not null)
            {
                starts.Add((name, i + 1));
            }
        }

        if (starts.Count == 0)
        {
            return [];
        }

        var seconds = new double[starts.Count];
        var tools = new int[starts.Count];
        int Index(int line)
        {
            int lo = 0, hi = starts.Count - 1, found = -1;
            while (lo <= hi)
            {
                int mid = (lo + hi) / 2;
                if (starts[mid].Line <= line) { found = mid; lo = mid + 1; }
                else hi = mid - 1;
            }

            return found;
        }

        foreach (Move move in path.Moves)
        {
            int op = Index(move.LineNumber);
            if (op < 0)
            {
                continue; // antes do primeiro comentário: não é de nenhuma operação
            }

            if (tools[op] == 0 && move.Tool != 0)
            {
                tools[op] = move.Tool;
            }

            double length = move.Length;
            if (move.IsRapid)
            {
                seconds[op] += length / rapidRate * 60;
            }
            else if (move.Feed > 0)
            {
                seconds[op] += length / move.Feed * 60;
            }
        }

        foreach (ProgramDwell dwell in path.Dwells)
        {
            int op = Index(dwell.LineNumber);
            if (op >= 0)
            {
                seconds[op] += dwell.Seconds;
            }
        }

        var result = new List<OperationStatistics>(starts.Count);
        for (int i = 0; i < starts.Count; i++)
        {
            result.Add(new OperationStatistics(starts[i].Name, starts[i].Line, tools[i], TimeSpan.FromSeconds(seconds[i])));
        }

        return result;
    }

    /// <summary>Linha de código (fora de comentário entre parênteses ou depois de ";") com uma palavra T seguida de número.</summary>
    private static bool HasToolCall(string line)
    {
        int semicolon = line.IndexOf(';');
        string code = semicolon >= 0 ? line[..semicolon] : line;
        int depth = 0;
        for (int i = 0; i < code.Length; i++)
        {
            char c = code[i];
            if (c == '(') depth++;
            else if (c == ')') depth = Math.Max(0, depth - 1);
            else if (depth == 0 && (c == 'T' || c == 't') && i + 1 < code.Length && char.IsDigit(code[i + 1])
                     && (i == 0 || !char.IsLetter(code[i - 1])))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Texto do comentário quando a linha inteira é comentário "(...)" (Fanuc) ou ";..." (Siemens/MCS); senão null.</summary>
    internal static string? CommentName(string line)
    {
        string text = line.Trim();
        if (text.Length == 0)
        {
            return null;
        }

        string inner;
        if (text[0] == '(' && text[^1] == ')' && text.IndexOf(')') == text.Length - 1)
        {
            inner = text[1..^1];
        }
        else if (text[0] == ';')
        {
            inner = text[1..];
        }
        else
        {
            return null;
        }

        inner = inner.Trim();
        return inner.Length == 0 ? null : inner;
    }
}
