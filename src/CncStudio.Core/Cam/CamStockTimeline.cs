using System.Diagnostics;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Geometry;
using CncStudio.Core.Scene;
using CncStudio.Core.Simulation;
using CncStudio.Core.Trajectory;

namespace CncStudio.Core.Cam;

/// <summary>Estado do bruto depois de uma operação do trabalho (CAM-STOCK-01).</summary>
public enum CamStockStatus
{
    /// <summary>Simulada: há o bruto depois dela.</summary>
    Ready,

    /// <summary>Operação desligada: o bruto passa igual.</summary>
    Disabled,

    /// <summary>Sem estado: a operação (ou uma anterior) não gera, ou o bruto, o zero ou o motor não permitem calcular.</summary>
    NoState,
}

/// <summary>Bruto depois de uma operação: o estado, o motivo quando não há, o volume tirado e o instantâneo do material.</summary>
public sealed class CamStockState
{
    internal CamStockState(int index, CamStockStatus status, string? reason)
    {
        Index = index;
        Status = status;
        Reason = reason;
    }

    /// <summary>Posição da operação no trabalho (0 = primeira).</summary>
    public int Index { get; }

    public CamStockStatus Status { get; }

    /// <summary>Motivo em pt-BR quando <see cref="Status"/> é <see cref="CamStockStatus.NoState"/>.</summary>
    public string? Reason { get; }

    /// <summary>Volume tirado por esta operação (mm³), na resolução da grade.</summary>
    public double RemovedVolume { get; internal set; }

    /// <summary>Volume que sobrou depois dela (mm³).</summary>
    public double Volume { get; internal set; }

    /// <summary>Tempo do cálculo desta operação (zero quando reaproveitada).</summary>
    public TimeSpan Elapsed { get; internal set; }

    /// <summary>True quando veio do cálculo anterior sem simular de novo.</summary>
    public bool Reused { get; internal set; }

    /// <summary>Percurso simulado da operação (null sem estado ou desligada).</summary>
    public ToolPath? Path { get; internal set; }

    /// <summary>CAM-AR-01: "começar no material" desta operação (null quando ela não pede).</summary>
    public StockStart? Start { get; internal set; }

    /// <summary>CAM-AR-01: aviso Conferir de "começar no material" (ajustada ou mantida no topo digitado); null quando não pede.</summary>
    public string? StartNote { get; internal set; }

    /// <summary>
    /// CAM-RAPIDO-01: rápidos (G0) desta operação que tiram material do bruto que sobrou das anteriores (a mesma conta do simulador
    /// do Code). Zero = nenhum. Colisão provável na máquina: ordem das operações ou alturas a conferir.
    /// </summary>
    public int RapidHits { get; internal set; }

    /// <summary>CAM-RAPIDO-01: ponto final do primeiro rápido no material, em coordenadas do programa (null sem rápido no material).</summary>
    public Point3? RapidPoint { get; internal set; }

    /// <summary>CAM-RAPIDO-01: texto do Erro do console (null sem rápido no material).</summary>
    public string? RapidNote => RapidHits == 0 || RapidPoint is not { } p ? null
        : $"Operação {Index + 1}: {RapidHits} {(RapidHits == 1 ? "rápido (G0) entra" : "rápidos (G0) entram")} no material que as operações anteriores ainda não tiraram (ex.: X{p.X:0.###} Y{p.Y:0.###} Z{p.Z:0.###}). Colisão provável: confira a ordem das operações ou as alturas (verificação, nunca garantia).";

    /// <summary>
    /// FLANGE-AVISOS-01: altura (mm) da parede que encosta na ferramenta acima do comprimento de corte dela; null = não passa, ou falta o
    /// comprimento no armário.
    /// </summary>
    public double? Wall { get; internal set; }

    /// <summary>FLANGE-AVISOS-01: texto do aviso da operação (null sem parede acima do corte).</summary>
    public string? WallNote { get; internal set; }

    internal string? Key { get; set; }

    internal HeightMap.Snapshot? MapSnapshot { get; set; }

    internal ulong[]? VoxelSnapshot { get; set; }

