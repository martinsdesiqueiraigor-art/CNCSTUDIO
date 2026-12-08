using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Geometry;
using CncStudio.Core.Parsing;
using CncStudio.Core.Rendering;
using CncStudio.Core.Scene;
using CncStudio.Core.Setup;
using CncStudio.Core.Simulation;
using CncStudio.Core.Trajectory;

namespace CncStudio.Core.Tests;

/// <summary>Cena 3D comum (Fase 1, S1): malhas do material, torno, ferramentas, fixações, linhas e câmera.</summary>
public class SimulationSceneTests
{
    // 120 × 70 células de 1 mm: 4 × 3 blocos de 32
    private static HeightMap Mapa() => new(0, 0, 120, 70, 1, 0, -20);

    private static void ConferirMalha(SolidMesh mesh)
    {
        Assert.Equal(mesh.TriangleCount * 3, mesh.IndexCount);
        foreach (int index in mesh.Indices)
        {
            Assert.InRange(index, 0, mesh.VertexCount - 1);
        }

        ReadOnlySpan<float> n = mesh.Normals;
        for (int i = 0; i < n.Length; i += 3)
        {
            Assert.Equal(1, Math.Sqrt(n[i] * n[i] + n[i + 1] * n[i + 1] + n[i + 2] * n[i + 2]), 4);
        }

        foreach (float c in mesh.Colors)
        {
            Assert.InRange(c, 0f, 1f);
        }
    }

    // Triângulos virados para fora: cada normal informada concorda com a ordem dos vértices
    private static void ConferirSentido(SolidMesh mesh)
    {
        ReadOnlySpan<float> p = mesh.Positions, n = mesh.Normals;
        ReadOnlySpan<int> idx = mesh.Indices;
        for (int i = 0; i < idx.Length; i += 3)
        {
            int a = idx[i] * 3, b = idx[i + 1] * 3, c = idx[i + 2] * 3;
            double ux = p[b] - p[a], uy = p[b + 1] - p[a + 1], uz = p[b + 2] - p[a + 2];
            double vx = p[c] - p[a], vy = p[c + 1] - p[a + 1], vz = p[c + 2] - p[a + 2];
            double gx = uy * vz - uz * vy, gy = uz * vx - ux * vz, gz = ux * vy - uy * vx;
            double dot = gx * n[a] + gy * n[a + 1] + gz * n[a + 2];
            Assert.True(dot >= -1e-6, $"triângulo {i / 3} virado para dentro");
        }
    }

    private static double VolumeDoMapa(HeightMap map)
    {
        double sum = 0;
        foreach (float h in map.Heights)
        {
            sum += (h - map.BottomZ) * map.CellSize * map.CellSize;
        }

        return sum;
    }

    // ── Material da fresa ──

    [Fact]
    public void BlocoIntactoEFechadoComOVolumeDoBruto()
    {
        var mesh = new HeightMapMesh(Mapa());
        SolidMesh all = mesh.Merged();
        ConferirMalha(all);
        ConferirSentido(all);
        Assert.Equal(120 * 70 * 20, all.EnclosedVolume(), 3);
        Assert.Equal(12, mesh.TileCount);
    }

    [Fact]
    public void DepoisDeCortarAMalhaContinuaFechadaComOVolumeQueSobrou()
    {
        HeightMap map = Mapa();
        map.CutDisc(30, 30, 8, -5, tool: 1);
        map.CutProfile(70, 35, new ToolProfile(ToolTipShape.Ball, 6), -9, tool: 2);
        map.CutDisc(110, 65, 15, -40, tool: 3);   // atravessa o fundo e sai pela borda

        SolidMesh all = new HeightMapMesh(map).Merged();
        ConferirMalha(all);
        ConferirSentido(all);
        // O contorno liso troca os degraus por curvas: o volume muda pouco (cantos redondos), não 1%
        Assert.InRange(all.EnclosedVolume() / VolumeDoMapa(map), 0.99, 1.01);
    }

    // Vértices das paredes (normal horizontal): os que ficam no contorno dos furos e degraus
    private static List<(double X, double Y, double Z)> VerticesDeParede(SolidMesh mesh)
    {
        var list = new List<(double, double, double)>();
        ReadOnlySpan<float> p = mesh.Positions, n = mesh.Normals;
        for (int v = 0; v < mesh.VertexCount; v++)
        {
            if (Math.Abs(n[v * 3 + 2]) < 0.01)
            {
                list.Add((p[v * 3], p[v * 3 + 1], p[v * 3 + 2]));
            }
        }

        return list;
    }

