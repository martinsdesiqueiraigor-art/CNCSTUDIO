using System.Globalization;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;
using CncStudio.Core.Simulation;

namespace CncStudio.Core.Cam;

/// <summary>Onde encostar a face escolhida: mordente fixo (atrás, Y+), apoio (calços, embaixo) ou para cima (a que vai ser usinada).</summary>
public enum FixtureTarget { FixedJaw, Support, Up }

/// <summary>Posição da peça numa fixação: os giros a partir da fixação anterior e se a pessoa confirmou.</summary>
public sealed record FixturePlace(IReadOnlyList<ModelTurn> Turns, bool Confirmed)
{
    public static FixturePlace First { get; } = new([], true);
}

/// <summary>
/// CAM-FIXACOES-01: as fixações do trabalho. Cada uma é um <see cref="CamJob"/> próprio (peça girada, bruto, zero e operações); a de
/// <see cref="Index"/> é a que está aberta, e quem vale por ela é o trabalho que guarda este plano, não a cópia em <see cref="Jobs"/>.
/// </summary>
/// <param name="Index">Fixação aberta (0 = a primeira).</param>
/// <param name="Split">Um programa por fixação, no lugar de um só com M00.</param>
public sealed record JobFixturePlan(int Index, IReadOnlyList<CamJob> Jobs, IReadOnlyList<FixturePlace> Places, bool Split);

/// <summary>
/// CAM-FIXACOES-01: soltar a peça, girar e prender de novo. Cada fixação começa com o que sobrou da anterior: as medidas
/// (<see cref="Leftover(CamJob, CamStockTimeline?, IReadOnlyList{ModelTurn})"/>) e, quando não é um bloco, a forma (<see cref="CarriedStock"/>). Nada é suposto: a posição nasce igual à da anterior e pede confirmação.
/// </summary>
public static class CamFixtures
{
    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
    private static readonly Point3 Up = new(0, 0, 1), Down = new(0, 0, -1), Jaw = new(0, 1, 0);
    private static readonly ModelTurn[] AllTurns =
    [
        ModelTurn.XMinus90, ModelTurn.XPlus90, ModelTurn.YMinus90, ModelTurn.YPlus90, ModelTurn.ZMinus90, ModelTurn.ZPlus90, ModelTurn.Flip, ModelTurn.FlipY,
    ];

    /// <summary>CAM-FIXACOES-02: o que a sobra mostra e para que serve.</summary>
    public const string ShapeNote = "A sobra entra com a forma que ficou, com os bolsões e furos feitos antes. No 3D ela serve para conferir, não para medir.";

    public const string PlaceMissing = "Confirme a posição da peça nesta fixação";

    public const string StockPending = "Falta a sobra da fixação anterior";

    /// <summary>Quantas fixações o trabalho tem.</summary>
    public static int Count(CamJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        return job.Fixtures?.Jobs.Count ?? 1;
    }

    /// <summary>Qual delas está aberta (0 = a primeira).</summary>
    public static int Index(CamJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        return job.Fixtures?.Index ?? 0;
    }

    public static FixturePlace Place(CamJob job, int index) => job.Fixtures?.Places[index] ?? FixturePlace.First;

    /// <summary>Só a fixação aberta, sem as outras.</summary>
    public static CamJob Alone(CamJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        CamJob copy = job.Copy();
        copy.Fixtures = null;
        return copy;
    }

    /// <summary>Todas as fixações, cada uma sozinha, com o que é do trabalho inteiro (nome, controle, número, peça) igual ao da aberta.</summary>
    public static IReadOnlyList<CamJob> All(CamJob job)
    {
        CamJob own = Alone(job);
        if (job.Fixtures is not { } plan)
        {
            return [own];
        }

        return [.. plan.Jobs.Select((other, i) =>
        {
            if (i == plan.Index)
            {
                return own;
            }

            CamJob copy = Alone(other);
            (copy.Name, copy.Dialect, copy.ProgramNumber, copy.Coolant) = (job.Name, job.Dialect, job.ProgramNumber, job.Coolant);
            (copy.Material, copy.NewOpValues, copy.LeftoverMin, copy.RegionNames) = (job.Material, job.NewOpValues, job.LeftoverMin, job.RegionNames);
            if (copy.PartStep is { } part && job.PartStep is { } now)
            {
                copy.PartStep = part with { Path = now.Path, FileProblem = now.FileProblem };
            }

            return copy;
        })];
    }

