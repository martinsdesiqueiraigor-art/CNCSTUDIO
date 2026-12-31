using System.Globalization;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;

namespace CncStudio.Core.Assist;

/// <summary>
/// Dados do plano automático 2D. <see cref="Thickness"/>: espessura do bruto (topo da peça em Z0).
/// <see cref="Tools"/>: ferramentas do armário (ASSIST-BANCO-01), no App as de todos os bancos da fresa (<see cref="PartBank.Cabinet"/>); o plano só usa estas.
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

    /// <summary>PECA-EXATA-01B: rebaixos redondos com furo no fundo (<see cref="StepPlanDrawing.Recesses"/>): a fresa abre com o fundo plano.</summary>
    public IReadOnlySet<int>? Recesses { get; init; }

    /// <summary>PECA-EXATA-01B: abertos em parte que são degrau (<see cref="StepPlanDrawing.Steps"/>); os outros são bolsão aberto.</summary>
    public IReadOnlySet<int>? Steps { get; init; }

    /// <summary>PECA-EXATA-01B: janelas que atravessam a peça (<see cref="StepPlanDrawing.Windows"/>).</summary>
    public IReadOnlySet<int>? Windows { get; init; }

    /// <summary>PECA-EXATA-01B: as regiões da peça (<see cref="StepPlanDrawing.Regions"/>). Null (DXF) = sem nome fixo nem lista.</summary>
    public IReadOnlyList<Cam3D.PartRegion>? Regions { get; init; }

    /// <summary>De qual região é cada contorno (<see cref="StepPlanDrawing.RegionOf"/>).</summary>
    public IReadOnlyDictionary<int, int>? RegionOf { get; init; }

    /// <summary>A malha da peça na posição do plano: diz onde o bolsão aberto não tem parede. Sem ela, ele fica fora.</summary>
    public Cam3D.TriangleMesh? PartMesh { get; init; }

    /// <summary>PECA-EXATA-01B: por que o contorno da peça fica fora do plano (<see cref="StepPlanDrawing.OutlineProblem"/>); null = pode entrar.</summary>
    public string? OutlineProblem { get; init; }

    /// <summary>
    /// ASSIST-FRESA-02: caixa do bruto no Trabalho (ou a que o Assist vai criar). O degrau é cortado até o fim do bruto. Null = testa com
    /// a caixa da peça; o CAM só gera o degrau com o bruto definido.
    /// </summary>
    public JobStock? Stock { get; init; }

    /// <summary>
    /// PECA-INTEIRA-01: quanto o bruto sobe acima do topo da peça (mm). Com sobra, o plano da peça STEP começa pelo faceamento do bruto todo
    /// (<see cref="Stock"/>). Null ou zero = nada a facear.
    /// </summary>
    public double? StockAbove { get; init; }

    /// <summary>Menos que isto (mm) acima da peça é arredondamento das contas, não sobra.</summary>
    internal const double MinAbove = 0.02;

    /// <summary>Quanto (mm) o faceamento passa do bruto em cada lado: o bruto serrado não tem a medida exata, e na beirada não pode ficar um filete.</summary>
    internal const double FaceOver = 1;

    /// <summary>A sobra a facear; null = não há, o bruto não está definido ou o plano é pelo desenho.</summary>
    internal double? ToFace => Pockets is not null && Stock is not null && StockAbove is > MinAbove and double above && double.IsFinite(above) ? above : null;

    /// <summary>
    /// Operações que o Trabalho fresa já tem: dizem quais T do magazine estão ocupados (<see cref="PlanMagazine"/>). Não entram no registro
    /// do plano: mudar o trabalho não descarta a sugestão, e o T é conferido de novo na hora de aplicar.
    /// </summary>
    public IReadOnlyList<CamOperationSpec> JobOperations { get; init; } = [];

    /// <summary>
    /// ASSIST-ESTRATEGIA-01: estratégia escolhida por parte (<see cref="PlanChoice.Key"/> → <see cref="PlanOption.Id"/>). Parte sem escolha, ou
    /// com escolha que não dá para fazer, usa a recomendada que der. Null = sem escolha de estratégia: não sugere furo de centro.
    /// </summary>
    public IReadOnlyDictionary<string, string>? Choices { get; init; }

    /// <summary>ASSIST-REPETE-01: o que as operações desta fixação e das anteriores já deixaram pronto; null = nada a considerar.</summary>
    public PlanDone? Done { get; init; }

    /// <summary>De qual trabalho usinado é o <see cref="Done"/> (<see cref="PlanDone.KeyOf"/>): mudou, o plano não vale mais.</summary>
    public string DoneKey { get; init; } = "";

    internal PartDone? DoneAt(int contour) => Done?.Parts.GetValueOrDefault(contour);
}

/// <summary>Sugestão de plano: operações para o Trabalho e avisos. É só uma sugestão: o usinador revisa, simula e roda no ar.</summary>
public sealed record PlanResult(IReadOnlyList<CamOperationSpec> Operations, IReadOnlyList<string> Notes)
{
    public bool Ok => Operations.Count > 0;

    /// <summary>O que ficou fora do plano por falta de ferramenta no armário, e o que cadastrar ou completar.</summary>
    public IReadOnlyList<string> LeftOut { get; init; } = [];

    /// <summary>ASSIST-ESTRATEGIA-01: as estratégias de cada parte e a que o plano usou, na ordem do plano.</summary>
    public IReadOnlyList<PlanChoice> Strategies { get; init; } = [];

    /// <summary>Para que cada ferramenta do armário serve nesta peça (F → partes), só pela geometria. Sem F = não serve para nada.</summary>
    public IReadOnlyDictionary<int, IReadOnlyList<string>> Serves { get; init; } = new Dictionary<int, IReadOnlyList<string>>();

    /// <summary>Fresas que alcançam o fundo, mas são finas demais para a profundidade (F).</summary>
    public IReadOnlyList<int> TooThin { get; init; } = [];

    /// <summary>ASSIST-REPETE-01: as partes já usinadas que ficaram fora do plano, com quem fez cada uma.</summary>
    public IReadOnlyList<string> AlreadyDone { get; init; } = [];

    /// <summary>PECA-EXATA-01B: contornos dos degraus (o nome da operação pode ser o digitado); null = pelo nome da operação.</summary>
    internal IReadOnlySet<int>? StepContours { get; init; }

    /// <summary>PECA-EXATA-01B: as regiões da peça que nenhum cartão mostra nesta posição, com a situação de cada uma. Null = plano pelo desenho.</summary>
    public IReadOnlyList<PlanRegionRow>? OtherRegions { get; init; }

    /// <summary>
    /// PECA-INTEIRA-01: o retângulo do bruto que o faceamento cobre. Não é do desenho: entra logo depois dos contornos dele
    /// (<see cref="WithStock"/>). Null = o plano não faceia.
    /// </summary>
    public Contour? StockOutline { get; init; }

    /// <summary>Os contornos a que as operações do plano apontam: os do desenho e, no fim, o do bruto.</summary>
    public IReadOnlyList<Contour> WithStock(IReadOnlyList<Contour> drawing) => StockOutline is null ? drawing : [.. drawing, StockOutline];

    /// <summary>Dados em que o plano se baseou. Serve para recusar a aplicação se algo mudou depois (<see cref="PlanValidity"/>).</summary>
    public PlanStamp? Stamp { get; init; }

    /// <summary>Impressão digital das operações no momento da sugestão (<see cref="PlanStamp.OfOperations"/>).</summary>
    public string? OperationsStamp { get; init; }
}

