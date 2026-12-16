using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Parsing;
using CncStudio.Core.Trajectory;

namespace CncStudio.Core.Tests;

/// <summary>CODE-ROSCA-02: passo da rosca no movimento, corte em V e avisos do suporte de rosca.</summary>
public class CodeRosca02Tests
{
    private static readonly MachineSettings Lathe = new() { Machine = MachineKind.Lathe };

    private static ToolPath Run(string program, Dialect dialect = Dialect.Fanuc) =>
        MachineExecutor.Execute(GCodeParser.Parse(program, dialect), Lathe);

    // ───────── S1: passo no movimento ─────────

    [Theory]
    [InlineData("G97 S800\nG00 X34 Z5\nG76 P020060 Q50 R0.05\nG76 X28.16 Z-21.5 P920 Q322 F1.5", 4)]
    [InlineData("G97 S800\nG00 X34 Z5\nG92 X29 Z-20 F1.5", 3)]
    [InlineData("G97 S800\nG00 X29 Z5\nG32 Z-20 F1.5", 3)]
    public void PasseDeRoscaGuardaOPassoFanuc(string program, int line)
    {
        ToolPath path = Run(program);
        var threads = path.Moves.Where(m => m.LineNumber == line && m.Motion == MotionMode.Linear).ToList();
        Assert.NotEmpty(threads);
        Assert.All(threads, m => Assert.Equal(1.5, m.Lead, 9));
        Assert.All(path.Moves.Where(m => m.IsRapid), m => Assert.Equal(0, m.Lead));
    }

    [Theory]
    [InlineData("G97 S600\nG0 X19 Z5\nG33 Z-20 K1.5", 3)]
    [InlineData("G95 G97 S800\nG0 X24 Z5\nCYCLE97(1.5, , 0, -18, 20, 20, 3, 2, 0.92, 0.05, 30, 0, 6, 1, 3, 1)", 3)]
    public void PasseDeRoscaGuardaOPassoSiemens(string program, int line)
    {
        ToolPath path = Run(program, Dialect.Siemens);
        var threads = path.Moves.Where(m => m.LineNumber == line && m.Motion == MotionMode.Linear).ToList();
        Assert.NotEmpty(threads);
        Assert.All(threads, m => Assert.Equal(1.5, m.Lead, 9));
    }

    [Fact]
    public void TorneamentoNaoTemPasso()
    {
        ToolPath path = Run("G97 S800\nG00 X30 Z2\nG01 Z-20 F0.2\nG01 X34");
        Assert.All(path.Moves, m => Assert.Equal(0, m.Lead));
    }
}