    /// <summary>O trabalho com outra fixação aberta.</summary>
    public static CamJob Open(CamJob job, int index)
    {
        IReadOnlyList<CamJob> all = All(job);
        CamJob next = all[index].Copy();
        next.Fixtures = job.Fixtures is { } plan ? plan with { Index = index, Jobs = all } : null;
        return next;
    }

    /// <summary>Quanto o topo da peça pode estar fora de Z 0 (mm): só o arredondamento do arquivo.</summary>
    private const double TopTolerance = 0.001;

    /// <summary>
    /// Motivo de não dar para criar outra fixação; null = pode. O bruto e os Z das operações contam a partir do topo da peça em Z 0: com a
    /// peça noutra altura a sobra sairia errada. O que vale é onde o topo está, não a caixa marcada: a peça pode já vir assim do arquivo.
    /// </summary>
    public static string? CannotAdd(CamJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        return job.PartStep is not { Summary.Valid: true } part ? "Fixação nova precisa da peça em STEP ou STL: o desenho DXF não mostra os outros lados."
            : Math.Abs(part.Summary.MaxZ) > TopTolerance ? job.Contours.Count == 0 && Count(job) == 1 ? "Marque antes \"Topo da peça em Z 0\" no cartão da peça."
                : "O topo da peça não está em Z 0, e o bruto conta a partir dele. Com operações feitas não dá para mudar: comece um trabalho novo com \"Topo da peça em Z 0\" marcado."
            : All(job).Any(j => CamJobZero.RotaryUses(j).Count > 0 || j.SideZeros) ? Rotary : null;
    }

    private const string Rotary = "Giro do 4º eixo e várias fixações no mesmo trabalho ainda não dá: fica para uma próxima etapa";

    /// <summary>
    /// Cria a fixação seguinte à última e a deixa aberta: peça na posição da anterior (por confirmar), G5x e zero vazios, sem operações.
    /// </summary>
    public static CamJob Add(CamJob job)
    {
        if (CannotAdd(job) is { } why)
        {
            throw new InvalidOperationException(why);
        }

        IReadOnlyList<CamJob> all = All(job);
        CamJob last = all[^1];
        // a 1ª pode ter X e Y como no arquivo; da 2ª em diante, canto na origem e topo em Z 0, como em SetTurns
        JobPartStep part = last.PartStep!;
        bool moved = !part.TopAtZero;
        part = moved ? part with { Summary = part.Summary.Placed([], true), TopAtZero = true } : part;
        var next = new CamJob
        {
            Name = last.Name, Dialect = last.Dialect, ProgramNumber = last.ProgramNumber, Coolant = last.Coolant, Material = last.Material,
            NewOpValues = last.NewOpValues, LeftoverMin = last.LeftoverMin, RegionNames = last.RegionNames, Fixture = last.Fixture, AsksCenter = true, PartMesh = moved ? null : last.PartMesh,
            PartStep = part, PartHeight = Math.Round(part.Summary.SizeZ, 3),
        };
        IReadOnlyList<FixturePlace> places = [.. job.Fixtures?.Places ?? [FixturePlace.First], new FixturePlace([], false)];
        next.Fixtures = new JobFixturePlan(all.Count, [.. all, next], places, job.Fixtures?.Split ?? false);
        return next;
    }

    /// <summary>Tira a última fixação e deixa aberta a que ficou por último. As do meio não saem: as seguintes dependem delas.</summary>
    public static CamJob RemoveLast(CamJob job)
    {
        int count = Count(job);
        if (count < 2)
        {
            throw new InvalidOperationException("O trabalho tem uma fixação só.");
        }

        CamJob next = All(job)[count - 2].Copy();
        next.Fixtures = count == 2 ? null : new JobFixturePlan(count - 2, [.. All(job).Take(count - 1)], [.. job.Fixtures!.Places.Take(count - 1)], job.Fixtures.Split);
        return next;
    }

