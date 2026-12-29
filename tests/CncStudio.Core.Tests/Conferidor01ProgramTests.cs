using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;

namespace CncStudio.Core.Tests;

/// <summary>CONFERIDOR-01, fatia 3: o programa lido de volta é a trajetória calculada, e a descida a prumo em material cheio.</summary>
public class Conferidor01ProgramTests
{
    private static CamJob Job(CamDialect dialect)
    {
        CamJob job = Conferidor01Jobs.Pocket(dialect);
        job.Operations.Add(Conferidor01Jobs.Spec(JobOpKind.Contour) with { ContourParams = new ContourParams(ContourSide.Outside, ControllerComp: true, LeadRadius: 6) });
        job.Operations.Add(Conferidor01Jobs.Spec(JobOpKind.Drilling) with { ContourIndices = [1, 2], Drill = new DrillSpec(DrillCycleKind.Peck, 2) });
        job.Contours.Add(Contour.Circle(new Point2(-5, 20), 5));
        job.Contours.Add(Contour.Circle(new Point2(65, 20), 5));
        return job;
    }

    /// <summary>Confere com o texto trocado depois de gerado: o erro que o pós poderia ter.</summary>
    private static PathAnswer Program(CamJob job, Func<string, string>? wrong = null)
    {
        JobBuild build = CamJobBuilder.Build(job, null, Conferidor01Jobs.Bank);
        Assert.True(build.Ok, string.Join("; ", build.Errors));
        string text = wrong?.Invoke(build.Program) ?? build.Program;
        Assert.True(wrong is null || text != build.Program);
        return PathCheck.Run(job, build with { Program = text }, null, Conferidor01Jobs.Bank, null, null)[PathQuestion.Program]!;
    }

    private static Func<string, string> Line(Func<string, bool> which, Func<string, string?> change) => text =>
    {
        List<string> lines = [.. text.Split('\n')];
        int i = lines.FindIndex(l => which(l));
        if (change(lines[i]) is { } other)
        {
            lines[i] = other;
        }
        else
        {
            lines.RemoveAt(i);
        }

        return string.Join('\n', lines);
    };

    [Theory]
    [InlineData(CamDialect.Fanuc)]
    [InlineData(CamDialect.Siemens)]
    public void Programa_certo_e_igual_a_trajetoria(CamDialect dialect) => Assert.Equal(PathState.Clear, Program(Job(dialect)).State);

    [Theory]
    [InlineData(CamDialect.Fanuc)]
    [InlineData(CamDialect.Siemens)]
    public void Erro_no_texto_e_acusado_com_a_operacao(CamDialect dialect)
    {
        static bool Cut(string l) => l.StartsWith("X55", StringComparison.Ordinal);
        static bool Arc(string l) => l.StartsWith("G3 ", StringComparison.Ordinal);
        void Accuses(int operation, Func<string, bool> which, Func<string, string?> change)
        {
            PathFinding f = Assert.Single(Program(Job(dialect), Line(which, change)).Findings);
            Assert.True(f.Grave);
            Assert.Equal(operation, f.Operation);
            Assert.NotNull(f.Line);
        }

        Accuses(0, Cut, l => l.Replace("X55", "X54", StringComparison.Ordinal)); // outro ponto
        Accuses(0, Cut, _ => null); // bloco perdido
        Accuses(0, Cut, l => "G0 " + l); // corte em rápido
        Accuses(0, Cut, l => l.Replace("F2400", "F240", StringComparison.Ordinal)); // outro avanço
        Accuses(1, Arc, l => "G2" + l[2..]); // arco para o outro lado
        Accuses(1, l => l.Contains("G41", StringComparison.Ordinal), l => l.Replace("G41", "G42", StringComparison.Ordinal)); // compensação do outro lado
        Accuses(2, l => l.StartsWith("X65", StringComparison.Ordinal), _ => null); // furo perdido
    }

    /// <summary>Broca e depois fresa no mesmo furo: o primeiro rápido depois da troca não vira movimento, e o segundo, na mesma altura, não pode ser pulado.</summary>
    [Theory]
    [InlineData(CamDialect.Fanuc)]
    [InlineData(CamDialect.Siemens)]
    public void Dois_rapidos_na_mesma_altura_depois_da_troca_nao_sao_diferenca(CamDialect dialect)
    {
        CamJob job = Conferidor01Jobs.Pocket(dialect);
        CamOperationSpec pocket = job.Operations[0];
        (double x0, double y0, double x1, double y1) = job.Contours[pocket.ContourIndex].BoundsXY();
        var middle = new Point2((x0 + x1) / 2, (y0 + y1) / 2);
        job.Contours.Add(Contour.Circle(middle, 5));
        job.Operations.Insert(0, Conferidor01Jobs.Spec(JobOpKind.Drilling) with { ContourIndices = [job.Contours.Count - 1], Drill = new DrillSpec(DrillCycleKind.Peck, 2) { TipAngle = 118, TipThrough = true }, Tool = pocket.Tool with { Number = pocket.Tool.Number + 1, Diameter = 12 } });
        job.Operations[1] = pocket with { PocketParams = pocket.PocketParams! with { Entry = PocketEntry.PreDrill, PreDrillPoint = middle } };
        Assert.Equal(PathState.Clear, Program(job).State);
    }

