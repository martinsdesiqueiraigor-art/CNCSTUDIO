using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;
using CncStudio.Core.Simulation;

namespace CncStudio.Core.Assist;

/// <summary>
/// Quanto de uma parte da peça já foi usinado. <see cref="Partial"/>: uma operação passou ali, mas ainda há material.
/// <see cref="Doubt"/>: só uma das duas provas (operação igual, bruto simulado sem material). <see cref="Done"/>: as duas.
/// </summary>
public enum PartDoneState { Partial, Doubt, Done }

/// <summary>
/// Uma parte já mexida. <see cref="Fixture"/> (a partir de 1; 0 = nenhuma operação achada) e <see cref="Operation"/> (a partir de 1): quem
/// passou ali. <see cref="Text"/>: o que dizer ao usuário (vazio em <see cref="PartDoneState.Done"/>).
/// </summary>
public sealed record PartDone(PartDoneState State, int Fixture, int Operation, string Text);

/// <summary>
/// ASSIST-REPETE-01: o que as operações desta fixação e das anteriores já deixaram pronto na peça STEP. Só diz "pronto" com duas provas: uma
/// operação que fez a mesma parte na medida e na altura toda, e o bruto simulado sem material ali. A simulação sozinha não basta: a célula
/// dela não vê 0,3 mm na parede. Compara o programado e o simulado; não sabe se a peça foi mesmo cortada.
/// </summary>
/// <param name="Parts">Índice do contorno em <see cref="StepPlanDrawing.Contours"/> → situação. Sem entrada = nada feito ali.</param>
/// <param name="NotChecked">Motivo de não ter conferido; null = conferido.</param>
public sealed record PlanDone(IReadOnlyDictionary<int, PartDone> Parts, string? NotChecked, int Fixture)
{
    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>
    /// PECA-EXATA-01B: quem já mexeu nas regiões que não abrem por cima nesta posição (índice em <see cref="StepPlanDrawing.Regions"/>).
    /// Conferido na posição da fixação que as fez, com as mesmas duas provas. Sem entrada = nada feito.
    /// </summary>
    public IReadOnlyDictionary<int, IReadOnlyList<PartDone>> Regions { get; init; } = new Dictionary<int, IReadOnlyList<PartDone>>();

    /// <summary>
    /// PECA-INTEIRA-01: a mesma conferência, com o material acima do topo da peça já fora: vale quando o plano começa pelo faceamento. Na
    /// peça virada, o que foi feito por baixo da sobra está pronto depois dela sair.
    /// </summary>
    public IReadOnlyDictionary<int, PartDone> Faced { get; init; } = new Dictionary<int, PartDone>();

    /// <summary>PECA-INTEIRA-01: o faceamento desta fixação já feito, inteiro ou em parte; null = nada feito.</summary>
    public PartDone? Facing { get; init; }

    /// <summary>Há operação de lado (4º eixo) até esta fixação: o que ela fez não é conferido aqui.</summary>
    public bool SideCuts { get; init; }

    /// <summary>O que dizer da parte só com uma prova, quando nenhuma operação igual foi achada e há operação 3D.</summary>
    internal const string Only3D = "Confira: a simulação não mostra material, mas a operação é 3D";

    /// <summary>Diferença aceita (mm) no Ø, na posição e no contorno para dizer que é a mesma parte.</summary>
    private const double Same = 0.05;

    /// <summary>Folga (mm) na altura: só o arredondamento das contas.</summary>
    private const double HeightSlack = 0.02;

    /// <summary>Folga (mm) na altura do bruto simulado.</summary>
    private const double StockSlack = 0.1;

    /// <summary>Nada usinado antes: o plano é o de sempre.</summary>
    public static PlanDone None { get; } = new(new Dictionary<int, PartDone>(), null, 1);

    private static string N(double v) => v.ToString("0.##", Br);

    /// <summary>Quem fez, em nome curto: "fixação 1, op. 3"; a operação do Trabalho aberto, "op. 3 desta fixação".</summary>
    public string Where(PartDone part) => part.Fixture == Fixture ? $"op. {part.Operation} desta fixação" : $"fixação {part.Fixture}, op. {part.Operation}";

