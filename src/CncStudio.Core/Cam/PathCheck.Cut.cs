using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;
using CncStudio.Core.Simulation;
using CncStudio.Core.Trajectory;

namespace CncStudio.Core.Cam;

/// <summary>CONFERIDOR-01: o corte contra a peça pronta, movimento por movimento. Sem peça 3D, contra o contorno do desenho.</summary>
public static partial class PathCheck
{
    /// <summary>
    /// Folga lateral (mm). A fresa certa encosta na parede e a malha é feita de triângulos: sem a folga, o encosto seria acusado. Invasão de
    /// lado menor que isto não aparece.
    /// </summary>
    internal const double SideSlack = 0.05;

    /// <summary>Invasão mínima (mm) para acusar.</summary>
    internal const double CutTolerance = 0.05;

    /// <summary>Distância (mm) entre um ponto conferido e outro ao longo do movimento.</summary>
    private const double CutStep = 0.5;

    /// <summary>
    /// Furo até 5% menor que a broca é conferir, não grave: a peça 3D costuma trazer o furo roscado no diâmetro menor da rosca, e a broca
    /// certa passa um pouco dele (6,647 no modelo, broca 6,8).
    /// </summary>
    private const double DrillOversize = 0.05;

    /// <summary>O pior ponto de uma operação. <see cref="Below"/>: quanto passa do fundo; senão a fresa só entra de lado.</summary>
    private sealed record Hit(double Depth, bool Below, Move Move, Point3 Tip);

    /// <summary>Movimentos de corte de cada operação do programa.</summary>
    private static Dictionary<int, List<Move>> CutsByOperation(PathProgram program)
    {
        var cuts = new Dictionary<int, List<Move>>();
        foreach (Move m in program.Analysis.ToolPath.Moves)
        {
            if (!m.IsRapid && program.OperationOf(m.LineNumber) is { } op)
            {
                (cuts.TryGetValue(op, out List<Move>? list) ? list : cuts[op] = []).Add(m);
            }
        }

        return cuts;
    }

    /// <summary>Corta fora do desenho de propósito: chanfro, furo de centro e macho. O que passar da peça é conferir, não grave.</summary>
    private static bool OnPurpose(CamOperationSpec s, HandoffTool? tool) =>
        s.Kind == JobOpKind.Chamfer || (s.Kind == JobOpKind.Drilling && (s.Drill?.Cycle == DrillCycleKind.Tap || tool?.Type == BankToolTypes.Code(BankToolType.CenterDrill)));

    /// <summary>
    /// Forma da ferramenta para a conferência; null = o armário não diz (supor topo reto acusaria a esférica certa). Broca e fresa em V
    /// valem pelo corpo: a ponta passa do fundo de propósito.
    /// </summary>
    private static ToolProfile? KnownShape(CamOperationSpec s, HandoffTool? tool)
    {
        if (tool?.Type is not { } code)
        {
            return null;
        }

        ToolProfile? profile = CamHandoffCode.ProfileOf(tool, s.Tool.Diameter);
        if (profile is null && s.Drill is { TipAngle: > 0 and < 180 } drill)
        {
            profile = new ToolProfile(ToolTipShape.Cone, s.Tool.Radius, TipAngle: drill.TipAngle);
        }

        // sem o raio de canto ou o ângulo da ponta, a forma também não é conhecida
        return profile ?? (BankToolTypes.FromCode(code) is BankToolType.EndMill or BankToolType.FaceMill or BankToolType.Tap or BankToolType.Reamer or BankToolType.BoringHead ? ToolProfile.Flat(s.Tool.Diameter) : null);
    }

