using CncStudio.Core.Assist;

namespace CncStudio.Core.Cam3D;

/// <summary>A situação da região na fixação aberta (CAM-ASSIST-01).</summary>
public enum RegionState
{
    /// <summary>Dá para usinar daqui, ou nenhum lado reto chega nela (o texto diz).</summary>
    Available,

    /// <summary>Só abre por outro lado: pede outra fixação.</summary>
    OtherSide,

    /// <summary>Já usinada, com as duas provas de <see cref="PlanDone"/>.</summary>
    Done,

    /// <summary>Já saiu uma parte e falta outra.</summary>
    Partial,

    /// <summary>A leitura não tem certeza: nunca aparece como já usinada.</summary>
    Check,
}

/// <param name="Text">Texto curto para a linha da árvore.</param>
/// <param name="Why">A frase inteira para o painel; vazio em <see cref="RegionState.Available"/> sem nada a dizer.</param>
public sealed record RegionMark(RegionState State, string Text, string Why);

/// <summary>
/// CAM-ASSIST-01: a situação de cada região na fixação aberta, com a mesma leitura do que já foi usinado que o Assist usa. Só mostra: não
/// confere a peça de verdade nem a morsa.
/// </summary>
public static class RegionMarks
{
    /// <param name="done">Null enquanto lê: só diz por onde cada região abre.</param>
    public static IReadOnlyList<RegionMark> Of(IReadOnlyList<PartRegion> regions, IReadOnlyDictionary<int, int> regionOf, PlanDone? done) =>
        [.. regions.Select((r, i) => Of(regions, r, i, regionOf, done))];

    private static RegionMark Of(IReadOnlyList<PartRegion> regions, PartRegion region, int index, IReadOnlyDictionary<int, int> regionOf, PlanDone? done)
    {
        string measures = PartRegions.ShortText(regions, region);
        if (region.Kind == RegionKind.Unknown)
        {
            return new(RegionState.Check, "confira", "Confira: o programa não reconheceu esta superfície.");
        }

        if (done is not null && Parts(index, regionOf, done) is { Count: > 0 } parts && parts.Any(p => p is not null))
        {
            List<PartDone> known = [.. parts.OfType<PartDone>()];
            if (known.Count < parts.Count || known.Exists(p => p.State == PartDoneState.Partial))
            {
                return new(RegionState.Partial, "em parte", known.Find(p => p.State == PartDoneState.Partial) is { } half ? Told(half) : "Parte já saiu: falta outra parte desta região.");
            }

            return known.Find(p => p.State == PartDoneState.Doubt) is { } doubt ? new(RegionState.Check, "confira", Told(doubt))
                : new(RegionState.Done, "já usinada", $"Já usinada: {done.Where(known)}.");
        }

        bool above = region.Opens.HasFlag(PartSides.ZPlus), below = region.Opens.HasFlag(PartSides.ZMinus);
        if (!above && !below && region.Opens != PartSides.None && done is { SideCuts: true })
        {
            return new(RegionState.Check, "confira", "Confira: há operação de lado (4º eixo), e o que ela fez não é conferido aqui.");
        }

        // na primeira fixação nada pode ter saído por outro lado: a região continua pedindo outra fixação
        if (done?.NotChecked is { } reason && region.Opens != PartSides.None && (above || done.Fixture > 1))
        {
            return new(RegionState.Check, "confira", $"Não conferi se já foi usinada: {reason}.");
        }

        if (region.Opens == PartSides.None)
        {
            return new(RegionState.Available, measures, region.Kind == RegionKind.Hole ? "Furo inclinado: fora da furação em 3 eixos." : "Nenhum lado da peça mostra esta região de frente.");
        }

        return above ? new(RegionState.Available, measures, "")
            : new(RegionState.OtherSide, "abre " + PartRegions.OpensText(regions, region),
                $"Abre {PartRegions.OpensText(regions, region)}: nesta posição a ferramenta não chega nela. {(below ? "Vire" : "Deite")} a peça noutra fixação.");
    }

    /// <summary>
    /// A situação de cada contorno da região (null = nada feito nele). Vale a leitura com a sobra de cima já fora: na peça virada, o que saiu por
    /// baixo dela está pronto, e a sobra é do faceamento. Região que não aparece daqui: a leitura da posição em que ela abria.
    /// </summary>
    private static IReadOnlyList<PartDone?> Parts(int region, IReadOnlyDictionary<int, int> regionOf, PlanDone done)
    {
        List<PartDone?> here = [.. regionOf.Where(c => c.Value == region).Select(c => done.Faced.GetValueOrDefault(c.Key) ?? done.Parts.GetValueOrDefault(c.Key))];
        return here.Exists(p => p is not null) ? here : [.. done.Regions.GetValueOrDefault(region) ?? []];
    }

    /// <summary>O texto da leitura sem a orientação do cartão do Assist, que não vale na árvore.</summary>
    private static string Told(PartDone part)
    {
        int end = new[] { " O Assist ", " O plano ", ". Se é a sobra" }.Select(t => part.Text.IndexOf(t, StringComparison.Ordinal)).Where(at => at > 0).DefaultIfEmpty(part.Text.Length).Min();
        return part.Text[..end].TrimEnd('.') + ".";
    }
}
