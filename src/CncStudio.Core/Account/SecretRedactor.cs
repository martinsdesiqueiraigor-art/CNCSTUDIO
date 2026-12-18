using System.Text.RegularExpressions;

namespace CncStudio.Core.Account;

/// <summary>
/// LICENCA-DESK-01: tira tokens e senhas de um texto antes de gravar no registro de erros ou mostrar ao suporte.
/// </summary>
public static partial class SecretRedactor
{
    public const string Mask = "[oculto]";

    public static string Redact(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text;
        }

        text = Jwt().Replace(text, Mask);
        text = Bearer().Replace(text, "Bearer " + Mask);
        text = JsonSecret().Replace(text, m => m.Groups[1].Value + Mask + "\"");
        return text;
    }

    [GeneratedRegex(@"eyJ[A-Za-z0-9_-]{5,}\.[A-Za-z0-9_-]{5,}\.[A-Za-z0-9_-]+")]
    private static partial Regex Jwt();

    [GeneratedRegex(@"Bearer\s+\S+", RegexOptions.IgnoreCase)]
    private static partial Regex Bearer();

    [GeneratedRegex(@"(""(?:access_token|refresh_token|password|apikey)""\s*:\s*"")[^""]*""", RegexOptions.IgnoreCase)]
    private static partial Regex JsonSecret();
}
