using CncStudio.Core.Cam;
using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Setup;
using CncStudio.Core.Simulation;
using CncStudio.Core.Trajectory;

namespace CncStudio.Core.Tests.PecasTeste;

/// <summary>
/// TESTE-F1-01 fatia c: o Code abre o <c>F1.nc</c> sozinho (sem o <c>.casillas-cam</c>) pela mesma rota do desktop: pacote lido dos
/// comentários do CAM, bruto no setup, Ø e forma de cada T, simulação até o fim.
/// </summary>
public class F1CodeTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private static double VolumeOf(HeightMap map)
    {
        double sum = 0;
        ReadOnlySpan<float> heights = map.Heights;
        for (int row = 0; row < map.Rows; row++)
        {
            for (int column = 0; column < map.Columns; column++)
            {
                if (!map.IsEmptyCell(column, row))
                {
                    sum += Math.Max(0, heights[(row * map.Columns) + column] - map.BottomZ);
                }
            }
        }

        return sum * map.CellSize * map.CellSize;
    }

    [Fact]
    public void Code_abre_o_F1_sem_pacote_e_simula_ate_o_fim_como_o_CAM()
    {
        string program = F1Part.Read("F1.nc");

        // pacote pelos comentários (programa levado sozinho)
        CamHandoff p = CamHandoffProgram.Read(program)!;
        Assert.NotNull(p);
        var setup = new MachiningSetup();
        Assert.True(CamHandoffCode.FillStock(setup, p, program));
        SetupStock s = setup.Stock!;
        output.WriteLine($"bruto {CamHandoffCode.Describe(s)}");
        Assert.Equal((124.0, 94.0, 42.0, -62.0, -47.0, -40.0), (s.Width, s.Depth, s.Height, s.X, s.Y, s.Z));

        // cada T com o tipo, o Ø e o ângulo que o pacote do CAM (.casillas-cam) levaria (T5 só faz chanfro: vai como fresa em V 90°)
        ToolBank bank = F1Part.Bank();
        CamJob job = CamJobJson.FromJson(F1Part.Read(F1Part.MainName + ".casillas-job")).Job!;
        job.PartMesh = F1Part.Mesh;
        IReadOnlyList<HandoffTool> package = CamHandoff.Create(job, program, null, bank).Tools;
        Assert.Equal(package.Select(t => t.Number), p.Tools.Select(t => t.Number));
        foreach (HandoffTool t in p.Tools)
        {
            HandoffTool c = package.Single(x => x.Number == t.Number);
            output.WriteLine($"T{t.Number}: {t.Type} Ø{t.Diameter} ang {t.TipAngle} (pacote: {c.Type} Ø{c.Diameter} ang {c.TipAngle})");
            Assert.Equal((c.Type, c.Diameter, c.TipAngle), (t.Type, t.Diameter, t.TipAngle));
        }

        // simulação como o desktop: Ø do programa na frente, perfil das ferramentas do pacote, bruto do setup
        MachineSettings settings = CamHandoffCode.ApplyDiameters(MachineSettings.Default with { Machine = MachineKind.Mill }, p);
        ProgramAnalysis analysis = ProgramAnalyzer.Analyze(program, Dialect.Fanuc, settings);
        Assert.Equal(0, analysis.ErrorCount);
        ToolPath path = analysis.ToolPath;
        Func<int, ToolProfile> profiles = SimulationFactory.MillProfiles(setup, analysis.ToolDiameterOf, CamHandoffCode.PackageProfiles(p));
        Assert.False(SimulationFactory.UsesVoxels(path, setup));
        HeightMap map = SimulationFactory.MillStock(s.ToStock(MachineKind.Mill), path, profiles, SimulationFactory.DesktopCells);
        var sim = new MaterialSimulator(map, path.Moves, profiles, SimulationFactory.RotatedMoveSkipper(path));
        sim.RunToEnd();
        Assert.True(sim.IsFinished);
        Assert.Empty(sim.RapidCollisions);

        // volume no fim igual ao do bruto por operação do CAM (±1%)
        CamStockTimeline cam = CamStockTimeline.Compute(job, null, bank);
        double code = VolumeOf(map), expected = cam.States[^1].Volume;
        output.WriteLine($"volume no fim: Code {code:0} mm³, CAM {expected:0} mm³ ({100 * (code - expected) / expected:+0.00;-0.00}%)");
        Assert.InRange(code, expected * 0.99, expected * 1.01);
    }
}