    /// <summary>Onde várias partes foram feitas: "fixação 1, op. 3, 4 e 5".</summary>
    public string Where(IEnumerable<PartDone> parts) => string.Join("; ", parts.GroupBy(p => p.Fixture).OrderBy(g => g.Key).Select(g =>
    {
        int[] ops = [.. g.Select(p => p.Operation).Distinct().Order()];
        string list = ops.Length == 1 ? $"{ops[0]}" : ops.Length > 2 && ops[^1] - ops[0] == ops.Length - 1 ? $"{ops[0]} a {ops[^1]}" : string.Join(", ", ops[..^1]) + $" e {ops[^1]}";
        return g.Key == Fixture ? $"op. {list} desta fixação" : $"fixação {g.Key}, op. {list}";
    }));

    /// <summary>
    /// Muda quando muda algo que já foi usinado até a fixação aberta: operações, posição da peça ou bruto. Vazio = nenhuma operação até aqui.
    /// Nome, cor e grupo da operação não contam.
    /// </summary>
    public static string KeyOf(CamJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        int index = CamFixtures.Index(job);
        List<CamJob> until = [.. CamFixtures.All(job).Take(index + 1)];
        if (!until.Any(j => j.Operations.Any(o => o.Enabled)))
        {
            return "";
        }

        var text = new StringBuilder();
        for (int k = 0; k < until.Count; k++)
        {
            CamJob one = until[k];
            text.Append(CultureInfo.InvariantCulture, $"[{k}|{string.Join(',', CamFixtures.Place(job, k).Turns)}|{one.PartStep?.Summary}");
            if (k == 0)
            {
                text.Append(CultureInfo.InvariantCulture, $"|{one.Stock}|{one.StockShape}"); // o bruto das outras é a sobra: sai destas contas
            }

            foreach (CamOperationSpec o in one.Operations.Where(o => o.Enabled))
            {
                text.Append(PlanStamp.OfOperations([o with { Label = "", Color = null, Group = null, Origin = null }]));
                foreach (int c in ContoursOf(one, o))
                {
                    foreach (Segment2 s in one.Contours[c].Segments)
                    {
                        text.Append(CultureInfo.InvariantCulture, $"{s.Start.X:R},{s.Start.Y:R},{s.Center.X:R},{s.Center.Y:R},{s.IsArc},{s.Ccw};");
                    }
                }
            }
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }

    private static IEnumerable<int> ContoursOf(CamJob job, CamOperationSpec o) =>
        (o.ContourIndices is { Count: > 0 } chosen ? chosen : o.ContourIndex >= 0 ? [o.ContourIndex]
            : o.Kind == JobOpKind.Drilling ? Enumerable.Range(0, job.Contours.Count) : []).Where(i => i >= 0 && i < job.Contours.Count);

    /// <summary>
    /// Confere cada parte de <paramref name="drawing"/> (a peça lida na posição da fixação aberta). Demora, porque simula o material: chamar
    /// fora da tela, com uma cópia do trabalho, com as fixações dentro.
    /// </summary>
    public static PlanDone Read(CamJob job, StepPlanDrawing drawing, MachineProfile? machine, ToolBank? bank, TriangleMesh? part, Func<CamJob, CamFinePart?>? fine = null,
        CamFixtureChain? previous = null, CancellationToken cancel = default)
    {
        PlanDone here = ReadHere(job, drawing, machine, bank, part, fine, previous, cancel);
        IReadOnlyList<CamJob> all = CamFixtures.All(job);
        int index = CamFixtures.Index(job);
        here = here with { SideCuts = all.Take(index + 1).Any(j => j.Operations.Any(o => o.Enabled && o.Face is not null)) };
        // a que aparece daqui e está sem material, mas sem operação igual achada, pode ter sido feita por outro lado
        static bool Unknown(PartDone? d) => d is { State: PartDoneState.Doubt, Operation: 0 };
        HashSet<int> shown = [.. drawing.RegionOf.Where(c => !Unknown(here.Parts.GetValueOrDefault(c.Key)) && !Unknown(here.Faced.GetValueOrDefault(c.Key))).Select(c => c.Value)];
        List<int> away = [.. Enumerable.Range(0, drawing.Regions.Count).Where(i => !shown.Contains(i) && drawing.Regions[i].Kind != RegionKind.Unknown)];
        if (index == 0 || part is null || away.Count == 0 || here.NotChecked is not null)
        {
            return here;
        }

        // a parte que não aparece daqui é conferida como ela estava quando abria por cima: a mesma leitura, na posição daquela fixação
        var regions = new Dictionary<int, IReadOnlyList<PartDone>>();
        for (int k = index - 1; k >= 0; k--)
        {
            if (all[k].PartStep is not { } step || !all.Take(k + 1).Any(j => j.Operations.Any(o => o.Enabled)))
            {
                continue;
            }

            cancel.ThrowIfCancellationRequested();
            TriangleMesh placed = CamJobPart.Place(part, step.Turns, step.TopAtZero);
            StepPlanDrawing before = StepPlanSource.FromMesh(MeshFeatures.Analyze(placed), placed.Bounds, step.Turns);
            CamJob one = CamFixtures.Open(job, k);
            one.PartMesh = placed;
            one.FinePart = fine?.Invoke(one);
            PlanDone then = ReadHere(one, before, machine, bank, part, fine, previous, cancel);
            if (then.NotChecked is not null)
            {
                return here with { Regions = regions, NotChecked = then.NotChecked };
            }

            bool solid = all.Take(k + 1).Any(j => j.Operations.Any(o => o.Enabled && o.Kind is JobOpKind.Rough3D or JobOpKind.Finish3D));
            foreach (int i in away)
            {
                PartRegion r = drawing.Regions[i];
                if (PartRegions.Find(before.Regions, r.Kind, r.Diameter, r.Depth, r.Place) is not { } at)
                {
                    continue;
                }

                List<PartDone?> found = [.. before.RegionOf.Where(c => c.Value == at).Select(c => then.Parts.GetValueOrDefault(c.Key))];
                if (found.Any(d => d is not null) && (!regions.TryGetValue(i, out IReadOnlyList<PartDone>? now) || Rank(now) < Rank(found)))
                {
                    regions[i] = [.. found.Select(d => d is null ? new PartDone(PartDoneState.Partial, 0, 0, "Parte já saiu: falta outra parte desta região.")
                        : d is { State: PartDoneState.Doubt, Operation: 0 } && solid ? d with { Text = Only3D } : d)];
                }
            }
        }

        Dictionary<int, PartDone> Told(IReadOnlyDictionary<int, PartDone> parts) => parts.ToDictionary(p => p.Key, p => Unknown(p.Value) && drawing.RegionOf.TryGetValue(p.Key, out int i)
            && regions.TryGetValue(i, out IReadOnlyList<PartDone>? by) && Rank(by) == 2 ? by[0] : p.Value);
        return here with { Regions = regions, Parts = Told(here.Parts), Faced = Told(here.Faced) };
    }

    /// <summary>0 = falta alguma parte; 1 = há o que conferir; 2 = tudo pronto.</summary>
    private static int Rank(IReadOnlyList<PartDone?> parts) => parts.Min(p => p?.State switch { PartDoneState.Done => 2, PartDoneState.Doubt => 1, _ => 0 });

    private static PlanDone ReadHere(CamJob job, StepPlanDrawing drawing, MachineProfile? machine, ToolBank? bank, TriangleMesh? part, Func<CamJob, CamFinePart?>? fine,
        CamFixtureChain? previous, CancellationToken cancel)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(drawing);
        int index = CamFixtures.Index(job);
        PlanDone nothing = None with { Fixture = index + 1 };
        if (!drawing.Ok || KeyOf(job).Length == 0)
        {
            return nothing;
        }

        IReadOnlyList<CamJob> all = CamFixtures.All(job);
        CamJob open = all[index];
        if (index > 0)
        {
            CamFixtureChain chain = CamFixtureChain.Compute(job, machine, bank, part, fine, previous, cancel);
            if (chain.Items[index - 1].Next is null)
            {
                return nothing with { NotChecked = $"a sobra da fixação {index} não foi calculada" };
            }

            open = chain.Items[index].Job;
        }

        if (CamJobZero.Position(open) is null)
        {
            // o zero só desloca o programa, não muda a peça nem o bruto: a fixação recém-criada, ainda sem zero, também é conferida
            open = open.Copy();
            open.Zero = new JobZero(ZeroPoint.Center, ZeroLevel.Top);
        }

        CamStockTimeline timeline = CamStockTimeline.Compute(open, machine, bank, cancellationToken: cancel);
        if (timeline.Problem is { } problem)
        {
            return nothing with { NotChecked = CamWarning.LowerFirst(problem.TrimEnd('.')) };
        }

        if (timeline.States.Any(s => s.Status == CamStockStatus.NoState) || CamJobZero.Position(open) is not { } zero)
        {
            return nothing with { NotChecked = "há operação incompleta nesta fixação" };
        }

        timeline.ShowAfter(timeline.States.Count - 1);
        if (timeline.TopView() is not { } map)
        {
            return nothing with { NotChecked = "o bruto não foi simulado" };
        }

        List<Cut> cuts = [.. Cuts(job, all, index)];
        var material = new Material(map, zero, open.Carried);
        var parts = new Dictionary<int, PartDone>();
        var faced = new Dictionary<int, PartDone>();
        foreach (int i in (drawing.OutlineProblem is null ? drawing.Depths.Keys.Append(0) : drawing.Depths.Keys).Distinct().Where(i => i >= 0 && i < drawing.Contours.Count).Order())
        {
            cancel.ThrowIfCancellationRequested();
            var feature = new Feature(drawing, i);
            Match? best = cuts.Select(c => MatchOf(c, feature)).OfType<Match>().OrderBy(m => m.Lack is not null).ThenBy(m => -m.Cut.Fixture).FirstOrDefault();
            double? left = Highest(material, feature, best?.Cut.Spec.Tool.Diameter);
            PartDone? now = Judge(feature, best, left);
            if (now is not null)
            {
                parts[i] = now;
            }

            // sem material acima do topo, as duas contas são a mesma
            if ((left is > StockSlack ? Judge(feature, best, Highest(material with { Faced = true }, feature, best?.Cut.Spec.Tool.Diameter)) : now) is { } after)
            {
                faced[i] = after;
            }
        }

        return new PlanDone(parts, null, index + 1) { Faced = faced, Facing = FacingOf(open, material, index + 1) };
    }

