using System.Globalization;
using CncStudio.Core.Cam;
using CncStudio.Core.Trajectory;

namespace CncStudio.App.Graphics;

/// <summary>CODE-FIXACOES-01: o que a tela diz da fixação em que a simulação está e da troca no M00.</summary>
internal static class FixtureTexts
{
    /// <summary>"Fixação 2 · G55 · girar X −90°", para a barra do tempo.</summary>
    public static string Span(ProgramFixture f) => $"Fixação {f.Number} · G{f.WorkOffset}"
        + (f.Doubt is not null ? " · não conferida" : f.Step is { Turns.Count: > 0 } s ? " · " + CamFixtures.TurnText(s.Turns) : "");

    /// <summary>Faixa em cima do gráfico: em que fixação a peça está e como.</summary>
    public static string Bar(ProgramFixture f, int count)
    {
        if (f.Doubt is not null)
        {
            return $"Depois do M00 da linha {f.DoubtLine} a simulação não vale: {f.Doubt}.";
        }

        string text = $"Fixação {f.Number} de {count} · G{f.WorkOffset}";
        if (f.Step is not { } step)
        {
            return text;
        }

        text += step.Turns.Count > 0 ? " · girada " + string.Join(" e ", step.Turns.Select(CamFixtures.TurnName)) : " · mesma posição";
        return text + (Place(f) is { } place ? " · " + place : "") + $" · a peça vem com o que a fixação {f.Number - 1} deixou";
    }

    /// <summary>Aviso com a simulação parada no M00 que abre esta fixação.</summary>
    public static string Stop(ProgramFixture f)
    {
        if (f.Step is not { } step)
        {
            string why = f.Doubt ?? "";
            return why.Length == 0 ? "" : $"{char.ToUpper(why[0], CultureInfo.CurrentCulture)}{why[1..]}. Daqui em diante a simulação não vale: não conferido. ▶ continua.";
        }

        string how = step.Turns.Count > 0 ? "Trocar a posição da peça: " + CamFixtures.TurnText(step.Turns) : "Soltar e prender de novo na mesma posição";
        return how + (Place(f) is { } place ? ", " + place : "") + ". ▶ continua.";
    }

    // "FIXACAO 2 - FACE 1 NO MORDENTE FIXO" → "face 1 no mordente fixo"
    private static string? Place(ProgramFixture f)
    {
        int at = f.StopText.IndexOf(" - ", StringComparison.Ordinal);
        string place = at < 0 ? "" : f.StopText[(at + 3)..].Trim().ToLowerInvariant();
        return place.Length == 0 || place == "trocar a posicao da peca" ? null : place;
    }
}