    [Fact]
    public void FuroRedondoSaiRedondoEParedeRetaFicaReta()
    {
        // Furo de raio 12 mm numa grade de 1 mm: antes, degraus de até ~0,7 mm; agora, o contorno acompanha o círculo
        HeightMap hole = Mapa();
        hole.CutDisc(60, 35, 12, -8, tool: 1);
        List<(double X, double Y, double Z)> wall = VerticesDeParede(new HeightMapMesh(hole).Merged())
            .Where(v => Math.Abs(v.X - 60) < 20 && Math.Abs(v.Y - 35) < 20).ToList();
        Assert.True(wall.Count > 60);
        double[] error = wall.Select(v => Math.Abs(Math.Sqrt((v.X - 60) * (v.X - 60) + (v.Y - 35) * (v.Y - 35)) - 12)).ToArray();
        Assert.True(error.Max() < 0.5, $"desvio máximo do círculo: {error.Max():F3} mm");
        Assert.True(error.Average() < 0.2, $"desvio médio do círculo: {error.Average():F3} mm");

        // Parede reta (borda de um corte enorme): fica no meio das duas células, sem serrilhado
        HeightMap straight = Mapa();
        straight.CutDisc(5060, 35, 5000, -8, tool: 1);
        // (fora as laterais externas do bloco, que também têm normal horizontal)
        List<(double X, double Y, double Z)> line = VerticesDeParede(new HeightMapMesh(straight).Merged())
            .Where(v => v.X > 0.01 && v.X < 119.99 && v.Y > 0.01 && v.Y < 69.99).ToList();
        Assert.True(line.Count > 100);
        Assert.All(line, v => Assert.InRange(v.X, 59.95, 60.05));
    }

    [Fact]
    public void ContornoLisoMarcaArestasEPartesPlanasNaoTemAresta()
    {
        HeightMap map = Mapa();
        Assert.Equal(0, new HeightMapMesh(map).Tile(5).Edges.Length);
        SolidMesh intact = HeightMapMesh.BuildTile(map, ScenePalette.Realistic, 1, 1);
        Assert.Equal(0, intact.Edges.Length);

        map.CutDisc(45, 40, 6, -5, tool: 1);
        SolidMesh cut = HeightMapMesh.BuildTile(map, ScenePalette.Realistic, 1, 1);
        Assert.True(cut.Edges.Length > 0);
        Assert.Equal(0, cut.Edges.Length % 6);
        // O alto da parede está no topo do bruto (Z0) e o pé no fundo do furo (Z-5)
        float[] e = cut.Edges.ToArray();
        Assert.Contains(Enumerable.Range(0, e.Length / 6), k => e[k * 6 + 2] == 0f);
        Assert.Contains(Enumerable.Range(0, e.Length / 6), k => e[k * 6 + 2] == -5f);
    }

    [Fact]
    public void CorteNoMeioDeUmBlocoNaoRefazOsVizinhos()
    {
        HeightMap map = Mapa();
        var mesh = new HeightMapMesh(map);
        mesh.Update();

        map.CutDisc(45, 10, 2, -3, tool: 1);          // longe das bordas do bloco (colunas 32–63)
        Assert.Equal([1], mesh.Update());

        map.CutDisc(33, 10, 2, -3, tool: 1);          // a 1 célula da borda: o bloco da esquerda enxerga
        IReadOnlyList<int> changed = mesh.Update();
        Assert.Contains(0, changed);
        Assert.Contains(1, changed);
        Assert.Equal(2, changed.Count);
    }

    [Fact]
    public void AtualizacaoParcialIgualAMalhaFeitaDoZero()
    {
        HeightMap map = Mapa();
        var mesh = new HeightMapMesh(map);
        Assert.Equal(12, mesh.Update().Count);
        Assert.Empty(mesh.Update());

        map.CutDisc(31, 31, 4, -5, tool: 1);   // perto do canto de 4 blocos
        IReadOnlyList<int> changed = mesh.Update();
        Assert.InRange(changed.Count, 1, 6);
        Assert.Contains(0, changed);

        map.CutDisc(100, 10, 3, -2, tool: 2);
        changed = mesh.Update();
        Assert.InRange(changed.Count, 1, 4);

        for (int row = 0; row < mesh.TileRows; row++)
        {
            for (int column = 0; column < mesh.TileColumns; column++)
            {
                SolidMesh partial = mesh.Tile(row * mesh.TileColumns + column);
                SolidMesh full = HeightMapMesh.BuildTile(map, mesh.Palette, column, row);
                Assert.Equal(full.Positions.ToArray(), partial.Positions.ToArray());
                Assert.Equal(full.Normals.ToArray(), partial.Normals.ToArray());
                Assert.Equal(full.Colors.ToArray(), partial.Colors.ToArray());
                Assert.Equal(full.Indices.ToArray(), partial.Indices.ToArray());
            }
        }
    }

    [Fact]
    public void CorteMarcaSoOBlocoAlterado()
    {
        HeightMap map = Mapa();
        int before = map.TileVersion(3, 2);
        map.CutDisc(5, 5, 2, -1);
        Assert.Equal(before, map.TileVersion(3, 2));
        Assert.Equal(map.Version, map.TileVersion(0, 0));
    }

    [Fact]
    public void ModoTecnicoPintaOCortePelaFerramenta()
    {
        HeightMap map = Mapa();
        map.CutDisc(20, 20, 3, -5, tool: 1);
        map.CutDisc(60, 20, 3, -5, tool: 2);
        Assert.Equal(1, map.CutBy(20, 20));
        Assert.Equal(2, map.CutBy(60, 20));
        Assert.Equal(0, map.CutBy(40, 40));

        uint t1 = ScenePalette.Technical.Machined(0.25, 1), t2 = ScenePalette.Technical.Machined(0.25, 2);
        Assert.NotEqual(t1, t2);

        // No metal (padrão) a cor depende só da profundidade
        Assert.Equal(ScenePalette.Realistic.Machined(0.25, 1), ScenePalette.Realistic.Machined(0.25, 2));

        SolidMesh tile = HeightMapMesh.BuildTile(map, ScenePalette.Technical, 1, 0);
        Assert.True(TemCor(tile, t2));
        Assert.False(TemCor(tile, t1));
    }

