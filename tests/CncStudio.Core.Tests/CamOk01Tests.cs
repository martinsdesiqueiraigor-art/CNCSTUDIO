using System.Collections;
using System.Reflection;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>CAM-OK-01: o rascunho da operação até o OK e os valores iniciais das operações novas.</summary>
public class CamOk01Tests
{
    private static readonly MeshFeatures Peca = MeshFeatures.Analyze(F1Part.Mesh);

    private static CamJob Trabalho()
    {
        CamJob job = CamJobJson.FromJson(F1Part.Read("F1.casillas-job")).Job!;
        job.PartMesh = F1Part.Mesh;
        return job;
    }

    private static MeshEdge Circulo(double diameter) =>
        Peca.Edges.Where(e => e.Kind == EdgeKind.Circle && Math.Abs(e.Diameter - diameter) < 0.05).MaxBy(e => e.Center.Z)!;

    private const int Desbaste3D = 6, Acabamento3D = 9;

    [Fact]
    public void Copia_do_trabalho_leva_todos_os_dados()
    {
        CamJob job = Trabalho();
        job.LeftoverMin = 0.5;
        CamJob copy = job.Copy();
        foreach (PropertyInfo p in typeof(CamJob).GetProperties())
        {
            if (p.CanWrite)
            {
                Assert.Equal(p.GetValue(job), p.GetValue(copy));
            }
            else
            {
                Assert.NotSame(p.GetValue(job), p.GetValue(copy));
                Assert.Equal((IEnumerable)p.GetValue(job)!, (IEnumerable)p.GetValue(copy)!);
            }
        }
    }

    [Fact]
    public void Rascunho_so_chega_ao_trabalho_no_OK_e_um_Desfazer_volta_tudo()
    {
        CamJob job = Trabalho();
        string before = CamJobJson.ToJson(job);
        var undo = new CamJobUndo<int>();
        var draft = new CamOperationDraft(job, Acabamento3D);
        draft.Edit(x => x with { Levels = x.Levels with { SafeZ = 15 } });
        draft.Edit(x => x with { Levels = x.Levels with { ClearanceZ = 3 } });
        Assert.Equal(before, CamJobJson.ToJson(job)); // cancelar é só não aplicar
        Assert.Equal((15, 3), (draft.Now.Levels.SafeZ, draft.Now.Levels.ClearanceZ));

        undo.Push(job, 0);
        draft.Apply(job);
        Assert.Equal((15, 3), (job.Operations[Acabamento3D].Levels.SafeZ, job.Operations[Acabamento3D].Levels.ClearanceZ));
        undo.Undo(job, out _);
        Assert.Equal(before, CamJobJson.ToJson(job));
    }

    [Fact]
    public void Limite_do_rascunho_so_cria_contorno_no_OK_e_escolher_duas_vezes_cria_um_so()
    {
        CamJob job = Trabalho();
        int contours = job.Contours.Count, limit = job.Operations[Desbaste3D].ContourIndex; // a F1 já vem com o limite Ø40 do desenho
        var draft = new CamOperationDraft(job, Desbaste3D);
        Assert.Null(draft.EditGeometry(job, j => CamJobFromGeometry.SetLimit(j, Desbaste3D, Circulo(16))));
        Assert.Null(draft.EditGeometry(job, j => CamJobFromGeometry.SetLimit(j, Desbaste3D, Circulo(40))));
        Assert.Equal((contours, limit), (job.Contours.Count, job.Operations[Desbaste3D].ContourIndex));

        draft.Apply(job);
        Assert.Equal(contours + 1, job.Contours.Count);
        Assert.Equal("Círculo Ø40 · Z 0", JobGeometry.LimitName(job, job.Operations[Desbaste3D]));
    }

