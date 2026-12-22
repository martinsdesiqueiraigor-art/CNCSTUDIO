using CncStudio.Core.Cam;

namespace CncStudio.Core.Assist;

/// <summary>
/// Problema no T de uma ferramenta do plano. <see cref="SharedWith"/>: F das outras ferramentas na mesma posição; vazio = o T digitado não
/// é um número de posição válido.
/// </summary>
public sealed record PlanTError(int T, IReadOnlyList<int> SharedWith);

/// <summary>
/// ASSIST-BANCO-01: posição no magazine (T) das ferramentas do plano, nesta peça. O F é a ferramenta do armário; o T não a identifica.
/// </summary>
public static class PlanMagazine
{
    private static bool HasT(CamOperationSpec o) => !CamJobInfo.Unknown(o, CamJobInfo.ToolNumberField);

    /// <summary>
    /// T sugerido para a ferramenta <paramref name="f"/>: o que ela já usa no trabalho (se nenhuma outra usa); senão, o menor T que nem o
    /// trabalho nem o plano (<paramref name="taken"/>) ocupam. Operação desligada também ocupa: pode ser religada.
    /// </summary>
    public static int Suggest(IReadOnlyList<CamOperationSpec> job, IReadOnlyCollection<int> taken, int f)
    {
        List<CamTool> tools = [.. job.Where(HasT).Select(o => o.Tool)];
        if (tools.FirstOrDefault(t => t.F == f && tools.All(o => o.Number != t.Number || o.F == f)) is { } same)
        {
            return same.Number;
        }

        int n = 1;
        while (taken.Contains(n) || tools.Any(t => t.Number == n))
        {
            n++;
        }

        return n;
    }

    /// <summary>T de cada ferramenta do plano (F → T): o digitado em <paramref name="positions"/> ou, sem ele, o sugerido.</summary>
    public static IReadOnlyDictionary<int, int> Of(PlanResult plan, IReadOnlyDictionary<int, int>? positions) =>
        PlanValidity.ToolsOf(plan).ToDictionary(t => t.F, t => positions is not null && positions.TryGetValue(t.F, out int typed) ? typed : t.T);

    /// <summary>
    /// Ferramentas do plano com problema no T (F → problema): T inválido, ou a mesma posição de outra ferramenta do plano ou de uma
    /// operação ligada do trabalho. Usa o trabalho de agora, não o da sugestão. Vazio = tudo certo.
    /// </summary>
    public static IReadOnlyDictionary<int, PlanTError> Check(PlanResult plan, PlanInput current, IReadOnlyDictionary<int, int>? positions)
    {
        IReadOnlyDictionary<int, int> ts = Of(plan, positions);
        var errors = new Dictionary<int, PlanTError>();
        foreach ((int f, int t) in ts)
        {
            if (CamJobInfo.ToolNumberError(t) is not null)
            {
                errors[f] = new PlanTError(t, []);
                continue;
            }

            int[] others = [.. ts.Where(x => x.Value == t).Select(x => x.Key)
                .Concat(current.JobOperations.Where(o => o.Enabled && HasT(o) && o.Tool.Number == t && o.Tool.F is not null).Select(o => o.Tool.F!.Value))
                .Where(x => x != f).Distinct().Order()];
            if (others.Length > 0)
            {
                errors[f] = new PlanTError(t, others);
            }
        }

        return errors;
    }

    /// <summary>Os problemas de <see cref="Check"/> em texto, uma linha por posição (o mesmo texto do CAM).</summary>
    public static IReadOnlyList<string> Messages(PlanResult plan, PlanInput current, IReadOnlyDictionary<int, int>? positions)
    {
        IReadOnlyDictionary<int, PlanTError> errors = Check(plan, current, positions);
        return [.. errors.Where(e => e.Value.SharedWith.Count == 0).Select(e => $"T da F{e.Key}: digite um número inteiro a partir de 1."),
            .. errors.Where(e => e.Value.SharedWith.Count > 0).GroupBy(e => e.Value.T).OrderBy(g => g.Key)
                .Select(g => $"T{g.Key}: {string.Join(" e ", g.Select(e => e.Key).Concat(g.SelectMany(e => e.Value.SharedWith)).Distinct().Order().Select(f => "F" + f))} na mesma posição do magazine. Troque o T de uma delas.")];
    }
}
