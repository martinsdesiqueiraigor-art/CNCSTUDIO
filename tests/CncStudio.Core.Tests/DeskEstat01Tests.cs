using CncStudio.Core.Dialects;
using CncStudio.Core.Statistics;

namespace CncStudio.Core.Tests;

/// <summary>DESK-ESTAT-01: tempo por operação (comentários de linha inteira depois do primeiro movimento).</summary>
public class DeskEstat01Tests
{
    private const string Program =
        "(CABECALHO)\n" +                   // 1: antes da âncora (T), fora
        "(BRUTO 100 X 100)\n" +             // 2: fora
        "G90 G54\n" +                        // 3
        "(FACEAR)\n" +                       // 4: o comentário mais próximo acima do T abre a 1ª operação
        "T1 M6\n" +                          // 5
        "G1 X100 F600\n" +                   // 6: 100 mm a 600 = 10 s
        "(CANAL)\n" +                        // 7
        "G1 Y100 F1200\n" +                  // 8: 5 s
        "G4 X2\n" +                          // 9: espera 2 s
        "(SEM MOVIMENTO)\n" +                // 10
        "(RAPIDO)\n" +                       // 11
        "G0 X0\n" +                          // 12: 100 mm
        "M30\n";

    [Fact]
    public void CadaComentarioAbreUmaOperacaoComSeuTempo()
    {
        ProgramAnalysis a = ProgramAnalyzer.Analyze(Program, Dialect.Fanuc);
        var ops = OperationTimes.Compute(Program, a.ToolPath, a.Statistics.RapidRate);

        Assert.Equal(["FACEAR", "CANAL", "SEM MOVIMENTO", "RAPIDO"], ops.Select(o => o.Name));
        Assert.Equal([4, 7, 10, 11], ops.Select(o => o.Line));
        Assert.Equal(10, ops[0].Time.TotalSeconds, 1);
        Assert.Equal(7, ops[1].Time.TotalSeconds, 1); // 5 s de corte + 2 s de espera
        Assert.Equal(TimeSpan.Zero, ops[2].Time);
        Assert.Equal(100 / a.Statistics.RapidRate * 60, ops[3].Time.TotalSeconds, 1);
    }

    [Fact]
    public void SomaDasOperacoesNaoPassaDoTempoTotal()
    {
        ProgramAnalysis a = ProgramAnalyzer.Analyze(Program, Dialect.Fanuc);
        var ops = OperationTimes.Compute(Program, a.ToolPath, a.Statistics.RapidRate);

        double sum = ops.Sum(o => o.Time.TotalSeconds);
        Assert.InRange(sum, 0, a.Statistics.TotalTime.TotalSeconds + 0.01);
    }

    [Fact]
    public void SemComentarioNaoHaOperacaoESiemensUsaPontoEVirgula()
    {
        ProgramAnalysis none = ProgramAnalyzer.Analyze("G90\nG1 X10 F100\n", Dialect.Fanuc);
        Assert.Empty(OperationTimes.Compute("G90\nG1 X10 F100\n", none.ToolPath, none.Statistics.RapidRate));

        const string siemens = "G90\nG1 X1 F100\n; DESBASTE\nG1 X11 F600\n";
        ProgramAnalysis s = ProgramAnalyzer.Analyze(siemens, Dialect.Siemens);
        var ops = OperationTimes.Compute(siemens, s.ToolPath, s.Statistics.RapidRate);
        OperationStatistics op = Assert.Single(ops);
        Assert.Equal("DESBASTE", op.Name);
        Assert.Equal(1, op.Time.TotalSeconds, 1);
    }
}
