using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;

namespace CncStudio.Core.Tests;

/// <summary>CAM-3D-01: fresa de topo e toroidal sobre a malha; desbaste e acabamento 3D como operações do Trabalho.</summary>
public class Cam3D01Tests
{
    private static TriangleMesh Quad(double x0, double y0, double x1, double y1, Func<double, double, double> z) => new(
    [
        (new Point3(x0, y0, z(x0, y0)), new Point3(x1, y0, z(x1, y0)), new Point3(x1, y1, z(x1, y1))),
        (new Point3(x0, y0, z(x0, y0)), new Point3(x1, y1, z(x1, y1)), new Point3(x0, y1, z(x0, y1))),
    ]);

    // cúpula (meia esfera) de raio r com centro da base em (cx, cy, zb), fatias finas
    private static TriangleMesh Dome(double cx, double cy, double zb, double r, int n = 48)
    {
        var tris = new List<(Point3, Point3, Point3)>();
        Point3 P(int i, int j)
        {
            double phi = Math.PI / 2 * i / n, th = 2 * Math.PI * j / (2 * n);
            return new Point3(cx + (r * Math.Cos(phi) * Math.Cos(th)), cy + (r * Math.Cos(phi) * Math.Sin(th)), zb + (r * Math.Sin(phi)));
        }

        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < 2 * n; j++)
            {
                tris.Add((P(i, j), P(i, j + 1), P(i + 1, j + 1)));
                tris.Add((P(i, j), P(i + 1, j + 1), P(i + 1, j)));
            }
        }

        return new TriangleMesh(tris);
    }

    [Fact]
    public void Fresa_de_topo_encosta_no_plano_na_rampa_e_no_degrau()
    {
        var flat = new FlatCutter(Quad(0, 0, 100, 100, (_, _) => 5), 4);
        Assert.Equal(5, flat.TipHeight(50, 50)!.Value, 9);

        // rampa z = 0,5·x: o disco encosta no ponto mais alto (x + R)
        var ramp = new FlatCutter(Quad(0, 0, 100, 100, (x, _) => 0.5 * x), 4);
        Assert.Equal(0.5 * 54, ramp.TipHeight(50, 50)!.Value, 9);

        // degrau: caixa 20 × 20 de topo Z10 sobre nada; a 3 mm da borda o disco Ø8 já fica no topo
        var step = new FlatCutter(Quad(0, 0, 20, 20, (_, _) => 10), 4);
        Assert.Equal(10, step.TipHeight(23, 10)!.Value, 9);
        Assert.Null(step.TipHeight(25, 10));
    }

    [Fact]
    public void Toroidal_na_rampa_bate_com_a_conta()
    {
        double slope = Math.Tan(20 * Math.PI / 180);
        // rampa inclinada numa direção qualquer (entre amostras do anel)
        double dir = 7.3 * Math.PI / 180;
        TriangleMesh mesh = Quad(-50, -50, 150, 150, (x, y) => ((x * Math.Cos(dir)) + (y * Math.Sin(dir))) * slope);
        const double r = 5, rc = 1;
        ITipCutter bull = SurfaceCutters.Create(mesh, CutterShape.BullNose, r, rc);
        double u = (50 * Math.Cos(dir)) + (50 * Math.Sin(dir));
        double cos = Math.Cos(Math.Atan(slope));
        double expected = ((u + r - rc) * slope) + (rc / cos) - rc;
        double got = bull.TipHeight(50, 50)!.Value;
        // a amostra do anel nunca fica acima da conta e fica a menos de 0,01 abaixo
        Assert.InRange(expected - got, -1e-9, 0.01);
    }

    [Fact]
    public void Desbaste_com_topo_nunca_desce_abaixo_da_cupula_mais_a_sobra()
    {
        TriangleMesh dome = Dome(30, 20, -15, 15);
        var tool = new CamTool(1, 10, 3000, 800, 300);
        var levels = new CamLevels(50, 2, 0, -15, 3);
        OperationResult r = SurfaceRoughing.Run(dome, tool, levels, new RoughParams(4, 0.5, 0.5, 0.5), CutterShape.Flat, 0, (-11, -16, 81, 66));
        Assert.True(r.Ok, r.Error);
        int below = 0, cuts = 0;
        IReadOnlyList<ToolMove> m = r.Operation!.Moves;
        for (int k = 1; k < m.Count; k++)
        {
            if (m[k].Kind == MoveKind.Rapid)
            {
                continue;
            }

            for (int s = 0; s <= 20; s++)
            {
                double t = s / 20.0;
                double x = m[k - 1].X + ((m[k].X - m[k - 1].X) * t), y = m[k - 1].Y + ((m[k].Y - m[k - 1].Y) * t), z = m[k - 1].Z + ((m[k].Z - m[k - 1].Z) * t);
                cuts++;
                // cúpula verdadeira: o ponto mais alto dentro do disco de raio R + sobra
                double d = Math.Max(0, Math.Sqrt(((x - 30) * (x - 30)) + ((y - 20) * (y - 20))) - 5.5);
                double top = d < 15 ? -15 + Math.Sqrt((15 * 15) - (d * d)) : double.NegativeInfinity;
                // a malha fica dentro da esfera (cordas): folga de 0,1
                if (z < top + 0.5 - 0.1)
                {
                    below++;
                }
            }
        }

        Assert.True(cuts > 100);
        Assert.Equal(0, below);
        // corta até o fundo longe da cúpula
        Assert.Contains(m, q => q.Kind == MoveKind.Feed && Math.Abs(q.Z + 15) < 1e-9 && q.X < 5);
        Assert.Contains("DESBASTE 3D TOPO", r.Operation.Name, StringComparison.Ordinal);
    }

    private static CamJob Job(TriangleMesh? mesh, JobOpKind kind, BankTool bankTool)
    {
        CamJob job = CamJobJson.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "trabalhos-referencia", "fresa-bloco-siemens.casillas-job")).Replace("\r\n", "\n")).Job!;
        job.PartMesh = mesh;
        CamOperationSpec s = CamJobInfo.NewOperation(kind, ContourSide.Outside, -1) with { Levels = new CamLevels(50, 2, 0, -15, 3) };
        s = ToolBankPick.Apply(s, bankTool);
        s = CamJobInfo.SetMissing(CamJobInfo.SetMissing(CamJobInfo.SetMissing(CamJobInfo.SetMissing(s, CamJobInfo.Surface3DStepOverField, false),
            CamJobInfo.Surface3DWallField, false), CamJobInfo.Surface3DFloorField, false), CamJobInfo.Surface3DToleranceField, false);
        s = kind == JobOpKind.Rough3D ? CamSurface3D.WithEntry(s, Cam3D.RoughEntryKind.Plunge) : s; // CAM-DESBASTE-ENTRADAS-01: a entrada é obrigatória
        s = s with { Tool = s.Tool with { SpindleRpm = 3000, FeedXY = 800, FeedZ = 300 }, Surface3D = s.Surface3D! with { StepOver = 3, Tolerance = 0.02, WallStock = 0.3, FloorStock = 0.3 } };
        job.Operations.Clear();
        job.Operations.Add(s);
        return job;
    }

    private static BankTool Flat10 => new(1) { Name = "Topo D10", Diameter = 10, Type = BankToolType.EndMill };

    private static BankTool Ball6 => new(2) { Name = "Esferica D6", Diameter = 6, Type = BankToolType.BallEndMill };

    [Fact]
    public void Operacoes_3D_saem_no_programa_do_trabalho()
    {
        TriangleMesh dome = Dome(30, 20, -15, 15, 24);
        JobBuild rough = CamJobBuilder.Build(Job(dome, JobOpKind.Rough3D, Flat10), null);
        Assert.True(rough.Ok, string.Join("; ", rough.Errors));
        Assert.Contains("DESBASTE 3D TOPO D10", rough.Operations[0].Name, StringComparison.Ordinal);
        // começa cada passada fora do bruto (70 × 50 em X−5…65, Y−5…45)
        Assert.True(rough.Operations[0].Moves.Where(q => q.Kind != MoveKind.Rapid).Min(q => q.X) < -5);

        JobBuild finish = CamJobBuilder.Build(Job(dome, JobOpKind.Finish3D, Ball6), null);
        Assert.True(finish.Ok, string.Join("; ", finish.Errors));
        Assert.Contains("VARREDURA 3D BOLA D6", finish.Operations[0].Name, StringComparison.Ordinal);
        // o pacote do CAM leva a esférica (o Code simula a ponta redonda)
        HandoffTool t2 = CamHandoff.Create(Job(dome, JobOpKind.Finish3D, Ball6), finish.Program, null, new ToolBank("b", "B", ToolBankMachine.Mill) { Tools = [Ball6] }).Tools.Single();
        Assert.Equal("esferica", t2.Type);
    }

    [Fact]
    public void Sem_malha_ou_com_ferramenta_errada_nao_gera()
    {
        TriangleMesh dome = Dome(30, 20, -15, 15, 12);
        Assert.Contains(CamJobBuilder.Build(Job(null, JobOpKind.Rough3D, Flat10), null).Errors, e => e.Contains("abra a peça 3D", StringComparison.Ordinal));
        Assert.Contains(CamJobBuilder.Build(Job(dome, JobOpKind.Finish3D, Flat10), null).Errors, e => e.Contains("use fresa esférica", StringComparison.Ordinal));
        Assert.Contains(CamJobBuilder.Build(Job(dome, JobOpKind.Rough3D, new BankTool(1) { Diameter = 10 }), null).Errors, e => e.Contains("forma da ferramenta", StringComparison.Ordinal));
        Assert.Contains(CamJobBuilder.Build(Job(dome, JobOpKind.Rough3D, new BankTool(1) { Diameter = 10, Type = BankToolType.BullNoseEndMill }), null).Errors,
            e => e.Contains("raio de canto", StringComparison.Ordinal));

        // operação nova: passo e sobras vazios
        CamOperationSpec fresh = CamJobInfo.NewOperation(JobOpKind.Rough3D, ContourSide.Outside, -1);
        Assert.Contains("Passo lateral 3D", CamJobInfo.MissingError(fresh));
        Assert.DoesNotContain(CamJobInfo.Surface3DToleranceField, CamJobInfo.MissingFields(fresh));
        Assert.Contains(CamJobInfo.Surface3DToleranceField, CamJobInfo.MissingFields(CamJobInfo.NewOperation(JobOpKind.Finish3D, ContourSide.Outside, -1)));
    }

    [Fact]
    public void Arquivo_guarda_os_campos_3D()
    {
        CamJob job = Job(null, JobOpKind.Rough3D, new BankTool(1) { Diameter = 10, Type = BankToolType.BullNoseEndMill, CornerRadius = 1 });
        JobLoadResult again = CamJobJson.FromJson(CamJobJson.ToJson(job));
        Assert.True(again.Ok, again.Error);
        CamOperationSpec s = again.Job!.Operations[0];
        Assert.Equal(JobOpKind.Rough3D, s.Kind);
        Assert.Equal((3.0, 0.3, 0.3, "toroidal", 1.0), (s.Surface3D!.StepOver, s.Surface3D.WallStock, s.Surface3D.FloorStock, s.Surface3D.ToolType, s.Surface3D.CornerRadius));
        Assert.Null(again.Job.PartMesh);
    }
}
