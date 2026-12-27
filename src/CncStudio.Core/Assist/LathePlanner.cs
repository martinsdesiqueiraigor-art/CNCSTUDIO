using CncStudio.Core.Cam;
using CncStudio.Core.Scene;

namespace CncStudio.Core.Assist;

/// <summary>
/// O que o usuário digita na revisão do plano do torno (mm e rpm). Null = não informado: aparece em "Falta" e impede aplicar.
/// </summary>
public sealed record LathePlanSetup
{
    public double? SafeZ { get; init; }

    public double? SafeDiameter { get; init; }

    /// <summary>Folga de aproximação.</summary>
    public double? Clearance { get; init; }

    /// <summary>Limite de rotação (G50 / LIMS).</summary>
    public double? MaxRpm { get; init; }

    /// <summary>Recuo do desbaste e do quebra-cavaco dos bedames.</summary>
    public double? Retract { get; init; }

    /// <summary>Profundidade do furo de centro.</summary>
    public double? CenterDepth { get; init; }

    /// <summary>Mergulho por passe dos bedames (canal de face e sangramento).</summary>
    public double? GroovePeck { get; init; }

    /// <summary>Faixa de Ø do bedame de face (catálogo): o banco não guarda.</summary>
    public double? FaceToolMin { get; init; }

    public double? FaceToolMax { get; init; }
}

/// <summary>Tudo que o plano do torno usa. Trocas: índice da etapa → F escolhido; F → T digitado.</summary>
public sealed record LathePlanInput(LatheJob Job, MaterialEntry? Material, ToolBank? Bank, LathePlanSetup Setup)
{
    /// <summary>Rotação máxima do fuso do perfil de máquina ativo; null = não informada.</summary>
    public double? MaxSpindleRpm { get; init; }

    public IReadOnlyDictionary<int, int> ToolChoice { get; init; } = new Dictionary<int, int>();

    public IReadOnlyDictionary<int, int> Positions { get; init; } = new Dictionary<int, int>();
}

/// <summary>
/// Etapa do plano: a ferramenta escolhida (null = nenhuma serve), as que servem (a escolhida primeiro, sem troca) e a operação do CAM.
/// <see cref="Missing"/>: o que falta só nesta etapa; <see cref="Notes"/>: o que conferir.
/// </summary>
public sealed record LathePlanOp(LathePlanStep Step, BankTool? Tool, IReadOnlyList<BankTool> Candidates, LatheOperationSpec? Spec, IReadOnlyList<string> Missing, IReadOnlyList<string> Notes);

public sealed record LathePlanResult(IReadOnlyList<LathePlanOp> Operations, IReadOnlyList<string> Missing, IReadOnlyList<string> LeftOut)
{
    /// <summary>Nada falta e o CAM gera todas as operações.</summary>
    public bool CanApply => Operations.Count > 0 && Missing.Count == 0;

    /// <summary>F → T de cada ferramenta do plano.</summary>
    public IReadOnlyDictionary<int, int> Positions { get; init; } = new Dictionary<int, int>();
}

/// <summary>
/// ASSIST-TORNO-01 S3: escolhe no banco do torno a ferramenta de cada etapa (<see cref="LathePlanShapes"/>), põe os dados de corte do material
/// (brocas: do cadastro) e lista o que falta. Só sugere; nada é suposto. É uma conta sem estado: a tela refaz a cada mudança.
/// </summary>
public static class LathePlanner
{
    private const double Eps = 1e-3;

    public const string MissingMaterial = "Material: escolha o material.";

    public const string EmptyBank = "O banco ativo do torno está vazio. Cadastre as ferramentas ou escolha outro banco; o Assist só usa ferramentas do banco.";

    private static string N(double v) => LathePlanShapes.N(v);

