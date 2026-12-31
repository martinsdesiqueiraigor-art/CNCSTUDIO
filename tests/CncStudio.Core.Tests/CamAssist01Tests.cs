using CncStudio.Core.Assist;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;

namespace CncStudio.Core.Tests;

/// <summary>CAM-ASSIST-01: a situação de cada região na fixação aberta. Só fica "já usinada" com a certeza da leitura do Assist.</summary>
public class CamAssist01Tests
{
    private static PartRegion Region(PartSides opens, RegionKind kind = RegionKind.Pocket) => new(kind, "Bolsão 1", [0], opens, 10, 5, 0, 1, new Bounds3(default, new Point3(10, 10, 5)));

    private static PartDone Part(PartDoneState state, string text = "", int fixture = 1) => new(state, fixture, 3, text);

    private static readonly Dictionary<int, int> Two = new() { [1] = 0, [2] = 0 };

    private static RegionMark Mark(PartRegion region, PlanDone? done) => Assert.Single(RegionMarks.Of([region], Two, done));

    private static PlanDone Done(int fixture, params PartDone?[] parts) => new(parts.Index().Where(p => p.Item is not null).ToDictionary(p => p.Index + 1, p => p.Item!), null, fixture);

    [Theory]
    [InlineData(PartSides.ZPlus, RegionState.Available, "por cima · 5")]
    [InlineData(PartSides.ZMinus, RegionState.OtherSide, "abre por baixo")]
    [InlineData(PartSides.XMinus, RegionState.OtherSide, "abre pelo lado X−")]
    [InlineData(PartSides.None, RegionState.Available, "sem lado reto")]
    public void Sem_operacao_vale_o_lado_por_onde_abre(PartSides opens, RegionState state, string text)
    {
        foreach (PlanDone? done in new[] { null, PlanDone.None })
        {
            RegionMark mark = Mark(Region(opens), done);
            Assert.Equal((state, text), (mark.State, mark.Text));
        }
    }

    [Fact]
    public void O_motivo_da_amarela_diz_como_virar()
    {
        Assert.EndsWith("Vire a peça noutra fixação.", Mark(Region(PartSides.ZMinus), null).Why, StringComparison.Ordinal);
        Assert.EndsWith("Deite a peça noutra fixação.", Mark(Region(PartSides.XMinus), null).Why, StringComparison.Ordinal);
    }

    [Fact]
    public void Verde_so_com_todas_as_partes_prontas()
    {
        PartRegion up = Region(PartSides.ZPlus);
        Assert.Equal(new RegionMark(RegionState.Done, "já usinada", "Já usinada: op. 3 desta fixação."), Mark(up, Done(1, Part(PartDoneState.Done), Part(PartDoneState.Done))));
        Assert.Equal(RegionState.Partial, Mark(up, Done(1, Part(PartDoneState.Done), null)).State);
        Assert.Equal(RegionState.Partial, Mark(up, Done(1, Part(PartDoneState.Partial, "Parte já saiu."), Part(PartDoneState.Doubt, "Confira: x"))).State);
        RegionMark doubt = Mark(up, Done(1, Part(PartDoneState.Done), Part(PartDoneState.Doubt, "Confira: só uma prova. O Assist continua sugerindo.")));
        Assert.Equal(new RegionMark(RegionState.Check, "confira", "Confira: só uma prova."), doubt);
    }

    [Fact]
    public void Na_peca_virada_vale_a_leitura_sem_a_sobra_de_cima()
    {
        var done = new PlanDone(new Dictionary<int, PartDone> { [1] = Part(PartDoneState.Doubt, "Confira: há sobra"), [2] = Part(PartDoneState.Done) }, null, 2)
        {
            Faced = new Dictionary<int, PartDone> { [1] = Part(PartDoneState.Done), [2] = Part(PartDoneState.Done) },
        };
        Assert.Equal("Já usinada: fixação 1, op. 3.", Mark(Region(PartSides.ZPlus | PartSides.ZMinus), done).Why);
    }

    [Fact]
    public void A_que_nao_aparece_daqui_usa_a_leitura_da_fixacao_que_a_fez()
    {
        PlanDone By(params PartDone[] parts) => PlanDone.None with { Fixture = 2, Regions = new Dictionary<int, IReadOnlyList<PartDone>> { [0] = parts } };
        Assert.Equal(RegionState.Done, Mark(Region(PartSides.ZMinus), By(Part(PartDoneState.Done))).State);
        Assert.Equal(RegionState.Check, Mark(Region(PartSides.ZMinus), By(Part(PartDoneState.Doubt, "Confira."))).State);
    }

    [Fact]
    public void Sem_certeza_nunca_fica_verde()
    {
        PlanDone unread = PlanDone.None with { NotChecked = "há operação incompleta nesta fixação" };
        Assert.Equal(new RegionMark(RegionState.Check, "confira", "Não conferi se já foi usinada: há operação incompleta nesta fixação."), Mark(Region(PartSides.ZPlus), unread));

        // na fixação 1 nada pode ter saído por baixo; na 2, pode
        Assert.Equal(RegionState.OtherSide, Mark(Region(PartSides.ZMinus), unread).State);
        Assert.Equal(RegionState.Check, Mark(Region(PartSides.ZMinus), unread with { Fixture = 2 }).State);
        Assert.Equal(RegionState.Check, Mark(Region(PartSides.XMinus), PlanDone.None with { SideCuts = true }).State);
        Assert.Equal(RegionState.Check, Mark(Region(PartSides.ZPlus, RegionKind.Unknown), PlanDone.None).State);
    }
}