    /// <summary>As mesmas duas provas para o faceamento: a operação desta fixação que desceu até o topo da peça, e nada acima dele no bruto simulado.</summary>
    private static PartDone? FacingOf(CamJob open, Material material, int fixture)
    {
        double highest = double.NegativeInfinity;
        for (int r = 0; r < material.Map.Rows; r++)
        {
            for (int c = 0; c < material.Map.Columns; c++)
            {
                highest = Math.Max(highest, material.Top(c, r, 0));
            }
        }

        bool clear = highest <= StockSlack;
        int op = open.Operations.FindIndex(o => o.Enabled && o.Face is null && o.Kind == JobOpKind.Facing && o.Levels.BottomZ <= HeightSlack) + 1;
        return op > 0
            ? clear ? new PartDone(PartDoneState.Done, fixture, op, "")
                : new PartDone(PartDoneState.Partial, fixture, op, $"Parte já saiu: a op. {op} desta fixação faceou, mas ainda há material até Z{N(highest)}. O plano faceia tudo de novo.")
            : clear && open.Operations.Any(o => o.Enabled) ? new PartDone(PartDoneState.Doubt, fixture, 0, "Confira: a simulação não mostra material acima da peça, mas nenhum faceamento foi achado. O Assist continua sugerindo.") : null;
    }

