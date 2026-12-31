using CncStudio.Core.Cam3D;
using CncStudio.Core.Simulation;

namespace CncStudio.Core.Cam;

/// <summary>
/// CAM-3D-01: parâmetros do desbaste e do acabamento 3D na árvore do Trabalho. Passo lateral e tolerância em mm; sobras em mm
/// (desbaste). A forma da ferramenta vem do banco ao escolher o T (<see cref="ToolType"/>, código do banco: "topo", "toroidal",
/// "esferica"; null = não informada) com o raio de canto da toroidal. O passe em Z do desbaste é o das Alturas.
/// </summary>
public sealed record Surface3DParams(double StepOver, double Tolerance, double WallStock, double FloorStock)
{
    public string? ToolType { get; init; }

    public double CornerRadius { get; init; }

    /// <summary>
    /// CAM-LIMITE3D-01: como a ferramenta respeita o limite (o contorno de <see cref="CamOperationSpec.ContourIndex"/>; −1 = peça
    /// inteira). Campo opcional do arquivo; ausente = <see cref="BoundaryContainment.Inside"/>.
    /// </summary>
    public BoundaryContainment Containment { get; init; } = BoundaryContainment.Inside;

    /// <summary>CAM-LIMITE3D-01: folga do limite em mm (+ afasta para fora, − para dentro). Campo opcional do arquivo; ausente = 0.</summary>
    public double BoundaryOffset { get; init; }

    /// <summary>CAM-SUPERF-01: no desbaste, uma passada que segue a superfície depois dos níveis. Campo opcional do arquivo; ausente = sem ela.</summary>
    public bool FollowSurface { get; init; }

    /// <summary>CAM-SUPERF-01: passo lateral dessa passada (mm); só vale com <see cref="FollowSurface"/>. Nasce vazio (nada suposto).</summary>
    public double FollowStepOver { get; init; }

    /// <summary>CAM-DESBASTE-VOLTAS-01: no desbaste, voltas no contorno em vez de linhas em X. Campo opcional do arquivo; ausente = linhas.</summary>
    public bool ContourLoops { get; init; }

    /// <summary>CAM-DESBASTE-ENTRADAS-01: como o desbaste desce no material; null = ainda não escolhida (a operação fica Incompleta).</summary>
    public RoughEntryKind? Entry { get; init; }

    /// <summary>CAM-DESBASTE-ENTRADAS-01: Ø do furo que a hélice abre (mm); só vale com a entrada em hélice. Nasce vazio.</summary>
    public double HelixDiameter { get; init; }

    /// <summary>Maior ângulo da entrada em rampa ou hélice (graus); só vale com elas. Nasce vazio.</summary>
    public double LoopRampAngle { get; init; }

    /// <summary>
    /// CAM-DESBASTE-ENTRADAS-01: quanto a ferramenta pode descer a prumo no material sem pedir conferência (mm); 0 = não informado, avisa
    /// sempre. Só muda o aviso, não o percurso.
    /// </summary>
    public double PlungeLimit { get; init; }

    /// <summary>CAM-NIVELZ-01: no acabamento, voltas em altura fixa em vez da varredura em X. Campo opcional do arquivo; ausente = varredura.</summary>
    public bool ZLevels { get; init; }

    /// <summary>CAM-NIVELZ-01: a maior descida entre duas voltas (mm); só vale com <see cref="ZLevels"/>. Nasce vazio (nada suposto).</summary>
    public double ZLevelStep { get; init; }

    /// <summary>CAM-NIVELZ-01: a maior distância em planta entre duas voltas (mm); só vale com <see cref="ZLevels"/>. Nasce vazio.</summary>
    public double ZLevelStepOver { get; init; }

    /// <summary>CAM-RESTO3D-01: a operação corta só a sobra de outra operação 3D; null = operação comum. Campo opcional do arquivo.</summary>
    public Rest3DParams? Rest { get; init; }

    /// <summary>CAM-RESTO3D-01: número desta operação como origem de um resto; null = nenhum resto aponta para ela. Campo opcional do arquivo.</summary>
    public int? RestKey { get; init; }
}

