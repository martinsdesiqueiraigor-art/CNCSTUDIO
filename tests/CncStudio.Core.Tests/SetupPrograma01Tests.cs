using CncStudio.Core.Cam;
using CncStudio.Core.Execution;
using CncStudio.Core.Geometry;
using CncStudio.Core.Setup;

namespace CncStudio.Core.Tests;

/// <summary>SETUP-PROGRAMA-01: T do programa no setup e cabeçalho BRUTO/FERRAMENTA escrito pelo setup.</summary>
public class SetupPrograma01Tests
{
    private const string MillNoHeader = "%\nO1234 (PLACA)\nG21 G17 G90\nT1 M6 (TOPO D10)\nG0 X0 Y0\nT3 M6\nG0 X10\nT1 M6\nM30\n%";

    private const string LatheNoHeader = "%\nO2002\nG21 G18 G40 G99\nT0101 (DESBASTE)\nG0 X52 Z2\nT0303\nG0 X60\nM30\n%";

    [Fact]
    public void SemCabecalhoListaOsTDoProgramaSemTipoComOComentario()
    {
        IReadOnlyList<ProgramSetupHeader.ProgramTool> tools = ProgramSetupHeader.Detect(MillNoHeader, [(1, 5), (3, 7), (1, 9)]); // a troca fica na linha do 1º movimento
        Assert.Equal([1, 3], tools.Select(t => t.Number));
        Assert.All(tools, t => Assert.Null(t.Tool));
        Assert.Equal("TOPO D10", tools[0].Comment);
        Assert.Null(tools[1].Comment);
        Assert.Equal("DESBASTE", ProgramSetupHeader.Detect(LatheNoHeader, [(1, 5)])[0].Comment);
    }

    [Fact]
    public void ComCabecalhoDoCamOTipoEAsMedidasVemDele()
    {
        string program = PecasTeste.T1Part.Read("T1.nc");
        IReadOnlyList<ProgramSetupHeader.ProgramTool> tools = ProgramSetupHeader.Detect(program, [(1, 19)]);
        Assert.Equal(Enumerable.Range(1, 9), tools.Select(t => t.Number));
        Assert.Equal(ToolKind.TurnExternal, tools[0].Tool!.Kind);
        Assert.Equal("DCMT11T308", tools[0].Tool!.IsoCode);
        Assert.Equal("SDJCR2525M11", tools[0].Tool!.HolderCode);
        Assert.Equal(0.8, tools[0].Tool!.CornerRadius);
        Assert.Equal(ToolKind.PartExternal, tools[2].Tool!.Kind);
        Assert.Equal(3, tools[2].Tool!.InsertWidth);
        Assert.Equal(ToolKind.Drill, tools[5].Tool!.Kind);
        Assert.Equal(12, tools[5].Tool!.Diameter);
    }

    [Fact]
    public void EscreveOCabecalhoDaFresaDepoisDoNumeroDoPrograma()
    {
        var setup = new MachiningSetup
        {
            Stock = new SetupStock { Kind = SetupStockKind.Prism, X = -50, Y = -40, Z = -20, Width = 100, Depth = 80, Height = 20 },
            Tools =
            [
                new SetupTool { Kind = ToolKind.Drill, Number = 3, Diameter = 8.5, TipAngle = 118, CuttingLength = 40 },
                new SetupTool { Kind = ToolKind.BullNoseEndMill, Number = 1, Diameter = 10, CornerRadius = 1, CuttingLength = 22 },
            ],
        };
        string written = ProgramSetupHeader.Write(MillNoHeader, setup, MachineKind.Mill, siemens: false);
        string[] lines = written.Split('\n');
        Assert.Equal("%", lines[0]);
        Assert.Equal("O1234 (PLACA)", lines[1]);
        Assert.Equal("(" + ProgramSetupHeader.Marker + ")", lines[2]);
        Assert.Equal("(BRUTO 100 X 80 X 20 EM X-50 Y-40 Z-20)", lines[3]);
        Assert.Equal("(FERRAMENTA T1 TOROIDAL D10 RC1 CORTE22)", lines[4]);
        Assert.Equal("(FERRAMENTA T3 BROCA D8.5 ANG118 CORTE40)", lines[5]);
        Assert.Equal("G21 G17 G90", lines[6]);

        // o que foi escrito volta igual pelo leitor do cabeçalho
        CamHandoff read = CamHandoffProgram.Read(written)!;
        Assert.Equal(CamHandoff.Mill, read.Machine);
        IReadOnlyList<ProgramSetupHeader.ProgramTool> again = ProgramSetupHeader.Detect(written, []);
        Assert.Equal(ToolKind.BullNoseEndMill, again[0].Tool!.Kind);
        Assert.Equal(1, again[0].Tool!.CornerRadius);
        Assert.Equal(8.5, again[1].Tool!.Diameter);
        SetupStock stock = ProgramStock.Read(written, MachineKind.Mill, Bounds3.Empty)!;
        Assert.Equal((-50.0, -40.0, -20.0, 100.0, 80.0, 20.0), (stock.X, stock.Y, stock.Z, stock.Width, stock.Depth, stock.Height));
    }

