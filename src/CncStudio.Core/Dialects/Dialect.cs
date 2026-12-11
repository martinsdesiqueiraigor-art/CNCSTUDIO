namespace CncStudio.Core.Dialects;

/// <summary>Dialetos de G-code suportados.</summary>
public enum Dialect
{
    /// <summary>FANUC (ISO): comentários entre parênteses, programa "O1234".</summary>
    Fanuc,

    /// <summary>Siemens Sinumerik: comentários com ";", endereços com "=", ciclos CYCLExx.</summary>
    Siemens,

    /// <summary>MCS série 500 (torno): blocos ":POS L XA.. ZA..", "CYC CALL n", "LBS SET n"; aceita ISO misturado.</summary>
    Mcs,
}

/// <summary>Detecção simples de dialeto. No protótipo, apenas pela extensão do arquivo.</summary>
public static class DialectDetector
{
    /// <summary>
    /// Retorna o dialeto provável a partir da extensão.
    /// .mpf (programa principal) e .spf (subprograma) são Siemens; o resto é tratado como Fanuc.
    /// </summary>
    public static Dialect FromFileName(string fileName)
    {
        string extension = Path.GetExtension(fileName).ToLowerInvariant();
        return extension switch
        {
            ".mpf" or ".spf" => Dialect.Siemens,
            _ => Dialect.Fanuc,
        };
    }

    /// <summary>
    /// Pela extensão e, se não for Siemens, pelo texto: programa com pelo menos 2 blocos nativos do MCS
    /// (CYC CALL, POS, LBS SET, POL) é MCS.
    /// </summary>
    public static Dialect Detect(string fileName, string text)
    {
        Dialect byName = FromFileName(fileName);
        return byName == Dialect.Siemens ? byName : (LooksLikeMcs(text) ? Dialect.Mcs : byName);
    }

    /// <summary>MCS-01: o texto tem pelo menos 2 blocos nativos do MCS.</summary>
    public static bool LooksLikeMcs(string text)
    {
        int hits = 0;
        using var reader = new StringReader(text);
        string? line;
        int read = 0;
        while ((line = reader.ReadLine()) != null && read++ < 400)
        {
            string s = line.TrimStart().TrimStart(':').TrimStart().ToUpperInvariant();
            int k = 0;
            while (k < s.Length && char.IsDigit(s[k]))
            {
                k++;
            }

            if (k > 0 && k < s.Length && s[k] == '.')
            {
                s = s[(k + 1)..];
            }

            if (s.StartsWith("CYC CALL", StringComparison.Ordinal) || s.StartsWith("CYC CL", StringComparison.Ordinal)
                || s.StartsWith("POS ", StringComparison.Ordinal) || s.StartsWith("POL ", StringComparison.Ordinal)
                || s.StartsWith("LBS S", StringComparison.Ordinal))
            {
                if (++hits >= 2)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