/// <summary>
/// CAM-RESTO3D-01: resto de uma operação 3D. <paramref name="Source"/> é o <see cref="Surface3DParams.RestKey"/> da operação de origem
/// (não a posição: ela pode mudar de lugar); <paramref name="MinRest"/>, o "ignorar resto mais fino que" (mm).
/// </summary>
public sealed record Rest3DParams(int Source, double MinRest)
{
    /// <summary>A sobra neste ponto do programa, posta pelo <see cref="CamStockTimeline"/>; não vai para o arquivo.</summary>
    internal RestArea3D? Area { get; init; }

    internal CancellationToken Cancel { get; init; }
}

/// <summary>CAM-LIMITE3D-01: contenção da ferramenta no limite ("Tool containment" do Fusion).</summary>
public enum BoundaryContainment
{
    /// <summary>A ferramenta inteira fica dentro do limite (o centro anda um raio para dentro).</summary>
    Inside,

    /// <summary>O centro da ferramenta anda até o limite.</summary>
    Center,
}

/// <summary>CAM-3D-01: geração das operações 3D do Trabalho sobre a malha da peça (<see cref="CamJob.PartMesh"/>).</summary>
public static class CamSurface3D
{
    public const string PlungeLimitName = "Limite de descida a prumo";

    public const string NoMesh = "Operação 3D: abra a peça 3D (STEP ou STL) do Trabalho; sem a malha da peça não há superfície para cortar.";

    /// <summary>CAM-RESTO3D-01: o resto 3D só gera em ordem, com o bruto por operação.</summary>
    public const string RestUnavailable = SurfaceRest.Prefix + "resto indisponível. Ele vem do bruto por operação (grade de alturas): ligue o bruto por operação e defina o bruto (bloco, cilindro ou tubo; não STEP).";

    /// <summary>STEP-PRECISAO-01: não é erro nem falta; a trajetória sai quando a leitura fina voltar.</summary>
    public const string WaitsFine = "Acabamento 3D: lendo a peça na precisão pedida.";

    /// <summary>STEP-PRECISAO-01: a peça não abriu na precisão pedida (Conferir).</summary>
    public const string FineNotRead = "A peça não pôde ser lida na precisão pedida: o acabamento usa a malha de 0,05 mm";

    /// <summary>STEP-PRECISAO-01: face escolhida que não existe na malha fina (Conferir).</summary>
    public const string FineWithoutFace = "Face escolhida não foi achada na malha mais fina da peça: o acabamento usa a malha de 0,05 mm";

    /// <summary>STEP-PRECISAO-01: tolerância menor que a que a malha acompanha (Conferir).</summary>
    public const string FineLimit = "Tolerância abaixo de 0,01 mm: a malha da peça para em 0,005 mm";

    /// <summary>STEP-PRECISAO-01: peça em STL (Conferir).</summary>
    public const string StlPrecision = "Peça em STL: a precisão do acabamento é a do arquivo, não só a tolerância digitada";

    /// <summary>Distância entre amostras ao longo de cada passada (mm).</summary>
    public const double SampleStep = 0.5;

    /// <summary>CAM-SUPERF-01: liga ou desliga a passada na superfície. Ligada sem passo digitado, a operação fica Incompleta.</summary>
    public static CamOperationSpec WithFollow(CamOperationSpec s, bool on)
    {
        CamOperationSpec next = s with { Surface3D = s.Surface3D! with { FollowSurface = on } };
        return on && !(next.Surface3D.FollowStepOver > 0) ? CamJobInfo.SetMissing(next, CamJobInfo.Surface3DFollowField, true) : next;
    }

    /// <summary>CAM-DESBASTE-VOLTAS-01: troca o percurso do desbaste; a entrada é a mesma nos dois.</summary>
    public static CamOperationSpec WithLoops(CamOperationSpec s, bool on) => s with { Surface3D = s.Surface3D! with { ContourLoops = on } };

    /// <summary>CAM-DESBASTE-ENTRADAS-01: escolhe a entrada do desbaste. Sem o ângulo ou o Ø que ela usa, a operação fica Incompleta.</summary>
    public static CamOperationSpec WithEntry(CamOperationSpec s, RoughEntryKind kind)
    {
        Surface3DParams p = s.Surface3D! with { Entry = kind };
        CamOperationSpec next = CamJobInfo.SetMissing(s with { Surface3D = p }, CamJobInfo.RoughEntryField, false);
        next = kind != RoughEntryKind.Plunge && !(p.LoopRampAngle > 0) ? CamJobInfo.SetMissing(next, CamJobInfo.RampAngleField, true) : next;
        return kind == RoughEntryKind.Helix && !(p.HelixDiameter > 0) ? CamJobInfo.SetMissing(next, CamJobInfo.HelixDiameterField, true) : next;
    }