    /// <summary>Os trabalhos de referência, com face girada e texto no cilindro: nenhum alarme falso na leitura de volta.</summary>
    [Theory]
    [MemberData(nameof(CamJobGoldenTests.MillJobs), MemberType = typeof(CamJobGoldenTests))]
    public void Trabalhos_de_referencia_sao_iguais_a_trajetoria(string name)
    {
        string dir = Path.Combine(AppContext.BaseDirectory, "trabalhos-referencia"), profile = Path.Combine(dir, name + ".maquina.json");
        MachineProfile? machine = File.Exists(profile) ? MachineProfileJson.Parse(File.ReadAllText(profile)).Item1 : null;
        CamJob job = CamJobJson.FromJson(File.ReadAllText(Path.Combine(dir, name + ".casillas-job"))).Job!;
        PathReport report = PathCheck.Run(job, CamJobBuilder.Build(job, machine), machine, null, null, null);
        Assert.Empty(report[PathQuestion.Program]!.Findings);
        Assert.DoesNotContain(report[PathQuestion.Cut]!.Findings, f => f.Grave);
    }

    /// <summary>Furo na face girada e, depois, operação que volta o eixo a 0° e troca a ferramenta.</summary>
    [Fact]
    public void F1_lateral_e_igual_a_trajetoria_e_o_giro_fica_nao_conferido()
    {
        CamJob job = CamJobJson.FromJson(File.ReadAllText(PecasTeste.F1Part.PathOf("F1-lateral.casillas-job"))).Job!;
        MachineProfile machine = PecasTeste.F1Part.SideMachine();
        ToolBank bank = PecasTeste.F1Part.Bank();
        PathReport report = PathCheck.Run(job, CamJobBuilder.Build(job, machine, bank), machine, bank, null, PecasTeste.F1Part.Mesh);
        Assert.Empty(report[PathQuestion.Program]!.Findings);
        Assert.Equal(PathState.NotChecked, report[PathQuestion.Program]!.State);
        Assert.Equal(PathState.NotChecked, report[PathQuestion.Rotary]!.State);
        Assert.Contains("peça girada", report[PathQuestion.Cut]!.Unchecked);
    }

    [Fact]
    public void Furo_em_outra_altura_e_acusado()
    {
        PathFinding f = Assert.Single(Program(Job(CamDialect.Fanuc), Line(l => l.Contains("G83", StringComparison.Ordinal), l => l.Replace("Z-5.", "Z-6.", StringComparison.Ordinal))).Findings);
        Assert.Equal(2, f.Operation);
        Assert.EndsWith("o furo tem outra altura", f.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Contorno_que_entra_fora_do_desenho_em_bruto_cheio_desce_a_prumo_e_e_conferir()
    {
        CamJob job = Conferidor01Jobs.Empty();
        job.SetStock(new JobStock(-40, -40, 140, 120, 20), null);
        job.Operations.Add(Conferidor01Jobs.Spec(JobOpKind.Contour));
        PathFinding f = Assert.Single(Plunge(job).Findings);
        Assert.False(f.Grave);
        Assert.StartsWith("Desce 1,7 mm a prumo em material cheio (3 vezes)", f.Text, StringComparison.Ordinal);

        // com o bruto justo, a mesma entrada cai fora do material
        job.SetStock(new JobStock(-2, -2, 64, 44, 20), null);
        Assert.Equal(PathState.Clear, Plunge(job).State);
    }

    [Fact]
    public void F1_nao_desce_a_prumo_e_com_o_acabamento_em_varredura_desce_so_nele()
    {
        (CamJob job, TriangleMesh mesh) = Conferidor01PartTests.Load("F1");
        PathReport report = Conferidor01PartTests.Run(job, mesh, Conferidor01PartTests.BankOf("F1"));
        Assert.Empty(report[PathQuestion.Plunge]!.Findings);
        Assert.Equal(PathState.Clear, report[PathQuestion.Program]!.State);

        // CAM-DESBASTE-ENTRADAS-01: a F1 de antes acabava em varredura e descia a prumo (8,2 mm; com o desbaste de hoje, 3 mm)
        CamOperationSpec s = job.Operations[9];
        job.Operations[9] = s with { Surface3D = s.Surface3D! with { ZLevels = false } };
        PathFinding f = Assert.Single(Conferidor01PartTests.Run(job, mesh, Conferidor01PartTests.BankOf("F1"))[PathQuestion.Plunge]!.Findings);
        Assert.Equal((9, false, "Desce 3 mm a prumo em material cheio"), (f.Operation, f.Grave, f.Text));
    }

    private static PathAnswer Plunge(CamJob job)
    {
        JobBuild build = CamJobBuilder.Build(job, null, Conferidor01Jobs.Bank);
        Assert.True(build.Ok, string.Join("; ", build.Errors));
        return PathCheck.Run(job, build, null, Conferidor01Jobs.Bank, null, null)[PathQuestion.Plunge]!;
    }
}
