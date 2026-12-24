using CncStudio.Core.Cam3D;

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
    public const string NoMesh = "Operação 3D: abra a peça 3D (STEP ou STL) do Trabalho; sem a malha da peça não há superfície para cortar.";

    /// <summary>Distância entre amostras ao longo de cada passada (mm).</summary>
    public const double SampleStep = 0.5;

    /// <summary>CAM-SUPERF-01: liga ou desliga a passada na superfície. Ligada sem passo digitado, a operação fica Incompleta.</summary>
    public static CamOperationSpec WithFollow(CamOperationSpec s, bool on)
    {
        CamOperationSpec next = s with { Surface3D = s.Surface3D! with { FollowSurface = on } };
        return on && !(next.Surface3D.FollowStepOver > 0) ? CamJobInfo.SetMissing(next, CamJobInfo.Surface3DFollowField, true) : next;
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
            (bool[]? faces, string? why) = FacesOnly(s) ? ChosenTriangles(mesh, s.Geometry!) : (null, null);
            if (why is not null)
            {
                return new OperationResult(null, why);
            }

            result = CamSurfaceFinishAdapter.Run(mesh, s, p, region, faces);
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
            if (region is null && CamJobStock.Check(job).Solid is { } b && b.Kind != StockSolidKind.Step)
            {
                double grow = s.Tool.Radius + 1;
                area = (b.MinX - grow, b.MinY - grow, b.MaxX + grow, b.MaxY + grow);
            }

            result = SurfaceRoughing.Run(mesh, s.Tool, s.Levels, new RoughParams(p.StepOver, p.FloorStock, p.WallStock, SampleStep, p.FollowSurface ? p.FollowStepOver : null), shape,
                p.CornerRadius, area, region);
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

    /// <summary>Começo do texto que diz em quantas faces a operação corta (só explica: é lembrete).</summary>
    public const string FacesWarning = "Faces escolhidas: ";

    /// <summary>CAM-FACE3D-01: o acabamento 3D corta só nas faces escolhidas da peça (em vez da peça inteira ou de um limite).</summary>
    public static bool FacesOnly(CamOperationSpec s) =>
        s is { Kind: JobOpKind.Finish3D, ContourIndex: < 0, Geometry: { Refs.Count: > 0 } geo } && geo.Refs.All(r => r.Kind == GeoKind.Face);

    /// <summary>Faces reconhecidas de cada malha: a análise é a mesma da tela e só é feita uma vez por peça.</summary>
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<TriangleMesh, MeshFeatures> Analyzed = [];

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

internal static class CamSurfaceFinishAdapter
{
    public static OperationResult Run(TriangleMesh mesh, CamOperationSpec s, Surface3DParams p, IReadOnlyList<Point2>? region, IReadOnlyList<bool>? faces) =>
        SurfaceFinish.Raster(mesh, s.Tool, s.Levels, new SurfaceParams(p.StepOver, p.Tolerance, CamSurface3D.SampleStep), region, faces);
}