    private static bool TemCor(SolidMesh mesh, uint rgb)
    {
        float r = ((rgb >> 16) & 0xFF) / 255f, g = ((rgb >> 8) & 0xFF) / 255f, b = (rgb & 0xFF) / 255f;
        ReadOnlySpan<float> c = mesh.Colors;
        for (int i = 0; i < c.Length; i += 3)
        {
            if (c[i] == r && c[i + 1] == g && c[i + 2] == b)
            {
                return true;
            }
        }

        return false;
    }

    // ── Torno ──

    private static double Poligono(double r) =>
        SceneMeshes.RevolutionSegments / 2.0 * r * r * Math.Sin(2 * Math.PI / SceneMeshes.RevolutionSegments);

    [Fact]
    public void PecaDoTornoFechadaInteiraEComUmQuartoRemovido()
    {
        var stock = new TurningStock(-50, 0, 20, 5);
        double ring = 50 * (Math.PI * 400 - Math.PI * 25);

        // A peça do torno usa 60 divisões na volta (mesma do desenho por CPU)
        static double Area(double r) => 30 * r * r * Math.Sin(2 * Math.PI / 60);
        double polygonRing = 50 * (Area(20) - Area(5));

        SolidMesh whole = SceneMeshes.Turning(stock, quarterSection: false, ScenePalette.Realistic);
        ConferirMalha(whole);
        ConferirSentido(whole);
        Assert.Equal(polygonRing, whole.EnclosedVolume(), 1);
        Assert.InRange(whole.EnclosedVolume() / ring, 0.99, 1.0);

        SolidMesh quarter = SceneMeshes.Turning(stock, quarterSection: true, ScenePalette.Realistic);
        ConferirMalha(quarter);
        ConferirSentido(quarter);
        Assert.Equal(polygonRing * 0.75, quarter.EnclosedVolume(), 1);
    }

    // ── Ferramentas ──

    [Theory]
    [InlineData(ToolTipShape.Flat)]
    [InlineData(ToolTipShape.Ball)]
    [InlineData(ToolTipShape.BullNose)]
    [InlineData(ToolTipShape.Cone)]
    public void FerramentaDaFresaFechadaComAPontaNaOrigem(ToolTipShape shape)
    {
        var profile = new ToolProfile(shape, 5, CornerRadius: 1.5);
        var tool = new SetupTool { Number = 1, Diameter = 10, CuttingLength = 30, HolderDiameter = 32, HolderLength = 40 };
        (SolidMesh cutter, SolidMesh holder) = SceneMeshes.MillTool(profile, tool, ScenePalette.Realistic);
        foreach (SolidMesh m in new[] { cutter, holder })
        {
            ConferirMalha(m);
            ConferirSentido(m);
            Assert.True(m.EnclosedVolume() > 0);
        }

        // A parte cortante tem 30 mm; segue a haste de aço até entrar na porca
        double shank = SceneMeshes.ToolShankLength(profile.Diameter);
        double nutFace = 30 + shank;
        Bounds3 b = cutter.Bounds;
        Assert.Equal(0, b.Min.Z, 4);
        Assert.Equal(nutFace + SceneMeshes.ToolEmbed, b.Max.Z, 4);
        Assert.Equal(5, b.Max.X, 3);

        // Porta-ferramenta BT40: porca na face (z = parte cortante + haste), flange, cone 7:24 e puxador
        Bounds3 hb = holder.Bounds;
        Assert.Equal(nutFace, hb.Min.Z, 4);
        Assert.Equal(nutFace + 40 + SceneMeshes.BtFlangeThickness + SceneMeshes.BtTaperLength + SceneMeshes.BtStudLength, hb.Max.Z, 4);
        Assert.Equal(SceneMeshes.BtFlangeRadius, hb.Max.X, 3);   // o flange é a parte mais larga (porca de 32 mm)
        Assert.True(TemCor(holder, ScenePalette.Realistic.Nut));
        Assert.True(TemCor(holder, ScenePalette.Realistic.Holder));

        // Fresa de topo: os canais helicoidais tiram material só da parte cortante (volume entre 75 % e 100 % do prisma de 48 lados)
        double prism = Poligono(5) * (nutFace + SceneMeshes.ToolEmbed);
        if (shape == ToolTipShape.Flat)
        {
            Assert.InRange(cutter.EnclosedVolume(), prism * 0.75, prism * 0.995);
        }
    }

