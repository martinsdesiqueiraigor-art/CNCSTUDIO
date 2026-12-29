using CncStudio.Core.Cam3D;

namespace CncStudio.Core.Assist;

/// <summary>Situação de uma região fora dos cartões do plano.</summary>
public enum PlanRegionState { Done, Check, Missing }

/// <summary>Uma linha da lista da peça virada: a região, por onde ela abre nesta posição e se já foi usinada.</summary>
public sealed record PlanRegionRow(string Name, string Opens, PlanRegionState State, string Text)
{
    /// <summary>Abre por cima, mas o Assist não monta operação para ela nesta posição.</summary>
    public bool FromAbove { get; init; }
}

/// <summary>PECA-EXATA-01B: o que a peça tem e não aparece em nenhum cartão do plano nesta posição, com o nome fixo.</summary>
public static class PlanRegions
{
    /// <summary>Título da lista. Só fala em "não abrem por cima" quando isso vale para todas.</summary>
    public static string Title(IReadOnlyList<PlanRegionRow> rows) =>
        rows.Any(r => r.FromAbove) ? "Regiões que o plano não faz nesta posição" : "Regiões que não abrem por cima nesta posição";

    internal static IReadOnlyList<PlanRegionRow> Rows(PlanInput input)
    {
        if (input.Regions is not { Count: > 0 } regions)
        {
            return [];
        }

        HashSet<int> inPlan = [.. (input.RegionOf ?? new Dictionary<int, int>()).Values];
        var rows = new List<PlanRegionRow>();
        foreach ((int i, PartRegion region) in regions.Index().Where(r => !inPlan.Contains(r.Index)))
        {
            (PlanRegionState state, string text) = Situation(region, input.Done, input.Done?.Regions.GetValueOrDefault(i));
            rows.Add(new PlanRegionRow(region.Name, PartRegions.OpensText(regions, region), state, text) { FromAbove = region.Opens.HasFlag(PartSides.ZPlus) });
        }

        return rows;
    }

    private static (PlanRegionState State, string Text) Situation(PartRegion region, PlanDone? done, IReadOnlyList<PartDone>? parts)
    {
        if (region.Kind == RegionKind.Unknown)
        {
            return (PlanRegionState.Check, "Confira: o Assist não reconheceu esta superfície, e ela fica fora do plano");
        }

        if (parts is { Count: > 0 })
        {
            if (parts.All(p => p.State == PartDoneState.Done))
            {
                return (PlanRegionState.Done, "✓ já usinado " + (done!.Where(parts) is var where && where.StartsWith("op.", StringComparison.Ordinal) ? "pela " : "na ") + done.Where(parts));
            }

            // a orientação do cartão ("continua sugerindo", "refaz a altura toda") não vale aqui: esta parte não está no plano
            string text = parts.First(p => p.State != PartDoneState.Done).Text;
            int end = new[] { " O Assist ", " O plano ", ". Se é a sobra" }.Select(t => text.IndexOf(t, StringComparison.Ordinal)).Where(at => at > 0).DefaultIfEmpty(text.Length).Min();
            return (PlanRegionState.Check, text[..end].TrimEnd('.'));
        }

        if (done?.NotChecked is { } reason)
        {
            return (PlanRegionState.Check, $"Não conferi se já foi usinado: {reason}");
        }

        if (region.Opens == PartSides.None)
        {
            return (PlanRegionState.Missing, region.Kind == RegionKind.Hole ? "Falta usinar: furo inclinado, fora da furação em 3 eixos" : "Falta usinar: nenhum lado da peça mostra esta região de frente");
        }

        if (done is { SideCuts: true } && region.Opens is var opens && (opens & (PartSides.ZPlus | PartSides.ZMinus)) == 0)
        {
            return (PlanRegionState.Check, "Confira: há operação de lado (4º eixo), que o Assist não confere");
        }

        return (PlanRegionState.Missing, region.Opens.HasFlag(PartSides.ZPlus) ? "Falta usinar: faça pelo Trabalho ou noutra posição"
            : region.Opens.HasFlag(PartSides.ZMinus) ? "Falta usinar: vire a peça noutra fixação" : "Falta usinar: deite a peça noutra fixação");
    }
}
