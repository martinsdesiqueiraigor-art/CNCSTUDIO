using CncStudio.Core.Assist;
using CncStudio.Core.Cam;
using CncStudio.Core.Simulation;
using CncStudio.Core.Tests.PecasTeste;
using Xunit.Abstractions;

namespace CncStudio.Core.Tests;

/// <summary>ASSIST-TORNO-01 S3 e S5: ferramenta do banco, dados de corte, o que falta, e o plano da T1 gerado de verdade.</summary>
public class LathePlannerTests(ITestOutputHelper output)
{
    private static readonly TurningData Data = new()
    {
        RoughSpeed = 250, FinishSpeed = 300, GrooveSpeed = 120, RoughFeed = 0.25, FinishFeed = 0.1, GrooveFeed = 0.05, DepthOfCut = 1, AllowanceR = 0.2, AllowanceZ = 0.1,
    };

    private static readonly LathePlanSetup Setup = new()
    {
        SafeZ = 50, SafeDiameter = 80, Clearance = 2, MaxRpm = 3000, Retract = 0.5, CenterDepth = 3, GroovePeck = 1, FaceToolMin = 20, FaceToolMax = 40,
    };

    /// <summary>Banco da T1 com rotação e avanço nas brocas (o arquivo da peça não tem; ele não muda).</summary>
    private static ToolBank Bank() => T1Part.Bank() with
    {
        Tools = [.. T1Part.Bank().Tools.Select(t => t.Number switch { 5 => t with { Rpm = 1500, FeedZ = 120 }, 6 => t with { Rpm = 1200, FeedZ = 144 }, _ => t })],
    };

    private static ToolBank Swap(int f, Func<BankTool, BankTool> change) => Bank() with { Tools = [.. Bank().Tools.Select(t => t.Number == f ? change(t) : t)] };

    private static LathePlanInput Input()
    {
        LatheJob job = LatheJobJson.FromJson(T1Part.Read("T1.casillas-job")).Job!;
        job.Operations.Clear();
        return new LathePlanInput(job, AssistLibrary.Defaults().Materials[3] with { Turning = Data }, Bank(), Setup);
    }

    private static LathePlanOp Op(LathePlanResult plan, LathePlanKind kind) => plan.Operations.Single(o => o.Step.Kind == kind);

    [Fact]
    public void Broca_sem_cadastro_usa_o_dado_de_broca_do_material_ate_a_rotacao_maxima()
    {
        LathePlanInput input = Input();
        input = input with { Bank = Swap(6, t => t with { Rpm = null, FeedZ = null }), Material = input.Material! with { DrillSpeed = 20, DrillFeed = 0.13 } };
        double diameter = input.Bank!.Tools.Single(t => t.Number == 6).Diameter!.Value;
        LathePlanResult plan = LathePlanner.Plan(input);
        Assert.Empty(plan.Missing);
        LatheOperationSpec drill = Op(plan, LathePlanKind.Drill).Spec!;
        Assert.Equal((Math.Round(20000 / (Math.PI * diameter)), 0.13), (drill.Tool.Rpm, drill.Drill!.Feed));

        plan = LathePlanner.Plan(input with { Material = input.Material! with { DrillSpeed = 900 } });
        Assert.Equal(3000, Op(plan, LathePlanKind.Drill).Spec!.Tool.Rpm);
    }

    [Fact]
    public void T1_escolhe_as_ferramentas_da_peca_e_nada_falta()
    {
        LathePlanResult plan = LathePlanner.Plan(Input());

        Assert.Empty(plan.Missing);
        Assert.True(plan.CanApply);
        Assert.Equal([1, 1, 2, 5, 6, 7, 8, 9], plan.Operations.Select(o => o.Tool!.Number));
        Assert.Equal([1, 1, 2, 3, 4, 5, 6, 7], plan.Operations.Select(o => o.Spec!.Tool.Number)); // T livre, em ordem
    }

