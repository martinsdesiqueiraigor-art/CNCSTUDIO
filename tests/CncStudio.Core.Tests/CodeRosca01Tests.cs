using CncStudio.Core.Cam;
using CncStudio.Core.Execution;
using CncStudio.Core.Geometry;
using CncStudio.Core.Rendering;
using CncStudio.Core.Scene;
using CncStudio.Core.Setup;
using CncStudio.Core.Tests.PecasTeste;
using Xunit;

namespace CncStudio.Core.Tests;

/// <summary>
/// CODE-ROSCA-01 (Igor, 16/12, imagem v3 aprovada): ferramenta de rosca externa (SER) e interna (barra SNR) com a forma real:
/// pastilha triangular com dente de 60° no canto, suporte pelas medidas do catálogo.
/// </summary>
public class CodeRosca01Tests
{
    private static SetupTool Tool(ToolKind kind, string? holder = null, string? insert = null) =>
        new() { Kind = kind, Number = 4, HolderCode = holder, IsoCode = insert };

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DenteDe60GrausComAPontaNaOrigem(bool isInternal)
    {
        IReadOnlyList<(double X, double Z)> ins = LatheToolShape.ThreadInsert(16.5, isInternal);
        Assert.Contains((0.0, 0.0), ins);
        int k = ins.ToList().IndexOf((0, 0));
        (double X, double Z) a = ins[(k + ins.Count - 1) % ins.Count], b = ins[(k + 1) % ins.Count];
        double angle = Math.Abs(Math.Atan2(a.Z, Math.Abs(a.X)) - Math.Atan2(b.Z, Math.Abs(b.X))) * 180 / Math.PI;
        Assert.Equal(60, angle, 3);
        Assert.Equal(0, a.Z + b.Z, 6);                        // bissetriz no raio: o dente é simétrico em Z
        Assert.Equal(-a.Z, b.Z, 6);
        double s = isInternal ? -1 : 1;
        Assert.All(ins, p => Assert.True(s * p.X >= -1e-9)); // corpo da pastilha do lado do corpo da ferramenta
    }

    [Fact]
    public void ExternaSer2525M16TemAsMedidasDoCatalogo()
    {
        LatheToolShape shape = LatheToolShape.Of(Tool(ToolKind.ThreadExternal, "SER2525M16"));
        var all = shape.Holders.SelectMany(h => h.Polygon).ToList();
        Assert.Equal(32, all.Max(p => p.Z), 6);                                             // B 32 da ponta até o lado de trás
        Assert.Equal(150, all.Max(p => p.X), 6);                                            // L 150
        LatheToolShape.HolderPart shank = shape.Holders[^1];
        Assert.Equal(25, shank.Polygon.Max(p => p.Z) - shank.Polygon.Min(p => p.Z), 6);    // cabo 25
        Assert.Equal(25, shank.Y1 - shank.Y0, 6);
        Assert.Equal(23.5, shank.Polygon.Min(p => p.X), 6);                                 // degrau logo depois de L1 22
        Assert.Equal(16.5, ThreadHolder.InsertEdge(16), 2);
        Assert.NotNull(shape.Pin);
    }

    [Theory]
    [InlineData("SNR0010K11", 10, 7, 11)]
    [InlineData("SNR0016Q16", 16, 11, 16)]
    [InlineData("SNR0025S16", 25, 17, 16)]
    [InlineData("SNR0032T16", 32, 22, 16)]
    public void InternaBarraPeloCodigo(string code, double d, double f, int insert)
    {
        LatheToolShape shape = LatheToolShape.Of(Tool(ToolKind.ThreadInternal, code));
        Assert.Equal(2, shape.Holders.Count);
        Assert.All(shape.Holders, h => Assert.True(h.Round));
        LatheToolShape.HolderPart head = shape.Holders[0], bar = shape.Holders[1];
        Assert.Equal(d, bar.Polygon.Max(p => p.X) - bar.Polygon.Min(p => p.X), 6);
        Assert.Equal(-f, bar.Polygon.Average(p => p.X), 6);                                  // eixo da barra a f da ponta
        Assert.Equal((shape.Thickness / 2), (bar.Y0 + bar.Y1) / 2, 6);                       // eixo na altura da face da pastilha
        Assert.Equal(-shape.Thickness / 2, head.SegmentTop!.Value, 6);                       // cabeça rebaixada até a pastilha
        Assert.Equal(ThreadHolder.InsertEdge(insert) + 1.0, -shape.Insert.Min(p => p.X), 3); // pastilha 11 ou 16
        Assert.All(shape.Holders.SelectMany(h => h.Polygon), p => Assert.True(p.X <= 1e-9));
    }

