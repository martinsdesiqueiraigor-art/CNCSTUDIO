using CncStudio.Core.Dialects;

namespace CncStudio.Core.Parsing;

/// <summary>Resultado do parse (só sintaxe) de um programa inteiro.</summary>
public sealed record ParseResult(
    Dialect Dialect,
    IReadOnlyList<NcBlock> Blocks,
    IReadOnlyList<ParseDiagnostic> Diagnostics)
{
    public bool HasErrors => Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error);

    /// <summary>MCS-01: veio de um programa MCS traduzido para ISO (o perfil do ciclo fica numa sub-rotina depois do fim).</summary>
    public bool FromMcs { get; init; }
}
