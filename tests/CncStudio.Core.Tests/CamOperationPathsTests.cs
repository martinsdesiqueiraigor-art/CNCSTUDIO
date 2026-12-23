using CncStudio.Core.Cam;
using CncStudio.Core.Dialects;
using CncStudio.Core.Scene;
using CncStudio.Core.Trajectory;
using Xunit;

namespace CncStudio.Core.Tests;

/// <summary>CAM-VISTA3D-01: trajetória separada por operação, em corte, entrada e rápido.</summary>
public class CamOperationPathsTests
{
    private const string Program = """
        O1
        (BOLSAO [A])
        G90 G54 G0 X0 Y0 Z5
        G1 Z-1 F100
        G1 X10
        G1 X20 Z-2
        G1 X30
        G0 Z5
        (FUROS)
        G0 X50 Y0
        G1 Z-8 F50
        G0 Z5
        M30
        """;

    private static IReadOnlyList<(int Index, int Line)> Starts() =>
        CamOperationPaths.Starts(Program, [(0, "BOLSAO (A)"), (3, "FUROS")], siemens: false);

    private static ToolPath Path() => ProgramAnalyzer.Analyze(Program, Dialect.Fanuc).ToolPath;

    [Fact]
    public void Comeco_de_cada_operacao_e_o_comentario_do_pos()
    {
        Assert.Equal([(0, 2), (3, 9)], Starts());
        Assert.Equal([(1, 2)], CamOperationPaths.Starts("; X\n; FURO\n; X", [(1, "FURO"), (2, "NAO EXISTE")], siemens: true));
        Assert.Equal([(0, 1), (1, 3)], CamOperationPaths.Starts("(X)\nG0\n(X)", [(0, "X"), (1, "X")], siemens: false)); // nomes iguais, na ordem
        Assert.Equal([-1, 0, 0, 1], new[] { 1, 2, 8, 9 }.Select(l => CamOperationPaths.SlotOf(Starts(), l)));
    }

    [Fact]
    public void Separa_corte_entrada_e_rapido_por_operacao()
    {
        IReadOnlyList<CamOperationPath> paths = CamOperationPaths.Split(Path(), Starts());
        Assert.Equal([0, 3], paths.Select(p => p.Operation));
        Assert.Equal([0f, 0f, -1f, 10f, 0f, -1f, 20f, 0f, -2f, 30f, 0f, -2f], paths[0].Cut);
        // mergulho e rampa
        Assert.Equal([0f, 0f, 5f, 0f, 0f, -1f, 10f, 0f, -1f, 20f, 0f, -2f], paths[0].Entry);
        Assert.Empty(paths[1].Cut);
        Assert.Equal([50f, 0f, 5f, 50f, 0f, -8f], paths[1].Entry); // na furação, a descida inteira é entrada
        Assert.Equal([30f, 0f, 5f, 50f, 0f, 5f], paths[1].Rapid[..6]);
    }

    [Fact]
    public void Em_superficie_3D_so_a_primeira_descida_depois_do_rapido_e_entrada()
    {
        CamOperationPath surface = CamOperationPaths.Split(Path(), Starts(), new HashSet<int> { 0 })[0];
        Assert.Equal([0f, 0f, 5f, 0f, 0f, -1f], surface.Entry);
        Assert.Equal(3 * 6, surface.Cut.Length);
    }

    [Fact]
    public void Nada_se_perde_na_separacao()
    {
        ToolPath path = Path();
        (SceneLines feed, SceneLines rapid, _) = SceneLines.FromToolPath(path);
        IReadOnlyList<CamOperationPath> paths = CamOperationPaths.Split(path, Starts());
        Assert.Equal(feed.PositionArray.Length, paths.Sum(p => p.Cut.Length + p.Entry.Length));
        Assert.Equal(rapid.PositionArray.Length, paths.Sum(p => p.Rapid.Length));
    }