    [Fact]
    public void T1_usa_o_material_no_torneamento_e_o_cadastro_na_broca()
    {
        LathePlanResult plan = LathePlanner.Plan(Input());

        LatheOperationSpec rough = Op(plan, LathePlanKind.RoughOutside).Spec!, finish = Op(plan, LathePlanKind.FinishOutside).Spec!, drill = Op(plan, LathePlanKind.Drill).Spec!;
        Assert.Equal((250.0, 0.0, 0.25, 1.0), (rough.Tool.SurfaceSpeed, rough.Tool.Rpm, rough.Turning!.RoughFeed, rough.Turning.DepthOfCut));
        Assert.Equal((300.0, 0.1), (finish.Tool.SurfaceSpeed, finish.Turning!.FinishFeed));
        Assert.Equal((1200.0, 0.12, -33.605), (drill.Tool.Rpm, drill.Drill!.Feed, drill.Drill.BottomZ));
    }

    /// <summary>S5: o plano aplicado gera, simula sem G00 no material nem batida de suporte, e o corte acaba em Z−73.</summary>
    [Fact]
    public void T1_gera_o_programa_e_simula_sem_aviso()
    {
        LathePlanInput input = Input();
        LathePlanResult plan = LathePlanner.Plan(input);
        input.Job.Operations.AddRange(plan.Operations.Select(o => o.Spec!));
        LatheBuild build = LatheJobBuilder.Build(input.Job, null, input.Bank);
        Assert.True(build.Ok, string.Join("; ", build.Errors));

        TurningCheckResult shape = LatheJobValidation.ShapeChecks(build.Program)!;
        IReadOnlyList<LatheCheckItem> items = LatheJobValidation.Check(input.Job, null, input.Bank, shape.Rapids, shape);
        foreach (LatheCheckItem i in items)
        {
            output.WriteLine($"{i.State}: {i.Text}");
        }

        Assert.Empty(shape.Rapids);
        Assert.Contains(items, i => i.State == LatheCheckState.Ok && i.Text.Contains("Corte vai até Z-73: 3 mm da castanha"));
        Assert.DoesNotContain(items, i => i.State != LatheCheckState.Ok && !i.Text.StartsWith("Rotação não conferida"));
    }

    [Fact]
    public void Material_sem_dado_de_torno_aparece_como_falta_e_impede_aplicar()
    {
        LathePlanInput input = Input() with { Material = AssistLibrary.Defaults().Materials[3] };
        LathePlanResult plan = LathePlanner.Plan(input);

        Assert.False(plan.CanApply);
        Assert.Equal(8, plan.Operations.Count); // o plano aparece mesmo assim
        Assert.Equal(9, plan.Missing.Count(m => m.StartsWith("Material Alumínio 6061:")));
    }

    [Fact]
    public void Broca_sem_rotacao_no_cadastro_aparece_como_falta()
    {
        LathePlanResult plan = LathePlanner.Plan(Input() with { Bank = T1Part.Bank() });

        Assert.False(plan.CanApply);
        Assert.Contains(plan.Missing, m => m.StartsWith("F6") && m.Contains("rotação"));
        Assert.Contains(plan.Missing, m => m.StartsWith("F5") && m.Contains("avanço Z"));
    }

    [Fact]
    public void Campo_da_revisao_vazio_aparece_como_falta_uma_vez()
    {
        LathePlanResult plan = LathePlanner.Plan(Input() with { Setup = new LathePlanSetup() });

        Assert.False(plan.CanApply);
        Assert.Equal(9, plan.Missing.Count);
        Assert.Single(plan.Missing, m => m.StartsWith("Z seguro"));
    }

    [Theory]
    [InlineData(1.0, 80.0, "Z seguro")]
    [InlineData(50.0, 50.0, "Ø seguro")]
    public void Distancia_segura_dentro_da_barra_e_recusada(double z, double d, string text)
    {
        LathePlanResult plan = LathePlanner.Plan(Input() with { Setup = Setup with { SafeZ = z, SafeDiameter = d } });
        Assert.StartsWith(text, Assert.Single(plan.Missing));
    }

    [Fact]
    public void Sem_a_broca_do_furo_diz_qual_falta()
    {
        LathePlanInput input = Input() with { Bank = Bank().Without(6) };
        LathePlanResult plan = LathePlanner.Plan(input);
        Assert.Null(Op(plan, LathePlanKind.Drill).Tool);
        Assert.Contains("broca Ø12", Assert.Single(plan.Missing));
    }

