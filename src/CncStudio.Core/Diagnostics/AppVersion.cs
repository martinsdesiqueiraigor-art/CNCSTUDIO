namespace CncStudio.Core.Diagnostics;

/// <summary>
/// DESK-ERROS-01: versão do programa lida de uma fonte só (a InformationalVersion do executável, montada no build a partir de
/// <c>CasillasVersion</c> do Directory.Build.props). Formatos aceitos: <c>1.3.0</c> (build local), <c>1.3.0+412.703f369</c> (CI)
/// e <c>1.3.0-previa.17+17.703f369</c> (Prévia).
/// </summary>
public sealed record AppVersion(string Number, string? Build, string? Commit, string? Channel)
{
    /// <summary>Lê a versão; texto vazio ou nulo vira "0.0.0" (sem número informado).</summary>
    public static AppVersion Parse(string? informational)
    {
        string text = (informational ?? "").Trim();
        if (text.Length == 0)
        {
            return new AppVersion("0.0.0", null, null, null);
        }

        string meta = "";
        int plus = text.IndexOf('+');
        if (plus >= 0)
        {
            meta = text[(plus + 1)..];
            text = text[..plus];
        }

        string? channel = null;
        int dash = text.IndexOf('-');
        if (dash >= 0)
        {
            string pre = text[(dash + 1)..];
            text = text[..dash];
            int dot = pre.IndexOf('.');
            channel = dot >= 0 ? pre[..dot] : pre;
        }

        string? build = null;
        string? commit = null;
        if (meta.Length > 0)
        {
            string[] parts = meta.Split('.', 2);
            build = parts[0].Length > 0 && parts[0].All(char.IsAsciiDigit) ? parts[0] : null;
            string rest = build is null ? meta : (parts.Length > 1 ? parts[1] : "");
            commit = rest.Length > 0 ? (rest.Length > 7 ? rest[..7] : rest) : null;
        }

        return new AppVersion(text, build, commit, string.IsNullOrEmpty(channel) ? null : channel);
    }

    /// <summary>Texto curto para a tela: "1.3.0 (build 412)", "1.3.0 prévia (build 17)" ou "1.3.0 (build local)".</summary>
    public string Display
    {
        get
        {
            string channel = Channel switch
            {
                null => "",
                "previa" => " prévia",
                _ => " " + Channel,
            };
            return $"{Number}{channel} (build {Build ?? "local"})";
        }
    }

    /// <summary>Texto completo para o relatório de erro: inclui o commit quando há.</summary>
    public string Full => Commit is null ? Display : $"{Display[..^1]}, commit {Commit})";
}