    /// <summary>
    /// CAM-DESBASTE-ENTRADAS-01: as camadas que a descida máxima dá ("De Z2 a Z-10: 5 camadas de 2,4 mm."); null enquanto falta uma altura.
    /// </summary>
    public static string? LayersText(CamOperationSpec s)
    {
        ArgumentNullException.ThrowIfNull(s);
        string[] used = [CamNewOpValues.TopField, CamJobPart.BottomField, CamNewOpValues.StepField];
        CamLevels l = s.Levels;
        if (used.Any(f => s.MissingFields.Contains(f) || s.InvalidFields.Contains(f)) || !(l.StepDown > 0) || !(l.TopZ > l.BottomZ))
        {
            return null;
        }

        int n = (int)Math.Ceiling(((l.TopZ - l.BottomZ) / l.StepDown) - 1e-9);
        string N(double v) => v.ToString("0.##", System.Globalization.CultureInfo.GetCultureInfo("pt-BR"));
        return $"De Z{N(l.TopZ)} a Z{N(l.BottomZ)}: {n} {(n == 1 ? "camada" : "camadas")} de {N((l.TopZ - l.BottomZ) / n)} mm.";
    }

    /// <summary>CAM-NIVELZ-01: troca a estratégia do acabamento. No nível Z sem os passos digitados, a operação fica Incompleta; os da varredura ficam guardados.</summary>
    public static CamOperationSpec WithZLevels(CamOperationSpec s, bool on)
    {
        Surface3DParams p = s.Surface3D! with { ZLevels = on };
        CamOperationSpec next = s with { Surface3D = p };
        next = on && !(p.ZLevelStep > 0) ? CamJobInfo.SetMissing(next, CamJobInfo.ZLevelStepField, true) : next;
        return on && !(p.ZLevelStepOver > 0) ? CamJobInfo.SetMissing(next, CamJobInfo.ZLevelStepOverField, true) : next;
    }

    /// <summary>Forma da ferramenta pelo código do banco; null = não aceita nesta operação (ou não informada).</summary>
    public static CutterShape? ShapeOf(JobOpKind kind, string? type) => (kind, type) switch
    {
        (JobOpKind.Rough3D, "topo") => CutterShape.Flat,
        (JobOpKind.Rough3D, "toroidal") => CutterShape.BullNose,
        (JobOpKind.Rough3D or JobOpKind.Finish3D, "esferica") => CutterShape.Ball,
        _ => null,
    };

