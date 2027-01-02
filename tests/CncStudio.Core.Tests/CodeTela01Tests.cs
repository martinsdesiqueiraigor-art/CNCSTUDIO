using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Geometry;
using CncStudio.Core.Panel;
using CncStudio.Core.Parsing;
using CncStudio.Core.Trajectory;

namespace CncStudio.Core.Tests;

/// <summary>CODE-TELA-01: o painel Posição acompanha a ferramenta no meio do movimento.</summary>
public class CodeTela01Tests
{
    private static string Text(ControlPanelState s) =>
        string.Join(" ", s.Axes.Select(a => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{a.Name}{a.Position:0.###}/{a.DistanceToGo:0.###}")));

    private static ToolPath Build(string program, MachineSettings? settings = null) =>
        MachineExecutor.Execute(GCodeParser.Parse(program, Dialect.Fanuc), settings ?? new MachineSettings());

    [Fact]
    public void No_meio_do_movimento_mostra_a_ferramenta_e_o_que_falta()
    {
        var settings = new MachineSettings { WorkOffsets = new Dictionary<int, Point3> { [54] = new(100, 50, 0) } };
        ToolPath path = Build("G54 G90\nG01 X10 Y20 Z-5 F200\nG01 X30 F800", settings);
        ControlPanelState s = ControlPanel.At(path, 1, Dialect.Fanuc, new Point3(114, 70, -5))!;
        Assert.Equal("X14/16 Y20/0 Z-5/0", Text(s));
        Assert.Equal(3, s.Line);
        Assert.Equal(800, s.Feed);
    }

    [Fact]
    public void No_primeiro_movimento_tambem()
    {
        ToolPath path = Build("G01 X10 F200");
        ControlPanelState s = ControlPanel.At(path, 0, Dialect.Fanuc, new Point3(4, 0, 0))!;
        Assert.Equal("X4/6 Y0/0 Z0/0", Text(s));
        Assert.Equal(1, s.Line);
        Assert.Equal(200, s.Feed);
    }

    [Fact]
    public void Parada_na_ponta_e_igual_a_antes()
    {
        ToolPath path = Build("G01 X10 F200\nG02 X20 Y10 R10\nG00 Z5");
        for (int i = 0; i <= path.Moves.Count; i++)
        {
            Point3 at = i == 0 ? path.Moves[0].Start : path.Moves[i - 1].End;
            Assert.Equal(ControlPanel.At(path, i, Dialect.Fanuc)!.ToJson(), ControlPanel.At(path, i, Dialect.Fanuc, at)!.ToJson());
        }
    }

    [Fact]
    public void Torno_mostra_o_diametro_ao_vivo()
    {
        ToolPath path = Build("G00 X40 Z2\nG01 Z-20 F0.2", new MachineSettings { Machine = MachineKind.Lathe });
        Move cut = path.Moves[1];
        ControlPanelState s = ControlPanel.At(path, 1, Dialect.Fanuc, new Point3(cut.Start.X, cut.Start.Y, -8))!;
        Assert.Equal("X40/0 Z-8/-12", Text(s));
    }

    [Fact]
    public void O_angulo_do_4o_eixo_acompanha()
    {
        ToolPath path = Build("G01 X0 Y0 Z10 F200\nG01 X20 A90");
        int k = path.Moves.Count - 1;
        ControlPanelState s = ControlPanel.At(path, k, Dialect.Fanuc, new Point3(5, 0, 10))!;
        Assert.Equal("X5/15 Y0/0 Z10/0 A22.5/67.5 B0/0", Text(s));
    }
}
