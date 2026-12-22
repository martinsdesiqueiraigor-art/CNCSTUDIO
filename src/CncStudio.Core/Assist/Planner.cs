using System.Globalization;
using CncStudio.Core.Cam;

namespace CncStudio.Core.Assist;

/// <summary>
/// Dados do plano automático 2D. <see cref="Thickness"/>: espessura do bruto (topo da peça em Z0).
/// <see cref="Tools"/>: ferramentas do armário ativo da fresa, o mesmo do CAM (ASSIST-BANCO-01); o plano só usa estas.
/// <see cref="MaxSpindleRpm"/>: limite do fuso do perfil da máquina ativa; null = não informado (rotação "não verificada").
/// </summary>
public sealed record PlanInput(IReadOnlyList<Contour> Contours, double Thickness, MaterialEntry? Material, IReadOnlyList<BankTool> Tools, double MaxHoleDrillDiameter = 20, double? MaxSpindleRpm = null)
{
    /// <summary>
    /// Profundidade real por contorno (índice em <see cref="Contours"/> → mm abaixo do topo), vinda de um STEP (<see cref="StepPlanSource"/>).
    /// Null (desenho DXF) = o plano supõe: furo até a espessura, bolsão até a metade.
    /// </summary>
    public IReadOnlyDictionary<int, double>? Depths { get; init; }

    /// <summary>
    /// ASSIST-FURO-01: espessura da peça no modelo STEP; o furo que chega nela é passante, mesmo com bruto mais alto. Null (DXF) = a
    /// espessura do bruto.
    /// </summary>
    public double? PartThickness { get; init; }

    /// <summary>
    /// ASSIST-STEP-01: bolsões lidos do STEP (<see cref="StepPlanDrawing.Pockets"/>). Com isto, ilha é só o que o modelo diz e furo dentro
    /// de bolsão continua furo. Null (DXF) = contorno dentro de outro é ilha, como sempre.
    /// </summary>
    public IReadOnlyDictionary<int, GeoSource>? Pockets { get; init; }

    /// <summary>
    /// Operações que o Trabalho fresa já tem: dizem quais T do magazine estão ocupados (<see cref="PlanMagazine"/>). Não entram no registro
    /// do plano: mudar o trabalho não descarta a sugestão, e o T é conferido de novo na hora de aplicar.
    /// </summary>
    public IReadOnlyList<CamOperationSpec> JobOperations { get; init; } = [];
}

/// <summary>Sugestão de plano: operações para o Trabalho e avisos. É só uma sugestão: o usinador revisa, simula e roda no ar.</summary>
public sealed record PlanResult(IReadOnlyList<CamOperationSpec> Operations, IReadOnlyList<string> Notes)
{
    public bool Ok => Operations.Count > 0;

    /// <summary>O que ficou fora do plano por falta de ferramenta no armário, e o que cadastrar ou completar.</summary>
    public IReadOnlyList<string> LeftOut { get; init; } = [];

    /// <summary>Dados em que o plano se baseou. Serve para recusar a aplicação se algo mudou depois (<see cref="PlanValidity"/>).</summary>
    public PlanStamp? Stamp { get; init; }

    /// <summary>Impressão digital das operações no momento da sugestão (<see cref="PlanStamp.OfOperations"/>).</summary>
    public string? OperationsStamp { get; init; }
}

/// <summary>
/// Plano automático 2D a partir do desenho: contorno maior = peça; círculos pequenos dentro = furos; outros contornos
/// dentro = bolsões; contornos dentro de um bolsão viram ilhas. Só sugere o que o CAM sabe gerar (cada operação é testada).
/// Profundidades são suposições (o 2D não diz): furos e bolsões até a espessura/metade, contorno até a espessura. Ferramenta só entra se o
/// comprimento de corte alcança o fundo (ASSIST-STEP-01).
/// </summary>
public static class AssistPlanner
{
    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    private static string N(double v) => v.ToString("0.##", Br);

    private static bool IsCircle(Contour c) => c.Segments.Count == 1 && c.Segments[0].IsArc && c.Segments[0].Start.DistanceTo(c.Segments[0].End) < 1e-6;