    public static LathePlanResult Plan(LathePlanInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        LathePlanShape shape = LathePlanShapes.Read(input.Job);
        List<BankTool> tools = input.Bank is { Machine: ToolBankMachine.Lathe } bank ? [.. bank.Tools.Where(t => t.Active && t.Hand != LatheToolHand.Left).OrderBy(t => t.Number)] : [];
        if (shape.Steps.Count == 0 || tools.Count == 0)
        {
            return new LathePlanResult([], [.. shape.Missing, .. tools.Count == 0 ? new[] { EmptyBank } : []], shape.LeftOut);
        }

        var ops = new List<LathePlanOp>();
        var positions = new Dictionary<int, int>();
        for (int i = 0; i < shape.Steps.Count; i++)
        {
            LathePlanStep step = shape.Steps[i];
            (IReadOnlyList<BankTool> fit, string why) = Candidates(step, tools, input.Job);
            BankTool? tool = input.ToolChoice.TryGetValue(i, out int f) ? fit.FirstOrDefault(t => t.Number == f) ?? fit.FirstOrDefault() : fit.FirstOrDefault();
            if (tool is null)
            {
                ops.Add(new LathePlanOp(step, null, [], null, [$"{Name(step.Kind)}: {why}"], []));
                continue;
            }

            if (!positions.TryGetValue(tool.Number, out int t))
            {
                t = input.Positions.TryGetValue(tool.Number, out int typed) ? typed : FreePosition(positions.Values, input.Positions);
                positions[tool.Number] = t;
            }

            var missing = new List<string>();
            LatheOperationSpec spec = Build(step, tool, t, input, missing);
            ops.Add(new LathePlanOp(step, tool, fit, spec, missing, Notes(step, tool, input.Job)));
        }

        List<string> all = [.. input.Material is null ? new[] { MissingMaterial } : [], .. ops.SelectMany(o => o.Missing), .. PositionErrors(positions), .. Limits(input)];
        if (all.Count == 0)
        {
            // cada operação é gerada de verdade: o que o CAM recusa também impede aplicar
            LatheJob trial = Trial(input.Job, ops);
            all.AddRange(LatheJobBuilder.BuildOperations(trial, input.MaxSpindleRpm).Where(r => !r.Ok).Select(r => $"{Name(ops[r.Index].Step.Kind)}: {r.Error}"));
            all.AddRange(ToolBankPick.LatheOutsideBank(trial, input.Bank).Select(x => x.Error));
        }

        return new LathePlanResult(ops, [.. all.Distinct()], shape.LeftOut) { Positions = positions };
    }

    public static string Name(LathePlanKind kind) => kind switch
    {
        LathePlanKind.Facing => "Facear",
        LathePlanKind.RoughOutside => "Desbaste externo",
        LathePlanKind.FinishOutside => "Acabamento externo",
        LathePlanKind.CenterDrill => "Furo de centro",
        LathePlanKind.Drill => "Furo",
        LathePlanKind.Inside => "Interno",
        LathePlanKind.FaceGroove => "Canal de face",
        _ => "Sangrar",
    };

    /// <summary>Cópia do Trabalho com as operações do plano no lugar das dele (o Trabalho aberto não muda).</summary>
    private static LatheJob Trial(LatheJob job, IReadOnlyList<LathePlanOp> ops)
    {
        var copy = new LatheJob
        {
            Name = job.Name, Dialect = job.Dialect, ProgramNumber = job.ProgramNumber, WorkOffset = job.WorkOffset, Coolant = job.Coolant, Stock = job.Stock, Profile = job.Profile,
            Bore = job.Bore, FaceProfile = job.FaceProfile, ZeroFace = job.ZeroFace, Model = job.Model, Fixation = job.Fixation,
        };
        copy.Operations.AddRange(ops.Select(o => o.Spec!));
        return copy;
    }

    // ---------------------------------------------------------------- ferramenta

    /// <summary>
    /// Broca de centro no banco: o tipo próprio ou a broca com corte de até 2 × Ø (regra do Igor, 22/12: centro = 2 × Ø; furo = 10, 15 ou 20 × Ø).
    /// </summary>
    private static bool IsCenter(BankTool t) =>
        t.Type == BankToolType.CenterDrill || (t is { Type: BankToolType.Drill, Diameter: { } d, CuttingLength: { } c } && c <= (2 * d) + Eps);

