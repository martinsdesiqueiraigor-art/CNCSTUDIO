using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Geometry;
using CncStudio.Core.Rendering;
using CncStudio.Core.Scene;
using CncStudio.Core.Setup;
using CncStudio.Core.Simulation;
using CncStudio.Core.Trajectory;

namespace CncStudio.Core.Cam;

/// <summary>Trecho pintado no desenho do Perfil (X = Z do desenho, Y = raio) e a operação que o deixou.</summary>
public sealed record LathePaintedSegment(int Operation, Point2 A, Point2 B);

/// <summary>Área que uma operação tirou, no desenho do Perfil (X = Z do desenho, Y = raio).</summary>
public sealed record LathePaintedArea(int Operation, IReadOnlyList<Point2> Points);

/// <summary>
/// CAM-TORNO-PADRAO-01: a barra depois de cada operação do trabalho de torno e a trajetória separada por operação em corte, entrada e
/// rápido. Sai do programa gerado, pelo mesmo simulador do Code. Só exibição: não mexe no programa. Simulação é verificação, nunca garantia.
/// </summary>
public sealed class LatheStockTimeline
{
    /// <summary>Tolerância (mm) do perfil desenhado.</summary>
    private const double DrawTolerance = 0.02;

    private readonly TurningStock _bar;
    private readonly TurningStock.Snapshot _initial;
    private readonly List<(int Operation, TurningStock.Snapshot After)> _states;
    private readonly IReadOnlyList<int> _owners;

    private LatheStockTimeline(TurningStock bar, TurningStock.Snapshot initial, List<(int, TurningStock.Snapshot)> states, IReadOnlyList<int> owners, IReadOnlyList<CamOperationPath> paths, double zShift)
    {
        (_bar, _initial, _states, _owners, Paths, ZShift) = (bar, initial, states, owners, paths, zShift);
    }

    /// <summary>Trajetória de cada operação que está no programa, em coordenadas do programa (X = raio, Y = 0, Z).</summary>
    public IReadOnlyList<CamOperationPath> Paths { get; }

    /// <summary>Quanto o programa está deslocado em Z do desenho do perfil (<see cref="LatheZero.Shift"/>).</summary>
    public double ZShift { get; }

    /// <summary>O mesmo, a partir do trabalho e do programa gerado dele. Programa com erro = null.</summary>
    public static LatheStockTimeline? Compute(LatheJob job, LatheBuild build, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(build);
        if (!build.Ok)
        {
            return null;
        }

        LatheOpResult[] on = [.. build.Items.Where(x => !x.Skipped && x.Ok)];
        return Compute(build.Program, [.. on.Select(x => (x.Index, x.Result!.Operation!.Name))], job.Dialect == CamDialect.Siemens,
            on.Where(x => job.Operations[x.Index].Kind == LatheOpKind.Drilling).Select(x => x.Index).ToHashSet(), LatheZero.Shift(job), cancel);
    }

