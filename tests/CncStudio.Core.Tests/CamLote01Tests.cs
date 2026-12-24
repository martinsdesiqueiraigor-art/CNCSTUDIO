using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>CAM-LOTE-01: achados do teste das etapas 1 a 6 no Windows.</summary>
public class CamLote01Tests
{
    private static readonly MeshFeatures F1 = MeshFeatures.Analyze(F1Part.Mesh);

    /// <summary>A malha da F1 tem triângulos finos tortos nos cantos em pé: não é contrassaída.</summary>
    [Theory]
    [InlineData(FaceKind.ConvexCurve, ContourSide.Outside, 8)]
    [InlineData(FaceKind.ConcaveCurve, ContourSide.Inside, 6)]
    public void Canto_em_pe_da_F1_aceita_contorno(FaceKind kind, ContourSide side, int count)
    {
        // os dois cantos do rasgo aberto (Z −8) são internos, mas o laço deles é o de fora da peça
        MeshFace[] corners = [.. F1.Faces.Where(f => f.Kind == kind && Math.Abs(f.Axis!.Value.Z) > 0.99 && Math.Abs(f.Box.Min.Z + 8) > 0.01)];
        Assert.Equal(count, corners.Length);
        Assert.All(corners, f => Assert.Null(CamJobFromGeometry.Unavailable(JobOpKind.Contour, F1, [f], [], 0, side)));
    }

    [Fact]
    public void Canto_externo_da_o_mesmo_contorno_da_parede_reta_ao_lado()
    {
        MeshFace corner = F1.Faces.First(f => f.Kind == FaceKind.ConvexCurve && f.Box.Min.Z < -39);
        MeshFace wall = F1.Faces.First(f => f.Kind == FaceKind.Plane && Math.Abs(f.Normal.X) > 0.99 && f.Box.Min.Z < -39);
        WallContour a = WallSection.Of(F1, corner).Wall!, b = WallSection.Of(F1, wall).Wall!;
        Assert.Equal((b.Side, b.TopZ, b.BottomZ, false), (a.Side, a.TopZ, a.BottomZ, a.Inclined));
        Assert.Equal(b.Contour.Perimeter, a.Contour.Perimeter, 3);
    }

    [Fact]
    public void Furo_de_lado_continua_contrassaida()
    {
        MeshFace[] side = [.. F1.Faces.Where(f => f.Kind == FaceKind.Hole && Math.Abs(f.Axis!.Value.Z) < 0.01)];
        Assert.Equal(2, side.Length);
        Assert.All(side, f => Assert.Contains("contrassaída", WallSection.Of(F1, f).Why, StringComparison.Ordinal));
    }
}