    private static (IReadOnlyList<BankTool> Fit, string Why) Candidates(LathePlanStep step, List<BankTool> tools, LatheJob job)
    {
        switch (step.Kind)
        {
            case LathePlanKind.Facing or LathePlanKind.RoughOutside:
                return (Outside(tools, job, rough: true), "nenhuma pastilha de desbaste externo com raio da ponta no banco.");
            case LathePlanKind.FinishOutside:
                return (Outside(tools, job, rough: false), "nenhuma pastilha externa com raio da ponta que caiba nos cantos do perfil.");
            case LathePlanKind.CenterDrill:
                return ([.. tools.Where(t => IsCenter(t) && t.Diameter <= step.Diameter + Eps)], $"nenhuma broca de centro até Ø{N(step.Diameter)} no banco (corte de até 2 × Ø).");
            case LathePlanKind.Drill:
                return ([.. tools.Where(t => t.Type == BankToolType.Drill && !IsCenter(t) && t.Diameter is { } d && Math.Abs(d - step.Diameter) < 0.01
                        && t.CuttingLength >= step.TopZ - DrillBottom(step, t) - Eps)],
                    $"nenhuma broca Ø{N(step.Diameter)} no banco com comprimento de corte para Z{N(step.BottomZ)}.");
            case LathePlanKind.Inside:
                // barra maior primeiro (mais firme); sem Ø no código do suporte não dá para saber se cabe
                return ([.. tools.Where(t => t is { Type: BankToolType.TurnInternal, NoseRadius: > 0 } && Bar(t) is { } bar && Body(t, bar) <= step.Diameter + Eps
                        && (step.TopZ - step.BottomZ) / bar <= LatheJobValidation.SteelBarRatio + 1e-9).OrderByDescending(Bar)],
                    $"nenhuma barra interna no banco que caiba no Ø{N(step.Diameter)} e alcance Z{N(step.BottomZ)} (até {N(LatheJobValidation.SteelBarRatio)} × Ø; o Ø vem do código do suporte).");
            case LathePlanKind.FaceGroove:
                double width = (step.Diameter - step.InnerDiameter) / 2;
                return ([.. tools.Where(t => t.Type == BankToolType.PartFace && t.InsertWidth is > 0 and { } w && w <= width + Eps).OrderByDescending(t => t.InsertWidth)],
                    $"nenhum bedame de face no banco com até {N(width)} mm de largura.");
            default:
                double free = step.BottomZ - (job.Stock!.FaceZ!.Value - job.Stock.Length!.Value);
                return ([.. tools.Where(t => t.Type == BankToolType.PartExternal && t.InsertWidth is > 0 and { } w && w <= free + Eps).OrderByDescending(NamedForParting)],
                    "nenhum bedame externo no banco com largura que caiba na sobra da barra.");
        }
    }

