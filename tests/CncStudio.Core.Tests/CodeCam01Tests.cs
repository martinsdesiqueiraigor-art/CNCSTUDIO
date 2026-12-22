using CncStudio.Core.Cam;
using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Geometry;
using CncStudio.Core.Setup;
using CncStudio.Core.Simulation;

namespace CncStudio.Core.Tests;

/// <summary>CODE-CAM-01: o programa do CAM leva o bruto (com a posição) e as ferramentas; o Code simula com eles mesmo sem o pacote.</summary>
public class CodeCam01Tests
{
    private static string Dir => Path.Combine(AppContext.BaseDirectory, "trabalhos-referencia");

    private static CamJob Load(string name)
    {
        JobLoadResult loaded = CamJobJson.FromJson(File.ReadAllText(Path.Combine(Dir, name + ".casillas-job")).Replace("\r\n", "\n"));
        Assert.True(loaded.Ok, loaded.Error);
        return loaded.Job!;
    }

    // o mesmo T1 do trabalho (Ø10, "Fresa D10") com tipo e comprimento de corte no banco
    private static ToolBank Bank() => new("fresa", "Fresa", ToolBankMachine.Mill)
    {
        Tools = [new BankTool(1) { Name = "Fresa D10", Diameter = 10, Type = BankToolType.EndMill, CuttingLength = 30, CornerRadius = 0.5 }],
    };

    [Fact]
    public void Cabecalho_leva_o_bruto_com_a_posicao_e_as_ferramentas()
    {
        CamJob job = Load("fresa-zero-g55-canto");
        string program = CamJobBuilder.Build(job, null, Bank()).Program;
        HandoffStock stock = HandoffStock.InProgram(job)!;
        Assert.Contains($"(BRUTO {stock.Width:0.###} X {stock.Depth:0.###} X {stock.Height:0.###} EM X{stock.X:0.###} Y{stock.Y:0.###} Z{stock.Z:0.###})".Replace(',', '.'), program);
        Assert.Contains("(FERRAMENTA T1 TOPO D10 RC0.5 CORTE30)", program);
        // T fora do banco: só o Ø (nada suposto)
        Assert.Contains("(FERRAMENTA T2 D6)", program);
        // o cabeçalho vem antes do G5x, nenhum movimento muda
        Assert.True(program.IndexOf("FERRAMENTA T2", StringComparison.Ordinal) < program.IndexOf("\nG55\n", StringComparison.Ordinal));
        Assert.Equal(StockLine.Without(CamJobBuilder.Build(job, null).Program), StockLine.Without(program));
    }

    [Fact]
    public void Programa_sozinho_vira_pacote_com_bruto_e_ferramentas_do_CAM()
    {
        CamJob job = Load("fresa-zero-g55-canto");
        string program = CamJobBuilder.Build(job, null, Bank()).Program;
        CamHandoff p = CamHandoffProgram.Read(program)!;
        Assert.Equal(CamHandoff.Hash(program), p.ProgramHash);
        Assert.Equal(CamHandoff.Mill, p.Machine);
        HandoffStock expected = HandoffStock.InProgram(job)!;
        Assert.Equal((expected.Kind, expected.Width, expected.Depth, expected.Height), (p.Stock!.Kind, p.Stock.Width, p.Stock.Depth, p.Stock.Height));
        Assert.Equal(expected.X, p.Stock.X, 3);
        Assert.Equal(expected.Y, p.Stock.Y, 3);
        Assert.Equal(expected.Z, p.Stock.Z, 3);
        HandoffTool t1 = p.Tools.Single(t => t.Number == 1);
        Assert.Equal(("topo", 10.0, 0.5, 30.0), (t1.Type, t1.Diameter, t1.CornerRadius!.Value, t1.CutLength!.Value));
        Assert.Null(p.Tools.Single(t => t.Number == 2).Type);

        // o Code usa o Ø e o perfil do programa: o banco com outro Ø no T1 não vale, e há aviso
        MachineSettings settings = CamHandoffCode.ApplyDiameters(MachineSettings.Default with { ToolDiameterOf = _ => 20 }, p);
        Assert.Equal(10, settings.ToolDiameterOf!(1));
        // topo reto: o perfil genérico (null); esférica do comentário vira ponta redonda na simulação
        Assert.Null(CamHandoffCode.PackageProfiles(p)!(1, 10));
        CamHandoff ball = CamHandoffProgram.Read(program.Replace("(FERRAMENTA T2 D6)", "(FERRAMENTA T2 ESFERICA D6)"))!;
        Assert.Equal(ToolTipShape.Ball, CamHandoffCode.PackageProfiles(ball)!(2, 6)!.Shape);
        IReadOnlyList<HandoffNotice> notices = CamHandoffCode.Notices(p, null, null, program, _ => 20, new Dictionary<int, Point3>());
        Assert.Contains(notices, n => n.Text.Contains("T1", StringComparison.Ordinal));
    }

