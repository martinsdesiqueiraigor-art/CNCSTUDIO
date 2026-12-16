using CncStudio.Core.Editing;
using System.Linq;
using Xunit;

namespace CncStudio.Core.Tests;

/// <summary>LINHA-SIM-01: a simulação vai ao fim da linha do cursor.</summary>
public class LinhaSim01Tests
{
    // Passos: linha 3, 4, ciclo da linha 6 com 3 passes, linha 8
    private static readonly int[] Steps = [3, 4, 6, 6, 6, 8];

    [Fact]
    public void LinhaComMovimentoVaiAoFimDela()
    {
        Assert.Equal(1, LineStep.StepsForLine(Steps, 3));
        Assert.Equal(2, LineStep.StepsForLine(Steps, 4));
    }

    [Fact]
    public void CicloVaiAoUltimoPasse() => Assert.Equal(5, LineStep.StepsForLine(Steps, 6));

    [Fact]
    public void LinhaSemMovimentoFicaNoPassoAnterior()
    {
        Assert.Equal(2, LineStep.StepsForLine(Steps, 5));
        Assert.Equal(5, LineStep.StepsForLine(Steps, 7));
    }

    [Fact]
    public void AntesDoPrimeiroMovimentoFicaNoInicio()
    {
        Assert.Equal(0, LineStep.StepsForLine(Steps, 1));
        Assert.Equal(0, LineStep.StepsForLine(Steps, 2));
    }

    [Fact]
    public void DepoisDoUltimoMovimentoFicaCompleta() => Assert.Equal(6, LineStep.StepsForLine(Steps, 20));

    [Fact]
    public void SemPassosFicaNoInicio() => Assert.Equal(0, LineStep.StepsForLine([], 5));

    [Fact]
    public void SubRotinaChamadaDuasVezesUsaAPrimeira()
    {
        // linha 2 chama a sub-rotina (linhas 10-11) duas vezes, depois linha 3
        int[] steps = [10, 11, 10, 11, 3];
        Assert.Equal(1, LineStep.StepsForLine(steps, 10));
        Assert.Equal(2, LineStep.StepsForLine(steps, 11));
        Assert.Equal(5, LineStep.StepsForLine(steps, 3));
    }

    [Fact]
    public void ProgramaRealDeTornoComCiclo()
    {
        const string program = "O0001\nG21 G18 G40\nT0101\nG0 X50 Z2\nG71 U1 R0.5\nG71 P10 Q20 U0.2 W0.1 F0.2\nN10 G0 X20\nG1 Z-20\nN20 X50\nG0 X100 Z100\nM30\n";
        var analysis = ProgramAnalyzer.Analyze(program, CncStudio.Core.Dialects.Dialect.Fanuc, CncStudio.Core.Execution.MachineSettings.Default with { Machine = CncStudio.Core.Execution.MachineKind.Lathe });
        var moves = analysis.ToolPath.Moves;
        var lines = new List<int>();
        for (int i = 0; i < moves.Count; i++)
        {
            // como o BuildSteps do Code web: fim da linha ou rápido depois de corte (novo passe)
            if (i == moves.Count - 1 || moves[i + 1].LineNumber != moves[i].LineNumber || (!moves[i].IsRapid && moves[i + 1].IsRapid))
            {
                lines.Add(moves[i].LineNumber);
            }
        }

        Assert.True(lines.Count(l => l == 6) > 1); // G71 gera vários passes na linha 6
        int steps = LineStep.StepsForLine(lines, 6);
        Assert.True(steps > 0);
        Assert.Equal(6, lines[steps - 1]);
        Assert.NotEqual(6, steps < lines.Count ? lines[steps] : -1);
        // comentário/M30 depois do último movimento: completa
        Assert.Equal(lines.Count, LineStep.StepsForLine(lines, 11));
    }
}