    /// <param name="left">A altura mais alta do material na parte, na coordenada da peça; null = não há onde olhar.</param>
    private static PartDone? Judge(Feature feature, Match? best, double? left)
    {
        // no contorno, nada além da peça na resolução da simulação é o mesmo que nada; dentro da peça, sem ponto para olhar não há prova
        bool clear = left is { } h ? h <= -feature.Depth + (best?.Cone ?? 0) + StockSlack : feature.IsOutline;
        (int fixture, int op) = best is { } m ? (m.Cut.Fixture, m.Cut.Operation) : (0, 0);
        string who = fixture > 0 ? $"a fixação {fixture}, op. {op}," : "";
        if (best is { Lack: null })
        {
            return clear ? new PartDone(PartDoneState.Done, fixture, op, "")
                : new PartDone(PartDoneState.Doubt, fixture, op, left is > StockSlack and double above
                    ? $"Confira: {who} já fez esta parte, mas há material acima do topo da peça (até Z{N(above)}). Se é a sobra de cima, faceie antes e sugira de novo."
                    : $"Confira: {who} já fez esta parte, mas a simulação ainda mostra material aqui.");
        }

        return clear
            ? new PartDone(PartDoneState.Doubt, fixture, op, best is { } b
                ? $"Confira a medida: {who} {b.Lack} O Assist não sabe se está pronto, então continua sugerindo."
                : "Confira: a simulação não mostra material aqui, mas nenhuma operação igual foi achada. O Assist continua sugerindo.")
            : best is { } p ? new PartDone(PartDoneState.Partial, fixture, op, $"Parte já saiu: {who} {p.Lack} O plano refaz a altura toda.") : null;
    }