    [Fact]
    public void Tracejado_continua_no_segmento_emendado_e_recomeca_no_solto()
    {
        // 0→3 e 3→6 emendados; 20→23 solto. Traço 2, vão 2
        float[] dashes = CamOperationPaths.Dashed([0, 0, 0, 3, 0, 0, 3, 0, 0, 6, 0, 0, 20, 0, 0, 23, 0, 0], 2, 2);
        Assert.Equal([0f, 2f, 4f, 6f, 20f, 22f], dashes.Where((_, i) => i % 3 == 0));
        Assert.Empty(CamOperationPaths.Dashed([1, 1, 1, 1, 1, 1], 2, 2));
    }

    [Fact]
    public void Cena_mostra_so_as_operacoes_pedidas_e_enquadra_todas()
    {
        IReadOnlyList<CamOperationPath> paths = CamOperationPaths.Split(Path(), Starts());
        SceneSnapshot Scene(CamViewOptions o, params int[] shown) =>
            CamJobScene.BuildResolved(null, [], null, o, operations: paths, shown: new HashSet<int>(shown));

        SceneSnapshot none = Scene(CamViewOptions.Default), pocket = Scene(CamViewOptions.Default, 0), both = Scene(CamViewOptions.Default, 0, 3);
        SceneRole[] path = [SceneRole.FeedPath, SceneRole.EntryPath, SceneRole.RapidPath];
        Assert.DoesNotContain(none.Lines, l => path.Contains(l.Role));
        Assert.Equal(paths[0].Cut, pocket.Lines.Single(l => l.Role == SceneRole.FeedPath).Positions);
        Assert.Equal(paths[0].Entry, pocket.Lines.Single(l => l.Role == SceneRole.EntryPath).Positions);
        Assert.Equal(paths[0].Entry.Length + paths[1].Entry.Length, both.Lines.Single(l => l.Role == SceneRole.EntryPath).Positions.Length);
        Assert.Equal(none.Bounds, both.Bounds);
        Assert.Equal(3, pocket.Lines.Where(l => path.Contains(l.Role)).Select(l => l.Color).Distinct().Count());
        Assert.DoesNotContain(Scene(CamViewOptions.Default with { Rapids = false }, 0).Lines, l => l.Role == SceneRole.RapidPath);
        Assert.DoesNotContain(Scene(CamViewOptions.Default with { Path = false }, 0).Lines, l => path.Contains(l.Role));
    }

    [Fact]
    public void Desenho_2D_sobre_a_peca_solida_so_quando_pedido()
    {
        Contour[] square = [Contour.Rectangle(10, 10, 40, 30)];
        bool Outline(CamViewOptions o, bool solid) =>
            CamJobScene.BuildResolved(null, square, null, o, hasSolidPart: solid).Lines.Any(l => l.Role == SceneRole.PartOutline);

        Assert.False(Outline(CamViewOptions.Default, solid: true));
        Assert.False(Outline(CamViewOptions.Default with { Part = PartDisplay.Wireframe }, solid: true));
        Assert.True(Outline(CamViewOptions.Default with { Drawing = true }, solid: true));
        Assert.True(Outline(CamViewOptions.Default, solid: false)); // só DXF: o desenho é a peça
        Assert.True(CamViewOptions.Parse((CamViewOptions.Default with { Drawing = true }).ToText()).Drawing);
        Assert.False(CamViewOptions.Parse("eixos=1").Drawing);
    }

    [Fact]
    public void Face_pintada_e_opaca_mesmo_com_bruto_e_peca_transparentes()
    {
        SceneSnapshot scene = CamJobScene.BuildResolved(null, [], null, CamViewOptions.Default) with { MaterialOpacity = 0.3f, PartOpacity = 0.3f };
        Assert.Equal(1f, scene.OpacityOf(SceneRole.PaintedFace));
        Assert.True(SceneSnapshot.RotatesWithTable(SceneRole.PaintedFace));
    }
}
