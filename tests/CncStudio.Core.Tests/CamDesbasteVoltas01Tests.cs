using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>CAM-DESBASTE-VOLTAS-01: desbaste 3D em voltas no contorno.</summary>
public class CamDesbasteVoltas01Tests
{
    private const int Desbaste = 1;

    private static readonly TriangleMesh Peca = F1Part.Mesh; // a F2 é o mesmo 3D

    private static readonly CamTool Topo = new(2, 10, 8000, 1500, 300);

    /// <summary>A F2; com <paramref name="ramp"/>, o desbaste da calota passa para voltas no contorno.</summary>
    private static CamJob F2(double? ramp, double? step = null)
    {
        string path = Path.Combine(Path.GetDirectoryName(F1Part.Folder)!, "F2", "F2.casillas-job");
        CamJob job = CamJobJson.FromJson(File.ReadAllText(path)).Job!;
        job.PartMesh = Peca;
        CamOperationSpec s = job.Operations[Desbaste];
        s = s with { Surface3D = s.Surface3D! with { StepOver = step ?? s.Surface3D.StepOver } };
        job.Operations[Desbaste] = ramp is { } angle ? Voltas(s, angle) : s;
        return job;
    }

    private static CamOperationSpec Digita(CamOperationSpec s, double angle) =>
        CamJobInfo.SetMissing(s with { Surface3D = s.Surface3D! with { LoopRampAngle = angle } }, CamJobInfo.RampAngleField, false);

    // CAM-DESBASTE-ENTRADAS-01: a rampa deixou de vir com as voltas, agora é a entrada escolhida
    private static CamOperationSpec Voltas(CamOperationSpec s, double angle) => Digita(CamSurface3D.WithEntry(CamSurface3D.WithLoops(s, true), RoughEntryKind.Ramp), angle);

    private static string Programa(CamJob job)
    {
        JobBuild b = CamJobBuilder.Build(job, null);
        Assert.True(b.Ok, string.Join("; ", b.Errors));
        return b.Program;
    }

    private static CamOperation Percurso(CamJob job)
    {
        OperationResult r = CamSurface3D.Build(job, job.Operations[Desbaste]);
        Assert.True(r.Ok, r.Error);
        return r.Operation!;
    }

    private static (CamLeftoverResult Left, int Rapids) Sobra(CamJob job)
    {
        job.Operations.RemoveRange(Desbaste + 1, job.Operations.Count - Desbaste - 1);
        CamStockTimeline timeline = CamStockTimeline.Compute(job, null, F1Part.Bank());
        CamStockCompare compare = CamStockCompare.Create(timeline, job, Peca, out string? problem)!;
        Assert.Null(problem);
        return (CamLeftover.Create(timeline, job, compare).After(Desbaste)!, timeline.States[Desbaste].RapidHits);
    }

    private static IEnumerable<(ToolMove From, ToolMove To)> Cortes(CamOperation op) =>
        op.Moves.Zip(op.Moves.Skip(1)).Where(m => m.Second.Kind == MoveKind.Feed);

    private static List<ToolMove> Entradas(CamOperation op) => [.. Cortes(op).Where(m => m.From.Kind == MoveKind.Rapid).Select(m => m.To)];