    [Fact]
    public void Limite_trocado_de_volta_para_a_peca_inteira_nao_deixa_contorno()
    {
        CamJob job = Trabalho();
        int contours = job.Contours.Count;
        var draft = new CamOperationDraft(job, Desbaste3D);
        draft.EditGeometry(job, j => CamJobFromGeometry.SetLimit(j, Desbaste3D, Circulo(40)));
        draft.Edit(x => CamJobFromGeometry.WithListLimit(x, -1));
        draft.Apply(job);
        Assert.Equal(contours, job.Contours.Count);
    }

    [Fact]
    public void Aresta_recusada_deixa_o_rascunho_como_estava()
    {
        CamJob job = Trabalho();
        var draft = new CamOperationDraft(job, Desbaste3D);
        draft.Edit(x => x with { Label = "NOVO" });
        CamOperationSpec before = draft.Now;
        Assert.NotNull(draft.EditGeometry(job, j => CamJobFromGeometry.SetLimit(j, Desbaste3D, Peca.Edges.First(e => !e.Closed))));
        Assert.Same(before, draft.Now);
    }

    [Fact]
    public void OK_respeita_a_caixa_da_arvore_e_leva_o_diametro_as_operacoes_da_mesma_ferramenta()
    {
        CamJob job = Trabalho();
        int same = job.Operations.Count(o => o.Tool.F == job.Operations[0].Tool.F);
        Assert.True(same > 1);
        var draft = new CamOperationDraft(job, 0);
        draft.Edit(x => x with { Tool = x.Tool with { Diameter = 15.5 } });
        job.Operations[0] = job.Operations[0] with { Enabled = false }; // a caixa muda na hora, com o rascunho aberto
        draft.Apply(job);
        Assert.False(job.Operations[0].Enabled);
        Assert.Equal(same, job.Operations.Count(o => o.Tool.Diameter == 15.5));
    }

    // ---------------------------------------------------------------- valores iniciais

    private static readonly CamNewOpValues Todos = new()
    {
        Safe = 30, Clearance = 3, Top = 1, StepDown = 1.5, ContourAllowance = 0.2, ContourLead = 4,
        PocketStepOver = 45, PocketAllowance = 0.3, PocketLead = 1, FacingStepOver = 70,
    };

    private static CamOperationSpec Nova(JobOpKind kind) => CamJobInfo.NewOperation(kind, ContourSide.Outside, 0);

    [Theory]
    [InlineData(JobOpKind.Contour, "Passe em Z|Raio de entrada|Sobremetal|Z de aproximação|Z fundo|Z seguro (rápido)|Z topo da peça")]
    [InlineData(JobOpKind.Pocket, "Passe em Z|Passo lateral|Raio de entrada|Sobremetal de acabamento|Z de aproximação|Z fundo|Z seguro (rápido)|Z topo da peça")]
    [InlineData(JobOpKind.Facing, "Passe em Z|Passo lateral|Z de aproximação|Z fundo|Z seguro (rápido)|Z topo da peça")]
    [InlineData(JobOpKind.Drilling, "Z de aproximação|Z fundo|Z seguro (rápido)|Z topo da peça")]
    [InlineData(JobOpKind.WrapText, "")]
    public void Sem_valor_inicial_a_operacao_nasce_pendente_so_no_que_ela_usa(JobOpKind kind, string missing)
    {
        CamOperationSpec s = CamNewOpValues.Empty.Start(Nova(kind));
        Assert.Equal(missing, string.Join("|", s.MissingFields.Order(StringComparer.Ordinal)));
    }

    [Fact]
    public void Com_valor_inicial_a_operacao_nasce_com_ele_e_so_o_fundo_fica_vazio()
    {
        // Z seguro e de aproximação são acima do topo (1)
        CamOperationSpec c = Todos.Start(Nova(JobOpKind.Contour));
        Assert.Equal((31, 4, 1, 1.5), (c.Levels.SafeZ, c.Levels.ClearanceZ, c.Levels.TopZ, c.Levels.StepDown));
        Assert.Equal((0.2, 4), (c.ContourParams!.Allowance, c.ContourParams.LeadRadius));
        CamOperationSpec p = Todos.Start(Nova(JobOpKind.Pocket));
        Assert.Equal((45, 0.3, 1), (p.PocketParams!.StepOverPercent, p.PocketParams.FinishAllowance, p.PocketParams.LeadRadius));
        CamOperationSpec f = Todos.Start(Nova(JobOpKind.Facing));
        Assert.Equal(70, f.FacingStepOverPercent);
        Assert.All([c, p, f], s => Assert.Equal([CamJobPart.BottomField], s.MissingFields));
    }

