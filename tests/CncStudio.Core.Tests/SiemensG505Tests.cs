using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Geometry;

namespace CncStudio.Core.Tests;

/// <summary>CAM-FIXACOES-03: no Siemens, depois do G57 vêm os zeros G505 a G599, no CAM e no Code.</summary>
public class SiemensG505Tests
{
    private static ProgramAnalysis Read(string program, Dialect dialect, params (int Code, Point3 At)[] table) => ProgramAnalyzer.Analyze(program, dialect,
        MachineSettings.Default with { Machine = MachineKind.Mill, StartUnknown = true, WorkOffsets = table.ToDictionary(t => t.Code, t => t.At) });

    [Fact]
    public void Depois_do_G57_a_lista_segue_no_G505_ate_o_G599()
    {
        IReadOnlyList<int> list = CamJobProgram.WorkOffsets(CamDialect.Siemens);
        Assert.Equal([54, 55, 56, 57, 505, 506], list.Take(6));
        Assert.Equal(599, list[^1]);
        Assert.Null(CamJobProgram.WorkOffsetError(505, CamDialect.Siemens));
        Assert.All([58, 59, 500, 504, 600], g => Assert.NotNull(CamJobProgram.WorkOffsetError(g, CamDialect.Siemens)));
        Assert.Equal("G505 não serve no Fanuc: escolha de G54 a G59.", CamJobProgram.WorkOffsetError(505, CamDialect.Fanuc));

        var job = new CamJob { Dialect = CamDialect.Siemens, WorkOffset = 505, Sides = [new JobSide("A", 599)] };
        CamJobProgram.SetDialect(job, CamDialect.Fanuc);
        Assert.Null(job.WorkOffset);
        Assert.Null(job.Sides[0].WorkOffset);
    }

    [Fact]
    public void O_Code_usa_o_valor_do_G505_na_tabela_e_so_no_Siemens()
    {
        const string program = "G90 G505\nG0 X10 Y0 Z5\nG1 Z-1 F100\nG599\nG0 X10 Y0 Z5\nM30";
        ProgramAnalysis siemens = Read(program, Dialect.Siemens, (505, new Point3(100, 0, 0)), (599, new Point3(0, 7, 0)));
        Assert.Contains(siemens.ToolPath.Modals, m => m.WorkOffsetCode == 505 && m.Offset.X == 100);
        Assert.Equal(new Point3(10, 7, 5), siemens.ToolPath.Moves[^1].End);
        Assert.Contains(siemens.ToolPath.Moves, m => m.End == new Point3(110, 0, -1));
        Assert.DoesNotContain(siemens.Diagnostics, d => d.Message.Contains("G505", StringComparison.Ordinal));

        ProgramAnalysis fanuc = Read(program, Dialect.Fanuc, (505, new Point3(100, 0, 0)));
        Assert.DoesNotContain(fanuc.ToolPath.Modals, m => m.WorkOffsetCode == 505);
    }

    [Fact]
    public void O_zero_do_lado_do_4o_eixo_vai_e_volta_no_comentario()
    {
        var shift = new WorkOffsetShift(505, 54, new Point3(0, 0, 15));
        string note = "; " + WorkOffsetHeader.Note(shift);
        Assert.Equal(shift, WorkOffsetHeader.Read(note)[505]);
        ProgramAnalysis a = Read(note + "\nG90 G54\nG0 X0 Y0 Z5\nG505\nG0 X1 Y0 Z5\nM30", Dialect.Siemens, (54, new Point3(0, 0, -200)));
        Assert.Equal(new Point3(1, 0, -180), a.ToolPath.Moves[^1].End);
        Assert.Empty(WorkOffsetHeader.Read("; ZERO G504: G54 + X0 Y0 Z15"));
    }

    [Fact]
    public void A_fixacao_em_G505_sai_no_programa_e_o_Code_vira_a_peca()
    {
        TriangleMesh raw = CamJobStepStockTests.BoxMesh(0, 0, 0, 80, 30, 50);
        var bank = new ToolBank("b", "b", ToolBankMachine.Mill) { Tools = [new BankTool(1) { Type = BankToolType.FaceMill, Diameter = 50, CuttingLength = 60 }] };
        var job = new CamJob
        {
            Name = "BLOCO", Dialect = CamDialect.Siemens, WorkOffset = 57, AsksCenter = true, PartHeight = 50,
            PartStep = CamJobPart.Import("C:/pecas/bloco.step", raw, [], true),
            StockShape = new JobStockShape(StockShapeKind.Margins) { XMinus = 2, XPlus = 2, YMinus = 2, YPlus = 2, ZTop = 2, ZBottom = 2 },
        };
        Face(job);
        job = CamFixtures.Add(job);
        CamFixtures.SetTurns(job, [ModelTurn.XMinus90]);
        CamFixtures.Confirm(job);
        job.WorkOffset = 505;
        Face(job);

        CamFixtureChain chain = CamFixtureChain.Compute(job, new MachineProfile { Name = "Morsa", ParkY = 0 }, bank, raw);
        Assert.True(chain.Whole.Ok, string.Join("\n", chain.Whole.Errors));
        Assert.Contains("FIXACAO 2: GIRO X-90, G505 EM ", chain.Whole.Program, StringComparison.Ordinal);
        ProgramAnalysis a = Read(chain.Whole.Program, Dialect.Siemens);
        Assert.Equal([57, 505], a.ToolPath.Fixtures.Select(f => f.WorkOffset));
        Assert.Null(a.ToolPath.Fixtures[1].Doubt);

        static void Face(CamJob job)
        {
            job.Zero = new JobZero(ZeroPoint.Center, ZeroLevel.Top);
            job.Contours.Add(Contour.Rectangle(-5, -5, job.PartStep!.Summary.SizeX + 10, job.PartStep.Summary.SizeY + 10));
            job.Operations.Add(new CamOperationSpec(JobOpKind.Facing, new CamTool(1, 50, 2000, 600, 200) { F = 1 }, new CamLevels(30, 5, 2, 0, 2)) { ContourIndex = 0, FacingStepOverPercent = 60 });
        }
    }
}