    /// <summary>CAM-FIXACOES-02: a forma de verdade depois da operação (<see cref="CamStockTimeline.Solid"/>).</summary>
    internal ulong[]? SolidSnapshot { get; set; }
}

/// <summary>
/// Bruto atualizado a cada operação de fresa do trabalho (CAM-STOCK-01): monta o bruto do trabalho (não do comentário BRUTO),
/// gera o programa de cada operação sozinha, simula sobre o bruto da anterior com o mesmo motor do Code (grade de alturas,
/// ou voxels com eixo rotativo e cilindro deitado) e guarda um instantâneo por operação. Nada é gravado: é recalculado.
/// Simulação é verificação, nunca garantia. Não é thread-safe: chamar numa tarefa só.
/// </summary>
public sealed partial class CamStockTimeline
{
    // Programa nº e G5x só do texto interno de cada operação: não mudam a geometria e nunca aparecem nem são salvos
    private const int InternalProgramNumber = 1;
    private const int InternalWorkOffset = 54;

    private readonly HeightMap.Snapshot? _initialMap;
    private readonly ulong[]? _initialVoxels;

    private CamStockTimeline(IReadOnlyList<CamStockState> states, string? problem, HeightMap? map, VoxelStock? voxels, string stockKey,
        Func<int, ToolProfile> profiles, double initialVolume, IReadOnlyList<JobOpResult>? items = null,
        HeightMap.Snapshot? initialMap = null, ulong[]? initialVoxels = null)
    {
        Items = items ?? [];
        States = states;
        Problem = problem;
        Map = map;
        Voxels = voxels;
        StockKey = stockKey;
        Profiles = profiles;
        InitialVolume = initialVolume;
        // CAM-STOCK-01b: o bruto inteiro é guardado antes de simular (quem cria passa o instantâneo); tirado aqui, depois da simulação,
        // era o bruto final e ShowAfter(−1) mostrava o fim do programa
        _initialMap = initialMap ?? map?.TakeSnapshot();
        _initialVoxels = initialVoxels ?? voxels?.TakeSnapshot();
    }

    /// <summary>
    /// CAM-AR-01: percurso de cada operação como foi simulado (já com "começar no material"); vazio quando não houve bruto. É o que o
    /// <see cref="CamJobBuilder.Build"/> usa no programa quando alguma operação começa no material.
    /// </summary>
    public IReadOnlyList<JobOpResult> Items { get; }

    /// <summary>CAM-AR-01: avisos Conferir de "começar no material", na ordem das operações.</summary>
    public IReadOnlyList<string> StartNotes => [.. States.Select(s => s.StartNote).OfType<string>()];

    /// <summary>CAM-RAPIDO-01: Erros de rápido no material, um por operação.</summary>
    public IReadOnlyList<string> RapidNotes => [.. States.Select(s => s.RapidNote).OfType<string>()];

    /// <summary>Um estado por operação do trabalho, na mesma ordem.</summary>
    public IReadOnlyList<CamStockState> States { get; }

    /// <summary>Motivo comum a todas as operações sem estado (bruto, zero); null quando o bruto foi montado.</summary>
    public string? Problem { get; }

    /// <summary>Material na grade de alturas (fresa 3 eixos); null com voxels ou sem bruto.</summary>
    public HeightMap? Map { get; }

    /// <summary>Material em voxels (eixo rotativo ou cilindro deitado); null na grade de alturas ou sem bruto.</summary>
    public VoxelStock? Voxels { get; }

    public bool UsesVoxels => Voxels is not null;

    /// <summary>
    /// CAM-FIXACOES-02: com sobra de outra fixação, a forma de verdade em cubinhos, para o 3D e o volume: mostra o bolsão que ficou de lado
    /// ou embaixo. As contas continuam no <see cref="Map"/>, que só vê de cima. Null = o <see cref="Map"/> já mostra tudo.
    /// </summary>
    public VoxelStock? Solid { get; private init; }

    private ulong[]? InitialSolid { get; init; }

    /// <summary>Perfil de cada ferramenta usado no corte (para desenhar a ferramenta igual).</summary>
    public Func<int, ToolProfile> Profiles { get; }

    /// <summary>Volume do bruto inteiro (mm³).</summary>
    public double InitialVolume { get; }

