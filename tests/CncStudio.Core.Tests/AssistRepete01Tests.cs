using CncStudio.Core.Assist;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;

namespace CncStudio.Core.Tests;

/// <summary>ASSIST-REPETE-01: o Assist não repete o que já foi usinado nesta fixação ou nas anteriores. Os casos são os da prova da ficha.</summary>
public class AssistRepete01Tests
{
    private const int N = 48;

    private static Point3 Sq(double cx, double cy, double h, int i, double z)
    {
        double a = 2 * Math.PI * i / N, c = Math.Cos(a), s = Math.Sin(a), m = Math.Max(Math.Abs(c), Math.Abs(s));
        return new Point3(Math.Round(cx + (h * c / m), 9), Math.Round(cy + (h * s / m), 9), z);
    }

    private static Point3 Ci(double cx, double cy, double r, int i, double z) => new(cx + (r * Math.Cos(2 * Math.PI * i / N)), cy + (r * Math.Sin(2 * Math.PI * i / N)), z);

    /// <summary>200 × 40 × 20, uma célula de 40 mm para cada: furo Ø10 passante, furo Ø30 passante, furo cego Ø10 × 8, célula cheia (a janela tem teste próprio, na PECA-EXATA-01B1) e rebaixo Ø30 × 8 com furo Ø10.</summary>
    private static TriangleMesh Part()
    {
        var t = new List<(Point3, Point3, Point3)>();
        void Quad(Point3 a, Point3 b, Point3 c, Point3 d)
        {
            t.Add((a, b, c));
            t.Add((a, c, d));
        }

        void Around(Action<int, int> side)
        {
            for (int k = 0; k < N; k++)
            {
                side(k, (k + 1) % N);
            }
        }

        const double cy = 20;
        for (int f = 0; f < 5; f++)
        {
            double cx = 20 + (40 * f);
            Func<int, double, Point3> Round(double r) => (i, z) => Ci(cx, cy, r, i, z);
            Func<int, double, Point3> square = (i, z) => Sq(cx, cy, 20, i, z);
            void Ring(Func<int, double, Point3> o, Func<int, double, Point3> i, double z, bool up) => Around((k, m) =>
            {
                if (up)
                {
                    Quad(o(k, z), o(m, z), i(m, z), i(k, z));
                }
                else
                {
                    Quad(o(m, z), o(k, z), i(k, z), i(m, z));
                }
            });
            void Disc(Func<int, double, Point3> e, double z, bool up) => Around((k, m) => t.Add(up ? (new Point3(cx, cy, z), e(k, z), e(m, z)) : (new Point3(cx, cy, z), e(m, z), e(k, z))));
            void Wall(Func<int, double, Point3> p, double z0, double z1) => Around((k, m) => Quad(p(m, z0), p(k, z0), p(k, z1), p(m, z1)));
            if (f is 0 or 1)
            {
                Func<int, double, Point3> hole = f == 0 ? Round(5) : Round(15);
                Ring(square, hole, 20, true);
                Ring(square, hole, 0, false);
                Wall(hole, 0, 20);
            }
            else if (f == 3)
            {
                Disc(square, 20, true);
                Disc(square, 0, false);
            }
            else if (f == 2)
            {
                Ring(square, Round(5), 20, true);
                Disc(square, 0, false);
                Wall(Round(5), 12, 20);
                Disc(Round(5), 12, true);
            }
            else
            {
                Ring(square, Round(15), 20, true);
                Wall(Round(15), 12, 20);
                Ring(Round(15), Round(5), 12, true);
                Wall(Round(5), 0, 12);
                Ring(square, Round(5), 0, false);
            }

            Around((k, m) =>
            {
                Point3 a = Sq(cx, cy, 20, k, 0), b = Sq(cx, cy, 20, m, 0);
                double middle = (a.X + b.X) / 2;
                if ((f > 0 && Math.Abs(middle - (cx - 20)) < 1e-6) || (f < 4 && Math.Abs(middle - (cx + 20)) < 1e-6))
                {
                    return; // a parede entre duas células não existe
                }

                Quad(a, b, new Point3(b.X, b.Y, 20), new Point3(a.X, a.Y, 20));
            });
        }

        return new TriangleMesh(t);
    }

    private static readonly TriangleMesh Raw = Part();

    private static readonly ToolBank Bank = new("b", "b", ToolBankMachine.Mill)
    {
        Tools = [.. PlanBank.Full, new BankTool(6) { Name = "Cabeçote 50", Type = BankToolType.FaceMill, Diameter = 50, CuttingLength = 60 }],
    };

    private static readonly MachineProfile Machine = new() { Name = "Morsa", ParkY = 0 };

