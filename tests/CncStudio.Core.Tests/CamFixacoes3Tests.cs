using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Geometry;
using CncStudio.Core.Simulation;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>CAM-FIXACOES-03: 2ª fixação em peça com "Topo da peça em Z 0" desmarcado, e troca do controle com várias fixações.</summary>
public class CamFixacoes3Tests
{
    private static readonly MachineProfile Machine = new() { Name = "Morsa", ParkY = 0 };

    /// <summary>A F1 de referência: topo em Z 0 no arquivo, zero no meio, caixa desmarcada e operações prontas.</summary>
    private static CamJob F1() => CamJobJson.FromJson(F1Part.Read("F1.casillas-job")).Job!;

    private static CamJob Block(double bottom, bool topAtZero) => new()
    {
        Name = "BLOCO", ProgramNumber = 1, WorkOffset = 54, PartHeight = 50, Zero = new JobZero(ZeroPoint.Center, ZeroLevel.Top),
        PartStep = CamJobPart.Import("C:/pecas/bloco.step", CamJobStepStockTests.BoxMesh(-40, -15, bottom, 80, 30, 50), [], topAtZero),
        StockShape = new JobStockShape(StockShapeKind.Margins) { XMinus = 2, XPlus = 2, YMinus = 2, YPlus = 2, ZTop = 2, ZBottom = 2 },
    };

