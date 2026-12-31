using CncStudio.Core.Geometry;

namespace CncStudio.Core.Cam;

/// <summary>CONFERIDOR-01: o que o conferidor pergunta sobre o percurso inteiro, na ordem em que a tela mostra.</summary>
public enum PathQuestion
{
    /// <summary>O rápido entra no material?</summary>
    Rapid,

    /// <summary>O corte entra na peça pronta (ou, só com DXF, passa do contorno)?</summary>
    Cut,

    /// <summary>O programa lido de volta é a trajetória calculada?</summary>
    Program,

    /// <summary>A fresa desce a prumo em material cheio?</summary>
    Plunge,

    /// <summary>O porta-ferramenta encosta no material?</summary>
    Holder,

    /// <summary>A ferramenta bate na fixação? Ainda sem as medidas dela: não conferido.</summary>
    Fixture,

    /// <summary>A peça bate em algo ao girar? Ainda não conferido.</summary>
    Rotary,
}

/// <summary>Os três estados de uma pergunta. Sem dado é sempre <see cref="NotChecked"/>, nunca <see cref="Clear"/>.</summary>
public enum PathState
{
    Clear,
    Problem,
    NotChecked,
}

/// <summary>Um problema achado: a operação (índice de 0 em diante; null = o programa), a linha do programa e o ponto, quando se sabe.</summary>
public sealed record PathFinding(string Text, int? Operation = null)
{
    /// <summary>Grave = trava o Gerar do CAM; senão é para conferir.</summary>
    public bool Grave { get; init; } = true;

    /// <summary>Linha do programa gerado (base 1).</summary>
    public int? Line { get; init; }

    /// <summary>Onde, em coordenadas do programa.</summary>
    public Point3? Point { get; init; }

    public string? Detail { get; init; }
}

/// <summary>
/// Resposta de uma pergunta. <see cref="Unchecked"/>: o que ficou sem conferir e por quê (pode vir junto com problemas de outras operações).
/// </summary>
public sealed record PathAnswer(PathQuestion Question)
{
    public IReadOnlyList<PathFinding> Findings { get; init; } = [];

    public string? Unchecked { get; init; }

    /// <summary>O que falta está no cadastro da ferramenta: a tela leva ao armário.</summary>
    public bool ToolData { get; init; }

    public PathState State => Findings.Count > 0 ? PathState.Problem : Unchecked is not null ? PathState.NotChecked : PathState.Clear;
}

/// <summary>CONFERIDOR-01: o resultado do conferidor. CAM, Code e Assist mostram este mesmo resultado. Verificação, nunca garantia.</summary>
public sealed record PathReport(IReadOnlyList<PathAnswer> Answers)
{
    public PathAnswer? this[PathQuestion question] => Answers.FirstOrDefault(a => a.Question == question);
}
