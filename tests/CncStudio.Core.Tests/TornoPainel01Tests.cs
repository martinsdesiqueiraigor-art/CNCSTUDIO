using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Geometry;
using CncStudio.Core.Panel;
using CncStudio.Core.Parsing;
using CncStudio.Core.Trajectory;

namespace CncStudio.Core.Tests;

/// <summary>TORNO-PAINEL-01: no torno, o painel mostra a rotação no diâmetro atual e o avanço como foi programado (mm/rot no G99).</summary>
public class TornoPainel01Tests
{
    private static ToolPath Run(string program, Dialect dialect = Dialect.Fanuc, MachineKind machine = MachineKind.Lathe) =>
        MachineExecutor.Execute(GCodeParser.Parse(program, dialect), new MachineSettings { Machine = machine });

    private static ControlPanelState At(ToolPath path, int moves, Point3? tool = null) => ControlPanel.At(path, moves, Dialect.Fanuc, tool)!;

    private const string Css = "G21 G18 G40 G99\nG50 S2500\nG96 S180 M03\nT0101\nG00 X52. Z2.\nG01 X40. F0.2\nX10.\nX0.\nG97 S800\nX20.\nG98 G01 X30. F150.";

    [Fact]
    public void G96MostraARotacaoDoDiametroEOAvancoPorRotacao()
    {
        ToolPath path = Run(Css);
        ControlPanelState s = At(path, 2);
        Assert.Equal(180_000 / (Math.PI * 40), s.Rpm!.Value, 3); // 1432 rpm em X40
        Assert.Equal(0.2, s.FeedPerTurn!.Value, 9);
        Assert.Equal(180, s.Spindle);                           // a velocidade de corte continua disponível
    }

    [Fact]
    public void RotacaoParaNoLimiteDoG50EAcompanhaAFerramentaNoMeioDoMovimento()
    {
        ToolPath path = Run(Css);
        Assert.Equal(2500, At(path, 3).Rpm); // X10 pediria 5730
        Assert.Equal(2500, At(path, 4).Rpm); // no centro
        Assert.Equal(180_000 / (Math.PI * 30), At(path, 2, new Point3(15, 0, 2)).Rpm!.Value, 3);
    }

    [Fact]
    public void G97MostraOSEG98MostraPorMinuto()
    {
        ToolPath path = Run(Css);
        Assert.Equal(800, At(path, 5).Rpm);
        Assert.Equal(0.2, At(path, 5).FeedPerTurn!.Value, 9);
        ControlPanelState perMinute = At(path, 6);
        Assert.Null(perMinute.FeedPerTurn);
        Assert.Equal(150, perMinute.Feed);
    }

    [Fact]
    public void RapidoNaoTemAvancoMasTemRotacao()
    {
        ControlPanelState s = At(Run(Css), 1);
        Assert.Null(s.Feed);
        Assert.Null(s.FeedPerTurn);
        Assert.NotNull(s.Rpm);
    }

    [Fact]
    public void CicloMostraOAvancoDoDesbasteEOCantoOAvancoDoPerfil()
    {
        ToolPath path = Run("G21 G18 G40 G99\nG97 S1000 M03\nT0101\nG00 X52. Z2.\nG71 U2. R0.5\nG71 P10 Q20 U0.4 W0.1 F0.25\n"
            + "N10 G00 X20.\nG01 Z-20. F0.1\nX40. ,R1.0\nZ-40.\nN20 X52.\nG70 P10 Q20\nM30");
        for (int i = 1; i <= path.Moves.Count; i++)
        {
            Move m = path.Moves[i - 1];
            double? expected = m.IsRapid ? null : m.LineNumber == 6 ? 0.25 : 0.1;
            Assert.Equal(expected, At(path, i).FeedPerTurn);
            Assert.Equal(expected, ControlPanel.FeedPerTurn(path, m));
        }
    }

    [Fact]
    public void SemSNaoHaRotacaoENaFresaNadaMuda()
    {
        ControlPanelState noSpindle = At(Run("G21 G18 G99\nT0101\nG00 X52. Z2.\nG01 X40. F0.2"), 2);
        Assert.Null(noSpindle.Rpm);
        Assert.Equal(0.2, noSpindle.FeedPerTurn!.Value, 9);

        ControlPanelState mill = At(Run("G21 G90 G95\nS1000 M03\nG01 X10 Y5 F0.2", machine: MachineKind.Mill), 1);
        Assert.Null(mill.Rpm);
        Assert.Null(mill.FeedPerTurn);
        Assert.Equal(200, mill.Feed!.Value, 6);
    }

    [Fact]
    public void PolegadaMostraPolegadaPorRotacao() =>
        Assert.Equal(0.008, At(Run("G20 G18 G99\nG97 S500 M03\nT0101\nG00 X2. Z0.1\nG01 X1. F0.008"), 2).FeedPerTurn!.Value, 9);

    [Fact]
    public void JsonLevaOsCamposDoTorno()
    {
        string json = At(Run(Css), 3).ToJson();
        Assert.Contains("\"lathe\":true", json);
        Assert.Contains("\"feedTurn\":0.2", json);
        Assert.Contains("\"rpm\":2500", json);
    }
}