    [Fact]
    public void F1_ganha_a_segunda_fixacao_sem_mexer_na_primeira()
    {
        CamJob job = F1();
        Assert.False(job.PartStep!.TopAtZero);
        Assert.Null(CamFixtures.CannotAdd(job));
        string before = CamJobJson.ToJson(job);

        CamJob next = CamFixtures.Add(job);
        Assert.Equal(before, CamJobJson.ToJson(CamFixtures.All(next)[0])); // peça, Z e operações da 1ª iguais
        CamFixtures.SetTurns(next, [ModelTurn.Flip]);
        CamFixtures.Confirm(next);
        next.WorkOffset = 55;
        next.Zero = new JobZero(ZeroPoint.Center, ZeroLevel.Top);
        next.Contours.Add(Contour.Rectangle(-5, -5, 130, 100));
        next.Operations.Add(new CamOperationSpec(JobOpKind.Facing, new CamTool(1, 16, 8000, 2400, 600) { F = 1 }, new CamLevels(30, 5, 2, 0, 2)) { ContourIndex = 0, FacingStepOverPercent = 60 });

        CamFixtureChain chain = CamFixtureChain.Compute(next, Machine, F1Part.Bank(), F1Part.Mesh);
        Assert.True(chain.Whole.Ok, string.Join("\n", chain.Whole.Errors));
        // a sobra: os lados já contornados e o bruto sem folga embaixo
        StockSolid left = CamJobStock.Check(chain.Items[1].Job).Solid!;
        Assert.Equal(40, left.SizeZ, 2);

        // a usinagem da 1ª sai linha por linha igual à do trabalho com uma fixação só
        static string[] Cuts(string program, string end) =>
            [.. program.Split('\n').SkipWhile(l => !l.StartsWith("T", StringComparison.Ordinal)).TakeWhile(l => !l.StartsWith(end, StringComparison.Ordinal)).Where(l => l.StartsWith('X') || l.StartsWith('Y') || l.StartsWith('Z') || l.StartsWith("G1", StringComparison.Ordinal) || l.StartsWith("G2", StringComparison.Ordinal) || l.StartsWith("G3", StringComparison.Ordinal))];
        string[] alone = Cuts(chain.Items[0].Build.Program, "M30");
        Assert.True(alone.Length > 1000);
        Assert.Equal(alone, Cuts(chain.Whole.Program, "M00"));
        Assert.Contains("(FIXACAO 2: GIRO X180, G55 EM X0 Y0 Z-40. DO G54)", chain.Whole.Program, StringComparison.Ordinal);

        // e o Code vira a peça no lugar certo
        ProgramAnalysis analysis = ProgramAnalyzer.Analyze(chain.Whole.Program, Dialect.Fanuc, MachineSettings.Default with { Machine = MachineKind.Mill, StartUnknown = true });
        Assert.Equal(2, analysis.ToolPath.Fixtures.Count);
        Assert.Null(analysis.ToolPath.Fixtures[1].Doubt);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Fixacao_nova_nasce_com_o_canto_na_origem_e_o_topo_em_z0(bool turn)
    {
        CamJob next = CamFixtures.Add(Block(-50, false));
        if (turn)
        {
            CamFixtures.SetTurns(next, []); // "voltar à posição da anterior" cai no mesmo lugar
        }

        StepStockSummary p = next.PartStep!.Summary;
        Assert.True(next.PartStep.TopAtZero);
        Assert.Equal((0, 0, 0), (p.MinX, p.MinY, p.MaxZ));
        Assert.Equal(-40, CamFixtures.All(next)[0].PartStep!.Summary.MinX); // a 1ª fica onde estava
    }

    [Fact]
    public void Topo_fora_de_z0_continua_sem_fixacao_nova()
    {
        // arquivo com a base em Z 0: o bruto e os Z das operações contam a partir do topo, e a peça está 50 mm acima
        CamJob job = Block(0, false);
        Assert.Contains("Marque antes", CamFixtures.CannotAdd(job), StringComparison.Ordinal);
        job.Contours.Add(Contour.Rectangle(0, 0, 10, 10)); // já não dá para marcar: a caixa está travada
        Assert.Contains("trabalho novo", CamFixtures.CannotAdd(job), StringComparison.Ordinal);
        Assert.Null(CamFixtures.CannotAdd(Block(0, true)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Trocar_para_siemens_limpa_o_g58_e_o_g59_de_todas_as_fixacoes(int open)
    {
        CamJob job = Block(-50, true);
        foreach (int g in new[] { 58, 59 })
        {
            job = CamFixtures.Add(job);
            job.WorkOffset = g;
        }

        job = CamFixtures.Open(job, open);
        CamJobProgram.SetDialect(job, CamDialect.Siemens);
        Assert.Equal([54, null, null], CamFixtures.All(job).Select(j => j.WorkOffset));
        Assert.All(CamFixtures.All(job), j => Assert.Equal(CamDialect.Siemens, j.Dialect));
        Assert.Equal(open, CamFixtures.Index(job));
        IReadOnlyList<string> errors = CamFixtureChain.Compute(job, Machine, null, null).Whole.Errors;
        Assert.Contains(errors, e => e == $"Fixação 2: {CamJobProgram.WorkOffsetMissing}");
        Assert.Contains(errors, e => e == $"Fixação 3: {CamJobProgram.WorkOffsetMissing}");

        // de volta ao Fanuc, nada volta sozinho e o que valia continua
        CamJobProgram.SetDialect(job, CamDialect.Fanuc);
        Assert.Equal([54, null, null], CamFixtures.All(job).Select(j => j.WorkOffset));
    }

    [Fact]
    public void Trabalho_siemens_com_g58_aberto_do_disco_trava_em_qualquer_fixacao()
    {
        CamJob job = CamFixtures.Add(Block(-50, true));
        job.WorkOffset = 58;
        job.Dialect = CamDialect.Siemens;
        job = CamJobJson.FromJson(CamJobJson.ToJson(job)).Job!;
        for (int open = 0; open < 2; open++)
        {
            job = CamFixtures.Open(job, open);
            CamFixtureChain chain = CamFixtureChain.Compute(job, Machine, null, null);
            Assert.Contains(chain.Whole.Errors, e => e.StartsWith("Fixação 2: G58 não serve no Siemens", StringComparison.Ordinal));
            Assert.DoesNotContain(CamFixtureChain.WarningsOf(job, chain.Items[1], 1, Machine), w => w.Full.Contains("sai como antes", StringComparison.Ordinal));
        }

        // aberta, ela trava também sozinha (um programa por fixação, Enviar ao Code)
        Assert.Contains(CamJobProgram.Problems(job), CamJobProgram.IsProgramProblem);
        job.Dialect = CamDialect.Fanuc;
        Assert.Empty(CamJobProgram.Problems(CamFixtures.Open(job, 1)).Where(p => p.Contains("G58", StringComparison.Ordinal)));
    }

    [Fact]
    public void Trocar_para_siemens_limpa_o_g58_dos_lados_do_4o_eixo()
    {
        CamJob job = Block(-50, true);
        job.SideZeros = true;
        job.Sides = [new JobSide("A", 57, 90, ZeroPoint.Center), new JobSide("A", 58, 180, ZeroPoint.Center)];
        CamJobProgram.SetDialect(job, CamDialect.Siemens);
        Assert.Equal([57, null], job.Sides.Select(s => s.WorkOffset));
        Assert.Contains(CamJobSides.Problems(job), p => p.Contains("falta o G5x", StringComparison.Ordinal));

        // aberto do disco com G58 num lado: o lado já travava
        job.Sides = [new JobSide("A", 58, 90, ZeroPoint.Center)];
        Assert.Contains(CamJobSides.Problems(job), p => p.Contains("G58 não serve no Siemens", StringComparison.Ordinal));
    }
}