    private const int Outline = 0;

    private static CamJob First(double under = 0) => new()
    {
        Name = "P", Dialect = CamDialect.Fanuc, ProgramNumber = 1, WorkOffset = 54, AsksCenter = true, PartHeight = 20, Zero = new JobZero(ZeroPoint.Center, ZeroLevel.Top),
        PartStep = CamJobPart.Import("C:/p.step", Raw, [], true),
        StockShape = new JobStockShape(StockShapeKind.Margins) { XMinus = 3, XPlus = 3, YMinus = 3, YPlus = 3, ZTop = 0, ZBottom = under },
    };

    /// <summary>A peça lida como a tela lê: na posição da fixação aberta.</summary>
    private static StepPlanDrawing Drawing(CamJob job)
    {
        TriangleMesh placed = CamJobPart.Place(Raw, job.PartStep!.Turns, job.PartStep.TopAtZero);
        return StepPlanSource.FromMesh(MeshFeatures.Analyze(placed), placed.Bounds);
    }

    private static PlanInput Input(CamJob job, StepPlanDrawing d) => new(d.Contours, d.Thickness, AssistLibrary.Defaults().Materials[3], Bank.Tools)
    {
        Depths = d.Depths, Pockets = d.Pockets, PartThickness = d.Thickness, Stock = CamJobStock.BlockBox(job), JobOperations = job.Operations,
    };

    /// <summary>Põe o plano no trabalho, como o Aplicar (na revisão, o furo passante ganha a ponta).</summary>
    private static void Apply(CamJob job, StepPlanDrawing d, IEnumerable<CamOperationSpec> operations)
    {
        int offset = job.Contours.Count;
        job.Contours.AddRange(d.Contours);
        job.Operations.AddRange(operations.Select(o => StepPlanSource.Shift(o, offset)).Select(o => o.Drill is { } drill && o.Levels.BottomZ <= -19.99 ? o with { Drill = drill with { TipThrough = true } } : o));
    }

    /// <summary>A 1ª fixação com tudo o que o Assist sugere.</summary>
    private static CamJob Planned(double under = 0)
    {
        CamJob job = First(under);
        StepPlanDrawing d = Drawing(job);
        Apply(job, d, AssistPlanner.Plan(Input(job, d)).Operations);
        return job;
    }

    private static void Change(CamJob job, Func<CamOperationSpec, CamOperationSpec> change)
    {
        for (int i = 0; i < job.Operations.Count; i++)
        {
            job.Operations[i] = change(job.Operations[i]);
        }
    }

    private static CamJob Next(CamJob job, params ModelTurn[] turns)
    {
        job = CamFixtures.Add(job);
        CamFixtures.SetTurns(job, turns);
        CamFixtures.Confirm(job);
        job.WorkOffset = CamFixtures.NextFree(job);
        job.Zero = new JobZero(ZeroPoint.Center, ZeroLevel.Top);
        return job;
    }

    private static PlanDone Read(CamJob job) => PlanDone.Read(job, Drawing(job), Machine, Bank, Raw);

    /// <summary>O contorno do furo de centro X e Ø dados.</summary>
    private static int At(CamJob job, double x, double diameter) => Drawing(job).Contours.Select((c, i) => (c, i)).Single(c => c.c.BoundsXY() is var b
        && Math.Abs(((b.MinX + b.MaxX) / 2) - x) < 0.1 && Math.Abs(b.MaxX - b.MinX - diameter) < 0.1).i;

    private static void AllAre(PartDoneState state, PlanDone done, CamJob job)
    {
        Assert.Null(done.NotChecked);
        Assert.Equal([Outline, .. new[] { At(job, 20, 10), At(job, 180, 10), At(job, 60, 30) }.Order()], done.Parts.Keys.Order());
        Assert.All(done.Parts.Values, p => Assert.Equal(state, p.State));
    }

    // ---- S1: o que está pronto

    [Fact]
    public void Tudo_feito_na_primeira_esta_pronto_na_peca_virada()
    {
        CamJob job = Next(Planned(), ModelTurn.Flip);
        PlanDone done = Read(job);
        AllAre(PartDoneState.Done, done, job);
        Assert.Equal("fixação 1, op. 1", done.Where(done.Parts[At(job, 20, 10)]));
        Assert.Equal("fixação 1, op. 6", done.Where(done.Parts[Outline]));
    }

