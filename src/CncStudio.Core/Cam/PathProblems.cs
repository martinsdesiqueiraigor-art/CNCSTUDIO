using CncStudio.Core.Execution;
using CncStudio.Core.Parsing;

namespace CncStudio.Core.Cam;

/// <summary>Um trecho da linha "Percurso" do Code: o estado e as perguntas ("rápido", "não conferidos: peça, porta").</summary>
public sealed record PathBrief(CamWarningLevel Level, string Text);

/// <summary>CONFERIDOR-01, PR 2: o resultado do conferidor no formato da lista de erros e avisos do Code.</summary>
public static class PathProblems
{
    /// <summary>
    /// Os problemas da análise com os do percurso: grave conta como erro, conferir como aviso. "Não conferido" fica só na linha do percurso.
    /// O aviso "possível colisão" da mesma linha sai quando o conferidor já acusou o G00: seria a mesma coisa duas vezes.
    /// </summary>
    public static IReadOnlyList<ParseDiagnostic> Merge(IReadOnlyList<ParseDiagnostic> analysis, PathReport? report)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        if (report is null)
        {
            return analysis;
        }

        List<ParseDiagnostic> found = [.. report.Answers.SelectMany(a => a.Findings).Where(f => f.Line is not null)
            .Select(f => new ParseDiagnostic(f.Line!.Value, 0, 0, f.Grave ? DiagnosticSeverity.Error : DiagnosticSeverity.Warning, f.Text))];
        if (found.Count == 0)
        {
            return analysis;
        }

        HashSet<int> rapids = [.. (report[PathQuestion.Rapid]?.Findings ?? []).Select(f => f.Line).OfType<int>()];
        return [.. analysis.Where(d => d.Message != MachineExecutor.RapidBelowZeroMessage || !rapids.Contains(d.LineNumber)).Concat(found).OrderBy(d => d.LineNumber)];
    }

    /// <summary>O problema da lista veio do conferidor do percurso (e não da leitura do programa)?</summary>
    public static bool IsPath(ParseDiagnostic problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        return problem.Message is PathCheck.CodeRapid or PathCheck.CodeRapidDeduced or PathCheck.CodeRapidSupposed || problem.Message.Contains(PathCheck.PlungeWords, StringComparison.Ordinal);
    }

    /// <summary>"✕ rápido · ✓ descida a prumo · – não conferidos: peça, porta, fixação", na ordem: problema, conferido, não conferido.</summary>
    public static IReadOnlyList<PathBrief> Brief(PathReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        var list = new List<PathBrief>();
        foreach (PathAnswer a in report.Answers.Where(a => a.State != PathState.NotChecked).OrderBy(a => a.State == PathState.Clear))
        {
            list.Add(new PathBrief(a.State == PathState.Clear ? CamWarningLevel.Ok : a.Findings.Any(f => f.Grave) ? CamWarningLevel.Grave : CamWarningLevel.Check, Name(a.Question)));
        }

        // uma pergunta pode ter problema numa ferramenta e ficar sem conferir em outra
        string[] open = [.. report.Answers.Where(a => a.Unchecked is not null).Select(a => Name(a.Question) + (a.Findings.Count > 0 ? " em parte" : ""))];
        if (open.Length > 0)
        {
            list.Add(new PathBrief(CamWarningLevel.NotChecked, (open.Length == 1 ? "não conferido: " : "não conferidos: ") + string.Join(", ", open)));
        }

        return list;
    }

    private static string Name(PathQuestion question) => question switch
    {
        PathQuestion.Rapid => "rápido",
        PathQuestion.Cut => "peça",
        PathQuestion.Program => "programa",
        PathQuestion.Plunge => "descida a prumo",
        PathQuestion.Holder => "porta",
        PathQuestion.Fixture => "fixação",
        _ => "giro",
    };
}
