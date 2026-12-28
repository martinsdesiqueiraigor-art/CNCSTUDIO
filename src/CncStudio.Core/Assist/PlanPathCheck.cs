using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Simulation;

namespace CncStudio.Core.Assist;

/// <summary>Uma linha do cartão "Conferência do percurso" do Revisar. <see cref="Operation"/>: o nome da operação com problema.</summary>
public sealed record PlanPathRow(CamWarningLevel Level, string? Operation, string Text);

/// <summary>
/// CONFERIDOR-01, PR 2: o conferidor do CAM (<see cref="PathCheck.Run"/>) no plano do Assist, antes de aplicar. Trabalha numa cópia do
/// Trabalho com o plano dentro; nada do Trabalho aberto muda.
/// </summary>
public static class PlanPathCheck
{
    /// <summary>
    /// Confere <paramref name="copy"/> (cópia do Trabalho, com o plano da operação <paramref name="first"/> em diante). Demora: chamar fora
    /// da tela.
    /// </summary>
    public static IReadOnlyList<PlanPathRow> Run(CamJob copy, int first, MachineProfile? machine, ToolBank? bank, TriangleMesh? part, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(copy);
        // o número do programa e o G5x ainda podem faltar no Trabalho; não mudam o percurso e não saem desta cópia
        copy.ProgramNumber ??= 1;
        copy.WorkOffset ??= 54;
        (CamStockTimeline timeline, JobBuild build) = Build(copy, machine, bank, cancel);
        var left = new List<PlanPathRow>();
        if (!build.Ok)
        {
            // operação que ainda não sai (o desbaste de resto sem o bruto no Trabalho): as outras são conferidas, e ela fica dita
            string why = CamWarnings.List(new CamWarningInput(copy, build) { Machine = machine, Bank = bank, States = timeline.States })
                .FirstOrDefault(w => w.Level == CamWarningLevel.Missing)?.Full ?? string.Join("; ", build.Errors);
            int[] open = [.. build.Items.Where(i => !i.Skipped && !i.Ok).Select(i => i.Index)];
            if (open.Length > 0 && open.Length < copy.Operations.Count(o => o.Enabled))
            {
                left.Add(new PlanPathRow(CamWarningLevel.NotChecked, null, $"Não conferido em {string.Join(", ", open.Select(i => NameOf(copy, i, first)).Distinct())}: complete no CAM"
                    + (CamJobStock.Check(copy).Solid is null ? " (falta o bruto no Trabalho)" : "")));
                foreach (int i in open)
                {
                    copy.Operations[i] = copy.Operations[i] with { Enabled = false };
                }

                (timeline, build) = Build(copy, machine, bank, cancel);
            }

            if (!build.Ok)
            {
                return [new PlanPathRow(CamWarningLevel.NotChecked, null, $"Percurso não conferido: falta completar o Trabalho no CAM ({why.TrimEnd('.')})")];
            }
        }

        cancel.ThrowIfCancellationRequested();
        PathReport report = PathCheck.Run(copy, build, machine, bank, timeline, part, cancel);
        return [.. Rows(copy, first, CamWarnings.List(new CamWarningInput(copy, build) { Machine = machine, Bank = bank, Path = report, States = timeline.States })), .. left];
    }

    private static (CamStockTimeline Timeline, JobBuild Build) Build(CamJob job, MachineProfile? machine, ToolBank? bank, CancellationToken cancel)
    {
        CamStockTimeline timeline = CamStockTimeline.Compute(job, machine, bank, SimulationFactory.DesktopCells, null, cancel);
        return (timeline, CamJobBuilder.InOrder(job) ? CamJobBuilder.BuildFrom(job, machine, timeline, bank) : CamJobBuilder.Build(job, machine, bank));
    }

    private static List<PlanPathRow> Rows(CamJob job, int first, IReadOnlyList<CamWarning> warnings)
    {
        var rows = new List<PlanPathRow>();
        foreach (IGrouping<PathQuestion, PathRow> question in PathRows.Of(warnings).GroupBy(r => r.Question))
        {
            // com problema, uma linha por operação: aqui o nome dela diz mais que o número
            rows.AddRange(warnings.Where(w => w.Question == question.Key && w.Level is (CamWarningLevel.Grave or CamWarningLevel.Check))
                .Select(w => new PlanPathRow(w.Level, w.Operation is { } op ? NameOf(job, op, first) : null, w.Text + (question.Key == PathQuestion.Cut && w.Operation >= first ? ": confira a profundidade digitada" : ""))));
            rows.AddRange(question.Where(r => r.Level is CamWarningLevel.Ok or CamWarningLevel.NotChecked)
                .Select(r => new PlanPathRow(r.Level, null, r.Text + (r.Note is { } note ? ", " + CamWarning.LowerFirst(note) : ""))));
        }

        return rows;
    }

    private static string NameOf(CamJob job, int index, int first)
    {
        CamOperationSpec s = job.Operations[index];
        string name = s.Label.Length > 0 ? s.Label : CamJobInfo.KindName(s);
        return index < first ? $"{name} (op. {index + 1}, já no Trabalho)" : name;
    }
}