    [Fact]
    public void FresaEBrocaDoSetupTemCoberturaEMachoEAcoNao()
    {
        ScenePalette p = ScenePalette.Realistic;
        var profile = new ToolProfile(ToolTipShape.Flat, 4);
        foreach (ToolKind kind in new[] { ToolKind.FlatEndMill, ToolKind.BallEndMill, ToolKind.BullNoseEndMill, ToolKind.Drill })
        {
            (SolidMesh coated, _) = SceneMeshes.MillTool(profile, new SetupTool { Kind = kind, Diameter = 8, CuttingLength = 20 }, p);
            Assert.True(TemCor(coated, p.Coating), $"{kind}: sem cobertura");
            Assert.True(TemCor(coated, p.Tool), $"{kind}: sem haste de aço");   // a haste fica sem cobertura
        }

        foreach (ToolKind kind in new[] { ToolKind.Tap, ToolKind.FaceMill })
        {
            (SolidMesh steel, _) = SceneMeshes.MillTool(profile, new SetupTool { Kind = kind, Diameter = 8, CuttingLength = 20 }, p);
            Assert.False(TemCor(steel, p.Coating), $"{kind}: não deveria ter cobertura");
        }

        // Sem ferramenta cadastrada no setup não se supõe cobertura
        (SolidMesh unknown, _) = SceneMeshes.MillTool(profile, null, p);
        Assert.False(TemCor(unknown, p.Coating));
    }

    [Fact]
    public void PortaFerramentaGrandeAlargaOFlangeESegueOSetup()
    {
        var profile = new ToolProfile(ToolTipShape.Flat, 10);
        var wide = new SetupTool { Diameter = 20, CuttingLength = 40, HolderDiameter = 100, HolderLength = 60 };
        (_, SolidMesh holder) = SceneMeshes.MillTool(profile, wide, ScenePalette.Realistic);
        ConferirMalha(holder);
        ConferirSentido(holder);
        Assert.Equal(50 * 1.15, holder.Bounds.Max.X, 3);    // porca de 100 mm: o flange cresce junto
        Assert.True(holder.EnclosedVolume() > 0);
    }

    [Fact]
    public void InsertoDoTornoComAPontaNaOrigem()
    {
        (SolidMesh insert, SolidMesh holder) = SceneMeshes.LatheTool(ScenePalette.Realistic);
        ConferirMalha(insert);
        ConferirSentido(insert);
        ConferirSentido(holder);
        Bounds3 b = insert.Bounds;
        Assert.Equal(0, b.Min.X, 6);
        Assert.Equal(0, b.Min.Z, 6);
        Assert.True(insert.EnclosedVolume() > 0);
        Assert.True(TemCor(insert, ScenePalette.Realistic.Coating));   // quebra-cavaco na cor da cobertura
    }

    // ── Fixações ──

    private static int CoresDistintas(SolidMesh mesh)
    {
        var set = new HashSet<(float, float, float)>();
        ReadOnlySpan<float> c = mesh.Colors;
        for (int i = 0; i < c.Length; i += 3)
        {
            set.Add((c[i], c[i + 1], c[i + 2]));
        }

        return set.Count;
    }

    [Fact]
    public void BrutoRedondoNaFresaTemSoOCirculoEOTuboTemFuro()
    {
        // Mapa de 100 × 100 células de 1 mm; bruto redondo Ø80 no centro (50, 50)
        var map = new HeightMap(0, 0, 100, 100, 1, 0, -20);
        SimulationFactory.ApplyRoundShape(map, new SetupStock { Kind = SetupStockKind.Round, X = 50, Y = 50, Diameter = 80, Height = 20, Z = -20 });
        Assert.True(map.HasEmptyCells);
        Assert.Equal(-20, map[2, 2]);          // canto: fora do círculo
        Assert.Equal(0, map[50, 50]);          // centro: material

        SolidMesh all = new HeightMapMesh(map).Merged();
        ConferirMalha(all);
        ConferirSentido(all);
        double volume = all.EnclosedVolume();
        Assert.True(volume > 0);

        // Reset mantém o formato; o corte não cria material fora dele
        map.CutDisc(50, 50, 10, -5);
        map.Reset();
        Assert.Equal(-20, map[2, 2]);
        Assert.Equal(0, map[50, 50]);

        // Tubo: o furo central também fica sem material
        SimulationFactory.ApplyRoundShape(map, new SetupStock { Kind = SetupStockKind.Tube, X = 50, Y = 50, Diameter = 80, InnerDiameter = 30, Height = 20, Z = -20 });
        Assert.Equal(-20, map[50, 50]);
        Assert.Equal(0, map[50, 20]);
    }