/// <summary>O alto do cartão: o título inteiro e, na peça STEP, a região e as medidas dela.</summary>
internal readonly record struct CardHead(string Title, int Region = -1, string? Measures = null)
{
    public static implicit operator CardHead(string title) => new(title);

    public static CardHead Of(PlanInput input, int region, string measures) => new($"{input.Regions![region].Name}, {measures}", region, measures);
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

    /// <summary>Motivo do bloqueio quando o armário não tem ferramenta em uso.</summary>
    public const string EmptyCabinet = "Não há ferramenta em uso nos bancos da fresa: o armário está vazio. Cadastre ou importe as ferramentas no banco de ferramentas e sugira de novo. O Assist só usa ferramentas do armário.";

    /// <summary>
    /// Rotação e avanço da operação vieram do cadastro da ferramenta (não do material): furo com broca que tem rotação e avanço no armário.
    /// </summary>
    public static bool CutFromCabinet(CamOperationSpec op, IReadOnlyList<BankTool> tools) =>
        op.Kind == JobOpKind.Drilling && tools.FirstOrDefault(t => t.Number == op.Tool.F) is { Rpm: > 0 } t && (t.FeedXY ?? t.FeedZ) is > 0;

    /// <summary>O que falta no cadastro para o plano usar a ferramenta: o que o CAM exige para gerar e, na fresa, o número de dentes.</summary>
    internal static List<string> MissingData(BankTool t)
    {
        List<string> missing = [.. ToolBankPick.MissingForCode(t)];
        if (t.Type is BankToolType.EndMill or BankToolType.FaceMill && t.Flutes is not > 0)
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
    internal static double StartDepth(IReadOnlyList<CamOperationSpec> ops, int before, PlanInput input, Contour hole)
    {
        if (input.Pockets is null)
        {
            return 0;
        }

        bool Holds(int pocket, IReadOnlyList<int> owned) =>
            HoleInPocket(hole, input.Contours[pocket], owned.Skip(1).Where(i => i < input.Contours.Count).Select(i => input.Contours[i]));
        // ASSIST-REPETE-01: o bolsão que já estava pronto também abriu o furo até o fundo dele
        IEnumerable<double> ready = input.Pockets.Where(p => p.Key < input.Contours.Count && input.Contours[p.Key] != hole && input.DoneAt(p.Key) is { State: PartDoneState.Done } && Holds(p.Key, p.Value.Owned))
            .Select(p => input.Depths?.GetValueOrDefault(p.Key) ?? 0);
        return ops.Take(before).Where(o => o.Kind == JobOpKind.Pocket && o.ContourIndex >= 0 && o.ContourIndex < input.Contours.Count && Holds(o.ContourIndex, o.Geometry?.Owned ?? []))
            .Select(o => o.Levels.TopZ - o.Levels.BottomZ).Concat(ready).DefaultIfEmpty(0).Max();
    }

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
        // ASSIST-FRESA-02: degraus do STEP (bolsão aberto). O contorno deles pode repetir o da peça: não entra na leitura do desenho
        List<int> stepFloors = [.. (input.Pockets ?? new Dictionary<int, GeoSource>()).Where(p => p.Value.Border == PocketBorder.Open && p.Key < input.Contours.Count).Select(p => p.Key)];
        // PECA-EXATA-01B: abertos só em parte (o contorno também encosta no da peça)
        List<int> partly = [.. (input.Pockets ?? new Dictionary<int, GeoSource>()).Where(p => p.Value.Border == PocketBorder.Mixed && p.Key < input.Contours.Count).Select(p => p.Key)];
        List<int> openPockets = [.. partly.Where(i => input.Steps?.Contains(i) != true)];
        HashSet<int> ofSteps = [.. partly.SelectMany(i => input.Pockets![i].Owned)];
        stepFloors.AddRange(partly.Except(openPockets));
        ofSteps = [.. ofSteps, .. stepFloors.SelectMany(i => input.Pockets![i].Owned).Concat(stepFloors)];
        closed = [.. input.Contours.Where((c, i) => c.IsClosed && !ofSteps.Contains(i))];
        ContourFindings findings = ContourAudit.Check([.. input.Contours.Where((_, i) => !ofSteps.Contains(i))]);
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

        // PECA-EXATA-01B: a região do contorno dá o nome, as medidas e por onde abre
        int RegionIndex(Contour c) => input.Regions is not null && input.RegionOf is { } of && of.TryGetValue(all.IndexOf(c), out int at) ? at : -1;
        PartRegion? RegionAt(Contour c) => RegionIndex(c) is >= 0 and int at ? input.Regions![at] : null;
        var labels = new Dictionary<string, double>();

        // a revisão junta as operações de mesmo nome numa profundidade só: alturas diferentes na mesma região não podem ter o mesmo nome
        string LabelOf(string name, double depth)
        {
            for (int n = 1; ; n++)
            {
                string label = n == 1 ? name : $"{name} · parte {n}";
                if (labels.TryAdd(label, depth) || Math.Abs(labels[label] - depth) < 1e-6)
                {
                    return label;
                }
            }
        }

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
        // PECA-EXATA-01B: o rebaixo de um furo tem fundo plano; a broca deixaria um cone
        bool IsRecess(Contour c) => input.Recesses?.Contains(all.IndexOf(c)) == true;
        var holes = top.Where(c => !IsRecess(c) && IsCircle(c) && c.Segments[0].Radius * 2 <= input.MaxHoleDrillDiameter + (input.Pockets is null ? 0 : 0.05) && IslandsOf(c).Count == 0).ToList();
        // ASSIST-STEP-01: furo que o modelo mostra dentro de um bolsão entra depois dele
        List<Contour> holesInPockets = input.Pockets is null ? [] : holes.Where(h => top.Any(p => !holes.Contains(p) && HoleInPocket(h, p, IslandsOf(p)))
            || openPockets.Any(p => HoleInPocket(h, input.Contours[p], IslandsOf(input.Contours[p])))).ToList();
        var pockets = top.Except(holes).Concat(openPockets.Select(i => input.Contours[i])).OrderBy(c => Math.Abs(c.SignedArea)).ToList();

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

        // ASSIST-ESTRATEGIA-01: as opções de cada parte, a escolhida, e para que serve cada ferramenta do armário
        var strategies = new List<PlanChoice>();
        var serves = new SortedDictionary<int, List<string>>();
        var thin = new SortedSet<int>();
        void Serve(IEnumerable<BankTool> tools, string part)
        {
            foreach (BankTool t in tools)
            {
                if (!serves.TryGetValue(t.Number, out List<string>? parts))
                {
                    serves[t.Number] = parts = [];
                }

                if (!parts.Contains(part))
                {
                    parts.Add(part);
                }
            }
        }

        void ServeMills(IEnumerable<BankTool> reaching, double depth, string part)
        {
            ILookup<bool, BankTool> bySlender = reaching.ToLookup(t => IsSlender(t, depth));
            Serve(bySlender[false], part);
            thin.UnionWith(bySlender[true].Select(t => t.Number));
        }

        // a escolhida, se der para fazer; senão a recomendada; senão a primeira que der
        string? Pick(string key, IReadOnlyList<PlanOption> options) =>
            (options.FirstOrDefault(o => o.Available && input.Choices is { } c && c.TryGetValue(key, out string? id) && o.Id == id)
                ?? options.FirstOrDefault(o => o.Available && o.Recommended) ?? options.FirstOrDefault(o => o.Available && o.Id != PlanOptionIds.Skip))?.Id;

        // ASSIST-REPETE-01: na parte já usinada a recomendada é não repetir; na dúvida, a escolha existe, mas o plano continua sugerindo
        var alreadyDone = new List<string>();
        List<PlanOption> WithSkip(IReadOnlyList<PlanOption> options, IReadOnlyList<PartDone> done, bool feminine = false)
        {
            if (done.Count == 0 || done[0].State == PartDoneState.Partial)
            {
                return [.. options];
            }

            return done[0].State == PartDoneState.Done
                ? [new PlanOption(PlanOptionIds.Skip, "Não fazer de novo", $"{(feminine ? "Feita" : done.Count > 1 ? "Feitos" : "Feito")} na {input.Done!.Where(done)}".Replace("na op.", "pela op.", StringComparison.Ordinal),
                    "Sem material aqui na simulação", Recommended: true), .. options.Select(o => o with { Recommended = false, Trade = "Repete o que já foi feito" })]
                : [.. options, new PlanOption(PlanOptionIds.Skip, "Não fazer de novo", "Você conferiu e está pronto", "Fica fora do plano")];
        }

        // o cartão da parte, com quem já fez ou o que conferir
        PlanChoice Card(string key, CardHead head, IReadOnlyList<PlanOption> options, string? chosen, IReadOnlyList<PartDone> done, string? reason = null)
        {
            string title = head.Title;
            var card = new PlanChoice(key, title, options, chosen)
            {
                Region = head.Region is >= 0 and int at ? at : null, Name = head.Region >= 0 ? input.Regions![head.Region].Name : null, Measures = head.Measures,
                Opens = head.Region >= 0 ? "Abre " + PartRegions.OpensText(input.Regions!, input.Regions![head.Region]) : null,
                Why = input.Regions is null || chosen is null or PlanOptionIds.Skip ? null : reason,
                DoneBy = done.Count > 0 && done[0].State == PartDoneState.Done ? input.Done!.Where(done) : null,
                Check = done.Count > 0 && done[0].State != PartDoneState.Done ? CheckText([.. done.Select(d => d.Text).Distinct()]) : null,
            };
            if (card.Skipped)
            {
                alreadyDone.Add(card.DoneBy is { } by ? $"{title} ({by})" : $"{title} (conferido por você)");
            }

            return card;
        }

        static string CheckText(string[] texts) => texts[0] + (texts.Length == 1 ? "" : texts.Length == 2 ? " O outro furo também pede conferência." : $" Os outros {texts.Length - 1} furos também pedem conferência.");

        IReadOnlyList<PartDone> DoneOf(params Contour[] some) => [.. some.Select(c => input.DoneAt(all.IndexOf(c))).OfType<PartDone>()];

        // O T é só a posição no magazine: sugerido, e o usuário troca na revisão. O F diz qual é a ferramenta do armário
        CamTool Use(BankTool t, Func<CamTool> create, string note)
        {
            if (!used.TryGetValue(t.Number, out CamTool? tool))
            {
                tool = create() with { Number = PlanMagazine.Suggest(input.JobOperations, [.. used.Values.Select(u => u.Number)], t.Number), F = t.Number };
                used[t.Number] = tool;
                notes.Add(note);
                if (t.Type == BankToolType.EndMill && material.ToothFeed(t.Diameter!.Value) < material.FeedPerTooth - 1e-9)
                {
                    notes.Add($"Avanço de {NameOf(t)}: {material.ToothFeed(t.Diameter.Value).ToString("0.###", Br)} mm por dente, no lugar dos {material.FeedPerTooth.ToString("0.###", Br)} do material. O Assist limita a {N(MaterialEntry.MaxToothFeedByDiameter * 100)}% do Ø. Confira no catálogo da ferramenta.");
                }
            }

            return tool;
        }

        CamTool MillTool(BankTool t)
        {
            double rpm = material.SuggestMill(t.Diameter!.Value, t.Flutes!.Value)!.Value.Rpm;
            double feed = Math.Round(rpm * material.ToothFeed(t.Diameter.Value) * t.Flutes.Value);
            return new CamTool(0, t.Diameter.Value, rpm, feed, Math.Round(feed * 0.4), t.Name ?? "");
        }

        // Broca: rotação e avanço do cadastro (Igor, 22/12). O que faltar vem da broca do material (Igor, 25/12). Sem os dois a broca não entra
        // no plano e o Assist pede o dado (Igor, 27/12): a velocidade da fresa de metal duro queima a broca
        CamTool DrillTool(BankTool t)
        {
            double rpm = t.Rpm is > 0 and double r ? r : material.DrillRpm(t.Diameter)!.Value;
            double feed = (t.FeedXY ?? t.FeedZ) is > 0 and double f ? f : Math.Max(1, Math.Round(material.DrillFeed!.Value * rpm));
            double feedZ = t.FeedZ is > 0 and double z ? z : feed;
            return new CamTool(0, t.Diameter!.Value, rpm, feed, feedZ, t.Name ?? "");
        }

        // O que falta para calcular o corte da broca; vazio = nada
        List<string> MissingCut(BankTool t)
        {
            List<string> missing = [];
            if (t.Rpm is not > 0 && material.DrillSpeed is not > 0)
            {
                missing.Add("rotação");
            }

            if ((t.FeedXY ?? t.FeedZ) is not > 0 && material.DrillFeed is not > 0)
            {
                missing.Add("avanço");
            }

            return missing;
        }

        bool DrillReady(BankTool t) => MissingData(t).Count == 0 && MissingCut(t).Count == 0;

        string AskCut(BankTool t) =>
            $"{NameOf(t)} não tem {string.Join(" nem ", MissingCut(t))} no armário, e o material {material.Name} não tem os dados de broca. Digite no cadastro da broca ou no material (biblioteca do Assist) e sugira de novo.";

        // ASSIST-ESTRATEGIA-01: o armário geral junta bancos de materiais diferentes. No mesmo Ø, a broca sem corte próprio vem antes quando
        // o material tem os dados da broca; e o corte do cadastro bem acima do material sai com aviso (a regra continua: vale o cadastro)
        bool OwnCut(BankTool t) => material.DrillSpeed is > 0 && material.DrillFeed is > 0 && t.Rpm is > 0;

        void WarnFastDrill(BankTool t)
        {
            if (t.Rpm is > 0 and double rpm && material.DrillSpeed is > 0 and double limit && Math.PI * t.Diameter!.Value * rpm / 1000 is var speed && speed > limit * 1.2)
            {
                string text = $"Atenção: {NameOf(t)} tem {N(rpm)} rpm no cadastro ({N(speed)} m/min) e a broca de {material.Name} pede {N(limit)} m/min. O plano usa o cadastro: confira antes de cortar.";
                if (!notes.Contains(text))
                {
                    notes.Add(text);
                }
            }
        }

        string DrillNote(BankTool t, double hole)
        {
            double diff = t.Diameter!.Value - hole;
            bool noRpm = t.Rpm is not > 0, noFeed = (t.FeedXY ?? t.FeedZ) is not > 0;
            string text = $"Broca para furo Ø{N(hole)}: {NameOf(t)} Ø{N(t.Diameter.Value)} ({(Math.Abs(diff) < 0.005 ? "mesmo diâmetro" : $"diferença {(diff >= 0 ? "+" : "")}{N(diff)} mm")}). Critério: broca do armário com Ø a menos de 0,05 mm do furo.";
            string lacks = noRpm && noFeed ? "rotação nem avanço" : noRpm ? "rotação" : "avanço";
            if (noRpm || noFeed)
            {
                string[] from = [.. new[] { noRpm ? $"{N(material.DrillSpeed!.Value)} m/min" : null, noFeed ? $"{N(material.DrillFeed!.Value)} mm por volta" : null }.OfType<string>()];
                return text + $" F{t.Number} não tem {lacks} no armário: usa a broca do material {material.Name} ({string.Join(" e ", from)}).";
            }

            return text;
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
        void Drill(IEnumerable<Contour> some, bool inPocket)
        {
            // os já prontos e os em dúvida têm cartão próprio: no mesmo Ø, o plano fura só os que faltam
            foreach (IGrouping<(double Key, PartDoneState? Done, int Region), Contour> same in some.GroupBy(c => (HoleSize(c), input.DoneAt(all.IndexOf(c))?.State, RegionIndex(c))).OrderBy(g => g.Key.Item1).ThenBy(g => g.Key.Item3).ThenByDescending(g => g.Key.State))
            {
                IGrouping<double, Contour> g = same.GroupBy(HoleSize).Single();
                IReadOnlyList<PartDone> done = DoneOf([.. g]);
                List<BankTool> near = input.Tools.Where(t => t.Active && t.Type == BankToolType.Drill && t.Diameter is { } d && Math.Abs(d - g.Key) < 0.05 - 1e-9)
                    .OrderBy(t => Math.Abs(t.Diameter!.Value - g.Key)).ThenBy(OwnCut).ThenBy(t => t.Number).ToList();
                PartRegion? region = RegionAt(g.First());
                string holeName = region?.Name ?? $"Furo Ø{N(g.Key)}" + (g.Count() > 1 ? $" ({g.Count()} furos)" : "");
                string part = region?.Name ?? (g.Count() > 1 ? "Furos" : "Furo") + $" Ø{N(g.Key)}";
                string key = $"furos:{g.Key.ToString("0.##", CultureInfo.InvariantCulture)}" + (inPocket ? ":bolsao" : "") + (region is null ? "" : $":{same.Key.Region}")
                    + same.Key.Done switch { PartDoneState.Done => ":pronto", PartDoneState.Doubt => ":conferir", PartDoneState.Partial => ":parte", _ => "" };
                bool allThrough = g.All(c => IsThrough(DepthOf(c, input.Thickness), input));
                CardHead cardTitle = region is not null ? CardHead.Of(input, same.Key.Region, (g.Count() < region.Count ? OnlyText([.. g], region) + ", " : "") + PartRegions.MeasuresText(input.Regions!, g.Count() == 1 ? region with { Count = 1 } : region))
                    : (g.Count() > 1 ? $"{g.Count()} furos" : "Furo") + $" Ø{N(g.Key)}" + (allThrough ? g.Count() > 1 ? " passantes" : " passante" : "") + (inPocket ? " no bolsão" : "");
                if (near.FirstOrDefault(DrillReady) is not { } bankDrill)
                {
                    string lack = near.Count > 0 && MissingData(near[0]).Count == 0 ? $"Falta {string.Join(" e ", MissingCut(near[0]))} de {NameOf(near[0])}"
                        : near.Count > 0 ? $"Falta completar o cadastro de {NameOf(near[0])}" : $"Falta no armário: broca Ø{N(g.Key)}";
                    List<PlanOption> none = WithSkip(HoleOptions(g.Key, lack, null), done);
                    string? skip = Pick(key, none);
                    strategies.Add(Card(key, cardTitle, none, skip, done));
                    if (skip is not null)
                    {
                        continue;
                    }

                    leftOut.Add(near.Count > 0 && MissingData(near[0]).Count == 0 ? $"{holeName}: {AskCut(near[0])}"
                        : near.Count > 0
                        ? $"{holeName}: {NameOf(near[0])} não tem {string.Join(" nem ", MissingData(near[0]))}. Complete o cadastro no armário e sugira de novo."
                        : $"{holeName}, sem ferramenta. Cadastre uma broca Ø{N(g.Key)} no armário e sugira de novo.");
                    continue;
                }

                // ASSIST-ESTRATEGIA-01: furo de centro antes da broca. A maior broca de centro que não passa do Ø; sem ela, a menor
                double[] starts = [.. g.Select(c => StartDepth(ops, ops.Count, input, c)).Distinct()];
                List<BankTool> marking = [.. input.Tools.Where(t => t.Active && t.Type == BankToolType.CenterDrill && MissingData(t).Count == 0 && Reaches(t, CenterMark(t, g.Key)))
                    .OrderBy(t => t.Diameter > g.Key + 1e-9).ThenBy(t => t.Diameter > g.Key + 1e-9 ? t.Diameter : -t.Diameter).ThenBy(t => t.Number)];
                List<BankTool> centers = [.. marking.Where(DrillReady)];
                IReadOnlyList<PlanOption> options = WithSkip(HoleOptions(g.Key, null, centers.FirstOrDefault(),
                    centers.Count == 0 && marking.Count > 0 ? $"Falta {string.Join(" e ", MissingCut(marking[0]))} de {NameOf(marking[0])}" : null), done);
                string? chosen = Pick(key, options);
                if (chosen == PlanOptionIds.Skip)
                {
                    strategies.Add(Card(key, cardTitle, options, chosen, done));
                    continue;
                }

                BankTool? center = chosen == PlanOptionIds.CenterDrill ? centers[0] : null;
                Serve(centers, part);
                var marks = new List<CamOperationSpec>();
                var drilled = new List<CamOperationSpec>();

                double pulls = 0;
                bool tipCounts = false;
                foreach (Contour c in g)
                {
                    double depthHole = DepthOf(c, input.Thickness);
                    // ASSIST-FURO-01: no passante a ponta desce além do fundo; a saída digitada entra na conta na revisão
                    bool through = IsThrough(depthHole, input);
                    double solid = depthHole - StartDepth(ops, ops.Count, input, c);
                    double Need(BankTool t) => through ? solid + TipOf(t) : solid;
                    if (near.Where(DrillReady).ToList() is var ready && ready.FirstOrDefault(t => Reaches(t, Need(t))) is not { } reaching)
                    {
                        BankTool longest = ready.OrderByDescending(t => t.CuttingLength).ThenBy(t => t.Number).First();
                        string text = $"{region?.Name ?? $"Furo Ø{N(g.Key)}"}: {ShortBy(ready, Need(longest), "uma broca")}{(through ? " A conta soma a ponta da broca, porque o furo é passante." : "")}";
                        if (!leftOut.Contains(text))
                        {
                            leftOut.Add(text);
                        }

                        continue;
                    }

                    bankDrill = reaching;
                    if (Need(reaching) > pulls)
                    {
                        (pulls, tipCounts) = (Need(reaching), through);
                    }

                    Serve(ready.Where(t => Reaches(t, Need(t))), part);
                    if (center is not null)
                    {
                        double start = StartDepth(ops, ops.Count, input, c);
                        WarnFastDrill(center);
                        CamTool mark = Use(center, () => DrillTool(center), $"Furo de centro: {NameOf(center)} marca {(g.Count() > 1 ? "os furos" : "o furo")} Ø{N(g.Key)} antes da broca. Digite a profundidade na revisão.");
                        marks.Add(new CamOperationSpec(JobOpKind.Drilling, mark, new CamLevels(50, 2, 0, -Math.Round(start + CenterMark(center, g.Key), 2), 5))
                        {
                            Drill = new DrillSpec(DrillCycleKind.Drill, 0, 0) { TipAngle = center.TipAngle!.Value }, ContourIndex = all.IndexOf(c),
                            Label = region is not null ? $"{CenterLabel}: {HoleName(region, depthHole)}" : $"{CenterLabel} {(g.Count() > 1 ? "dos furos" : "do furo")} Ø{N(g.Key)}" + (inPocket ? " no bolsão" : "") + (starts.Length > 1 ? $" (a partir de {N(start)})" : ""),
                        });
                    }

                    WarnFastDrill(bankDrill);
                    CamTool drill = Use(bankDrill, () => DrillTool(reaching), DrillNote(bankDrill, g.Key));
                    CamOperationSpec spec = new(JobOpKind.Drilling, drill, new CamLevels(50, 2, 0, -depthHole, 5)) { Drill = new DrillSpec(DrillCycleKind.Peck, depthHole > 3 * g.Key ? Math.Round(g.Key, 1) : 0, 0), ContourIndex = all.IndexOf(c), Label = region is not null ? HoleName(region, depthHole) : HoleLabel(g.Key, depthHole) };
                    if (spec.Drill!.Peck == 0)
                    {
                        spec = spec with { Drill = new DrillSpec(DrillCycleKind.Drill, 0, 0) };
                    }

                    spec = spec with { Drill = spec.Drill! with { TipAngle = bankDrill.TipAngle!.Value } };
                    anyThrough |= through;
                    // quem liga "ponta passa" é a revisão (PlanReview): lá a profundidade digitada diz se o furo é passante, com a saída
                    drilled.Add(spec);
                }

                ops.AddRange(marks);
                ops.AddRange(drilled);
                strategies.Add(Card(key, cardTitle, options, drilled.Count > 0 ? chosen : null, done, drilled.Count == 0 ? null
                    : (Math.Abs(bankDrill.Diameter!.Value - g.Key) < 0.005 ? $"a F{bankDrill.Number} tem o mesmo Ø do furo" : $"a F{bankDrill.Number}, Ø{N(bankDrill.Diameter.Value)}, é a broca do armário mais perto do Ø do furo")
                        + $" e corta {N(bankDrill.CuttingLength!.Value)} mm; {(tipCounts ? "com a ponta, o passante pede" : "o furo pede")} {N(pulls)} mm."));
            }
        }

        // PECA-INTEIRA-01: a região tem mais furos que o cartão; diz quais são pela região em que cada um cai ou, sem ela, pela posição
        string OnlyText(IReadOnlyList<Contour> some, PartRegion region)
        {
            string? Beside(Contour hole)
            {
                Point2 c = hole.Segments[0].Center;
                PartRegion? into = input.Regions!.Where(r => r != region && r.Kind is (RegionKind.Recess or RegionKind.Pocket or RegionKind.Window)
                        && c.X > r.Box.Min.X && c.X < r.Box.Max.X && c.Y > r.Box.Min.Y && c.Y < r.Box.Max.Y)
                    .OrderBy(r => r.Kind != RegionKind.Recess).ThenBy(r => (r.Box.Max.X - r.Box.Min.X) * (r.Box.Max.Y - r.Box.Min.Y)).FirstOrDefault();
                return into is null || into.Count > 1 ? null : (into.Kind == RegionKind.Window ? "da " : "do ") + into.Name;
            }

            string[] beside = [.. some.Select(Beside).OfType<string>().Distinct()];
            string places = beside.Length > 0 && some.All(c => Beside(c) is not null) ? string.Join(" e ", beside)
                : string.Join(" e ", some.Select(c => $"de X{N(c.Segments[0].Center.X)} Y{N(c.Segments[0].Center.Y)}"));
            return (some.Count > 1 ? "só os " : "só o ") + places;
        }

        // raio lido da malha: 5,01 é o R5 do desenho
        static string C(double radius) => radius.ToString("0.#", Br);

        // furos da mesma região em alturas diferentes: a profundidade entra no nome da operação
        string HoleName(PartRegion region, double depth) => LabelOf(region.Name, depth);

        IReadOnlyList<PlanOption> HoleOptions(double diameter, string? lack, BankTool? center, string? centerLack = null) =>
        [
            new(PlanOptionIds.CenterDrill, $"Centro e broca Ø{N(diameter)}", center is null ? "Marca o furo antes de furar" : $"Broca de centro Ø{N(center.Diameter!.Value)} marca o furo antes de furar", "Uma ferramenta a mais",
                lack ?? (center is null ? centerLack ?? "Falta no armário: broca de centro" : null), input.Choices is not null),
            new(PlanOptionIds.Drill, $"Só broca Ø{N(diameter)}", "Furação direta", "Mais rápido", lack, input.Choices is null),
        ];

        // o cone da broca de centro, até a boca do furo e nunca maior que ele
        static double CenterMark(BankTool t, double hole) => Math.Max(0.5, new DrillSpec { TipAngle = t.TipAngle!.Value }.TipLength(Math.Min(t.Diameter!.Value, hole)));

        // Fresa do contorno da peça: escolhida antes, para o degrau poder usar a mesma; a operação entra por último
        const double contourLimit = 12;
        List<BankTool> longMills = mills.Where(t => Reaches(t, input.Thickness)).ToList();
        (BankTool Tool, CamTool Cut, CamLevels Levels, ContourParams Params)? contour = input.OutlineProblem is null ? ContourMill() : null;

        // PECA-INTEIRA-01: com sobra em cima, o faceamento vem antes de tudo e cobre o bruto todo, não só a peça
        Contour? stockOutline = input.ToFace is { } above ? Face(above, input.Stock!) : null;
        if (stockOutline is not null && input.Done is { } leftover)
        {
            // o que já foi usinado é lido na sobra que fica depois do faceamento previsto
            input = input with { Done = leftover with { Parts = leftover.Faced } };
        }

        // 0. Degraus, do mais raso ao mais fundo: a maior fresa que o CAM aceita, entrando por fora do bruto
        JobStock box = input.Stock ?? BoxOf(outer, input.Thickness);
        int stepNo = 0;
        foreach (int i in stepFloors.OrderBy(i => DepthOf(input.Contours[i], 0)))
        {
            stepNo++;
            MillOpen(i, RegionAt(input.Contours[i])?.Name ?? (stepFloors.Count > 1 ? $"{StepLabel} {stepNo}" : StepLabel), isStep: true);
        }

        // O degrau, ou o bolsão aberto de um lado (PECA-EXATA-01B): a fresa entra por fora do bruto, onde não há parede
        void MillOpen(int i, string label, bool isStep)
        {
            double depth = DepthOf(input.Contours[i], 0);
            GeoSource source = input.Pockets![i];
            // a parede do degrau é aberta em volta: fresa de corte curto serve se o balanço passa da altura, descendo em passes
            bool ReachesStep(BankTool t) => Reaches(t, depth) || (isStep && t.StickOut >= depth);
            string what = isStep ? "degrau" : "bolsão";
            int region = RegionIndex(input.Contours[i]);
            string opLabel = region >= 0 ? LabelOf(label, depth) : label;
            string? why = null;

            // O degrau com uma fresa: bolsão aberto (ou uma volta por fora, no degrau estreito) ou adaptativo; null = o CAM não gera
            CamOperationSpec? StepWith(BankTool t, bool adaptive)
            {
                CamTool tool = MillTool(t);
                CamLevels levels = LevelsFor(depth, tool);
                levels = levels with { StepDown = adaptive ? depth : Math.Min(levels.StepDown, t.CuttingLength!.Value) };
                var spec = new CamOperationSpec(JobOpKind.Pocket, tool with { Number = 1 }, levels)
                {
                    ContourIndex = i, Islands = true, Geometry = source, Label = opLabel,
                    PocketParams = adaptive ? PlanPocket.Params(tool.Diameter, rest: false) : new PocketParams(60, 0.1, Math.Min(2, tool.Radius)),
                };
                OperationResult r = BuildOpen(input, box, spec);
                if (!r.Ok && !adaptive && AroundStep(input, box, source, tool, levels) is { } around)
                {
                    // degrau estreito: a fresa cobre a largura toda numa volta por fora da parede
                    spec = around with { Label = opLabel };
                    r = BuildOpen(input, box, spec);
                }

                why = r.Error ?? why;
                return r.Ok ? spec : null;
            }

            // só o que decidiu a fresa: o canto, o alcance e o que o CAM aceita
            string OpenReason(string chosen, BankTool mill, bool biggest)
            {
                string size = $"a Ø{N(mill.Diameter!.Value)}";
                string reach = Reaches(mill, depth) ? $"alcança os {N(depth)} mm" : $"passa da altura de {N(depth)} mm, descendo em passes";
                if (PlanOptionIds.Kind(chosen) == PlanOptionIds.Adaptive)
                {
                    return $"{size} {(mill.Number == contour?.Tool.Number ? "é a fresa do contorno e " : "")}{reach} de uma vez, como o adaptativo pede.";
                }

                if (!biggest)
                {
                    return $"{size} é a mesma fresa do contorno e {reach}.";
                }

                return !isStep && PlanPocket.CornerRadius(input.Contours[i], []) is { } r
                    ? $"os cantos R{C(r)} pedem fresa até Ø{C(r * 2)}, e a maior do armário que cabe e {reach} é {size}."
                    : $"{size} é a maior do armário que {reach} e que o CAM aceita neste {what}.";
            }

            static string StepTitle(CamOperationSpec spec, BankTool t) => (spec.Kind == JobOpKind.Contour ? "Uma volta por fora" : "Bolsão aberto") + $", fresa Ø{N(t.Diameter!.Value)}";

            List<BankTool> stepMills = [.. mills.Where(ReachesStep).OrderBy(t => IsSlender(t, depth)).ThenByDescending(t => t.Diameter).ThenBy(t => t.Number)];
            ServeMills(stepMills, depth, label);
            var byOption = new Dictionary<string, (BankTool Tool, CamOperationSpec Spec)>();
            var options = new List<PlanOption>();
            string key = isStep ? $"degrau:{i}" : $"bolsao:{i}";
            string? wanted = input.Choices?.GetValueOrDefault(key);
            CamOperationSpec? made = null;
            Contour? wall = source.Owned.Count == 2 ? input.Contours[source.Owned[1]] : null;
            (double bx0, double by0, double bx1, double by1) = input.Contours[i].BoundsXY();
            CardHead stepTitle = region >= 0 ? CardHead.Of(input, region, PartRegions.MeasuresText(input.Regions!, input.Regions![region])) : !isStep ? $"{label}, {N(bx1 - bx0)} × {N(by1 - by0)}, {N(depth)} mm de fundo, aberto" : label + (wall is not null && IsCircle(wall) ? $" Ø{N(HoleSize(wall))}" : "") + $", {N(depth)} mm de altura";
            IReadOnlyList<PartDone> done = DoneOf(input.Contours[i]);
            BankTool? best = stepMills.FirstOrDefault(t => (made = StepWith(t, adaptive: false)) is not null);
            if (best is not null)
            {
                string id = $"{PlanOptionIds.Rings}:{best.Number}";
                byOption[id] = (best, made!);
                options.Add(new PlanOption(id, StepTitle(made!, best), "Passes largos, entrando por fora do bruto", "Menos voltas; pede mais potência", Recommended: true));

                // adaptativo: a fresa do contorno, se ela alcança o fundo de uma vez; senão a maior que alcança
                BankTool? slim = stepMills.Where(t => Reaches(t, depth) && !IsSlender(t, depth) && t.Diameter <= PlanPocket.MaxDiameter + 1e-9
                        && (isStep || PlanPocket.CornerRadius(input.Contours[i], []) is not { } r || t.Diameter / 2 <= r + PlanPocket.CornerSlack))
                    .OrderByDescending(t => t.Number == contour?.Tool.Number).ThenByDescending(t => t.Diameter).FirstOrDefault();
                if (slim is not null)
                {
                    // a conta do adaptativo é demorada: só é testada quando escolhida
                    id = $"{PlanOptionIds.Adaptive}:{slim.Number}";
                    string? refused = null;
                    if (wanted == id)
                    {
                        if (StepWith(slim, adaptive: true) is { } spec)
                        {
                            byOption[id] = (slim, spec);
                        }
                        else
                        {
                            refused = $"O CAM não gera nesta peça: {why?.TrimEnd('.')}";
                            notes.Add($"{label}: o desbaste adaptativo com {NameOf(slim)} não sai nesta peça ({why?.TrimEnd('.')}). O plano usa a recomendada.");
                        }
                    }

                    options.Add(new PlanOption(id, $"Desbaste adaptativo, fresa Ø{N(slim.Diameter!.Value)}", "Largura de corte pequena e altura cheia", "Menos esforço na fixação", refused));
                }

                if (contour is { } same && same.Tool.Number != best.Number && ReachesStep(same.Tool) && StepWith(same.Tool, adaptive: false) is { } withSame)
                {
                    id = $"{PlanOptionIds.Rings}:{same.Tool.Number}";
                    byOption[id] = (same.Tool, withSame);
                    options.Add(new PlanOption(id, StepTitle(withSame, same.Tool), "Usa a mesma fresa do contorno", "Uma troca de ferramenta a menos"));
                }

                options = WithSkip(options, done);
                string chosen = Pick(key, options)!;
                if (chosen == PlanOptionIds.Skip)
                {
                    strategies.Add(Card(key, stepTitle, options, chosen, done));
                    return;
                }

                (BankTool mill, CamOperationSpec stepSpec) = byOption[chosen];
                made = stepSpec with { Tool = Use(mill, () => MillTool(mill), $"Fresa {NameOf(mill)} Ø{N(mill.Diameter!.Value)}: {(chosen == options[0].Id ? $"a maior do armário que faz o {what}" : $"escolhida por você para o {what}")}. Critério só de geometria: não avalia material, potência nem rigidez.") };
                if (IsSlender(mill, depth))
                {
                    notes.Add(SlenderNote(mill, depth));
                }

                if (!Reaches(mill, depth))
                {
                    notes.Add($"{NameOf(mill)} corta {N(mill.CuttingLength!.Value)} mm e o {(region >= 0 ? label : label.ToLower(Br))} tem {N(depth)} mm: desce em passes. Confira se o corpo da ferramenta não encosta na parede; o CAM também avisa.");
                }

                strategies.Add(Card(key, stepTitle, options, chosen, done, OpenReason(chosen, mill, mill.Number == best.Number)));
            }
            else if (WithSkip([], done) is { Count: > 0 } only && Pick(key, only) == PlanOptionIds.Skip)
            {
                strategies.Add(Card(key, stepTitle, only, PlanOptionIds.Skip, done)); // pronto: a falta de fresa não importa
                return;
            }

            if (made is not null)
            {
                ops.Add(made);
            }
            else
            {
                leftOut.Add(mills.Count == 0 ? $"{label}, sem ferramenta. Cadastre uma fresa de topo no armário e sugira de novo."
                    : why is null ? $"{label}: {ShortBy(mills, depth, "uma fresa de topo")}"
                    : $"{label}: nenhuma fresa de topo do armário serve ({why.TrimEnd('.')}).");
            }
        }

        if (stepFloors.Count + openPockets.Count > 0 && input.Stock is null)
        {
            notes.Add($"{(stepFloors.Count > 0 ? "O degrau" : "O bolsão aberto")} vai até o fim do bruto: defina o bruto no Trabalho para o CAM gerar.");
        }

        Drill(holes.Except(holesInPockets), inPocket: false);

        // ASSIST-FRESA-02 (Igor, 25/12): furo grande sai com a maior broca perto do Ø e depois a fresa interpola. A broca precisa ter pelo
        // menos metade do furo, deixar material na parede e abrir espaço para a fresa descer sem cortar com o centro. CAM-DESCIDAS-01: no furo
        // cego a ponta deixa um cone no fundo, e a fresa entra em hélice em vez de descer reto
        (BankTool Drill, BankTool Mill, CamLevels Levels, PocketParams Params)? DrillMill(Contour c, double depth, IReadOnlyList<BankTool> reaching, out BankTool? noCut)
        {
            double size = HoleSize(c);
            bool through = IsThrough(depth, input);
            double solid = depth - StartDepth(ops, ops.Count, input, c);
            List<BankTool> sized = [.. input.Tools.Where(t => t.Active && t.Type == BankToolType.Drill && t.Diameter >= size / 2 && t.Diameter <= size - (2 * HoleWallStock) + 1e-9
                && MissingData(t).Count == 0 && Reaches(t, through ? solid + TipOf(t) : solid)).OrderByDescending(t => t.Diameter).ThenBy(OwnCut).ThenBy(t => t.Number)];
            List<BankTool> drills = [.. sized.Where(DrillReady)];
            noCut = drills.Count == 0 ? sized.FirstOrDefault() : null;
            Serve(drills, $"Furo Ø{N(size)}");
            foreach (BankTool d in drills)
            {
                foreach (BankTool m in Fitting(reaching, d.Diameter!.Value))
                {
                    CamTool tool = MillTool(m);
                    CamLevels levels = LevelsFor(depth, tool);
                    PocketParams p = LeadIn(c, [], tool) with { Entry = PocketEntry.PreDrill };
                    p = through ? p : HelixInHole(p, size, tool.Diameter);
                    (double x0, double y0, double x1, double y1) = c.BoundsXY();
                    if (CamOperations.Pocket(c, tool, levels, p with { PreDrillPoint = new Point2((x0 + x1) / 2, (y0 + y1) / 2) }).Ok)
                    {
                        return (d, m, levels, p);
                    }
                }
            }

            return null;
        }

        // CAM-CRITICOS-02: no rasgo estreito e no furo pouco maior que a fresa, o raio de entrada de sempre bateria na parede oposta
        static PocketParams LeadIn(Contour c, IReadOnlyList<Contour> islands, CamTool tool)
        {
            double usual = Math.Min(2, tool.Radius);
            return new PocketParams(60, 0.1, CamOperations.PocketLeadThatFits(c, islands, tool.Radius, usual) ?? usual);
        }

        void NoteLead(string what, CamTool tool, PocketParams p)
        {
            if (p.LeadRadius < Math.Min(2, tool.Radius) - 1e-9)
            {
                notes.Add($"{what}: raio de entrada do acabamento em {N(p.LeadRadius)} mm, o maior que cabe com a fresa Ø{N(tool.Diameter)}.");
            }
        }

        string HoleOp(CamOperationSpec pocket) => RegionAt(all[pocket.ContourIndex]) is null ? $"Furo Ø{N(HoleSize(all[pocket.ContourIndex]))}" : pocket.Label;

        List<CamOperationSpec> DrillThenMill(Contour c, double depth, (BankTool Drill, BankTool Mill, CamLevels Levels, PocketParams Params) pair, CamOperationSpec pocket)
        {
            double size = HoleSize(c);
            (BankTool d, BankTool m, CamLevels levels, PocketParams p) = pair;
            WarnFastDrill(d);
            CamTool drill = Use(d, () => DrillTool(d), $"Furo Ø{N(size)}: {NameOf(d)} Ø{N(d.Diameter!.Value)} abre o furo (a maior do armário que deixa material na parede) e a fresa termina no diâmetro.");
            CamTool tool = Use(m, () => MillTool(m), $"Fresa {NameOf(m)} Ø{N(m.Diameter!.Value)}: a maior do armário que desce dentro do furo de Ø{N(d.Diameter.Value)}. Critério só de geometria: não avalia material, balanço nem rigidez.");
            double peck = depth > 3 * d.Diameter.Value ? Math.Round(d.Diameter.Value, 1) : 0;
            anyThrough |= IsThrough(depth, input);
            NoteLead($"Furo Ø{N(size)}", tool, p);
            if (p.Entry == PocketEntry.Helix)
            {
                notes.Add($"Furo Ø{N(size)}: a ponta da broca deixa um cone no fundo, então a fresa entra em hélice.");
            }

            return
            [
                new CamOperationSpec(JobOpKind.Drilling, drill, new CamLevels(50, 2, 0, -depth, 5))
                {
                    Drill = new DrillSpec(peck > 0 ? DrillCycleKind.Peck : DrillCycleKind.Drill, peck, 0) { TipAngle = d.TipAngle!.Value, TipThrough = IsThrough(depth, input) }, ContourIndex = all.IndexOf(c), Label = $"{HoleOp(pocket)}: broca Ø{N(d.Diameter.Value)}",
                },
                pocket with { Tool = tool, Levels = levels, PocketParams = p, Label = $"{HoleOp(pocket)}: interpolar" },
            ];
        }

        // 2. Bolsões (testa da maior ferramenta para a menor até o CAM aceitar)
        int pocketNo = 0, windowNo = 0;
        if (input.Pockets is not null)
        {
            // na peça STEP o furo grande tem o nome dele (Ø): fica depois, para não gastar o número dos bolsões
            pockets = [.. pockets.OrderBy(c => IsCircle(c) && IslandsOf(c).Count == 0 && !IsRecess(c))];
        }

        var adaptiveHoles = new Dictionary<(double Size, double Depth), IReadOnlyList<PocketStep>>(); // furos iguais: a conta é a mesma
        foreach (Contour c in pockets)
        {
            bool window = input.Windows?.Contains(all.IndexOf(c)) == true;
            bool recess = IsRecess(c) || (input.Pockets is not null && IsCircle(c) && IslandsOf(c).Count > 0);
            pocketNo += recess || window ? 0 : 1;
            if (openPockets.Contains(all.IndexOf(c)))
            {
                MillOpen(all.IndexOf(c), RegionAt(c)?.Name ?? $"Bolsão {pocketNo}", isStep: false);
                continue;
            }

            windowNo += window ? 1 : 0;
            int region = RegionIndex(c);
            string name = region >= 0 ? input.Regions![region].Name : recess ? $"Rebaixo Ø{N(HoleSize(c))}" : window ? input.Windows!.Count > 1 ? $"Janela {windowNo}" : "Janela" : $"Bolsão {pocketNo}";
            double depthPocket = DepthOf(c, Math.Round(input.Thickness / 2, 2));
            IReadOnlyList<Contour> islands = IslandsOf(c);
            GeoSource? source = input.Pockets?.GetValueOrDefault(all.IndexOf(c));
            (double x0, double y0, double x1, double y1) = c.BoundsXY();
            double limit = Math.Min(Math.Min(x1 - x0, y1 - y0) / 2, 20);
            string? corners = null;
            var chosen = new List<CamOperationSpec>();
            var baseSpec = new CamOperationSpec(JobOpKind.Pocket, new CamTool(0, 1, 1, 1, 1), new CamLevels(50, 2, 0, -depthPocket, depthPocket))
            {
                ContourIndex = all.IndexOf(c), Islands = islands.Count > 0, Geometry = source, Label = region >= 0 ? LabelOf(name, depthPocket) : name,
            };
            string? failure = null;
            List<BankTool> reachingAll = mills.Where(t => Reaches(t, depthPocket)).ToList();
            List<BankTool> reaching = reachingAll.Where(t => !IsSlender(t, depthPocket)).ToList();
            (BankTool Tool, CamTool Cut, CamLevels Levels, PocketParams Params)? RingsMill(List<BankTool> some)
            {
                foreach (BankTool t in Fitting(some, limit))
                {
                    CamTool tool = MillTool(t);
                    CamLevels levels = LevelsFor(depthPocket, tool);
                    PocketParams p = LeadIn(c, islands, tool);
                    OperationResult r = islands.Count > 0 ? CamOperations.PocketWithIslands(c, islands, tool, levels, p) : CamOperations.Pocket(c, tool, levels, p);
                    if (r.Ok)
                    {
                        return (t, tool, levels, p);
                    }

                    failure = r.Error ?? failure;
                }

                return null;
            }

            void Rings((BankTool Tool, CamTool Cut, CamLevels Levels, PocketParams Params)? mill)
            {
                if (mill is { } m)
                {
                    chosen.Add(baseSpec with { Tool = Use(m.Tool, () => m.Cut, MillNote(m.Tool, limit)), Levels = m.Levels, PocketParams = m.Params });
                    NoteLead(IsCircle(c) && !recess ? $"Furo Ø{N(HoleSize(c))}" : name, m.Cut, m.Params);
                }
            }

            bool isHole = IsCircle(c) && islands.Count == 0 && !recess;
            string part = isHole && region < 0 ? $"Furo Ø{N(HoleSize(c))}" : name;
            string key = $"bolsao:{all.IndexOf(c)}";
            ServeMills(Fitting(reachingAll, isHole ? Math.Min(HoleSize(c) - 1, PlanPocket.MaxDiameter) : limit), depthPocket, part);
            var rings = RingsMill(reaching);
            var options = new List<PlanOption>();
            IReadOnlyList<PartDone> done = DoneOf(c);
            CardHead cardTitle = region >= 0 ? CardHead.Of(input, region, PartRegions.MeasuresText(input.Regions!, input.Regions![region])
                    + (islands.Count == 0 ? "" : islands.Count == 1 ? ", 1 ilha" : $", {islands.Count} ilhas"))
                : isHole ? part + (IsThrough(depthPocket, input) ? " passante" : "") : $"{part}{(recess ? "" : $", {N(x1 - x0)} × {N(y1 - y0)}")}, {N(depthPocket)} mm de fundo{(window ? ", passante" : "")}";
            string? strategy;
            if (isHole)
            {
                double size = HoleSize(c);
                string range = $"broca Ø{N(size / 2)} a Ø{N(size - (2 * HoleWallStock))}";
                var pair = DrillMill(c, depthPocket, reaching, out BankTool? noCut);
                options.Add(new PlanOption(PlanOptionIds.DrillMill, "Broca e depois fresa interpolando",
                    pair is { } found ? $"Broca Ø{N(found.Drill.Diameter!.Value)}, acabamento com fresa Ø{N(found.Mill.Diameter!.Value)}" : "Broca abre o furo e a fresa termina no diâmetro",
                    "Abre rápido; uma ferramenta a mais", pair is not null ? null : noCut is not null ? $"Falta {string.Join(" e ", MissingCut(noCut))} de {NameOf(noCut)}" : $"Falta no armário: {range}, com fresa que desça dentro dela", Recommended: true));
                IReadOnlyList<PocketStep> alone = rings is null ? adaptiveHoles.GetValueOrDefault((size, depthPocket)) ?? PlanPocket.Choose(input, baseSpec, islands, reaching, MillTool, LevelsFor) : [];
                adaptiveHoles[(size, depthPocket)] = alone;
                double? milled = rings?.Tool.Diameter ?? alone.FirstOrDefault()?.Tool.Diameter;
                options.Add(new PlanOption(PlanOptionIds.Mill, "Só fresa, entrada em hélice", milled is { } d ? $"Fresa Ø{N(d)} no material cheio" : "Fresa no material cheio", "Não precisa de broca; mais lento",
                    milled is null && pair is not null ? "Nenhuma fresa do armário faz sozinha" : null));
                options.Add(new PlanOption(PlanOptionIds.Bore, "Broca e depois mandrilhar", $"Cabeçote de mandrilhar Ø{N(size)}", "", "Ainda não existe no CAM da fresa"));
                options = WithSkip(options, done);
                strategy = Pick(key, options);
                if (strategy == PlanOptionIds.Skip)
                {
                    strategies.Add(Card(key, cardTitle, options, strategy, done));
                    continue;
                }

                if (strategy == PlanOptionIds.DrillMill)
                {
                    ops.AddRange(DrillThenMill(c, depthPocket, pair!.Value, baseSpec));
                    strategies.Add(Card(key, cardTitle, options, strategy, done,
                        $"a broca Ø{N(pair.Value.Drill.Diameter!.Value)} é a maior do armário que deixa material na parede, e a Ø{N(pair.Value.Mill.Diameter!.Value)} é a maior fresa que desce dentro do furo dela."));
                    continue;
                }

                if (pair is null)
                {
                    notes.Add(noCut is not null ? $"Furo Ø{N(size)}: {AskCut(noCut)} Sem ela, a fresa entra no material cheio." : $"Furo Ø{N(size)}: sem broca no armário para abrir antes (Ø{N(size / 2)} a Ø{N(size - (2 * HoleWallStock))}, com fresa que desça dentro dela). A fresa entra no material cheio.");
                }

                Rings(rings);
            }
            else
            {
                string adaptive = PlanOptionIds.Adaptive;
                if (rings is { } r)
                {
                    options.Add(new PlanOption(PlanOptionIds.Rings, $"Passes em anéis, fresa Ø{N(r.Tool.Diameter!.Value)}", "Do meio para a parede, com rampa na entrada", "Caminho simples e curto", Recommended: true));
                }

                options.Add(new PlanOption(adaptive, "Desbaste adaptativo", "Largura de corte pequena, entrada em hélice", "Menos esforço; mais voltas", Recommended: rings is null));
                options = WithSkip(options, done);
                strategy = Pick(key, options);
                if (strategy == PlanOptionIds.Skip)
                {
                    strategies.Add(Card(key, cardTitle, options, strategy, done));
                    continue;
                }

                if (strategy == PlanOptionIds.Rings)
                {
                    Rings(rings);
                }
            }

            // ASSIST-STEP-01: os anéis não couberam (canto pequeno ou canal): desbaste adaptativo, com o resto numa fresa menor se precisar
            if (chosen.Count == 0)
            {
                IReadOnlyList<PocketStep> steps = isHole ? adaptiveHoles[(HoleSize(c), depthPocket)] : PlanPocket.Choose(input, baseSpec, islands, reaching, MillTool, LevelsFor);
                foreach (PocketStep s in steps)
                {
                    CamTool tool = Use(s.Tool, () => MillTool(s.Tool), $"Fresa {NameOf(s.Tool)} Ø{N(s.Tool.Diameter!.Value)}: escolhida para {name}. Critério só de geometria: não avalia material, balanço nem rigidez.");
                    chosen.Add(baseSpec with { Tool = tool, Levels = s.Levels, PocketParams = s.Params });
                }

                if (steps.Count == 0 && rings is not null)
                {
                    // escolhido por você e o CAM não gera: volta para os anéis, com aviso
                    notes.Add($"{part}: o desbaste adaptativo não sai com as fresas do armário. O plano usa os anéis.");
                    int last = options.FindIndex(o => o.Id == PlanOptionIds.Adaptive);
                    options[last] = options[last] with { Missing = "O CAM não gera nesta peça com as fresas do armário" };
                    strategy = PlanOptionIds.Rings;
                    Rings(rings);
                }

                if (steps.Count > 0)
                {
                    strategy = isHole ? strategy : PlanOptionIds.Adaptive;
                    notes.Add($"{name} ({N(x1 - x0)} × {N(y1 - y0)}): desbaste adaptativo, "
                        + string.Join("; depois ", steps.Select(s => $"F{s.Tool.Number} {(s.Params.Rest ? "limpa só o resto" : "desbasta")} com largura de corte {N(s.Params.OptimalLoad)} mm"))
                        + $". Largura sugerida: {N(PlanPocket.LoadFactor * 100)}% do Ø, entrada em hélice. Confira no Trabalho e simule."
                        + (steps.Any(s => s.Params.Rest) ? " O resto precisa do bruto definido no Trabalho." : ""));
                }
            }

            // ASSIST-FRESA-02: fresa fina e comprida só quando nenhuma outra faz, e com aviso
            if (chosen.Count == 0 && reachingAll.Count > reaching.Count)
            {
                Rings(RingsMill(reachingAll.Except(reaching).ToList()));
                if (chosen.Count > 0)
                {
                    notes.Add(SlenderNote(mills.First(t => t.Number == chosen[0].Tool.F), depthPocket));
                }
            }

            if (chosen.Count == 0)
            {
                string size = $"{name} ({N(x1 - x0)} × {N(y1 - y0)})";
                failure = failure?.TrimEnd('.');
                if (failure is not null && PlanPocket.CornerRadius(c, islands) is { } r && reaching.All(t => t.Diameter / 2 > r + PlanPocket.CornerSlack))
                {
                    failure = $"os cantos R{C(r)} pedem fresa até Ø{N(Math.Floor(r * 20) / 10)}";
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
                if (window && PlanPocket.HasSharpCorner(c))
                {
                    // a fresa é redonda: no canto vivo fica o raio da menor que passou
                    corners = $"Os cantos são vivos no modelo: sobra o raio da fresa neles (R{N(chosen.Min(o => o.Tool.Radius))}).";
                    notes.Add($"{name}: {char.ToLower(corners[0], Br)}{corners[1..]}");
                }
            }

            // só a regra que decidiu: o canto, a largura para os anéis, o alcance ou a fresa que sobrou
            string PocketReason()
            {
                double width = Math.Min(x1 - x0, y1 - y0);
                double? r = IsCircle(c) ? null : PlanPocket.CornerRadius(c, islands);
                string size = $"a Ø{N(chosen[0].Tool.Diameter)}", reach = $"alcança os {N(depthPocket)} mm";
                if (chosen.Count > 1)
                {
                    return $"{size} tira a maior parte{(r is { } tight && chosen[0].Tool.Radius > tight + PlanPocket.CornerSlack ? $" e não entra nos cantos R{C(tight)}" : "")}; a Ø{N(chosen[^1].Tool.Diameter)} limpa só o resto.";
                }

                if (mills.FirstOrDefault(t => t.Number == chosen[0].Tool.F) is { } only && IsSlender(only, depthPocket))
                {
                    return $"nenhuma fresa mais grossa do armário cabe e {reach}; {size} é fina para esta profundidade.";
                }

                if (chosen[0].PocketParams!.Strategy == PocketStrategy.Adaptive)
                {
                    return (rings is null ? $"os passes em anéis não cabem aqui com as fresas do armário, então {size} desbasta no adaptativo" : $"escolha sua: {size} desbasta no adaptativo e {reach}")
                        + (r is { } corner ? $" e entra nos cantos R{C(corner)}." : ".");
                }

                return r is { } round && round * 2 <= limit + 0.1 ? $"os cantos R{C(round)} pedem fresa até Ø{C(round * 2)}, e a maior do armário que cabe e {reach} é {size}."
                    : limit < 20 ? $"com {N(width)} mm de largura, os anéis pedem fresa até Ø{N(limit)}, e a maior do armário que cabe e {reach} é {size}."
                    : $"{size} é a maior do armário até Ø{N(limit)} que cabe e {reach}.";
            }

            // sem fresa que faça, só resta dizer que já está pronto
            strategies.Add(Card(key, cardTitle, chosen.Count > 0 ? options : [.. options.Select(o => o.Id == PlanOptionIds.Skip ? o : o with { Missing = o.Missing ?? "Nenhuma fresa do armário serve" })], chosen.Count > 0 ? strategy : null, done, chosen.Count > 0 ? PocketReason() : null) is var card && corners is not null ? card with { Check = card.Check is { } more ? more + " " + corners : corners } : card);
        }

        Drill(holesInPockets, inPocket: true);

        // 3. Contorno da peça por último
        if (input.OutlineProblem is null)
        {
            ServeMills(longMills, input.Thickness, "Contorno");
        }

        (double ox0, double oy0, double ox1, double oy1) = outer.BoundsXY();
        IReadOnlyList<PartDone> doneOutline = input.OutlineProblem is null ? DoneOf(outer) : [];
        string? around = null;
        if (doneOutline.Count > 0)
        {
            List<PlanOption> options = WithSkip([new PlanOption(PlanOptionIds.Contour, contour is { } c ? $"Contorno, fresa Ø{N(c.Tool.Diameter!.Value)}" : "Contorno", "Uma volta por fora da peça",
                doneOutline[0].State == PartDoneState.Done ? "Repete o que já foi feito" : "Por último: a peça solta no fim", contour is null ? "Nenhuma fresa do armário serve" : null, Recommended: true)], doneOutline);
            around = Pick("contorno", options);
            strategies.Add(Card("contorno", "Contorno da peça", options, around, doneOutline, contour is { } mill
                ? $"a Ø{N(mill.Tool.Diameter!.Value)} é a {(mill.Tool.Diameter <= contourLimit + 1e-9 ? $"maior do armário até Ø{N(contourLimit)}" : "menor do armário")} que alcança os {N(input.Thickness)} mm." : null));
        }

        if (around == PlanOptionIds.Skip)
        {
            // já cortado: fica fora do plano, com o cartão dizendo por quê
        }
        else if (input.OutlineProblem is { } problem)
        {
            leftOut.Add($"Contorno da peça: {problem}");
        }
        else if (contour is { } last)
        {
            ops.Add(new CamOperationSpec(JobOpKind.Contour, Use(last.Tool, () => last.Cut, MillNote(last.Tool, contourLimit)), last.Levels) { ContourIndex = all.IndexOf(outer), ContourParams = last.Params, Label = "Contorno da peça" });
            if (IsSlender(last.Tool, input.Thickness))
            {
                notes.Add(SlenderNote(last.Tool, input.Thickness));
            }
        }
        else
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

        if (around != PlanOptionIds.Skip && input.OutlineProblem is null)
        {
            notes.Add("Contorno da peça por último, sem pontes: a peça solta no fim. Prenda bem e simule antes. Primeira execução no ar.");
        }

        if (input.Done?.NotChecked is { } reason)
        {
            notes.Add($"Atenção: não conferi o que já foi usinado ({reason}). O plano sugere tudo, mesmo o que uma operação anterior já fez.");
        }

        if (ops.Count == 0 && alreadyDone.Count > 0)
        {
            notes.Insert(0, "Nada a sugerir nesta posição: o que o Assist leu já foi usinado. Para repetir uma parte, escolha a estratégia no cartão dela.");
        }

        if (input.Material is { Draft: true } mat)
        {
            notes.Add($"Dados de corte de \"{mat.Name}\" ainda são rascunho: confira no catálogo da ferramenta.");
        }

        return new PlanResult(ops, notes)
        {
            StockOutline = stockOutline, LeftOut = leftOut, Strategies = strategies, StepContours = input.Regions is null ? null : stepFloors.SelectMany(i => input.Pockets![i].Owned).Concat(stepFloors).ToHashSet(), OtherRegions = input.Regions is null ? null : PlanRegions.Rows(input), AlreadyDone = alreadyDone, Serves = serves.ToDictionary(x => x.Key, x => (IReadOnlyList<string>)x.Value), TooThin = [.. thin.Where(f => !serves.ContainsKey(f))],
        };

        Contour? Face(double above, JobStock stock)
        {
            const string key = "faceamento", title = "Faceamento";
            foreach (BankTool t in input.Tools.Where(t => t.Active && t.Type == BankToolType.FaceMill && MissingData(t).Count > 0).OrderBy(t => t.Number))
            {
                notes.Add($"{NameOf(t)} ficou fora da escolha: falta {string.Join(" e ", MissingData(t))}. Complete o cadastro no armário e sugira de novo.");
            }

            // a maior; no mesmo Ø, a de facear antes da de topo
            List<BankTool> able = [.. input.Tools.Where(t => t.Active && t.Type is BankToolType.FaceMill or BankToolType.EndMill && MissingData(t).Count == 0)
                .OrderByDescending(t => t.Diameter).ThenBy(t => t.Type != BankToolType.FaceMill).ThenBy(t => t.Number)];
            BankTool? tool = able.FirstOrDefault();
            Serve(able, title);
            List<PlanOption> options =
            [
                new(PlanOptionIds.Face, tool is null ? "Facear" : $"Facear, fresa Ø{N(tool.Diameter!.Value)}", "Passes lado a lado, no bruto todo", "Deixa a face da peça em Z0",
                    tool is null ? "Falta no armário: fresa de facear ou de topo" : null, Recommended: true),
                new(PlanOptionIds.NoFace, "Não facear", "O bruto já vem na medida por cima", "As outras operações entram pela sobra"),
            ];
            IReadOnlyList<PartDone> done = input.Done?.Facing is { } made ? [made] : [];
            if (done is [{ State: not PartDoneState.Partial }])
            {
                options = WithSkip([options[0]], done);
            }

            string? chosen = Pick(key, options);
            strategies.Add(Card(key, title, options, tool is null && chosen == PlanOptionIds.NoFace && input.Choices?.GetValueOrDefault(key) != PlanOptionIds.NoFace ? null : chosen, done,
                chosen == PlanOptionIds.Face ? $"o bruto tem {N(above)} mm acima da peça, e a Ø{N(tool!.Diameter!.Value)} é a maior fresa do armário." : null));
            if (chosen == PlanOptionIds.Skip)
            {
                return null;
            }

            if (chosen != PlanOptionIds.Face)
            {
                if (tool is null)
                {
                    leftOut.Add("Faceamento, sem ferramenta. Cadastre uma fresa de facear ou de topo no armário e sugira de novo.");
                }

                notes.Add($"Atenção: o bruto tem {N(above)} mm acima da peça e o plano não faceia. As outras operações descem por essa sobra.");
                return null;
            }

            CamTool cut = Use(tool!, () => MillTool(tool!), $"Fresa do faceamento: {NameOf(tool!)} Ø{N(tool!.Diameter!.Value)}, a maior do armário. Critério só de geometria: não avalia material, balanço nem rigidez.");
            CamLevels levels = LevelsFor(above, cut);
            ops.Add(new CamOperationSpec(JobOpKind.Facing, cut, new CamLevels(50 + above, 2 + above, above, 0, Math.Min(levels.StepDown, tool!.CuttingLength!.Value))) { ContourIndex = all.Count, Label = title });
            return Contour.Rectangle(stock.X - PlanInput.FaceOver, stock.Y - PlanInput.FaceOver, stock.Width + (2 * PlanInput.FaceOver), stock.Length + (2 * PlanInput.FaceOver));
        }

        (BankTool Tool, CamTool Cut, CamLevels Levels, ContourParams Params)? ContourMill()
        {
            // até Ø12, a maior; sem ela, a menor acima disso; fresa fina e comprida por último (ASSIST-FRESA-02)
            List<BankTool> tries = Fitting(longMills.Where(t => !IsSlender(t, input.Thickness)), contourLimit).ToList();
            if (tries.Count == 0 && longMills.Where(t => !IsSlender(t, input.Thickness)).OrderBy(t => t.Diameter).ThenBy(t => t.Number).FirstOrDefault() is { } smallest)
            {
                tries.Add(smallest);
            }

            tries.AddRange(Fitting(longMills.Where(t => IsSlender(t, input.Thickness)), contourLimit));
            foreach (BankTool t in tries)
            {
                CamTool tool = MillTool(t);
                CamLevels levels = LevelsFor(input.Thickness, tool);
                var p = new ContourParams(ContourSide.Outside, Climb: true, ControllerComp: false, Allowance: 0, LeadRadius: Math.Min(3, Math.Max(tool.Radius + 0.5, 1)));
                if (CamOperations.Contour(outer, tool, levels, p).Ok)
                {
                    return (t, tool, levels, p);
                }
            }

            return null;
        }
    }

    /// <summary>
    /// CAM-DESCIDAS-01: entrada em hélice dentro do furo Ø<paramref name="hole"/> que a broca abriu, folgada da parede. Serve também com a
    /// broca mais rasa que a fresa: a hélice corta o que sobrou.
    /// </summary>
    internal static PocketParams HelixInHole(PocketParams p, double hole, double mill)
    {
        double free = ((hole - mill) / 2) - p.FinishAllowance;
        return p with { Entry = PocketEntry.Helix, HelixDiameter = Math.Round(mill + (2 * Math.Min(mill * 0.125, free * 0.9)), 2), HelixPitch = Math.Round(mill * 0.1, 2) };
    }

    /// <summary>Começo do nome das operações de furo de centro.</summary>
    public const string CenterLabel = "Centro";

    /// <summary>A operação só marca o furo: a profundidade não é a do modelo, precisa ser digitada.</summary>
    public static bool IsCenter(CamOperationSpec o) => o.Kind == JobOpKind.Drilling && CenterStarts.Any(s => o.Label.StartsWith(s, StringComparison.Ordinal));

    /// <summary>Com o Ø (desenho) ou dois-pontos (região): um nome digitado não começa assim, porque não aceita dois-pontos.</summary>
    private static readonly string[] CenterStarts = [CenterLabel + ": ", CenterLabel + " do furo Ø", CenterLabel + " dos furos Ø"];

    /// <summary>Nome das operações de degrau (com número quando há mais de um).</summary>
    public const string StepLabel = "Degrau";

    /// <summary>A operação é de degrau: pode ser contorno por fora, mas não é o contorno que solta a peça.</summary>
    internal static bool IsStep(CamOperationSpec o, PlanResult plan) => plan.StepContours?.Contains(o.ContourIndex) ?? o.Label.StartsWith(StepLabel, StringComparison.Ordinal);

    /// <summary>Acima disto (profundidade ÷ Ø) a fresa é fina e comprida demais: só entra se nenhuma outra faz, com aviso.</summary>
    public const double SlenderRatio = 5;

    /// <summary>Material (mm por lado) que a broca deixa na parede do furo para a fresa terminar.</summary>
    public const double HoleWallStock = 0.5;

    private static bool IsSlender(BankTool t, double depth) => depth > (t.Diameter!.Value * SlenderRatio) + 1e-9;

    private static string SlenderNote(BankTool t, double depth) =>
        $"Atenção: {NameOf(t)} Ø{N(t.Diameter!.Value)} vai trabalhar com {N(depth)} mm de profundidade ({N(depth / t.Diameter.Value)} vezes o Ø) e pode quebrar. Nenhuma fresa maior do armário faz. Cadastre uma e sugira de novo.";

    private static JobStock BoxOf(Contour outer, double thickness)
    {
        (double x0, double y0, double x1, double y1) = outer.BoundsXY();
        return new JobStock(x0, y0, x1 - x0, y1 - y0, thickness);
    }

    /// <summary>
    /// Degrau mais estreito que a fresa: contorno por fora da parede, se numa volta ela alcança todo o bruto em volta. Null = não alcança
    /// ou há mais de uma parede.
    /// </summary>
    private static CamOperationSpec? AroundStep(PlanInput input, JobStock stock, GeoSource source, CamTool tool, CamLevels levels)
    {
        if (source.Owned.Count != 2)
        {
            return null;
        }

        List<Point2> wall = input.Contours[source.Owned[1]].Sample();
        double Distance(Point2 p) => Enumerable.Range(0, wall.Count).Min(i =>
        {
            Point2 a = wall[i], b = wall[(i + 1) % wall.Count];
            double dx = b.X - a.X, dy = b.Y - a.Y, length = (dx * dx) + (dy * dy);
            double k = length > 0 ? Math.Clamp((((p.X - a.X) * dx) + ((p.Y - a.Y) * dy)) / length, 0, 1) : 0;
            return p.DistanceTo(new Point2(a.X + (k * dx), a.Y + (k * dy)));
        });
        Point2[] corners = [new(stock.X, stock.Y), new(stock.X + stock.Width, stock.Y), new(stock.X, stock.Y + stock.Length), new(stock.X + stock.Width, stock.Y + stock.Length)];
        return corners.Any(c => Distance(c) > tool.Diameter) ? null
            : new CamOperationSpec(JobOpKind.Contour, tool with { Number = 1 }, levels)
            {
                ContourIndex = source.Owned[1],
                ContourParams = new ContourParams(ContourSide.Outside, Climb: true, ControllerComp: false, Allowance: 0, LeadRadius: Math.Min(3, Math.Max(tool.Radius + 0.5, 1))),
            };
    }

    /// <summary>Gera o degrau como o CAM gera: o limite do bolsão aberto é o bruto.</summary>
    private static OperationResult BuildOpen(PlanInput input, JobStock stock, CamOperationSpec spec)
    {
        var job = new CamJob { ProgramNumber = 1, WorkOffset = 54, Zero = JobZero.Legacy, Stock = stock, PartMesh = input.PartMesh };
        job.Contours.AddRange(input.Contours);
        job.Operations.Add(spec);
        return CamJobBuilder.BuildOne(job, spec, null);
    }

    /// <summary>Fresas a tentar, da maior para a menor, só as que cabem no limite; no mesmo Ø, a de menor F.</summary>
    private static IEnumerable<BankTool> Fitting(IEnumerable<BankTool> mills, double limit) =>
        mills.Where(t => t.Diameter <= limit + 1e-9).OrderByDescending(t => t.Diameter).ThenBy(t => t.Number);
}
