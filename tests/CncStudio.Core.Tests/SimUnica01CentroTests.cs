using CncStudio.Core.Cam;
using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Parsing;
using CncStudio.Core.Scene;

namespace CncStudio.Core.Tests;

/// <summary>SIM-UNICA-01, fatia 2: o centro do 4º eixo sai do programa, do perfil ou é suposto, sempre dito.</summary>
public class SimUnica01CentroTests
{
    private const string Turned = "%\nO1\n(BRUTO 100 X 60 X 40 EM X-50 Y-30 Z-40)\nG21 G90 G54 G17\nT1 M6 (FRESA D10)\nS3000 M3\nG0 X0 Y0 Z80.\nG0 B90.\nG1 Z20. F200.\nG0 Z80.\nG0 B0.\nM30\n%\n";

    private static string With(string note) => Turned.Replace("(BRUTO", $"({note})\n(BRUTO", StringComparison.Ordinal);

    private static MachineProfile Table(string letter, double z, bool reversed = false, RotaryCarrier carrier = RotaryCarrier.Table) => new()
    {
        Name = "Mesa",
        Axes = [new RotaryAxisConfig { Letter = letter, Carrier = carrier, MinAngle = -360, MaxAngle = 360, PivotZ = z, Reversed = reversed }],
    };

    private static ProgramAnalysis Analyze(string program, MachineProfile? profile) => ProgramAnalyzer.AnalyzeTurned(program, Dialect.Fanuc, MachineSettings.Default, profile);

    [Fact]
    public void O_programa_vale_mais_que_o_perfil_e_a_diferenca_aparece()
    {
        string program = With("4O EIXO B NA MESA CENTRO X0 Z-25");
        ProgramAnalysis alone = Analyze(program, null);
        Assert.Equal((RotaryCenterSource.Program, -25d, null, null), (alone.Rotary.Source, alone.Rotary.Frame!.BZ, alone.Rotary.Doubt, alone.Rotary.Warning));
        Assert.Null(Analyze(program, Table("B", -25)).Rotary.Doubt);

        ProgramAnalysis other = Analyze(program, Table("B", -30));
        Assert.Equal((RotaryCenterSource.Program, -25d), (other.Rotary.Source, other.ToolPath.PartFrame!.BZ));
        ParseDiagnostic warning = Assert.Single(other.Diagnostics, d => d.Message.Contains("Confira antes de rodar", StringComparison.Ordinal));
        Assert.Equal((DiagnosticSeverity.Warning, "4º eixo: o programa usa o eixo B com centro X0 Z-25 e o perfil \"Mesa\" usa X0 Z-30. Confira antes de rodar."), (warning.Severity, warning.Message));
        Assert.Equal("G0 B90.", program.Split('\n')[warning.LineNumber - 1]);
        Assert.NotNull(other.Rotary.Doubt);
        Assert.Contains("sentido invertido", Analyze(program, Table("B", -25, reversed: true)).Rotary.Warning);
        Assert.Contains("cabeçote", Analyze(program, Table("B", -25, carrier: RotaryCarrier.Head)).Rotary.Warning);
    }

    [Fact]
    public void Sem_a_linha_vale_o_perfil_e_sem_os_dois_o_centro_e_suposto()
    {
        ProgramAnalysis profile = Analyze(Turned, Table("B", -30));
        Assert.Equal((RotaryCenterSource.Profile, -30d, null), (profile.Rotary.Source, profile.Rotary.Frame!.BZ, profile.Rotary.Doubt));

        foreach (ProgramAnalysis a in new[] { Analyze(Turned, null), Analyze(Turned, Table("A", -30)) })
        {
            Assert.Equal((RotaryCenterSource.Supposed, 0d), (a.Rotary.Source, a.ToolPath.PartFrame!.BZ));
            Assert.NotNull(a.Rotary.Doubt);
            Assert.Contains(a.Diagnostics, d => d.Message == RotaryProgramHeader.SupposedText);
        }
    }

    [Fact]
    public void Eixo_no_cabecote_ou_C_sozinho_nao_e_simulado_e_diz_que_nao_foi()
    {
        ProgramAnalysis head = Analyze(Turned, Table("B", 0, carrier: RotaryCarrier.Head));
        ProgramAnalysis c = Analyze(Turned.Replace("B90.", "C90.").Replace("B0.", "C0."), null);
        foreach (ProgramAnalysis a in new[] { head, c })
        {
            Assert.Equal(RotaryCenterSource.Unknown, a.Rotary.Source);
            Assert.Null(a.ToolPath.PartFrame);
            Assert.NotNull(a.Rotary.Doubt);
            Assert.Contains(a.Diagnostics, d => d.Message.Contains("não é simulado nem conferido", StringComparison.Ordinal));
            Assert.DoesNotContain(a.Diagnostics, d => d.Message.Contains("é simulado em voxels", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void Programa_sem_giro_nao_ganha_aviso()
    {
        ProgramAnalysis a = Analyze(Turned.Replace("G0 B90.\n", "").Replace("G0 B0.\n", ""), Table("B", -30));
        Assert.Equal((RotaryCenterSource.NotTurned, null, null), (a.Rotary.Source, a.Rotary.Doubt, a.Rotary.Warning));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Tres_mais_dois_leva_uma_linha_por_eixo(bool fanuc)
    {
        string text = RotaryProgramHeader.Insert(RotaryProgramHeader.Insert(Turned, RotaryProgramHeader.Note("C", 3, -4, true), fanuc), RotaryProgramHeader.Note("A", 1, -30, false), fanuc);
        RotaryPartFrame f = RotaryProgramHeader.Read(text)!;
        Assert.Equal((true, false, true), (f.HasA, f.HasB, f.HasC));
        Assert.Equal((1d, -30d, false, 3d, -4d, true), (f.AY, f.AZ, f.AReversed, f.CX, f.CY, f.CReversed));
        Assert.Null(RotaryProgramHeader.Read("(4O EIXO C NA MESA CENTRO X0 Z0)"));
    }

    [Theory]
    [InlineData("fresa-3mais2", "A C")]
    [InlineData("fresa-texto-cilindro", "A")]
    public void O_CAM_escreve_o_centro_do_perfil(string name, string letters)
    {
        string Read(string end) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "trabalhos-referencia", name + end));
        MachineProfile machine = MachineProfileJson.Parse(Read(".maquina.json")).Profile!;
        CamJob job = CamJobJson.FromJson(Read(".casillas-job")).Job!;
        string program = CamJobBuilder.Build(job, machine).Program;
        RotaryPartFrame written = RotaryProgramHeader.Read(program)!, profile = RotaryPartFrame.From(machine)!;
        Assert.Equal(letters, string.Join(' ', new[] { written.HasA ? "A" : "", written.HasB ? "B" : "", written.HasC ? "C" : "" }.Where(l => l.Length > 0)));
        ProgramAnalysis a = ProgramAnalyzer.AnalyzeTurned(program, job.Dialect == CamDialect.Siemens ? Dialect.Siemens : Dialect.Fanuc, MachineSettings.Default, machine);
        Assert.Equal((RotaryCenterSource.Program, null), (a.Rotary.Source, a.Rotary.Doubt));
        Assert.Equal((profile.AY, profile.AZ, profile.AReversed), (written.AY, written.AZ, written.AReversed));

        // sem operação girada não sai a linha
        job.Operations.RemoveAll(o => o.Face is not null || o.Kind == JobOpKind.WrapText);
        Assert.DoesNotContain("4O EIXO", CamJobBuilder.Build(job, machine).Program, StringComparison.Ordinal);
    }
}
