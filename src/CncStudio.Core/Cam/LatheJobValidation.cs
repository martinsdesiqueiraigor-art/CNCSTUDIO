using System.Globalization;
using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Setup;
using CncStudio.Core.Simulation;

namespace CncStudio.Core.Cam;

/// <summary>Estado de uma linha do Validar: ✓ (ok), ! (aviso) ou ✗ (erro). Nenhum trava Gerar.</summary>
public enum LatheCheckState
{
    Ok,
    Warning,
    Error,

    /// <summary>CAM-SOBRA-01: só informação; não conta como aviso.</summary>
    Info,
}

/// <summary>
/// Uma linha do Validar trabalho (TORNO-PERFIL-02). <see cref="Target"/> diz para onde "Ir ao campo" leva: "stock", "fixation", "zero",
/// "program" ou "op" (com <see cref="Operation"/>, índice de 0 em diante). Null = sem atalho.
/// </summary>
public sealed record LatheCheckItem(LatheCheckState State, string Text, string? Target = null, int? Operation = null);

/// <summary>
/// Validar trabalho do torno (TORNO-PERFIL-02): confere peça e bruto, fixação e zero, balanço × frente da castanha, folga dos cortes até a
/// castanha, operações incompletas e ferramentas do banco, programa, rotação e avisos do gerador, e os G00 no material (pela simulação).
/// Só informa: nada aqui trava Gerar. A forma da pastilha e do suporte não entra.
/// </summary>
public static partial class LatheJobValidation
{
    /// <summary>Diferença acima da qual o balanço digitado não confere com a frente da castanha.</summary>
    public const double StickOutTolerance = 0.01;

    /// <summary>Texto do rodapé do Validar.</summary>
    public const string Legend = "A forma da pastilha e do suporte não entra nesta conferência.";

    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    private static string N(double v) => v.ToString("0.##", Br);

    /// <summary>
    /// Linhas do Validar. <paramref name="rapidsInStock"/>: linhas dos G00 que entram no bruto na simulação do programa gerado
    /// (<see cref="RapidsInStock"/>); null = não simulado (sem programa ou sem bruto).
    /// </summary>
    public static IReadOnlyList<LatheCheckItem> Check(LatheJob job, double? maxRpm, ToolBank? bank, IReadOnlyList<int>? rapidsInStock) =>
        Check(job, maxRpm, bank, rapidsInStock, null);

    /// <summary>
    /// CODE-TORNO-01: com a conferência pela forma da ferramenta (<see cref="ShapeChecks"/>), entram as linhas "Suporte" e "Pastilha
    /// além do caminho da ponta" depois de "G00 no material".
    /// </summary>
    public static IReadOnlyList<LatheCheckItem> Check(LatheJob job, double? maxRpm, ToolBank? bank, IReadOnlyList<int>? rapidsInStock, TurningCheckResult? shape)
    {
        IReadOnlyList<LatheOpResult> items = LatheJobBuilder.BuildOperations(job, maxRpm);
        var list = new List<LatheCheckItem> { PartAndStock(job), FixationAndZero(job) };
        if (StickOut(job) is { } stick)
        {
            list.Add(stick);
        }

        if (Clearance(job, items) is { } gap)
        {
            list.Add(gap);
        }

        list.AddRange(Operations(job, items, bank));
        list.AddRange(Reach(job, items));
        list.AddRange(ThreadRelief(job, items));
        list.AddRange(BoringBar(job, items));
        list.AddRange(Program(job));
        list.AddRange(Spindle(job, items, maxRpm));
        list.Add(rapidsInStock is null ? new LatheCheckItem(LatheCheckState.Warning, "G00 no material: não simulado (gere o programa primeiro)")
            : rapidsInStock.Count == 0 ? new LatheCheckItem(LatheCheckState.Ok, "G00 no material: nenhum (simulação)")
            : new LatheCheckItem(LatheCheckState.Warning,
                $"G00 no material: {rapidsInStock.Count} (linha{(rapidsInStock.Count > 1 ? "s" : "")} {string.Join(", ", rapidsInStock.Take(5))}{(rapidsInStock.Count > 5 ? "…" : "")})"));
        if (shape is not null)
        {
            list.Add(shape.Holder.Count == 0 ? new LatheCheckItem(LatheCheckState.Ok, "Suporte: não encosta no material (simulação)")
                : new LatheCheckItem(LatheCheckState.Warning, $"Suporte encosta no material: {TurningCheckResult.Lines(shape.Holder)}"));
            list.Add(shape.BackEdge.Count == 0 ? new LatheCheckItem(LatheCheckState.Ok, "Pastilha: não corta além do caminho da ponta (simulação)")
                : new LatheCheckItem(LatheCheckState.Warning, $"Pastilha corta além do caminho da ponta (aresta de trás): {TurningCheckResult.Lines(shape.BackEdge)}"));
            foreach ((int line, string text) in shape.Threads) // CODE-ROSCA-02
            {
                list.Add(new LatheCheckItem(LatheCheckState.Warning, $"{text}: linha {line}"));
            }

            if (shape.NoShape.Count > 0)
            {
                list.Add(new LatheCheckItem(LatheCheckState.Warning, $"Forma não conferida (sem cadastro): T{string.Join(", T", shape.NoShape)}"));
            }
        }

        return list;
    }