    // ---------------------------------------------------------------- a parte da peça

    private sealed class Feature
    {
        public Feature(StepPlanDrawing d, int index)
        {
            IsOutline = index == 0;
            Shape = d.Contours[index];
            Depth = IsOutline ? d.Thickness : d.Depths[index];
            Through = Math.Abs(Depth - d.Thickness) <= 0.01;
            bool pocket = d.Pockets.TryGetValue(index, out GeoSource? geo);
            Open = pocket && geo!.Border == PocketBorder.Open;
            Partly = pocket && geo!.Border == PocketBorder.Mixed;
            Islands = pocket ? [.. geo!.Owned.Skip(1).Select(i => d.Contours[i])] : [];
            Outer = Shape.Sample();
            Inner = [.. Islands.Select(i => i.Sample())];
            if (Shape.Segments is [{ IsArc: true } s] && s.Start.DistanceTo(s.End) < 1e-6)
            {
                Circle = (s.Center, s.Radius);
            }
        }

        public bool IsOutline { get; }

        public bool Open { get; }

        /// <summary>PECA-EXATA-01B: bolsão ou degrau com parede só em parte da borda.</summary>
        public bool Partly { get; }

        public bool Through { get; }

        public double Depth { get; }

        public Contour Shape { get; }

        public IReadOnlyList<Contour> Islands { get; }

        public (Point2 Center, double Radius)? Circle { get; }

        public List<Point2> Outer { get; }

        public List<List<Point2>> Inner { get; }

        /// <summary>Distância do ponto até a parede, por dentro do que a operação corta; negativa = fora do que ela corta.</summary>
        public double Inside(Point2 p)
        {
            double wall = Signed(Outer, p);
            return IsOutline ? -wall : Inner.Aggregate(wall, (d, i) => Math.Min(d, -Signed(i, p)));
        }

        private static double Signed(List<Point2> ring, Point2 p) => Contains(ring, p) ? Distance(ring, p) : -Distance(ring, p);
    }

    private static bool Contains(List<Point2> ring, Point2 p)
    {
        bool inside = false;
        for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++)
        {
            Point2 a = ring[j], b = ring[i];
            if (a.Y > p.Y != b.Y > p.Y && p.X < ((b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y)) + a.X)
            {
                inside = !inside;
            }
        }

