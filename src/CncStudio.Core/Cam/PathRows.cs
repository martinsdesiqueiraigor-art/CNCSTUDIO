namespace CncStudio.Core.Cam;

/// <summary>Uma linha do grupo "Conferência do percurso". <see cref="Level"/>: conferido, grave, conferir ou não conferido.</summary>
public sealed record PathRow(PathQuestion Question, CamWarningLevel Level, string Text)
{
    /// <summary>Por que não foi conferido, em linha própria.</summary>
    public string? Note { get; init; }

    /// <summary><see cref="CamWarning.Target"/> de onde se resolve o que falta conferir.</summary>
    public string? Target { get; init; }
}

/// <summary>CONFERIDOR-01: o resumo das perguntas do conferidor, tirado da lista única de avisos. CAM e Assist mostram as mesmas linhas.</summary>
public static class PathRows
{
    /// <summary>
    /// As perguntas respondidas, na ordem do conferidor. Pergunta com problema em uma operação e sem conferir em outra dá duas linhas; ✓ só
    /// sai quando ela não tem nenhuma das duas.
    /// </summary>
    public static IReadOnlyList<PathRow> Of(IEnumerable<CamWarning> warnings)
    {
        ArgumentNullException.ThrowIfNull(warnings);
        var rows = new List<PathRow>();
        foreach (IGrouping<PathQuestion, CamWarning> group in warnings.Where(w => w.Question is not null).GroupBy(w => w.Question!.Value).OrderBy(g => g.Key))
        {
            CamWarning[] found = [.. group.Where(w => w.Level is CamWarningLevel.Grave or CamWarningLevel.Check)];
            if (found.Length > 0)
            {
                int[] operations = [.. found.SelectMany(w => w.Operations).Distinct().Order()];
                string where = operations.Length == 0 ? "ver abaixo" : "op. " + (operations.Length == 1 ? $"{operations[0] + 1}" : string.Join(", ", operations.SkipLast(1).Select(i => i + 1)) + $" e {operations[^1] + 1}");
                rows.Add(new PathRow(group.Key, found.Min(w => w.Level), $"{ProblemName(group.Key)}: {where}"));
            }

            foreach (CamWarning w in group.Where(w => w.Level == CamWarningLevel.NotChecked))
            {
                (string title, string? note) = Split(group.Key, w.Text);
                rows.Add(new PathRow(group.Key, w.Level, title) { Note = note, Target = w.Target });
            }

            if (group.All(w => w.Level == CamWarningLevel.Ok))
            {
                rows.Add(new PathRow(group.Key, CamWarningLevel.Ok, ClearName(group.Key)));
            }
        }

        return rows;
    }

    /// <summary>"Morsa: não conferido (o trabalho não tem as medidas dela)" em título e motivo.</summary>
    private static (string Title, string? Note) Split(PathQuestion question, string text)
    {
        if (question == PathQuestion.Holder)
        {
            // "Porta não conferido: falta balanço (F6)": o parêntese é do motivo
            int why = text.IndexOf(": ", StringComparison.Ordinal);
            return ("Porta-ferramenta: não conferido", why < 0 ? null : Upper(text[(why + 2)..]));
        }

        int at = text.IndexOf(" (", StringComparison.Ordinal);
        if (at < 0 || !text.EndsWith(')'))
        {
            return (text, null);
        }

        return (text[..at], Upper(text[(at + 2)..^1]));
    }

    private static string? Upper(string note) => note.Length == 0 ? null : char.ToUpperInvariant(note[0]) + note[1..];

    private static string ProblemName(PathQuestion question) => question switch
    {
        PathQuestion.Rapid => "Rápido no material",
        PathQuestion.Cut => "Corte na peça pronta",
        PathQuestion.Program => "Programa diferente da trajetória",
        PathQuestion.Plunge => "Descida a prumo",
        PathQuestion.Holder => "Porta-ferramenta encosta",
        PathQuestion.Fixture => "Fixação",
        _ => "Giro do 4º eixo",
    };

    private static string ClearName(PathQuestion question) => question switch
    {
        PathQuestion.Rapid => "Rápido no material: nenhum",
        PathQuestion.Cut => "Corte na peça pronta: nenhum",
        PathQuestion.Program => "Programa igual à trajetória",
        PathQuestion.Plunge => "Descida a prumo: nenhuma em material cheio",
        PathQuestion.Holder => "Porta-ferramenta: não encosta",
        PathQuestion.Fixture => "Fixação: conferida",
        _ => "Giro do 4º eixo: conferido",
    };
}
