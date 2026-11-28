using CncStudio.Core.Cam;
using CncStudio.Core.Geometry;
using CncStudio.Core.Simulation;
using Xunit.Abstractions;

namespace CncStudio.Core.Tests;

/// <summary>CAM-RESTO-01: desbaste de resto (corta só o material que sobrou das operações anteriores).</summary>
public class CamResto01Tests(ITestOutputHelper output)
{
    private static string Dir => Path.Combine(AppContext.BaseDirectory, "trabalhos-referencia");

    private static CamJob Load(string name)
    {
        JobLoadResult loaded = CamJobJson.FromJson(File.ReadAllText(Path.Combine(Dir, name + ".casillas-job")).Replace("\r\n", "\n"));
        Assert.True(loaded.Ok, loaded.Error);
        return loaded.Job!;
    }

    private static ToolBank Bank() => new("fresa", "Fresa", ToolBankMachine.Mill)
    {
        Tools =
        [
            new BankTool(1) { Name = "Fresa D20", Diameter = 20, Type = BankToolType.EndMill },
            new BankTool(2) { Name = "Fresa D6", Diameter = 6, Type = BankToolType.EndMill },
        ],
    };

    private static readonly Point2[] Corners = [new(0, 0), new(60, 0), new(60, 40), new(0, 40)];

    // bloco 70 × 50; bolsão no retângulo 60 × 40 de cantos vivos (contorno 0), Z0 a Z−6, passe 3
    private static CamJob Job(double firstWall = 0, double restThin = 0.3, bool rest = true, bool withFirst = true)
    {
        CamJob job = Load("fresa-bloco-siemens");
        CamOperationSpec pocket = job.Operations[2] with { ContourIndex = 0, Levels = new CamLevels(50, 2, 0, -6, 3) };
        var adaptive = new PocketParams(60, firstWall)
        {
            Strategy = PocketStrategy.Adaptive, Entry = PocketEntry.Helix, HelixDiameter = 24, HelixPitch = 1, OptimalLoad = 4,
        };
        CamOperationSpec first = pocket with { Tool = new CamTool(1, 20, 3000, 800, 300, "Fresa D20"), PocketParams = adaptive };
        CamOperationSpec second = pocket with
        {
            Tool = new CamTool(2, 6, 6000, 600, 200, "Fresa D6"),
            PocketParams = new PocketParams(60, 0)
            {
                Strategy = PocketStrategy.Adaptive, Entry = rest ? PocketEntry.Default : PocketEntry.Helix, HelixDiameter = 8, HelixPitch = 1,
                OptimalLoad = 1.5, Rest = rest, RestThin = restThin,
            },
        };
        job.Operations.Clear();
        if (withFirst)
        {
            job.Operations.Add(first);
        }

        job.Operations.Add(second);
        return job;
    }

    private static IEnumerable<ToolMove> Cuts(CamOperation op, double topZ) => op.Moves.Where(m => m.Kind != MoveKind.Rapid && m.Z < topZ - 1e-6);

    private static double Length(CamOperation op) =>
        op.Moves.Zip(op.Moves.Skip(1)).Where(t => t.Second.Kind != MoveKind.Rapid).Sum(t => t.First.XY.DistanceTo(t.Second.XY));

    private static double NearestCorner(Point2 p) => Corners.Min(c => c.DistanceTo(p));

    [Fact]
    public void Resto_corta_so_os_cantos_que_a_fresa_grande_deixou()
    {
        JobBuild build = CamJobBuilder.Build(Job(), null, Bank());
        Assert.True(build.Ok, string.Join("; ", build.Errors));
        CamOperation rest = build.Operations[1];
        Assert.Equal("Desbaste de resto", rest.Name);
        double far = Cuts(rest, 0).Max(m => NearestCorner(m.XY));
        output.WriteLine($"mais longe de um canto: {far:0.###} mm; {rest.Moves.Count} movimentos; {Length(rest):0} mm");
        // o canto vivo deixado pela Ø20 cabe a ~10 mm do vértice; a Ø6 nunca anda no miolo já limpo
        Assert.True(far < 14, $"cortou longe dos cantos: {far}");
        Assert.All(Corners, c => Assert.Contains(Cuts(rest, 0), m => c.DistanceTo(m.XY) < 8));

        // um adaptativo inteiro com a mesma Ø6 refaz o bolsão: muito mais caminho
        JobBuild whole = CamJobBuilder.Build(Job(rest: false), null, Bank());
        Assert.True(whole.Ok, string.Join("; ", whole.Errors));
        Assert.True(Length(rest) < Length(whole.Operations[1]) / 5, $"{Length(rest):0} × {Length(whole.Operations[1]):0}");
        Assert.Contains(build.Warnings, w => w.Contains("resto em 4 região(ões)"));
        Assert.Contains(build.Warnings, w => w.Contains("o resto vem da simulação do bruto") && w.Contains("confira na simulação"));
    }

