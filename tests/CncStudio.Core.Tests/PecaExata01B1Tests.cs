using CncStudio.Core.Assist;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>
/// PECA-EXATA-01B1: um reconhecimento só para o CAM e o Assist. A peça de teste F3 (só STEP) tem os testes dela em CncStudio.Step.Tests.
/// </summary>
public class PecaExata01B1Tests
{
    private static readonly ModelTurn[][] Positions = [[], [ModelTurn.Flip], [ModelTurn.XPlus90], [ModelTurn.XMinus90], [ModelTurn.YPlus90], [ModelTurn.YMinus90]];

    private static MeshFeatures Placed(TriangleMesh mesh, params ModelTurn[] turns) => MeshFeatures.Analyze(CamJobPart.Place(mesh, turns, topAtZero: true));

    /// <summary>Nome de cada triângulo que está numa região.</summary>
    private static Dictionary<int, string> ByTriangle(MeshFeatures f) =>
        PartRegions.Read(f).SelectMany(r => r.Faces.SelectMany(i => f.Faces[i].Triangles).Select(t => (t, r.Name))).ToDictionary(x => x.t, x => x.Name);

    private static TriangleMesh Repete() => StlReader.Read(File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(F1Part.PathOf("F1.stl"))!, "..", "REPETE", "REPETE.stl"))).Mesh!;

    // ---- fatia 1

    [Fact]
    public void F1_tem_as_nove_regioes_da_imagem_aprovada()
    {
        IReadOnlyList<PartRegion> r = PartRegions.Read(Placed(F1Part.Mesh));
        Assert.Equal(["Degrau", "Bolsão 1", "Bolsão 2", "Bolsão 3", "Rebaixo Ø40", "Furos Ø6 (2)", "Furos Ø6,8 (2)", "Furos Ø9 (4)", "Furo Ø20"], r.Select(x => x.Name));
        Assert.Equal("Y+, por cima", PartRegions.Text(r[2].Opens)); // o bolsão aberto
        Assert.Equal("por cima", PartRegions.Text(r[4].Opens));
        Assert.Equal("X+", PartRegions.Text(r[5].Opens)); // os furos de lado
        Assert.Equal("por cima, por baixo", PartRegions.Text(r[7].Opens));
    }

    [Fact]
    public void Nenhuma_face_fica_em_duas_regioes_e_o_nome_e_o_mesmo_nas_seis_posicoes()
    {
        foreach (TriangleMesh part in (TriangleMesh[])[F1Part.Mesh, Repete()])
        {
            Dictionary<int, string> first = ByTriangle(Placed(part)); // ToDictionary falha se um triângulo sair em duas
            Assert.NotEmpty(first);
            foreach (ModelTurn[] turns in Positions.Skip(1))
            {
                Assert.Equal(first, ByTriangle(Placed(part, turns)));
            }
        }
    }

    [Fact]
    public void O_lado_aberto_acompanha_o_giro_da_peca()
    {
        PartRegion raw = PartRegions.Read(Placed(F1Part.Mesh)).Single(r => r.Name == "Bolsão 2");
        foreach (ModelTurn[] turns in Positions)
        {
            Assert.Equal(PartRegions.Read(Placed(F1Part.Mesh, turns)).Single(r => r.Name == "Bolsão 2").Opens, PartRegions.Turn(raw.Opens, turns));
        }
    }

    [Theory]
    [InlineData(ModelTurn.YMinus90, 40, 90)]
    [InlineData(ModelTurn.XPlus90, 120, 40)]
    public void Peca_deitada_nao_sugere_contorno_menor_que_ela(ModelTurn turn, double width, double height)
    {
        MeshFeatures f = Placed(F1Part.Mesh, turn);
        StepPlanDrawing d = StepPlanSource.FromMesh(f, f.Mesh.Bounds);
        Assert.NotNull(d.OutlineProblem);
        (double x0, double y0, double x1, double y1) = d.Contours[0].BoundsXY();
        Assert.Equal((width, height), (Math.Round(x1 - x0, 1), Math.Round(y1 - y0, 1)));

        // com uma fresa que alcança a altura toda, o plano de antes cortava a peça
        BankTool mill = new(90) { Name = "Fresa longa", Type = BankToolType.EndMill, Diameter = 12, Flutes = 4, CuttingLength = 130, StickOut = 135 };
        PlanResult plan = AssistPlanner.Plan(new PlanInput(d.Contours, d.Thickness, AssistLibrary.Defaults().Materials[3], [mill])
        {
            Depths = d.Depths, Pockets = d.Pockets, OutlineProblem = d.OutlineProblem,
        });
        Assert.DoesNotContain(plan.Operations, o => o.Kind == JobOpKind.Contour && o.ContourIndex == 0);
        Assert.Contains(plan.LeftOut, x => x.StartsWith("Contorno da peça: nesta posição", StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Notes, n => n.StartsWith("Contorno da peça por último", StringComparison.Ordinal));
    }

    [Fact]
    public void Peca_em_pe_continua_com_o_contorno_dela()
    {
        foreach (ModelTurn[] turns in (ModelTurn[][])[[], [ModelTurn.Flip]])
        {
            MeshFeatures f = Placed(F1Part.Mesh, turns);
            Assert.Null(StepPlanSource.FromMesh(f, f.Mesh.Bounds).OutlineProblem);
        }
    }
}
