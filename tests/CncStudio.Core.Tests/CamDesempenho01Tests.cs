using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;

namespace CncStudio.Core.Tests;

/// <summary>CAM-DESEMPENHO-01: o percurso 3D guardado só volta quando tudo o que entra na conta é igual.</summary>
public class CamDesempenho01Tests
{
    private static readonly Surface3DMemory.Inputs Inputs = new(JobOpKind.Rough3D, new CamTool(1, 6, 8000, 900, 300, "Bola"), new CamLevels(10, 2, 0, -5, 1),
        new Surface3DParams(1, 0.01, 0.3, 0.3) { ToolType = "esferica" }, (0, 0, 10, 10))
    {
        Region = [new Point2(0, 0), new Point2(5, 0), new Point2(5, 5)], Faces = [true, false],
    };

    private static OperationResult New() => new(null, "conta");

    private static TriangleMesh Mesh() => new([(new Point3(0, 0, 0), new Point3(1, 0, 0), new Point3(0, 1, 0))]);

    [Fact]
    public void Igual_volta_o_guardado_e_qualquer_mudanca_refaz()
    {
        TriangleMesh mesh = Mesh();
        OperationResult first = Surface3DMemory.Get(mesh, Inputs, New);
        // cópia com as mesmas listas em outros objetos, como a tela faz ao copiar o trabalho; o número da origem não entra na conta
        Surface3DMemory.Inputs same = Inputs with { Region = [.. Inputs.Region!], Faces = [.. Inputs.Faces!], Params = Inputs.Params with { RestKey = 3 } };
        Assert.Same(first, Surface3DMemory.Get(mesh, same, New));

        Surface3DMemory.Inputs[] changed =
        [
            Inputs with { Kind = JobOpKind.Finish3D },
            Inputs with { Tool = Inputs.Tool with { Diameter = 6.0000001 } },
            Inputs with { Tool = Inputs.Tool with { FeedXY = 901 } },
            Inputs with { Levels = Inputs.Levels with { StepDown = 0.9 } },
            Inputs with { Params = Inputs.Params with { StepOver = 1.1 } },
            Inputs with { Params = Inputs.Params with { FollowSurface = true } },
            Inputs with { Params = Inputs.Params with { BoundaryOffset = 0.1 } },
            Inputs with { Area = null },
            Inputs with { Region = null },
            Inputs with { Region = [new Point2(0, 0), new Point2(5, 0), new Point2(5, 5.0000001)] },
            Inputs with { Faces = [true, true] },
            Inputs with { MinRest = 0.1 },
        ];
        Assert.All(changed, c => Assert.NotSame(first, Surface3DMemory.Get(mesh, c, New)));
        Assert.NotSame(first, Surface3DMemory.Get(Mesh(), Inputs, New)); // outra peça, mesmo com os mesmos triângulos
        Assert.Same(first, Surface3DMemory.Get(mesh, Inputs, New));
    }

    [Fact]
    public void Cancelado_nao_fica_guardado_e_o_mais_antigo_sai()
    {
        TriangleMesh mesh = Mesh();
        Assert.Throws<OperationCanceledException>(() => Surface3DMemory.Get(mesh, Inputs, () => throw new OperationCanceledException()));
        OperationResult first = Surface3DMemory.Get(mesh, Inputs, New);
        Assert.Null(first.Operation);
        for (int i = 1; i <= Surface3DMemory.Limit; i++)
        {
            Surface3DMemory.Get(mesh, Inputs with { MinRest = i }, New);
        }

        Assert.NotSame(first, Surface3DMemory.Get(mesh, Inputs, New));
    }

    /// <summary>Mudar a operação depois do resto não o refaz; mudar a de origem refaz, e o programa sai igual ao calculado do zero.</summary>
    [Fact]
    public void O_resto_so_refaz_quando_o_material_dele_muda()
    {
        const int dome = 2;
        (CamJob job, IReadOnlyList<int> made) = Resto3D.With(Resto3D.F2(), dome, 1, 8);
        int rest = made[0];
        CamStockTimeline first = CamStockTimeline.Compute(job, null, Resto3D.Bank());
        CamOperationSpec origin = job.Operations[dome];
        Assert.True(first.Items[rest].Ok, first.Items[rest].Error);

        // o avanço da origem muda o programa dela, mas não o material: a sobra é a mesma
        job.Operations[dome] = origin with { Tool = origin.Tool with { FeedXY = origin.Tool.FeedXY + 1 } };
        CamStockTimeline feed = CamStockTimeline.Compute(job, null, Resto3D.Bank(), previous: first);
        Assert.True(first.Items[rest].RestArea!.SameAs(feed.Items[rest].RestArea!));

        job.Operations[dome] = origin with { Surface3D = origin.Surface3D! with { StepOver = 3 } };
        CamStockTimeline changed = CamStockTimeline.Compute(job, null, Resto3D.Bank(), previous: feed);
        Assert.False(first.Items[rest].RestArea!.SameAs(changed.Items[rest].RestArea!));

        // do zero, com outra malha igual (nada guardado), dá o mesmo programa
        string reused = CamJobBuilder.BuildFrom(job, null, changed, Resto3D.Bank()).Program;
        job.PartMesh = Resto3D.F2Mesh();
        Assert.Equal(CamJobBuilder.BuildFrom(job, null, CamStockTimeline.Compute(job, null, Resto3D.Bank()), Resto3D.Bank()).Program, reused);
    }
}
