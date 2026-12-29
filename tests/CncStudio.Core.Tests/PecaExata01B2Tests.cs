using CncStudio.Core.Assist;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;

namespace CncStudio.Core.Tests;

/// <summary>PECA-EXATA-01B2: o nome digitado de uma região, a regra dele e o campo novo do trabalho. Com a peça F3 os testes estão em CncStudio.Step.Tests.</summary>
public class PecaExata01B2Tests
{
    private static PartRegion Pocket(string name, double x) => new(RegionKind.Pocket, name, [], PartSides.ZPlus, 20, 8, 0, 1, new Bounds3(new Point3(x, 0, -8), new Point3(x + 20, 15, -8))) { Way = PartSides.ZPlus, Place = new Point3(x, 1.23456, 4) };

    private static readonly PartRegion[] Regions = [Pocket("Bolsão 1", 0), Pocket("Bolsão 2", 40)];

    private static readonly RegionName Typed = new("Alojamento", RegionKind.Pocket, new Point3(40, 1.235, 4), 0, 8);

    private static CamJob Job(params RegionName[] names) => new() { Name = "PECA", RegionNames = names };

    [Fact]
    public void O_nome_fica_na_regiao_do_mesmo_lugar_e_o_vazio_volta_ao_do_programa()
    {
        IReadOnlyList<RegionName> names = RegionNames.Rename([], Regions, 1, "  Alojamento ");
        Assert.Equal([Typed], names);
        (IReadOnlyList<PartRegion> named, IReadOnlyList<RegionName> lost) = RegionNames.Apply(Regions, names);
        Assert.Empty(lost);
        Assert.Equal([("Bolsão 1", null), ("Alojamento", "Bolsão 2")], named.Select(r => (r.Name, r.AutoName)));

        names = RegionNames.Rename(names, named, 1, "Mancal"); // troca, não soma
        Assert.Equal("Mancal", Assert.Single(names).Name);
        Assert.Empty(RegionNames.Rename(names, RegionNames.Apply(Regions, names).Regions, 1, ""));
        Assert.Empty(RegionNames.Rename(names, RegionNames.Apply(Regions, names).Regions, 1, "Bolsão 2"));
    }

    [Theory]
    [InlineData("Furo Ø10", "12 mm até o Bolsão 1")]
    [InlineData("Furo Ø10, 12 mm", "até o Bolsão 1")]
    public void Furo_que_sai_num_bolsao_diz_a_fundura_uma_vez_so(string name, string measures)
    {
        var hole = new PartRegion(RegionKind.Hole, name, [], PartSides.ZPlus | PartSides.ZMinus, 10, 12, 10, 1, default) { Way = PartSides.ZPlus, Into = new Dictionary<PartSides, int> { [PartSides.ZPlus] = 0 } };
        Assert.Equal(measures, PartRegions.MeasuresText([Regions[0], hole], hole));
    }

    [Fact]
    public void Peca_mudada_devolve_o_nome_que_nao_achou_a_regiao()
    {
        (IReadOnlyList<PartRegion> named, IReadOnlyList<RegionName> lost) = RegionNames.Apply([Pocket("Bolsão 1", 0), Pocket("Bolsão 2", 41)], [Typed]);
        Assert.Equal([Typed], lost);
        Assert.All(named, r => Assert.Null(r.AutoName));
    }

    [Theory]
    [InlineData("Alojamento", null)]
    [InlineData("", null)]
    [InlineData("bolsão 1", "Já há outra região")]
    [InlineData("Centro: x", "não pode ter")]
    [InlineData("Contorno da peça", "é do programa")]
    [InlineData("12345678901234567890123456789012345678901", "até 40 letras")]
    public void Nome_que_nao_serve_diz_por_que(string typed, string? problem)
    {
        string? said = RegionNames.Problem(Regions, 1, typed);
        Assert.Equal(problem is null, said is null);
        Assert.Contains(problem ?? "", said ?? "", StringComparison.Ordinal);
    }

    [Fact]
    public void Sem_nome_digitado_o_arquivo_nao_ganha_campo_e_com_nome_ele_volta_igual()
    {
        Assert.DoesNotContain("regionNames", CamJobJson.ToJson(Job()), StringComparison.Ordinal);
        string json = CamJobJson.ToJson(Job(Typed));
        JobLoadResult read = CamJobJson.FromJson(json);
        Assert.Empty(read.Warnings);
        Assert.Equal([Typed], read.Job!.RegionNames);
        Assert.Equal(json, CamJobJson.ToJson(read.Job));
        Assert.Equal([Typed], read.Job.Copy().RegionNames);
    }

    [Fact]
    public void Nome_estragado_no_arquivo_e_ignorado_com_aviso_e_os_outros_ficam()
    {
        string json = CamJobJson.ToJson(Job(Typed, Typed with { Name = "Outro" })).Replace("\"Outro\"", "7", StringComparison.Ordinal);
        JobLoadResult read = CamJobJson.FromJson(json);
        Assert.Equal([Typed], read.Job!.RegionNames);
        Assert.Contains(read.Warnings, w => w.StartsWith("Nome de região do arquivo ignorado", StringComparison.Ordinal));
    }

    [Fact]
    public void Os_nomes_valem_em_todas_as_fixacoes_e_vao_uma_vez_so_no_arquivo()
    {
        CamJob job = Job(Typed);
        job.PartStep = CamJobPart.Import("C:/pecas/bloco.step", CamJobStepStockTests.BoxMesh(0, 0, 0, 100, 60, 20), [], true);
        job.Stock = new JobStock(0, 0, 100, 60, 20);
        CamJob second = CamFixtures.Add(job);
        Assert.Equal([Typed], second.RegionNames);
        second.RegionNames = [Typed with { Name = "Mancal" }];
        Assert.All(CamFixtures.All(second), j => Assert.Equal("Mancal", Assert.Single(j.RegionNames).Name));
        string json = CamJobJson.ToJson(second);
        Assert.Equal(2, json.Split("regionNames").Length);
        Assert.All(CamFixtures.All(CamJobJson.FromJson(json).Job!), j => Assert.Equal("Mancal", Assert.Single(j.RegionNames).Name));
    }

    [Fact]
    public void Trocar_um_nome_vence_o_plano_sem_esquecer_as_escolhas()
    {
        var input = new PlanInput([], 20, null, []) { Regions = Regions };
        PlanStamp before = PlanStamp.Of(input), after = PlanStamp.Of(input with { Regions = RegionNames.Apply(Regions, [Typed]).Regions });
        Assert.Equal(before.Drawing, after.Drawing);
        Assert.NotEqual(before, after);
        Assert.Equal(before, PlanStamp.Of(input with { Regions = [.. Regions] }));
    }
}
