using CncStudio.Core.Cam;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>CAM-DESBASTE-ENTRADAS-01: camadas, entradas, alcance e limite de descida a prumo do desbaste 3D.</summary>
public class CamDesbasteEntradas01Tests
{
    // ---------------------------------------------------------------- camadas

    [Theory]
    [InlineData(2.5, "De Z2 a Z-10: 5 camadas de 2,4 mm.")]
    [InlineData(1, "De Z2 a Z-10: 12 camadas de 1 mm.")]
    [InlineData(20, "De Z2 a Z-10: 1 camada de 12 mm.")]
    public void CamadasDaDescidaMaxima(double step, string text)
    {
        CamOperationSpec s = CamJobInfo.NewOperation(JobOpKind.Rough3D, ContourSide.Outside, -1) with { Levels = new CamLevels(50, 5, 2, -10, step) };
        Assert.Equal(text, CamSurface3D.LayersText(s));
        Assert.Null(CamSurface3D.LayersText(CamJobInfo.SetMissing(s, CamNewOpValues.StepField, true)));
    }
}