    /// <summary>O banco não separa bedame de canal e de sangrar: o nome do cadastro desempata, e a tela deixa trocar.</summary>
    private static bool NamedForParting(BankTool t) => t.Name?.Contains("sangr", StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>
    /// Pastilhas externas: primeiro as que alcançam o perfil inteiro, depois as de alcance não conferido, depois as que deixam resto. No
    /// empate, desbaste = maior raio da ponta; acabamento = menor, e só raio que cabe nos cantos côncavos.
    /// </summary>
    private static IReadOnlyList<BankTool> Outside(List<BankTool> tools, LatheJob job, bool rough)
    {
        double corner = job.Profile!.Segments.Where(g => g.IsArc && Concave(g)).Select(g => g.Radius).DefaultIfEmpty(double.PositiveInfinity).Min();
        return
        [
            .. tools.Where(t => t is { Type: BankToolType.TurnExternal, NoseRadius: > 0 } && (rough || t.NoseRadius <= corner + Eps))
                .OrderBy(t => Reach(t, job) switch { true => 0, null => 1, _ => 2 })
                .ThenBy(t => rough ? -t.NoseRadius : t.NoseRadius),
        ];
    }

    /// <summary>Arco côncavo do lado de fora (canto da peça): o centro fica para fora do meio do arco.</summary>
    private static bool Concave(Segment2 g)
    {
        IReadOnlyList<Point2> p = [.. g.Sample(0.01)];
        return g.Center.Y > p[p.Count / 2].Y;
    }

    /// <summary>A pastilha alcança todo o perfil? Null = o cadastro não deixa conferir (falta ISO ou suporte).</summary>
    private static bool? Reach(BankTool t, LatheJob job) =>
        LatheReach.MaxAngle(new LatheTool(1) { IsoCode = t.IsoCode, HolderCode = t.HolderCode, LeadAngle = t.LeadAngle }) is { } a
            ? !LatheReach.Envelope(job.Profile!, a.Degrees, false).HasRest
            : null;

    private static double? Bar(BankTool t) => InsertIso.BoringBarDiameter(t.HolderCode);

    /// <summary>Tamanho da barra com a ponta da pastilha: Ø + 0,3 × a largura da pastilha, como o simulador desenha.</summary>
    private static double Body(BankTool t, double bar) => bar + (0.3 * (InsertIso.Parse(t.IsoCode?.Replace(" ", "", StringComparison.Ordinal))?.Size ?? 0));

    private static List<string> Notes(LathePlanStep step, BankTool tool, LatheJob job)
    {
        var notes = new List<string>();
        switch (step.Kind)
        {
            case LathePlanKind.RoughOutside or LathePlanKind.FinishOutside:
                if (Reach(tool, job) is not true and var reach)
                {
                    notes.Add(reach is null ? "alcance não conferido (falta ISO ou suporte no cadastro)" : "não alcança o rebaixo: deixa resto");
                }

                break;
            case LathePlanKind.Drill:
                if (step.TipAngle is { } drawn && tool.TipAngle is { } tip && Math.Abs(drawn - tip) > 2)
                {
                    notes.Add($"ponta do desenho {N(Math.Round(drawn))}°, broca {N(tip)}°");
                }

                notes.Add("bicada de 1 × Ø, como na fresa");
                break;
            case LathePlanKind.Inside:
                notes.Add("passe do material; confira para a barra");
                break;
            case LathePlanKind.Parting:
                notes.Add("alcance do bedame até o centro não conferido");
                break;
        }

        return notes;
    }

    // ---------------------------------------------------------------- posição na torre

    private static int FreePosition(IEnumerable<int> used, IReadOnlyDictionary<int, int> typed)
    {
        HashSet<int> taken = [.. used, .. typed.Values];
        return Enumerable.Range(1, 99).First(n => !taken.Contains(n));
    }

    private static IEnumerable<string> PositionErrors(Dictionary<int, int> positions)
    {
        foreach ((int f, int t) in positions.Where(p => p.Value is < 1 or > 99))
        {
            yield return $"F{f}: T{t} não vale (1 a 99).";
        }

        foreach (IGrouping<int, KeyValuePair<int, int>> g in positions.GroupBy(p => p.Value).Where(g => g.Count() > 1))
        {
            yield return $"T{g.Key} repetido: {string.Join(" e ", g.Select(p => "F" + p.Key))}.";
        }
    }

    private static IEnumerable<string> Limits(LathePlanInput input)
    {
        if (input.Setup.MaxRpm is { } typed && input.MaxSpindleRpm is { } limit && typed > limit)
        {
            yield return $"Rotação máxima: {N(typed)} rpm passa do limite do fuso da máquina ({N(limit)}).";
        }
    }

    // ---------------------------------------------------------------- operação

    /// <summary>Z da ponta da broca: passante desce a ponta inteira além do fim da peça.</summary>
    private static double DrillBottom(LathePlanStep step, BankTool t) =>
        step.HoleEnd == LatheHoleEnd.Through && t.TipAngle is > 0 and < 180 and { } a ? step.BottomZ - (step.Diameter / 2 / Math.Tan(a * Math.PI / 360)) : step.BottomZ;

    private static LatheOperationSpec Build(LathePlanStep step, BankTool tool, int t, LathePlanInput input, List<string> missing)
    {
        LathePlanSetup setup = input.Setup;
        TurningData data = input.Material?.Turning ?? new TurningData();
        double Typed(double? v, string name, bool zero = false)
        {
            if (v is { } x && double.IsFinite(x) && (zero ? x >= 0 : x > 0))
            {
                return x;
            }

            missing.Add(v is null ? $"{name}: digite o valor." : $"{name}: valor inválido.");
            return 0;
        }

        double Cut(double? v, string name)
        {
            if (v is null && input.Material is { } m)
            {
                missing.Add($"Material {m.Name}: {name} de torno (Bibliotecas › Materiais).");
            }

            return v ?? 0;
        }

        double Record(double? v, string name)
        {
            if (v is not > 0)
            {
                missing.Add($"F{tool.Number} ({tool.Name}): {name} no cadastro da broca.");
            }

            return v ?? 0;
        }

        double safeZ = Typed(setup.SafeZ, "Z seguro"), safeD = Typed(setup.SafeDiameter, "Ø seguro"), clearance = Typed(setup.Clearance, "Folga de aproximação"), maxRpm = Typed(setup.MaxRpm, "Rotação máxima");
        if (setup.SafeZ is { } z && z <= input.Job.Stock!.FaceZ)
        {
            missing.Add($"Z seguro: precisa ficar à frente da barra (Z{N(input.Job.Stock.FaceZ.Value)}).");
        }

        if (setup.SafeDiameter is { } d && d <= input.Job.Stock!.Diameter)
        {
            missing.Add($"Ø seguro: precisa ser maior que a barra (Ø{N(input.Job.Stock.Diameter.Value)}).");
        }

        LatheOperationSpec Op(LatheOpKind kind, string label, double speed, double rpm = 0)
        {
            LatheOperationSpec spec = ToolBankPick.ApplyLathe(new LatheOperationSpec(kind, new LatheTool(t)), tool, t);
            // torneamento usa a velocidade do material; só a broca usa a rotação do cadastro ou da broca do material
            return spec with { Tool = spec.Tool with { SurfaceSpeed = speed, MaxRpm = maxRpm, Rpm = rpm }, Label = label, SafeZ = safeZ, SafeDiameter = safeD, Clearance = clearance };
        }

        LatheOperationSpec Turn(string label, double speed, bool inside, bool rough, bool finish) => Op(LatheOpKind.Turning, label, speed) with
        {
            Turning = new TurningParams(step.Diameter, inside, rough, finish, clearance, Cut(data.DepthOfCut, "profundidade de passe"), Typed(setup.Retract, "Recuo"),
                Cut(data.AllowanceR, "sobremetal no raio"), Cut(data.AllowanceZ, "sobremetal em Z"), Cut(data.RoughFeed, "avanço de desbaste"), Cut(data.FinishFeed, "avanço de acabamento"))
            { Compensation = NoseCompensation.Computer, Undercut = LatheUndercut.Reach, Region = step.Region },
        };

        LatheOperationSpec Hole(string label, double bottom, double peck)
        {
            // o cadastro vale mais; o que faltar na broca vem do material (Igor, 25/12), sem passar da rotação máxima
            bool drill = tool.Type == BankToolType.Drill;
            double? byMaterial = drill && tool.Rpm is not > 0 && input.Material?.DrillRpm(tool.Diameter) is { } r ? (maxRpm > 0 ? Math.Min(r, maxRpm) : r) : null;
            double rpm = byMaterial ?? Record(tool.Rpm, "rotação");
            double feed = drill && tool.FeedZ is not > 0 && input.Material?.DrillFeed is > 0 and { } perRev ? perRev * rpm : Record(tool.FeedZ, "avanço Z");
            if (rpm > maxRpm && maxRpm > 0)
            {
                missing.Add($"F{tool.Number} ({tool.Name}): {N(rpm)} rpm do cadastro passa da rotação máxima ({N(maxRpm)}).");
            }

            // o cadastro guarda mm/min; o torno programa por volta
            return Op(LatheOpKind.Drilling, label, 0, rpm) with { Drill = new LatheDrillSpec(step.TopZ, bottom, peck, rpm > 0 ? Math.Round(feed / rpm, 4) : 0) };
        }

        switch (step.Kind)
        {
            case LathePlanKind.Facing:
                return Op(LatheOpKind.Facing, "FACEAR", Cut(data.RoughSpeed, "velocidade de desbaste")) with
                {
                    Facing = new FacingSpec(step.Diameter, 0, step.TopZ, step.BottomZ, Cut(data.DepthOfCut, "profundidade de passe"), Cut(data.FinishFeed, "avanço de acabamento")),
                };
            case LathePlanKind.RoughOutside:
                return Turn("DESBASTE EXTERNO", Cut(data.RoughSpeed, "velocidade de desbaste"), false, true, false);
            case LathePlanKind.FinishOutside:
                return Turn("ACABAMENTO EXTERNO", Cut(data.FinishSpeed, "velocidade de acabamento"), false, false, true);
            case LathePlanKind.Inside:
                return Turn("INTERNO", Cut(data.RoughSpeed, "velocidade de desbaste"), true, true, true);
            case LathePlanKind.CenterDrill:
                double depth = Typed(setup.CenterDepth, "Profundidade do furo de centro");
                if (tool.CuttingLength is { } cut && depth > cut + Eps)
                {
                    missing.Add($"Profundidade do furo de centro: {N(depth)} passa do corte da F{tool.Number} ({N(cut)} mm).");
                }

                if (depth > step.TopZ - step.BottomZ + Eps)
                {
                    missing.Add($"Profundidade do furo de centro: {N(depth)} passa do fundo do furo.");
                }

                return Hole("FURO DE CENTRO", step.TopZ - depth, depth);
            case LathePlanKind.Drill:
                return Hole($"FURO D{Code(step.Diameter)}", DrillBottom(step, tool), step.Diameter);
            case LathePlanKind.FaceGroove:
                double feed = Cut(data.GrooveFeed, "avanço de canal");
                double min = Typed(setup.FaceToolMin, "Ø mínimo do bedame de face"), max = Typed(setup.FaceToolMax, "Ø máximo do bedame de face");
                return Op(LatheOpKind.FaceGrooving, "CANAL DE FACE", Cut(data.GrooveSpeed, "velocidade de canal")) with
                {
                    // sem avanço reduzido nem sobremetal: o material não tem esses dados
                    FaceGroove = new FaceGroovingParams(step.Diameter, step.InnerDiameter, step.TopZ, step.BottomZ, tool.InsertWidth!.Value, Typed(setup.GroovePeck, "Mergulho por passe do bedame"),
                        Typed(setup.Retract, "Recuo"), feed, feed, step.InnerDiameter, 0, min, max, clearance),
                };
            default:
                double partFeed = Cut(data.GrooveFeed, "avanço de canal");
                return Op(LatheOpKind.Parting, "SANGRAR", Cut(data.GrooveSpeed, "velocidade de canal")) with
                {
                    Parting = new PartingParams(step.BottomZ, step.Diameter, 0, tool.InsertWidth!.Value, partFeed, partFeed, step.Diameter, Typed(setup.GroovePeck, "Mergulho por passe do bedame"),
                        Typed(setup.Retract, "Recuo"), clearance),
                };
        }
    }

    /// <summary>Número no nome da operação (vai para o comentário do programa): ponto decimal.</summary>
    private static string Code(double v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
}