    public static OperationResult Build(CamJob job, CamOperationSpec s)
    {
        Surface3DParams p = s.Surface3D!;
        if (job.PartMesh is not { } mesh)
        {
            return new OperationResult(null, NoMesh);
        }

        if (p.ToolType is null)
        {
            return new OperationResult(null, "Operação 3D: a forma da ferramenta não veio do banco. Escolha a ferramenta no banco (tipo e raio de canto).");
        }

        if (ShapeOf(s.Kind, p.ToolType) is not { } shape)
        {
            return new OperationResult(null, s.Kind == JobOpKind.Finish3D
                ? "Acabamento 3D: use fresa esférica (o banco diz que a ferramenta é outra)."
                : "Desbaste 3D: use fresa de topo, toroidal ou esférica (o banco diz que a ferramenta é outra).");
        }

        if (shape == CutterShape.BullNose && !(p.CornerRadius > 0 && p.CornerRadius < s.Tool.Radius))
        {
            return new OperationResult(null, "Desbaste 3D: a toroidal precisa do raio de canto no banco (maior que zero e menor que o raio).");
        }

        if (p.Rest is { } rest)
        {
            return s.Face is not null ? new OperationResult(null, SurfaceRest.Prefix + CamRest3D.NeedsHeights)
                : rest.Area is null ? new OperationResult(null, RestUnavailable)
                : Surface3DMemory.Get(mesh, new Surface3DMemory.Inputs(s.Kind, s.Tool, s.Levels, p, null) { Rest = rest.Area, MinRest = rest.MinRest },
                    () => SurfaceRest.Run(mesh, rest.Area, s.Tool, s.Levels, new RestCutter(shape, s.Tool.Diameter, p.CornerRadius), p.StepOver, rest.MinRest, rest.Cancel));
        }

        IReadOnlyList<Point2>? region = null;
        if (s.ContourIndex >= 0)
        {
            (region, string? why) = Region(job, s, p);
            if (region is null)
            {
                return new OperationResult(null, why);
            }
        }

        OperationResult result;
        if (s.Kind == JobOpKind.Finish3D)
        {
            FinishModel model = ModelOf(job, s, mesh);
            if (model.Error is { } why)
            {
                return new OperationResult(null, why);
            }

            bool[]? faces = model.Faces;
            Surface3DParams cutting = p with { Tolerance = model.PathTolerance };
            var inputs = new Surface3DMemory.Inputs(s.Kind, s.Tool, s.Levels, cutting, null) { Region = region, Faces = faces };
            if (job.FinePart is { Deferred: true } && !Surface3DMemory.Has(model.Mesh, inputs))
            {
                return new OperationResult(null, WaitsFine);
            }

            result = Surface3DMemory.Get(model.Mesh, inputs, () => CamSurfaceFinishAdapter.Run(model.Mesh, s, cutting, region, faces));
            if (model.Notes.Count > 0 && result.Operation is { } fine)
            {
                result = result with { Operation = fine with { Warnings = [.. fine.Warnings, .. model.Notes] } };
            }

            if (faces is not null && result.Operation is { } cut)
            {
                int n = s.Geometry!.Refs.Count;
                result = result with { Operation = cut with { Warnings = [.. cut.Warnings, $"{FacesWarning}{n} da peça; fora {(n == 1 ? "dela" : "delas")} não corta."] } };
            }
        }
        else
        {
            // área em XY: o limite, ou o bruto do trabalho alargado para a ferramenta começar cada passada fora do material
            (double, double, double, double)? area = null;
            StockSolid? solid = CamJobStock.Check(job).Solid is { Kind: not StockSolidKind.Step } known ? known : null;
            if (region is null && solid is { } b)
            {
                double grow = s.Tool.Radius + 1;
                area = (b.MinX - grow, b.MinY - grow, b.MaxX + grow, b.MaxY + grow);
            }

            RoughLoops entry = Entry(p, solid);
            result = Surface3DMemory.Get(mesh, new Surface3DMemory.Inputs(s.Kind, s.Tool, s.Levels, p, area) { Region = region, Stock = p.ContourLoops || entry.Kind != RoughEntryKind.Plunge ? solid : null },
                () => SurfaceRoughing.Run(mesh, s.Tool, s.Levels, new RoughParams(p.StepOver, p.FloorStock, p.WallStock, SampleStep, p.FollowSurface ? p.FollowStepOver : null)
                    {
                        Loops = p.ContourLoops ? entry : null, LineEntry = entry,
                    }, shape, p.CornerRadius, area, region));
        }

        if (region is not null && result.Operation is { } op)
        {
            string how = p.Containment == BoundaryContainment.Inside ? "ferramenta inteira dentro" : "centro da ferramenta até o limite";
            result = result with
            {
                Operation = op with { Warnings = [.. op.Warnings, $"Limite: contorno {(JobGeometry.LimitName(job, s) is { } edge ? "da peça, " + edge : s.ContourIndex + 1)} ({how}, folga {p.BoundaryOffset:0.##} mm); fora dele não corta."] },
            };
        }

        return result;
    }

    /// <summary>
    /// A entrada escolhida, com o bruto do trabalho visto de cima para o desbaste saber por onde entrar sem material. A entrada vazia não
    /// chega aqui pelo Trabalho (a operação está Incompleta); sem ela a descida é a prumo.
    /// </summary>
    private static RoughLoops Entry(Surface3DParams p, StockSolid? stock)
    {
        var entry = new RoughLoops(p.LoopRampAngle) { Kind = p.Entry ?? RoughEntryKind.Plunge, HelixDiameter = p.HelixDiameter };
        if (stock is not { } b)
        {
            return entry;
        }

        double cx = (b.MinX + b.MaxX) / 2, cy = (b.MinY + b.MaxY) / 2, outer = b.Diameter / 2, inner = b.Kind == StockSolidKind.Tube ? b.InnerDiameter / 2 : 0;
        bool round = b.Kind is StockSolidKind.Cylinder or StockSolidKind.Tube && b.Axis == StockAxis.Z;
        return entry with
        {
            Stock = (b.MinX, b.MinY, b.MaxX, b.MaxY),
            HasMaterial = round ? (x, y) => Math.Sqrt(((x - cx) * (x - cx)) + ((y - cy) * (y - cy))) is var d && d <= outer && d >= inner : null,
        };
    }

