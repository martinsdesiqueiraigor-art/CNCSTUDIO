using CncStudio.Core.Cam3D;

namespace CncStudio.Core.Cam;

/// <summary>Uma fixação calculada: o trabalho já com o bruto dela, o programa só dela, os avisos e a sobra para a seguinte.</summary>
public sealed record FixtureResult(CamJob Job, JobBuild Build, IReadOnlyList<CamWarning> Warnings, JobStockShape? Next)
{
    /// <summary>CAM-FIXACOES-02: a forma da sobra para a seguinte; null = bloco simples, só pelas medidas.</summary>
    public CarriedStock? Carried { get; init; }

    internal string Key { get; init; } = "";
}

/// <summary>
/// CAM-FIXACOES-01: as fixações calculadas em ordem, cada uma sobre a sobra da anterior, e o programa com todas. Demora (simula o material):
/// chamar fora da tela, com uma cópia do trabalho. O que não mudou vem de <c>previous</c>.
/// </summary>
public sealed class CamFixtureChain
{
    private readonly MachineProfile? _machine;
    private readonly ToolBank? _bank;
    private readonly TriangleMesh? _part;

    private CamFixtureChain(IReadOnlyList<FixtureResult> items, JobBuild whole, MachineProfile? machine, ToolBank? bank, TriangleMesh? part)
    {
        Items = items;
        Whole = whole;
        _machine = machine;
        _bank = bank;
        _part = part;
    }

    public IReadOnlyList<FixtureResult> Items { get; }

    /// <summary>Avisos da fixação, com os que dependem das outras (posição, posição de parada, batente).</summary>
    public static IReadOnlyList<CamWarning> WarningsOf(CamJob job, FixtureResult item, int index, MachineProfile? machine) =>
        [.. item.Warnings, .. CamWarnings.OfFixture(CamFixtures.Open(job, index), machine)];

    /// <summary>O programa com todas as fixações e o M00 entre elas; sem texto, os erros dizem por quê.</summary>
    public JobBuild Whole { get; }

    /// <summary>Pacote para o Code do programa com todas: bruto e zero são os da primeira fixação; as ferramentas, de todas.</summary>
    public CamHandoff Handoff(string program) => CamHandoff.Create(Items[0].Job, program, _machine, _bank) with
    {
        Tools = [.. Items.SelectMany(i => CamHandoff.Create(i.Job, program, _machine, _bank).Tools).DistinctBy(t => (t.Number, t.Diameter))],
    };

    /// <param name="part">Malha da peça como veio do arquivo, sem giro nenhum (null = sem ela).</param>
    /// <param name="fine">Leitura fina da peça para o acabamento 3D da fixação (null = a malha de sempre).</param>
    public static CamFixtureChain Compute(CamJob job, MachineProfile? machine, ToolBank? bank, TriangleMesh? part, Func<CamJob, CamFinePart?>? fine = null,
        CamFixtureChain? previous = null, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        IReadOnlyList<CamJob> all = CamFixtures.All(job);
        string profile = machine is null ? "" : MachineProfileJson.Serialize(machine);
        bool reuse = previous is not null && ReferenceEquals(previous._bank, bank) && ReferenceEquals(previous._part, part);
        var items = new List<FixtureResult>();
        for (int k = 0; k < all.Count; k++)
        {
            cancel.ThrowIfCancellationRequested();
            CamJob one = all[k];
            one.RegionNames = []; // o nome não muda o corte: trocar um não refaz a conta
            if (k > 0)
            {
                one.SetStock(null, items[k - 1].Next);
                one.Carried = items[k - 1].Carried;
            }

            // os giros da seguinte viram a sobra: entram na conta do que mudou
            IReadOnlyList<ModelTurn> next = k + 1 < all.Count ? CamFixtures.Place(job, k + 1).Turns : [];
            string key = $"{CamJobJson.ToJson(one)}|{string.Join(',', next)}|{profile}|{one.Carried?.Key}";
            if (reuse && k < previous!.Items.Count && previous.Items[k].Key == key)
            {
                items.Add(previous.Items[k]);
                continue;
            }

            if (part is not null && one.PartStep is { } step)
            {
                one.PartMesh = CamJobPart.Place(part, step.Turns, step.TopAtZero);
                one.FinePart = fine?.Invoke(one);
            }

            items.Add(One(one, machine, bank, next, k + 1 < all.Count ? all[k + 1] : null, cancel) with { Key = key });
        }

        return new CamFixtureChain(items, WholeProgram(job, items, machine, bank), machine, bank, part);
    }

