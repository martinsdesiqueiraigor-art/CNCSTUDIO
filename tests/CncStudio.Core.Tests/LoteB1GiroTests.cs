using CncStudio.Core.Cam;
using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Parsing;
using CncStudio.Core.Trajectory;

namespace CncStudio.Core.Tests;

/// <summary>CAM-LOTE-B1 (A5): no 4º eixo o Z sobe ao limite da máquina antes de cada giro; depois gira, posiciona X e Y e só então desce.</summary>
public class LoteB1GiroTests
{
    private static string Dir => Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "pecas-teste", "CUBO-AB");

    /// <summary>Perfil do cubo: centro do giro 25 mm abaixo do zero (zero no topo do bruto).</summary>
    private static MachineProfile Machine(string letter) => new()
    {
        Name = "4o eixo " + letter,
        Axes = [new RotaryAxisConfig { Letter = letter, Carrier = RotaryCarrier.Table, MinAngle = -360, MaxAngle = 360, PivotZ = -25 }],
    };

    /// <summary>O cubo: bolsão de cima e bolsão da face girada com a T2 (sem troca) e furos da face com a T7.</summary>
    private static CamJob Cube(string letter, double angle, CamDialect dialect)
    {
        CamJob job = CamJobJson.FromJson(File.ReadAllText(Path.Combine(Dir, $"CUBO-{letter}.casillas-job"))).Job!;
        job.Dialect = dialect;
        for (int i = 0; i < job.Operations.Count; i++)
        {
            if (job.Operations[i].Face is { } face)
            {
                job.Operations[i] = job.Operations[i] with { Face = face with { Angle = angle } };
            }
        }

        return job;
    }

    private static string[] Program(CamJob job, MachineProfile machine)
    {
        JobBuild b = CamJobBuilder.Build(job, machine);
        Assert.True(b.Ok, string.Join("; ", b.Errors));
        return b.Program.Replace("\r\n", "\n").Split('\n');
    }

    private static bool IsTurn(string line, string letter) => line.StartsWith("G0 " + letter, StringComparison.Ordinal) || line.StartsWith(letter, StringComparison.Ordinal) && line.Length > 1 && (char.IsDigit(line[1]) || line[1] == '-');

    /// <summary>Cada giro parado vem com o Z no limite, e o primeiro Z depois dele traz de volta a compensação de comprimento.</summary>
    private static int AssertTurnsAtLimit(string[] lines, string letter, CamDialect dialect)
    {
        bool fanuc = dialect == CamDialect.Fanuc;
        int turns = 0;
        for (int i = 0; i < lines.Length; i++)
        {
            if (!IsTurn(lines[i], letter))
            {
                continue;
            }

            turns++;
            int home = Array.FindLastIndex(lines, i, l => l == (fanuc ? "G91 G28 Z0" : "G0 G53 Z0 D0"));
            Assert.True(home >= 0, $"Linha {i + 1} ({lines[i]}): gira sem subir ao limite");
            Assert.Equal("G90", lines[home + 1]);
            // entre a subida e o giro nada desce nem anda
            Assert.DoesNotContain(lines[(home + 2)..i], l => l.StartsWith("G0 X", StringComparison.Ordinal) || l.Contains(" Z", StringComparison.Ordinal) && !l.StartsWith('(') && !l.StartsWith(';'));
            if (Array.IndexOf(lines, "M30") is var end && Array.FindIndex(lines, i + 1, l => l.StartsWith("G0 X", StringComparison.Ordinal)) is var xy && (xy < 0 || xy > end))
            {
                continue; // volta a zero do fim do programa
            }

            Assert.Equal(i + 1, xy);
            int down = Array.FindIndex(lines, i + 1, l => l.Contains('Z') && !l.StartsWith('(') && !l.StartsWith(';'));
            if (fanuc)
            {
                Assert.StartsWith("G43 H", lines[down]);
            }
            else
            {
                Assert.StartsWith("G0 Z", lines[down]);
                Assert.Contains(lines[home..down], l => l == "D1" || l.StartsWith("D1 ", StringComparison.Ordinal));
            }
        }

        return turns;
    }

    [Theory]
    [InlineData("A", -90, CamDialect.Fanuc)]
    [InlineData("A", 90, CamDialect.Fanuc)]
    [InlineData("B", -90, CamDialect.Fanuc)]
    [InlineData("B", 90, CamDialect.Fanuc)]
    [InlineData("A", -90, CamDialect.Siemens)]
    [InlineData("A", 90, CamDialect.Siemens)]
    public void Gira_so_com_o_Z_no_limite(string letter, double angle, CamDialect dialect)
    {
        MachineProfile machine = Machine(letter);
        string[] lines = Program(Cube(letter, angle, dialect), machine);
        Assert.Equal(2, AssertTurnsAtLimit(lines, letter, dialect)); // o da face (T2, sem troca) e a volta a zero

        ToolPath path = Run(lines, dialect);
        Assert.DoesNotContain(path.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal(0, letter == "A" ? path.Modals[path.Moves[^1].ModalId].Rotary.A : path.Modals[path.Moves[^1].ModalId].Rotary.B, 9);
    }

    private static ToolPath Run(string[] lines, CamDialect dialect) => MachineExecutor.Execute(
        GCodeParser.Parse(string.Join('\n', lines), dialect == CamDialect.Fanuc ? Dialect.Fanuc : Dialect.Siemens), new MachineSettings());

    [Theory]
    [InlineData(CamDialect.Fanuc)]
    [InlineData(CamDialect.Siemens)]
    public void Volta_a_zero_no_meio_tambem_sobe_antes(CamDialect dialect)
    {
        // face girada primeiro e o bolsão de cima depois, com a mesma T2: volta a A0 sem troca de ferramenta
        CamJob job = Cube("A", -90, dialect);
        (job.Operations[0], job.Operations[1]) = (job.Operations[1], job.Operations[0]);
        job.Operations.RemoveAt(2);
        string[] lines = Program(job, Machine("A"));
        Assert.Equal(3, AssertTurnsAtLimit(lines, "A", dialect)); // o da face, a volta antes do bolsão de cima e a do fim
    }

    [Fact]
    public void Mesma_face_sem_mudar_o_angulo_nao_sobe_de_novo()
    {
        CamJob job = Cube("A", -90, CamDialect.Fanuc);
        job.Operations.RemoveAt(2);
        job.Operations.Add(job.Operations[1]);
        string[] lines = Program(job, Machine("A"));
        Assert.Equal(3, lines.Count(l => l == "G91 G28 Z0")); // começo, o giro e o fim
    }

    [Theory]
    [InlineData(12.345, "A12.345")]
    [InlineData(-0.001, "A-0.001")]
    [InlineData(359.999, "A359.999")]
    public void Angulo_sai_com_tres_casas(double angle, string text) =>
        Assert.Contains("G0 " + text, Program(Cube("A", angle, CamDialect.Fanuc), Machine("A")));

    [Fact]
    public void Descida_dentro_do_bruto_depois_do_giro_e_acusada()
    {
        string[] lines = Program(Cube("A", -90, CamDialect.Fanuc), Machine("A"));
        string good = string.Join('\n', lines);
        Assert.Empty(Hits(good));

        // a mesma descida, dentro da peça girada (a face fica em Z15)
        int turn = Array.FindIndex(lines, l => IsTurn(l, "A"));
        int down = Array.FindIndex(lines, turn, l => l.StartsWith("G43 H2 Z", StringComparison.Ordinal));
        Assert.True(down > turn, "não há descida depois do giro");
        lines[down] = "G43 H2 Z5.";
        Assert.Contains(down + 1, Hits(string.Join('\n', lines)));

        static int[] Hits(string program)
        {
            var parts = CamJobValidation.Simulate(program, ProgramAnalyzer.AnalyzeTurned(program, Dialect.Fanuc,
                MachineSettings.Default with { Machine = MachineKind.Mill, StartUnknown = true }, null))!;
            parts.Simulation.RunToEnd();
            return [.. CamJobValidation.RapidLines(parts.Simulation).Order()];
        }
    }

    [Theory]
    [InlineData(CamDialect.Fanuc)]
    [InlineData(CamDialect.Siemens)]
    public void Texto_no_cilindro_gira_no_limite_so_no_comeco(CamDialect dialect)
    {
        MachineProfile m = MachineProfile.FourAxisTableA();
        CamOperation op = RotaryWrap.Engrave("TEXTO", new CamTool(3, 1, 8000, 200, 60), m, "A", RotaryWrap.TextStrokes("AB", 8), new WrapSetup(50)).Operation!;
        string[] lines = CamPost.Generate([op], new PostOptions(dialect, Machine: m)).Split('\n');
        string home = dialect == CamDialect.Fanuc ? "G91 G28 Z0" : "G0 G53 Z0 D0";
        Assert.Equal(2, lines.Count(l => l == home)); // antes do primeiro giro e no fim
        int turn = Array.FindIndex(lines, l => l.StartsWith("G0 A", StringComparison.Ordinal));
        Assert.True(turn > 0 && turn < Array.FindIndex(lines, l => l.StartsWith("G0 X", StringComparison.Ordinal)), "o primeiro giro vem antes de X e Y");
    }

    [Theory]
    [InlineData(50, 0, "Z25")]
    [InlineData(50, -25, "Z0")]
    [InlineData(30, 10.5, "Z25,5")]
    public void Texto_do_cilindro_diz_onde_fica_a_superficie(double diameter, double pivotZ, string surface)
    {
        MachineProfile m = MachineProfile.FourAxisTableA();
        m.Axes[0].PivotZ = pivotZ;
        CamOperation op = RotaryWrap.Engrave("TEXTO", new CamTool(3, 1, 8000, 200, 60), m, "A", RotaryWrap.TextStrokes("A", 8), new WrapSetup(diameter)).Operation!;
        Assert.Contains(op.Warnings, w => w.Contains($"a superfície fica em {surface} (", StringComparison.Ordinal));
        Assert.DoesNotContain(op.Warnings, w => w.Contains("menos o raio", StringComparison.Ordinal));
    }
}