    // ---------------------------------------------------------------- posição

    /// <summary>Motivo de não dar para girar a peça nesta fixação; null = pode. As operações foram feitas nas faces desta posição.</summary>
    public static string? CannotTurn(CamJob job)
    {
        int index = Index(job);
        if (index == 0)
        {
            return "A primeira fixação gira no cartão da peça.";
        }

        int busy = All(job).Skip(index).ToList().FindIndex(j => j.Operations.Count > 0 || j.Contours.Count > 0);
        return busy < 0 ? null : $"A fixação {index + busy + 1} já tem operações feitas nas faces: girar mudaria o lugar delas. Apague as operações antes.";
    }

    /// <summary>
    /// Motivo de a primeira fixação não poder ser girada: as seguintes contam a partir dela.
    /// </summary>
    public static bool FirstLocked(CamJob job) => Count(job) > 1;

    /// <summary>Troca os giros da fixação aberta (a partir da anterior). As seguintes acompanham. A posição volta a pedir confirmação.</summary>
    public static void SetTurns(CamJob job, IReadOnlyList<ModelTurn> turns)
    {
        if (CannotTurn(job) is { } why)
        {
            throw new InvalidOperationException(why);
        }

        JobFixturePlan plan = job.Fixtures!;
        List<FixturePlace> places = [.. plan.Places];
        places[plan.Index] = new FixturePlace(Shortest(turns), false);
        List<CamJob> all = [.. All(job)];
        for (int k = plan.Index; k < all.Count; k++)
        {
            JobPartStep before = all[k - 1].PartStep!;
            all[k].PartStep = before with { Summary = before.Summary.Placed(places[k].Turns, true), Turns = [.. before.Turns, .. places[k].Turns], TopAtZero = true };
            all[k].PartHeight = Math.Round(all[k].PartStep!.Summary.SizeZ, 3);
            all[k].PartMesh = null; // era a da posição de antes
            all[k].FinePart = null;
        }

        CamJob own = all[plan.Index];
        (job.PartStep, job.PartHeight, job.PartMesh, job.FinePart) = (own.PartStep, own.PartHeight, null, null);
        job.SetStock(null, null); // a sobra é refeita na posição nova
        job.Fixtures = plan with { Jobs = all, Places = places };
    }

    /// <summary>A pessoa confirmou a posição da fixação aberta.</summary>
    public static void Confirm(CamJob job)
    {
        if (job.Fixtures is { } plan)
        {
            List<FixturePlace> places = [.. plan.Places];
            places[plan.Index] = places[plan.Index] with { Confirmed = true };
            job.Fixtures = plan with { Places = places };
        }
    }

    private static Point3 Turned(Point3 v, IEnumerable<ModelTurn> turns) => turns.Aggregate(v, (p, t) => TriangleMesh.Turn(t, p));

    private static bool Same(Point3 a, Point3 b) => a.DistanceTo(b) < 1e-6;

    /// <summary>A sequência mais curta que leva a peça à mesma posição (nenhum giro, um ou dois).</summary>
    public static IReadOnlyList<ModelTurn> Shortest(IReadOnlyList<ModelTurn> turns)
    {
        Point3 x = Turned(new Point3(1, 0, 0), turns), z = Turned(Up, turns);
        return Search([], s => Same(Turned(new Point3(1, 0, 0), s), x) && Same(Turned(Up, s), z))!;
    }

    // dos mais curtos para os mais longos; três giros alcançam as 24 posições
    private static IReadOnlyList<ModelTurn>? Search(IReadOnlyList<ModelTurn> from, Func<IReadOnlyList<ModelTurn>, bool> found)
    {
        List<IReadOnlyList<ModelTurn>> level = [from];
        for (int depth = 0; depth <= 3; depth++)
        {
            if (level.FirstOrDefault(found) is { } hit)
            {
                return hit;
            }

            level = [.. level.SelectMany(s => AllTurns.Select(t => (IReadOnlyList<ModelTurn>)[.. s, t]))];
        }

        return null;
    }