    internal static PathAnswer Cut(CamJob job, PathProgram program, CamHandoff handoff, TriangleMesh? part, CancellationToken cancel)
    {
        Dictionary<int, List<Move>> cuts = CutsByOperation(program);
        Dictionary<int, HandoffTool> tools = handoff.Tools.GroupBy(t => t.Number).ToDictionary(g => g.Key, g => g.First());
        Point3 zero = CamJobZero.Position(job) ?? default;
        TriangleMesh? placed = part?.Translated(-zero.X, -zero.Y, -zero.Z);
        // STEP-PRECISAO-01: o acabamento 3D é conferido contra a mesma malha em que foi calculado; peça de outro lugar vale para todas
        var fine = new Dictionary<TriangleMesh, TriangleMesh>(ReferenceEqualityComparer.Instance);
        TriangleMesh? PlacedFor(CamOperationSpec s)
        {
            if (part is null || !ReferenceEquals(part, job.PartMesh) || job.FinePart is null || !CamFinePart.Applies(s)
                || CamSurface3D.ModelOf(job, s, part) is not { Error: null } model || ReferenceEquals(model.Mesh, part))
            {
                return placed;
            }

            return fine.TryGetValue(model.Mesh, out TriangleMesh? known) ? known : fine[model.Mesh] = model.Mesh.Translated(-zero.X, -zero.Y, -zero.Z);
        }

        var found = new List<PathFinding>();
        var open = new List<(int Operation, string Why)>();
        for (int i = 0; i < job.Operations.Count; i++)
        {
            CamOperationSpec s = job.Operations[i];
            if (!s.Enabled)
            {
                continue;
            }

            HandoffTool? tool = tools.GetValueOrDefault(s.Tool.Number);
            if (Turned(s))
            {
                open.Add((i, "peça girada"));
            }
            else if (!cuts.TryGetValue(i, out List<Move>? moves))
            {
                open.Add((i, "o programa não é a trajetória calculada"));
            }
            else if (placed is null && job.PartStep is not null)
            {
                open.Add((i, "a peça 3D não está aberta"));
            }
            else
            {
                (PathFinding? finding, string? why) = PlacedFor(s) is { } mesh ? AgainstPart(s, i, moves, tool, mesh, cancel) : AgainstContour(job, i, moves, tool, zero, cancel);
                if (finding is not null)
                {
                    found.Add(finding);
                }

                if (why is not null)
                {
                    open.Add((i, why));
                }
            }
        }

        string title = placed is null ? "Corte no contorno" : "Corte na peça pronta";
        return new PathAnswer(PathQuestion.Cut)
        {
            Findings = found,
            Unchecked = open.Count == 0 ? null : $"{title}: não conferido ({string.Join("; ", open.GroupBy(o => o.Why).Select(g => $"{Ops(g.Select(o => o.Operation))}: {g.Key}"))})",
        };
    }

    // ---------------------------------------------------------------- peça 3D

    private static (PathFinding? Finding, string? Unchecked) AgainstPart(CamOperationSpec s, int index, List<Move> moves, HandoffTool? tool, TriangleMesh part, CancellationToken cancel)
    {
        if (KnownShape(s, tool) is not { } profile)
        {
            return (null, "o armário não diz a forma da ferramenta");
        }

        if (profile.Radius <= 2 * SideSlack)
        {
            return (null, "ferramenta fina demais para a folga da conferência");
        }

        (ITipCutter body, double up) = CutterOf(part, profile, SideSlack);
        var core = new Lazy<(ITipCutter Cutter, double Up)>(() => CutterOf(part, profile, profile.Radius / 2));
        var gate = new object();
        Hit? worst = null;
        Cores.Each(moves.Count, m =>
        {
            Hit? mine = null;
            foreach (Point3 p in Points(moves[m]))
            {
                if (body.TipHeight(p.X, p.Y) is not { } touch || touch - (p.Z + up) is not (> CutTolerance and var side))
                {
                    continue;
                }

                // o miolo da ferramenta também entra: passou do fundo; só a beirada entra: é de lado
                double below = core.Value.Cutter.TipHeight(p.X, p.Y) is { } middle ? middle - (p.Z + core.Value.Up) : 0;
                mine = Worse(mine, below > CutTolerance ? new Hit(below, true, moves[m], p) : new Hit(side, false, moves[m], p));
            }

            if (mine is not null)
            {
                lock (gate)
                {
                    worst = Worse(worst, mine);
                }
            }
        }, cancel);
        if (worst is null)
        {
            return (null, null);
        }

        double sideways = worst.Below ? 0 : Sideways(part, profile, worst.Tip);
        bool drilled = s.Kind == JobOpKind.Drilling && !worst.Below && sideways <= profile.Radius * DrillOversize;
        string text = worst.Below ? $"Corta {Mm(worst.Depth)} mm abaixo da peça"
            : s.Kind == JobOpKind.Drilling ? $"A ferramenta passa {Mm(sideways)} mm da parede do furo na peça 3D"
            : $"Entra {Mm(sideways)} mm de lado na peça";
        return (FoundAt(text, index, worst.Move, worst.Tip) with { Grave = !drilled && !OnPurpose(s, tool) }, null);
    }