    [Fact]
    public void Bruto_com_posicao_nao_e_adivinhado_pela_trajetoria()
    {
        // trajetória só em X positivo: sem a posição, o leitor punha o zero no canto (centro em X75 Y75)
        const string program = "%\nO1\n(GERADO PELO CASILLAS CAM - SIMULE ANTES DE RODAR NA MAQUINA)\n(BRUTO D150 X 20 EM X0 Y0 Z-20)\nG54 G90 G17\nT1 M6\nG0 X0 Y0 Z5\nG1 Z-2 F100\nX60\nM30\n%\n";
        ProgramAnalysis a = ProgramAnalyzer.Analyze(program, Dialect.Fanuc, MachineSettings.Default with { Machine = MachineKind.Mill });
        SetupStock read = ProgramStock.Read(program, MachineKind.Mill, a.ToolPath.CuttingBounds)!;
        Assert.Equal((SetupStockKind.Round, 150.0, 20.0, 0.0, 0.0, -20.0), (read.Kind, read.Diameter, read.Height, read.X, read.Y, read.Z));

        HandoffStock tube = CamHandoffProgram.StockAt("; BRUTO D50 X D30 X 40 EM X10 Y-5 Z-40")!;
        Assert.Equal((HandoffStockKind.Tube, 50.0, 30.0, 40.0, 10.0, -5.0, -40.0), (tube.Kind, tube.Diameter, tube.InnerDiameter, tube.Height, tube.X, tube.Y, tube.Z));
        Assert.Null(CamHandoffProgram.StockAt("(BRUTO 70 X 50 X 20)"));
    }

    [Fact]
    public void Programa_de_fora_do_CAM_nao_vira_pacote()
    {
        Assert.Null(CamHandoffProgram.Read("%\nO1\n(FERRAMENTA T1 TOPO D10)\nG0 X0\nM30\n%\n"));
        Assert.Null(CamHandoffProgram.Read("%\nO1\n(GERADO PELO CASILLAS CAM - SIMULE ANTES DE RODAR NA MAQUINA)\nG0 X0\nM30\n%\n"));
        CamHandoff siemens = CamHandoffProgram.Read("; PECA\n; GERADO PELO CASILLAS CAM - SIMULE ANTES DE RODAR NA MAQUINA\nG71 G17 G40 G90 G94\n; FERRAMENTA T3 BROCA D8.5 ANG118\nG54\nM30\n")!;
        Assert.Equal(CamDialect.Siemens, siemens.Controller);
        Assert.Equal(("broca", 8.5, 118.0), (siemens.Tools[0].Type, siemens.Tools[0].Diameter, siemens.Tools[0].TipAngle!.Value));
    }

    /// <summary>
    /// TORNO-FERR-01 (reescrito com autorização do Igor em 29/11): o cabeçalho do torno sai da cópia guardada no trabalho, não do banco
    /// vivo, e leva o raio da ponta (R), não o raio de canto da fresa (RC). Sem cópia (trabalho antigo), a linha não sai.
    /// </summary>
    [Fact]
    public void Torno_leva_tipo_e_raio_da_ponta_da_copia_do_trabalho()
    {
        LatheLoadResult loaded = LatheJobJson.FromJson(File.ReadAllText(Path.Combine(Dir, "torno-eixo.casillas-job")).Replace("\r\n", "\n"));
        Assert.True(loaded.Ok, loaded.Error);
        LatheJob job = loaded.Job!;
        var bank = new ToolBank("torno", "Torno", ToolBankMachine.Lathe)
        {
            Tools = [new BankTool(1) { Name = "Ferr", Type = BankToolType.TurnExternal, NoseRadius = 0.4 }],
        };
        // o banco sozinho não muda o programa: sem cópia na operação a linha só teria o T e não sai
        Assert.DoesNotContain("FERRAMENTA", LatheJobBuilder.Build(job, null, bank).Program);

        int i = job.Operations.FindIndex(o => o.Tool.Number == 1);
        job.Operations[i] = ToolBankPick.ApplyLathe(job.Operations[i], bank.Tools[0]);
        string program = LatheJobBuilder.Build(job).Program;
        Assert.Contains("(FERRAMENTA T1 DESBASTE-EXTERNO R0.4 F1)", program);
        CamHandoff p = CamHandoffProgram.Read(program)!;
        Assert.Equal(CamHandoff.Lathe, p.Machine);
        Assert.Equal(("desbaste-externo", 0.4), (p.Tools[0].Type, p.Tools[0].NoseRadius!.Value));
        Assert.Null(p.Tools[0].CornerRadius);
    }
}