    /// <summary>
    /// Simula o programa operação por operação. <paramref name="operations"/>: posição e nome das que estão no programa, em ordem;
    /// <paramref name="drilling"/>: as furações, em que a descida inteira é entrada, como na fresa. Null = nada para mostrar.
    /// </summary>
    public static LatheStockTimeline? Compute(string program, IReadOnlyList<(int Index, string Name)> operations, bool siemens, IReadOnlySet<int> drilling,
        double zShift = 0, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(drilling);
        IReadOnlyList<(int Index, int Line)> starts = CamOperationPaths.Starts(program, operations, siemens);
        ProgramAnalysis analysis = ProgramAnalyzer.Analyze(program, siemens ? Dialect.Siemens : Dialect.Fanuc, MachineSettings.Default with { Machine = MachineKind.Lathe }, cancel);
        ToolPath path = analysis.ToolPath;
        if (path.Moves.Count == 0 || starts.Count == 0)
        {
            return null;
        }

        MachiningSetup setup = SetupBinding.ProgramFirst(null, MachineKind.Lathe, program, path.CuttingBounds);
        int[] slots = [.. path.Moves.Select(m => CamOperationPaths.SlotOf(starts, m.LineNumber))];

        // no lugar do T vai um número por operação: a barra guarda quem cortou cada superfície
        var owners = new List<(int Slot, int Tool)>();
        var moves = new Move[path.Moves.Count];
        for (int i = 0; i < moves.Length; i++)
        {
            (int, int) who = (slots[i], path.Moves[i].Tool);
            int id = owners.IndexOf(who);
            if (id < 0)
            {
                id = owners.Count;
                owners.Add(who);
            }

            moves[i] = path.Moves[i] with { Tool = id + 1 };
        }

        int ToolOf(int id) => id > 0 && id <= owners.Count ? owners[id - 1].Tool : 0;
        TurningSimulator Simulator() => new(SimulationFactory.Create(analysis, setup, program).Bar!, moves, id => analysis.ToolDiameterOf(ToolOf(id)),
            id => LatheToolShape.CutOf(setup.ToolOf(ToolOf(id))), id => LatheToolShape.CuttingInsert(setup.ToolOf(ToolOf(id))));

        TurningSimulator simulator = Simulator();
        TurningStock bar = simulator.Stock;
        TurningStock.Snapshot initial = bar.TakeSnapshot();
        TurningStock.Snapshot last = initial;
        var emptied = new ushort[bar.Slices];
        var states = new List<(int, TurningStock.Snapshot)>();
        for (int i = 0; i < moves.Length; i++)
        {
            if (i + 1 < moves.Length && slots[i + 1] == slots[i])
            {
                continue;
            }

            cancel.ThrowIfCancellationRequested();
            simulator.RunToMove(i + 1);
            TurningStock.Snapshot now = bar.TakeSnapshot();
            for (int k = 0; k < emptied.Length; k++)
            {
                // a face que sobra ao lado de uma fatia que acabou é de quem a esvaziou, não de quem tinha furado antes
                if (now.Outer[k] <= now.Inner[k])
                {
                    emptied[k] = last.Outer[k] > last.Inner[k] ? (ushort)moves[i].Tool : emptied[k];
                    now.InnerTool[k] = now.OuterTool[k] = emptied[k];
                }
            }

            last = now;
            if (slots[i] >= 0)
            {
                states.Add((starts[slots[i]].Index, now));
            }
        }

        double[] arrivals = Arrivals(Simulator(), moves, i => slots[i] >= 0 && drilling.Contains(starts[slots[i]].Index), cancel);
        return new LatheStockTimeline(bar, initial, states, [.. owners.Select(o => o.Slot < 0 ? -1 : starts[o.Slot].Index)], Split(path, starts, slots, arrivals), zShift);
    }

    /// <summary>
    /// Quanto de cada movimento em avanço é entrada (mm desde o começo): a chegada até encostar no material. Avanço que não encosta em nada
    /// até o próximo rápido é corte (passe em vazio), e na furação a descida toda é entrada.
    /// </summary>
    private static double[] Arrivals(TurningSimulator probe, Move[] moves, Func<int, bool> drills, CancellationToken cancel)
    {
        var arrival = new double[moves.Length];
        int run = 0;
        bool arriving = true;
        for (int i = 0; i < moves.Length; i++)
        {
            if (moves[i].IsRapid || (i > 0 && moves[i].Tool != moves[i - 1].Tool))
            {
                Forget(i);
            }

            if (moves[i].IsRapid || !arriving || drills(i))
            {
                arrival[i] = !moves[i].IsRapid && drills(i) ? double.PositiveInfinity : 0;
                run = drills(i) || moves[i].IsRapid ? i + 1 : run;
                probe.RunToMove(i + 1);
                continue;
            }

            cancel.ThrowIfCancellationRequested();
            double from = probe.Travelled, step = Math.Max(0.1, moves[i].Length / 500);
            int version = probe.Stock.Version;
            while (probe.CurrentMoveIndex <= i && arriving)
            {
                arrival[i] = probe.Travelled - from;
                probe.AdvanceToward(i + 1, step);
                arriving = probe.Stock.Version == version;
            }

            if (arriving)
            {
                arrival[i] = double.PositiveInfinity;
            }

            probe.RunToMove(i + 1);
        }

        Forget(moves.Length);
        return arrival;

        void Forget(int end)
        {
            if (arriving)
            {
                Array.Clear(arrival, run, end - run);
            }

            run = end;
            arriving = true;
        }
    }

