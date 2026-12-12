namespace CncStudio.Core.Editing;

/// <summary>
/// CODE-EDITAR-01: busca e navegação do Editar (buscar e trocar, troca de ferramenta anterior e próxima).
/// Sem diferenciar maiúscula de minúscula, porque o G-code é em maiúscula.
/// </summary>
public static class EditorNavigation
{
    /// <summary>Posições (início) de cada ocorrência de <paramref name="query"/>, sem sobrepor. Busca vazia não acha nada.</summary>
    public static IReadOnlyList<int> FindAll(string text, string query)
    {
        var found = new List<int>();
        if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(query))
        {
            return found;
        }

        int at = 0;
        while (at <= text.Length - query.Length)
        {
            int index = text.IndexOf(query, at, StringComparison.OrdinalIgnoreCase);
            if (index < 0)
            {
                break;
            }

            found.Add(index);
            at = index + query.Length;
        }

        return found;
    }

    /// <summary>Troca todas as ocorrências (mesma regra do <see cref="FindAll"/>) e diz quantas trocou.</summary>
    public static (string Text, int Count) ReplaceAll(string text, string query, string replacement)
    {
        IReadOnlyList<int> found = FindAll(text, query);
        if (found.Count == 0)
        {
            return (text, 0);
        }

        var sb = new System.Text.StringBuilder(text.Length + found.Count * Math.Max(0, replacement.Length - query.Length));
        int last = 0;
        foreach (int index in found)
        {
            sb.Append(text, last, index - last).Append(replacement);
            last = index + query.Length;
        }

        sb.Append(text, last, text.Length - last);
        return (sb.ToString(), found.Count);
    }

    /// <summary>
    /// Índice da ocorrência a mostrar a partir do cursor: a primeira que começa no cursor ou depois
    /// (para frente) ou a última antes dele (para trás), dando a volta no fim. -1 sem ocorrências.
    /// </summary>
    public static int NextMatch(IReadOnlyList<int> matches, int caret, bool forward)
    {
        if (matches.Count == 0)
        {
            return -1;
        }

        if (forward)
        {
            for (int i = 0; i < matches.Count; i++)
            {
                if (matches[i] >= caret)
                {
                    return i;
                }
            }

            return 0;
        }

        for (int i = matches.Count - 1; i >= 0; i--)
        {
            if (matches[i] < caret)
            {
                return i;
            }
        }

        return matches.Count - 1;
    }

    /// <summary>
    /// Linha da troca de ferramenta seguinte (depois de <paramref name="line"/>) ou anterior (antes dela).
    /// Linhas das trocas em ordem crescente; sem troca nesse sentido devolve null (não dá a volta).
    /// </summary>
    public static int? ToolLine(IReadOnlyList<int> toolLines, int line, bool next)
    {
        if (next)
        {
            foreach (int l in toolLines)
            {
                if (l > line)
                {
                    return l;
                }
            }

            return null;
        }

        for (int i = toolLines.Count - 1; i >= 0; i--)
        {
            if (toolLines[i] < line)
            {
                return toolLines[i];
            }
        }

        return null;
    }

    /// <summary>Qual troca de ferramenta vale na linha (1 = a primeira); 0 antes da primeira troca.</summary>
    public static int ToolIndexAt(IReadOnlyList<int> toolLines, int line)
    {
        int index = 0;
        foreach (int l in toolLines)
        {
            if (l > line)
            {
                break;
            }

            index++;
        }

        return index;
    }

    /// <summary>
    /// A troca de ferramenta vale no primeiro movimento depois do T; o Editar quer a linha do próprio T.
    /// Procura de <paramref name="moveLine"/> para cima (sem passar de <paramref name="floorLine"/>) a última
    /// linha com T seguido de número ou de = fora de comentário; sem achar, fica na linha do movimento. Linhas de 1 em diante.
    /// </summary>
    public static int ToolCallLine(IReadOnlyList<string> lines, int moveLine, int floorLine)
    {
        for (int line = Math.Min(moveLine, lines.Count); line > Math.Max(0, floorLine); line--)
        {
            if (HasToolWord(lines[line - 1]))
            {
                return line;
            }
        }

        return moveLine;
    }

    private static bool HasToolWord(string text)
    {
        int depth = 0;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '(')
            {
                depth++;
            }
            else if (c == ')')
            {
                depth = Math.Max(0, depth - 1);
            }
            else if (depth == 0 && c == ';')
            {
                return false;
            }
            else if (depth == 0 && (c == 'T' || c == 't') && i + 1 < text.Length && (char.IsDigit(text[i + 1]) || text[i + 1] == '=')
                && (i == 0 || !char.IsLetter(text[i - 1])))
            {
                return true;
            }
        }

        return false;
    }
}
