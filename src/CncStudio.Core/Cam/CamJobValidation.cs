namespace CncStudio.Core.Cam;

/// <summary>
/// Validar trabalho da fresa (FRESA-VALIDAR-01). CAM-AVISOS-01: as linhas saem da lista única (<see cref="CamWarnings.List"/>); aqui elas
/// viram as linhas do torno (<see cref="LatheCheckItem"/>), com a operação no texto, para a folha de setup.
/// </summary>
public static partial class CamJobValidation
{
    /// <summary><see cref="CamWarning.Target"/> da linha de sobra que "Ver no 3D" mostra.</summary>
    public const string LeftoverTarget = "leftover";

    /// <summary><see cref="CamWarning.Target"/> das outras linhas de sobra.</summary>
    public const string LeftoverNote = "leftoverNote";

    /// <summary><see cref="CamWarning.Target"/> da linha que pede o mínimo.</summary>
    public const string LeftoverMinTarget = "leftoverMin";

    /// <summary>A linha é da parte de sobra.</summary>
    public static bool IsLeftover(LatheCheckItem item) => item.Target?.StartsWith(LeftoverTarget, StringComparison.Ordinal) == true;

    /// <summary>FLANGE-AVISOS-01: parede mais alta que o corte da ferramenta.</summary>
    internal static string WallText(CamOperationSpec s, double wall, double length)
    {
        static string N(double v) => v.ToString("0.###", System.Globalization.CultureInfo.GetCultureInfo("pt-BR"));
        return s.Kind == JobOpKind.Drilling
            ? $"o furo tem {N(Math.Round(wall, 1))} mm de parede e a broca corta {N(length)} mm"
            : $"a parede tem {N(Math.Round(wall, 1))} mm e a fresa corta {N(length)} mm: a haste encosta acima do corte";
    }

    /// <summary>
    /// <paramref name="compare"/>: o comparativo peça × bruto que a tela já calculou (null = desligado ou sem cálculo).
    /// <paramref name="leftover"/>: a sobra no fim do programa (null = quem chama não confere sobra; nenhuma linha).
    /// <paramref name="rapidsInStock"/>: linhas dos G00 no material na simulação do programa gerado (null = não simulado).
    /// </summary>
    public static IReadOnlyList<LatheCheckItem> Check(CamJob job, MachineProfile? machine, ToolBank? bank, JobBuild build,
        IReadOnlyList<CamStockCompareSummary>? compare, IReadOnlyList<int>? rapidsInStock, IReadOnlyList<CamHolderResult>? holder = null,
        CamLeftoverCheck? leftover = null) => Lines(CamWarnings.List(new CamWarningInput(job, build)
        {
            Machine = machine, Bank = bank, Compare = compare, RapidsInStock = rapidsInStock, Holder = holder, Leftover = leftover,
        }));

    /// <summary>Falta e grave = ✗, conferir = !, lembrete = i, conferido = ✓; na mesma ordem.</summary>
    public static IReadOnlyList<LatheCheckItem> Lines(IEnumerable<CamWarning> list) => [.. list.Select(w => new LatheCheckItem(w.Level switch
    {
        CamWarningLevel.Missing or CamWarningLevel.Grave => LatheCheckState.Error,
        CamWarningLevel.Reminder => LatheCheckState.Info,
        CamWarningLevel.Ok => LatheCheckState.Ok,
        _ => LatheCheckState.Warning,
    }, w.Full, w.Target, w.Operation))];
}
