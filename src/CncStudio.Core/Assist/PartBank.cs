using CncStudio.Core.Cam;

namespace CncStudio.Core.Assist;

/// <summary>Ferramenta do armário geral: <see cref="Tool"/> com o F que o plano usa, o banco de onde veio e o F que ela tem lá.</summary>
public sealed record CabinetTool(BankTool Tool, string BankName, int OriginalF);

/// <summary>
/// ASSIST-ESTRATEGIA-01 (Igor, 25/12): o Assist procura as ferramentas no armário geral (todos os bancos da fresa) e cria um banco só com
/// as da peça. O armário geral nunca muda.
/// </summary>
public static class PartBank
{
    /// <summary>Começo do id dos bancos criados para uma peça: são cópias, então não entram no armário geral.</summary>
    public const string IdPrefix = "peca-";

    public static bool IsPartBank(ToolBank bank) => bank.Id.StartsWith(IdPrefix, StringComparison.Ordinal);

    private static bool SameTool(BankTool a, BankTool b) => (a with { Number = 0, ToCheck = false }) == (b with { Number = 0, ToCheck = false });

    /// <summary>
    /// Todos os bancos da fresa numa lista só, com F único. Primeiro as que o trabalho já usa (<paramref name="usedF"/>, no banco ativo),
    /// que ficam com o F delas; depois o banco ativo e os outros por nome. A mesma ferramenta em dois bancos entra uma vez; ferramentas
    /// diferentes com o mesmo F: a segunda ganha um F que nenhum banco usa.
    /// </summary>
    public static IReadOnlyList<CabinetTool> Cabinet(IEnumerable<ToolBank> banks, ToolBank? active, IReadOnlyCollection<int> usedF)
    {
        List<ToolBank> mills = [.. banks.Where(b => b.Machine == ToolBankMachine.Mill)];
        List<ToolBank> general = [.. mills.Where(b => !IsPartBank(b)).OrderByDescending(b => b.Id == active?.Id).ThenBy(b => b.Name, StringComparer.OrdinalIgnoreCase).ThenBy(b => b.Id, StringComparer.Ordinal)];
        HashSet<int> reserved = [.. mills.SelectMany(b => b.Tools).Select(t => t.Number)];
        var list = new List<CabinetTool>();
        var taken = new HashSet<int>();
        int next = 1;
        foreach ((ToolBank bank, BankTool tool) in (active?.Tools ?? []).Where(t => usedF.Contains(t.Number)).Select(t => (active!, t)).Concat(general.SelectMany(b => b.Tools.Select(t => (b, t)))))
        {
            if (list.Any(x => SameTool(x.Tool, tool)))
            {
                continue;
            }

            int f = tool.Number;
            if (taken.Contains(f))
            {
                while (reserved.Contains(next))
                {
                    next++;
                }

                if (next > ToolBank.MaxNumber(ToolBankMachine.Mill))
                {
                    break; // não há mais F livre
                }

                f = next++;
            }

            taken.Add(f);
            list.Add(new CabinetTool(tool with { Number = f }, bank.Name, tool.Number));
        }

        return list;
    }

    /// <summary>
    /// Banco novo da peça: as ferramentas do plano, as que o trabalho já usa e as que você pôs (<paramref name="extra"/>). Id e nome
    /// novos: nunca grava por cima de outro banco.
    /// </summary>
    public static ToolBank Create(string partName, PlanResult plan, IReadOnlyList<CabinetTool> cabinet, IReadOnlyCollection<int> usedF, IReadOnlyCollection<int> extra, IEnumerable<ToolBank> existing)
    {
        HashSet<int> wanted = [.. PlanValidity.ToolsOf(plan).Select(t => t.F), .. usedF, .. extra];
        return new ToolBank(IdPrefix + ToolBank.NewId(), NewName(partName, existing), ToolBankMachine.Mill)
        {
            Tools = [.. cabinet.Select(c => c.Tool).Where(t => wanted.Contains(t.Number)).OrderBy(t => t.Number)],
        };
    }

    /// <summary>Nome do banco da peça; se já houver um com o nome, "(2)", "(3)"…</summary>
    public static string NewName(string partName, IEnumerable<ToolBank> existing)
    {
        HashSet<string> names = new(existing.Select(b => b.Name), StringComparer.OrdinalIgnoreCase);
        string clean = string.IsNullOrWhiteSpace(partName) ? "Peça" : partName.Trim();
        clean = clean[..Math.Min(clean.Length, ToolBank.MaxNameLength - 7)];
        string name = clean;
        for (int n = 2; names.Contains(name); n++)
        {
            name = $"{clean} ({n})";
        }

        return name;
    }

    /// <summary>
    /// O que dizer da ferramenta nesta peça: as partes que ela faz (<c>Fits</c>), ou por que não foi sugerida. Só pela geometria e pelo cadastro.
    /// </summary>
    public static (string Text, bool Fits) ServesFor(PlanResult plan, BankTool tool) =>
        plan.Serves.TryGetValue(tool.Number, out IReadOnlyList<string>? parts) ? (string.Join(", ", parts), true)
        : !tool.Active ? ("Fora de uso no armário", false)
        : AssistPlanner.MissingData(tool) is { Count: > 0 } missing ? ("Falta no cadastro: " + string.Join(" e ", missing), false)
        : plan.TooThin.Contains(tool.Number) ? ("Fina demais para esta peça", false)
        : (tool.Type is BankToolType.EndMill ? "Não alcança o fundo ou não cabe" : "Sem uso nesta peça", false);
}