    [Fact]
    public void PastilhaDoCodigoMandaNoTamanho()
    {
        double big = -LatheToolShape.Of(Tool(ToolKind.ThreadInternal, "SNR0016Q16")).Insert.Min(p => p.X);
        double small = -LatheToolShape.Of(Tool(ToolKind.ThreadInternal, "SNR0016Q16", "11NR")).Insert.Min(p => p.X);
        Assert.True(big - small > 5);
        Assert.Equal(16, ThreadHolder.InsertSizeOf("16 ER AG60"));
        Assert.Null(ThreadHolder.InsertSizeOf("TNMG160408"));
    }

    [Fact]
    public void SemSuporteUsaODesenhoPadrao()
    {
        Assert.Equal(LatheToolShape.Of(Tool(ToolKind.ThreadExternal, "SER2525M16")).Holders.Count, LatheToolShape.Of(Tool(ToolKind.ThreadExternal)).Holders.Count);
        // código de barra numa ferramenta externa não vale: fica o padrão da externa
        Assert.False(LatheToolShape.Of(Tool(ToolKind.ThreadExternal, "SNR0016Q16")).Holders[0].Round);
    }

    [Theory]
    [InlineData(ToolKind.ThreadExternal, "SER2525M16")]
    [InlineData(ToolKind.ThreadInternal, "SNR0032T16")]
    public void MalhaDoSuporteSaiSemErro(ToolKind kind, string code)
    {
        (SolidMesh insert, SolidMesh holder) = SceneMeshes.LatheTool(ScenePalette.Realistic, Tool(kind, code));
        Assert.True(insert.VertexCount > 0);
        Assert.True(holder.VertexCount > 0);
    }

    // ── S2: medidas digitadas, cabeçalho do programa e setup ──

    [Fact]
    public void MedidaDigitadaMandaSobreALista()
    {
        SetupTool tool = Tool(ToolKind.ThreadInternal, "SNR0016Q16");
        tool.ThreadBarDiameter = 14;
        tool.ThreadF = 10;
        LatheToolShape shape = LatheToolShape.Of(tool);
        LatheToolShape.HolderPart bar = shape.Holders[1];
        Assert.Equal(14, bar.Polygon.Max(p => p.X) - bar.Polygon.Min(p => p.X), 6);
        Assert.Equal(-10, bar.Polygon.Average(p => p.X), 6);
        Assert.Equal(20, LatheToolShape.ThreadHolderOf(tool, true).Dmin);   // o resto continua da lista
    }

    [Fact]
    public void SetupGravaELeAsMedidasDaRosca()
    {
        var setup = new MachiningSetup { Tools = [new SetupTool { Kind = ToolKind.ThreadInternal, Number = 5, HolderCode = "SNR0025S16", IsoCode = "16NR", ThreadF = 17.5, ThreadDmin = 31 }] };
        Assert.Null(setup.Validate());
        SetupTool read = Assert.Single(SetupJson.Parse(SetupJson.Serialize(setup)).Setup!.Tools);
        Assert.Equal(17.5, read.ThreadF);
        Assert.Equal(31, read.ThreadDmin);
        Assert.Null(read.ThreadL);
        Assert.Equal("SNR0025S16", read.HolderCode);
        Assert.DoesNotContain("threadShank", SetupJson.Serialize(setup), StringComparison.OrdinalIgnoreCase); // vazio não é gravado

        setup.Tools[0].ThreadL1 = -3;
        Assert.NotNull(setup.Validate());
    }