    /// <summary>Começo do texto que diz em quantas faces a operação corta (só explica: é lembrete).</summary>
    public const string FacesWarning = "Faces escolhidas: ";

    /// <summary>Começo do texto com o número de voltas e de descidas do nível Z.</summary>
    public const string LapsWarning = SurfaceZLevels.Note;

    /// <summary>CAM-FACE3D-01: o acabamento 3D corta só nas faces escolhidas da peça (em vez da peça inteira ou de um limite).</summary>
    public static bool FacesOnly(CamOperationSpec s) =>
        s is { Kind: JobOpKind.Finish3D, ContourIndex: < 0, Geometry: { Refs.Count: > 0 } geo } && geo.Refs.All(r => r.Kind == GeoKind.Face);

    /// <summary>Faces reconhecidas de cada malha: a análise é a mesma da tela e só é feita uma vez por peça.</summary>
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<TriangleMesh, MeshFeatures> Analyzed = [];

    /// <summary>STEP-PRECISAO-01: a malha e a tolerância do percurso de um acabamento 3D, com os avisos dessa escolha.</summary>
    internal sealed record FinishModel(TriangleMesh Mesh, double PathTolerance)
    {
        public bool[]? Faces { get; init; }

        public string? Error { get; init; }

        public IReadOnlyList<string> Notes { get; init; } = [];
    }

    /// <summary>
    /// STEP-PRECISAO-01: em peça STEP, a malha leva metade da tolerância e o percurso a outra metade, para a soma caber no que foi digitado.
    /// Sem a leitura fina, ou com face que ela não tem, vale a malha de sempre, com aviso.
    /// </summary>
    internal static FinishModel ModelOf(CamJob job, CamOperationSpec s, TriangleMesh mesh)
    {
        double tolerance = s.Surface3D!.Tolerance;
        if (job.FinePart is not { } fine || !CamFinePart.Applies(s))
        {
            return WithFaces(new FinishModel(mesh, tolerance), s);
        }

        double deflection = CamFinePart.DeflectionFor(tolerance);
        string[] limit = tolerance / 2 < CamFinePart.FinestDeflection - 1e-9 ? [FineLimit] : [];
        var usual = new FinishModel(mesh, tolerance / 2) { Notes = limit };
        if (deflection >= CamFinePart.BaseDeflection)
        {
            return WithFaces(usual, s);
        }

        if (!fine.Knows(deflection))
        {
            return usual with { Error = WaitsFine };
        }

        if (fine.Find(deflection) is not { } read)
        {
            return WithFaces(usual with { Notes = [FineNotRead] }, s);
        }

        if (fine.Deferred && FacesOnly(s) && !Analyzed.TryGetValue(read, out _))
        {
            return usual with { Error = WaitsFine };
        }

        FinishModel chosen = WithFaces(new FinishModel(read, tolerance / 2) { Notes = limit }, s);
        return chosen.Error is null ? chosen : WithFaces(usual with { Notes = [FineWithoutFace] }, s);
    }

    private static FinishModel WithFaces(FinishModel model, CamOperationSpec s)
    {
        if (!FacesOnly(s))
        {
            return model;
        }

        (bool[]? faces, string? why) = ChosenTriangles(model.Mesh, s.Geometry!);
        return model with { Faces = faces, Error = why };
    }

    /// <summary>Um marcador por triângulo da malha: os das faces guardadas na operação; com o motivo, se alguma não é achada.</summary>
    internal static (bool[]? Faces, string? Error) ChosenTriangles(TriangleMesh mesh, GeoSource source)
    {
        MeshFeatures features = Analyzed.GetValue(mesh, m => MeshFeatures.Analyze(m));
        (IReadOnlyList<MeshFace> found, _, IReadOnlyList<GeoRef> lost) = JobGeometry.Resolve(features, source);
        if (lost.Count > 0)
        {
            return (null, "Acabamento 3D: há face escolhida que não foi achada nesta peça. Escolha as faces de novo.");
        }

        var chosen = new bool[mesh.TriangleCount];
        foreach (int t in found.SelectMany(f => f.Triangles))
        {
            chosen[t] = true;
        }

        return (chosen, null);
    }

