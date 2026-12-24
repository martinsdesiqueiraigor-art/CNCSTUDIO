using System.Globalization;

namespace CncStudio.Core.Cam;

/// <summary>
/// Validar trabalho da fresa (FRESA-VALIDAR-01): a mesma lista de ✓ e ! do torno (<see cref="LatheJobValidation"/>), com o mesmo
/// <see cref="LatheCheckItem"/>. Só informa: nada aqui trava Gerar. <see cref="LatheCheckItem.Target"/>: "part", "stock", "fixation",
/// "zero", "program" ou "op".
/// </summary>
public static partial class CamJobValidation
{
    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    private static string N(double v) => v.ToString("0.###", Br);

    /// <summary>Operações em que o passe em Z corta com o comprimento da fresa (furação usa bicada; chanfro e acabamento 3D não usam).</summary>
    private static bool UsesStepDown(JobOpKind k) => k is JobOpKind.Contour or JobOpKind.Pocket or JobOpKind.Facing or JobOpKind.Rough3D or JobOpKind.WrapText;

    /// <summary>CAM-SUPORTE-01: o porta contra o material (<see cref="CamStockTimeline.CheckHolder"/>); sem dado nunca vira ✓.</summary>
    private static IReadOnlyList<LatheCheckItem> Holder(IReadOnlyList<CamHolderResult>? results)
    {
        if (results is null || results.Count == 0)
        {
            return [new LatheCheckItem(LatheCheckState.Warning, "Porta-ferramenta não conferido")];
        }

        var bad = results.Where(r => r.State == CamHolderState.Hit)
            .Select(r => new LatheCheckItem(LatheCheckState.Warning, $"Porta-ferramenta encosta no material: op. {r.Index + 1}", "op", r.Index)).ToList();
        // uma linha só para o que falta, com os F (a lista por operação encheria o painel)
        CamHolderResult[] missing = [.. results.Where(r => r.State == CamHolderState.NoData)];
        if (missing.Length > 0)
        {
            bad.Add(new LatheCheckItem(LatheCheckState.Warning,
                $"Porta-ferramenta não conferido: falta no armário {string.Join("; ", missing.Select(r => r.Missing!).Distinct().GroupBy(m => m.Split(": ")[1]).Select(g => $"{g.Key} ({string.Join(", ", g.Select(m => m.Split(": ")[0]).Order(StringComparer.Ordinal))})"))}",
                "op", missing[0].Index));
        }

        int[] blind = [.. results.Where(r => r.State == CamHolderState.NoState).Select(r => r.Index + 1)];
        if (blind.Length > 0)
        {
            bad.Add(new LatheCheckItem(LatheCheckState.Warning, $"Porta-ferramenta não conferido (sem material simulado): op. {string.Join(", ", blind)}"));
        }

        return bad.Count > 0 ? bad : [new LatheCheckItem(LatheCheckState.Ok, "Porta-ferramenta não encosta no material (simulação)")];
    }

