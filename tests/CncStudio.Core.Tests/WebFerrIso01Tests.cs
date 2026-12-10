using CncStudio.Core.Rendering;
using CncStudio.Core.Cam;
using CncStudio.Core.Execution;
using CncStudio.Core.Geometry;
using CncStudio.Core.Scene;
using CncStudio.Core.Tests.PecasTeste;
using CncStudio.Core.Setup;

namespace CncStudio.Core.Tests;

/// <summary>WEB-FERR-ISO-01: pastilha de torno desenhada pelo código ISO e posicionada pelo estilo do suporte.</summary>
public class WebFerrIso01Tests
{
    [Theory]
    [InlineData("DCMT11T308", 'D', 55, 11, 3.97, 0.8)]
    [InlineData("VCMT160404", 'V', 35, 16, 4.76, 0.4)]
    [InlineData("CNMG120408", 'C', 80, 12, 4.76, 0.8)]
    [InlineData("tnmg160408", 'T', 60, 16, 4.76, 0.8)]
    [InlineData("WNMG080408", 'W', 80, 8, 4.76, 0.8)]
    [InlineData("SNMG120408", 'S', 90, 12, 4.76, 0.8)]
    public void LeFormaTamanhoEspessuraERaioDoCodigo(string code, char shape, double angle, double size, double thickness, double nose)
    {
        InsertIso iso = Assert.IsType<InsertIso>(InsertIso.Parse(code));
        Assert.Equal(shape, iso.Shape);
        Assert.Equal(angle, iso.NoseAngle);
        Assert.Equal(size, iso.Size);
        Assert.Equal(thickness, iso.Thickness, 2);
        Assert.Equal(nose, iso.NoseRadius!.Value, 3);
    }

    [Fact]
    public void PastilhaRedondaSemRaioDePonta()
    {
        InsertIso iso = Assert.IsType<InsertIso>(InsertIso.Parse("RCMT1204M0"));
        Assert.Equal('R', iso.Shape);
        Assert.Null(iso.NoseRadius);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("16ER AG60")]
    [InlineData("MGMN300")]
    [InlineData("XNMG120408")]
    public void CodigoQueNaoEPastilhaDeTorneamentoNaoELido(string? code) => Assert.Null(InsertIso.Parse(code));

    [Theory]
    [InlineData("SDJCR2525M11", 93)]
    [InlineData("SVJCR2525M16", 93)]
    [InlineData("PCLNR2525M12", 95)]
    [InlineData("PDNNN2525M15", 63)]
    [InlineData("S16Q-SCLCR09", 95)]
    public void AnguloDePosicaoPeloEstiloDoSuporte(string holder, double kappa) => Assert.Equal(kappa, InsertIso.HolderApproach(holder));

    [Fact]
    public void SuporteNaoReconhecidoNaoDaAngulo()
    {
        Assert.Null(InsertIso.HolderApproach("MGEHR2525-3"));
        Assert.Null(InsertIso.HolderApproach(null));
    }

    [Fact]
    public void PastilhaD55NoSuporteJTemPontaNaOrigemEArestaPrincipalA93Graus()
    {
        var tool = new SetupTool { Kind = ToolKind.TurnExternal, IsoCode = "DCMT11T308", HolderCode = "SDJCR2525M11" };
        LatheToolShape shape = LatheToolShape.Of(tool);
        Assert.Equal(4, shape.Insert.Count);
        Assert.Equal((0.0, 0.0), shape.Insert[0]);
        (double x1, double z1) = shape.Insert[3];
        (double x2, double z2) = shape.Insert[1];
        // Aresta principal: 3° além do raio (κ 93°); ângulo entre as arestas = 55°
        Assert.Equal(87, Math.Atan2(x1, z1) * 180 / Math.PI, 3);
        double between = Math.Acos((x1 * x2 + z1 * z2) / (Math.Sqrt(x1 * x1 + z1 * z1) * Math.Sqrt(x2 * x2 + z2 * z2))) * 180 / Math.PI;
        Assert.Equal(55, between, 3);
        Assert.Equal(11, Math.Sqrt(x1 * x1 + z1 * z1), 3);
        Assert.False(shape.TopClamp);
        Assert.Equal(3.97, shape.Thickness, 2);
    }

    [Fact]
    public void SemCodigoISOODesenhoContinuaOPadrao80Graus()
    {
        LatheToolShape before = LatheToolShape.Of(new SetupTool { Kind = ToolKind.TurnExternal });
        LatheToolShape invalid = LatheToolShape.Of(new SetupTool { Kind = ToolKind.TurnExternal, IsoCode = "XYZ" });
        Assert.True(before.TopClamp);
        Assert.Equal(before.Insert, invalid.Insert);
        Assert.Equal(before.Insert, LatheToolShape.Of(null).Insert);
    }

    [Fact]
    public void BarraInternaUsaAPastilhaEspelhada()
    {
        var tool = new SetupTool { Kind = ToolKind.TurnInternal, IsoCode = "CCMT09T304", HolderCode = "S16Q-SCLCR09" };
        LatheToolShape shape = LatheToolShape.Of(tool);
        Assert.True(shape.Insert.All(p => p.X <= 1e-9));
        Assert.True(Assert.Single(shape.Holders).Round);
    }

    [Fact]
    public void BedameERoscaIgnoramOCodigoISO()
    {
        var parting = new SetupTool { Kind = ToolKind.PartExternal, IsoCode = "CNMG120408" };
        Assert.Equal(LatheToolShape.Of(new SetupTool { Kind = ToolKind.PartExternal }).Insert, LatheToolShape.Of(parting).Insert);
        var thread = new SetupTool { Kind = ToolKind.ThreadExternal, IsoCode = "TNMG160408" };
        Assert.Equal(LatheToolShape.Of(new SetupTool { Kind = ToolKind.ThreadExternal }).Insert, LatheToolShape.Of(thread).Insert);
    }