    /// <summary>
    /// CAM-LIMITE3D-01: o caminho do centro da ferramenta permitido em XY (polígono), a partir do contorno do limite, da contenção e
    /// da folga; null com o motivo quando não dá.
    /// </summary>
    public static (IReadOnlyList<Point2>? Region, string? Error) Region(CamJob job, CamOperationSpec s, Surface3DParams p)
    {
        if (s.ContourIndex < 0 || s.ContourIndex >= job.Contours.Count)
        {
            return (null, "Operação 3D: o contorno do limite não existe no desenho.");
        }

        Contour c = job.Contours[s.ContourIndex];
        if (!c.IsClosed)
        {
            return (null, "Operação 3D: o limite precisa ser um contorno fechado.");
        }

        double d = p.BoundaryOffset - (p.Containment == BoundaryContainment.Inside ? s.Tool.Radius : 0);
        OffsetResult off = c.OffsetOutside(d);
        if (off.Contour is not { } path)
        {
            return (null, "Operação 3D: a ferramenta não cabe dentro do limite (" + off.Error + ")");
        }

        List<Point2> poly = path.Sample(0.01);
        return poly.Count < 3 || Math.Abs(path.SignedArea) < 1e-6
            ? (null, "Operação 3D: a ferramenta não cabe dentro do limite.")
            : (poly, null);
    }
}

/// <summary>
/// CAM-RESTO3D-01: "Usinar resto" de uma operação 3D: a sobra dela no fim do programa, onde o resto entra e a previsão por ferramenta.
/// Montado com <see cref="Open"/> (mexe no material do <see cref="CamStockTimeline"/>); depois disso não depende mais dele.
/// </summary>
public sealed class CamRest3D
{
    /// <summary>Maior fresa de topo procurada quando nenhuma do armário limpa a sobra (mm).</summary>
    private const double LargestSearched = 20;

    internal const string NeedsHeights = "ainda não vale com face girada, texto no cilindro ou cilindro deitado (bruto em voxel).";

    internal static string UnknownShape(int tool) => $"a forma da ferramenta T{tool} é desconhecida e a sobra simulada não seria confiável. Escolha-a no banco.";

    private readonly TriangleMesh _mesh;

    private CamRest3D(TriangleMesh mesh, RestArea3D area, int source, int last)
    {
        _mesh = mesh;
        Area = area;
        Source = source;
        Last = last;
        Now = SurfaceRest.Now(area);
    }

    internal RestArea3D Area { get; }

    /// <summary>Operação de origem (posição no trabalho).</summary>
    public int Source { get; }

    /// <summary>Última operação que corta na área da sobra: o resto entra depois dela.</summary>
    public int Last { get; }

    /// <summary>A sobra de hoje.</summary>
    public RestForecast Now { get; }

    /// <summary>A operação tem "Usinar resto": desbaste ou acabamento 3D que não é ele mesmo um resto.</summary>
    public static bool Applies(CamOperationSpec s)
    {
        ArgumentNullException.ThrowIfNull(s);
        return s is { Kind: JobOpKind.Rough3D or JobOpKind.Finish3D, Surface3D: { Rest: null } };
    }

    /// <summary>Posição da operação de origem do resto <paramref name="index"/>; −1 = não existe mais.</summary>
    public static int SourceOf(CamJob job, int index)
    {
        ArgumentNullException.ThrowIfNull(job);
        return job.Operations[index].Surface3D?.Rest is { } rest ? job.Operations.FindIndex(o => o.Surface3D is { Rest: null } s && s.RestKey == rest.Source) : -1;
    }

    /// <summary>
    /// A sobra da operação <paramref name="source"/> no fim do programa; null com o motivo em <paramref name="problem"/> quando não dá.
    /// Usa o material de <paramref name="timeline"/>, como o <see cref="CamLeftover"/>: chamar com ele reservado.
    /// </summary>
    public static CamRest3D? Open(CamJob job, CamStockTimeline timeline, CamLeftover leftover, int source, ToolBank? bank, out string? problem)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(timeline);
        ArgumentNullException.ThrowIfNull(leftover);
        problem = null;
        if (source < 0 || source >= job.Operations.Count || !Applies(job.Operations[source]))
        {
            problem = "Usinar resto vale só para a sobra de desbaste ou acabamento 3D.";
            return null;
        }

