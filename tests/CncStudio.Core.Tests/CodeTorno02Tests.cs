using CncStudio.Core.Rendering;
using CncStudio.Core.Scene;
using CncStudio.Core.Setup;
using Xunit;

namespace CncStudio.Core.Tests;

/// <summary>
/// CODE-TORNO-02 (pedido do Igor em 14/12, testando o Code no celular): na cena 3D do torno a aresta de corte fica na altura do
/// centro da peça (ponta da pastilha e frente do bedame) e o calço é menor que a pastilha.
/// </summary>
public class CodeTorno02Tests
{
    public static IEnumerable<object[]> Tools() =>
    [
        [new SetupTool { Kind = ToolKind.TurnExternal, Number = 1 }],
        [new SetupTool { Kind = ToolKind.TurnExternal, Number = 1, IsoCode = "DCMT11T308", HolderCode = "SDJCR2525M11" }],
        [new SetupTool { Kind = ToolKind.TurnExternal, Number = 2, IsoCode = "VCMT160404", HolderCode = "SVJCR2525M16" }],
        [new SetupTool { Kind = ToolKind.TurnInternal, Number = 7, IsoCode = "CCMT060204", HolderCode = "S08H-SCLCR06" }],
        [new SetupTool { Kind = ToolKind.PartExternal, Number = 3, InsertWidth = 3 }],
        [new SetupTool { Kind = ToolKind.PartInternal, Number = 3, InsertWidth = 3 }],
        [new SetupTool { Kind = ToolKind.PartFace, Number = 8, InsertWidth = 3 }],
        [new SetupTool { Kind = ToolKind.ThreadExternal, Number = 4 }],
        [new SetupTool { Kind = ToolKind.ThreadInternal, Number = 4 }],
    ];

    // Cena: X mundo = Z do torno, Y mundo = −altura, Z mundo = raio. A ponta programada está na origem.
    private static List<(float X, float Y, float Z)> Vertices(SolidMesh mesh)
    {
        ReadOnlySpan<float> p = mesh.Positions;
        var list = new List<(float, float, float)>(mesh.VertexCount);
        for (int i = 0; i < mesh.VertexCount; i++)
        {
            list.Add((p[i * 3], p[(i * 3) + 1], p[(i * 3) + 2]));
        }

        return list;
    }

    [Theory]
    [MemberData(nameof(Tools))]
    public void ArestaDeCorteNaAlturaDoCentro(SetupTool tool)
    {
        (SolidMesh insert, _) = SceneMeshes.LatheTool(ScenePalette.Realistic, tool);
        LatheToolShape shape = LatheToolShape.Of(tool);
        List<(float X, float Y, float Z)> v = Vertices(insert);

        // canto de corte: os vértices do contorno do inserto mais perto da ponta programada
        double near = v.Min(q => Math.Sqrt((q.X * q.X) + (q.Z * q.Z)));
        var corner = v.Where(q => Math.Sqrt((q.X * q.X) + (q.Z * q.Z)) < near + 1e-4).ToList();
        // a aresta de corte no centro: a face de cima na altura do centro, a aresta logo abaixo do chanfro fino (até 0,2 mm)
        Assert.InRange(corner.Min(q => q.Y), 0, 0.2 + 1e-3);
        Assert.True(corner.Max(q => q.Y) <= shape.Thickness + 1e-3);              // o corpo do inserto fica de um lado só

        // o corpo do inserto (sem quebra-cavaco e parafuso, que sobem da face) fica todo do lado do cabo
        Assert.True(v.Max(q => q.Y) > shape.Thickness * 0.6);
    }

    [Theory]
    [MemberData(nameof(Tools))]
    public void FaceDeCimaDoBedameNaLinhaDeCentro(SetupTool tool)
    {
        if (tool.Kind is not (ToolKind.PartExternal or ToolKind.PartInternal or ToolKind.PartFace))
        {
            return;
        }

        // pedido do Igor (14/12): olhando pelo eixo, a linha de centro encosta na face do inserto (sem quebra-cavaco no bedame)
        (SolidMesh insert, _) = SceneMeshes.LatheTool(ScenePalette.Realistic, tool);
        Assert.InRange(Vertices(insert).Min(q => q.Y), -0.07, 0);
    }

    [Theory]
    [MemberData(nameof(Tools))]
    public void CaboFicaDoLadoDeBaixoDaAresta(SetupTool tool)
    {
        (_, SolidMesh holder) = SceneMeshes.LatheTool(ScenePalette.Realistic, tool);
        LatheToolShape shape = LatheToolShape.Of(tool);

        // o cabo (ou barra) desce abaixo do inserto: o ponto mais baixo dele passa da espessura do inserto
        Assert.True(Vertices(holder).Max(q => q.Y) > shape.Thickness);
    }

    [Theory]
    [MemberData(nameof(Tools))]
    public void CalcoMenorQueAPastilha(SetupTool tool)
    {
        if (tool.Kind is ToolKind.ThreadExternal or ToolKind.ThreadInternal)
        {
            return; // CODE-ROSCA-01 (Igor autorizou em 16/12): pastilha de rosca não é convexa; o calço dela é conferido em CodeRosca01Tests
        }

        LatheToolShape shape = LatheToolShape.Of(tool);
        IReadOnlyList<(double X, double Z)> ins = shape.Insert, shim = shape.Shim;
        Assert.Equal(ins.Count, shim.Count);

        // polígono convexo: o calço fica por dentro de todas as arestas do inserto, com folga
        double area = 0;
        for (int k = 0; k < ins.Count; k++)
        {
            (double X, double Z) a = ins[k], b = ins[(k + 1) % ins.Count];
            area += (a.X * b.Z) - (b.X * a.Z);
        }

        double sign = Math.Sign(area);
        for (int k = 0; k < ins.Count; k++)
        {
            (double X, double Z) a = ins[k], b = ins[(k + 1) % ins.Count];
            double len = Math.Sqrt(Math.Pow(b.X - a.X, 2) + Math.Pow(b.Z - a.Z, 2));
            if (len < 1e-9)
            {
                continue;
            }

            foreach ((double x, double z) in shim)
            {
                double side = sign * (((b.X - a.X) * (z - a.Z)) - ((b.Z - a.Z) * (x - a.X))) / len;
                Assert.True(side > 0.05, $"calço encosta na aresta {k} do inserto ({side:0.###} mm)");
            }
        }
    }
}