    [Fact]
    public void Resto_desce_sempre_no_limpo()
    {
        CamJob job = Job();
        JobBuild build = CamJobBuilder.Build(job, null, Bank());
        Assert.True(build.Ok, string.Join("; ", build.Errors));
        CamStockTimeline timeline = CamStockTimeline.Compute(job, null, Bank());
        Assert.True(timeline.ShowAfter(0));
        HeightMap map = timeline.Map!;
        Point3 zero = CamJobZero.Position(job)!.Value;
        IReadOnlyList<ToolMove> m = build.Operations[1].Moves;
        int plunges = 0;
        for (int k = 1; k < m.Count; k++)
        {
            // descida em avanço no mesmo XY: ali o bruto depois da operação 1 já está no nível ou abaixo
            if (m[k].Kind == MoveKind.Feed && m[k].Z < m[k - 1].Z - 1e-6 && m[k].XY.DistanceTo(m[k - 1].XY) < 1e-6)
            {
                plunges++;
                double top = map.GetHeightAt(m[k].X - zero.X, m[k].Y - zero.Y) + zero.Z;
                Assert.True(top <= m[k].Z + 0.01, $"desceu em ({m[k].X:0.##}, {m[k].Y:0.##}) até Z{m[k].Z} com material em Z{top:0.###}");
            }
        }

        Assert.True(plunges > 0);
    }

    [Fact]
    public void Resto_mais_fino_que_o_digitado_fica()
    {
        // a Ø20 deixa 0,6 na parede: com "ignorar mais fino que 1" a Ø6 só vai aos cantos; com 0,3 passa a parede inteira
        JobBuild coarse = CamJobBuilder.Build(Job(firstWall: 0.6, restThin: 1), null, Bank());
        Assert.True(coarse.Ok, string.Join("; ", coarse.Errors));
        Assert.True(Cuts(coarse.Operations[1], 0).Max(m => NearestCorner(m.XY)) < 14);

        JobBuild fine = CamJobBuilder.Build(Job(firstWall: 0.6, restThin: 0.3), null, Bank());
        Assert.True(fine.Ok, string.Join("; ", fine.Errors));
        // com 1 sobram só os 4 cantos; com 0,3 a faixa da parede junta tudo numa região só
        Assert.Contains(coarse.Warnings, w => w.Contains("resto em 4 região(ões)"));
        Assert.Contains(fine.Warnings, w => w.Contains("resto em 1 região(ões)"));
    }

    [Fact]
    public void Sem_bruto_por_operacao_o_resto_nao_gera()
    {
        // ferramenta sem forma no banco antes do resto: o bruto simulado não é confiável
        JobBuild noBank = CamJobBuilder.Build(Job(), null);
        Assert.False(noBank.Ok);
        Assert.Contains(noBank.Errors, e => e.Contains("Operação 2") && e.Contains("forma da ferramenta T1"));
        Assert.Equal("", noBank.Program);

        // sem bruto no trabalho
        CamJob job = Job();
        job.Stock = null;
        JobBuild noStock = CamJobBuilder.Build(job, null, Bank());
        Assert.False(noStock.Ok);
        Assert.Contains(noStock.Errors, e => e.Contains("resto indisponível"));

        // fora do trabalho (sem a ordem): o motor recusa
        CamOperationSpec s = Job().Operations[1];
        OperationResult alone = CamJobBuilder.BuildOne(Job(), s, null);
        Assert.Equal(CamOperations.RestUnavailable, alone.Error);
    }