    /// <summary>Quantas operações foram simuladas neste cálculo (as reaproveitadas não contam).</summary>
    public int Simulated => States.Count(s => s.Status == CamStockStatus.Ready && !s.Reused);

    internal string StockKey { get; }

    /// <summary>
    /// Põe no material (<see cref="Map"/> ou <see cref="Voxels"/>) o bruto depois da operação <paramref name="index"/>
    /// (−1 = bruto inteiro). Operação desligada mostra o bruto da última com estado antes dela. False sem estado.
    /// </summary>
    public bool ShowAfter(int index)
    {
        if (Map is null && Voxels is null)
        {
            return false;
        }

        if (index < 0)
        {
            Apply(_initialMap, _initialVoxels, InitialSolid);
            return true;
        }

        if (index >= States.Count || States[index].Status == CamStockStatus.NoState)
        {
            return false;
        }

        for (int i = index; i >= 0; i--)
        {
            if (States[i].Status == CamStockStatus.Ready)
            {
                Apply(States[i].MapSnapshot, States[i].VoxelSnapshot, States[i].SolidSnapshot);
                return true;
            }
        }

        Apply(_initialMap, _initialVoxels, InitialSolid);
        return true;
    }

    private void Apply(HeightMap.Snapshot? map, ulong[]? voxels, ulong[]? solid)
    {
        if (Solid is not null && solid is not null)
        {
            Solid.Restore(solid);
        }

        if (Map is not null && map is not null)
        {
            Map.Restore(map);
        }

        if (Voxels is not null && voxels is not null)
        {
            Voxels.Restore(voxels);
        }
    }

