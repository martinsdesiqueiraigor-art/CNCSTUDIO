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
}

/// <summary>CAM-3D-01: geração das operações 3D do Trabalho sobre a malha da peça (<see cref="CamJob.PartMesh"/>).</summary>
public static class CamSurface3D
{
    public const string NoMesh = "Operação 3D: abra a peça 3D (STEP ou STL) do Trabalho; sem a malha da peça não há superfície para cortar.";

    /// <summary>Distância entre amostras ao longo de cada passada (mm).</summary>
    public const double SampleStep = 0.5;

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

        if (s.Kind == JobOpKind.Finish3D)
        {
            return CamSurfaceFinishAdapter.Run(mesh, s, p);
        }

        // área em XY: o bruto do trabalho, alargada para a ferramenta começar cada passada fora do material
        (double, double, double, double)? area = null;
        if (CamJobStock.Check(job).Solid is { } b && b.Kind != StockSolidKind.Step)
        {
            double grow = s.Tool.Radius + 1;
            area = (b.MinX - grow, b.MinY - grow, b.MaxX + grow, b.MaxY + grow);
        }

        return SurfaceRoughing.Run(mesh, s.Tool, s.Levels, new RoughParams(p.StepOver, p.FloorStock, p.WallStock, SampleStep), shape, p.CornerRadius, area);
    }
}

internal static class CamSurfaceFinishAdapter
{
    public static OperationResult Run(TriangleMesh mesh, CamOperationSpec s, Surface3DParams p) =>
        SurfaceFinish.Raster(mesh, s.Tool, s.Levels, new SurfaceParams(p.StepOver, p.Tolerance, CamSurface3D.SampleStep));
}
