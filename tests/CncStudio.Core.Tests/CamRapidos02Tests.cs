using CncStudio.Core.Cam;
using CncStudio.Core.Geometry;
using Xunit;

namespace CncStudio.Core.Tests;

/// <summary>CAM-RAPIDO-02: rápido sobe reto, anda e desce reto, em toda operação (como nos CAMs de mercado).</summary>
public class CamRapidos02Tests
{
    private static readonly CamTool Tool = new(1, 10, 3000, 1000, 300, "Fresa D10");
    private static readonly CamTool Drill = new(2, 8, 1000, 100, 80, "Broca D8");
    private static readonly CamLevels Levels = new(50, 2, 0, -8, 3);

    /// <summary>Rápidos (sem eixo rotativo) que andam em X/Y e mudam Z no mesmo movimento, ou que andam abaixo de <paramref name="minXyZ"/>.</summary>
    internal static List<string> Diagonals(IReadOnlyList<ToolMove> moves, double minXyZ = double.NegativeInfinity)
    {
        var bad = new List<string>();
        for (int i = 1; i < moves.Count; i++)
        {
            ToolMove p = moves[i - 1], m = moves[i];
            if (m.Kind != MoveKind.Rapid || m.RotaryLetter is not null || p.RotaryLetter is not null)
            {
                continue;
            }

            bool travels = Math.Abs(m.X - p.X) > 1e-6 || Math.Abs(m.Y - p.Y) > 1e-6;
            if (travels && Math.Abs(m.Z - p.Z) > 1e-6)
            {
                bad.Add($"{i}: ({p.X:0.###}; {p.Y:0.###}; Z{p.Z:0.###}) → ({m.X:0.###}; {m.Y:0.###}; Z{m.Z:0.###})");
            }
            else if (travels && m.Z < minXyZ - 1e-6)
            {
                bad.Add($"{i}: anda em rápido em Z{m.Z:0.###}, abaixo do topo Z{minXyZ:0.###}");
            }
        }

        return bad;
    }

    /// <summary>Bolsão 80 × 60 com ilha Ø20 no meio e um furo de Ø8 num canto (para o pré-furo).</summary>
    private static CamJob Job(CamOperationSpec op, bool withDrill)
    {
        var job = new CamJob { ProgramNumber = 1001, WorkOffset = 54, Zero = JobZero.Legacy, Name = "RAPIDOS" };
        job.Contours.Add(Contour.Rectangle(0, 0, 80, 60));
        job.Contours.Add(Contour.Circle(new Point2(40, 30), 10));
        job.Contours.Add(Contour.Circle(new Point2(12, 12), 4));
        if (withDrill)
        {
            job.Operations.Add(new CamOperationSpec(JobOpKind.Drilling, Drill, Levels with { BottomZ = -10 }) { ContourIndex = 2, Drill = new DrillSpec(DrillCycleKind.Drill, 0, 0) });
        }

        job.Operations.Add(op);
        return job;
    }

    public static TheoryData<PocketStrategy, PocketEntry, bool> Pockets()
    {
        var data = new TheoryData<PocketStrategy, PocketEntry, bool>();
        foreach (PocketStrategy s in Enum.GetValues<PocketStrategy>())
        {
            foreach (PocketEntry e in Enum.GetValues<PocketEntry>())
            {
                foreach (bool islands in new[] { false, true })
                {
                    data.Add(s, e, islands);
                }
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Pockets))]
    public void Bolsao_nao_sobe_nem_desce_andando(PocketStrategy strategy, PocketEntry entry, bool islands)
    {
        var p = new PocketParams(50, 0, 2)
        {
            Strategy = strategy, Entry = entry, RampAngle = 5, HelixDiameter = 12, HelixPitch = 1, OptimalLoad = 2,
        };
        CamJob job = Job(new CamOperationSpec(JobOpKind.Pocket, Tool, Levels) { ContourIndex = 0, PocketParams = p, Islands = islands }, entry == PocketEntry.PreDrill);
        IReadOnlyList<JobOpResult> rs = CamJobBuilder.BuildOperations(job, null);
        JobOpResult r = rs[^1];
        if (r.Result?.Error is { } error)
        {
            // combinações que a operação recusa (ex.: adaptativo só com hélice ou pré-furo) não interessam aqui
            Assert.False(string.IsNullOrEmpty(error));
            return;
        }

        Assert.Empty(Diagonals(r.Result!.Operation!.Moves, Levels.TopZ));
    }