    /// <summary>Resumo de uma linha: "Tudo certo: 10 verificações" ou "2 avisos · 1 erro".</summary>
    public static string Summary(IReadOnlyList<LatheCheckItem> items)
    {
        int warn = items.Count(i => i.State == LatheCheckState.Warning), err = items.Count(i => i.State == LatheCheckState.Error);
        if (warn == 0 && err == 0)
        {
            return $"Tudo certo: {items.Count} verificações";
        }

        var parts = new List<string>();
        if (err > 0)
        {
            parts.Add(err == 1 ? "1 erro" : $"{err} erros");
        }

        if (warn > 0)
        {
            parts.Add(warn == 1 ? "1 aviso" : $"{warn} avisos");
        }

        return string.Join(" · ", parts);
    }

    private static LatheCheckItem PartAndStock(LatheJob job)
    {
        if (job.Profile is null)
        {
            return new LatheCheckItem(LatheCheckState.Error, "Peça: falta o perfil (DXF ou pontos)", "part");
        }

        if (LatheJobInfo.StockProblem(job.Stock) is { } problem)
        {
            return new LatheCheckItem(LatheCheckState.Error, problem, "stock");
        }

        LatheJobStock s = job.Stock!;
        double maxR = job.Profile.Segments.Max(g => Math.Max(g.Start.Y, g.End.Y));
        if (maxR * 2 > s.Diameter!.Value + 1e-9)
        {
            return new LatheCheckItem(LatheCheckState.Error, $"A peça (Ø{N(maxR * 2)}) é maior que o bruto (Ø{N(s.Diameter.Value)})", "stock");
        }

        double front = job.Profile.Start.X, back = job.Profile.Segments.Min(g => Math.Min(g.Start.X, g.End.X));
        if (s.FaceZ!.Value < front - 1e-9 || s.FaceZ.Value - s.Length!.Value > back + 1e-9)
        {
            return new LatheCheckItem(LatheCheckState.Error,
                $"O bruto (Z{N(s.FaceZ.Value)} a Z{N(s.FaceZ.Value - s.Length!.Value)}) não cobre a peça (Z{N(front)} a Z{N(back)})", "stock");
        }

        string shape = s.Tube ? $"tubo Ø{N(s.Diameter.Value)} × Ø{N(s.InnerDiameter!.Value)} × {N(s.Length.Value)}" : $"Ø{N(s.Diameter.Value)} × {N(s.Length.Value)}";
        return new LatheCheckItem(LatheCheckState.Ok, $"Peça e bruto ({shape})");
    }

    private static LatheCheckItem FixationAndZero(LatheJob job)
    {
        if (LatheZero.Problems(job) is { Count: > 0 } zero)
        {
            return new LatheCheckItem(LatheCheckState.Error, "Zero: " + zero[0], "zero");
        }

        if (job.Fixation is null)
        {
            return new LatheCheckItem(LatheCheckState.Warning, "Fixação não informada", "fixation");
        }

        return job.Fixation.Validate() is { } bad
            ? new LatheCheckItem(LatheCheckState.Error, "Fixação: " + bad, "fixation")
            : new LatheCheckItem(LatheCheckState.Ok, "Fixação e zero");
    }