        if (timeline.Problem is { } why)
        {
            problem = why;
            return null;
        }

        if (timeline.Map is not { } map)
        {
            problem = "Usinar resto " + NeedsHeights;
            return null;
        }

        if (job.PartMesh is not { } mesh)
        {
            problem = CamStockCompare.NoPart;
            return null;
        }

        for (int i = 0; i < job.Operations.Count; i++)
        {
            CamOperationSpec s = job.Operations[i];
            if (s.Enabled && (ToolBankPick.Find(s.Tool, bank)?.Type) is null)
            {
                problem = "Usinar resto: " + UnknownShape(s.Tool.Number);
                return null;
            }
        }

        // o que a origem deixou logo depois dela: se outra ainda corta ali (o acabamento sobre o desbaste), o resto vem depois dessa outra
        RestArea3D? first = CamJobZero.Position(job) is { } origin && leftover.After(source) is { } own ? RestArea3D.From(map, own, source, job.Operations[source], origin) : null;
        if (first is null || leftover.End() is not { } end || CamJobZero.Position(job) is not { } zero)
        {
            problem = "O bruto por operação não chegou ao fim do programa: complete as operações primeiro.";
            return null;
        }

        var area = RestArea3D.From(map, end, source, job.Operations[source], zero);
        if (area.IsEmpty)
        {
            problem = $"Op. {source + 1}: sem sobra no fim do programa.";
            return null;
        }