    [Fact]
    public void MorsaComChapaCorpoParafusosEMordentesComPlaca()
    {
        var vise = new SetupFixture { Kind = SetupFixtureKind.Vise, X = -10, Y = -20, Z = -50, Width = 150, Depth = 110, Height = 30, JawOpening = 60, JawThickness = 12 };
        (SolidMesh body, SolidMesh jaws) = SceneMeshes.Fixture(vise, null, ScenePalette.Realistic);
        ConferirMalha(body);
        ConferirSentido(body);
        ConferirSentido(jaws);

        // Tudo dentro da pegada do setup: a chapa ocupa X −10…140 e Y −20…90, do fundo (−50) até o topo (−20)
        Bounds3 b = body.Bounds;
        Assert.Equal(-10, b.Min.X, 3);
        Assert.Equal(140, b.Max.X, 3);
        Assert.Equal(-20, b.Min.Y, 3);
        Assert.Equal(90, b.Max.Y, 3);
        Assert.Equal(-50, b.Min.Z, 3);
        Assert.Equal(-20, b.Max.Z, 3);
        Bounds3 j = jaws.Bounds;
        Assert.InRange(j.Min.X, -10, 140);
        Assert.InRange(j.Max.X, -10, 140);
        Assert.InRange(j.Min.Y, -20, 90);
        Assert.InRange(j.Max.Y, -20, 90);
        Assert.Equal(-20 + 12, j.Max.Z, 3);                  // mordentes saem da altura do topo do corpo

        // Corpo escalonado (chapa + bloco mais curto + parafusos): menos que o bloco cheio, mais que a metade
        double full = 150 * 110 * 30;
        Assert.InRange(body.EnclosedVolume() / full, 0.75, 0.99);
        Assert.True(CoresDistintas(body) >= 2);              // chapa mais escura e parafusos
        Assert.True(CoresDistintas(jaws) >= 2);              // mordente e placa de contato
    }

    [Fact]
    public void GrampoTemPrisioneiroArruelaEPorca()
    {
        var clamp = new SetupFixture { Kind = SetupFixtureKind.Clamp, X = 0, Y = 0, Z = -40, Width = 100, Depth = 80, Height = 20, JawThickness = 10 };
        (SolidMesh body, SolidMesh top) = SceneMeshes.Fixture(clamp, null, ScenePalette.Realistic);
        ConferirSentido(body);
        ConferirSentido(top);
        Assert.Equal(100 * 80 * 20, body.EnclosedVolume(), 3);
        Assert.True(top.Bounds.Max.Z > -40 + 20 + 10 + 8);   // o prisioneiro passa da tira
        Assert.True(TemCor(top, ScenePalette.Realistic.Nut));
    }

    [Fact]
    public void PlacaComTresCastanhasQuandoHaBruto()
    {
        var chuck = new SetupFixture { Kind = SetupFixtureKind.ThreeJawChuck, Width = 160, Depth = 160, Height = 40, Z = -60, JawOpening = 50, JawThickness = 15 };
        var stock = new SetupStock { Kind = SetupStockKind.Round, Diameter = 50, Z = -20, Height = 40 };
        (SolidMesh body, SolidMesh jaws) = SceneMeshes.Fixture(chuck, stock, ScenePalette.Realistic);
        ConferirMalha(body);
        ConferirSentido(body);
        ConferirSentido(jaws);
        Assert.Equal(3 * 2 * 12, jaws.TriangleCount);     // 3 castanhas × 2 caixas × 12 triângulos
        Assert.True(CoresDistintas(jaws) >= 2);           // base e ressalto de contato

        // Corpo com chapa traseira menor, chanfro e rebaixo na face: menos que o cilindro cheio
        double cylinder = Poligono(80) * 40;
        Assert.InRange(body.EnclosedVolume() / cylinder, 0.80, 0.99);
        Assert.True(CoresDistintas(body) >= 3);           // chapa, corpo, face e furos da chave

        (SolidMesh bare, SolidMesh none) = SceneMeshes.Fixture(chuck, null, ScenePalette.Realistic);
        Assert.Equal(0, none.TriangleCount);
        Assert.True(bare.TriangleCount > 0);
    }

    [Fact]
    public void PlacaDoTornoTemRebaixoChanfroEFurosDaChave()
    {
        var stock = new TurningStock(-60, 0, 20);
        (SolidMesh body, SolidMesh jaws) = SceneMeshes.LatheChuck(stock, null, ScenePalette.Realistic);
        ConferirMalha(body);
        ConferirSentido(body);
        ConferirSentido(jaws);
        Assert.True(body.EnclosedVolume() > 0);
        Assert.Equal(3 * 2 * 12, jaws.TriangleCount);
        Assert.True(CoresDistintas(body) >= 3);
        Assert.True(CoresDistintas(jaws) >= 2);
        // A placa fica atrás da peça (a face encosta no menor Z da barra, que no mundo é o X da cena)
        Assert.Equal(-60, body.Bounds.Max.X, 3);
        Assert.True(body.Bounds.Min.X < -60 - 15);
    }

    // ── Câmera ──

    [Fact]
    public void AjustarEnquadraACaixaInteiraEmTodasAsVistas()
    {
        Bounds3 box = Bounds3.Empty.Include(new Point3(-10, 5, -30)).Include(new Point3(140, 80, 2));
        foreach (SceneView view in Enum.GetValues<SceneView>())
        {
            foreach (double aspect in new[] { 0.5, 1.0, 1.8 })
            {
                SceneCamera camera = SceneCamera.Fit(box, view, aspect);
                float[] m = camera.ViewProjection(aspect);
                foreach (double x in new[] { box.Min.X, box.Max.X })
                foreach (double y in new[] { box.Min.Y, box.Max.Y })
                foreach (double z in new[] { box.Min.Z, box.Max.Z })
                {
                    double cx = m[0] * x + m[4] * y + m[8] * z + m[12];
                    double cy = m[1] * x + m[5] * y + m[9] * z + m[13];
                    double cz = m[2] * x + m[6] * y + m[10] * z + m[14];
                    double cw = m[3] * x + m[7] * y + m[11] * z + m[15];
                    Assert.True(cw > 0);
                    Assert.InRange(cx / cw, -1, 1);
                    Assert.InRange(cy / cw, -1, 1);
                    Assert.InRange(cz / cw, -1, 1);
                }
            }
        }
    }