    private static Point3 DirectionOf(FixtureTarget target) => target switch { FixtureTarget.FixedJaw => Jaw, FixtureTarget.Support => Down, _ => Up };

    /// <summary>
    /// Giros que levam a face clicada (normal na posição de agora) para o destino, com o menor giro. Null = face inclinada ou curva: não entra.
    /// </summary>
    public static IReadOnlyList<ModelTurn>? PlaceFace(IReadOnlyList<ModelTurn> turns, Point3 normal, FixtureTarget target)
    {
        ArgumentNullException.ThrowIfNull(turns);
        double length = normal.DistanceTo(Point3.Origin);
        double[] v = length < 1e-9 ? [] : [normal.X / length, normal.Y / length, normal.Z / length];
        if (v.All(c => Math.Abs(c) < 0.99999))
        {
            return null;
        }

        var axis = new Point3(Math.Round(v[0]), Math.Round(v[1]), Math.Round(v[2]));
        return Shortest([.. turns, .. Search([], s => Same(Turned(axis, s), DirectionOf(target)))!]);
    }

    /// <summary>Roda 90° sem tirar a face do lugar: em torno do Y com ela no mordente fixo, em torno do Z no apoio ou para cima.</summary>
    public static IReadOnlyList<ModelTurn> Spin(IReadOnlyList<ModelTurn> turns, FixtureTarget target, bool clockwise) =>
        Shortest([.. turns, target == FixtureTarget.FixedJaw ? clockwise ? ModelTurn.YPlus90 : ModelTurn.YMinus90 : clockwise ? ModelTurn.ZMinus90 : ModelTurn.ZPlus90]);

    /// <summary>
    /// Número da face que está nesta direção na fixação <paramref name="index"/>: a face n é a que fica para cima na fixação n. Null = nenhuma.
    /// </summary>
    private static int? FaceAt(CamJob job, int index, Point3 direction)
    {
        for (int j = 0; j < Count(job); j++)
        {
            // a direção vista da fixação j: desfaz os giros até lá, ou aplica os que faltam
            Point3 d = direction;
            for (int k = index; k > j; k--)
            {
                foreach (ModelTurn t in Place(job, k).Turns.Reverse())
                {
                    d = TriangleMesh.Turn(Inverse(t), d);
                }
            }

            for (int k = index + 1; k <= j; k++)
            {
                d = Turned(d, Place(job, k).Turns);
            }

            if (Same(d, Up))
            {
                return j;
            }
        }

        return null;
    }

    /// <summary>O giro que desfaz este.</summary>
    internal static ModelTurn Inverse(ModelTurn t) => t switch
    {
        ModelTurn.XPlus90 => ModelTurn.XMinus90,
        ModelTurn.XMinus90 => ModelTurn.XPlus90,
        ModelTurn.YPlus90 => ModelTurn.YMinus90,
        ModelTurn.YMinus90 => ModelTurn.YPlus90,
        ModelTurn.ZPlus90 => ModelTurn.ZMinus90,
        ModelTurn.ZMinus90 => ModelTurn.ZPlus90,
        _ => t,
    };

    /// <summary>"Face 1 no mordente fixo, face 2 para cima, face 4 no apoio".</summary>
    public static string PlaceText(CamJob job, int index)
    {
        string Name(Point3 d) => FaceAt(job, index, d) is { } f ? $"face {f + 1}" : "lado ainda sem usinar";
        string text = $"{Name(Jaw)} no mordente fixo, {Name(Up)} para cima, {Name(Down)} no apoio";
        return char.ToUpper(text[0], Br) + text[1..];
    }

    /// <summary>Texto do M00 antes da fixação (sem acento, como o resto do programa).</summary>
    public static string StopText(CamJob job, int index)
    {
        string where = FaceAt(job, index, Jaw) is { } jaw && jaw < index ? $"FACE {jaw + 1} NO MORDENTE FIXO"
            : FaceAt(job, index, Down) is { } down && down < index ? $"FACE {down + 1} NO APOIO" : "TROCAR A POSICAO DA PECA";
        return $"FIXACAO {index + 1} - {where}";
    }