    /// <summary>Motivo do bloqueio quando não há material escolhido.</summary>
    public const string MissingMaterial = "Escolha o material antes de sugerir: sem material o Assist não calcula rotação nem avanço. Nenhuma operação foi sugerida.";

    /// <summary>Motivo do bloqueio quando o armário ativo não tem ferramenta em uso.</summary>
    public const string EmptyCabinet = "O armário ativo da fresa está vazio. Cadastre ou importe as ferramentas no banco de ferramentas, escolha o armário ativo e sugira de novo. O Assist só usa ferramentas do armário.";

    /// <summary>
    /// Rotação e avanço da operação vieram do cadastro da ferramenta (não do material): furo com broca que tem rotação e avanço no armário.
    /// </summary>
    public static bool CutFromCabinet(CamOperationSpec op, IReadOnlyList<BankTool> tools) =>
        op.Kind == JobOpKind.Drilling && tools.FirstOrDefault(t => t.Number == op.Tool.F) is { Rpm: > 0 } t && (t.FeedXY ?? t.FeedZ) is > 0;

    /// <summary>O que falta no cadastro para o plano usar a ferramenta: o que o CAM exige para gerar e, na fresa, o número de dentes.</summary>
    private static List<string> MissingData(BankTool t)
    {
        List<string> missing = [.. ToolBankPick.MissingForCode(t)];
        if (t.Type == BankToolType.EndMill && t.Flutes is not > 0)
        {
            missing.Add("número de dentes");
        }

        return missing;
    }

    /// <summary>
    /// ASSIST-FURO-01: furo passante é o que vai até o fundo da peça, nem antes (cego) nem depois (quem digitou já passou do fundo por conta
    /// própria, e a ponta não soma de novo).
    /// </summary>
    internal static bool IsThrough(double depth, PlanInput input) => Math.Abs(depth - (input.PartThickness ?? input.Thickness)) <= 0.01;

    private static double HoleSize(Contour circle) => Math.Round(circle.Segments[0].Radius * 2, 2);

    private static bool HoleInPocket(Contour hole, Contour pocket, IEnumerable<Contour> islands) =>
        CamOperations.FindIslands(pocket, [hole]).Count > 0 && !islands.Any(i => CamOperations.FindIslands(i, [hole]).Count > 0);

    /// <summary>
    /// Quanto do furo já está aberto pelas operações antes da posição <paramref name="before"/>: a profundidade (mm abaixo do topo) do bolsão
    /// mais fundo que contém o furo; 0 = a broca começa no topo da peça. Só no STEP: no desenho não há furo dentro de bolsão.
    /// </summary>
    internal static double StartDepth(IReadOnlyList<CamOperationSpec> ops, int before, PlanInput input, Contour hole) => input.Pockets is null ? 0
        : ops.Take(before).Where(o => o.Kind == JobOpKind.Pocket && o.ContourIndex >= 0 && o.ContourIndex < input.Contours.Count
                && HoleInPocket(hole, input.Contours[o.ContourIndex], (o.Geometry?.Owned ?? []).Skip(1).Where(i => i < input.Contours.Count).Select(i => input.Contours[i])))
            .Select(o => o.Levels.TopZ - o.Levels.BottomZ).DefaultIfEmpty(0).Max();

    private static string NameOf(BankTool t) => $"F{t.Number}" + (string.IsNullOrWhiteSpace(t.Name) ? "" : " " + t.Name);

    public static PlanResult Plan(PlanInput input) => Seal(PlanCore(input), input);

    private static PlanResult Seal(PlanResult plan, PlanInput input)
    {
        // Cópia própria das operações: quem recebeu o plano não consegue alterar a lista por baixo do registro
        IReadOnlyList<CamOperationSpec> ops = Array.AsReadOnly(plan.Operations.ToArray());
        return plan with { Operations = ops, Stamp = PlanStamp.Of(input), OperationsStamp = PlanStamp.OfOperations(ops) };
    }

