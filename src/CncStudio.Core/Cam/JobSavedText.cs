namespace CncStudio.Core.Cam;

/// <summary>
/// CAM-NOVO-01: guarda o texto do trabalho (o mesmo do <c>.casillas-job</c>) no último abrir, salvar ou novo, para saber se ele mudou
/// desde então. Nada novo vai para o arquivo: a comparação é só entre textos.
/// </summary>
public sealed class JobSavedText
{
    private string? _saved;

    /// <summary>Marca o texto atual como o último guardado (abriu, salvou ou começou um trabalho novo).</summary>
    public void Mark(string text) => _saved = text;

    /// <summary>
    /// True quando o texto atual difere do último marcado. Sem marca nenhuma ainda, responde false: não há trabalho a perder.
    /// </summary>
    public bool IsChanged(string current) => _saved is not null && !string.Equals(_saved, current, StringComparison.Ordinal);

    /// <summary>Pergunta da janela antes de trocar o trabalho (Novo ou Abrir).</summary>
    public static string Question(string jobName, bool opening) =>
        $"O trabalho \"{jobName}\" tem alterações não salvas.\n\n"
        + (opening ? "Salvar antes de abrir outro trabalho?" : "Salvar antes de começar um trabalho novo?");

    /// <summary>Nome do trabalho na lista de "não salvos" ao sair do app.</summary>
    public static string ExitName(string jobName) => $"trabalho do CAM \"{jobName}\"";
}