    private static IReadOnlyList<CamOperationPath> Split(ToolPath path, IReadOnlyList<(int Index, int Line)> starts, int[] slots, double[] arrivals)
    {
        var lines = starts.Select(_ => (Cut: new List<float>(), Entry: new List<float>(), Rapid: new List<float>())).ToArray();
        var points = new List<Point3>();
        for (int i = 0; i < path.Moves.Count; i++)
        {
            Move m = path.Moves[i];
            // a posição de partida é suposta (X0 Z0): o rápido que sai dela não aparece
            if (slots[i] < 0 || (i == 0 && m.IsRapid))
            {
                continue;
            }

            (List<float> cut, List<float> entry, List<float> rapid) = lines[slots[i]];
            points.Clear();
            points.Add(m.Start);
            m.AppendPolyline(points, 0.01);
            double at = 0;
            for (int k = 0; k + 1 < points.Count; k++)
            {
                Point3 a = points[k], b = points[k + 1];
                double length = a.DistanceTo(b), split = arrivals[i] - at;
                at += length;
                if (m.IsRapid)
                {
                    Add(rapid, a, b);
                }
                else if (split <= 1e-6 || length <= 0)
                {
                    Add(cut, a, b);
                }
                else if (split >= length)
                {
                    Add(entry, a, b);
                }
                else
                {
                    Point3 touch = Point3.Lerp(a, b, split / length);
                    Add(entry, a, touch);
                    Add(cut, touch, b);
                }
            }
        }

        return [.. starts.Select((s, k) => new CamOperationPath(s.Index, [.. lines[k].Cut], [.. lines[k].Entry], [.. lines[k].Rapid]))];

        static void Add(List<float> to, Point3 a, Point3 b) => to.AddRange([(float)a.X, 0, (float)a.Z, (float)b.X, 0, (float)b.Z]);
    }

    // ---------------------------------------------------------------- Perfil (2D)

    /// <summary>
    /// Superfície que a operação deixou onde tirou material, como linhas do Perfil. <paramref name="operation"/> null = todas, no fim do
    /// programa, cada trecho com a última que cortou ali.
    /// </summary>
    public IReadOnlyList<LathePaintedSegment> Surfaces(int? operation)
    {
        var list = new List<LathePaintedSegment>();
        if (At(operation) is not { } bar)
        {
            return list;
        }

        LatheSolidRenderer.EmitQuads(bar, false, (a, b, c, d, _, _, id) =>
        {
            int owner = Owner(id);
            // só o primeiro gomo da volta: o lado dele no plano do desenho é a linha do perfil
            Point3[] all = [a, b, c, d];
            if (owner < 0 || (operation is { } wanted && owner != wanted) || all.Any(p => p.Y < -1e-9) || all.All(p => Math.Abs(p.Y) <= 1e-9))
            {
                return;
            }

            Point3[] line = [.. all.Where(p => Math.Abs(p.Y) <= 1e-9 && p.X >= -1e-9)];
            if (line.Length >= 2)
            {
                (Point3 p, Point3 q) = line.SelectMany(p => line, (p, q) => (p, q)).MaxBy(x => x.p.DistanceTo(x.q));
                list.Add(new LathePaintedSegment(owner, Drawn(p), Drawn(q)));
            }
        }, 12, DrawTolerance, null);
        return list;
    }

    /// <summary>Área que a operação tirou (null = todas, cada uma com a dela), como polígonos do Perfil.</summary>
    public IReadOnlyList<LathePaintedArea> Areas(int? operation)
    {
        var list = new List<LathePaintedArea>();
        foreach ((int op, TurningStock layer) in Removed(operation))
        {
            LatheSolidRenderer.EmitQuads(layer, true, (a, b, c, d, n, surface, _) =>
            {
                if (surface == LatheSurface.Section && n.Y > 0.5)
                {
                    list.Add(new LathePaintedArea(op, [Drawn(a), Drawn(b), Drawn(c), Drawn(d)]));
                }
            }, 12, DrawTolerance, null);
        }

        return list;
    }

    private Point2 Drawn(Point3 p) => new(p.Z - ZShift, p.X);

    // ---------------------------------------------------------------- 3D