    /// <summary>
    /// CODE-FIXACOES-01: a linha que diz ao Code como a peça foi virada e onde o zero novo fica nela, medido do zero da fixação de antes.
    /// Null = falta o zero ou a peça de uma das duas.
    /// </summary>
    internal static string? StepNote(CamJob before, CamJob now, int number, IReadOnlyList<ModelTurn> turns)
    {
        if (before.PartStep?.Summary is not { } a || now.PartStep?.Summary is not { } b || CamJobZero.Position(before) is not { } from
            || CamJobZero.Position(now) is not { } to || before.WorkOffset is not { } old || now.WorkOffset is not { } code)
        {
            return null;
        }

        // o meio da peça pronta é o mesmo ponto nas duas posições
        static Point3 Middle(StepStockSummary s) => new((s.MinX + s.MaxX) / 2, (s.MinY + s.MaxY) / 2, (s.MinZ + s.MaxZ) / 2);
        var pose = Trajectory.PartPose.Step(p => Turned(p, turns), Middle(a), Middle(b), null);
        return Trajectory.FixtureHeader.Note(new Trajectory.FixtureStep(number, turns, code, pose.ToFirst(to) - from, old), now.Dialect == CamDialect.Fanuc);
    }

    /// <summary>"girar X −90°", ou "mesma posição".</summary>
    public static string TurnText(IReadOnlyList<ModelTurn> turns) => turns.Count == 0 ? "mesma posição" : "girar " + string.Join(" e ", turns.Select(TurnName));

    public static string TurnName(ModelTurn t) => t switch
    {
        ModelTurn.XPlus90 => "X +90°",
        ModelTurn.XMinus90 => "X −90°",
        ModelTurn.YPlus90 => "Y +90°",
        ModelTurn.YMinus90 => "Y −90°",
        ModelTurn.ZPlus90 => "Z +90°",
        ModelTurn.ZMinus90 => "Z −90°",
        ModelTurn.Flip => "180° em torno do X",
        _ => "180° em torno do Y",
    };

    // ---------------------------------------------------------------- sobra

    /// <summary>
    /// Sobra da fixação como bloco, já virada para a seguinte: quanto há de material além da peça pronta em cada lado. As medidas saem do
    /// material simulado; um lado a menos de duas células da parede do contorno, da peça pronta ou do bruto fica exato nele. Null = sem bruto
    /// ou nada sobrou.
    /// </summary>
    public static JobStockShape? Leftover(CamJob job, CamStockTimeline? timeline, IReadOnlyList<ModelTurn> turns) =>
        LeftoverBox(job, timeline) is { } box ? Leftover(job, box, turns) : null;

