using CncStudio.Core.Rendering;
using CncStudio.Core.Geometry;
using CncStudio.Core.Scene;
using CncStudio.Core.Setup;
using CncStudio.Core.Simulation;
using CncStudio.Core.Trajectory;
using Xunit;

namespace CncStudio.Core.Tests;

public class LatheToolTypesTests
{
    public static IEnumerable<object[]> LatheKinds() =>
    [
        [ToolKind.TurnExternal], [ToolKind.TurnInternal], [ToolKind.PartExternal],
        [ToolKind.PartInternal], [ToolKind.ThreadExternal], [ToolKind.ThreadInternal],
    ];

    private static SetupTool Tool(ToolKind kind, double width = 3) => new() { Kind = kind, Number = 1, InsertWidth = width };

    [Theory]
    [MemberData(nameof(LatheKinds))]
    public void ShapeIsConvexQuadsWithTipAtOrigin(ToolKind kind)
    {
        LatheToolShape shape = LatheToolShape.Of(Tool(kind));
        // A ponta de corte (canto do inserto) está na origem
        Assert.Contains(shape.Insert, p => Math.Abs(p.X) < 0.3 && Math.Abs(p.Z) < 0.3);
        if (kind is ToolKind.ThreadExternal or ToolKind.ThreadInternal)
        {
            // CODE-ROSCA-01 (Igor autorizou em 16/12): a pastilha de rosca real tem o dente de 60° e não é quadrilátero;
            // a forma dela é conferida em CodeRosca01Tests
            return;
        }

        Assert.Equal(4, shape.Insert.Count);
        Assert.All(shape.Holders, h => Assert.Equal(4, h.Polygon.Count));
        foreach (var poly in shape.Holders.Select(h => h.Polygon).Prepend(shape.Insert))
        {
                        for (int i = 0; i < 4; i++)
            {
                var (a, b, c) = (poly[i], poly[(i + 1) % 4], poly[(i + 2) % 4]);
                double cross = (b.X - a.X) * (c.Z - b.Z) - (b.Z - a.Z) * (c.X - b.X);
                Assert.True(cross > 0, $"{kind}: polígono fora do sentido anti-horário/convexo");
            }
        }

        // A ponta de corte (canto do inserto) está na origem
        Assert.Contains(shape.Insert, p => Math.Abs(p.X) < 0.3 && Math.Abs(p.Z) < 0.3);
    }

    [Theory]
    [InlineData(ToolKind.TurnInternal)]
    [InlineData(ToolKind.PartInternal)]
    [InlineData(ToolKind.ThreadInternal)]
    public void InternalToolsHaveTheBodyTowardsTheAxis(ToolKind kind)
    {
        LatheToolShape shape = LatheToolShape.Of(Tool(kind));
        Assert.All(shape.Insert, p => Assert.True(p.X <= 1e-9));
        Assert.All(shape.Holders.SelectMany(h => h.Polygon), p => Assert.True(p.X <= 1e-9));
    }

    [Theory]
    [InlineData(ToolKind.TurnExternal)]
    [InlineData(ToolKind.PartExternal)]
    [InlineData(ToolKind.ThreadExternal)]
    public void ExternalToolsHaveTheBodyAwayFromTheAxis(ToolKind kind)
    {
        LatheToolShape shape = LatheToolShape.Of(Tool(kind));
        Assert.All(shape.Insert, p => Assert.True(p.X >= -1e-9));
    }

    [Fact]
    public void PartingBladeHasTheInsertWidth()
    {
        LatheToolShape shape = LatheToolShape.Of(Tool(ToolKind.PartExternal, 4));
        Assert.Equal(4, shape.Insert.Max(p => p.Z) - shape.Insert.Min(p => p.Z), 6);
        Assert.Equal(new LatheToolShape.CutSpec(2, 2), LatheToolShape.CutOf(Tool(ToolKind.PartExternal, 4))); // CODE-TORNO-02: canto do lado da placa
    }