    /// <summary>
    /// Cena do 3D: a peça depois da operação escolhida (ou no fim do programa, com todas pintadas ou sem operação no programa), o que ela
    /// cortou na cor dela e a trajetória das operações de <paramref name="shown"/>. <paramref name="colors"/>: a cor de cada operação do
    /// trabalho, já pronta para a luz do 3D, como <paramref name="partColor"/>.
    /// </summary>
    public SceneSnapshot Scene(int? selected, IReadOnlySet<int> shown, LatheViewOptions options, IReadOnlyList<uint> colors, uint partColor, uint sectionColor)
    {
        ArgumentNullException.ThrowIfNull(shown);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(colors);
        ScenePalette palette = ScenePalette.Realistic;
        int? painted = options.PaintAll ? null : selected is { } s && _states.Any(x => x.Operation == s) ? s : -1;
        TurningStock bar = At(painted == -1 ? null : painted)!;
        bool section = options.Part == LathePartDisplay.Section;
        SolidMesh material = SolidMesh.Create(1024), cutFace = SolidMesh.Create(256), paint = SolidMesh.Create(1024), volume = SolidMesh.Create(1024);
        material.UseExplicitEdges();
        cutFace.UseExplicitEdges();
        paint.UseExplicitEdges();
        volume.UseExplicitEdges();
        var edges = new List<(Point3 A, Point3 B)>();
        LatheSolidRenderer.EmitQuads(bar, section, (a, b, c, d, n, surface, id) =>
        {
            int owner = Owner(id);
            bool isPainted = surface == LatheSurface.Machined && !options.RemovedVolume && owner >= 0 && (painted is null || owner == painted);
            SolidMesh mesh = surface == LatheSurface.Section ? cutFace : isPainted ? paint : material;
            uint color = surface == LatheSurface.Section ? sectionColor : isPainted ? ColorOf(owner) : partColor;
            mesh.AddQuad(SceneMeshes.LatheToWorld(a), SceneMeshes.LatheToWorld(b), SceneMeshes.LatheToWorld(c), SceneMeshes.LatheToWorld(d), SceneMeshes.LatheToWorld(n), color);
        }, LatheSolidRenderer.NormalSegments, DrawTolerance, (a, b) => edges.Add((a, b)));

        // rosca, chanfro e raio saem em degraus de uma fatia: as arestas deles, uma ao lado da outra, cobririam a cor
        double close = Math.Max(0.15, bar.SliceLength * 1.5);
        double[] rings = [.. edges.Where(e => e.A.Z == e.B.Z).Select(e => e.A.Z).Distinct().Order()];
        HashSet<double> dense = [.. rings.Where((z, i) => (i > 0 && z - rings[i - 1] < close) || (i + 1 < rings.Length && rings[i + 1] - z < close))];
        foreach ((Point3 a, Point3 b) in edges)
        {
            if (a.Z == b.Z && dense.Contains(a.Z))
            {
                continue;
            }

            Point3 wa = SceneMeshes.LatheToWorld(a), wb = SceneMeshes.LatheToWorld(b);
            material.AddEdge(wa.X, wa.Y, wa.Z, wb.X, wb.Y, wb.Z);
        }

        if (options.RemovedVolume && painted != -1)
        {
            foreach ((int op, TurningStock layer) in Removed(painted))
            {
                LatheSolidRenderer.EmitQuads(layer, section, (a, b, c, d, n, _, _) =>
                    volume.AddQuad(SceneMeshes.LatheToWorld(a), SceneMeshes.LatheToWorld(b), SceneMeshes.LatheToWorld(c), SceneMeshes.LatheToWorld(d), SceneMeshes.LatheToWorld(n), ColorOf(op)),
                    LatheSolidRenderer.NormalSegments, DrawTolerance, null);
            }
        }

        var objects = new List<SceneObjectState>();
        void Put(string id, SceneRole role, SolidMesh mesh)
        {
            if (mesh.IndexCount > 0)
            {
                objects.Add(new SceneObjectState(id, role, mesh, 0, Point3.Origin, true));
            }
        }

        Put("material/0", SceneRole.Material, material);
        Put("material/corte", SceneRole.Section, cutFace);
        Put("operacao/regiao", SceneRole.PaintedFace, paint);
        Put("operacao/volume", SceneRole.RemovedVolume, volume);

        Bounds3 bounds = Bounds3.Empty.Include(new Point3(_bar.MinZ, -_bar.Radius, -_bar.Radius)).Include(new Point3(_bar.MaxZ, _bar.Radius, _bar.Radius));
        var lines = new List<SceneLinesState>();
        CamOperationPath[] visible = [.. Paths.Where(p => shown.Contains(p.Operation))];
        void AddPath(SceneRole role, Func<CamOperationPath, float[]> pick, uint color)
        {
            float[] all = ToWorld([.. visible.SelectMany(pick)]);
            if (all.Length > 0)
            {
                lines.Add(new SceneLinesState(role, all, color));
            }
        }

        if (options.Path)
        {
            AddPath(SceneRole.FeedPath, p => p.Cut, palette.FeedPath);
            if (options.Rapids)
            {
                double dash = CamJobScene.DashLength(bounds);
                AddPath(SceneRole.RapidPath, p => CamOperationPaths.Dashed(p.Rapid, dash, dash * 0.75), palette.RapidPath);
            }

            AddPath(SceneRole.EntryPath, p => p.Entry, palette.EntryPath);
        }

        return new SceneSnapshot(objects, lines, bounds, palette)
        {
            IsLathe = true,
            MaterialOpacity = options.Part == LathePartDisplay.Transparent ? SimulationScene.TransparentOpacity : 1f,
        };

        uint ColorOf(int op) => op < colors.Count ? colors[op] : partColor;
    }

