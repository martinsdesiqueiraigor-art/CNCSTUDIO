using CncStudio.Core.Scene;
using CncStudio.Core.Setup;

namespace CncStudio.Core.Tests;

/// <summary>SETUP-DESK-01 S1: desenho 2D da ferramenta no Setup do desktop, com as mesmas medidas do tool-drawing.js do web.</summary>
public class ToolSketchTests
{
    private static ToolSketch.Shape Only(ToolSketch s, ToolSketch.Role role) => Assert.Single(s.Shapes, x => x.Role == role);

    [Fact]
    public void FresaDeTopoTemCorteHasteEPortaComAsCotas()
    {
        var t = new SetupTool { Kind = ToolKind.FlatEndMill, Number = 1, Diameter = 10, CuttingLength = 25, HolderDiameter = 35, HolderLength = 45 };
        ToolSketch s = ToolSketch.Of(t);

        Assert.False(s.Lathe);
        ToolSketch.Shape cut = Only(s, ToolSketch.Role.Cutter);
        Assert.Equal(5, cut.Points.Max(p => p.X), 6);
        Assert.Equal(-5, cut.Points.Min(p => p.X), 6);
        Assert.Equal(25, cut.Points.Max(p => p.Y), 6);
        Assert.Equal(0, cut.Points.Min(p => p.Y), 6);
        Assert.False(cut.Dashed);
        // Haste do corte até a porca: max(4, min(12, Ø/2)) = 5 mm acima do corte
        ToolSketch.Shape shank = Only(s, ToolSketch.Role.Shank);
        Assert.Equal(30, shank.Points.Max(p => p.Y), 6);
        // Flange do BT40 com o raio de catálogo (31,5)
        Assert.Equal(SceneMeshes.BtFlangeRadius, Only(s, ToolSketch.Role.Holder).Points.Max(p => p.X), 6);
        Assert.Equal(["Ø 10", "Lc 25", "Lp 45", "Ø 35"], s.Dimensions.Select(d => d.Label));
        Assert.Equal("Fresa de topo · BT40 · ER", s.Caption);
    }

    [Fact]
    public void MedidaVaziaFicaComInterrogacaoETracejado()
    {
        var t = new SetupTool { Kind = ToolKind.FlatEndMill, Number = 2, Diameter = 0, CuttingLength = 0, HolderDiameter = 0, HolderLength = 0 };
        ToolSketch s = ToolSketch.Of(t);

        Assert.True(Only(s, ToolSketch.Role.Cutter).Dashed);
        Assert.True(Only(s, ToolSketch.Role.Holder).Dashed);
        Assert.True(Only(s, ToolSketch.Role.Nut).Dashed);
        Assert.All(s.Dimensions, d => Assert.EndsWith("?", d.Label));
    }

    [Fact]
    public void BrocaTemPontaPeloAngulo()
    {
        var t = new SetupTool { Kind = ToolKind.Drill, Number = 3, Diameter = 9, TipAngle = 118, CuttingLength = 60, HolderDiameter = 30, HolderLength = 50 };
        ToolSketch.Shape cut = Only(ToolSketch.Of(t), ToolSketch.Role.Cutter);

        double h = 4.5 / Math.Tan(59 * Math.PI / 180);
        Assert.Contains(cut.Points, p => Math.Abs(p.X - 4.5) < 1e-9 && Math.Abs(p.Y - h) < 1e-9);
        Assert.Contains(cut.Points, p => p.X == 0 && p.Y == 0);
    }

    [Fact]
    public void FresaEsfericaTemPontaRedonda()
    {
        var t = new SetupTool { Kind = ToolKind.BallEndMill, Number = 6, Diameter = 6, CuttingLength = 12, HolderDiameter = 30, HolderLength = 50 };
        ToolSketch.Shape cut = Only(ToolSketch.Of(t), ToolSketch.Role.Cutter);

        // Na metade do arco (45°) o ponto fica no círculo de raio 3 com centro em (0, 3)
        Assert.Contains(cut.Points, p => Math.Abs(Math.Sqrt(p.X * p.X + Math.Pow(p.Y - 3, 2)) - 3) < 1e-9 && p.X > 2 && p.X < 2.2);
    }