    [Fact]
    public void Parting3mm_InsertOccupiesZ0ToPlus3_AndTheTipIsAtTheOrigin()
    {
        // CODE-TORNO-02 (Igor, 14/12): o zero do bedame é o canto do lado da placa; o inserto vai para o lado da face (+Z)
        var tool = Tool(ToolKind.PartExternal, 3);
        LatheToolShape shape = LatheToolShape.Of(tool);
        Assert.Equal(0, shape.Insert.Min(p => p.Z), 9);
        Assert.Equal(3, shape.Insert.Max(p => p.Z), 9);
        Assert.Equal(0, shape.Insert.Min(p => p.X), 9);

        // na cena (torno → mundo: X mundo = Z do torno, Z mundo = X do torno)
        (SolidMesh insert, SolidMesh holder) = SceneMeshes.LatheTool(ScenePalette.Realistic, tool);
        var xs = Enumerable.Range(0, insert.VertexCount).Select(i => insert.Positions[i * 3]).ToList();
        var zs = Enumerable.Range(0, insert.VertexCount).Select(i => insert.Positions[i * 3 + 2]).ToList();
        Assert.Equal(0, xs.Min(), 3);
        Assert.Equal(3, xs.Max(), 3);
        Assert.Equal(0, zs.Min(), 3);
        Assert.True(holder.VertexCount > 0);
    }

    [Fact]
    public void PartingBladeIsThinnerThanTheInsertAndCenteredOnIt()
    {
        LatheToolShape shape = LatheToolShape.Of(Tool(ToolKind.PartExternal, 3));
        var blades = shape.Holders.Take(2).ToList(); // lâmina e garra
        foreach (var blade in blades)
        {
            double z0 = blade.Polygon.Min(p => p.Z), z1 = blade.Polygon.Max(p => p.Z);
            Assert.True(z1 - z0 < 3 - 0.1, "a lâmina precisa ser mais fina que o inserto (folga no canal)");
            Assert.Equal(1.5, (z0 + z1) / 2, 9);
        }

        // o inserto não invade a lâmina nem a garra: a lâmina fica abaixo dele e a garra começa atrás dele
        double insertTop = shape.Thickness / 2, insertBottom = -shape.Thickness / 2;
        Assert.True(blades[0].Y1 <= insertBottom + 1e-9);
        Assert.True(blades[1].Polygon.Min(p => p.X) >= shape.Insert.Max(p => p.X) - 1e-9);
        Assert.True(blades[1].Y1 <= insertTop);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(5)]
    public void PartingMeshIsFiniteForCommonWidths(double width)
    {
        (SolidMesh insert, SolidMesh holder) = SceneMeshes.LatheTool(ScenePalette.Realistic, Tool(ToolKind.PartExternal, width));
        foreach (SolidMesh mesh in new[] { insert, holder })
        {
            Assert.True(mesh.TriangleCount > 0);
            Assert.All(mesh.Positions.ToArray(), v => Assert.True(float.IsFinite(v)));
            Assert.All(mesh.Normals.ToArray(), v => Assert.True(float.IsFinite(v)));
        }
    }

    [Fact]
    public void ExternalTurning_Insert80DegreesWithNominalThickness_AndFiniteMeshes()
    {
        LatheToolShape shape = LatheToolShape.Of(Tool(ToolKind.TurnExternal));
        Assert.Equal(4.76, shape.Thickness, 9);
        // ângulo da ponta (canto na origem) = 80°
        var tip = shape.Insert.OrderBy(p => p.X * p.X + p.Z * p.Z).First();
        int i = shape.Insert.ToList().IndexOf(tip);
        var a = shape.Insert[(i + 1) % 4]; var b = shape.Insert[(i + 3) % 4];
        double angle = Math.Acos(((a.X - tip.X) * (b.X - tip.X) + (a.Z - tip.Z) * (b.Z - tip.Z)) /
            (Math.Sqrt(Math.Pow(a.X - tip.X, 2) + Math.Pow(a.Z - tip.Z, 2)) * Math.Sqrt(Math.Pow(b.X - tip.X, 2) + Math.Pow(b.Z - tip.Z, 2)))) * 180 / Math.PI;
        Assert.Equal(80, angle, 3);
        // cabo 25 × 25
        Assert.Contains(shape.Holders, h => Math.Abs((h.Polygon.Max(p => p.Z) - h.Polygon.Min(p => p.Z)) - 25) < 1e-9 && Math.Abs(h.Y1 - h.Y0 - 25) < 1e-9);

        (SolidMesh insert, SolidMesh holder) = SceneMeshes.LatheTool(ScenePalette.Realistic, Tool(ToolKind.TurnExternal));
        foreach (SolidMesh mesh in new[] { insert, holder })
        {
            Assert.All(mesh.Positions.ToArray(), v => Assert.True(float.IsFinite(v)));
            Assert.All(mesh.Normals.ToArray(), v => Assert.True(float.IsFinite(v)));
        }
    }