    [Fact]
    public void Parou_no_meio_nao_esta_pronto()
    {
        CamJob job = Planned();
        Change(job, o => o.Levels.BottomZ < -10 ? o with { Levels = o.Levels with { BottomZ = -10 }, Drill = o.Drill is { } d ? d with { TipThrough = false } : null } : o);
        job = Next(job, ModelTurn.Flip);
        PlanDone done = Read(job);
        AllAre(PartDoneState.Partial, done, job);
        Assert.Contains("parou 10 mm antes do fim", done.Parts[Outline].Text);
    }

    [Fact]
    public void Furo_so_marcado_nao_esta_pronto()
    {
        CamJob job = Planned();
        job.Operations.RemoveAll(o => o.Kind != JobOpKind.Drilling);
        Change(job, o => o with { Levels = o.Levels with { BottomZ = -2 }, Drill = new DrillSpec { TipAngle = 118 } });
        job = Next(job, ModelTurn.Flip);
        PlanDone done = Read(job);
        Assert.Equal(2, done.Parts.Count);
        Assert.All(done.Parts.Values, p => Assert.Equal(PartDoneState.Partial, p.State));
    }

    [Fact]
    public void Broca_menor_que_a_simulacao_ve_sai_como_parte_feita()
    {
        CamJob job = Planned();
        Change(job, o => o.Kind == JobOpKind.Drilling ? o with { Tool = o.Tool with { Diameter = 6 } } : o);
        job = Next(job, ModelTurn.Flip);
        PartDone hole = Read(job).Parts[At(job, 20, 10)];
        Assert.Equal(PartDoneState.Partial, hole.State);
        Assert.Contains("passou a broca Ø6 aqui", hole.Text);
    }

    [Fact]
    public void Falta_pequena_que_a_simulacao_nao_ve_fica_em_duvida()
    {
        CamJob job = Planned();
        Change(job, o => o.Kind == JobOpKind.Drilling ? o with { Tool = o.Tool with { Diameter = 9.8 } } : o.Kind == JobOpKind.Contour ? o with { ContourParams = o.ContourParams! with { Allowance = 0.3 } } : o);
        job = Next(job, ModelTurn.Flip);
        PlanDone done = Read(job);
        Assert.Equal((PartDoneState.Doubt, PartDoneState.Doubt, PartDoneState.Done), (done.Parts[At(job, 20, 10)].State, done.Parts[Outline].State, done.Parts[At(job, 60, 30)].State));
        Assert.Contains("a fixação 1, op. 1, passou a broca Ø9,8 aqui", done.Parts[At(job, 20, 10)].Text);
        Assert.Contains("deixou 0,3 mm de sobremetal", done.Parts[Outline].Text);
    }

    [Fact]
    public void Sem_a_ponta_passar_o_furo_fica_em_duvida()
    {
        CamJob job = Planned();
        Change(job, o => o.Drill is { TipThrough: true } d ? o with { Drill = d with { TipThrough = false } } : o);
        job = Next(job, ModelTurn.Flip);
        Assert.NotEqual(PartDoneState.Done, Read(job).Parts[At(job, 20, 10)].State);
    }

    [Fact]
    public void Na_mesma_fixacao_o_que_ja_foi_feito_esta_pronto()
    {
        CamJob job = Planned();
        PlanDone done = Read(job);
        Assert.Equal(6, done.Parts.Count);
        Assert.All(done.Parts.Values, p => Assert.Equal(PartDoneState.Done, p.State));
        Assert.Equal("op. 6 desta fixação", done.Where(done.Parts[Outline]));
        // a operação desligada não conta
        job.Operations[0] = job.Operations[0] with { Enabled = false };
        Assert.Equal(5, Read(job).Parts.Count);
    }

    [Fact]
    public void Sobra_em_cima_pede_para_facear_antes()
    {
        CamJob job = Next(Planned(under: 3), ModelTurn.Flip);
        PlanDone done = Read(job);
        AllAre(PartDoneState.Doubt, done, job);
        Assert.All(done.Parts.Values, p => Assert.Contains("faceie antes", p.Text));

        job.Contours.Add(Contour.Rectangle(-8, -8, 216, 56));
        job.Operations.Add(new CamOperationSpec(JobOpKind.Facing, new CamTool(20, 50, 2000, 600, 200) { F = 6 }, new CamLevels(30, 5, 3, 0, 3)) { ContourIndex = 0, FacingStepOverPercent = 60 });
        AllAre(PartDoneState.Done, Read(job), job);
    }

    [Fact]
    public void Peca_virada_de_lado_nao_confunde_as_partes()
    {
        CamJob job = Next(Planned(), ModelTurn.XMinus90);
        // o contorno visto de lado é outro; o bruto já está na medida dele: dúvida, nunca pronto
        Assert.DoesNotContain(Read(job).Parts.Values, p => p.State == PartDoneState.Done);

        job = Next(job, ModelTurn.XMinus90); // agora está virada 180° desde a primeira
        Assert.Equal(4, Read(job).Parts.Values.Count(p => p.State == PartDoneState.Done && p.Fixture == 1));
    }