    [Fact]
    public void AjustarOcupaATelaTambemComOCelularEmPe()
    {
        // WEB-UI-01: o canto mais distante do centro chega perto da borda (não sobra tela vazia em volta)
        Bounds3 bar = Bounds3.Empty.Include(new Point3(-25, -25, -90)).Include(new Point3(25, 25, 2));
        foreach (SceneView view in Enum.GetValues<SceneView>())
        {
            foreach (double aspect in new[] { 0.46, 1.0, 1.8 })
            {
                SceneCamera camera = SceneCamera.Fit(bar, view, aspect, lathe: true);
                float[] m = camera.ViewProjection(aspect);
                double widest = 0;
                foreach (double x in new[] { bar.Min.X, bar.Max.X })
                foreach (double y in new[] { bar.Min.Y, bar.Max.Y })
                foreach (double z in new[] { bar.Min.Z, bar.Max.Z })
                {
                    double cx = m[0] * x + m[4] * y + m[8] * z + m[12];
                    double cy = m[1] * x + m[5] * y + m[9] * z + m[13];
                    double cw = m[3] * x + m[7] * y + m[11] * z + m[15];
                    widest = Math.Max(widest, Math.Max(Math.Abs(cx / cw), Math.Abs(cy / cw)));
                }

                Assert.InRange(widest, SceneCamera.FitFill - 0.02, 1);
            }
        }
    }

    [Fact]
    public void VistasProntasEMovimentosDaCamera()
    {
        Bounds3 box = Bounds3.Empty.Include(new Point3(0, 0, 0)).Include(new Point3(100, 50, 20));
        Assert.True(SceneCamera.Fit(box, SceneView.Top, 1).ToEye.Z > 0.99);
        Assert.Equal(-1, SceneCamera.Fit(box, SceneView.Front, 1).ToEye.Y, 9);
        Assert.Equal(1, SceneCamera.Fit(box, SceneView.Side, 1).ToEye.X, 9);

        SceneCamera camera = SceneCamera.Fit(box, SceneView.Isometric, 1);
        Assert.Equal(SceneCamera.MaxElevation, camera.Orbit(0, 500).Elevation);
        Assert.Equal(350, camera.Orbit(-45, 0).Azimuth, 9);
        Assert.Equal(camera.Distance / 2, camera.Zoom(0.5).Distance, 9);

        // Deslocar não muda a direção do olhar, só o alvo (perpendicular a ela)
        SceneCamera moved = camera.Pan(10, 5);
        Point3 delta = moved.Target - camera.Target;
        Assert.Equal(Math.Sqrt(125), delta.DistanceTo(Point3.Origin), 9);
        Point3 back = camera.ToEye;
        Assert.Equal(0, delta.X * back.X + delta.Y * back.Y + delta.Z * back.Z, 9);
    }

    // ── Linhas e cena completa ──

    private const string Programa = """
        O0001
        T1 M6
        G00 X0 Y0 Z5
        G01 Z-2 F100
        G01 X40
        G02 X60 Y20 R20
        G00 X10 Y10
        G00 Z5
        M30
        """;

    private static ToolPath Trajetoria() => MachineExecutor.Execute(GCodeParser.Parse(Programa, Dialect.Fanuc));

    [Fact]
    public void LinhasSeparamAvancoRapidoERapidoNoMaterial()
    {
        ToolPath path = Trajetoria();
        int collided = path.Moves.ToList().FindIndex(m => m.IsRapid && m.End.X == 10);
        (SceneLines feed, SceneLines rapid, SceneLines hit) = SceneLines.FromToolPath(path, [collided]);

        Assert.Equal(SceneRole.FeedPath, feed.Role);
        Assert.True(feed.SegmentCount > 3);                       // o arco vira vários segmentos
        Assert.Equal([collided], hit.MoveOfSegment);
        Assert.DoesNotContain(collided, rapid.MoveOfSegment);
        Assert.Equal(feed.SegmentCount * 6, feed.Positions.Count);
        Assert.All(feed.MoveOfSegment, i => Assert.False(path.Moves[i].IsRapid));
    }