    private static PlanResult PlanCore(PlanInput input)
    {
        var notes = new List<string>();
        var ops = new List<CamOperationSpec>();
        List<Contour> closed = input.Contours.Where(c => c.IsClosed).ToList();
        if (closed.Count == 0)
        {
            return new PlanResult(ops, ["Não há contorno fechado no desenho."]);
        }

        if (!(input.Thickness > 0))
        {
            return new PlanResult(ops, ["Informe a espessura do bruto."]);
        }

        // Sem material não há rotação nem avanço confiáveis: o plano não sugere com valor genérico
        if (input.Material is null)
        {
            return new PlanResult(ops, [MissingMaterial]);
        }

        if (input.Material.SuggestMill(10, 2) is null)
        {
            return new PlanResult(ops, [$"O material \"{input.Material.Name}\" não tem velocidade de corte e avanço válidos. Corrija na biblioteca do Assist. Nenhuma operação foi sugerida."]);
        }

        if (!input.Tools.Any(t => t.Active))
        {
            return new PlanResult(ops, [EmptyCabinet]);
        }

        // A-03: desenho ambíguo ou com defeito é recusado com o motivo, em vez de o plano adivinhar qual contorno é a peça
        ContourFindings findings = ContourAudit.Check(input.Contours);
        if (findings.Errors.Count > 0)
        {
            return new PlanResult(ops, [.. findings.Errors, "Nenhuma operação foi sugerida."]);
        }

        notes.AddRange(findings.Warnings);
        Contour outer = closed.OrderByDescending(c => Math.Abs(c.SignedArea)).First();
        List<Contour> inside = CamOperations.FindIslands(outer, closed).ToList();
        int ignored = closed.Count - 1 - inside.Count;
        if (ignored > 0)
        {
            notes.Add($"{ignored} contorno(s) fora do contorno principal foram ignorados.");
        }

        List<Contour> all = input.Contours.ToList();

        // Ilhas de um contorno: no STEP, as que o modelo mostra; no desenho, todo contorno que cai dentro
        IReadOnlyList<Contour> IslandsOf(Contour c) => input.Pockets is not { } model ? CamOperations.FindIslands(c, inside)
            : model.TryGetValue(all.IndexOf(c), out GeoSource? geo) ? [.. geo.Owned.Skip(1).Where(i => i >= 0 && i < all.Count).Select(i => all[i])] : [];

        // Cada ilha é do bolsão dela, não operação própria
        var nested = new HashSet<Contour>();
        foreach (Contour c in inside)
        {
            nested.UnionWith(IslandsOf(c));
        }

        List<Contour> top = inside.Where(c => !nested.Contains(c)).ToList();
        var holes = top.Where(c => IsCircle(c) && c.Segments[0].Radius * 2 <= input.MaxHoleDrillDiameter + (input.Pockets is null ? 0 : 0.05) && IslandsOf(c).Count == 0).ToList();
        // ASSIST-STEP-01: furo que o modelo mostra dentro de um bolsão entra depois dele
        List<Contour> holesInPockets = input.Pockets is null ? [] : holes.Where(h => top.Any(p => !holes.Contains(p) && HoleInPocket(h, p, IslandsOf(p)))).ToList();
        var pockets = top.Except(holes).OrderBy(c => Math.Abs(c.SignedArea)).ToList();

        // ASSIST-BANCO-01: só ferramenta em uso no armário, do tipo certo e com o cadastro que o CAM pede. Nada é inventado
        var leftOut = new List<string>();
        MaterialEntry material = input.Material;
        List<BankTool> endMills = input.Tools.Where(t => t.Active && t.Type == BankToolType.EndMill).OrderBy(t => t.Number).ToList();
        List<BankTool> mills = endMills.Where(t => MissingData(t).Count == 0).ToList();
        foreach (BankTool t in endMills.Except(mills))
        {
            notes.Add($"{NameOf(t)} ficou fora da escolha: falta {string.Join(" e ", MissingData(t))}. Complete o cadastro no armário e sugira de novo.");
        }

        // ASSIST-STEP-01: a ferramenta precisa cortar até o fundo sem a haste entrar na peça
        static bool Reaches(BankTool t, double depth) => t.CuttingLength!.Value >= depth - 1e-9;

        static double TipOf(BankTool t) => new DrillSpec { TipAngle = t.TipAngle!.Value }.TipLength(t.Diameter!.Value);

        static string ShortBy(IEnumerable<BankTool> tools, double depth, string need)
        {
            BankTool longest = tools.OrderByDescending(t => t.CuttingLength).ThenBy(t => t.Number).First();
            return $"precisa cortar {N(depth)} mm de profundidade e {NameOf(longest)} corta só {N(longest.CuttingLength!.Value)} mm (faltam {N(depth - longest.CuttingLength.Value)} mm). Cadastre {need} mais comprida no armário e sugira de novo.";
        }

        var used = new Dictionary<int, CamTool>();

        // O T é só a posição no magazine: sugerido, e o usuário troca na revisão. O F diz qual é a ferramenta do armário
        CamTool Use(BankTool t, Func<CamTool> create, string note)
        {
            if (!used.TryGetValue(t.Number, out CamTool? tool))
            {
                tool = create() with { Number = PlanMagazine.Suggest(input.JobOperations, [.. used.Values.Select(u => u.Number)], t.Number), F = t.Number };
                used[t.Number] = tool;
                notes.Add(note);
            }

            return tool;
        }

        CamTool MillTool(BankTool t)
        {
            (double rpm, double feed) = material.SuggestMill(t.Diameter!.Value, t.Flutes!.Value)!.Value;
            return new CamTool(0, t.Diameter.Value, rpm, feed, Math.Round(feed * 0.4), t.Name ?? "");
        }

        // Broca: rotação e avanço do cadastro (Igor, 22/12). O que faltar é calculado com a conta da fresa ÷ 4, com aviso
        CamTool DrillTool(BankTool t)
        {
            (double calcRpm, double calcFeed) = material.SuggestMill(t.Diameter!.Value, 2)!.Value;
            double rpm = t.Rpm is > 0 and double r ? r : calcRpm;
            double feed = (t.FeedXY ?? t.FeedZ) is > 0 and double f ? f : Math.Max(30, Math.Round(calcFeed / 4 * rpm / calcRpm));
            double feedZ = t.FeedZ is > 0 and double z ? z : feed;
            return new CamTool(0, t.Diameter.Value, rpm, feed, feedZ, t.Name ?? "");
        }

        string DrillNote(BankTool t, double hole)
        {
            double diff = t.Diameter!.Value - hole;
            bool noRpm = t.Rpm is not > 0, noFeed = (t.FeedXY ?? t.FeedZ) is not > 0;
            string text = $"Broca para furo Ø{N(hole)}: {NameOf(t)} Ø{N(t.Diameter.Value)} ({(Math.Abs(diff) < 0.005 ? "mesmo diâmetro" : $"diferença {(diff >= 0 ? "+" : "")}{N(diff)} mm")}). Critério: broca do armário com Ø a menos de 0,05 mm do furo.";
            return noRpm || noFeed
                ? text + $" F{t.Number} não tem {(noRpm && noFeed ? "rotação nem avanço" : noRpm ? "rotação" : "avanço")} no armário: calculado pelo material com a conta da fresa. Confira no catálogo da broca."
                : text;
        }

        string MillNote(BankTool t, double limit) => t.Diameter!.Value <= limit + 1e-9
            ? $"Fresa {NameOf(t)} Ø{N(t.Diameter.Value)}: a maior do armário que cabe na região (limite Ø{N(limit)}). Critério só de geometria: não avalia material, balanço nem rigidez."
            : $"Fresa {NameOf(t)} Ø{N(t.Diameter.Value)}: a menor do armário para o contorno (não há até Ø{N(limit)} que alcance o fundo). Critério só de geometria: não avalia material, balanço nem rigidez.";

        CamLevels LevelsFor(double depth, CamTool tool)
        {
            double step = material.SuggestDepth(tool.Diameter) is > 0 and double d ? d : tool.Diameter * 0.5;
            return new CamLevels(50, 2, 0, -depth, Math.Min(Math.Max(step, 0.1), depth));
        }

        double DepthOf(Contour c, double fallback) => input.Depths is { } d && d.TryGetValue(all.IndexOf(c), out double v) && v > 0 ? v : fallback;

        // No STEP o mesmo Ø pode ter fundos diferentes: a profundidade entra no nome, para cada uma ter a sua revisão
        ILookup<double, double> depthsOfHoles = holes.ToLookup(HoleSize, c => DepthOf(c, input.Thickness));
        string HoleLabel(double diameter, double depth) =>
            $"Furo Ø{N(diameter)}" + (depthsOfHoles[diameter].Distinct().Count() > 1 ? $" × {N(depth)}" : "");

        // 1. Furos (mesma broca para o mesmo Ø; furos de Ø diferentes viram uma operação cada); os de dentro de bolsão, depois dele
        bool anyThrough = false;
        void Drill(IEnumerable<Contour> some)
        {
            foreach (IGrouping<double, Contour> g in some.GroupBy(HoleSize).OrderBy(g => g.Key))
            {
                List<BankTool> near = input.Tools.Where(t => t.Active && t.Type == BankToolType.Drill && t.Diameter is { } d && Math.Abs(d - g.Key) < 0.05 - 1e-9)
                    .OrderBy(t => Math.Abs(t.Diameter!.Value - g.Key)).ThenBy(t => t.Number).ToList();
                string holeName = $"Furo Ø{N(g.Key)}" + (g.Count() > 1 ? $" ({g.Count()} furos)" : "");
                if (near.FirstOrDefault(t => MissingData(t).Count == 0) is not { } bankDrill)
                {
                    leftOut.Add(near.Count > 0
                        ? $"{holeName}: {NameOf(near[0])} não tem {string.Join(" nem ", MissingData(near[0]))}. Complete o cadastro no armário e sugira de novo."
                        : $"{holeName}, sem ferramenta. Cadastre uma broca Ø{N(g.Key)} no armário e sugira de novo.");
                    continue;
                }

                foreach (Contour c in g)
                {
                    double depthHole = DepthOf(c, input.Thickness);
                    // ASSIST-FURO-01: no passante a ponta desce além do fundo; a saída digitada entra na conta na revisão
                    bool through = IsThrough(depthHole, input);
                    double solid = depthHole - StartDepth(ops, ops.Count, input, c);
                    double Need(BankTool t) => through ? solid + TipOf(t) : solid;
                    if (near.Where(t => MissingData(t).Count == 0).ToList() is var ready && ready.FirstOrDefault(t => Reaches(t, Need(t))) is not { } reaching)
                    {
                        BankTool longest = ready.OrderByDescending(t => t.CuttingLength).ThenBy(t => t.Number).First();
                        string text = $"Furo Ø{N(g.Key)}: {ShortBy(ready, Need(longest), "uma broca")}{(through ? " A conta soma a ponta da broca, porque o furo é passante." : "")}";
                        if (!leftOut.Contains(text))
                        {
                            leftOut.Add(text);
                        }

                        continue;
                    }

                    bankDrill = reaching;
                    CamTool drill = Use(bankDrill, () => DrillTool(reaching), DrillNote(bankDrill, g.Key));
                    CamOperationSpec spec = new(JobOpKind.Drilling, drill, new CamLevels(50, 2, 0, -depthHole, 5)) { Drill = new DrillSpec(DrillCycleKind.Peck, depthHole > 3 * g.Key ? Math.Round(g.Key, 1) : 0, 0), ContourIndex = all.IndexOf(c), Label = HoleLabel(g.Key, depthHole) };
                    if (spec.Drill!.Peck == 0)
                    {
                        spec = spec with { Drill = new DrillSpec(DrillCycleKind.Drill, 0, 0) };
                    }

                    spec = spec with { Drill = spec.Drill! with { TipAngle = bankDrill.TipAngle!.Value } };
                    anyThrough |= through;
                    // quem liga "ponta passa" é a revisão (PlanReview): lá a profundidade digitada diz se o furo é passante, com a saída
                    ops.Add(spec);
                }
            }
        }

        Drill(holes.Except(holesInPockets));

        // 2. Bolsões (testa da maior ferramenta para a menor até o CAM aceitar)
        int pocketNo = 0;
        foreach (Contour c in pockets)
        {
            pocketNo++;
            double depthPocket = DepthOf(c, Math.Round(input.Thickness / 2, 2));
            IReadOnlyList<Contour> islands = IslandsOf(c);
            GeoSource? source = input.Pockets?.GetValueOrDefault(all.IndexOf(c));
            (double x0, double y0, double x1, double y1) = c.BoundsXY();
            double limit = Math.Min(Math.Min(x1 - x0, y1 - y0) / 2, 20);
            var chosen = new List<CamOperationSpec>();
            var baseSpec = new CamOperationSpec(JobOpKind.Pocket, new CamTool(0, 1, 1, 1, 1), new CamLevels(50, 2, 0, -depthPocket, depthPocket))
            {
                ContourIndex = all.IndexOf(c), Islands = islands.Count > 0, Geometry = source, Label = $"Bolsão {pocketNo}",
            };
            string? failure = null;
            List<BankTool> reaching = mills.Where(t => Reaches(t, depthPocket)).ToList();
            foreach (BankTool t in Fitting(reaching, limit))
            {
                CamTool tool = MillTool(t);
                CamLevels levels = LevelsFor(depthPocket, tool);
                var p = new PocketParams(60, 0.1, Math.Min(2, tool.Radius));
                OperationResult r = islands.Count > 0 ? CamOperations.PocketWithIslands(c, islands, tool, levels, p) : CamOperations.Pocket(c, tool, levels, p);
                if (r.Ok)
                {
                    tool = Use(t, () => tool, MillNote(t, limit));
                    chosen.Add(baseSpec with { Tool = tool, Levels = levels, PocketParams = p });
                    break;
                }

                failure = r.Error ?? failure;
            }

            // ASSIST-STEP-01: os anéis não couberam (canto pequeno ou canal): desbaste adaptativo, com o resto numa fresa menor se precisar
            if (chosen.Count == 0)
            {
                IReadOnlyList<PocketStep> steps = PlanPocket.Choose(input, baseSpec, islands, reaching, MillTool, LevelsFor);
                foreach (PocketStep s in steps)
                {
                    CamTool tool = Use(s.Tool, () => MillTool(s.Tool), $"Fresa {NameOf(s.Tool)} Ø{N(s.Tool.Diameter!.Value)}: escolhida pelo bolsão {pocketNo}. Critério só de geometria: não avalia material, balanço nem rigidez.");
                    chosen.Add(baseSpec with { Tool = tool, Levels = s.Levels, PocketParams = s.Params });
                }

                if (steps.Count > 0)
                {
                    notes.Add($"Bolsão {pocketNo} ({N(x1 - x0)} × {N(y1 - y0)}): desbaste adaptativo, "
                        + string.Join("; depois ", steps.Select(s => $"F{s.Tool.Number} {(s.Params.Rest ? "limpa só o resto" : "desbasta")} com largura de corte {N(s.Params.OptimalLoad)} mm"))
                        + $". Largura sugerida: {N(PlanPocket.LoadFactor * 100)}% do Ø, entrada em hélice. Confira no Trabalho e simule."
                        + (steps.Any(s => s.Params.Rest) ? " O resto precisa do bruto definido no Trabalho." : ""));
                }
            }

            if (chosen.Count == 0)
            {
                string size = $"Bolsão {pocketNo} ({N(x1 - x0)} × {N(y1 - y0)})";
                failure = failure?.TrimEnd('.');
                if (failure is not null && PlanPocket.CornerRadius(c, islands) is { } r && reaching.All(t => t.Diameter / 2 > r + PlanPocket.CornerSlack))
                {
                    failure = $"os cantos R{N(r)} pedem fresa até Ø{N(Math.Floor(r * 20) / 10)}";
                }

                leftOut.Add(failure is null && Fitting(mills, limit).ToList() is { Count: > 0 } tooShort
                    ? $"{size}: {ShortBy(tooShort, depthPocket, "uma fresa de topo")}"
                    : failure is null
                    ? $"{size}, sem ferramenta. Cadastre uma fresa de topo até Ø{N(limit)} no armário e sugira de novo."
                    : $"{size}: nenhuma fresa de topo do armário serve ({failure}). Cadastre uma menor e sugira de novo.");
            }
            else
            {
                ops.AddRange(chosen);
            }
        }

        Drill(holesInPockets);

        // 3. Contorno da peça por último
        (double ox0, double oy0, double ox1, double oy1) = outer.BoundsXY();
        bool outerOk = false;
        const double contourLimit = 12;
        List<BankTool> longMills = mills.Where(t => Reaches(t, input.Thickness)).ToList();
        List<BankTool> contourMills = Fitting(longMills, contourLimit).ToList();
        if (contourMills.Count == 0 && longMills.OrderBy(t => t.Diameter).ThenBy(t => t.Number).FirstOrDefault() is { } smallest)
        {
            contourMills.Add(smallest);
        }

        foreach (BankTool t in contourMills)
        {
            CamTool tool = MillTool(t);
            CamLevels levels = LevelsFor(input.Thickness, tool);
            var p = new ContourParams(ContourSide.Outside, Climb: true, ControllerComp: false, Allowance: 0, LeadRadius: Math.Min(3, Math.Max(tool.Radius + 0.5, 1)));
            if (CamOperations.Contour(outer, tool, levels, p).Ok)
            {
                tool = Use(t, () => tool, MillNote(t, contourLimit));
                ops.Add(new CamOperationSpec(JobOpKind.Contour, tool, levels) { ContourIndex = input.Contours.ToList().IndexOf(outer), ContourParams = p, Label = "Contorno da peça" });
                outerOk = true;
                break;
            }
        }

        if (!outerOk)
        {
            leftOut.Add(mills.Count == 0
                ? $"Contorno da peça, sem ferramenta. Cadastre uma fresa de topo até Ø{N(contourLimit)} no armário e sugira de novo."
                : longMills.Count == 0
                ? $"Contorno da peça: {ShortBy(mills, input.Thickness, "uma fresa de topo")}"
                : "Contorno da peça: nenhuma fresa de topo do armário serve. Cadastre uma menor e sugira de novo.");
        }

        notes.Add($"Peça de {N(ox1 - ox0)} × {N(oy1 - oy0)} mm, espessura {N(input.Thickness)} mm, topo em Z0.");
        notes.Add(input.Depths is { Count: > 0 }
            ? "Profundidades de furos e bolsões lidas do modelo STEP (o contorno vai até a espessura). Confira no Trabalho. Para passar do fundo, use calço ou mesa de sacrifício."
            : "Profundidades supostas: furos e contorno até a espessura, bolsões até a metade. Ajuste no Trabalho. Para passar do fundo, use calço ou mesa de sacrifício.");
        if (anyThrough)
        {
            notes.Add("Furo passante: a ponta da broca desce além do fundo, para o Ø cheio sair do outro lado. Digite a saída na revisão e confira a mesa e o calço por baixo.");
        }

        notes.Add("Contorno da peça por último, sem pontes: a peça solta no fim. Prenda bem e simule antes. Primeira execução no ar.");
        if (input.Material is { Draft: true } mat)
        {
            notes.Add($"Dados de corte de \"{mat.Name}\" ainda são rascunho: confira no catálogo da ferramenta.");
        }

        return new PlanResult(ops, notes) { LeftOut = leftOut };
    }

    /// <summary>Fresas a tentar, da maior para a menor, só as que cabem no limite; no mesmo Ø, a de menor F.</summary>
    private static IEnumerable<BankTool> Fitting(IEnumerable<BankTool> mills, double limit) =>
        mills.Where(t => t.Diameter <= limit + 1e-9).OrderByDescending(t => t.Diameter).ThenBy(t => t.Number);
}