    [Theory]
    [InlineData(ContourSide.Outside, false)]
    [InlineData(ContourSide.Inside, false)]
    [InlineData(ContourSide.OnLine, false)]
    [InlineData(ContourSide.Outside, true)]
    [InlineData(ContourSide.Inside, true)]
    public void Contorno_nao_sobe_nem_desce_andando(ContourSide side, bool comp)
    {
        CamJob job = Job(new CamOperationSpec(JobOpKind.Contour, Tool, Levels) { ContourIndex = side == ContourSide.Inside ? 0 : 1, ContourParams = new ContourParams(side, true, comp, 0, 6) }, false);
        JobOpResult r = CamJobBuilder.BuildOperations(job, null)[^1];
        Assert.True(r.Ok, r.Result?.Error);
        Assert.Empty(Diagonals(r.Result!.Operation!.Moves, Levels.TopZ));
    }

    [Fact]
    public void Helice_anda_na_altura_segura_e_desce_reto()
    {
        // antes: rápido único da altura segura no começo do anel até a aproximação no ponto da hélice
        var p = new PocketParams(50, 0, 2) { Entry = PocketEntry.Helix, HelixDiameter = 12, HelixPitch = 1 };
        CamJob job = Job(new CamOperationSpec(JobOpKind.Pocket, Tool, Levels) { ContourIndex = 0, PocketParams = p }, false);
        IReadOnlyList<ToolMove> m = CamJobBuilder.BuildOperations(job, null)[^1].Result!.Operation!.Moves;
        int down = Enumerable.Range(1, m.Count - 1).First(i => m[i].Kind == MoveKind.Rapid && Math.Abs(m[i].Z - Levels.ClearanceZ) < 1e-9);
        Assert.Equal(m[down - 1].X, m[down].X, 6);
        Assert.Equal(m[down - 1].Y, m[down].Y, 6);
        Assert.Equal(Levels.SafeZ, m[down - 1].Z, 6);
    }

    [Fact]
    public void Adaptativo_de_borda_aberta_fica_reto()
    {
        // borda aberta liga por fora do bruto, no ar: só se confere que nenhum rápido anda e muda Z junto
        Contour stock = Contour.Rectangle(0, 0, 80, 50);
        Contour room = Contour.Rectangle(-25, -25, 130, 100);
        var p = new PocketParams(60, 0, 2) { Strategy = PocketStrategy.Adaptive, OptimalLoad = 2, AdaptiveStock = stock };
        OperationResult r = CamOperations.PocketWithIslands(room, [Contour.Circle(new Point2(40, 25), 10)], Tool, new CamLevels(20, 2, 0, -8, 4), p);
        Assert.True(r.Ok, r.Error);
        Assert.Empty(Diagonals(CamRapids.Straighten(r.Operation!.Moves)));
    }

    [Fact]
    public void Regra_sobe_antes_de_andar_e_anda_antes_de_descer()
    {
        ToolMove[] moves =
        [
            new(MoveKind.Rapid, 0, 0, 50),
            new(MoveKind.Rapid, 10, 0, 2), // desce andando
            new(MoveKind.Feed, 10, 0, -5),
            new(MoveKind.Rapid, 30, 0, 2), // sobe andando
            new(MoveKind.Rapid, 30, 0, 50) { RotaryLetter = "A", RotaryAngle = 90 }, // com rotativo: não mexe
        ];
        IReadOnlyList<ToolMove> s = CamRapids.Straighten(moves);
        Assert.Equal(7, s.Count);
        Assert.Equal((10.0, 0.0, 50.0), (s[1].X, s[1].Y, s[1].Z));
        Assert.Equal((10.0, 0.0, 2.0), (s[2].X, s[2].Y, s[2].Z));
        Assert.Equal((10.0, 0.0, 2.0), (s[4].X, s[4].Y, s[4].Z));
        Assert.Equal((30.0, 0.0, 2.0), (s[5].X, s[5].Y, s[5].Z));
        Assert.Equal("A", s[6].RotaryLetter);
        Assert.Empty(Diagonals(s));
    }

    [Theory]
    [InlineData("fresa-sem-bruto")]
    [InlineData("fresa-bloco-siemens")]
    [InlineData("fresa-fixacao")]
    [InlineData("fresa-3mais2")]
    [InlineData("fresa-texto-cilindro")]
    [InlineData("fresa-zero-centro-base")]
    [InlineData("fresa-zero-g55-canto")]
    public void Referencias_nao_tem_rapido_diagonal(string name)
    {
        string dir = Path.Combine(AppContext.BaseDirectory, "trabalhos-referencia");
        MachineProfile? machine = null;
        if (File.Exists(Path.Combine(dir, name + ".maquina.json")))
        {
            (machine, _) = MachineProfileJson.Parse(File.ReadAllText(Path.Combine(dir, name + ".maquina.json")));
        }

        CamJob job = CamJobJson.FromJson(File.ReadAllText(Path.Combine(dir, name + ".casillas-job")).Replace("\r\n", "\n")).Job!;
        foreach (JobOpResult r in CamJobBuilder.BuildOperations(job, machine))
        {
            // face girada e texto no cilindro saem no sistema da máquina (o Z da face vira outro eixo): a regra vale antes de girar
            if (r.Result?.Operation is { } op && job.Operations[r.Index] is { Face: null } s && s.Kind != JobOpKind.WrapText)
            {
                Assert.Empty(Diagonals(op.Moves));
            }
        }
    }