    private static float[] ToWorld(float[] positions)
    {
        for (int i = 0; i + 2 < positions.Length; i += 3)
        {
            Point3 p = SceneMeshes.LatheToWorld(new Point3(positions[i], positions[i + 1], positions[i + 2]));
            (positions[i], positions[i + 1], positions[i + 2]) = ((float)p.X, (float)p.Y, (float)p.Z);
        }

        return positions;
    }

    // ---------------------------------------------------------------- barra

    /// <summary>Operação dona do número guardado na barra; -1 = ninguém.</summary>
    private int Owner(int id) => id > 0 && id <= _owners.Count ? _owners[id - 1] : -1;

    /// <summary>A barra depois da operação; null = depois da última. Operação sem estado = null.</summary>
    private TurningStock? At(int? operation)
    {
        if (operation is null)
        {
            return _bar.CopyWith(_states.Count > 0 ? _states[^1].After : _initial);
        }

        int k = _states.FindIndex(x => x.Operation == operation);
        return k < 0 ? null : _bar.CopyWith(_states[k].After);
    }

    /// <summary>
    /// O que cada operação tirou, como barras com só esse material: até três por operação (por fora, pelo furo e no canal de face).
    /// </summary>
    private IEnumerable<(int Operation, TurningStock Layer)> Removed(int? operation)
    {
        TurningStock.Snapshot before = _initial;
        foreach ((int op, TurningStock.Snapshot after) in _states)
        {
            if (operation is null || operation == op)
            {
                foreach (int side in new[] { 0, 1, 2 })
                {
                    if (Layer(before, after, side) is { } layer)
                    {
                        yield return (op, layer);
                    }
                }
            }

            before = after;
        }
    }

    private TurningStock? Layer(TurningStock.Snapshot was, TurningStock.Snapshot now, int side)
    {
        int n = was.Outer.Length;
        float[] outer = new float[n], inner = new float[n], gapIn = new float[n], gapOut = new float[n];
        bool any = false;
        for (int i = 0; i < n; i++)
        {
            if (was.Outer[i] <= was.Inner[i])
            {
                continue; // já não havia material
            }

            bool empty = now.Outer[i] <= now.Inner[i];
            (float a, float b) = side switch
            {
                0 => empty ? (was.Inner[i], was.Outer[i]) : (now.Outer[i], was.Outer[i]),
                1 => empty ? (0f, 0f) : (was.Inner[i], now.Inner[i]),
                _ => empty || now.Gaps is not { } g ? (0f, 0f) : (g.In[i], g.Out[i]),
            };
            // o canal de face que já estava aberto não conta
            (float gi, float go) = was.Gaps is { } old ? (old.In[i], old.Out[i]) : (0f, 0f);
            if (go > gi)
            {
                if (gi <= a)
                {
                    a = Math.Max(a, Math.Min(go, b));
                }
                else if (go >= b)
                {
                    b = Math.Min(b, Math.Max(gi, a));
                }
                else
                {
                    (gapIn[i], gapOut[i]) = (gi, go);
                }
            }

            if (b - a <= 1e-3f)
            {
                (gapIn[i], gapOut[i]) = (0, 0);
                continue;
            }

            (inner[i], outer[i]) = (a, b);
            any = true;
        }

        return any ? _bar.CopyWith(new TurningStock.Snapshot(outer, inner, new ushort[n], new ushort[n]) { Gaps = (gapIn, gapOut, new ushort[n]) }) : null;
    }
}