    /// <summary>As medidas do que sobrou, nas coordenadas desta fixação; null = não foi calculado.</summary>
    internal static (Point3 Low, Point3 High)? LeftoverBox(CamJob job, CamStockTimeline? timeline)
    {
        ArgumentNullException.ThrowIfNull(job);
        if (CamJobStock.Check(job).Solid is not { } stock || job.PartStep is not { Summary: { Valid: true } part })
        {
            return null;
        }

        double[] low = [stock.MinX, stock.MinY, stock.MinZ], high = [stock.MaxX, stock.MaxY, stock.MaxZ];
        if (job.Operations.Any(o => o.Enabled))
        {
            if (timeline is not { Problem: null } || timeline.States.Any(s => s.Status == CamStockStatus.NoState) || CamJobZero.Position(job) is not { } zero)
            {
                return null;
            }

            lock (timeline)
            {
                timeline.ShowAfter(timeline.States.Count - 1);
                HeightMap map = timeline.Map ?? timeline.Voxels!.TopMap();
                int c0 = int.MaxValue, c1 = -1, r0 = int.MaxValue, r1 = -1;
                double top = double.MinValue;
                for (int r = 0; r < map.Rows; r++)
                {
                    for (int c = 0; c < map.Columns; c++)
                    {
                        double h = map[c, r];
                        if (map.IsEmptyCell(c, r) || h <= map.BottomZ + 1e-3 || !Solid(map, c, r, h, zero))
                        {
                            continue;
                        }

                        (c0, c1, r0, r1) = (Math.Min(c0, c), Math.Max(c1, c), Math.Min(r0, r), Math.Max(r1, r));
                        top = Math.Max(top, h);
                    }
                }

                if (c1 < 0)
                {
                    return null;
                }

                double cell = map.CellSize, near = cell * 2;
                high[2] = Math.Min(high[2], Math.Round(top + zero.Z, 3));
                (var from, var to) = (new Point3(stock.MinX, stock.MinY, low[2]), new Point3(stock.MaxX, stock.MaxY, high[2]));
                IReadOnlyList<LeftoverWall> walls = LeftoverWall.Of(job);
                low[0] = -Snap(new Point3(-1, 0, 0), -(map.OriginX + (c0 * cell) + zero.X), -stock.MinX, -part.MinX);
                high[0] = Snap(new Point3(1, 0, 0), map.OriginX + ((c1 + 1) * cell) + zero.X, stock.MaxX, part.MaxX);
                low[1] = -Snap(new Point3(0, -1, 0), -(map.OriginY + (r0 * cell) + zero.Y), -stock.MinY, -part.MinY);
                high[1] = Snap(new Point3(0, 1, 0), map.OriginY + ((r1 + 1) * cell) + zero.Y, stock.MaxY, part.MaxY);

                // SOBRA-FIXACAO-01: a medida que o contorno deixou vale mais que a grade. Sem ela, na dúvida, o lado mais para fora: bloco
                // maior que o de verdade não esconde batida
                double Snap(Point3 side, double v, double whole, double finished)
                {
                    double at = LeftoverWall.Reach(walls, side, v, near, from, to)
                        ?? walls.Where(w => w.Side.DistanceTo(side) < 1e-6).Select(w => w.At).Append(whole).Append(finished).Where(x => Math.Abs(x - v) <= near).DefaultIfEmpty(v).Max();
                    return Math.Min(at, whole);
                }
            }
        }

        return (new Point3(low[0], low[1], low[2]), new Point3(high[0], high[1], high[2]));

        // N23: a grade só guarda a altura; o que uma fixação anterior já tirou por baixo do corte só aparece na forma da sobra que chegou
        bool Solid(HeightMap map, int c, int r, double h, Point3 zero)
        {
            if (job.Carried is not { } carried)
            {
                return true;
            }

            double x = map.CellCenterX(c) + zero.X, y = map.CellCenterY(r) + zero.Y, bottom = map.BottomZ + zero.Z;
            for (double z = h + zero.Z - 1e-3; z > bottom; z -= map.CellSize)
            {
                if (carried.Has(x, y, z))
                {
                    return true;
                }
            }

            return false;
        }
    }

    internal static JobStockShape Leftover(CamJob job, (Point3 Low, Point3 High) box, IReadOnlyList<ModelTurn> turns)
    {
        ArgumentNullException.ThrowIfNull(turns);
        StepStockSummary part = job.PartStep!.Summary;
        double[] low = [box.Low.X, box.Low.Y, box.Low.Z], high = [box.High.X, box.High.Y, box.High.Z];
        // quanto sobra além da peça em cada direção; nunca menos que zero (cortar a peça já é aviso grave da própria fixação)
        double[] pl = [part.MinX, part.MinY, part.MaxZ - part.SizeZ], ph = [part.MaxX, part.MaxY, part.MaxZ];
        double Extra(Point3 direction)
        {
            foreach ((Point3 axis, int i) in new[] { (new Point3(1, 0, 0), 0), (new Point3(0, 1, 0), 1), (new Point3(0, 0, 1), 2) })
            {
                if (Same(Turned(axis, turns), direction))
                {
                    return Math.Max(0, Math.Round(high[i] - ph[i], 3));
                }

                if (Same(Turned(new Point3(-axis.X, -axis.Y, -axis.Z), turns), direction))
                {
                    return Math.Max(0, Math.Round(pl[i] - low[i], 3));
                }
            }

            throw new InvalidOperationException("Direção fora dos eixos.");
        }

        return new JobStockShape(StockShapeKind.Margins)
        {
            XMinus = Extra(new Point3(-1, 0, 0)), XPlus = Extra(new Point3(1, 0, 0)), YMinus = Extra(new Point3(0, -1, 0)), YPlus = Extra(Jaw),
            ZBottom = Extra(Down), ZTop = Extra(Up),
        };
    }