    /// <summary>
    /// <paramref name="compare"/>: o comparativo peça × bruto que a tela já calculou (null = desligado ou sem cálculo).
    /// <paramref name="leftover"/>: a sobra no fim do programa (null = quem chama não confere sobra; nenhuma linha).
    /// <paramref name="rapidsInStock"/>: linhas dos G00 no material na simulação do programa gerado (null = não simulado).
    /// </summary>
    public static IReadOnlyList<LatheCheckItem> Check(CamJob job, MachineProfile? machine, ToolBank? bank, JobBuild build,
        IReadOnlyList<CamStockCompareSummary>? compare, IReadOnlyList<int>? rapidsInStock, IReadOnlyList<CamHolderResult>? holder = null,
        CamLeftoverCheck? leftover = null)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(build);
        IReadOnlyList<LatheCheckItem> left = leftover is null ? [] : Leftover(job, leftover);
        var list = new List<LatheCheckItem>(left) { PartAndStock(job), ZeroAndFixture(job) };
        list.AddRange(Operations(job, build));
        list.AddRange(Tools(job, bank));
        list.AddRange(StepDown(job, bank, holder));
        // a simulação já acusa a operação: a conta do bolsão em anéis não repete
        list.AddRange(Leftovers(build).Where(i => !left.Any(l => l.Target == LeftoverTarget && l.Operation == i.Operation)));
        list.AddRange(Spindle(job, machine?.MaxSpindleRpm));
        list.AddRange(Program(job));
        list.Add(Rapids(rapidsInStock));
        list.AddRange(PartAgainstStock(compare));
        list.AddRange(Holder(holder));
        return list;
    }

    private static LatheCheckItem PartAndStock(CamJob job)
    {
        if (!CamJobInfo.HasPart(job))
        {
            return new LatheCheckItem(LatheCheckState.Error, "Falta a peça (abra um DXF, um STEP ou desenhe uma forma)", "part");
        }

        StockCheck stock = CamJobStock.Check(job);
        string? problem = stock.NotDefined ? CamJobInfo.StockMissing
            : CamJobStock.IncompleteReason(stock) is { } why ? CamJobStock.IncompletePrefix + ": " + why
            : CamJobStock.PartFit(job, stock);
        return problem is null ? new LatheCheckItem(LatheCheckState.Ok, "Peça e bruto informados")
            : new LatheCheckItem(LatheCheckState.Error, problem, "stock");
    }

    private static LatheCheckItem ZeroAndFixture(CamJob job)
    {
        if (CamJobZero.Problems(job) is { Count: > 0 } zero)
        {
            return new LatheCheckItem(LatheCheckState.Error, zero[0], "zero");
        }

        return job.Fixture is null
            ? new LatheCheckItem(LatheCheckState.Warning, CamJobInfo.FixtureMissing, "fixation")
            : new LatheCheckItem(LatheCheckState.Ok, "Zero e fixação informados");
    }

    private static IReadOnlyList<LatheCheckItem> Operations(CamJob job, JobBuild build)
    {
        int on = job.Operations.Count(o => o.Enabled);
        if (on == 0)
        {
            return [new LatheCheckItem(LatheCheckState.Error, "Nenhuma operação ligada")];
        }

        var bad = new List<LatheCheckItem>();
        for (int i = 0; i < job.Operations.Count; i++)
        {
            CamOperationSpec s = job.Operations[i];
            if (!s.Enabled)
            {
                continue;
            }

            if (CamJobInfo.MissingError(s) is { } missing)
            {
                bad.Add(new LatheCheckItem(LatheCheckState.Warning, $"Op. {i + 1}: {missing}", "op", i));
            }
            else if (i < build.Items.Count && !build.Items[i].Ok)
            {
                bad.Add(new LatheCheckItem(LatheCheckState.Error, $"Op. {i + 1}: {build.Items[i].Error ?? "não foi possível gerar"}", "op", i));
            }
        }

        // erro que não é de uma operação só (ex.: dois F no mesmo T)
        if (bad.Count == 0)
        {
            bad.AddRange(build.Errors.Select(e => new LatheCheckItem(LatheCheckState.Error, e)));
        }

        return bad.Count > 0 ? bad : [new LatheCheckItem(LatheCheckState.Ok, on == 1 ? "1 operação completa" : $"{on} operações completas")];
    }

    private static IReadOnlyList<LatheCheckItem> Tools(CamJob job, ToolBank? bank)
    {
        var bad = ToolBankPick.OutsideCabinet(job, bank)
            .Select(e => new LatheCheckItem(LatheCheckState.Error, e.Error, "op", e.Index)).ToList();
        for (int i = 0; i < job.Operations.Count; i++)
        {
            CamOperationSpec s = job.Operations[i];
            if (s.Enabled && bad.All(b => b.Operation != i) && ToolBankPick.Conflict(s, bank) is { } conflict)
            {
                bad.Add(new LatheCheckItem(LatheCheckState.Warning, $"Op. {i + 1}: {conflict}", "op", i));
            }
        }

        return bad.Count > 0 ? [.. bad.OrderBy(b => b.Operation)]
            : [new LatheCheckItem(LatheCheckState.Ok, "Ferramentas conferem com o armário (F, nome e Ø)")];
    }

    /// <summary>
    /// FLANGE-AVISOS-01: parede mais alta que o corte da ferramenta. Vale o material simulado antes da operação; sem ele (voxels, bruto não
    /// calculado), a profundidade digitada, do topo ao fundo da operação.
    /// </summary>
    private static string? WallProblem(int index, CamOperationSpec s, ToolBank? bank, IReadOnlyList<CamHolderResult>? simulated)
    {
        if (CamJobInfo.MissingError(s) is not null || CamStockTimeline.CuttingLengthOf(s, bank) is not { } length)
        {
            return null;
        }

        if (simulated?.FirstOrDefault(r => r.Index == index) is { State: not CamHolderState.NoState } done)
        {
            return done.Wall is { } wall ? WallText(s, wall, length) : null;
        }

        double depth = s.Levels.TopZ - s.Levels.BottomZ;
        return depth > length + 0.01 ? $"profundidade de {N(depth)} mm passa do comprimento de corte ({N(length)} mm)" : null;
    }

    internal static string WallText(CamOperationSpec s, double wall, double length) => s.Kind == JobOpKind.Drilling
        ? $"o furo tem {N(Math.Round(wall, 1))} mm de parede e a broca corta {N(length)} mm"
        : $"a parede tem {N(Math.Round(wall, 1))} mm e a fresa corta {N(length)} mm: a haste encosta acima do corte";

    private static IReadOnlyList<LatheCheckItem> StepDown(CamJob job, ToolBank? bank, IReadOnlyList<CamHolderResult>? simulated)
    {
        var bad = new List<LatheCheckItem>();
        var unknown = new List<int>();
        for (int i = 0; i < job.Operations.Count; i++)
        {
            CamOperationSpec s = job.Operations[i];
            if (s.Enabled && WallProblem(i, s, bank, simulated) is { } wall)
            {
                bad.Add(new LatheCheckItem(LatheCheckState.Warning, $"Op. {i + 1}: {wall}", "op", i));
            }

            if (!s.Enabled || !UsesStepDown(s.Kind) || s.Levels.StepDown <= 0 || CamJobInfo.MissingError(s) is not null)
            {
                continue;
            }

            BankTool? t = s.Tool.F is null ? null : ToolBankPick.Find(s.Tool, bank);
            if (t?.CuttingLength is not { } length || length <= 0)
            {
                unknown.Add(i);
                continue;
            }

            // o passe de verdade nunca é maior que a profundidade toda
            double depth = s.Levels.TopZ - s.Levels.BottomZ;
            double pass = depth > 0 ? Math.Min(s.Levels.StepDown, depth) : s.Levels.StepDown;
            if (pass > length + 1e-9)
            {
                bad.Add(new LatheCheckItem(LatheCheckState.Warning,
                    $"Op. {i + 1}: passe em Z de {N(pass)} mm é maior que o comprimento de corte ({N(length)} mm)", "op", i));
            }
        }

        if (unknown.Count > 0)
        {
            bad.Add(new LatheCheckItem(LatheCheckState.Warning,
                $"Passe em Z não conferido (sem comprimento de corte no armário): op. {string.Join(", ", unknown.Select(i => i + 1))}", "op", unknown[0]));
        }

        return bad.Count > 0 ? bad : [new LatheCheckItem(LatheCheckState.Ok, "Passe em Z dentro do comprimento de corte")];
    }

    /// <summary>CAM-ANEL-01: bolsão em anéis que não limpa o fundo todo.</summary>
    private static IEnumerable<LatheCheckItem> Leftovers(JobBuild build) =>
        build.Items.Where(r => !r.Skipped && r.Result?.Operation is not null).SelectMany(r => r.Result!.Operation!.Warnings
            .Where(w => w.StartsWith(PocketLeftover.Prefix, StringComparison.Ordinal))
            .Select(w => new LatheCheckItem(LatheCheckState.Warning, $"Op. {r.Index + 1}: {char.ToLowerInvariant(w[0])}{w[1..]}", "op", r.Index)));

    private static IReadOnlyList<LatheCheckItem> Spindle(CamJob job, double? maxRpm)
    {
        if (maxRpm is null)
        {
            return [new LatheCheckItem(LatheCheckState.Warning, "Rotação não conferida (máquina sem limite do fuso)")];
        }

        var over = CamJobInfo.OverSpindle(job, maxRpm)
            .Select(i => new LatheCheckItem(LatheCheckState.Warning, $"Op. {i + 1}: rotação acima do fuso", "op", i)).ToList();
        return over.Count > 0 ? over : [new LatheCheckItem(LatheCheckState.Ok, "Rotação dentro do fuso")];
    }

    private static IReadOnlyList<LatheCheckItem> Program(CamJob job)
    {
        if (CamJobProgram.Problems(job) is { Count: > 0 } problems)
        {
            return [.. problems.Select(p => new LatheCheckItem(LatheCheckState.Error, "Programa: " + p, "program"))];
        }

        if (CamJobProgram.Warnings(job) is { Count: > 0 } warnings)
        {
            return [.. warnings.Select(w => new LatheCheckItem(LatheCheckState.Warning, "Programa: " + w, "program"))];
        }

        string number = CamJobProgram.NeedsProgramNumber(job.Dialect) ? $", nº {job.ProgramNumber}" : "";
        return [new LatheCheckItem(LatheCheckState.Ok, $"Programa ({job.Dialect}{number}, G{job.WorkOffset})")];
    }

    private static LatheCheckItem Rapids(IReadOnlyList<int>? lines) =>
        lines is null ? new LatheCheckItem(LatheCheckState.Warning, "G00 no material: não conferido")
        : lines.Count == 0 ? new LatheCheckItem(LatheCheckState.Ok, "G00 no material: nenhum (programa simulado)")
        : new LatheCheckItem(LatheCheckState.Warning,
            $"G00 no material: {lines.Count} (linha{(lines.Count > 1 ? "s" : "")} {string.Join(", ", lines.Take(5))}{(lines.Count > 5 ? "…" : "")})");

    private static IReadOnlyList<LatheCheckItem> PartAgainstStock(IReadOnlyList<CamStockCompareSummary>? compare)
    {
        var checkedOps = compare?.Where(c => c.Verdict is not (CamStockVerdict.NoState or CamStockVerdict.Disabled)).ToList();
        if (checkedOps is null || checkedOps.Count == 0)
        {
            return [new LatheCheckItem(LatheCheckState.Warning, "Peça × bruto: não conferido")];
        }

        var bad = checkedOps.Where(c => c.Verdict == CamStockVerdict.Gouge)
            .Select(c => new LatheCheckItem(LatheCheckState.Warning, $"Op. {c.Index + 1}: corte além da peça (indicativo)", "op", c.Index)).ToList();
        int skipped = compare!.Count(c => c.Verdict == CamStockVerdict.NoState);
        if (skipped > 0)
        {
            bad.Add(new LatheCheckItem(LatheCheckState.Warning, $"Peça × bruto: não conferido em {skipped} operação(ões)"));
        }

        return bad.Count > 0 ? bad : [new LatheCheckItem(LatheCheckState.Ok, "Peça × bruto: sem corte além da peça (indicativo)")];
    }
}