    [Fact]
    public void CabecalhoEscreveELeSuporteEPastilha()
    {
        var tool = new SetupTool { Kind = ToolKind.ThreadInternal, Number = 5, HolderCode = "SNR0016Q16", IsoCode = "16NR" };
        string note = ProgramSetupHeader.ToolNote(tool, MachineKind.Lathe)!;
        Assert.Contains("ROSCA-INTERNA", note, StringComparison.Ordinal);
        Assert.Contains("16NR", note, StringComparison.Ordinal);
        Assert.Contains("SUP SNR0016Q16", note, StringComparison.Ordinal);

        string program = "%\nO1 (X)\n(" + CamHandoffProgram.Signature + ")\n(" + note + ")\nT0505\nG0 X20. Z2.\nM30\n%";
        SetupTool read = ProgramSetupHeader.Detect(program, [(5, 4)])[0].Tool!;
        Assert.Equal(ToolKind.ThreadInternal, read.Kind);
        Assert.Equal("16NR", read.IsoCode);
        Assert.Equal("SNR0016Q16", read.HolderCode);
    }

    [Fact]
    public void T1LeOSuporteDaRoscaDoCabecalho()
    {
        MachiningSetup sim = SetupBinding.ProgramFirst(null, MachineKind.Lathe, T1Part.Read("T1.nc"), Bounds3.Empty);
        SetupTool t4 = Assert.Single(sim.Tools, t => t.Number == 4);
        Assert.Equal(ToolKind.ThreadExternal, t4.Kind);
        Assert.Equal("SER2525M16", t4.HolderCode);

        // setup com a rosca sem suporte recebe o do programa; com suporte próprio, o setup manda
        var own = new MachiningSetup { Tools = [new SetupTool { Kind = ToolKind.ThreadExternal, Number = 4 }] };
        Assert.Equal("SER2525M16", SetupBinding.ProgramFirst(own, MachineKind.Lathe, T1Part.Read("T1.nc"), Bounds3.Empty).Tools.Single(t => t.Number == 4).HolderCode);
        var mine = new MachiningSetup { Tools = [new SetupTool { Kind = ToolKind.ThreadExternal, Number = 4, HolderCode = "SER2020K16" }] };
        Assert.Equal("SER2020K16", SetupBinding.ProgramFirst(mine, MachineKind.Lathe, T1Part.Read("T1.nc"), Bounds3.Empty).Tools.Single(t => t.Number == 4).HolderCode);
    }

    [Theory]
    [InlineData(ToolKind.ThreadExternal, "SER2525M16")]
    [InlineData(ToolKind.ThreadInternal, "SNR0010K11")]
    [InlineData(ToolKind.ThreadInternal, "SNR0032T16")]
    public void CalcoFicaPorDentroDaPastilha(ToolKind kind, string code)
    {
        LatheToolShape shape = LatheToolShape.Of(Tool(kind, code));
        IReadOnlyList<(double X, double Z)> ins = shape.Insert;
        Assert.Equal(ins.Count, shape.Shim.Count);

        // ponto dentro do polígono (pastilha não convexa) e com folga de 0,3 mm de todas as arestas
        static double SegDist((double X, double Z) p, (double X, double Z) a, (double X, double Z) b)
        {
            double dx = b.X - a.X, dz = b.Z - a.Z, t = Math.Clamp((((p.X - a.X) * dx) + ((p.Z - a.Z) * dz)) / ((dx * dx) + (dz * dz)), 0, 1);
            return Math.Sqrt(Math.Pow(p.X - a.X - (t * dx), 2) + Math.Pow(p.Z - a.Z - (t * dz), 2));
        }

        foreach ((double X, double Z) p in shape.Shim)
        {
            bool inside = false;
            for (int i = 0, j = ins.Count - 1; i < ins.Count; j = i++)
            {
                if ((ins[i].Z > p.Z) != (ins[j].Z > p.Z) && p.X < ((ins[j].X - ins[i].X) * (p.Z - ins[i].Z) / (ins[j].Z - ins[i].Z)) + ins[i].X)
                {
                    inside = !inside;
                }
            }

            Assert.True(inside, $"calço fora da pastilha em ({p.X:0.##}, {p.Z:0.##})");
            Assert.True(Enumerable.Range(0, ins.Count).Min(i => SegDist(p, ins[i], ins[(i + 1) % ins.Count])) > 0.3);
        }
    }
}
