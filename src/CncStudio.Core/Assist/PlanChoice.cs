namespace CncStudio.Core.Assist;

/// <summary>
/// Estratégia que o Assist oferece para uma parte da peça. <see cref="Detail"/>: como corta; <see cref="Trade"/>: a vantagem ou o custo;
/// <see cref="Missing"/>: por que não dá para escolher agora (falta no armário ou no CAM). Com ele preenchido, a opção só aparece.
/// </summary>
public sealed record PlanOption(string Id, string Title, string Detail, string Trade, string? Missing = null, bool Recommended = false)
{
    public bool Available => Missing is null;
}

/// <summary>
/// ASSIST-ESTRATEGIA-01 (Igor, 25/12): uma parte da peça com as estratégias possíveis. <see cref="Key"/> identifica a parte em
/// <see cref="PlanInput.Choices"/>; <see cref="Chosen"/> é a que o plano usou (null = nenhuma serviu, a parte ficou fora).
/// </summary>
public sealed record PlanChoice(string Key, string Title, IReadOnlyList<PlanOption> Options, string? Chosen)
{
    /// <summary>ASSIST-REPETE-01: quem já fez esta parte ("fixação 1, op. 3"); null = não está pronta.</summary>
    public string? DoneBy { get; init; }

    /// <summary>ASSIST-REPETE-01: o que conferir antes de usinar esta parte (dúvida, ou parte que já saiu); null = nada.</summary>
    public string? Check { get; init; }

    /// <summary>PECA-EXATA-01B: a região da peça que o cartão usina (índice em <see cref="PlanInput.Regions"/>); null = plano pelo desenho, ou o contorno.</summary>
    public int? Region { get; init; }

    /// <summary>O nome fixo da região, o mesmo do CAM; null = vale o <see cref="Title"/>.</summary>
    public string? Name { get; init; }

    /// <summary>As medidas, sem o nome: "20 × 15, 8 mm de fundo".</summary>
    public string? Measures { get; init; }

    /// <summary>"Abre por cima e pelo lado Y+".</summary>
    public string? Opens { get; init; }

    /// <summary>A regra que levou à ferramenta da estratégia escolhida (Ø, alcance, canto, o que cabe); null = nada a explicar.</summary>
    public string? Why { get; init; }

    /// <summary>A parte já está pronta e fica fora do plano.</summary>
    public bool Skipped => Chosen == PlanOptionIds.Skip;
}

/// <summary>Nomes das estratégias em <see cref="PlanInput.Choices"/>. No degrau vêm com o F da fresa ("anel:6050").</summary>
public static class PlanOptionIds
{
    public const string Rings = "anel", Adaptive = "adaptativo", DrillMill = "broca-fresa", Mill = "fresa", Bore = "mandrilhar", CenterDrill = "centro-broca", Drill = "broca", Contour = "contorno";

    /// <summary>PECA-INTEIRA-01: tirar a sobra de cima do bruto, ou deixar.</summary>
    public const string Face = "facear", NoFace = "nao-facear";

    /// <summary>A estratégia sem o F da ferramenta.</summary>
    internal static string Kind(string id) => id.Split(':')[0];

    /// <summary>ASSIST-REPETE-01: não fazer de novo o que já foi usinado.</summary>
    public const string Skip = "pronto";
}
