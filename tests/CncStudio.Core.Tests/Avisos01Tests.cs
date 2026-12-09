using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Parsing;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>AVISOS-01: a F1 não abre com avisos falsos (G28 só informa; G00 abaixo de Z0 fora do bruto não avisa).</summary>
public class Avisos01Tests
{
    [Fact]
    public void G28SoInformaENaoContaComoAviso()
    {
        ProgramAnalysis a = ProgramAnalyzer.Analyze("G90 G54\nG91 G28 Z0\nG90\nG0 X10 Y0 Z5", Dialect.Fanuc);

        ParseDiagnostic d = Assert.Single(a.Diagnostics);
        Assert.Equal(DiagnosticSeverity.Info, d.Severity);
        Assert.Equal(2, d.LineNumber);
        Assert.Equal(0, a.WarningCount);
        Assert.Equal(0, a.ErrorCount);
        Assert.Equal(1, a.InfoCount);
    }

    [Fact]
    public void G00AbaixoDeZ0ForaDoBrutoNaoAvisa()
    {
        // bruto 100 × 100 centrado; o G00 em Z-5 anda em Y60, fora dele (fresa D10: 5 mm de folga)
        const string program = """
            (BRUTO 100 X 100 X 20 EM X-50 Y-50 Z-20)
            T1 M6 (FRESA D10)
            G0 X0 Y60 Z5
            G0 Z-5
            G0 X20
            G1 Y40 F500
            """;

        ProgramAnalysis a = ProgramAnalyzer.Analyze(program, Dialect.Fanuc);

        Assert.DoesNotContain(a.Diagnostics, d => d.Message == MachineExecutor.RapidBelowZeroMessage);
    }

    [Fact]
    public void G00AbaixoDeZ0SobreOBrutoContinuaAvisando()
    {
        const string program = """
            (BRUTO 100 X 100 X 20 EM X-50 Y-50 Z-20)
            T1 M6 (FRESA D10)
            G0 X0 Y60 Z5
            G0 Z-5
            G0 Y20
            """;

        ProgramAnalysis a = ProgramAnalyzer.Analyze(program, Dialect.Fanuc);

        ParseDiagnostic d = Assert.Single(a.Diagnostics, d => d.Message == MachineExecutor.RapidBelowZeroMessage);
        Assert.Equal(5, d.LineNumber);
    }

    [Fact]
    public void G00AbaixoDeZ0RaspandoABordaComORaioAvisa()
    {
        // Y54 com fresa D10: a borda da fresa fica em Y49, dentro do bruto (até Y50)
        const string program = """
            (BRUTO 100 X 100 X 20 EM X-50 Y-50 Z-20)
            T1 M6 (FRESA D10)
            G0 X0 Y54 Z5
            G0 Z-5
            G0 X20
            """;

        ProgramAnalysis a = ProgramAnalyzer.Analyze(program, Dialect.Fanuc);

        Assert.Single(a.Diagnostics, d => d.Message == MachineExecutor.RapidBelowZeroMessage);
    }

    [Fact]
    public void SemBrutoNoComentarioAvisaComoAntes()
    {
        ProgramAnalysis a = ProgramAnalyzer.Analyze("G0 X0 Y60 Z5\nG0 Z-5\nG0 X20", Dialect.Fanuc);

        Assert.Single(a.Diagnostics, d => d.Message == MachineExecutor.RapidBelowZeroMessage);
    }

    [Fact]
    public void F1AbreSemAvisos()
    {
        ProgramAnalysis a = ProgramAnalyzer.Analyze(F1Part.Read("F1.nc"), Dialect.Fanuc);

        Assert.Equal(0, a.ErrorCount);
        Assert.Equal(0, a.WarningCount);
        Assert.Equal(9, a.InfoCount); // os G91 G28 Z0 das trocas de ferramenta
    }
}