    [Fact]
    public void Resto_sem_lado_limpo_pede_a_helice_e_nunca_invade_a_parede()
    {
        // sem operação antes, o bolsão inteiro é resto e não há onde descer no limpo
        JobBuild closed = CamJobBuilder.Build(Job(withFirst: false), null, Bank());
        Assert.False(closed.Ok);
        Assert.Contains(closed.Errors, e => e.Contains("não tem lado limpo") && e.Contains("hélice"));

        CamJob job = Job(withFirst: false);
        job.Operations[0] = job.Operations[0] with { PocketParams = job.Operations[0].PocketParams! with { Entry = PocketEntry.Helix } };
        JobBuild build = CamJobBuilder.Build(job, null, Bank());
        Assert.True(build.Ok, string.Join("; ", build.Errors));
        // centro da Ø6 sempre a ≥ 3 mm das paredes do retângulo 60 × 40
        Assert.All(Cuts(build.Operations[0], 0), m => Assert.True(m.X >= 3 - 0.01 && m.X <= 57 + 0.01 && m.Y >= 3 - 0.01 && m.Y <= 37 + 0.01, $"({m.X}, {m.Y})"));
    }

    [Fact]
    public void Campo_vazio_e_arquivo()
    {
        CamOperationSpec s = Job().Operations[1] with { PocketParams = Job().Operations[1].PocketParams! with { Rest = false } };
        CamOperationSpec on = CamJobInfo.WithRest(s, true);
        Assert.Equal("Desbaste de resto", CamJobInfo.KindName(on));
        Assert.Contains(CamJobInfo.RestThinField, CamJobInfo.MissingFields(on));
        Assert.Contains("Falta Ignorar resto mais fino que", CamJobInfo.MissingError(on));
        // desligado, o campo não conta
        Assert.DoesNotContain(CamJobInfo.RestThinField, CamJobInfo.MissingFields(CamJobInfo.WithRest(on, false)));

        CamJob job = Job(restThin: 0.4);
        JobLoadResult again = CamJobJson.FromJson(CamJobJson.ToJson(job));
        Assert.True(again.Ok, again.Error);
        PocketParams p = again.Job!.Operations[1].PocketParams!;
        Assert.True(p.Rest);
        Assert.Equal(0.4, p.RestThin, 9);
        Assert.Null(p.RestMaterial);
        Assert.False(again.Job.Operations[0].PocketParams!.Rest);
        Assert.Equal(CamJobBuilder.Build(job, null, Bank()).Program, CamJobBuilder.Build(again.Job, null, Bank()).Program);
    }

    [Fact]
    public void Item_do_menu_nasce_resto_pelo_limpo_com_campos_vazios()
    {
        CamPaletteItem item = CamPalette.VisibleGroups.SelectMany(g => g.Items).Single(i => i.Id == CamPalette.RestId);
        CamOperationSpec s = CamPalette.NewOperation(item, 0)!;
        Assert.Equal("Desbaste de resto", CamJobInfo.KindName(s));
        Assert.Equal(PocketStrategy.Adaptive, s.PocketParams!.Strategy);
        Assert.True(s.PocketParams.Rest);
        Assert.Equal(PocketEntry.Default, s.PocketParams.Entry);
        IReadOnlyList<string> missing = CamJobInfo.MissingFields(s);
        Assert.Contains(CamJobInfo.AdaptiveLoadField, missing);
        Assert.Contains(CamJobInfo.RestThinField, missing);
        // pelo limpo: a hélice não conta
        Assert.DoesNotContain(CamJobInfo.HelixDiameterField, missing);
        // o menu da faixa não ganha botão de tipo novo (é variante do Bolsão)
        Assert.DoesNotContain(CamPalette.VisibleGroups.SelectMany(CamPalette.OperationItems), i => i.Id == CamPalette.RestId);

        // desligar o resto volta ao adaptativo com hélice vazia; trocar a estratégia tira o resto
        CamOperationSpec off = CamJobInfo.WithRest(s, false);
        Assert.False(off.PocketParams!.Rest);
        Assert.Equal(PocketEntry.Helix, off.PocketParams.Entry);
        Assert.Contains(CamJobInfo.HelixDiameterField, CamJobInfo.MissingFields(off));
        Assert.DoesNotContain(CamJobInfo.RestThinField, off.MissingFields);
        CamOperationSpec rings = CamPalette.WithStrategy(s, PocketStrategy.Rings);
        Assert.False(rings.PocketParams!.Rest);
        Assert.Equal("Bolsão", CamJobInfo.KindName(rings));
    }
}
