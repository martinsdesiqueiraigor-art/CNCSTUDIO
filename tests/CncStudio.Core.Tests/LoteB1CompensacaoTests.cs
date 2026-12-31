using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Parsing;
using CncStudio.Core.Trajectory;

namespace CncStudio.Core.Tests;

/// <summary>CAM-LOTE-B1 (B5 e B6): troca de lado sem G40 é erro na linha; rasgo ou degrau menor do que a fresa permite é aviso.</summary>
public class LoteB1CompensacaoTests
{
    private static ToolPath Run(string program, Dialect dialect = Dialect.Fanuc, double diameter = 10) =>
        MachineExecutor.Execute(GCodeParser.Parse(program, dialect), new MachineSettings { ToolDiameterOf = _ => diameter });

    private const string Head = "G21 G17 G90 G94\nT1 M6\nS1000 M3\nG0 X0 Y0 Z5\nG1 Z-1 F100\n";

    [Theory]
    [InlineData("G41", "G42", Dialect.Fanuc, 10)]
    [InlineData("G42", "G41", Dialect.Fanuc, 10)]
    [InlineData("G41", "G42", Dialect.Siemens, 10)]
    [InlineData("G41", "G42", Dialect.Fanuc, 0)] // sem o diâmetro da ferramenta também
    public void Troca_de_lado_sem_G40_e_erro_na_linha(string first, string second, Dialect dialect, double diameter)
    {
        ToolPath path = Run(Head + $"G1 {first} D1 X20 Y50 F200\nX40\n{second} X60\nX80\nG40 X100 Y80\nM30\n", dialect, diameter);
        ParseDiagnostic error = Assert.Single(path.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal(8, error.LineNumber);
        Assert.Contains($"{first} para {second} sem G40", error.Message);
    }

    [Fact]
    public void Depois_da_troca_o_desenho_usa_o_lado_novo()
    {
        ToolPath path = Run(Head + "G1 G41 D1 X20 Y50 F200\nX40\nG42 X60\nX80\nG40 X100 Y80\nM30\n");
        Assert.Equal(55, path.Moves.Last(m => m.LineNumber == 7).End.Y, 6);
        Assert.Equal(45, path.Moves.Last(m => m.LineNumber == 9).End.Y, 6);
        for (int i = 1; i < path.Moves.Count; i++)
        {
            Assert.Equal(path.Moves[i - 1].End.X, path.Moves[i].Start.X, 6);
            Assert.Equal(path.Moves[i - 1].End.Y, path.Moves[i].Start.Y, 6);
        }
    }

    [Fact]
    public void Com_G40_no_meio_nao_acusa() =>
        Assert.DoesNotContain(Run(Head + "G1 G41 D1 X20 Y50 F200\nX40\nG40 X50 Y60\nG42 D1 X60 Y50\nX80\nG40 X100 Y80\nM30\n").Diagnostics, d => d.Severity == DiagnosticSeverity.Error);

    private static int[] Interference(string contour, double diameter = 10) =>
        [.. Run(Head + contour + "M30\n", diameter: diameter).Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Warning && d.Message.Contains("não cabe", StringComparison.Ordinal)).Select(d => d.LineNumber)];

    /// <summary>Rasgo aberto em cima, contornado por dentro: desce, fundo com a largura dada, sobe.</summary>
    private static string Slot(double width) => FormattableString.Invariant($"G1 G41 D1 X20 Y0 F200\nY-30\nX{20 + width}\nY0\nG40 X60 Y20\n");

    [Theory]
    [InlineData(6, true)]
    [InlineData(9.9, true)]
    [InlineData(10, false)] // justo na medida da fresa
    [InlineData(12, false)]
    public void Rasgo_mais_estreito_que_a_fresa(double width, bool warns) => Assert.Equal(warns ? [8] : [], Interference(Slot(width)));

    /// <summary>Reta, degrau que sobe para o lado da fresa e reta de novo.</summary>
    private static string Step(double height) => FormattableString.Invariant($"G1 G41 D1 X20 Y0 F200\nX50\nY{height}\nX90\nG40 X100 Y40\n");

    [Theory]
    [InlineData(2, true)]
    [InlineData(4.9, true)]
    [InlineData(5, false)]
    [InlineData(8, false)]
    [InlineData(-2, true)] // degrau que desce: a fresa não chega ao pé dele
    [InlineData(-8, false)]
    public void Degrau_menor_que_o_raio(double height, bool warns) => Assert.Equal(warns ? [8] : [], Interference(Step(height)));

    [Fact]
    public void Contorno_fechado_normal_nao_acusa()
    {
        // retângulo por fora e por dentro, com cantos arredondados maiores que a fresa
        Assert.Empty(Interference("G1 G42 D1 X20 Y0 F200\nX60\nG3 X70 Y10 I0 J10\nG1 Y40\nG3 X60 Y50 I-10 J0\nG1 X20\nG3 X10 Y40 I0 J-10\nG1 Y10\nG3 X20 Y0 I10 J0\nG40 G1 X20 Y-20\n"));
        Assert.Empty(Interference("G1 G41 D1 X20 Y0 F200\nX60\nG3 X70 Y10 I0 J10\nG1 Y40\nG3 X60 Y50 I-10 J0\nG1 X20\nG3 X10 Y40 I0 J-10\nG1 Y10\nG3 X20 Y0 I10 J0\nG40 G1 X30 Y20\n"));
    }
}
