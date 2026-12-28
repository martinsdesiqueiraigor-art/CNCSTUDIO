using CncStudio.Core.Cam3D;

namespace CncStudio.Core.Cam;

/// <summary>
/// STEP-PRECISAO-01: leituras mais finas da mesma peça STEP, só para o acabamento 3D. A malha de sempre (<see cref="CamJob.PartMesh"/>)
/// continua valendo para o resto: numa malha mais fina, faces e arestas escolhidas podem não ser achadas. Imutável; quem lê o STEP é a casca.
/// </summary>
public sealed class CamFinePart
{
    /// <summary>Desvio (mm) da malha de sempre: a partir dele não há outra leitura.</summary>
    public const double BaseDeflection = 0.05;

    /// <summary>Menor desvio pedido (mm).</summary>
    public const double FinestDeflection = 0.005;

    /// <summary>Desvio angular (rad), o mesmo da malha de sempre.</summary>
    public const double AngularDeflection = 0.2;

    /// <summary>Leituras guardadas além das que o trabalho usa.</summary>
    private const int Spare = 4;

    private readonly IReadOnlyList<(double Deflection, TriangleMesh? Mesh)> _read;

    private CamFinePart(IReadOnlyList<(double, TriangleMesh?)> read, bool deferred)
    {
        _read = read;
        Deferred = deferred;
    }

    /// <summary>Peça STEP aberta, sem nenhuma leitura fina ainda.</summary>
    public static CamFinePart Empty { get; } = new([], false);

    /// <summary>
    /// O percurso que ainda não foi calculado não é feito aqui: a operação responde <see cref="CamSurface3D.WaitsFine"/> e quem chama
    /// calcula fora da tela.
    /// </summary>
    public bool Deferred { get; }

    public CamFinePart WithDeferred(bool deferred) => new(_read, deferred);

    /// <summary>Desvio da malha para a tolerância digitada: metade dela, dentro dos limites; a outra metade é do percurso.</summary>
    public static double DeflectionFor(double tolerance) => Math.Clamp(Math.Round(tolerance / 2, 6), FinestDeflection, BaseDeflection);

    /// <summary>Este desvio já foi pedido (mesmo que o STEP não tenha sido lido nele).</summary>
    public bool Knows(double deflection) => deflection >= BaseDeflection || _read.Any(r => r.Deflection == deflection);

    /// <summary>A peça lida neste desvio, na posição do trabalho; null = não foi lida.</summary>
    public TriangleMesh? Find(double deflection) => _read.FirstOrDefault(r => r.Deflection == deflection).Mesh;

    /// <summary>
    /// Guarda uma leitura (null = o STEP não foi lido neste desvio). As mais antigas saem, menos as de <paramref name="used"/>.
    /// </summary>
    public CamFinePart With(double deflection, TriangleMesh? mesh, IReadOnlyCollection<double> used)
    {
        ArgumentNullException.ThrowIfNull(used);
        List<(double Deflection, TriangleMesh? Mesh)> read = [.. _read.Where(r => r.Deflection != deflection), (deflection, mesh)];
        while (read.Count > Spare && read.FindIndex(r => r.Deflection != deflection && !used.Contains(r.Deflection)) is >= 0 and var old)
        {
            read.RemoveAt(old);
        }

        return new CamFinePart(read, Deferred);
    }

    /// <summary>Desvios que os acabamentos 3D ligados do trabalho usam.</summary>
    public static IReadOnlyList<double> Used(CamJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        return [.. job.Operations.Where(o => o.Enabled && Applies(o)).Select(o => DeflectionFor(o.Surface3D!.Tolerance)).Where(d => d < BaseDeflection).Distinct()];
    }

    /// <summary>Acabamento 3D com tolerância digitada; o "Usinar resto" fica na malha de sempre.</summary>
    internal static bool Applies(CamOperationSpec s) => s is { Kind: JobOpKind.Finish3D, Surface3D: { Rest: null, Tolerance: > 0 } };
}