        return new CamRest3D(mesh, area, source, LastCut(timeline, [.. area.Near.Zip(first.Near, (a, b) => a || b)], source));
    }

    private static int LastCut(CamStockTimeline timeline, bool[] near, int source)
    {
        int last = source;
        float[]? before = null;
        for (int i = source; i < timeline.States.Count; i++)
        {
            if (timeline.States[i].Status != CamStockStatus.Ready || !timeline.ShowAfter(i))
            {
                continue;
            }

            float[] now = timeline.Map!.Heights.ToArray();
            if (before is not null && Enumerable.Range(0, now.Length).Any(k => near[k] && before[k] - now[k] > 1e-3f))
            {
                last = i;
            }

            before = now;
        }

        return last;
    }

    /// <summary>
    /// Sobra da origem antes e depois da operação de resto <paramref name="index"/>; null se ela não foi simulada. Lê só o estado guardado,
    /// sem mexer no material.
    /// </summary>
    public static (RestForecast Before, RestForecast After)? Result(CamJob job, CamStockTimeline timeline, int index)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(timeline);
        if (index < 0 || index >= timeline.Items.Count || timeline.Items[index] is not { Ok: true, RestArea: { } area }
            || timeline.States[index].MapSnapshot is not { } after || CamJobZero.Position(job) is not { } zero)
        {
            return null;
        }

        (double volume, double height) = area.Left(after.Heights, zero.Z);
        return (SurfaceRest.Now(area), new RestForecast(volume, height));
    }

    /// <summary>As fresas do armário que servem (topo, toroidal e esférica ativas, com as medidas), da maior para a menor.</summary>
    public static IReadOnlyList<BankTool> Tools(ToolBank? bank) =>
        [.. (bank?.Tools ?? []).Where(t => t.Active && CutterOf(t) is not null).OrderByDescending(t => t.Diameter).ThenBy(t => t.Number)];

    private static RestCutter? CutterOf(BankTool t) => t.Type is { } type ? RestCutter.Of(BankToolTypes.Code(type), t.Diameter ?? 0, t.CornerRadius ?? 0) : null;

    /// <summary>Quanto sobraria usando só esta fresa, no melhor caso.</summary>
    public RestForecast Predict(BankTool tool, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(tool);
        return SurfaceRest.Predict(_mesh, Area, CutterOf(tool) ?? throw new ArgumentException("Ferramenta sem forma para o resto 3D.", nameof(tool)), cancellationToken);
    }

    public RestForecast Together(IEnumerable<RestForecast> forecasts) => SurfaceRest.Together(Area, forecasts);

    public bool Clears(RestForecast forecast) => SurfaceRest.Clears(Now, forecast);

    /// <summary>Até que Ø uma fresa de topo limparia a sobra (de 0,5 em 0,5 mm, até 20); null se nem a Ø1.</summary>
    public double? LargestFlat(CancellationToken cancellationToken = default) => SurfaceRest.LargestFlat(_mesh, Area, LargestSearched, cancellationToken);

    /// <summary>
    /// Cria uma operação por fresa, da maior para a menor, no grupo "Resto da op. N", depois da última que corta na área. Alturas da
    /// operação de origem; passo lateral vazio e passe em Z vazio, ou o dos valores iniciais. Devolve as posições novas.
    /// </summary>
    public static IReadOnlyList<int> Add(CamJob job, int source, int last, IEnumerable<BankTool> tools, double minRest)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(tools);
        CamOperationSpec origin = job.Operations[source];
        int key = origin.Surface3D!.RestKey ?? job.Operations.Max(o => Math.Max(o.Surface3D?.RestKey ?? 0, o.Surface3D?.Rest?.Source ?? 0)) + 1;
        origin = job.Operations[source] = origin with { Surface3D = origin.Surface3D with { RestKey = key } };

        // de novo na mesma origem: continua no grupo que já existe, se ele ainda vem no fim da área
        int? group = job.Operations[last] is { Group: { } g, Surface3D.Rest: { } r } && r.Source == key ? g : null;
        int at = last + 1;
        while (at < job.Operations.Count && job.Operations[at].Group is { } same && same == job.Operations[at - 1].Group)
        {
            at++; // não parte o grupo dos outros
        }

        if (group is null)
        {
            group = CamOperationGroups.Add(job);
            CamOperationGroups.Rename(job, group.Value, $"Resto da op. {source + 1}");
        }

        string name = origin.Label.Length > 0 ? origin.Label : CamJobInfo.KindName(origin);
        var made = new List<int>();
        foreach (BankTool tool in tools.OrderByDescending(t => t.Diameter).ThenBy(t => t.Number))
        {
            CamOperationSpec s = CamJobInfo.NewOperation(JobOpKind.Rough3D, ContourSide.Outside, -1);
            s = ToolBankPick.EmptyTool(s) with
            {
                Label = "Resto " + name,
                MissingFields = [.. s.MissingFields.Where(f => f is not (CamJobInfo.Surface3DWallField or CamJobInfo.Surface3DFloorField or CamJobInfo.RoughEntryField))],
                Group = group,
                Levels = origin.Levels with { StepDown = job.NewOpValues.StepDown ?? origin.Levels.StepDown },
                Surface3D = s.Surface3D! with { Rest = new Rest3DParams(key, minRest) },
            };
            s = CamJobInfo.SetMissing(s, CamNewOpValues.StepField, job.NewOpValues.StepDown is null);
            foreach (string field in origin.MissingFields.Where(f => f is CamNewOpValues.SafeField or CamNewOpValues.ClearanceField or CamNewOpValues.TopField || f == CamJobPart.BottomField))
            {
                s = CamJobInfo.SetMissing(s, field, true);
            }

            s = CamJobInfo.SetMissing(s, CamJobInfo.RestThinField, !(minRest > 0));
            job.Operations.Insert(at, s);
            for (int k = 0; k < job.Groups.Count; k++)
            {
                if (job.Groups[k].At > at)
                {
                    job.Groups[k] = job.Groups[k] with { At = job.Groups[k].At + 1 };
                }
            }

            job.Operations[at] = ToolBankPick.Apply(job.Operations[at], tool, ToolBankPick.SuggestT(job, at, tool.Number));
            made.Add(at++);
        }

        return made;
    }
}

internal static class CamSurfaceFinishAdapter
{
    public static OperationResult Run(TriangleMesh mesh, CamOperationSpec s, Surface3DParams p, IReadOnlyList<Point2>? region, IReadOnlyList<bool>? faces) =>
        p.ZLevels ? SurfaceFinish.ZLevels(mesh, s.Tool, s.Levels, new ZLevelParams(p.ZLevelStep, p.ZLevelStepOver, p.Tolerance), region, faces)
        : SurfaceFinish.Raster(mesh, s.Tool, s.Levels, new SurfaceParams(p.StepOver, p.Tolerance, CamSurface3D.SampleStep), region, faces);
}