    // ---- CAM-RAPIDO-02b: 3+2, operação sem giro depois de face girada

    private static (CamJob Job, MachineProfile Machine) ThreePlusTwo()
    {
        string dir = Path.Combine(AppContext.BaseDirectory, "trabalhos-referencia");
        (MachineProfile? machine, string? error) = MachineProfileJson.Parse(File.ReadAllText(Path.Combine(dir, "fresa-3mais2.maquina.json")));
        Assert.Null(error);
        CamJob job = CamJobJson.FromJson(File.ReadAllText(Path.Combine(dir, "fresa-3mais2.casillas-job")).Replace("\r\n", "\n")).Job!;
        return (job, machine!);
    }

    [Fact]
    public void Operacao_sem_face_depois_da_face_girada_volta_os_eixos_a_zero()
    {
        (CamJob job, MachineProfile machine) = ThreePlusTwo();
        JobBuild b = CamJobBuilder.Build(job, machine);
        Assert.True(b.Ok, string.Join("; ", b.Errors));
        string[] lines = b.Program.Replace("\r\n", "\n").Split('\n');
        int pocket = Array.FindIndex(lines, l => l.StartsWith("(Bols", StringComparison.Ordinal));
        Assert.Equal(["(EIXO A A ZERO - NAO VERIFICADO EM MAQUINA)", "G0 A0.", "(EIXO C A ZERO - NAO VERIFICADO EM MAQUINA)", "G0 C0."], lines[(pocket + 1)..(pocket + 5)]);

        // a furação na face girada gira de novo (o pós sabe que os eixos estão em 0°)
        int drill = Array.FindIndex(lines, l => l.StartsWith("(Fura", StringComparison.Ordinal));
        Assert.Contains("G0 A90.", lines[drill..]);
        Assert.Contains("G0 C45.", lines[drill..]);

        // aviso Conferir em cada eixo que volta, como no fim do programa
        Assert.Equal(2, b.Warnings.Count(w => w.Contains("volta a 0° antes desta operação", StringComparison.Ordinal)));
    }

    [Fact]
    public void Sem_poder_voltar_a_zero_nao_gera()
    {
        (CamJob job, MachineProfile machine) = ThreePlusTwo();
        IReadOnlyList<CamOperation> ops = [.. CamJobBuilder.BuildOperations(job, machine).Where(r => r.Result?.Operation is not null).Select(r => r.Result!.Operation!)];
        Assert.Equal([(2, "A"), (2, "C")], CamPost.UnwindsBefore(ops));

        // perfil com o curso do A de 10° a 110°: 0° fora do curso, a operação de topo cortaria com a mesa girada
        string dir = Path.Combine(AppContext.BaseDirectory, "trabalhos-referencia");
        string text = File.ReadAllText(Path.Combine(dir, "fresa-3mais2.maquina.json")).Replace("\"MinAngle\": -30", "\"MinAngle\": 10");
        (MachineProfile? narrow, string? error) = MachineProfileJson.Parse(text);
        Assert.Null(error);
        JobBuild b = CamJobBuilder.Build(job, narrow);
        Assert.False(b.Ok);
        Assert.Contains(b.Errors, e => e.Contains("não pode voltar a 0°", StringComparison.Ordinal) && e.Contains("eixo A", StringComparison.Ordinal));
        Assert.Equal("", b.Program);
    }

    [Fact]
    public void Programa_sem_face_girada_nao_muda()
    {
        // sem rotativo nenhum, nada a voltar
        var p = new PocketParams(50, 0, 2);
        CamJob job = Job(new CamOperationSpec(JobOpKind.Pocket, Tool, Levels) { ContourIndex = 0, PocketParams = p }, true);
        IReadOnlyList<CamOperation> ops = CamJobBuilder.BuildOperations(job, null).Select(r => r.Result!.Operation!).ToList();
        Assert.Empty(CamPost.UnwindsBefore(ops));
    }
}