    [Fact]
    public void Sem_o_bruto_diz_que_nao_conferiu()
    {
        CamJob job = Planned();
        job.SetStock(null, null);
        PlanDone done = Read(job);
        Assert.Empty(done.Parts);
        Assert.NotNull(done.NotChecked);
    }

    [Fact]
    public void A_chave_so_muda_com_o_que_foi_usinado()
    {
        Assert.Equal("", PlanDone.KeyOf(First()));
        CamJob job = Next(Planned(), ModelTurn.Flip);
        string key = PlanDone.KeyOf(job);
        job.Operations.Add(new CamOperationSpec(JobOpKind.Facing, new CamTool(20, 50, 2000, 600, 200), new CamLevels(30, 5, 3, 0, 3)) { Enabled = false });
        Assert.Equal(key, PlanDone.KeyOf(job));
        job = CamFixtures.Open(job, 0);
        job.Operations[0] = job.Operations[0] with { Label = "Outro nome", Color = 3 };
        Assert.Equal(key, PlanDone.KeyOf(CamFixtures.Open(job, 1)));
        job.Operations[0] = job.Operations[0] with { Tool = job.Operations[0].Tool with { Diameter = 9.8 } };
        Assert.NotEqual(key, PlanDone.KeyOf(CamFixtures.Open(job, 1)));
    }

    [Fact]
    public void Fixacao_nova_ainda_sem_zero_tambem_e_conferida()
    {
        CamJob job = Next(Planned(), ModelTurn.Flip);
        string key = PlanDone.KeyOf(job);
        job.Zero = new JobZero(null, null);
        AllAre(PartDoneState.Done, Read(job), job);
        Assert.Null(job.Zero.Point); // o trabalho não ganha zero sozinho
        Assert.Equal(key, PlanDone.KeyOf(job)); // escolher o zero depois não vence o plano
    }

    // ---- S2: o plano

    private static PlanResult Plan(CamJob job, Dictionary<string, string>? choices = null)
    {
        StepPlanDrawing d = Drawing(job);
        return AssistPlanner.Plan(Input(job, d) with { Done = PlanDone.Read(job, d, Machine, Bank, Raw), DoneKey = PlanDone.KeyOf(job), Choices = choices });
    }

    [Fact]
    public void Tudo_pronto_deixa_o_plano_vazio_e_mostra_o_que_ficou_fora()
    {
        CamJob job = Next(Planned(), ModelTurn.Flip);
        PlanResult plan = Plan(job);
        Assert.False(plan.Ok);
        Assert.Empty(plan.LeftOut);
        Assert.Equal(3, plan.Strategies.Count); // os 2 furos Ø10 (alturas diferentes) no mesmo cartão, o Ø30 e o contorno
        Assert.All(plan.Strategies, c => Assert.True(c.Skipped && c.Options[0] is { Id: PlanOptionIds.Skip, Recommended: true }));
        Assert.StartsWith("Nada a sugerir nesta posição", plan.Notes[0]);
        Assert.Contains("Furo Ø30 passante (fixação 1, op. 4)", plan.AlreadyDone);
        Assert.Contains("Contorno da peça (fixação 1, op. 6)", plan.AlreadyDone);
        Assert.DoesNotContain(plan.Notes, n => n.Contains("a peça solta no fim"));
    }

    [Fact]
    public void Escolher_a_estrategia_faz_de_novo()
    {
        CamJob job = Next(Planned(), ModelTurn.Flip);
        PlanChoice holes = Plan(job).Strategies.Single(c => c.Key.StartsWith("furos:", StringComparison.Ordinal));
        PlanResult again = Plan(job, new() { [holes.Key] = PlanOptionIds.Drill, ["contorno"] = PlanOptionIds.Contour });
        Assert.Equal([JobOpKind.Drilling, JobOpKind.Drilling, JobOpKind.Contour], again.Operations.Select(o => o.Kind));
        Assert.Single(again.AlreadyDone);
    }

