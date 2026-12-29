using CncStudio.Core.Assist;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;

namespace CncStudio.Step.Tests;

/// <summary>PECA-EXATA-01B1: a peça F3, lida do STEP, contra as medidas de projeto (tests/pecas-teste/F3/LEIA-ME.md).</summary>
public class PecaExata01F3Tests
{
    private static readonly TriangleMesh Raw = StepMeshReader.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "F3", "F3.step"))).Mesh!;

    private static MeshFeatures Placed(params ModelTurn[] turns) => MeshFeatures.Analyze(CamJobPart.Place(Raw, turns, topAtZero: true));

    [Fact]
    public void Cada_regiao_sai_com_o_nome_a_medida_e_o_lado_de_projeto()
    {
        // tamanho em X e Y e altura da caixa de cada região
        (string Name, string Opens, double X, double Y, double Z)[] expected =
        [
            ("Degrau 1", "X−, Y+, Y−, por cima", 20, 75, 8),
            ("Degrau 2", "X+, X−, Y−, por cima", 140, 15, 14),
            ("Bolsão 1", "X+, por cima", 25, 20, 8),
            ("Bolsão 2", "por cima", 30, 22, 10),
            ("Bolsão 3", "por cima", 40, 30, 12),
            ("Janela", "por cima, por baixo", 20, 20, 30),
            ("Rebaixo Ø16 nº 1", "por baixo", 16, 16, 5),
            ("Rebaixo Ø16 nº 2", "por cima", 16, 16, 5),
            ("Furo Ø6", "X−", 16.8, 6, 6),
            ("Furos Ø8 (2), 25 mm", "por cima, por baixo", 26, 30, 30),
            ("Furo Ø8, 30 mm", "por cima, por baixo", 8, 8, 30),
            ("Furo Ø8 inclinado a 5°", "", 8, 10.7, 30),
            ("Furo Ø8 inclinado a 15°", "", 8, 16.3, 30),
            ("Furo Ø24", "por cima, por baixo", 24, 24, 30),
        ];
        IReadOnlyList<PartRegion> read = PartRegions.Read(Placed());
        Assert.Equal(expected.Select(e => (e.Name, e.Opens)), read.Select(r => (r.Name, PartRegions.Text(r.Opens))));
        foreach ((PartRegion r, var e) in read.Zip(expected))
        {
            Point3 s = r.Box.Max - r.Box.Min;
            Assert.True(Math.Abs(s.X - e.X) < 0.1 && Math.Abs(s.Y - e.Y) < 0.1 && Math.Abs(s.Z - e.Z) < 0.1, $"{r.Name}: {s.X:0.##} × {s.Y:0.##} × {s.Z:0.##}");
        }
    }

    [Theory]
    [InlineData(ModelTurn.Flip)]
    [InlineData(ModelTurn.XPlus90)]
    [InlineData(ModelTurn.XMinus90)]
    [InlineData(ModelTurn.YPlus90)]
    [InlineData(ModelTurn.YMinus90)]
    public void Virar_a_peca_nao_troca_nenhum_nome(ModelTurn turn)
    {
        static Dictionary<int, string> Names(MeshFeatures f) =>
            PartRegions.Read(f).SelectMany(r => r.Faces.SelectMany(i => f.Faces[i].Triangles).Select(t => (t, r.Name))).ToDictionary(x => x.t, x => x.Name);
        Assert.Equal(Names(Placed()), Names(Placed(turn)));
    }

    [Fact]
    public void Deitada_o_contorno_fica_fora_e_em_pe_entra()
    {
        static string? Problem(MeshFeatures f) => StepPlanSource.FromMesh(f, f.Mesh.Bounds).OutlineProblem;
        Assert.Null(Problem(Placed()));
        Assert.Null(Problem(Placed(ModelTurn.Flip)));
        Assert.NotNull(Problem(Placed(ModelTurn.YMinus90)));
    }
}