    [Fact]
    public void ToolWithoutSetupCutsLikeExternalTurning()
    {
        Assert.Equal(new LatheToolShape.CutSpec(LatheToolShape.NoseRadius, 0), LatheToolShape.CutOf(null));
        Assert.Equal(new LatheToolShape.CutSpec(LatheToolShape.NoseRadius, 0), LatheToolShape.CutOf(new SetupTool { Kind = ToolKind.Drill }));
    }

    [Fact]
    public void PartingToolCutsAGrooveAsWideAsTheBlade()
    {
        var stock = new TurningStock(-60, 0, 30);
        var tool = Tool(ToolKind.PartExternal, 4);
        var simulator = new TurningSimulator(stock, [], _ => 10, _ => LatheToolShape.CutOf(tool));
        Assert.NotNull(simulator);

        // Corte direto no estoque com a mesma regra usada pelo simulador: canto do lado da placa em Z = -24 (CODE-TORNO-02),
        // largura 4 (canal de -24 a -20)
        LatheToolShape.CutSpec cut = LatheToolShape.CutOf(tool);
        stock.Cut(-24 + cut.Offset, 20, cut.HalfWidth, 1); // mergulho no mesmo Z

        int below = 0;
        for (int i = 0; i < stock.Slices; i++)
        {
            double z = stock.SliceCenter(i);
            if (stock.Outer[i] < 29)
            {
                below++;
                Assert.InRange(z, -24 - stock.SliceLength, -20 + stock.SliceLength);
            }
        }

        Assert.InRange(below * stock.SliceLength, 3.5, 5);
    }

    [Theory]
    [MemberData(nameof(LatheKinds))]
    public void MeshesBuildForEveryType(ToolKind kind)
    {
        (var insert, var holder) = SceneMeshes.LatheTool(ScenePalette.Realistic, Tool(kind));
        Assert.True(insert.VertexCount > 0);
        Assert.True(holder.VertexCount > 0);
    }

    [Fact]
    public void LatheDrillMeshBuilds()
    {
        (var cutter, var holder) = SceneMeshes.LatheTool(ScenePalette.Realistic, new SetupTool { Kind = ToolKind.Drill, Diameter = 10 });
        Assert.True(cutter.VertexCount > 0);
        Assert.True(holder.VertexCount > 0);
    }

    [Fact]
    public void NewKindsAndWidthSurviveJson()
    {
        var setup = new MachiningSetup
        {
            Tools = [Tool(ToolKind.PartExternal, 2.5).with2(2), Tool(ToolKind.ThreadInternal)],
        };
        MachiningSetup copy = setup.Clone();
        Assert.Equal(ToolKind.PartExternal, copy.ToolOf(2)!.Kind);
        Assert.Equal(2.5, copy.ToolOf(2)!.InsertWidth);
        Assert.Equal(ToolKind.ThreadInternal, copy.ToolOf(1)!.Kind);
        Assert.Contains("bedame", SetupJson.Serialize(setup));
        Assert.True(copy.IsValid());
        Assert.True(copy.ToolOf(1)!.IsLathe);
    }

    [Fact]
    public void InsertWidthMustBeValid()
    {
        Assert.NotNull(Tool(ToolKind.PartExternal, 0).Validate());
        Assert.NotNull(Tool(ToolKind.PartExternal, 80).Validate());
        Assert.Null(Tool(ToolKind.PartExternal, 3).Validate());
    }
}

internal static class ToolTestExtensions
{
    public static SetupTool with2(this SetupTool tool, int number)
    {
        tool.Number = number;
        return tool;
    }
}
