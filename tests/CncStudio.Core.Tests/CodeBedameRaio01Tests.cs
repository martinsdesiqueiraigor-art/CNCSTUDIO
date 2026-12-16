using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Geometry;
using CncStudio.Core.Scene;
using CncStudio.Core.Setup;
using CncStudio.Core.Simulation;
using Xunit;

namespace CncStudio.Core.Tests;

/// <summary>CODE-BEDAME-RAIO-01 (pedido do Igor em 14/12): bedame com raio nos cantos da frente (bedame esférico L3 R1,5).</summary>
public class CodeBedameRaio01Tests(Xunit.Abstractions.ITestOutputHelper output)
{
    private static string Plunge(string radius) => $"""
        %
        O9002 (BEDAME COM RAIO)
        (GERADO PELO CASILLAS CAM - SIMULE ANTES DE RODAR NA MAQUINA)
        G21 G18 G40 G97 G99
        G54
        (BRUTO D30 X 40 EM Z0)
        (FERRAMENTA T3 BEDAME-EXTERNO {radius}L3)
        G00 X60. Z5.
        T0303
        G96 S120 M3
        G00 X34. Z-20.
        G01 X20. F0.05
        G00 X34.
        G00 X60. Z5.
        M30
        %
        """;

    private static SetupTool Bedame(double radius, ToolKind kind = ToolKind.PartExternal) =>
        new() { Kind = kind, Number = 3, InsertWidth = 3, CornerRadius = radius };

    [Fact]
    public void FrenteRedondaVaiDeCantoACanto()
    {
        Assert.Equal([(0d, 0d), (0d, 3d)], LatheToolShape.RoundedFront(3, 0));
        IReadOnlyList<(double X, double Z)> full = LatheToolShape.RoundedFront(3, 1.5);
        Assert.Equal((1.5, 0), (Math.Round(full[0].X, 9), Math.Round(full[0].Z, 9)));
        Assert.Equal((1.5, 3), (Math.Round(full[^1].X, 9), Math.Round(full[^1].Z, 9)));
        // R = metade da largura: um semicírculo de centro (1,5; 1,5)
        Assert.All(full, p => Assert.Equal(1.5, Math.Sqrt(Math.Pow(p.X - 1.5, 2) + Math.Pow(p.Z - 1.5, 2)), 6));
        Assert.Equal(full.Count, full.Distinct().Count());
    }

    [Fact]
    public void FormaDoBedameTemOsCantosRedondosEAPontaTeoricaNaOrigem()
    {
        LatheToolShape shape = LatheToolShape.Of(Bedame(0.5));
        Assert.Equal(0, shape.Insert.Min(p => p.X), 9);       // a frente continua em X 0
        Assert.Equal(0, shape.Insert.Min(p => p.Z), 9);       // do canto do lado da placa (Z 0)
        Assert.Equal(3, shape.Insert.Max(p => p.Z), 9);       // até Z + largura
        Assert.DoesNotContain(shape.Insert, p => Math.Abs(p.X) < 1e-9 && Math.Abs(p.Z) < 1e-9); // o canto vivo virou arco
        Assert.True(shape.Insert.Count > 4);

        LatheToolShape face = LatheToolShape.Of(Bedame(1.5, ToolKind.PartFace));
        Assert.Equal(-3, face.Insert.Min(p => p.X), 9);
        Assert.Equal(0, face.Insert.Min(p => p.Z), 9);
        Assert.Contains(face.Insert, p => Math.Abs(p.X + 1.5) < 1e-9 && Math.Abs(p.Z) < 1e-9);  // fundo do semicírculo no meio

        // sem raio, igual a antes (4 cantos)
        Assert.Equal(4, LatheToolShape.Of(Bedame(0)).Insert.Count);
    }

    [Fact]
    public void RaioDoBedameVaiAteMetadeDaLargura()
    {
        Assert.Null(Bedame(1.5).Validate());
        Assert.NotNull(Bedame(1.6).Validate());
        Assert.Equal(1.5, LatheToolShape.PartingRadius(Bedame(1.5)));
        Assert.Equal(0, LatheToolShape.PartingRadius(new SetupTool { Kind = ToolKind.TurnExternal, CornerRadius = 0.8 }));
    }

    [Fact]
    public void CabecalhoLeEEscreveORaioDoBedame()
    {
        string program = Plunge("R1.5 ");
        MachiningSetup setup = SetupBinding.ProgramFirst(null, MachineKind.Lathe, program, Bounds3.Empty);
        SetupTool t3 = Assert.Single(setup.Tools, t => t.Number == 3);
        Assert.Equal(ToolKind.PartExternal, t3.Kind);
        Assert.Equal(1.5, t3.CornerRadius, 9);
        Assert.Equal(3, t3.InsertWidth, 9);

        string? note = ProgramSetupHeader.ToolNote(Bedame(1.5), MachineKind.Lathe);
        Assert.NotNull(note);
        Assert.Contains("R1.5", note);
        Assert.Contains("L3", note);
        Assert.DoesNotContain("R", ProgramSetupHeader.ToolNote(Bedame(0), MachineKind.Lathe)!.Replace("FERRAMENTA", "").Replace("BEDAME-EXTERNO", ""));
    }

