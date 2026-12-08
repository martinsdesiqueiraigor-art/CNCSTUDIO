using CncStudio.Core.Cam;
using Xunit;

namespace CncStudio.Core.Tests;

/// <summary>TORNO-RAPIDO-01: o ponto seguro (Ø e Z da troca) de cada operação do torno fica fora da barra.</summary>
public class TornoRapido01Tests
{
    private static readonly LatheTool Tool = new(5, "Bedame 3", 120, 2000, 0);

    private static LatheOperationSpec Groove(double safeDiameter) => new(LatheOpKind.Grooving, Tool)
    {
        Groove = new GroovingParams(false, 40, 30, -20, 6, 3), SafeDiameter = safeDiameter,
    };

    private static string? Error(LatheJob job, int index = 0) => LatheJobBuilder.BuildOperations(job)[index].Result?.Error;

    [Fact]
    public void Canal_externo_com_seguro_dentro_da_superficie_nao_gera()
    {
        var job = new LatheJob();
        job.Operations.Add(Groove(42)); // superfície Ø40 + 2 × folga 2 = Ø44
        string? e = Error(job);
        Assert.NotNull(e);
        Assert.Contains("Ø seguro (troca) Ø42", e);
        Assert.Contains("Ø44", e);

        job.Operations[0] = Groove(44);
        Assert.Null(Error(job));
    }

    [Fact]
    public void Sangramento_com_seguro_dentro_da_barra_nao_gera()
    {
        var job = new LatheJob();
        job.Operations.Add(new LatheOperationSpec(LatheOpKind.Parting, Tool)
        {
            Parting = new PartingParams(-30, 40, 0, 3, 0.08, 0.03, 8, 5, 0.5, 2), SafeDiameter = 40,
        });
        Assert.Contains("dentro do material", Error(job));
    }

    [Fact]
    public void Bruto_maior_que_o_seguro_nao_gera()
    {
        // barra Ø100 no trabalho, canal no Ø40 e Ø seguro 80 (o padrão): andaria em Z dentro da barra
        var job = new LatheJob { Stock = new LatheJobStock(100, 120, 0) };
        job.Operations.Add(Groove(80));
        string? e = Error(job);
        Assert.NotNull(e);
        Assert.Contains("bruto Ø100", e);

        job.Operations[0] = Groove(110);
        Assert.Null(Error(job));
    }

    [Fact]
    public void Z_seguro_atras_da_face_nao_gera()
    {
        var job = new LatheJob { Stock = new LatheJobStock(44, 80, 5) };
        job.Operations.Add(Groove(80) with { SafeZ = 3 });
        Assert.Contains("face do bruto (Z5)", Error(job));
    }

    [Fact]
    public void Canal_de_face_com_Z_seguro_dentro_do_material_nao_gera()
    {
        var p = new FaceGroovingParams(40, 24, 0, -5, 3, 2, 0.5, 0.08, 0.04, 30, 0.1, 30, 60, 2);
        var job = new LatheJob();
        job.Operations.Add(new LatheOperationSpec(LatheOpKind.FaceGrooving, Tool) { FaceGroove = p, SafeZ = 1 });
        Assert.Contains("Z seguro Z1", Error(job));
    }

    [Fact]
    public void Trabalho_de_referencia_segue_gerando()
    {
        string dir = Path.Combine(AppContext.BaseDirectory, "trabalhos-referencia");
        LatheJob job = LatheJobJson.FromJson(File.ReadAllText(Path.Combine(dir, "torno-eixo.casillas-job")).Replace("\r\n", "\n")).Job!;
        Assert.All(LatheJobBuilder.BuildOperations(job), r => Assert.True(r.Ok, r.Result?.Error));
    }
}
