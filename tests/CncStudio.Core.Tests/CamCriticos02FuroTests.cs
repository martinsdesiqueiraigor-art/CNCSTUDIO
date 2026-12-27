using CncStudio.Core.Assist;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;

namespace CncStudio.Core.Tests;

/// <summary>CAM-CRITICOS-02, defeitos 6 e 7 (C2, C3): furo que só abre por baixo não vira furação por cima, no CAM nem no Assist.</summary>
public class CamCriticos02FuroTests
{
    /// <summary>Peça de revolução, com o eixo em X30 Y30 e o topo em Z0 (perfil em raio e Z, fechado).</summary>
    private static MeshFeatures Turned(params (double R, double Z)[] profile)
    {
        const int n = 96;
        var t = new List<(Point3, Point3, Point3)>();
        for (int i = 0; i < n; i++)
        {
            double a0 = 2 * Math.PI * i / n, a1 = 2 * Math.PI * (i + 1) / n;
            Point3 At((double R, double Z) q, double a) => new(30 + (q.R * Math.Cos(a)), 30 + (q.R * Math.Sin(a)), q.Z);
            for (int k = 0; k < profile.Length; k++)
            {
                (double R, double Z) p = profile[k], q = profile[(k + 1) % profile.Length];
                if (p.R > 0)
                {
                    t.Add((At(p, a0), At(p, a1), At(q, a1)));
                }

                if (q.R > 0)
                {
                    t.Add((At(p, a0), At(q, a1), At(q, a0)));
                }
            }
        }

        return MeshFeatures.Analyze(new TriangleMesh(t));
    }

    /// <summary>O caso da auditoria: Ø60 × 20 com furo Ø10 de 12 mm aberto só embaixo.</summary>
    private static MeshFeatures FromBelow() => Turned((5, -20), (30, -20), (30, 0), (0, 0), (0, -8), (5, -8));

    private static MeshFeatures Through() => Turned((5, -20), (30, -20), (30, 0), (5, 0));

    private static MeshFeatures Blind() => Turned((0, -20), (30, -20), (30, 0), (5, 0), (5, -12), (0, -12));

    private static MeshFeatures ChamferedThrough() => Turned((5, -20), (30, -20), (30, 0), (6, 0), (5, -1));

    private static MeshFace Hole(MeshFeatures f) => f.Faces.Single(x => x.Kind == FaceKind.Hole);

    [Fact]
    public void Furo_que_so_abre_por_baixo_fica_fora_dos_grupos_com_a_razao()
    {
        MeshFeatures f = FromBelow();
        HoleReport r = HoleRecognizer.Recognize(f, f.Mesh);
        Assert.Empty(r.Groups);
        Assert.Contains("fechado por cima", Assert.Single(r.Rejected).Reason);
    }

    [Fact]
    public void Passante_cego_e_chanfrado_abertos_por_cima_continuam()
    {
        foreach (MeshFeatures f in new[] { Through(), Blind(), ChamferedThrough() })
        {
            Assert.Single(HoleRecognizer.Recognize(f, f.Mesh).Groups);
            var job = new CamJob();
            Assert.Null(CamJobFromGeometry.Add(job, JobOpKind.Drilling, f, [Hole(f)], [], 0).Error);
        }
    }

    [Fact]
    public void Furacao_pela_peca_3D_recusa_o_furo_fechado_e_nada_muda()
    {
        MeshFeatures f = FromBelow();
        var job = new CamJob();
        (IReadOnlyList<int> made, string? error) = CamJobFromGeometry.Add(job, JobOpKind.Drilling, f, [Hole(f)], [], 0);
        Assert.Empty(made);
        Assert.Contains("fechado por cima", error);
        Assert.Empty(job.Operations);
        Assert.Empty(job.Contours);
        // a dica do botão da faixa diz o mesmo, antes do clique
        Assert.Contains("fechado por cima", CamJobFromGeometry.Unavailable(JobOpKind.Drilling, f, [Hole(f)], [], 0));
    }

    [Fact]
    public void Trocar_a_selecao_para_o_furo_fechado_e_recusado()
    {
        MeshFeatures open = Through(), closed = FromBelow();
        var job = new CamJob();
        int i = Assert.Single(CamJobFromGeometry.Add(job, JobOpKind.Drilling, open, [Hole(open)], [], 0).Indices);
        CamOperationSpec before = job.Operations[i];
        Assert.Contains("fechado por cima", CamJobFromGeometry.Update(job, i, closed, [Hole(closed)], [], LoopFilter.All, 0));
        Assert.Equal(before, job.Operations[i]);
    }

    [Fact]
    public void Furo_sob_uma_aba_tambem_e_fechado()
    {
        // furo que abre num vão, com outra parte da peça por cima do vão
        MeshFeatures f = Turned((5, -20), (30, -20), (30, 0), (0, 0), (0, -4), (20, -4), (20, -10), (5, -10));
        MeshFace hole = f.Faces.Single(x => x.Kind == FaceKind.Hole && Math.Abs(x.Diameter - 10) < 0.1);
        Assert.False(HoleRecognizer.OpensAbove(f.Mesh, hole));
    }

    [Fact]
    public void Assist_deixa_o_furo_fechado_fora_do_plano_e_avisa()
    {
        MeshFeatures f = FromBelow();
        StepPlanDrawing d = StepPlanSource.FromMesh(f, f.Mesh.Bounds);
        Assert.Single(d.Contours); // só o contorno da peça
        Assert.Contains(d.Notes, n => n.StartsWith("Atenção", StringComparison.Ordinal) && n.Contains("fechado(s) por cima (Ø10)"));

        MeshFeatures open = Through();
        StepPlanDrawing through = StepPlanSource.FromMesh(open, open.Mesh.Bounds);
        Assert.Equal(2, through.Contours.Count);
        Assert.Equal(20, through.Depths[1], 3);
        Assert.DoesNotContain(through.Notes, n => n.Contains("fechado"));
    }
}