    private static Hit Worse(Hit? a, Hit b) => a is null || (b.Below && !a.Below) || (b.Below == a.Below && b.Depth > a.Depth) ? b : a;

    private static PathFinding FoundAt(string text, int operation, Move move, Point3 at) =>
        new(text, operation) { Line = move.LineNumber, Point = at, Detail = $"linha {move.LineNumber}, {At(at)}" };

    /// <summary>Ferramenta com o raio diminuído de <paramref name="slack"/> e quanto a ponta dela fica acima da ponta de verdade.</summary>
    private static (ITipCutter Cutter, double Up) CutterOf(TriangleMesh part, ToolProfile profile, double slack) => profile.Shape switch
    {
        ToolTipShape.Ball => (SurfaceCutters.Create(part, CutterShape.Ball, profile.Radius - slack), slack == SideSlack ? slack : 0),
        ToolTipShape.BullNose => (SurfaceCutters.Create(part, CutterShape.BullNose, profile.Radius - slack, Math.Max(0, profile.CornerRadius - slack)), 0),
        ToolTipShape.Cone => (SurfaceCutters.Create(part, CutterShape.Flat, profile.Radius - slack), profile.HeightAt(profile.Radius)),
        _ => (SurfaceCutters.Create(part, CutterShape.Flat, profile.Radius - slack), 0),
    };

    /// <summary>Quanto a ferramenta entra de lado neste ponto: o raio que sobra para ela não encostar mais.</summary>
    private static double Sideways(TriangleMesh part, ToolProfile profile, Point3 tip)
    {
        double low = SideSlack, high = profile.Radius / 2;
        while (high - low > 0.02)
        {
            double middle = (low + high) / 2;
            (ITipCutter cutter, double up) = CutterOf(part, profile, middle);
            (low, high) = cutter.TipHeight(tip.X, tip.Y) is { } touch && touch - (tip.Z + up) > CutTolerance ? (middle, high) : (low, middle);
        }

        return high;
    }

    private static IEnumerable<Point3> Points(Move move)
    {
        var line = new List<Point3> { move.Start };
        move.AppendPolyline(line, 0.01);
        for (int p = 0; p + 1 < line.Count; p++)
        {
            int steps = Math.Max(1, (int)Math.Ceiling(line[p].DistanceTo(line[p + 1]) / CutStep));
            for (int k = p == 0 ? 0 : 1; k <= steps; k++)
            {
                yield return Point3.Lerp(line[p], line[p + 1], (double)k / steps);
            }
        }
    }

    // ---------------------------------------------------------------- só com DXF