    /// <summary>Balanço digitado × face do bruto − frente da castanha. Null quando falta um dos três (a linha some).</summary>
    private static LatheCheckItem? StickOut(LatheJob job)
    {
        if (job.Fixation is not { StickOut: { } stick, ChuckFrontZ: { } front } || job.Stock?.FaceZ is not { } face)
        {
            return null;
        }

        double expected = face - front;
        return Math.Abs(stick - expected) > StickOutTolerance
            ? new LatheCheckItem(LatheCheckState.Warning, $"Balanço {N(stick)} mm não confere com a frente da castanha em Z{N(front)} (daria {N(expected)} mm)", "fixation")
            : new LatheCheckItem(LatheCheckState.Ok, "Balanço confere com a frente da castanha");
    }

    /// <summary>
    /// Folga dos cortes (G1/G2/G3, no referencial do desenho) até a frente da castanha. Bedame de canal e de sangramento são programados
    /// pelo canto do lado da placa (CODE-TORNO-02B), que já é o lado de trás. Sem frente: null (a linha some). Sem folga: "folga não verificada".
    /// </summary>
    private static LatheCheckItem? Clearance(LatheJob job, IReadOnlyList<LatheOpResult> items)
    {
        if (job.Fixation?.ChuckFrontZ is not { } front)
        {
            return null;
        }

        if (job.Fixation.MinClearance is not { } min)
        {
            return new LatheCheckItem(LatheCheckState.Warning, "Folga não verificada: falta a folga mínima", "fixation");
        }

        (int Index, double Z)? deepest = null;
        foreach (LatheOpResult r in items)
        {
            if (r.Skipped || r.Result?.Operation is not { } op || LowestCutZ(job.Operations[r.Index], op) is not { } z)
            {
                continue;
            }

            if (deepest is null || z < deepest.Value.Z)
            {
                deepest = (r.Index, z);
            }
        }

        if (deepest is not { } d)
        {
            return new LatheCheckItem(LatheCheckState.Ok, "Nenhum corte para conferir a folga");
        }

        double gap = d.Z - front;
        string name = OpName(job, d.Index);
        if (gap < 0)
        {
            return new LatheCheckItem(LatheCheckState.Error, $"Corte vai até Z{N(d.Z)}: {N(-gap)} mm dentro da castanha ({name})", "op", d.Index);
        }

        return new LatheCheckItem(gap < min ? LatheCheckState.Warning : LatheCheckState.Ok,
            $"Corte vai até Z{N(d.Z)}: {N(gap)} mm da castanha ({name}{(gap < min ? $"; folga mínima {N(min)} mm" : "")})", "op", d.Index);
    }

    /// <summary>Menor Z cortado pela operação (G1/G2/G3, ciclo de perfil ou fim da rosca com o recuo); o bedame sai pelo canto de menor Z.</summary>
    public static double? LowestCutZ(LatheOperationSpec spec, LatheOperation op)
    {
        var zs = op.Moves.Where(m => m.Kind != MoveKind.Rapid).Select(m => m.Z).ToList();
        if (op.Cycle is { } cycle)
        {
            zs.AddRange(cycle.Profile.Segments.SelectMany(g => new[] { g.Start.X, g.End.X }));
        }

        if (op.Thread is { } t)
        {
            zs.Add(t.EndZ - t.Overrun);
        }

        if (zs.Count == 0)
        {
            return null;
        }

        // CODE-TORNO-02: o bedame é programado pelo canto do lado da placa, que já é o menor Z que ele corta
        return zs.Min();
    }

    private static string OpName(LatheJob job, int i)
    {
        LatheOperationSpec s = job.Operations[i];
        return string.IsNullOrWhiteSpace(s.Label) ? $"op. {i + 1}" : $"op. {i + 1}, {s.Label}";
    }

    private static IEnumerable<LatheCheckItem> Operations(LatheJob job, IReadOnlyList<LatheOpResult> items, ToolBank? bank)
    {
        var bad = new List<LatheCheckItem>();
        for (int i = 0; i < job.Operations.Count; i++)
        {
            LatheOperationSpec s = job.Operations[i];
            if (!s.Enabled)
            {
                continue;
            }

            if (LatheJobInfo.MissingError(s) is { } missing)
            {
                bad.Add(new LatheCheckItem(LatheCheckState.Warning, $"Op. {i + 1}: {missing}", "op", i));
            }
            else if (items[i].Result is { Ok: false, Error: { } error })
            {
                bad.Add(new LatheCheckItem(LatheCheckState.Error, $"Op. {i + 1}: {error}", "op", i));
            }

            if (ToolBankPick.LatheConflict(s, bank) is { } conflict)
            {
                bad.Add(new LatheCheckItem(LatheCheckState.Warning, $"Op. {i + 1}: {conflict}", "op", i));
            }
        }

        int on = job.Operations.Count(o => o.Enabled);
        if (on == 0)
        {
            return [new LatheCheckItem(LatheCheckState.Error, "Nenhuma operação ligada")];
        }

        return bad.Count > 0 ? bad
            : [new LatheCheckItem(LatheCheckState.Ok, bank is null ? $"{on} operações completas" : $"{on} operações completas, ferramentas do banco")];
    }

