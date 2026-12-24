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
        int contours = job.Contours.Count;
        var draft = new CamOperationDraft(job, Desbaste3D);
        Assert.Null(draft.EditGeometry(job, j => CamJobFromGeometry.SetLimit(j, Desbaste3D, Circulo(16))));
        Assert.Null(draft.EditGeometry(job, j => CamJobFromGeometry.SetLimit(j, Desbaste3D, Circulo(40))));
        Assert.Equal((contours, -1), (job.Contours.Count, job.Operations[Desbaste3D].ContourIndex));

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
}