    /// <summary>
    /// Calcula o bruto depois de cada operação. <paramref name="previous"/>: cálculo anterior do mesmo trabalho; os estados
    /// se repetem enquanto o bruto inicial e o programa de cada operação forem iguais, e o cálculo recomeça na primeira diferença.
    /// </summary>
    public static CamStockTimeline Compute(CamJob job, MachineProfile? machine, ToolBank? bank = null,
        int maxCellsPerSide = SimulationFactory.DesktopCells, CamStockTimeline? previous = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        Func<int, ToolProfile> flat = tool => ToolProfile.Flat(ProgramAnalysis.DefaultToolDiameter);
        (string? problem, StockSolid? solid, Point3 zero) = StockOf(job);
        if (problem is not null)
        {
            return Empty(job, problem, flat);
        }

        bool voxels = NeedsVoxels(job, solid!);
        (HeightMap? map, VoxelStock? stock) = Material(solid!, zero, voxels, maxCellsPerSide, job.Carried);
        VoxelStock? real = map is null ? null : job.Carried?.Voxels(solid!, zero, maxCellsPerSide);
        ulong[]? initialSolid = real?.TakeSnapshot();
        string stockKey = $"{(voxels ? "voxel" : "mapa")}|{maxCellsPerSide}|{solid}|{zero}|{job.Carried?.Key}";

        // perfil das ferramentas como o pacote do CAM leva ao Code (tipo, raio de canto, ângulo); sem banco, topo reto
        CamHandoff handoff = CamHandoff.Create(job, "", machine, bank);
        Func<int, double, ToolProfile?>? package = CamHandoffCode.PackageProfiles(handoff);
        // CAM-AR-01: só confia no bruto simulado quando a forma de cada ferramenta é conhecida pelo banco (topo reto suposto
        // tiraria material demais com fresa de ponta redonda: o bruto simulado ficaria mais baixo que o real)
        HashSet<int> knownShape = [.. handoff.Tools.Where(t => t.Type is { } code && BankToolTypes.FromCode(code) is not null).Select(t => t.Number)];
        // CAM-RESTO3D-01: a fresa em V do Chanfro não é tipo do armário, mas a forma dela é conhecida (cone do ângulo digitado)
        HashSet<int> knownShape3D = [.. knownShape, .. handoff.Tools.Where(t => t.Type == CamHandoff.VCutterType).Select(t => t.Number)];
        var cutBy = new List<int>();
        Dialect dialect = job.Dialect == CamDialect.Siemens ? Dialect.Siemens : Dialect.Fanuc;
        // CAM-ACHADOS-01: o Ø de cada T é o da operação (como o pacote leva ao Code), não o do comentário da troca; sem isso uma
        // broca cujo nome não traz "D9" virava a fresa padrão Ø10 no bruto e a peça × bruto acusava gouge falso no furo
        MachineSettings settings = CamHandoffCode.ApplyDiameters(
            MachineSettings.Default with { Machine = MachineKind.Mill, PartFrame = RotaryPartFrame.From(CamRotaryCenter.InProgram(job, machine)) }, handoff);
        var options = new PostOptions(job.Dialect, job.Name, InternalProgramNumber, InternalWorkOffset, job.Coolant, machine);

        var built = new List<JobOpResult>(CamJobBuilder.BuildOperations(job, machine));
        HeightMap.Snapshot? initialMap = map?.TakeSnapshot();
        ulong[]? initialVoxels = stock?.TakeSnapshot();
        var states = new List<CamStockState>(built.Count);
        double initialVolume = real?.ExactVolume() ?? VolumeOf(map, stock);
        double volume = initialVolume;
        bool reuse = previous is not null && previous.StockKey == stockKey && previous.Problem is null;
        Func<int, double> lastDiameters = _ => ProgramAnalysis.DefaultToolDiameter;
        int? blockedBy = null;
        (StockStart? Start, string? Note) startOf;
        for (int i = 0; i < built.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            JobOpResult item = built[i];
            if (blockedBy is { } b)
            {
                states.Add(new CamStockState(i, CamStockStatus.NoState, $"Operação {b + 1} anterior sem estado.") { Volume = volume });
                reuse = false;
                continue;
            }

            if (item.Skipped)
            {
                var off = new CamStockState(i, CamStockStatus.Disabled, null) { Volume = volume, Key = "desligada" };
                reuse = reuse && Same(previous!, i, off.Key);
                states.Add(off);
                continue;
            }

            // CAM-RESTO-01: o desbaste de resto gera agora, sobre o bruto depois das operações anteriores
            if (job.Operations[i].PocketParams is { Rest: true } && item.Error == CamOperations.RestUnavailable)
            {
                item = RestInMaterial(job, machine, i, item, map, initialMap, stock, initialVoxels, states, knownShape, cutBy, zero);
                built[i] = item;
            }
            else if (item.Error == CamSurface3D.RestUnavailable)
            {
                // CAM-RESTO3D-01: idem para o resto 3D, com a sobra da operação de origem
                item = Rest3DInMaterial(job, machine, i, built, map, initialMap, states, knownShape3D, cutBy, zero, cancellationToken);
                built[i] = item;
            }

            if (!item.Ok)
            {
                states.Add(new CamStockState(i, CamStockStatus.NoState, item.Error ?? "A operação não gera.") { Volume = volume });
                blockedBy = i;
                reuse = false;
                continue;
            }

            if (job.Operations[i].TopFromStock && job.Operations[i].PocketParams is not { Rest: true })
            {
                (item, StockStart? start, string? note) = StartInMaterial(job, machine, i, item, map, initialMap, stock, initialVoxels, states, knownShape, cutBy, zero);
                built[i] = item;
                startOf = (start, note);
            }
            else
            {
                startOf = (null, null);
            }

            cutBy.Add(job.Operations[i].Tool.Number);
            IReadOnlyList<CamOperation> placed = CamJobZero.Translate([item.Result!.Operation!], zero);
            string text = CamPost.Generate(placed, options);
            // FLANGE-AVISOS-01: o comprimento de corte não está no programa; mudou no armário, a operação é conferida de novo
            double? cuttingLength = CuttingLengthOf(job.Operations[i], bank);
            string key = text + FormattableString.Invariant($"|corte {cuttingLength}");
            CamStockState? before = reuse && Same(previous!, i, key) ? previous!.States[i] : null;
            if (before is not null)
            {
                var again = new CamStockState(i, CamStockStatus.Ready, null)
                {
                    Key = key, MapSnapshot = before.MapSnapshot, VoxelSnapshot = before.VoxelSnapshot, SolidSnapshot = before.SolidSnapshot, Path = before.Path,
                    RemovedVolume = before.RemovedVolume, Volume = before.Volume, Reused = true, Start = startOf.Start, StartNote = startOf.Note,
                    RapidHits = before.RapidHits, RapidPoint = before.RapidPoint, Wall = before.Wall, WallNote = before.WallNote,
                };
                volume = before.Volume;
                states.Add(again);
                continue;
            }

            reuse = false;
            var watch = Stopwatch.StartNew();
            ProgramAnalysis analysis = ProgramAnalyzer.Analyze(text, dialect, settings, cancellationToken);
            ToolPath path = analysis.ToolPath;
            lastDiameters = analysis.ToolDiameterOf;
            Func<int, ToolProfile> profiles = SimulationFactory.MillProfiles(null, analysis.ToolDiameterOf, package);
            CamStockState? last = LastReady(states);
            IMaterialSimulation simulation = stock is not null
                ? new VoxelSimulator(stock, path, profiles)
                : new MaterialSimulator(map!, path.Moves, profiles, SimulationFactory.RotatedMoveSkipper(path));

            // o construtor do simulador volta ao bloco inteiro: recoloca o bruto da operação anterior (ou a sobra da outra fixação)
            map?.Restore(last?.MapSnapshot ?? initialMap!);
            stock?.Restore(last?.VoxelSnapshot ?? initialVoxels!);

            simulation.RunToEnd();
            double now = real is null ? VolumeOf(map, stock) : 0;
            if (real is not null)
            {
                real.Restore(initialSolid!);
                now = initialVolume - real.CutAbove(map!, initialMap!);
            }

            IReadOnlyList<int> rapids = simulation.RapidCollisions;
            Point3? rapidPoint = rapids.Count > 0 && rapids[0] < path.Moves.Count
                ? simulation.RapidCollisionLine(rapids[0]) == path.Moves[rapids[0]].LineNumber ? path.Moves[rapids[0]].End : path.Moves[rapids[0]].Start : null;
            HeightMap.Snapshot? after = map?.TakeSnapshot();
            double? wall = null;
            if (map is not null && cuttingLength is { } cut)
            {
                map.Restore(last?.MapSnapshot ?? initialMap!);
                wall = WallAboveCut(map, path, profiles(job.Operations[i].Tool.Number), cut, cancellationToken);
                map.Restore(after!);
            }

            states.Add(new CamStockState(i, CamStockStatus.Ready, null)
            {
                Key = key, Path = path, MapSnapshot = after, VoxelSnapshot = stock?.TakeSnapshot(), SolidSnapshot = real?.TakeSnapshot(),
                RemovedVolume = Math.Max(0, volume - now), Volume = now, Elapsed = watch.Elapsed, Start = startOf.Start, StartNote = startOf.Note,
                RapidHits = rapids.Count, RapidPoint = rapidPoint, Wall = wall,
                WallNote = wall is { } w ? CamJobValidation.WallText(job.Operations[i], w, cuttingLength!.Value) : null,
            });
            volume = now;
        }

        Func<int, ToolProfile> drawProfiles = SimulationFactory.MillProfiles(null, lastDiameters, package);
        var timeline = new CamStockTimeline(states, null, map, stock, stockKey, drawProfiles, initialVolume, built, initialMap, initialVoxels) { Solid = real, InitialSolid = initialSolid };
        return timeline;
    }