    [Fact]
    public void EscreverDeNovoTrocaOCabecalhoSemDuplicar()
    {
        var setup = new MachiningSetup { Tools = [new SetupTool { Kind = ToolKind.FlatEndMill, Number = 1, Diameter = 10, CuttingLength = 20 }] };
        string once = ProgramSetupHeader.Write(MillNoHeader, setup, MachineKind.Mill, false);
        setup.Tools[0].Diameter = 12;
        string twice = ProgramSetupHeader.Write(once, setup, MachineKind.Mill, false);
        Assert.Single(twice.Split('\n'), l => l.Contains(ProgramSetupHeader.Marker, StringComparison.Ordinal));
        Assert.Single(twice.Split('\n'), l => l.Contains("FERRAMENTA T1", StringComparison.Ordinal));
        Assert.Contains("(FERRAMENTA T1 TOPO D12 CORTE20)", twice, StringComparison.Ordinal);
        Assert.Equal(MillNoHeader.Split('\n').Length + 2, twice.Split('\n').Length);
    }

    [Fact]
    public void TornoEscreveBarraEPastilhaDasListasELeDeVolta()
    {
        var setup = new MachiningSetup
        {
            Stock = new SetupStock { Kind = SetupStockKind.Round, Diameter = 50, Height = 90, Z = -89 },
            Tools =
            [
                new SetupTool { Kind = ToolKind.TurnExternal, Number = 1, IsoCode = "D11", HolderCode = "93", CornerRadius = 0.4 },
                new SetupTool { Kind = ToolKind.PartExternal, Number = 3, InsertWidth = 3 },
                new SetupTool { Kind = ToolKind.Drill, Number = 5, Diameter = 6, TipAngle = 90, CuttingLength = 25 },
            ],
        };
        string written = ProgramSetupHeader.Write(LatheNoHeader, setup, MachineKind.Lathe, false);
        Assert.Contains("(BRUTO D50 X 90 EM Z1)", written, StringComparison.Ordinal);
        Assert.Contains("(FERRAMENTA T1 DESBASTE-EXTERNO PASTILHA-D11 R0.4 SUP 93)", written, StringComparison.Ordinal);
        Assert.Contains("(FERRAMENTA T3 BEDAME-EXTERNO L3)", written, StringComparison.Ordinal);
        Assert.Contains("(FERRAMENTA T5 BROCA D6 ANG90 CORTE25)", written, StringComparison.Ordinal);

        CamHandoff read = CamHandoffProgram.Read(written)!;
        Assert.Equal(CamHandoff.Lathe, read.Machine);
        SetupTool t1 = ProgramSetupHeader.Detect(written, [])[0].Tool!;
        Assert.Equal(("D11", "93", 0.4), (t1.IsoCode, t1.HolderCode, t1.CornerRadius));
    }

    [Fact]
    public void SiemensUsaPontoEVirgula()
    {
        var setup = new MachiningSetup { Tools = [new SetupTool { Kind = ToolKind.FlatEndMill, Number = 2, Diameter = 6, CuttingLength = 15 }] };
        string written = ProgramSetupHeader.Write("; PLACA\nG17 G90\nT2 D1\nM30", setup, MachineKind.Mill, siemens: true);
        Assert.StartsWith("; " + ProgramSetupHeader.Marker + "\n; FERRAMENTA T2 TOPO D6 CORTE15\n; PLACA", written, StringComparison.Ordinal);
    }

    [Fact]
    public void ProgramaComCrlfContinuaComCrlf()
    {
        var setup = new MachiningSetup { Tools = [new SetupTool { Kind = ToolKind.FlatEndMill, Number = 1, Diameter = 6, CuttingLength = 15 }] };
        string written = ProgramSetupHeader.Write(MillNoHeader.Replace("\n", "\r\n"), setup, MachineKind.Mill, false);
        Assert.DoesNotContain("\r\r", written, StringComparison.Ordinal);
        Assert.Equal(written.Split("\r\n").Length - 1, written.Count(c => c == '\n'));
    }

    [Fact]
    public void BrutoDeitadoNaoSaiNoCabecalho()
    {
        var stock = new SetupStock { Kind = SetupStockKind.Round, Axis = SetupAxis.X, Diameter = 40, Height = 100 };
        Assert.Null(ProgramSetupHeader.StockNote(stock, MachineKind.Mill));
    }
}