    [Fact]
    public void TornoComCodigoIsoUsaAPastilhaDoLatheToolShape()
    {
        var t = new SetupTool { Kind = ToolKind.TurnExternal, Number = 1, IsoCode = "DCMT11T308", HolderCode = "SDJCR2525M11", CornerRadius = 0.8 };
        ToolSketch s = ToolSketch.Of(t);

        Assert.True(s.Lathe);
        IReadOnlyList<(double X, double Z)> expected = LatheToolShape.Of(t).Insert;
        ToolSketch.Shape insert = Only(s, ToolSketch.Role.Insert);
        Assert.Equal(expected.Select(p => (p.Z, p.X)), insert.Points);
        Assert.Contains((0.0, 0.0), insert.Points);
        Assert.Contains("rômbica 55°", s.Caption);
        Assert.Contains("κ 93°", s.Caption);
        Assert.Equal("ponta · raio R 0,8", s.Legend);
    }

    [Fact]
    public void TornoSemRaioDizQueEstaVazio()
    {
        var t = new SetupTool { Kind = ToolKind.TurnExternal, Number = 2, IsoCode = "VCMT160404" };
        Assert.Equal("ponta · raio vazio (0,4 na simulação; código ISO: R 0,4)", ToolSketch.Of(t).Legend);
    }

    [Fact]
    public void BedameTemLarguraNaCotaEPontaNoLadoDaPlaca()
    {
        var t = new SetupTool { Kind = ToolKind.PartExternal, Number = 3, InsertWidth = 3 };
        ToolSketch s = ToolSketch.Of(t);

        ToolSketch.Shape insert = Only(s, ToolSketch.Role.Insert);
        Assert.Equal(0, insert.Points.Min(p => p.X), 6);
        Assert.Equal(3, insert.Points.Max(p => p.X), 6);
        Assert.Equal("L 3", Assert.Single(s.Dimensions).Label);
        Assert.Equal("ponta (canto do lado da placa) · largura L 3", s.Legend);
        // Sem calço no bedame; a lâmina é cortada no recorte (30 mm)
        Assert.DoesNotContain(s.Shapes, x => x.Role == ToolSketch.Role.Shim);
        Assert.All(s.Shapes.Where(x => x.Role == ToolSketch.Role.Holder), h => Assert.True(h.Points.Max(p => p.Y) <= ToolSketch.PartingCrop + 1e-9));
    }

    [Fact]
    public void BarraInternaFicaDoLadoDoEixoECortadaNoRecorte()
    {
        var t = new SetupTool { Kind = ToolKind.TurnInternal, Number = 7, IsoCode = "CCMT060204", HolderCode = "S08H-SCLCR06" };
        ToolSketch s = ToolSketch.Of(t);

        // Peça (parede do furo) do lado +X da ponta e a barra do lado −X
        Assert.True(Only(s, ToolSketch.Role.Part).Points.Max(p => p.Y) > 0);
        Assert.All(s.Shapes.Where(x => x.Role == ToolSketch.Role.Holder), h =>
        {
            Assert.True(h.Points.Max(p => p.X) <= ToolSketch.LatheCrop + 1e-9);
            Assert.True(h.Points.Average(p => p.Y) < 0);
        });
        Assert.StartsWith("Barra · pastilha CCMT", s.Caption);
    }

    [Fact]
    public void RoscaTemPerfilDaPecaELegendaDe60Graus()
    {
        var t = new SetupTool { Kind = ToolKind.ThreadExternal, Number = 4, IsoCode = "16ER", HolderCode = "SER2525M16" };
        ToolSketch s = ToolSketch.Of(t);

        Assert.Equal("ponta da rosca · perfil 60°", s.Legend);
        Assert.True(Only(s, ToolSketch.Role.Part).Points.Count > 20); // dentes da rosca
    }

    [Fact]
    public void BedameDeFaceTemLaminaParalelaAoEixo()
    {
        var t = new SetupTool { Kind = ToolKind.PartFace, Number = 8, InsertWidth = 3 };
        ToolSketch s = ToolSketch.Of(t);

        Assert.StartsWith("Bedame de face", s.Caption);
        Assert.Equal("L 3", Assert.Single(s.Dimensions).Label);
        // A frente do inserto fica em Z = 0 (tela X = 0) e vai de X 0 a −3 (tela Y)
        ToolSketch.Shape insert = Only(s, ToolSketch.Role.Insert);
        Assert.Equal(-3, insert.Points.Min(p => p.Y), 6);
    }

    [Theory]
    [InlineData(5, "5")]
    [InlineData(0.8, "0,8")]
    [InlineData(0, "?")]
    [InlineData(double.NaN, "?")]
    public void FormatoDaMedida(double v, string esperado) => Assert.Equal(esperado, ToolSketch.Format(v));
}