    /// <summary>
    /// CAM-AR-01: mede o material que sobrou na área da operação (bruto depois da última com estado) e gera de novo com as alturas
    /// ajustadas. Qualquer dúvida (voxel, forma de ferramenta desconhecida, tipo que não usa, sem material) mantém o topo digitado.
    /// </summary>
    private static (JobOpResult Item, StockStart? Start, string? Note) StartInMaterial(CamJob job, MachineProfile? machine, int i, JobOpResult item,
        HeightMap? map, HeightMap.Snapshot? initialMap, VoxelStock? stock, ulong[]? initialVoxels, List<CamStockState> states, HashSet<int> knownShape,
        List<int> cutBy, Point3 zero)
    {
        CamOperationSpec spec = job.Operations[i];
        if (!CamStockStart.Applies(spec.Kind))
        {
            return (item, null, CamStockStart.KeptNote(i, "só Faceamento, Contorno e Bolsão"));
        }

        if (map is null && (stock is null || spec.Face is not null))
        {
            return (item, null, CamStockStart.KeptNote(i, FacedNote));
        }

        foreach (int t in cutBy.Append(spec.Tool.Number))
        {
            if (!knownShape.Contains(t))
            {
                return (item, null, CamStockStart.KeptNote(i, $"forma da ferramenta T{t} desconhecida: escolha-a no banco"));
            }
        }

        CamStockState? last = LastReady(states);
        HeightMap view = TopBefore(map, initialMap, stock, initialVoxels, last);
        double? top = CamStockStart.MaterialTop(view, item.Result!.Operation!, zero, spec.Levels.SafeZ);
        StockStart start = CamStockStart.Adjust(spec.Levels, top, CamStockStart.ClearanceFor(view)) with { FromOperation = last?.Index ?? -1 };
        if (!start.Adjusted)
        {
            // CAM-ACHADOS-01: material acima do topo digitado também diz o motivo (antes ficava sem texto e a tela dizia só "não aplicado")
            return start.Reason is { } why ? (item, start, CamStockStart.KeptNote(i, why))
                : CamStockStart.AboveReason(spec.Levels, start) is { } above ? (item, start, CamStockStart.KeptNote(i, above))
                : (item, start, null);
        }

        OperationResult again = CamJobBuilder.BuildOne(job, spec with { Levels = start.Levels }, machine, i);
        return again.Ok
            ? (new JobOpResult(i, false, again), start, CamStockStart.AdjustedNote(i, start))
            : (item, start, CamStockStart.KeptNote(i, again.Error ?? "não gerou com as alturas novas"));
    }

