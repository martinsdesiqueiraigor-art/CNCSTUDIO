namespace CncStudio.Core.Cam;

/// <summary>
/// CONFERIDOR-01: a pessoa conferiu os avisos graves e liberou este programa. Vale só para ele: outro programa, qualquer campo do trabalho
/// ou outro aviso grave trava de novo. Fica na memória da tela, nunca no arquivo do trabalho.
/// </summary>
public sealed record CamRelease(string Program, string Job, IReadOnlyList<string> Graves)
{
    public static CamRelease Of(string program, string job, IEnumerable<CamWarning> warnings) => new(program, job, GravesOf(warnings));

    /// <summary><paramref name="checking"/>: a lista ainda está incompleta; só o programa e o trabalho são comparados.</summary>
    public bool Holds(string program, string job, IEnumerable<CamWarning> warnings, bool checking) =>
        program == Program && job == Job && (checking || GravesOf(warnings).All(Graves.Contains));

    /// <summary>O que a folha de setup diz.</summary>
    public string SheetNote => Graves.Count == 1 ? "G-code liberado com 1 aviso grave" : $"G-code liberado com {Graves.Count} avisos graves";

    private static List<string> GravesOf(IEnumerable<CamWarning> warnings) => [.. warnings.Where(w => w.Level == CamWarningLevel.Grave).Select(w => w.Full)];
}

/// <summary>
/// CONFERIDOR-01: o que a barra de baixo da fresa diz e o que o botão Gerar faz, quando não falta nada para o programa sair. Só "Pronto para
/// gerar" é verde: item a conferir e não conferido não travam, mas aparecem.
/// </summary>
/// <param name="Kind">"ok", "pending", "bad" ou "neutral" (ainda conferindo).</param>
/// <param name="CanGenerate">O botão responde (com <paramref name="NeedsRelease"/>, ele pergunta antes).</param>
public sealed record CamGate(string Kind, string Title, bool CanGenerate, bool NeedsRelease)
{
    /// <param name="checking">O percurso ainda está sendo conferido: o Gerar espera.</param>
    /// <param name="released">Os avisos graves deste programa já foram liberados.</param>
    /// <param name="operations">Operações geradas.</param>
    public static CamGate Of(IReadOnlyList<CamWarning> warnings, bool checking, bool released, int operations)
    {
        ArgumentNullException.ThrowIfNull(warnings);
        if (checking)
        {
            return new CamGate("neutral", "Conferindo o percurso…", false, false);
        }

        int graves = CamWarnings.Count(warnings, CamWarningLevel.Grave);
        if (graves > 0 && !released)
        {
            return new CamGate("bad", graves == 1 ? "1 aviso grave trava o G-code" : $"{graves} avisos graves travam o G-code", true, true);
        }

        // lote B2: o centro sem confirmação aparece pelo nome, não só na contagem
        bool center = warnings.Any(w => w.Text == CamRotaryCenter.NotChecked);
        string open = CamWarnings.Summary(warnings.Where(w => w.Level is CamWarningLevel.Check or CamWarningLevel.NotChecked && w.Text != CamRotaryCenter.NotChecked));
        string rest = open.Length > 0 ? " · " + open : "";
        return graves > 0 ? new CamGate("bad", (graves == 1 ? "Liberado com 1 aviso grave" : $"Liberado com {graves} avisos graves") + rest, true, false)
            : center ? new CamGate("pending", "Pode gerar, centro não conferido" + rest, true, false)
            : open.Length > 0 ? new CamGate("pending", "Pode gerar" + rest, true, false)
            : new CamGate("ok", $"Pronto para gerar · {operations} {(operations == 1 ? "operação" : "operações")}", true, false);
    }
}
