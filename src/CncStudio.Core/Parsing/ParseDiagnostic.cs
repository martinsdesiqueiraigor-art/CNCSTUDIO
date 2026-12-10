namespace CncStudio.Core.Parsing;

public enum DiagnosticSeverity
{
    Warning,
    Error,

    /// <summary>AVISOS-01: só informa (ex.: G28 não desenhado); não conta como aviso nem como erro.</summary>
    Info,
}

/// <summary>Um aviso, erro ou informação associado a uma posição do arquivo.</summary>
/// <param name="LineNumber">Linha (base 1).</param>
/// <param name="Column">Coluna inicial (base 0).</param>
/// <param name="Length">Tamanho do trecho destacado (0 = linha inteira).</param>
/// <param name="Severity">Gravidade.</param>
/// <param name="Message">Mensagem em português para o usuário.</param>
public sealed record ParseDiagnostic(int LineNumber, int Column, int Length, DiagnosticSeverity Severity, string Message);