    /// <summary>
    /// CAM-RESTO-01: gera o desbaste de resto com o bruto depois da última operação com estado. Sem grade de alturas (voxel) ou com
    /// ferramenta de forma desconhecida antes (o bruto simulado poderia ficar mais baixo que o real), não gera: erro na operação.
    /// </summary>
    private static JobOpResult RestInMaterial(CamJob job, MachineProfile? machine, int i, JobOpResult item, HeightMap? map,
        HeightMap.Snapshot? initialMap, VoxelStock? stock, ulong[]? initialVoxels, List<CamStockState> states, HashSet<int> knownShape,
        List<int> cutBy, Point3 zero)
    {
        if (map is null && (stock is null || job.Operations[i].Face is not null))
        {
            return new JobOpResult(i, false, new OperationResult(null, "Desbaste de resto: " + FacedNote + "."));
        }

        foreach (int t in cutBy)
        {
            if (!knownShape.Contains(t))
            {
                return new JobOpResult(i, false, new OperationResult(null, $"Desbaste de resto: a forma da ferramenta T{t} é desconhecida e o resto simulado não seria confiável. Escolha-a no banco."));
            }
        }

        CamStockState? last = LastReady(states);
        HeightMap view = TopBefore(map, initialMap, stock, initialVoxels, last);
        CamOperationSpec spec = job.Operations[i];
        var rest = RestStock.From(view, zero);
        return new JobOpResult(i, false, CamJobBuilder.BuildOne(job, spec with { PocketParams = spec.PocketParams! with { RestMaterial = rest } }, machine, i));
    }

