using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Statistics;

namespace CncStudio.Core.Assist;

/// <summary>De onde vem o tempo do orçamento (ASSIST-ORCAR-01).</summary>
public enum QuoteOrigin
{
    /// <summary>Programa que o CAM gerou do Trabalho fresa.</summary>
    MillJob,

    /// <summary>Programa aberto no Code.</summary>
    CodeProgram,
}

/// <summary>Programa a orçar: nome, tempo simulado e trocas de ferramenta. <see cref="Text"/>: o G-code, para saber se mudou (só do CAM).</summary>
public sealed record QuoteProgram(QuoteOrigin Origin, string Name, TimeSpan Time, int ToolChanges, string Text = "")
{
    /// <summary>Nome da origem como aparece no aviso "mudou …".</summary>
    public static string OriginName(QuoteOrigin origin) => origin == QuoteOrigin.MillJob ? "o Trabalho fresa" : "o programa do Code";

    /// <summary>
    /// Tempo do G-code gerado pelo CAM, com o mesmo analisador e as mesmas configurações (rápido) do Code: abrir o programa lá dá o
    /// mesmo número.
    /// </summary>
    public static QuoteProgram OfMillJob(string program, string name, Dialect dialect, MachineSettings settings, CancellationToken cancel = default)
    {
        ProgramStatistics s = ProgramAnalyzer.Analyze(program, dialect, settings with { Machine = MachineKind.Mill }, cancel).Statistics;
        return new QuoteProgram(QuoteOrigin.MillJob, name, s.TotalTime, s.ToolChanges, program);
    }

    /// <summary>
    /// Partes da peça que o plano aplicado deixou fora, em nome curto: as sem ferramenta, as que a leitura do STEP não planeja e o
    /// contorno tirado na revisão (<paramref name="contourOmitted"/>). Lista vazia = o plano cobre o que o Assist leu.
    /// </summary>
    public static IReadOnlyList<string> PartsLeftOut(PlanResult plan, StepPlanDrawing? step, bool contourOmitted)
    {
        // a última nota do STEP só diz a medida lida; as outras são o que ficou fora
        IEnumerable<string> notes = (step?.Notes ?? []).Where(n => !n.StartsWith("Lido do STEP", StringComparison.Ordinal));
        // PECA-EXATA-01B: com a lista das regiões, só falta o que ela diz que falta, pelo nome; as contagens da leitura diriam de novo
        if (plan.OtherRegions is { } others)
        {
            string[] counted = ["furo(s) fechado(s)", "face(s) com a peça por cima", "furo(s) inclinado(s)", "furo(s) de lado", "face(s) voltada(s) para baixo"];
            notes = notes.Where(n => !counted.Any(c => n.Contains(c, StringComparison.Ordinal)))
                .Concat(others.Where(r => r.State != PlanRegionState.Done).Select(r => $"{r.Name}, que abre {r.Opens}"));
        }

        return [.. plan.LeftOut.Concat(notes).Select(Short).Concat(contourOmitted ? ["Contorno da peça, tirado na revisão"] : []).Distinct()];
    }

    /// <summary>Só a parte e o motivo, sem a orientação que vem depois.</summary>
    private static string Short(string note)
    {
        string[] tails = [". ", ": ", " não entram no plano", " ficaram de fora"];
        int end = tails.Select(t => note.IndexOf(t, StringComparison.Ordinal)).Where(i => i > 0).DefaultIfEmpty(note.Length).Min();
        return note[..end].TrimEnd('.');
    }
}