    [Fact]
    public void SoOTrechoAtualApareceSemATrajetoriaInteira()
    {
        ToolPath path = Trajetoria();
        var map = new HeightMap(-10, -10, 200, 60, 1, 0, -10);
        SimulationScene scene = SimulationScene.ForMill(map, path, _ => ToolProfile.Flat(8));
        Assert.DoesNotContain(scene.Lines, l => l.Role == SceneRole.CurrentPath);   // nada até a simulação começar

        int feedMove = path.Moves.ToList().FindIndex(m => !m.IsRapid);
        Assert.True(scene.SetCurrentMove(feedMove));
        SceneLines current = scene.Lines.Single(l => l.Role == SceneRole.CurrentPath);
        Assert.True(current.SegmentCount >= 1);
        Assert.All(current.MoveOfSegment, i => Assert.Equal(feedMove, i));
        Assert.False(scene.SetCurrentMove(feedMove));                                // mesmo trecho: nada a reenviar

        // O trecho é só o movimento atual, bem menor que a trajetória inteira
        SceneLines feed = scene.Lines.Single(l => l.Role == SceneRole.FeedPath);
        Assert.True(current.SegmentCount < feed.SegmentCount + 1);
        Assert.Equal(ScenePalette.Realistic.CurrentPath, scene.Snapshot().Lines.Single(l => l.Role == SceneRole.CurrentPath).Color);

        // Recalcular os rápidos no material não perde o trecho atual
        scene.SetRapidCollisions([]);
        Assert.Contains(scene.Lines, l => l.Role == SceneRole.CurrentPath);

        // -1 apaga
        Assert.True(scene.SetCurrentMove(-1));
        Assert.Equal(0, scene.Lines.Single(l => l.Role == SceneRole.CurrentPath).SegmentCount);
    }

    [Fact]
    public void MaterialFoscoUniformeComPoucaDiferencaDeProfundidade()
    {
        ScenePalette p = ScenePalette.Realistic;
        static double Luma(uint c) => 0.299 * ((c >> 16) & 0xFF) + 0.587 * ((c >> 8) & 0xFF) + 0.114 * (c & 0xFF);
        double spread = Luma(p.Machined(0, 0)) - Luma(p.Machined(1, 0));
        Assert.InRange(spread, 0, 40);                                  // degradê suave, não chapado nem contrastado
        Assert.InRange(Math.Abs(Luma(p.Stock) - Luma(p.Machined(0, 0))), 0, 25);   // bruto e corte da mesma família
    }

    [Fact]
    public void CenaDaFresaAtualizaSoOQueMudouEPosicionaAFerramenta()
    {
        ToolPath path = Trajetoria();
        var map = new HeightMap(-10, -10, 200, 60, 1, 0, -10);
        var setup = new MachiningSetup();
        setup.Fixtures.Add(new SetupFixture { Kind = SetupFixtureKind.Vise, X = -30, Y = -40, Z = -40, Width = 160, Depth = 140, Height = 30 });
        setup.Tools.Add(new SetupTool { Number = 1, Diameter = 8, CuttingLength = 20, HolderLength = 30 });

        SimulationScene scene = SimulationScene.ForMill(map, path, _ => ToolProfile.Flat(8), setup);
        Assert.False(scene.IsLathe);
        Assert.Equal(14, scene.Objects.Count(o => o.Role == SceneRole.Material));  // 200 × 60 células = 7 × 2 blocos
        Assert.Contains(scene.Objects, o => o.Role == SceneRole.FixtureJaw);
        Assert.Empty(scene.Refresh());

        var sim = new MaterialSimulator(map, path.Moves, _ => ToolProfile.Flat(8));
        Assert.Equal(14, scene.Refresh().Count);   // criar o simulador volta o bruto ao início (tudo muda)
        sim.RunToEnd();
        IReadOnlyList<SceneObject> changed = scene.Refresh();
        Assert.NotEmpty(changed);
        Assert.True(changed.Count < 14);   // o programa só corta na metade esquerda
        Assert.All(changed, o => Assert.Equal(SceneRole.Material, o.Role));

        scene.SetTool(1, new Point3(40, 0, -2));
        SceneObject cutter = scene.Objects.Single(o => o.Id == "ferramenta/corte");
        Assert.Equal(new Point3(40, 0, -2), cutter.Offset);
        Assert.Equal(20 + SceneMeshes.ToolShankLength(8) + SceneMeshes.ToolEmbed, cutter.Mesh.Bounds.Max.Z, 4);
        int version = cutter.Version;
        scene.SetTool(1, new Point3(41, 0, -2));
        Assert.Equal(version, cutter.Version);                 // mesma ferramenta: só move

        // Ajustar inclui a morsa (que é maior que o bruto)
        scene.Fit(SceneView.Isometric, 1.5);
        Assert.Equal(-40, scene.Bounds.Min.Z, 6);

        // Modo técnico refaz as malhas e mantém a ferramenta no lugar
        scene.Palette = ScenePalette.Technical;
        Assert.Equal(new Point3(41, 0, -2), scene.Objects.Single(o => o.Id == "ferramenta/corte").Offset);
        foreach (SceneObject o in scene.Objects)
        {
            ConferirMalha(o.Mesh);
        }
    }

    [Fact]
    public void CenaDoTornoTrocaACorteDeUmQuarto()
    {
        var stock = new TurningStock(-40, 0, 15);
        SimulationScene scene = SimulationScene.ForLathe(stock, Trajetoria());
        Assert.True(scene.IsLathe);
        SceneObject part = scene.Objects.Single(o => o.Id == "material/0");
        double quarter = part.Mesh.EnclosedVolume();
        scene.QuarterSection = false;
        Assert.Equal(quarter / 0.75, part.Mesh.EnclosedVolume(), 1);

        stock.Cut(-10, 10, 2, 0);
        Assert.Single(scene.Refresh());
        Assert.True(part.Mesh.EnclosedVolume() < quarter / 0.75);
    }