    [Fact]
    public void O_topo_e_o_fundo_lidos_da_peca_ganham_dos_valores_iniciais()
    {
        CamOperationSpec lida = Nova(JobOpKind.Pocket);
        lida = lida with { Geometry = new GeoSource([], LoopFilter.Outer, []), Levels = CamJobPart.AboveTop(lida.Levels, 25) with { BottomZ = 12 } };
        CamOperationSpec s = Todos.Start(lida);
        Assert.Equal((55, 28, 25, 12), (s.Levels.SafeZ, s.Levels.ClearanceZ, s.Levels.TopZ, s.Levels.BottomZ));
        Assert.Empty(s.MissingFields);

        // sem valor: o topo lido fica, as alturas acima dele nascem vazias
        s = CamNewOpValues.Empty.Start(lida);
        Assert.Equal((25, 12), (s.Levels.TopZ, s.Levels.BottomZ));
        Assert.Contains(CamNewOpValues.SafeField, s.MissingFields);
        Assert.DoesNotContain(CamNewOpValues.TopField, s.MissingFields);
        Assert.DoesNotContain(CamJobPart.BottomField, s.MissingFields);

        // contorno por aresta não lê altura nenhuma: topo do usuário, fundo vazio
        CamOperationSpec aresta = CamJobInfo.SetMissing(Nova(JobOpKind.Contour) with { Geometry = new GeoSource([], LoopFilter.Outer, []) }, CamJobPart.BottomField, true);
        s = Todos.Start(aresta);
        Assert.Equal(1, s.Levels.TopZ);
        Assert.Equal([CamJobPart.BottomField], s.MissingFields);
    }

    [Fact]
    public void Valores_iniciais_vao_e_voltam_no_arquivo_e_trabalho_sem_eles_fica_igual()
    {
        CamJob job = Trabalho();
        string before = CamJobJson.ToJson(job);
        Assert.DoesNotContain("newOpValues", before, StringComparison.Ordinal);
        Assert.Equal(CamNewOpValues.Empty, job.NewOpValues);
        string program = CamJobBuilder.Build(job, null).Program;

        job.NewOpValues = Todos with { PocketLead = null, Top = 0 };
        Assert.Equal(9, job.NewOpValues.Filled);
        CamJob back = CamJobJson.FromJson(CamJobJson.ToJson(job)).Job!;
        Assert.Equal(job.NewOpValues, back.NewOpValues);
        Assert.Equal(program, CamJobBuilder.Build(job, null).Program); // não entram no G-code nem mexem nas operações
        Assert.Equal(job.NewOpValues, CamNewOpValues.FromText(job.NewOpValues.ToText()));
        Assert.Equal(CamNewOpValues.Empty, CamNewOpValues.FromText("{estragado"));
    }

    [Fact]
    public void Valor_inicial_invalido_no_arquivo_fica_vazio_com_aviso()
    {
        CamJob job = Trabalho();
        job.NewOpValues = Todos;
        string text = CamJobJson.ToJson(job).Replace("\"stepDown\": 1.5", "\"stepDown\": -1.5", StringComparison.Ordinal);
        CamJob back = CamJobJson.FromJson(text).Job!;
        Assert.Equal(Todos with { StepDown = null }, back.NewOpValues);
        Assert.Contains(CamJobJson.FromJson(text).Warnings, w => w.Contains("Passe em Z", StringComparison.Ordinal));
    }
}