    private static FixtureResult One(CamJob job, MachineProfile? machine, ToolBank? bank, IReadOnlyList<ModelTurn> turns, CamJob? next, CancellationToken cancel)
    {
        CamStockTimeline? timeline = job.Operations.Count == 0 ? null : CamStockTimeline.Compute(job, machine, bank, cancellationToken: cancel);
        JobBuild build = CamJobBuilder.BuildFrom(job, machine, timeline, bank);
        PathReport? path = null;
        IReadOnlyList<CamStockCompareSummary>? compare = null;
        if (timeline is not null)
        {
            path = PathCheck.Run(job, build, machine, bank, timeline, job.PartMesh, cancel);
            lock (timeline)
            {
                compare = CamStockCompare.Create(timeline, job, job.PartMesh, out _)?.Summary();
            }
        }

        IReadOnlyList<CamWarning> warnings = CamWarnings.List(new CamWarningInput(job, build)
        {
            Machine = machine, Bank = bank, Path = path, Compare = compare, States = timeline?.States, StlPrecision = true,
        });
        return CamFixtures.LeftoverBox(job, timeline) is not { } box ? new FixtureResult(job, build, warnings, null)
            : new FixtureResult(job, build, warnings, CamFixtures.Leftover(job, box, turns)) { Carried = next is null ? null : CarriedStock.From(job, timeline, box.Low, box.High, turns, next) };
    }

    private static JobBuild WholeProgram(CamJob job, List<FixtureResult> items, MachineProfile? machine, ToolBank? bank)
    {
        var errors = new List<string>(CamFixtures.PlanProblems(job));
        for (int k = 0; k < items.Count; k++)
        {
            FixtureResult one = items[k];
            string[] missing = [.. one.Warnings.Where(w => w.Level == CamWarningLevel.Missing).Select(w => w.Full)];
            errors.AddRange((missing.Length > 0 ? missing : one.Build.Errors).Select(e => $"Fixação {k + 1}: {e}"));
            errors.AddRange(one.Job.Operations.Select((o, i) => CamJobInfo.AdaptiveDepth(i, o, bank).Error).OfType<string>().Select(e => $"Fixação {k + 1}: {e}"));
            if (k > 0 && items[k - 1].Next is null)
            {
                errors.Add($"Fixação {k + 1}: a sobra da fixação {k} não foi calculada");
            }
        }

        if (errors.Count > 0)
        {
            return new JobBuild("", [], [], [.. errors.Distinct()], []);
        }

        var blocks = new List<(int, string?, string?, IReadOnlyList<CamOperation>)>();
        for (int k = 0; k < items.Count; k++)
        {
            CamJob one = items[k].Job;
            blocks.Add((one.WorkOffset!.Value, k == 0 ? null : CamFixtures.StopText(job, k),
                k == 0 ? null : CamFixtures.StepNote(items[k - 1].Job, one, k + 1, CamFixtures.Place(job, k).Turns), CamJobZero.Translate(items[k].Build.Operations, CamJobZero.Position(one)!.Value)));
        }

        CamJob first = items[0].Job;
        List<CamOperation> operations = [.. blocks.SelectMany(b => b.Item4)];
        var options = new PostOptions(first.Dialect, first.Name, first.ProgramNumber ?? 0, first.WorkOffset!.Value, first.Coolant, machine)
        {
            ZeroNote = CamJobZero.HeaderNote(first),
            SideNotes = [.. items.Skip(1).Select(i => CamJobZero.HeaderNote(i.Job)).OfType<string>()],
            StockNote = CamHandoffProgram.StockNote(HandoffStock.InProgram(first)),
            ToolNotes = [.. items.SelectMany(i => CamHandoff.Create(i.Job, "", machine, bank).Tools).Select(CamHandoffProgram.ToolNote).Distinct()],
        };
        return new JobBuild(CamPost.GenerateFixtures(blocks, options), operations, [], [], [.. CamPost.Check(operations, machine)]);
    }
}
