using CncStudio.Core.Cam;

namespace CncStudio.Core.Tests;

/// <summary>ASSIST-BANCO-01: ferramentas de armário para os testes do plano do Assist (com o que o CAM exige para gerar).</summary>
internal static class PlanBank
{
    public static BankTool Mill(int f, double diameter, int? flutes = 4) =>
        new(f) { Name = $"Fresa {diameter}", Type = BankToolType.EndMill, Diameter = diameter, Flutes = flutes, CuttingLength = 30 };

    /// <summary>Broca com rotação e avanço no cadastro: sem eles (e sem o dado de broca no material) o plano deixa o furo fora e pede.</summary>
    public static BankTool Drill(int f, double diameter) =>
        BareDrill(f, diameter) with { Rpm = Math.Round(300 * 1000 / (Math.PI * diameter)), FeedXY = 400, FeedZ = 400 };

    /// <summary>CAM-DESCIDAS-01: broca sem rotação nem avanço no cadastro.</summary>
    public static BankTool BareDrill(int f, double diameter) =>
        new(f) { Name = $"Broca {diameter}", Type = BankToolType.Drill, Diameter = diameter, CuttingLength = 80, TipAngle = 118 };

    /// <summary>F1 fresa Ø10 e F2 broca Ø8: o que a placa dos testes pede.</summary>
    public static IReadOnlyList<BankTool> Basic => [Mill(1, 10), Drill(2, 8)];

    /// <summary>Fresas Ø10, Ø6 e Ø3, brocas Ø8 e Ø10.</summary>
    public static IReadOnlyList<BankTool> Full => [Mill(1, 10), Drill(2, 8), Mill(3, 6), Mill(4, 3), Drill(5, 10)];
}