    [Fact]
    public void CanalComBedameEsfericoSaiComFundoRedondo()
    {
        var (sim, bar, analysis) = CodeTorno01Tests.Simulate(Plunge("R1.5 "), withInsert: true);
        foreach (int m in sim.RapidCollisions)
        {
            output.WriteLine($"G00 no material: linha {analysis.ToolPath.Moves[m].LineNumber}");
        }

        Assert.Empty(sim.RapidCollisions);
        // canal de Z−20 (canto do lado da placa) a Z−17; fundo no Ø20 (raio 10) no meio, subindo em arco R1,5 para as paredes
        for (int i = 0; i < bar.Slices; i++)
        {
            double z = bar.SliceCenter(i), dz = Math.Abs(z + 18.5);
            if (dz > 1.45)
            {
                continue;
            }

            double expected = 11.5 - Math.Sqrt(2.25 - (dz * dz));
            output.WriteLine($"Z{z:0.###}: raio {bar.Outer[i]:0.###} (arco {expected:0.###})");
            Assert.InRange(bar.Outer[i], expected - 0.08, expected + 0.08);
        }

        // fora do canal, o Ø30 intacto
        Assert.Equal(15, bar.Outer[(int)((-16.5 - bar.MinZ) / bar.SliceLength)], 3);
        Assert.Equal(15, bar.Outer[(int)((-20.5 - bar.MinZ) / bar.SliceLength)], 3);
    }

    [Fact]
    public void SangriaAteOEixoComBedameEsfericoCortaAteOCentro()
    {
        // revisão do PR 295: o trecho que termina no eixo não varria a pastilha e, com raio, nada cortava
        var (_, bar, _) = CodeTorno01Tests.Simulate(Plunge("R1.5 ").Replace("G01 X20.", "G01 X0."), withInsert: true);
        Assert.InRange(bar.Outer[(int)((-18.5 - bar.MinZ) / bar.SliceLength)], 0, 0.06); // 0,05 = raio mínimo da barra no simulador
    }

    [Fact]
    public void BedameLargoAceitaRaioMaiorQueCincoMilimetros()
    {
        // revisão do PR 295: o limite pelo diâmetro (10 mm de fábrica no torno) recusava L12 R6
        Assert.Null(new SetupTool { Kind = ToolKind.PartExternal, Number = 3, InsertWidth = 12, CornerRadius = 6, Diameter = 10 }.Validate());
    }

    [Fact]
    public void BedameSemRaioContinuaComFundoReto()
    {
        var (_, bar, _) = CodeTorno01Tests.Simulate(Plunge(""), withInsert: true);
        Assert.Equal(10, bar.Outer[(int)((-19.9 - bar.MinZ) / bar.SliceLength)], 2);
        Assert.Equal(10, bar.Outer[(int)((-17.1 - bar.MinZ) / bar.SliceLength)], 2);
    }

    [Fact]
    public void ExemploDoBedameEsfericoSimulaSemRapidoNoMaterial()
    {
        string program = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "samples", "torno", "BEDAME_RAIO.nc"));
        var (sim, bar, analysis) = CodeTorno01Tests.Simulate(program, withInsert: true);
        Assert.Equal(0, analysis.ErrorCount);
        Assert.True(sim.IsFinished);
        Assert.Empty(sim.RapidCollisions);
        // canal redondo de Z−15 a Z−12: fundo no Ø32 no meio e Ø40 fora
        Assert.Equal(16, bar.Outer[(int)((-13.5 - bar.MinZ) / bar.SliceLength)], 1);
        Assert.True(bar.Outer[(int)((-14.9 - bar.MinZ) / bar.SliceLength)] > 16.5, "o canto do canal tem que sair redondo");
        Assert.Equal(20, bar.Outer[(int)((-10 - bar.MinZ) / bar.SliceLength)], 3);
    }

    [Fact]
    public void BedameComRaioNaoDaAvisoDeArestaDeTrasNemDeSuporte()
    {
        string program = Plunge("R1.5 ");
        MachineSettings settings = MachineSettings.Default with { Machine = MachineKind.Lathe };
        ProgramAnalysis analysis = ProgramAnalyzer.Analyze(program, Dialect.Fanuc, settings);
        MachiningSetup setup = SetupBinding.ProgramFirst(null, MachineKind.Lathe, program, analysis.ToolPath.CuttingBounds);
        MaterialSimulationParts parts = SimulationFactory.Create(analysis, setup, program);
        TurningCheckResult checks = TurningChecks.Run(analysis.ToolPath.Moves,
            () => SimulationFactory.LatheStock(parts.Stock, analysis.ToolPath), analysis.ToolDiameterOf, setup.ToolOf);
        Assert.Empty(checks.BackEdge);
        Assert.Empty(checks.Holder);
        Assert.Empty(checks.Rapids);
    }
}