        return inside;
    }

    private static double Distance(List<Point2> ring, Point2 p)
    {
        double best = double.MaxValue;
        for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++)
        {
            Point2 a = ring[j], b = ring[i];
            double dx = b.X - a.X, dy = b.Y - a.Y, length = (dx * dx) + (dy * dy);
            double k = length > 0 ? Math.Clamp((((p.X - a.X) * dx) + ((p.Y - a.Y) * dy)) / length, 0, 1) : 0;
            double x = p.X - a.X - (k * dx), y = p.Y - a.Y - (k * dy);
            best = Math.Min(best, (x * x) + (y * y));
        }

        return Math.Sqrt(best);
    }

    // ---------------------------------------------------------------- prova 1: a operação

    /// <summary>Uma operação ligada, com o caminho das coordenadas da fixação dela para as da aberta. <see cref="Up"/>: a ferramenta vem de cima (falso = de baixo).</summary>
    private sealed record Cut(CamJob Job, CamOperationSpec Spec, int Fixture, int Operation, Func<Point3, Point3> Map, bool Up);

    /// <summary>A operação passou na mesma parte. <see cref="Lack"/>: o que faltou para ficar pronta; null = nada. <see cref="Cone"/>: a ponta da broca que fica no furo cego.</summary>
    private sealed record Match(Cut Cut, string? Lack, double Cone = 0);

    private static IEnumerable<Cut> Cuts(CamJob job, IReadOnlyList<CamJob> all, int index)
    {
        for (int k = 0; k <= index; k++)
        {
            Func<Point3, Point3> map = p => p;
            Point3 up = new(0, 0, 1);
            for (int next = k + 1; next <= index; next++)
            {
                if (all[next - 1].PartStep?.Summary is not { } before || all[next].PartStep?.Summary is not { } after)
                {
                    yield break;
                }

                IReadOnlyList<ModelTurn> turns = CamFixtures.Place(job, next).Turns;
                Point3 from = Middle(before), to = Middle(after);
                Func<Point3, Point3> until = map;
                map = p =>
                {
                    Point3 q = until(p), d = Turned(new Point3(q.X - from.X, q.Y - from.Y, q.Z - from.Z), turns);
                    return new Point3(d.X + to.X, d.Y + to.Y, d.Z + to.Z);
                };
                up = Turned(up, turns);
            }

            if (Math.Abs(up.Z) < 0.99)
            {
                continue; // cortou de lado: nenhuma parte vista de cima é a mesma
            }

            for (int i = 0; i < all[k].Operations.Count; i++)
            {
                CamOperationSpec o = all[k].Operations[i];
                if (o.Enabled && o.Face is null && o.Kind is JobOpKind.Drilling or JobOpKind.Pocket or JobOpKind.Contour)
                {
                    yield return new Cut(all[k], o, k + 1, i + 1, map, up.Z > 0);
                }
            }
        }
    }

    private static Point3 Turned(Point3 v, IReadOnlyList<ModelTurn> turns) => turns.Aggregate(v, (p, t) => TriangleMesh.Turn(t, p));

    private static Point3 Middle(StepStockSummary s) => new((s.MinX + s.MaxX) / 2, (s.MinY + s.MaxY) / 2, (s.MinZ + s.MaxZ) / 2);

    private static Match? MatchOf(Cut cut, Feature f) => cut.Spec.Kind switch
    {
        JobOpKind.Drilling => Drilled(cut, f),
        JobOpKind.Pocket => Pocketed(cut, f),
        _ => Contoured(cut, f),
    };

    private static Match? Drilled(Cut cut, Feature f)
    {
        CamOperationSpec o = cut.Spec;
        if (f.Circle is not { } hole || f.Islands.Count > 0 || o.Drill is not { Cycle: not DrillCycleKind.Tap } drill)
        {
            return null;
        }

        bool here = ContoursOf(cut.Job, o).Select(i => cut.Job.Contours[i]).Any(c => c.Segments is [{ IsArc: true } s] && s.Start.DistanceTo(s.End) < 1e-6
            && cut.Map(new Point3(s.Center.X, s.Center.Y, 0)) is var p && new Point2(p.X, p.Y).DistanceTo(hole.Center) <= Same);
        if (!here)
        {
            return null;
        }

        if (o.Tool.Diameter < (hole.Radius * 2) - Same)
        {
            return new Match(cut, $"passou a broca Ø{N(o.Tool.Diameter)} aqui.");
        }

        if (o.Tool.Diameter > (hole.Radius * 2) + Same)
        {
            return new Match(cut, $"passou a ferramenta Ø{N(o.Tool.Diameter)} aqui, maior que o furo.");
        }

        // a ponta: no furo cego feito por cima é o fundo de sempre; no passante, o Ø cheio precisa chegar ao outro lado
        double tip = drill is { TipThrough: false, TipAngle: > 0 and < 180 } ? drill.TipLength(o.Tool.Diameter) : 0;
        bool blind = cut.Up && !f.Through;
        return WithDepth(cut, f, o.Levels.BottomZ + (blind ? 0 : tip) - (drill.TipThrough ? drill.Exit : 0), blind ? tip : 0);
    }

    private static Match? Pocketed(Cut cut, Feature f)
    {
        CamOperationSpec o = cut.Spec;
        if (f.IsOutline || o.PocketParams is not { } p || !(f.Open ? o.Geometry?.Border == PocketBorder.Open : f.Partly ? o.Geometry?.Border == PocketBorder.Mixed : o.Geometry?.Border is null or PocketBorder.Closed)
            || !SameShape(cut, f.Shape))
        {
            return null;
        }

        bool adaptive = p.Strategy == PocketStrategy.Adaptive;
        if (adaptive && p.FinishAllowance > 0)
        {
            return new Match(cut, $"deixou {N(p.FinishAllowance)} mm de sobremetal na parede.");
        }

        if (adaptive && PlanPocket.CornerRadius(f.Shape, f.Islands) is { } corner && o.Tool.Radius > corner + PlanPocket.CornerSlack)
        {
            return new Match(cut, $"usou a fresa Ø{N(o.Tool.Diameter)}, que não entra no canto R{N(corner)}.");
        }

        return WithDepth(cut, f, o.Levels.BottomZ + (adaptive ? p.FloorAllowance : 0), 0);
    }

    private static Match? Contoured(Cut cut, Feature f)
    {
        CamOperationSpec o = cut.Spec;
        if (o.ContourParams is not { } p || p.Side != (f.IsOutline || f.Open ? ContourSide.Outside : ContourSide.Inside))
        {
            return null;
        }

        // degrau: a volta é por fora da parede dele
        if (f.Open ? f.Islands is not [var wall] || !SameShape(cut, wall) : !SameShape(cut, f.Shape))
        {
            return null;
        }

        return p.Allowance > 0 ? new Match(cut, $"deixou {N(p.Allowance)} mm de sobremetal na parede.") : WithDepth(cut, f, o.Levels.BottomZ, 0);
    }

    /// <summary>A ferramenta passou por tudo o que está acima do fundo dela: do lado de onde veio, a altura está sempre coberta.</summary>
    private static Match WithDepth(Cut cut, Feature f, double bottom, double cone)
    {
        double z = cut.Map(new Point3(0, 0, bottom)).Z;
        double missing = cut.Up ? z + f.Depth : -z;
        return missing <= HeightSlack ? new Match(cut, null, cone) : new Match(cut, $"parou {N(missing)} mm antes do fim desta parte.");
    }

    private static bool SameShape(Cut cut, Contour shape)
    {
        if (cut.Spec.ContourIndex < 0 || cut.Spec.ContourIndex >= cut.Job.Contours.Count)
        {
            return false;
        }

        List<Point2> a = [.. cut.Job.Contours[cut.Spec.ContourIndex].Sample().Select(p => cut.Map(new Point3(p.X, p.Y, 0))).Select(p => new Point2(p.X, p.Y))], b = shape.Sample();
        return a.Count > 2 && b.Count > 2 && Math.Abs(a.Min(p => p.X) - b.Min(p => p.X)) <= Same && Math.Abs(a.Max(p => p.X) - b.Max(p => p.X)) <= Same
            && Math.Abs(a.Min(p => p.Y) - b.Min(p => p.Y)) <= Same && Math.Abs(a.Max(p => p.Y) - b.Max(p => p.Y)) <= Same
            && a.All(p => Distance(b, p) <= Same) && b.All(p => Distance(a, p) <= Same);
    }

    // ---------------------------------------------------------------- prova 2: o bruto simulado

    /// <summary>
    /// O ponto mais alto do material dentro da parte, na coordenada da peça. As duas células junto da parede não contam: a sobra que veio
    /// girada de outra fixação arredonda uma célula. No contorno, olha a faixa que a fresa <paramref name="tool"/> abre em volta da peça.
    /// </summary>
    private static double? Highest(Material material, Feature f, double? tool)
    {
        (HeightMap map, Point3 zero, _) = material;
        double cell = map.CellSize;
        double width = f.IsOutline && tool is { } d ? d : double.MaxValue;
        foreach (double skin in f.IsOutline ? new[] { 2 * cell } : [2 * cell, cell])
        {
            var rows = new double?[map.Rows];
            (double x0, double y0, double x1, double y1) = f.IsOutline ? (double.MinValue, double.MinValue, double.MaxValue, double.MaxValue) : f.Shape.BoundsXY();
            Parallel.For(0, map.Rows, r =>
            {
                double y = map.CellCenterY(r) + zero.Y;
                for (int c = 0; c < map.Columns && y >= y0 && y <= y1; c++)
                {
                    double x = map.CellCenterX(c) + zero.X;
                    if (x >= x0 && x <= x1 && f.Inside(new Point2(x, y)) is var depth && depth >= skin && depth <= width - cell)
                    {
                        rows[r] = Math.Max(rows[r] ?? double.NegativeInfinity, material.Top(c, r, -f.Depth));
                    }
                }
            });
            double? highest = rows.Max();

            if (highest is not null)
            {
                return highest;
            }
        }

        // furo menor que as células: o que há no centro dele
        return f.Circle is { } hole && !f.IsOutline
            ? material.Top((int)Math.Floor((hole.Center.X - zero.X - map.OriginX) / cell), (int)Math.Floor((hole.Center.Y - zero.Y - map.OriginY) / cell), -f.Depth) : null;
    }

    /// <summary>
    /// O material depois da última operação. A grade só guarda o que uma ferramenta vinda de cima encontra: o furo que veio aberto de outra
    /// fixação embaixo de uma sobra já faceada só aparece na forma da sobra (<see cref="CarriedStock"/>).
    /// </summary>
    private sealed record Material(HeightMap Map, Point3 Zero, CarriedStock? Carried)
    {
        /// <summary>Olha como se o que está acima do topo da peça já tivesse saído.</summary>
        public bool Faced { get; init; }

        /// <summary>A altura mais alta com material na coluna, até <paramref name="floor"/>; menos infinito = nada.</summary>
        public double Top(int c, int r, double floor)
        {
            if (c < 0 || r < 0 || c >= Map.Columns || r >= Map.Rows || Map.IsEmptyCell(c, r) || Map[c, r] <= Map.BottomZ + 1e-3)
            {
                return double.NegativeInfinity;
            }

            double top = Map[c, r] + Zero.Z, skin = StockSlack / 2;
            if (Faced && top > 0)
            {
                // a sobra virada arredonda uma célula na altura: olha logo abaixo dela
                (top, skin) = (0, Map.CellSize);
            }

            if (Carried is null)
            {
                return top;
            }

            double x = Map.CellCenterX(c) + Zero.X, y = Map.CellCenterY(r) + Zero.Y;
            for (double z = top - skin; z > floor; z -= Map.CellSize / 2)
            {
                if (Carried.Has(x, y, z))
                {
                    return z + (StockSlack / 2);
                }
            }

            return Carried.Has(x, y, floor) ? floor : double.NegativeInfinity;
        }
    }
}