    [Fact]
    public void FotoDaCenaLevaOsRapidosNoMaterialEmVermelho()
    {
        // G00 descendo dentro do bruto (topo em Z0): colisão
        ToolPath path = MachineExecutor.Execute(GCodeParser.Parse("""
            T1 M6
            G00 X10 Y10 Z5
            G00 Z-3
            G01 X30 F100
            M30
            """, Dialect.Fanuc));
        var map = new HeightMap(0, 0, 50, 30, 1, 0, -10);
        var sim = new MaterialSimulator(map, path.Moves, _ => ToolProfile.Flat(6));
        SimulationScene scene = SimulationScene.ForMill(map, path, _ => ToolProfile.Flat(6));
        sim.RunToEnd();
        scene.Refresh();
        scene.SetRapidCollisions(sim.RapidCollisions);
        Assert.NotEmpty(sim.RapidCollisions);

        SceneSnapshot photo = scene.Snapshot();
        SceneLinesState hit = photo.Lines.Single(l => l.Role == SceneRole.RapidInMaterial);
        Assert.Equal(ScenePalette.Realistic.RapidInMaterial, hit.Color);
        Assert.Equal(6, hit.Positions.Length);                 // um segmento: Z5 → Z-3
        Assert.Equal(-3, hit.Positions[5], 4);
        Assert.Equal(scene.Objects.Count, photo.Objects.Count);
        Assert.All(photo.Objects, o => Assert.Same(scene.Objects.Single(x => x.Id == o.Id).Mesh, o.Mesh));
    }

    // ── Torno 3D (S4) ──

    private static double VolumeDoTorno(TurningStock stock, double fraction)
    {
        static double Area(double r) => 30 * r * r * Math.Sin(2 * Math.PI / 60);
        double sum = 0;
        for (int i = 0; i < stock.Slices; i++)
        {
            float outer = stock.Outer[i], inner = stock.Inner[i];
            if (outer > inner)
            {
                sum += (Area(outer) - Area(inner)) * stock.SliceLength;
            }
        }

        return sum * fraction;
    }

    [Fact]
    public void TornoPerfilDeRevolucaoIgualAoDaSimulacaoComEDemCorte()
    {
        string text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "samples", "torno", "EXEMPLO_TORNO.nc"));
        ToolPath path = MachineExecutor.Execute(GCodeParser.Parse(text, Dialect.Fanuc));
        TurningStock stock = TurningStock.CreateForToolPath(path);
        var sim = new TurningSimulator(stock, path.Moves, _ => 10);
        SimulationScene scene = SimulationScene.ForLathe(stock, path);
        sim.RunToEnd();
        scene.Refresh();

        SolidMesh part = scene.Objects.Single(o => o.Id == "material/0").Mesh;
        ConferirSentido(part);
        Assert.Equal(VolumeDoTorno(stock, 0.75), part.EnclosedVolume(), 0);   // 1/4 removido

        scene.QuarterSection = false;
        part = scene.Objects.Single(o => o.Id == "material/0").Mesh;
        Assert.Equal(VolumeDoTorno(stock, 1), part.EnclosedVolume(), 0);

        // Eixo da peça deitado em X da cena, raio para cima (Z)
        Bounds3 b = part.Bounds;
        Assert.Equal(stock.MinZ, b.Min.X, 3);
        Assert.Equal(stock.MaxZ, b.Max.X, 3);
        Assert.Equal(stock.Radius, b.Max.Z, 3);
    }

    [Fact]
    public void TornoComPlacaInsertoNaPontaELinhasNoPlanoDaPeca()
    {
        var stock = new TurningStock(-60, 0, 20);
        ToolPath path = MachineExecutor.Execute(GCodeParser.Parse("G18 G00 X50 Z5\nG01 X38 Z-20 F0.2\nM30", Dialect.Fanuc),
            new MachineSettings { Machine = MachineKind.Lathe });
        SimulationScene scene = SimulationScene.ForLathe(stock, path);

        SolidMesh jaws = scene.Objects.Single(o => o.Role == SceneRole.FixtureJaw).Mesh;
        Assert.Equal(3 * 2 * 12, jaws.TriangleCount);
        Assert.True(jaws.Bounds.Max.X <= stock.MinZ + 25 + 1e-6);        // prendem a ponta de menor Z
        SolidMesh body = scene.Objects.Single(o => o.Role == SceneRole.Fixture).Mesh;
        Assert.True(body.Bounds.Max.X <= stock.MinZ + 1e-6);            // corpo da placa atrás da barra

        // Ponta do inserto em (raio 19, Z −20) do torno → (−20, 0, 19) na cena
        scene.SetTool(1, new Point3(19, 0, -20));
        SceneObject insert = scene.Objects.Single(o => o.Id == "ferramenta/corte");
        Assert.Equal(new Point3(-20, 0, 19), insert.Offset);

        // A trajetória também vai para o plano da peça na cena
        SceneLines feed = scene.Lines.Single(l => l.Role == SceneRole.FeedPath);
        Assert.Equal(5, feed.PositionArray[0], 4);      // Z5 → X da cena
        Assert.Equal(25, feed.PositionArray[2], 4);     // X50 (diâmetro) → raio 25 para cima
    }
}