    /// <summary>
    /// CAM-RESTO3D-01: gera o resto 3D com a sobra que a operação de origem tem neste ponto do programa. Sem grade de alturas, com face
    /// girada ou com ferramenta de forma desconhecida antes, não gera e diz o motivo.
    /// </summary>
    private static JobOpResult Rest3DInMaterial(CamJob job, MachineProfile? machine, int i, IReadOnlyList<JobOpResult> built, HeightMap? map,
        HeightMap.Snapshot? initialMap, List<CamStockState> states, HashSet<int> knownShape, List<int> cutBy, Point3 zero, CancellationToken cancel)
    {
        JobOpResult Fail(string why) => new(i, false, new OperationResult(null, SurfaceRest.Prefix + why));
        if (map is null)
        {
            return Fail(CamRest3D.NeedsHeights);
        }

        if (job.PartMesh is not { } mesh)
        {
            return new JobOpResult(i, false, new OperationResult(null, CamSurface3D.NoMesh));
        }

        foreach (int t in cutBy)
        {
            if (!knownShape.Contains(t))
            {
                return Fail(CamRest3D.UnknownShape(t));
            }
        }

        CamOperationSpec spec = job.Operations[i];
        int source = CamRest3D.SourceOf(job, i);
        if (source < 0)
        {
            return Fail("a operação de origem não existe mais. Apague esta operação e use \"Usinar resto\" de novo.");
        }

        if (source > i || states[source].Status != CamStockStatus.Ready)
        {
            return Fail(source > i ? $"precisa vir depois da operação de origem (op. {source + 1})." : $"a operação de origem (op. {source + 1}) está desligada.");
        }

        // o bruto até aqui, como se o programa acabasse na operação anterior
        var before = new CamStockTimeline([.. states], null, map, null, "", _ => ToolProfile.Flat(ProgramAnalysis.DefaultToolDiameter), 0, null, initialMap);
        if (CamStockCompare.Create(before, job, mesh, out string? problem) is not { } compare)
        {
            return Fail(CamWarning.LowerFirst(problem ?? "sem bruto por operação."));
        }

        cancel.ThrowIfCancellationRequested();
        if (CamLeftover.Create(before, job, compare).After(states.Count - 1) is not { } left)
        {
            return Fail("sem bruto por operação.");
        }

        RestArea3D? previous = Enumerable.Range(0, i).Where(k => CamRest3D.SourceOf(job, k) == source).Select(k => built[k].RestArea).LastOrDefault(a => a is not null);
        var area = RestArea3D.From(map, left, source, job.Operations[source], zero, previous);
        Surface3DParams p = spec.Surface3D!;
        return new JobOpResult(i, false, CamJobBuilder.BuildOne(job, spec with { Surface3D = p with { Rest = p.Rest! with { Area = area, Cancel = cancel } } }, machine, i)) { RestArea = area };
    }

    /// <summary>
    /// CAM-VOXEL-01: com voxel, resto e "começar no material" valem em operação sem face girada (vista de cima do bruto); em face
    /// girada ainda não.
    /// </summary>
    internal const string FacedNote = "em face girada (ou com o bruto em voxel sem vista de cima) ainda não vale; fica pelo digitado";

    /// <summary>
    /// Material antes da operação visto de cima: a grade restaurada ou, com voxel, a vista de cima do voxel no estado da última
    /// operação com estado (CAM-VOXEL-01).
    /// </summary>
    private static HeightMap TopBefore(HeightMap? map, HeightMap.Snapshot? initialMap, VoxelStock? stock, ulong[]? initialVoxels, CamStockState? last)
    {
        if (map is not null)
        {
            map.Restore(last?.MapSnapshot ?? initialMap!);
            return map;
        }

        stock!.Restore(last?.VoxelSnapshot ?? initialVoxels!);
        return stock.TopMap();
    }

    /// <summary>
    /// CAM-VOXEL-01: o material como está agora visto de cima: a própria grade ou, com voxel, a vista de cima tirada dele (nova a
    /// cada chamada). Null sem bruto.
    /// </summary>
    public HeightMap? TopView() => Map ?? Voxels?.TopMap();

    private static CamStockTimeline Empty(CamJob job, string problem, Func<int, ToolProfile> profiles)
    {
        var states = new List<CamStockState>(job.Operations.Count);
        for (int i = 0; i < job.Operations.Count; i++)
        {
            states.Add(new CamStockState(i, CamStockStatus.NoState, problem));
        }

        return new CamStockTimeline(states, problem, null, null, "", profiles, 0);
    }

    private static bool Same(CamStockTimeline previous, int index, string key) =>
        index < previous.States.Count && previous.States[index].Key == key;

    private static CamStockState? LastReady(List<CamStockState> states)
    {
        for (int i = states.Count - 1; i >= 0; i--)
        {
            if (states[i].Status == CamStockStatus.Ready)
            {
                return states[i];
            }
        }

        return null;
    }