    // ---------------------------------------------------------------- travas e avisos

    /// <summary>O que falta na fixação aberta (trava o programa).</summary>
    public static IReadOnlyList<string> OwnProblems(CamJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        return job.Fixtures is { } plan && !plan.Places[plan.Index].Confirmed ? [PlaceMissing] : [];
    }

    /// <summary>O que impede o programa com todas as fixações, além do que cada uma já diz.</summary>
    public static IReadOnlyList<string> PlanProblems(CamJob job)
    {
        if (job.Fixtures is not { } plan)
        {
            return [];
        }

        var list = new List<string>();
        IReadOnlyList<CamJob> all = All(job);
        list.AddRange(plan.Places.Select((p, i) => (p, i)).Where(x => !x.p.Confirmed).Select(x => $"Fixação {x.i + 1}: confirme a posição da peça"));
        if (!plan.Split)
        {
            list.AddRange(all.Select((j, i) => (j.WorkOffset, i)).Where(x => x.WorkOffset is not null).GroupBy(x => x.WorkOffset).Where(g => g.Count() > 1)
                .Select(g => $"Fixações {string.Join(" e ", g.Select(x => x.i + 1))} com o mesmo G{g.Key}: escolha outro zero, ou gere um programa por fixação"));
            list.AddRange(CamJobBuilder.SharedPosition(all.SelectMany(j => j.Operations)));
        }

        if (all.Any(j => CamJobZero.RotaryUses(j).Count > 0 || j.SideZeros))
        {
            list.Add(Rotary);
        }

        return list;
    }

    /// <summary>O que conferir na fixação aberta. Não trava.</summary>
    public static IReadOnlyList<(int? Operation, string Text)> Warnings(CamJob job, MachineProfile? machine)
    {
        if (job.Fixtures is not { } plan)
        {
            return [];
        }

        var list = new List<(int?, string)>();
        int k = plan.Index;
        if (k > 0 && plan.Places[k].Confirmed && !(FaceAt(job, k, Jaw) < k) && !(FaceAt(job, k, Down) < k))
        {
            list.Add((null, "Nenhuma face já usinada está no mordente fixo nem no apoio: o esquadro depende do bruto"));
        }

        if (!plan.Split && machine is not { ParkAtStop: true, ParkX: not null } and not { ParkAtStop: true, ParkY: not null })
        {
            list.Add((null, "O perfil da máquina não tem posição de parada: no M00 só o Z vai ao limite, a mesa fica onde está"));
        }

        if (job.PartStep is { Summary: { Valid: true } part })
        {
            for (int i = 0; i < job.Operations.Count; i++)
            {
                CamOperationSpec op = job.Operations[i];
                if (op is { Enabled: true, Kind: JobOpKind.Contour, ContourIndex: >= 0 } && op.ContourIndex < job.Contours.Count
                    && job.Contours[op.ContourIndex].BoundsXY() is var b && (b.MinX <= part.MinX + 0.01 || b.MaxX >= part.MaxX - 0.01))
                {
                    list.Add((i, "O contorno passa na ponta da peça: confira o batente, ele não entra na simulação"));
                }
            }
        }

        return list;
    }

    /// <summary>G5x livre para a fixação aberta, o primeiro da lista do controle; null = acabaram.</summary>
    public static int? NextFree(CamJob job)
    {
        HashSet<int> used = [.. All(job).Where((_, i) => i != Index(job)).Select(j => j.WorkOffset).OfType<int>()];
        return CamJobProgram.WorkOffsets(job.Dialect).Where(g => !used.Contains(g)).Select(g => (int?)g).FirstOrDefault();
    }

    /// <summary>Medidas do bloco que sobrou: "80 × 52,5 × 35 mm"; null = não calculado.</summary>
    public static string? SizeText(CamJob job) => CamJobStock.Check(job).Solid is { } s
        ? string.Join(" × ", new[] { s.SizeX, s.SizeY, s.SizeZ }.Select(v => v.ToString("0.##", Br))) + " mm" : null;
}
