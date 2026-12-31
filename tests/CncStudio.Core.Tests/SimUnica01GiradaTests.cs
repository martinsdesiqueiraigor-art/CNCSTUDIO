using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Simulation;

namespace CncStudio.Core.Tests;

/// <summary>SIM-UNICA-01, fatia 3: G00 que tira material é acusado também com a peça girada.</summary>
public class SimUnica01GiradaTests
{
    // Com B90 a lateral do bloco fica em cima, em Z25 (centro em Z-25 mais 50 mm)
    private const string Header = "(4O EIXO B NA MESA CENTRO X0 Z-25)\n(BRUTO 100 X 60 X 40 EM X-50 Y-30 Z-40)\nG21 G90 G54 G17\nT1 M6 (FRESA D10)\nS3000 M3\nG0 X0 Y0 Z80.\n";

    private static IMaterialSimulation Create(string program)
    {
        ProgramAnalysis analysis = ProgramAnalyzer.AnalyzeTurned(program, Dialect.Fanuc, MachineSettings.Default, null);
        IMaterialSimulation sim = SimulationFactory.Create(analysis, null, program).Simulation;
        Assert.IsType<VoxelSimulator>(sim);
        return sim;
    }

    private static string[] Hits(IMaterialSimulation sim, string program) =>
        [.. sim.RapidCollisions.Select(m => program.Split('\n')[sim.RapidCollisionLine(m) - 1]).Distinct()];

    private static string[] HitLines(string program)
    {
        IMaterialSimulation sim = Create(program);
        sim.RunToEnd();
        return Hits(sim, program);
    }

    [Theory]
    [InlineData("G0 B90.\nG0 Z27.\nG1 Z20. F200.\nG0 Z80.\nG0 B0.\n")] // aproximação fora da peça
    [InlineData("G0 B90.\nG0 Z27.\nG1 Z-20. F200.\nG0 Z80.\nG0 B0.\n")] // furo mais fundo que 25 mm: a volta não bate
    [InlineData("G0 B90.\nG0 Z15.\nG0 Z80.\nG0 B0.\n", "G0 Z15.")] // descida em G00 dentro da face girada
    [InlineData("G0 Z5.\nG0 B90.\nG0 Z80.\n", "G0 B90.")] // a mesa gira com a ferramenta baixa: o canto passa por ela
    [InlineData("G0 B90.\nG0 Z27.\nG1 Z20. F200.\nG0 X30.\nG0 Z80.\n", "G0 X30.")] // arrasto em G00
    public void G00_no_material_com_a_peca_girada_acusa_a_linha(string cuts, params string[] expected) =>
        Assert.Equal(expected, HitLines(Header + cuts + "M30\n"));

    [Fact]
    public void Primeira_descida_depois_do_G28_e_conferida_e_o_giro_la_em_cima_nao_acusa()
    {
        // depois do G28 o programa não diz a altura: o giro não é conferido no Z5 velho, mas a descida seguinte é
        static string Program(string z) => Header + "G0 Z5.\nG91 G28 Z0.\nG90 G0 B90.\nG0 X0 Y0\nG43 H1 Z" + z + "\nG1 Z10. F200.\nG91 G28 Z0.\nG90 G0 B0.\nM30\n";
        Assert.Empty(HitLines(Program("27.")));
        Assert.Equal(["G43 H1 Z15."], HitLines(Program("15.")));
    }

    [Fact]
    public void Bruto_redondo_deitado_tambem_acusa()
    {
        const string round = "(4O EIXO A NA MESA CENTRO Y0 Z0)\n(BRUTO D40 X 100 EIXO X EM X0 Y0 Z0)\nG21 G90 G54 G17\nT1 M6 (FRESA D6)\nG0 X50. Y0 Z60.\nG0 A90.\nG0 Z22.\nG1 Z18. F200.\nG1 A180.\nG0 Z60.\n";
        var stock = new CncStudio.Core.Setup.MachiningSetup
        {
            Stock = new() { Kind = CncStudio.Core.Setup.SetupStockKind.Round, Axis = CncStudio.Core.Setup.SetupAxis.X, X = 0, Y = 0, Z = 0, Height = 100, Diameter = 40 },
        };
        string[] Run(string program)
        {
            IMaterialSimulation sim = SimulationFactory.Create(ProgramAnalyzer.AnalyzeTurned(program, Dialect.Fanuc, MachineSettings.Default, null), stock, program).Simulation;
            Assert.IsType<VoxelSimulator>(sim);
            sim.RunToEnd();
            return Hits(sim, program);
        }

        Assert.Empty(Run(round));
        Assert.Equal(["G0 A180."], Run(round.Replace("G1 A180.", "G0 A180.", StringComparison.Ordinal)));
    }

    [Fact]
    public void Voltar_e_avancar_mantem_os_mesmos_avisos()
    {
        string passes = string.Concat(Enumerable.Range(0, 120).Select(i => $"G0 Y{(i % 20) - 10}.\nG1 Z{26 - (i * 0.1):0.0} F200.\nG0 Z27.\n"));
        string program = (Header + "G0 B90.\nG0 Z27.\n" + passes + "G0 Z5.\nG0 Z80.\nG0 B0.\nM30\n").Replace(',', '.');
        IMaterialSimulation sim = Create(program);
        sim.RunToEnd();
        int[] all = [.. sim.RapidCollisions];
        Assert.Equal(["G0 Z5."], Hits(sim, program));

        sim.RunToMove(all[0]);
        Assert.Empty(sim.RapidCollisions); // antes da batida
        sim.RunToMove(all[0] + 1);
        Assert.Equal(all, sim.RapidCollisions);
        sim.RunToMove(3);
        Assert.Empty(sim.RapidCollisions);
        sim.RunToEnd();
        Assert.Equal(all, sim.RapidCollisions);

        sim.Reset();
        while (!sim.IsFinished)
        {
            sim.Advance(1.7); // em fatias, uma batida por movimento
        }

        Assert.Equal(all, sim.RapidCollisions);
    }
}