    /// <summary>Bruto do trabalho e zero; ou o motivo de não haver bruto por operação.</summary>
    private static (string? Problem, StockSolid? Solid, Point3 Zero) StockOf(CamJob job)
    {
        StockCheck check = CamJobStock.Check(job);
        if (check.NotDefined)
        {
            return (CamJobInfo.StockMissing + ".", null, default);
        }

        if (CamJobStock.IncompleteReason(check) is { } why)
        {
            return (CamJobStock.IncompletePrefix + ": " + why + ".", null, default);
        }

        if (check.Solid is not { } solid)
        {
            return (CamJobStock.IncompletePrefix + ".", null, default);
        }

        if (solid.Kind == StockSolidKind.Step)
        {
            return ("Bruto STEP: o bruto por operação ainda não usa bruto STEP.", null, default);
        }

        if (CamJobZero.Position(job) is not { } zero)
        {
            return ("Zero da peça incompleto: sem ele não há bruto por operação.", null, default);
        }

        return (null, solid, zero);
    }

    /// <summary>Voxels se alguma operação ligada gira a peça (face girada, texto no cilindro) ou se o bruto redondo está deitado.</summary>
    internal static bool NeedsVoxels(CamJob job, StockSolid solid) =>
        job.Operations.Any(s => s.Enabled && (s.Face is not null || s.Kind == JobOpKind.WrapText))
        || (solid.Kind is StockSolidKind.Cylinder or StockSolidKind.Tube && solid.Axis != StockAxis.Z);

    private static (HeightMap? Map, VoxelStock? Voxels) Material(StockSolid s, Point3 zero, bool voxels, int maxCellsPerSide, CarriedStock? carried)
    {
        // referencial do programa: o sólido do trabalho menos o zero (a mesma conta que desloca as operações)
        double x0 = s.MinX - zero.X, x1 = s.MaxX - zero.X, y0 = s.MinY - zero.Y, y1 = s.MaxY - zero.Y, z0 = s.MinZ - zero.Z, z1 = s.MaxZ - zero.Z;
        double cx = (x0 + x1) / 2, cy = (y0 + y1) / 2, cz = (z0 + z1) / 2;
        double outer = s.Diameter / 2, inner = s.Kind == StockSolidKind.Tube ? s.InnerDiameter / 2 : 0;
        bool round = s.Kind is StockSolidKind.Cylinder or StockSolidKind.Tube;
        if (voxels)
        {
            Bounds3 box = Bounds3.Empty.Include(new Point3(x0, y0, z0)).Include(new Point3(x1, y1, z1));
            Func<double, double, double, bool>? shape = null;
            if (round)
            {
                StockAxis axis = s.Axis;
                shape = (x, y, z) =>
                {
                    (double u, double v) = axis switch { StockAxis.X => (y - cy, z - cz), StockAxis.Y => (x - cx, z - cz), _ => (x - cx, y - cy) };
                    double d = Math.Sqrt((u * u) + (v * v));
                    return d <= outer && d >= inner;
                };
            }

            else if (carried is not null)
            {
                shape = (x, y, z) => carried.Has(x + zero.X, y + zero.Y, z + zero.Z);
            }

            (int perSide, long total) = SimulationFactory.VoxelLimits(maxCellsPerSide);
            return (null, new VoxelStock(box, VoxelStock.ChooseVoxelSize(box, perSide, total), shape));
        }

        HeightMap map = HeightMap.CreateForStock(Stock.Block(x0, x1, y0, y1, z0, z1), maxCellsPerSide);
        if (round)
        {
            map.SetMaterialShape((x, y) =>
            {
                double d = Math.Sqrt(((x - cx) * (x - cx)) + ((y - cy) * (y - cy)));
                return d <= outer && d >= inner;
            });
        }

        carried?.LoadTop(map, zero);
        return (map, null);
    }

    private static double VolumeOf(HeightMap? map, VoxelStock? voxels)
    {
        if (voxels is not null)
        {
            return voxels.Volume;
        }

        if (map is null)
        {
            return 0;
        }

        double sum = 0;
        ReadOnlySpan<float> heights = map.Heights;
        for (int row = 0; row < map.Rows; row++)
        {
            for (int column = 0; column < map.Columns; column++)
            {
                if (!map.IsEmptyCell(column, row))
                {
                    sum += Math.Max(0, heights[(row * map.Columns) + column] - map.BottomZ);
                }
            }
        }

        return sum * map.CellSize * map.CellSize;
    }
}