    private static double EmPlanta(ToolMove a, ToolMove b) => Math.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Y - b.Y) * (a.Y - b.Y)));

    private static double Segundos(CamOperation op) => Cortes(op).Sum(m => Math.Sqrt(Math.Pow(EmPlanta(m.From, m.To), 2) + Math.Pow(m.To.Z - m.From.Z, 2)) / m.To.Feed * 60);

    [Fact]
    public void F2_tem_menos_descidas_menos_tempo_e_nao_deixa_mais_sobra_que_as_linhas()
    {
        CamJob loops = F2(3), lines = F2(null);
        CamOperation a = Percurso(loops), b = Percurso(lines);
        Assert.InRange(Entradas(a).Count, 1, 6);
        Assert.True(Entradas(b).Count > 50);
        Assert.True(Segundos(a) <= Segundos(b), $"{Segundos(a)} e {Segundos(b)}");
        (CamLeftoverResult left, int rapids) = Sobra(loops);
        Assert.Equal(0, rapids);
        Assert.InRange(left.GougeVolume, 0, 0.5);
        Assert.True(left.Volume <= Sobra(lines).Left.Volume, $"{left.Volume}");
    }

    [Fact]
    public void Nunca_passa_da_peca_com_a_sobra_nem_entre_os_pontos()
    {
        CamJob job = F2(3);
        CamOperationSpec s = job.Operations[Desbaste];
        ITipCutter cutter = SurfaceCutters.Create(Peca, CutterShape.Flat, s.Tool.Radius + s.Surface3D!.WallStock, 0);
        Assert.All(Cortes(Percurso(job)), m =>
        {
            for (int k = 0; k <= 8; k++)
            {
                double t = k / 8.0, z = m.From.Z + ((m.To.Z - m.From.Z) * t);
                double least = cutter.TipHeight(m.From.X + ((m.To.X - m.From.X) * t), m.From.Y + ((m.To.Y - m.From.Y) * t)) is { } tip ? tip + s.Surface3D.FloorStock : s.Levels.BottomZ;
                Assert.True(z >= least - 0.01, $"{z} e {least}");
            }
        });
    }

    [Fact]
    public void Passo_largo_nao_deixa_nucleo_em_pe()
    {
        // as voltas extras tiram o que o passo de 5,5 com fresa de 6 deixaria: a sobra é a do passo fino
        double wide = Sobra(F2(3, 5.5)).Left.Volume, thin = Sobra(F2(3, 1)).Left.Volume;
        Assert.InRange(wide, thin * 0.98, thin * 1.02);
    }

    [Fact]
    public void Area_fechada_entra_em_rampa_no_angulo_digitado()
    {
        foreach (double angle in new[] { 1.0, 3.0 })
        {
            CamOperation op = Bloco(Bolsao(40), new RoughLoops(angle));
            // depois da entrada, nenhuma descida mais inclinada que o digitado
            Assert.All(Cortes(op).Where(m => m.From.Kind == MoveKind.Feed && m.To.Z < m.From.Z - 1e-6),
                m => Assert.True(Math.Atan((m.From.Z - m.To.Z) / EmPlanta(m.From, m.To)) * 180 / Math.PI <= angle + 0.01));
            // a prumo só até encostar no material
            double before = 0;
            foreach (ToolMove e in Entradas(op))
            {
                Assert.True(e.Z >= before - 1e-6, $"entrou a prumo até {e.Z} com o material em {before}");
                before -= 2;
            }

            Assert.Contains(op.Warnings, w => w.StartsWith("Entrada em rampa de até ", StringComparison.Ordinal));
            Assert.DoesNotContain(op.Warnings, w => w.StartsWith("Entrada a prumo", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void Bolsao_apertado_entra_a_prumo_e_avisa()
    {
        CamOperation op = Bloco(Bolsao(11.5), new RoughLoops(3));
        Assert.Contains(op.Warnings, w => w.StartsWith("Entrada a prumo em ", StringComparison.Ordinal) && CamWarnings.Classify(w, false) == CamWarningLevel.Check);
    }

    [Fact]
    public void Lado_aberto_entra_por_fora_do_bruto_e_vai_de_fora_para_a_peca()
    {
        CamOperation op = Bloco(Ilha(), new RoughLoops(3));
        Assert.All(Entradas(op), e => Assert.True(Math.Max(Math.Abs(e.X), Math.Abs(e.Y)) >= 30 + Topo.Radius - 0.6, $"entrou em X{e.X} Y{e.Y}"));
        Assert.DoesNotContain(op.Warnings, w => w.StartsWith("Entrada", StringComparison.Ordinal));
        double Wall(ToolMove m) => Math.Max(Math.Abs(m.X), Math.Abs(m.Y));
        List<ToolMove> first = [.. Cortes(op).Select(m => m.To).Where(m => m.Z == -2)];
        Assert.True(first.Take(first.Count / 4).Average(Wall) > first.TakeLast(first.Count / 4).Average(Wall) + 3);
        // concordante: a ilha fica à direita, a volta anda no sentido horário
        Assert.True(Cortes(op).Where(m => m.From.Kind == MoveKind.Feed).Sum(m => (m.From.X * m.To.Y) - (m.From.Y * m.To.X)) < 0);
    }

    [Fact]
    public void Bruto_redondo_entra_por_fora_dele()
    {
        CamOperation op = Bloco(Ilha(), new RoughLoops(3, (-30, -30, 30, 30), (x, y) => (x * x) + (y * y) <= 900));
        Assert.All(Entradas(op), e => Assert.True(Math.Sqrt((e.X * e.X) + (e.Y * e.Y)) >= 30 + Topo.Radius - 0.6, $"entrou em X{e.X} Y{e.Y}"));
    }

    [Theory]
    [InlineData(CutterShape.Ball, 0)]
    [InlineData(CutterShape.BullNose, 1)]
    public void Esferica_e_toroidal_tambem_saem_sem_entrar_na_peca(CutterShape shape, double corner)
    {
        OperationResult r = SurfaceRoughing.Run(Peca, Topo, new CamLevels(20, 5, 0, -10, 2.5), new RoughParams(4) { Loops = new RoughLoops(3) }, shape, corner, null);
        Assert.True(r.Ok, r.Error);
        ITipCutter cutter = SurfaceCutters.Create(Peca, shape, Topo.Radius, corner);
        Assert.All(Cortes(r.Operation!), m => Assert.True(cutter.TipHeight(m.To.X, m.To.Y) is not { } tip || m.To.Z >= tip - 1e-6));
        Assert.InRange(Entradas(r.Operation!).Count, 1, 150);
    }

    [Fact]
    public void Termina_um_nivel_antes_do_proximo()
    {
        double[] z = [.. Cortes(Percurso(F2(3))).Where(m => m.From.Kind == MoveKind.Feed && m.From.Z == m.To.Z).Select(m => m.To.Z).Distinct()];
        Assert.Equal(z.OrderDescending(), z);
    }

    // ------------------------------------------------------------- operação no trabalho

    [Fact]
    public void Angulo_vazio_deixa_incompleta_e_so_conta_na_rampa()
    {
        CamJob job = F2(null);
        CamOperationSpec on = CamSurface3D.WithEntry(CamSurface3D.WithLoops(job.Operations[Desbaste], true), RoughEntryKind.Ramp);
        Assert.Equal([CamJobInfo.RampAngleField], CamJobInfo.MissingFields(on));
        job.Operations[Desbaste] = on;
        Assert.False(CamJobBuilder.Build(job, null).Ok);
        Assert.Empty(CamJobInfo.MissingFields(CamSurface3D.WithEntry(on, RoughEntryKind.Plunge)));
        job.Operations[Desbaste] = Digita(on, 95);
        Assert.Contains("ângulo da rampa", CamSurface3D.Build(job, job.Operations[Desbaste]).Error!, StringComparison.Ordinal);
    }

    [Fact]
    public void Voltar_para_as_linhas_da_o_programa_e_o_arquivo_de_antes()
    {
        CamJob job = F2(null);
        string before = Programa(job), file = CamJobJson.ToJson(job);
        job.Operations[Desbaste] = CamSurface3D.WithLoops(job.Operations[Desbaste], true);
        Assert.NotEqual(before, Programa(job));
        job.Operations[Desbaste] = CamSurface3D.WithLoops(job.Operations[Desbaste], false);
        Assert.Equal(before, Programa(job));
        Assert.Equal(file, CamJobJson.ToJson(job));
        Assert.DoesNotContain("voltasNoContorno", file, StringComparison.Ordinal);
    }

    [Fact]
    public void Salvar_e_abrir_da_o_mesmo_programa_em_Fanuc_e_em_Siemens()
    {
        CamJob job = F2(2.5);
        foreach (CamDialect dialect in new[] { CamDialect.Fanuc, CamDialect.Siemens })
        {
            job.Dialect = dialect;
            CamJob again = CamJobJson.FromJson(CamJobJson.ToJson(job)).Job!;
            again.PartMesh = Peca;
            Assert.Equal(job.Operations[Desbaste].Surface3D, again.Operations[Desbaste].Surface3D);
            Assert.Equal(Programa(job), Programa(again));
        }
    }

    // ------------------------------------------------------------- peças simples: bloco 60 × 60, 6 mm de fundo

    private static CamOperation Bloco(TriangleMesh part, RoughLoops loops)
    {
        OperationResult r = SurfaceRoughing.Run(part, Topo, new CamLevels(20, 5, 0, -6, 2), new RoughParams(4, 0, 0) { Loops = loops with { Stock = (-30, -30, 30, 30) } }, CutterShape.Flat, 0, null);
        Assert.True(r.Ok, r.Error);
        Assert.All(r.Operation!.Moves.Where(m => m.Kind == MoveKind.Feed), m => Assert.True(m.Z >= -6 - 1e-9));
        return r.Operation;
    }

    /// <summary>Bolsão quadrado de <paramref name="side"/> mm no meio do bloco.</summary>
    internal static TriangleMesh Bolsao(double side) => Degrau(side / 2, 0, -6);

    /// <summary>Ilha de 20 × 20 no meio do bloco.</summary>
    internal static TriangleMesh Ilha() => Degrau(10, -6, 0);

    /// <summary>Topo do bloco em <paramref name="outside"/>, e em <paramref name="inside"/> dentro do quadrado do meio, com as paredes entre os dois.</summary>
    private static TriangleMesh Degrau(double half, double outside, double inside)
    {
        var t = new List<(Point3, Point3, Point3)>();
        void Quad(Point3 a, Point3 b, Point3 c, Point3 d)
        {
            t.Add((a, b, c));
            t.Add((a, c, d));
        }

        double[] x = [-30, -half, half, 30];
        for (int i = 0; i < 3; i++)
        {
            for (int j = 0; j < 3; j++)
            {
                double z = i == 1 && j == 1 ? inside : outside;
                Quad(new(x[i], x[j], z), new(x[i + 1], x[j], z), new(x[i + 1], x[j + 1], z), new(x[i], x[j + 1], z));
            }
        }

        Point2[] c = [new(-half, -half), new(half, -half), new(half, half), new(-half, half)];
        for (int i = 0; i < 4; i++)
        {
            Point2 a = c[i], b = c[(i + 1) % 4];
            Quad(new(a.X, a.Y, outside), new(b.X, b.Y, outside), new(b.X, b.Y, inside), new(a.X, a.Y, inside));
        }

        return new TriangleMesh(t);
    }
}
