using System.Text.Json;
using System.Text.Json.Nodes;

namespace CncStudio.Core.Cam;

/// <summary>
/// CAM-OK-01: valores com que toda operação nova da fresa começa, digitados pelo usuário e guardados no trabalho. Null = vazio: nada
/// suposto, o campo nasce vazio e pendente. Z seguro e Z de aproximação são medidos acima do topo da peça. Mudar aqui não mexe nas
/// operações que já existem.
/// </summary>
public sealed record CamNewOpValues
{
    public const string SafeField = "Z seguro (rápido)";
    public const string ClearanceField = "Z de aproximação";
    public const string TopField = "Z topo da peça";
    public const string StepField = "Passe em Z";
    public const string ContourAllowanceField = "Sobremetal";
    public const string LeadField = "Raio de entrada";
    public const string StepOverField = "Passo lateral";
    public const string PocketAllowanceField = "Sobremetal de acabamento";

    public static readonly CamNewOpValues Empty = new();

    /// <summary>Um valor: chave no arquivo, seção e nome na tela, unidade e como ler e pôr.</summary>
    public sealed record Item(string Key, string Section, string Name, string Unit, Func<CamNewOpValues, double?> Get, Func<CamNewOpValues, double?, CamNewOpValues> With);

    private const string Heights = "Alturas, a partir do topo da peça", Contour = "Contorno", Pocket = "Bolsão", Facing = "Faceamento";

    /// <summary>Os valores, na ordem da tela.</summary>
    public static readonly IReadOnlyList<Item> Items =
    [
        new("safe", Heights, "Z seguro", "mm", v => v.Safe, (v, x) => v with { Safe = x }),
        new("clearance", Heights, "Z de aproximação", "mm", v => v.Clearance, (v, x) => v with { Clearance = x }),
        new("top", Heights, "Z topo da peça", "mm", v => v.Top, (v, x) => v with { Top = x }),
        new("stepDown", Heights, "Passe em Z", "mm", v => v.StepDown, (v, x) => v with { StepDown = x }),
        new("contourAllowance", Contour, "Sobremetal", "mm", v => v.ContourAllowance, (v, x) => v with { ContourAllowance = x }),
        new("contourLead", Contour, "Raio de entrada", "mm", v => v.ContourLead, (v, x) => v with { ContourLead = x }),
        new("pocketStepOver", Pocket, "Passo lateral", "% Ø", v => v.PocketStepOver, (v, x) => v with { PocketStepOver = x }),
        new("pocketAllowance", Pocket, "Sobremetal de acabamento", "mm", v => v.PocketAllowance, (v, x) => v with { PocketAllowance = x }),
        new("pocketLead", Pocket, "Raio de entrada", "mm", v => v.PocketLead, (v, x) => v with { PocketLead = x }),
        new("facingStepOver", Facing, "Passo lateral", "% Ø", v => v.FacingStepOver, (v, x) => v with { FacingStepOver = x }),
    ];

    public double? Safe { get; init; }

    public double? Clearance { get; init; }

    public double? Top { get; init; }

    public double? StepDown { get; init; }

    public double? ContourAllowance { get; init; }

    public double? ContourLead { get; init; }

    public double? PocketStepOver { get; init; }

    public double? PocketAllowance { get; init; }

    public double? PocketLead { get; init; }

    public double? FacingStepOver { get; init; }

    /// <summary>Quantos têm valor ("8 de 10").</summary>
    public int Filled => Items.Count(i => i.Get(this) is not null);

    /// <summary>Por que o número não serve naquele valor; null = serve.</summary>
    public static string? Error(Item item, double value) => item.Key switch
    {
        _ when !double.IsFinite(value) => "digite um número.",
        "safe" or "clearance" or "stepDown" when value <= 0 => "precisa ser maior que zero.",
        "pocketStepOver" or "facingStepOver" when value is <= 0 or > 100 => "de mais de 0 até 100% do Ø.",
        "contourLead" or "pocketLead" when value < 0 => "não pode ser negativo.",
        _ => null,
    };

    /// <summary>
    /// A operação que acabou de nascer, com os valores do usuário no lugar dos números fixos de <see cref="CamJobInfo.NewOperation"/>; sem
    /// valor, o campo nasce vazio. O topo e o fundo lidos da peça ficam. Campos próprios do 3D, do adaptativo, do chanfro e da furação
    /// ficam como nascem; o texto no cilindro não muda.
    /// </summary>
    public CamOperationSpec Start(CamOperationSpec s)
    {
        ArgumentNullException.ThrowIfNull(s);
        if (s.Kind == JobOpKind.WrapText)
        {
            return s;
        }

        bool bottomRead = s.Geometry is not null && !s.MissingFields.Contains(CamJobPart.BottomField);
        // o contorno por arestas não lê altura nenhuma; os outros da peça leem o topo, mesmo quando os fundos são diferentes
        bool topRead = bottomRead || (s.Geometry is not null && s.Kind != JobOpKind.Contour);
        double? top = topRead ? s.Levels.TopZ : Top;
        s = Set(s, TopField, top, (x, v) => x with { Levels = x.Levels with { TopZ = v } });
        s = Set(s, SafeField, top + Safe, (x, v) => x with { Levels = x.Levels with { SafeZ = v } });
        s = Set(s, ClearanceField, top + Clearance, (x, v) => x with { Levels = x.Levels with { ClearanceZ = v } });
        if (s.Kind != JobOpKind.Chamfer && !bottomRead)
        {
            s = CamJobInfo.SetMissing(s, CamJobPart.BottomField, true);
        }

        if (StepDown is not null || s.Kind is not (JobOpKind.Drilling or JobOpKind.Chamfer)) // estas duas não usam nem mostram o passe
        {
            s = Set(s, StepField, StepDown, (x, v) => x with { Levels = x.Levels with { StepDown = v } });
        }

        switch (s.Kind)
        {
            case JobOpKind.Contour when s.ContourParams is not null:
                s = Set(s, ContourAllowanceField, ContourAllowance, (x, v) => x with { ContourParams = x.ContourParams! with { Allowance = v } });
                return Set(s, LeadField, ContourLead, (x, v) => x with { ContourParams = x.ContourParams! with { LeadRadius = v } });
            case JobOpKind.Pocket when s.PocketParams is { } p:
                // no adaptativo estes dois não contam (nem aparecem), mas valem se a estratégia for trocada
                s = Set(s, StepOverField, PocketStepOver, (x, v) => x with { PocketParams = x.PocketParams! with { StepOverPercent = v } });
                s = Set(s, LeadField, PocketLead, (x, v) => x with { PocketParams = x.PocketParams! with { LeadRadius = v } });
                return p.Strategy == PocketStrategy.Adaptive ? s
                    : Set(s, PocketAllowanceField, PocketAllowance, (x, v) => x with { PocketParams = x.PocketParams! with { FinishAllowance = v } });
            case JobOpKind.Facing:
                return Set(s, StepOverField, FacingStepOver, (x, v) => x with { FacingStepOverPercent = v });
            default:
                return s;
        }
    }