    [Fact]
    public void CodigosGravamEVoltamIguais()
    {
        var setup = new MachiningSetup { Tools = [new SetupTool { Kind = ToolKind.TurnExternal, IsoCode = "VCMT160404", HolderCode = "SVJCR2525M16" }] };
        SetupTool again = SetupJson.Parse(SetupJson.Serialize(setup)).Setup!.Tools[0];
        Assert.Equal("VCMT160404", again.IsoCode);
        Assert.Equal("SVJCR2525M16", again.HolderCode);
    }

    [Fact]
    public void SetupSemCodigosNaoGravaOsCampos()
    {
        string json = SetupJson.Serialize(new MachiningSetup { Tools = [new SetupTool { Kind = ToolKind.TurnExternal }] });
        Assert.DoesNotContain("IsoCode", json);
        Assert.DoesNotContain("HolderCode", json);
    }

    [Fact]
    public void CodigoComporMaisDe40CaracteresNaoValida()
    {
        var tool = new SetupTool { Kind = ToolKind.TurnExternal, IsoCode = new string('C', 41) };
        Assert.NotNull(tool.Validate());
    }

    [Fact]
    public void MalhaDaFerramentaComPastilhaISOSaiSemErro()
    {
        foreach (string code in new[] { "DCMT11T308", "VCMT160404", "TNMG160408", "WNMG080408", "SNMG120408", "RCMT1204M0" })
        {
            (SolidMesh insert, SolidMesh holder) = SceneMeshes.LatheTool(ScenePalette.Realistic, new SetupTool { Kind = ToolKind.TurnExternal, IsoCode = code, HolderCode = "SDJCR2525M11" });
            Assert.True(insert.TriangleCount > 0, code);
            Assert.True(holder.TriangleCount > 0, code);
        }
    }

    // ── S2: cabeçalho do programa e banco do desktop ──

    private static MachiningSetup FromT1(MachiningSetup? setup = null) =>
        SetupBinding.ProgramFirst(setup, MachineKind.Lathe, T1Part.Read("T1.nc"), Bounds3.Empty);

    [Fact]
    public void T1SemSetupRecebeDCMTEVCMTDoCabecalho()
    {
        MachiningSetup sim = FromT1();
        SetupTool t1 = Assert.Single(sim.Tools, t => t.Number == 1);
        Assert.Equal(ToolKind.TurnExternal, t1.Kind);
        Assert.Equal("DCMT11T308", t1.IsoCode);
        Assert.Equal("SDJCR2525M11", t1.HolderCode);
        Assert.Equal("VCMT160404", Assert.Single(sim.Tools, t => t.Number == 2).IsoCode);
        // AVISOS-01 (autorizado pelo Igor em 09/12): bedame, rosca e barra interna que o setup não tem entram pelo cabeçalho,
        // para o .exe e a web simularem igual; as brocas continuam fora (o corte delas vem do diâmetro da análise)
        Assert.Equal(ToolKind.PartExternal, Assert.Single(sim.Tools, t => t.Number == 3).Kind);
        Assert.Equal(ToolKind.ThreadExternal, Assert.Single(sim.Tools, t => t.Number == 4).Kind);
        Assert.Equal(ToolKind.TurnInternal, Assert.Single(sim.Tools, t => t.Number == 7).Kind);
        Assert.DoesNotContain(sim.Tools, t => t.Number is 5 or 6);
    }

    [Fact]
    public void CodigoDoSetupMandaSobreOPrograma()
    {
        var own = new MachiningSetup { Tools = [new SetupTool { Kind = ToolKind.TurnExternal, Number = 1, IsoCode = "CNMG120408" }] };
        MachiningSetup sim = FromT1(own);
        SetupTool t1 = Assert.Single(sim.Tools, t => t.Number == 1);
        Assert.Equal("CNMG120408", t1.IsoCode);
        Assert.Null(t1.HolderCode);
        Assert.Null(own.Tools[0].HolderCode); // o setup salvo não muda
    }

    [Fact]
    public void FerramentaDoSetupSemCodigoRecebeODoPrograma()
    {
        var own = new MachiningSetup { Tools = [new SetupTool { Kind = ToolKind.TurnInternal, Number = 7, CornerRadius = 0.4 }] };
        SetupTool t7 = Assert.Single(FromT1(own).Tools, t => t.Number == 7);
        Assert.Equal(ToolKind.TurnInternal, t7.Kind);
        Assert.Null(own.Tools[0].IsoCode);
        // CODE-TORNO-01 (Igor, 10/12: T1 com barra menor): o T7 da T1 agora traz CCMT060204 no cabeçalho, e o setup sem código recebe o do programa
        Assert.Equal("CCMT060204", t7.IsoCode);
    }

    [Fact]
    public void FresaNaoLeCodigosDoTorno()
    {
        MachiningSetup sim = SetupBinding.ProgramFirst(null, MachineKind.Mill, T1Part.Read("T1.nc"), Bounds3.Empty);
        Assert.Empty(sim.Tools);
    }

    [Fact]
    public void BancoDoDesktopPassaOsCodigosParaODesenho()
    {
        var bank = new ToolBank("torno-1", "Torno", ToolBankMachine.Lathe)
        {
            Tools = [new BankTool(1) { Type = BankToolType.TurnExternal, IsoCode = "DCMT11T308", HolderCode = "SDJCR2525M11" }],
        };
        SetupTool t1 = Assert.Single(ToolBankLookup.LatheSetupTools([bank]));
        Assert.Equal("DCMT11T308", t1.IsoCode);
        Assert.Equal("SDJCR2525M11", t1.HolderCode);
    }
}