    private static (PathFinding? Finding, string? Unchecked) AgainstContour(CamJob job, int index, List<Move> moves, HandoffTool? tool, Point3 zero, CancellationToken cancel)
    {
        CamOperationSpec s = job.Operations[index];
        if (s.Kind == JobOpKind.Facing)
        {
            return (null, null); // passa do contorno por natureza: limpa o topo todo
        }

        if (s.Kind == JobOpKind.Drilling)
        {
            return (AgainstCircles(job, index, moves, tool, zero), null);
        }

        if (s.Kind == JobOpKind.Contour && s.ContourParams?.Side == ContourSide.OnLine)
        {
            return (null, "contorno sobre a linha não tem lado da peça");
        }

        Contour? own = s.ContourIndex >= 0 && s.ContourIndex < job.Contours.Count ? job.Contours[s.ContourIndex] : null;
        if (own is null || s.Kind is not (JobOpKind.Contour or JobOpKind.Pocket or JobOpKind.Chamfer) || s.Geometry is { Loops: LoopFilter.Auto })
        {
            return (null, "falta a peça 3D");
        }

        bool inside = s.Kind == JobOpKind.Pocket || (s.Kind == JobOpKind.Contour ? s.ContourParams!.Side : s.Chamfer!.Side) == ContourSide.Inside;
        List<LeadWall> walls = [new LeadWall(own, inside)];
        if (s is { Kind: JobOpKind.Pocket, Islands: true })
        {
            walls.AddRange(CamOperations.FindIslands(own, job.Contours).Select(i => new LeadWall(i, false)));
        }

        var measure = new WallDistance(walls);
        double top = s.Levels.TopZ - zero.Z, tan = s.Kind == JobOpKind.Chamfer ? Math.Tan(s.Chamfer!.TipAngle / 2 * Math.PI / 180) : 0;
        double worst = 0;
        (Move Move, Point3 At)? where = null;
        foreach (Move move in moves.Where(m => Math.Min(m.Start.Z, m.End.Z) < top - 1e-6))
        {
            cancel.ThrowIfCancellationRequested();
            Point3? before = null;
            foreach (Point3 p in Points(move))
            {
                if (p.Z >= top - 1e-6)
                {
                    before = null;
                    continue;
                }

                // na fresa em V vale a largura dela no topo da peça
                double radius = tan > 0 ? Math.Min(s.Tool.Radius, (top - p.Z) * tan) : s.Tool.Radius;
                double over = radius + measure.Past(new Point2(p.X + zero.X, p.Y + zero.Y), before is null);
                before = p;
                if (over > worst)
                {
                    (worst, where) = (over, (move, p));
                }
            }
        }

        if (worst <= CutTolerance || where is not { } hit)
        {
            return (null, null);
        }

        return (s.Kind == JobOpKind.Chamfer
            ? FoundAt($"O chanfro passa {Mm(worst)} mm do contorno, de propósito: confira a largura", index, hit.Move, hit.At) with { Grave = false }
            : FoundAt($"Corta {Mm(worst)} mm além do contorno", index, hit.Move, hit.At), null);
    }

    /// <summary>Furação só com desenho: a ferramenta contra o círculo de cada furo.</summary>
    private static PathFinding? AgainstCircles(CamJob job, int index, List<Move> moves, HandoffTool? tool, Point3 zero)
    {
        CamOperationSpec s = job.Operations[index];
        IReadOnlyList<DrillHole> holes = CamOperations.HolesFromCircles(job.Contours);
        double worst = CutTolerance, small = 1;
        Move? at = null;
        foreach (Move move in moves)
        {
            var center = new Point2(move.End.X + zero.X, move.End.Y + zero.Y);
            double[] here = [.. holes.Where(h => h.Center.DistanceTo(center) < 0.01).Select(h => h.Diameter / 2)];
            if (here.Length > 0 && s.Tool.Radius - here.Max() > worst)
            {
                (worst, small, at) = (s.Tool.Radius - here.Max(), here.Max(), move);
            }
        }

        return at is not { } m ? null
            : FoundAt($"A ferramenta passa {Mm(worst)} mm da parede do furo no desenho", index, m, m.End) with { Grave = worst > small * DrillOversize && !OnPurpose(s, tool) };
    }

    /// <summary>
    /// A medida do <see cref="ContourLead"/> no percurso todo: distância do centro da fresa às paredes, negativa do lado certo. De que lado
    /// está só é refeito quando o ponto pode ter atravessado a parede (andou mais que a distância até ela).
    /// </summary>
    private sealed class WallDistance(IReadOnlyList<LeadWall> walls)
    {
        private readonly (Contour Contour, bool Inside, List<Point2> Polygon)[] _walls = [.. walls.Select(w => (w.Contour, w.Inside, w.Contour.Sample(0.002)))];
        private readonly (Point2 At, double Distance, bool Right)[] _last = new (Point2, double, bool)[walls.Count];

        public double Past(Point2 p, bool restart)
        {
            double worst = double.NegativeInfinity;
            for (int i = 0; i < _walls.Length; i++)
            {
                (Contour contour, bool inside, List<Point2> polygon) = _walls[i];
                double d = contour.ClosestPoint(p).Point.DistanceTo(p);
                bool right = !restart && p.DistanceTo(_last[i].At) < _last[i].Distance ? _last[i].Right : CamOperations.PointInside(polygon, p) == inside;
                _last[i] = (p, d, right);
                worst = Math.Max(worst, right || d <= 0.01 ? -d : d);
            }

            return worst;
        }
    }
}