    [Fact]
    public void Na_duvida_continua_sugerindo_com_aviso_e_da_para_tirar()
    {
        CamJob job = Planned();
        Change(job, o => o.Kind == JobOpKind.Drilling ? o with { Tool = o.Tool with { Diameter = 9.8 } } : o);
        job = Next(job, ModelTurn.Flip);
        PlanResult plan = Plan(job);
        PlanChoice holes = plan.Strategies.Single(c => c.Key.StartsWith("furos:", StringComparison.Ordinal));
        Assert.Equal((2, PlanOptionIds.Drill), (plan.Operations.Count, holes.Chosen));
        Assert.StartsWith("Confira a medida: a fixação 1, op.", holes.Check);
        Assert.Null(holes.DoneBy);
        PlanResult without = Plan(job, new() { [holes.Key] = PlanOptionIds.Skip });
        Assert.Empty(without.Operations);
        Assert.Contains(without.AlreadyDone, d => d.EndsWith("(conferido por você)", StringComparison.Ordinal));
    }

    [Fact]
    public void Pela_metade_sugere_a_altura_toda()
    {
        CamJob job = Planned();
        Change(job, o => o.Levels.BottomZ < -10 ? o with { Levels = o.Levels with { BottomZ = -10 }, Drill = o.Drill is { } d ? d with { TipThrough = false } : null } : o);
        job = Next(job, ModelTurn.Flip);
        PlanResult plan = Plan(job);
        Assert.Empty(plan.AlreadyDone);
        Assert.Equal(4, plan.Operations.Count);
        Assert.Equal(-20, plan.Operations[^1].Levels.BottomZ);
        Assert.All(plan.Strategies, c => Assert.StartsWith("Parte já saiu", c.Check));
    }

    [Fact]
    public void Fura_so_os_que_faltam_do_mesmo_diametro()
    {
        CamJob job = Planned();
        job.Operations.RemoveAt(0); // o passante do X 20
        job = Next(job, ModelTurn.Flip);
        PlanResult plan = Plan(job);
        CamOperationSpec only = Assert.Single(plan.Operations);
        Assert.Equal(At(job, 20, 10), only.ContourIndex);
        Assert.Equal(2, plan.Strategies.Count(c => c.Key.StartsWith("furos:", StringComparison.Ordinal)));
    }

    [Fact]
    public void Furo_em_bolsao_pronto_comeca_no_fundo_do_bolsao()
    {
        // na mesma fixação: o rebaixo Ø30 × 8 está pronto e o furo Ø10 dentro dele não. Uma broca de 16 mm de corte alcança os 12 + a ponta
        CamJob job = Planned();
        job.Operations.RemoveAll(o => o.ContourIndex == At(job, 180, 10));
        StepPlanDrawing d = Drawing(job);
        PlanInput input = Input(job, d) with { Done = PlanDone.Read(job, d, Machine, Bank, Raw), Tools = [.. PlanBank.Full.Select(t => t.Number == 5 ? t with { CuttingLength = 16 } : t)] };
        PlanResult plan = AssistPlanner.Plan(input);
        Assert.Empty(plan.LeftOut);
        Assert.Equal(At(job, 180, 10), Assert.Single(plan.Operations).ContourIndex);
        Assert.NotEmpty(AssistPlanner.Plan(input with { Done = null }).LeftOut); // o passante de 20 não cabe na broca: só some porque está pronto
    }

    [Fact]
    public void Sem_nada_usinado_o_plano_e_o_de_sempre()
    {
        CamJob job = First();
        StepPlanDrawing d = Drawing(job);
        PlanResult before = AssistPlanner.Plan(Input(job, d)), now = Plan(job);
        Assert.Equal(before.OperationsStamp, now.OperationsStamp);
        Assert.Equal(before.Notes, now.Notes);
        Assert.Equal(before.Strategies.Select(c => c.Key), now.Strategies.Select(c => c.Key));
        Assert.All(now.Strategies, c => Assert.True(c.DoneBy is null && c.Check is null));
    }

    [Fact]
    public void Sem_conferir_sugere_tudo_e_avisa()
    {
        CamJob job = Planned();
        job.SetStock(null, null);
        PlanResult plan = Plan(job);
        Assert.Equal(6, plan.Operations.Count);
        Assert.Contains(plan.Notes, n => n.StartsWith("Atenção: não conferi o que já foi usinado", StringComparison.Ordinal));
    }

    [Fact]
    public void Mudou_a_fixacao_anterior_o_plano_vence()
    {
        CamJob job = Planned();
        job.Operations.RemoveAt(0);
        job = Next(job, ModelTurn.Flip);
        StepPlanDrawing d = Drawing(job);
        PlanInput input = Input(job, d) with { Done = PlanDone.Read(job, d, Machine, Bank, Raw), DoneKey = PlanDone.KeyOf(job) };
        PlanResult plan = AssistPlanner.Plan(input);
        Assert.Null(PlanValidity.CheckApply(plan, input));
        Assert.Contains("o que já foi usinado", PlanValidity.CheckApply(plan, input with { DoneKey = "outra" }));
    }
}
