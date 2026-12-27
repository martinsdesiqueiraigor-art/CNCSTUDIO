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

    /// <summary>Etapa 7: os mesmos triângulos faziam o canto em pé oferecer "Acabamento 3D".</summary>
    [Fact]
    public void Canto_ou_pino_em_pe_nao_oferece_acabamento_3D()
    {
        MeshFace[] upright = [.. F1.Faces.Where(f => f.Kind != FaceKind.Hole && f.Axis is { } a && Math.Abs(a.Z) > 0.99)];
        Assert.Equal(17, upright.Length);
        Assert.All(upright, f => Assert.StartsWith("Esta parede está em pé", CamJobFromGeometry.FinishError(F1, f), StringComparison.Ordinal));
        Assert.Equal(12, F1.Faces.Count(f => CamJobFromGeometry.FinishError(F1, f) is null)); // calota, dois chanfros e os 9 fundos e topos
    }

    [Fact]
    public void Furo_de_lado_continua_contrassaida()
    {
        MeshFace[] side = [.. F1.Faces.Where(f => f.Kind == FaceKind.Hole && Math.Abs(f.Axis!.Value.Z) < 0.01)];
        Assert.Equal(2, side.Length);
        Assert.All(side, f => Assert.Contains("contrassaída", WallSection.Of(F1, f).Why, StringComparison.Ordinal));
    }

    // ---------------------------------------------------------------- valores iniciais sem o Z topo

    private static readonly CamNewOpValues SemTopo = new() { Safe = 30, Clearance = 3 };

    private static CamOperationSpec Digita(CamOperationSpec applied, CamOperationSpec now, double top) =>
        CamJobInfo.SetFieldState(SemTopo.WithTop(applied, now, top), CamNewOpValues.TopField, false, false);

    [Fact]
    public void Digitar_o_topo_traz_as_alturas_dos_valores_iniciais_e_corrigir_o_topo_corrige_as_duas()
    {
        CamOperationSpec nova = SemTopo.Start(CamJobInfo.NewOperation(JobOpKind.Contour, ContourSide.Outside, 0));
        Assert.True(SemTopo.WaitsTop(nova));
        Assert.Contains(CamNewOpValues.SafeField, nova.MissingFields);

        CamOperationSpec s = Digita(nova, nova, 5);
        Assert.Equal((35, 8, 5), (s.Levels.SafeZ, s.Levels.ClearanceZ, s.Levels.TopZ));
        Assert.False(SemTopo.WaitsTop(s));
        Assert.DoesNotContain(CamNewOpValues.SafeField, s.MissingFields);
        s = Digita(nova, s, 0); // ainda sem o OK
        Assert.Equal((30, 3, 0), (s.Levels.SafeZ, s.Levels.ClearanceZ, s.Levels.TopZ));

        // depois do OK, mudar o topo não mexe mais nas alturas
        CamOperationSpec depois = Digita(s, s, 10);
        Assert.Equal((30, 3, 10), (depois.Levels.SafeZ, depois.Levels.ClearanceZ, depois.Levels.TopZ));
    }

    [Fact]
    public void Altura_digitada_na_operacao_ganha_e_sem_valor_inicial_nada_entra()
    {
        CamOperationSpec nova = SemTopo.Start(CamJobInfo.NewOperation(JobOpKind.Contour, ContourSide.Outside, 0));
        CamOperationSpec digitada = CamJobInfo.SetFieldState(nova with { Levels = nova.Levels with { SafeZ = 12 } }, CamNewOpValues.SafeField, false, false);
        CamOperationSpec s = Digita(nova, digitada, 0);
        Assert.Equal((12, 3), (s.Levels.SafeZ, s.Levels.ClearanceZ));

        s = CamNewOpValues.Empty.WithTop(nova, nova, 0);
        Assert.Contains(CamNewOpValues.SafeField, s.MissingFields);
        Assert.False(CamNewOpValues.Empty.WaitsTop(nova));
    }
}