    /// <summary>
    /// CAM-LOTE-01: a operação esperava o topo (vazio), e ele foi digitado: Z seguro e Z de aproximação dos valores iniciais, que são
    /// medidos a partir dele, entram junto. Altura digitada pelo usuário fica como está.
    /// </summary>
    /// <param name="applied">A operação no trabalho, antes das mudanças do painel.</param>
    /// <param name="now">A operação como o painel a mostra.</param>
    public CamOperationSpec WithTop(CamOperationSpec applied, CamOperationSpec now, double top)
    {
        ArgumentNullException.ThrowIfNull(applied);
        ArgumentNullException.ThrowIfNull(now);
        double before = now.Levels.TopZ;
        CamOperationSpec s = now with { Levels = now.Levels with { TopZ = top } };
        if (!WaitsTop(applied))
        {
            return s;
        }

        if (Follows(SafeField, Safe, now.Levels.SafeZ))
        {
            s = Set(s, SafeField, top + Safe, (x, v) => x with { Levels = x.Levels with { SafeZ = v } });
        }

        if (Follows(ClearanceField, Clearance, now.Levels.ClearanceZ))
        {
            s = Set(s, ClearanceField, top + Clearance, (x, v) => x with { Levels = x.Levels with { ClearanceZ = v } });
        }

        return s;

        // vazia, ou preenchida por aqui com o topo digitado antes (corrigir o topo corrige a altura)
        bool Follows(string field, double? above, double z) => above is { } a && applied.MissingFields.Contains(field)
            && !now.InvalidFields.Contains(field) && (now.MissingFields.Contains(field) || Math.Abs(z - before - a) < 1e-9);
    }

    /// <summary>A operação está sem o topo, e há Z seguro ou de aproximação à espera dele.</summary>
    public bool WaitsTop(CamOperationSpec s) => s.MissingFields.Contains(TopField)
        && ((Safe is not null && s.MissingFields.Contains(SafeField)) || (Clearance is not null && s.MissingFields.Contains(ClearanceField)));

    /// <summary>O que falta dizer quando há altura sem topo: "Z seguro (topo + 30) e Z de aproximação (topo + 3)"; vazio = nada.</summary>
    public string AboveTopText() => string.Join(" e ", new[] { (Name: "Z seguro", Value: Safe), (Name: "Z de aproximação", Value: Clearance) }
        .Where(x => x.Value is not null).Select(x => $"{x.Name} (topo + {CamJobInfo.N(x.Value!.Value)})"));

    private static CamOperationSpec Set(CamOperationSpec s, string field, double? value, Func<CamOperationSpec, double, CamOperationSpec> put) =>
        CamJobInfo.SetMissing(value is { } v ? put(s, v) : s, field, value is null);

    // ---------------------------------------------------------------- arquivo

    /// <summary>Só os que têm valor (vazio não vai para o arquivo).</summary>
    internal JsonObject ToNode()
    {
        var o = new JsonObject();
        foreach (Item i in Items)
        {
            if (i.Get(this) is { } v)
            {
                o[i.Key] = v;
            }
        }

        return o;
    }

    /// <summary>Lê o que <see cref="ToNode"/> grava; o valor que não serve fica vazio e o nome dele vai em <paramref name="ignored"/>.</summary>
    internal static CamNewOpValues FromNode(JsonNode? node, out IReadOnlyList<string> ignored)
    {
        var bad = new List<string>();
        ignored = bad;
        CamNewOpValues values = Empty;
        if (node is not JsonObject o)
        {
            if (node is not null)
            {
                bad.Add("todos");
            }

            return values;
        }

        foreach (Item i in Items)
        {
            if (o[i.Key] is JsonValue n && n.TryGetValue(out double v) && Error(i, v) is null)
            {
                values = i.With(values, v);
            }
            else if (o[i.Key] is not null)
            {
                bad.Add(i.Name);
            }
        }

        return values;
    }

    /// <summary>Texto para guardar a cópia deste PC (vazio = nenhum valor).</summary>
    public string ToText() => Filled == 0 ? "" : ToNode().ToJsonString();

    /// <summary>Lê a cópia deste PC; texto vazio ou estragado = sem valores.</summary>
    public static CamNewOpValues FromText(string? text)
    {
        try
        {
            return string.IsNullOrWhiteSpace(text) ? Empty : FromNode(JsonNode.Parse(text), out _);
        }
        catch (JsonException)
        {
            return Empty;
        }
    }
}