    private static IEnumerable<LatheCheckItem> Program(LatheJob job)
    {
        IReadOnlyList<string> problems = LatheJobProgram.Problems(job);
        if (problems.Count > 0)
        {
            return problems.Select(p => new LatheCheckItem(LatheCheckState.Error, "Programa: " + p, "program"));
        }

        string offset = job.WorkOffset is { } g ? $"G{g.ToString(CultureInfo.InvariantCulture)}" : "";
        string coolant = job.Coolant == true ? "com refrigeração" : "sem refrigeração";
        return [new LatheCheckItem(LatheCheckState.Ok, $"Programa (pós {job.Dialect}, nº {job.ProgramNumber}, {offset}, {coolant})")];
    }

    private static IEnumerable<LatheCheckItem> Spindle(LatheJob job, IReadOnlyList<LatheOpResult> items, double? maxRpm)
    {
        var list = LatheJobInfo.OverSpindle(job, maxRpm)
            .Select(i => new LatheCheckItem(LatheCheckState.Warning, $"Op. {i + 1}: rotação acima do fuso", "op", i)).ToList();
        int warnings = items.Where(r => !r.Skipped && r.Result?.Operation is not null).SelectMany(r => r.Result!.Operation!.Warnings).Distinct().Count();
        string rpm = maxRpm is null ? "Rotação não conferida (máquina sem limite do fuso)" : "Rotação dentro do fuso";
        if (list.Count == 0)
        {
            list.Add(new LatheCheckItem(maxRpm is null ? LatheCheckState.Warning : LatheCheckState.Ok, $"{rpm} · avisos do gerador: {warnings}"));
        }

        return list;
    }

    /// <summary>
    /// Simula o programa gerado como o Code faz ao abrir o programa sozinho (bruto pelo comentário, pastilhas pelo cabeçalho:
    /// <see cref="SetupBinding.ProgramFirst"/>) e devolve as linhas dos G00 que entram no bruto. Null quando o programa não traz o
    /// bruto (não dá para simular).
    /// </summary>
    public static IReadOnlyList<int>? RapidsInStock(string program, CamDialect dialect = CamDialect.Fanuc) => ShapeChecks(program, dialect)?.Rapids;

    /// <summary>
    /// CODE-TORNO-01: o programa gerado simulado pela forma das ferramentas do cabeçalho (como o Code abre): G00 no material, aresta de
    /// trás, suporte e forma não conferida. Null quando o programa não traz o bruto.
    /// </summary>
    public static TurningCheckResult? ShapeChecks(string program, CamDialect dialect = CamDialect.Fanuc)
    {
        // CAM-CRITICOS-01: como o Code, a ferramenta aparece no primeiro ponto programado, e a chegada nele é conferida
        MachineSettings settings = MachineSettings.Default with { Machine = MachineKind.Lathe, StartUnknown = true };
        ProgramAnalysis analysis = ProgramAnalyzer.Analyze(program, dialect == CamDialect.Siemens ? Dialect.Siemens : Dialect.Fanuc, settings);
        if (ProgramStock.Read(program, MachineKind.Lathe, analysis.ToolPath.CuttingBounds) is null)
        {
            return null;
        }

        MachiningSetup setup = SetupBinding.ProgramFirst(null, MachineKind.Lathe, program, analysis.ToolPath.CuttingBounds);
        MaterialSimulationParts parts = SimulationFactory.Create(analysis, setup, program);
        if (parts.Bar is null)
        {
            return null;
        }

        return TurningChecks.Run(analysis.ToolPath.Moves, () => SimulationFactory.LatheStock(parts.Stock, analysis.ToolPath), analysis.ToolDiameterOf, setup.ToolOf);
    }
}