    [Fact]
    public void Broca_curta_nao_entra()
    {
        LathePlanResult plan = LathePlanner.Plan(Input() with { Bank = Swap(6, t => t with { CuttingLength = 30 }) });
        Assert.Null(Op(plan, LathePlanKind.Drill).Tool);
    }

    [Fact]
    public void Barra_que_nao_cabe_no_furo_nao_entra()
    {
        LathePlanResult plan = LathePlanner.Plan(Input() with { Bank = Swap(7, t => t with { HolderCode = "S12M-SCLCR06" }) });
        Assert.Contains("barra interna", Assert.Single(Op(plan, LathePlanKind.Inside).Missing));
    }

    [Fact]
    public void Acabamento_nao_usa_raio_maior_que_o_canto_da_peca()
    {
        ToolBank only = Bank() with { Tools = [.. Bank().Tools.Where(t => t.Number != 2).Select(t => t.Number == 1 ? t with { NoseRadius = 2.4 } : t)] };
        LathePlanResult plan = LathePlanner.Plan(Input() with { Bank = only });
        Assert.NotNull(Op(plan, LathePlanKind.RoughOutside).Tool);
        Assert.Null(Op(plan, LathePlanKind.FinishOutside).Tool);
    }

    [Fact]
    public void Troca_de_ferramenta_e_de_T_vale()
    {
        LathePlanInput input = Input() with { ToolChoice = new Dictionary<int, int> { [7] = 3 }, Positions = new Dictionary<int, int> { [1] = 8 } };
        LathePlanResult plan = LathePlanner.Plan(input);
        Assert.Empty(plan.Missing);
        Assert.Equal(3, Op(plan, LathePlanKind.Parting).Tool!.Number);
        Assert.Equal(8, Op(plan, LathePlanKind.Facing).Spec!.Tool.Number);
        Assert.Equal(1, Op(plan, LathePlanKind.FinishOutside).Spec!.Tool.Number);
    }

    [Fact]
    public void T_repetido_impede_aplicar()
    {
        LathePlanResult plan = LathePlanner.Plan(Input() with { Positions = new Dictionary<int, int> { [1] = 3, [2] = 3 } });
        Assert.Contains("T3 repetido: F1 e F2", Assert.Single(plan.Missing));
    }

    [Fact]
    public void Rotacao_acima_do_fuso_da_maquina_impede_aplicar()
    {
        LathePlanResult plan = LathePlanner.Plan(Input() with { MaxSpindleRpm = 2500 });
        Assert.StartsWith("Rotação máxima", Assert.Single(plan.Missing));
    }

    [Fact]
    public void Ferramenta_inativa_ou_esquerda_nao_entra_e_banco_vazio_avisa()
    {
        Assert.Equal(1, Op(LathePlanner.Plan(Input() with { Bank = Swap(2, t => t with { Active = false }) }), LathePlanKind.FinishOutside).Tool!.Number);
        Assert.Equal(1, Op(LathePlanner.Plan(Input() with { Bank = Swap(2, t => t with { Hand = LatheToolHand.Left }) }), LathePlanKind.FinishOutside).Tool!.Number);
        Assert.Equal([LathePlanner.EmptyBank], LathePlanner.Plan(Input() with { Bank = null }).Missing);
    }

    [Fact]
    public void Furo_passante_desce_a_ponta_da_broca()
    {
        LathePlanInput input = Input();
        input.Job.Bore = new LatheProfile([Segment2.Line(new Point2(0, 6), new Point2(-70, 6))]);
        input.Job.FaceProfile = null;
        LathePlanResult plan = LathePlanner.Plan(input);
        Assert.Empty(plan.Missing);
        Assert.Equal(-73.605, Op(plan, LathePlanKind.Drill).Spec!.Drill!.BottomZ, 0.001);
    }

    [Fact]
    public void Planejar_nao_muda_o_trabalho()
    {
        LathePlanInput input = Input();
        string before = LatheJobJson.ToJson(input.Job);
        LathePlanner.Plan(input);
        Assert.Equal(before, LatheJobJson.ToJson(input.Job));
    }
}
