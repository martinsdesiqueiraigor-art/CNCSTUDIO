namespace CncStudio.Core.Dialects;

/// <summary>Tipos de trecho de uma linha MCS, para as cores do editor.</summary>
public enum McsSyntaxKind
{
    /// <summary>":" do início do bloco.</summary>
    Separator,

    /// <summary>Número de bloco ":0009." e cabeçalho "%0.103".</summary>
    BlockNumber,

    /// <summary>Comandos: POS, L, POL, CYC CALL 24, LBS SET 1, RND, CHF, G.</summary>
    Command,

    /// <summary>Eixos e valores: XA 19.000, Z 1, X-1.</summary>
    Value,

    /// <summary>Avanço e rotação: F0.2, F0, S2500.</summary>
    FeedSpeed,

    /// <summary>Funções M.</summary>
    Misc,

    /// <summary>Ferramenta e corretor: T1, D1.</summary>
    Tool,

    /// <summary>Nome de parâmetro na linha do ciclo: INCR, SOBREMX, V.CORTE.</summary>
    ParameterName,
}

/// <summary>Um trecho colorido da linha (coluna base 0).</summary>
public readonly record struct McsSyntaxSpan(McsSyntaxKind Kind, int Column, int Length);

/// <summary>
/// Separa uma linha do MCS série 500 em trechos só para pintar o editor.
/// Não valida nada: a tradução e os avisos ficam no <see cref="McsTranslator"/>.
/// Linha com ":" ou que começa por comando é bloco; as outras são parâmetros de ciclo.
/// </summary>
public static class McsSyntax
{
    /// <summary>Trechos da linha (lista nova).</summary>
    public static List<McsSyntaxSpan> Classify(string line)
    {
        var spans = new List<McsSyntaxSpan>();
        Classify(line, spans);
        return spans;
    }

    /// <summary>Trechos da linha, reaproveitando "output" (é limpa antes).</summary>
    public static void Classify(string line, List<McsSyntaxSpan> output)
    {
        output.Clear();
        int n = line.Length;
        int i = SkipSpaces(line, 0);
        if (i >= n)
        {
            return;
        }

        if (line[i] == '%')
        {
            output.Add(new McsSyntaxSpan(McsSyntaxKind.BlockNumber, i, n - i));
            return;
        }

        bool block = line[i] == ':';
        if (block)
        {
            output.Add(new McsSyntaxSpan(McsSyntaxKind.Separator, i, 1));
            i = SkipSpaces(line, i + 1);

            // ":0009.CYC CALL 24": número de bloco com ponto
            int k = i;
            while (k < n && char.IsAsciiDigit(line[k]))
            {
                k++;
            }

            if (k > i && k + 1 < n && line[k] == '.' && char.IsLetter(line[k + 1]))
            {
                output.Add(new McsSyntaxSpan(McsSyntaxKind.BlockNumber, i, k + 1 - i));
                i = k + 1;
            }
        }
        else
        {
            block = StartsWithCommand(line, i);
        }

        McsSyntaxKind previous = McsSyntaxKind.Command;
        while (i < n)
        {
            i = SkipSpaces(line, i);
            if (i >= n)
            {
                break;
            }

            int start = i;
            while (i < n && !char.IsWhiteSpace(line[i]))
            {
                i++;
            }

            string word = line[start..i].ToUpperInvariant();
            McsSyntaxKind kind = block ? BlockWord(word, previous) : ParameterWord(word);
            output.Add(new McsSyntaxSpan(kind, start, i - start));
            previous = kind;
        }
    }

    private static McsSyntaxKind ParameterWord(string word) =>
        IsNumber(word) ? McsSyntaxKind.Value : McsSyntaxKind.ParameterName;

    private static McsSyntaxKind BlockWord(string word, McsSyntaxKind previous)
    {
        // Número solto segue a palavra de antes: "CYC CALL 24", "XA 19.000", "Z 1"
        if (IsNumber(word))
        {
            return previous is McsSyntaxKind.Command or McsSyntaxKind.Value or McsSyntaxKind.FeedSpeed
                or McsSyntaxKind.Misc or McsSyntaxKind.Tool
                ? previous
                : McsSyntaxKind.Value;
        }

        char first = word[0];
        string rest = word[1..];
        bool numberAfter = rest.Length > 0 && (IsNumber(rest) || rest == "O"); // "FO" (letra O) = F0 digitado errado
        switch (first)
        {
            case 'G' when numberAfter:
                return McsSyntaxKind.Command;
            case 'M' when numberAfter:
                return McsSyntaxKind.Misc;
            case 'F' or 'S' when numberAfter || rest.Length == 0:
                return McsSyntaxKind.FeedSpeed;
            case 'T' or 'D' when numberAfter:
                return McsSyntaxKind.Tool;
        }

        // Eixos: X, Z, XA, ZI, X-1, ZA150, I, K, R...
        string letters = word.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9', '.', '-', '+');
        if (letters is "X" or "Z" or "XA" or "ZA" or "XI" or "ZI" or "A" or "I" or "K" or "R" or "U" or "W" or "P" or "Q")
        {
            return McsSyntaxKind.Value;
        }

        return McsSyntaxKind.Command;
    }

    private static bool StartsWithCommand(string line, int i)
    {
        string u = line[i..].ToUpperInvariant();
        return u.StartsWith("POS", StringComparison.Ordinal) || u.StartsWith("POL", StringComparison.Ordinal)
            || u.StartsWith("CYC", StringComparison.Ordinal) || u.StartsWith("LB", StringComparison.Ordinal)
            || u.StartsWith("RND", StringComparison.Ordinal) || u.StartsWith("CHF", StringComparison.Ordinal)
            || (u.Length > 1 && u[0] is 'G' or 'M' or 'T' or 'F' or 'S' && (char.IsAsciiDigit(u[1]) || u[1] is ' ' or '.'));
    }

    private static bool IsNumber(string s) =>
        s.Length > 0 && double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _);

    private static int SkipSpaces(string line, int i)
    {
        while (i < line.Length && char.IsWhiteSpace(line[i]))
        {
            i++;
        }

        return i;
    }
}
