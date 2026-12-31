using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;
using CncStudio.Core.Simulation;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>CAM-DESBASTE-ENTRADAS-01: camadas, entradas, alcance e limite de descida a prumo do desbaste 3D.</summary>
public class CamDesbasteEntradas01Tests
{
    // ---------------------------------------------------------------- camadas

    [Theory]
    [InlineData(2.5, "De Z2 a Z-10: 5 camadas de 2,4 mm.")]
    [InlineData(1, "De Z2 a Z-10: 12 camadas de 1 mm.")]
    [InlineData(20, "De Z2 a Z-10: 1 camada de 12 mm.")]
    public void CamadasDaDescidaMaxima(double step, string text)
    {
        CamOperationSpec s = CamJobInfo.NewOperation(JobOpKind.Rough3D, ContourSide.Outside, -1) with { Levels = new CamLevels(50, 5, 2, -10, step) };
        Assert.Equal(text, CamSurface3D.LayersText(s));
        Assert.Null(CamSurface3D.LayersText(CamJobInfo.SetMissing(s, CamNewOpValues.StepField, true)));
    }

    // ---------------------------------------------------------------- entradas: bloco 60 × 60, 6 mm de fundo, passes de 2

    private const double Angle = 3;

    private static readonly CamTool Topo = new(2, 10, 8000, 1500, 300);

    private static CamOperation Bloco(TriangleMesh part, bool loops, RoughEntryKind kind, double helix = 0)
    {
        var entry = new RoughLoops(Angle, (-30, -30, 30, 30)) { Kind = kind, HelixDiameter = helix };
        OperationResult r = SurfaceRoughing.Run(part, Topo, new CamLevels(20, 5, 0, -6, 2), new RoughParams(4, 0, 0) { Loops = loops ? entry : null, LineEntry = entry },
            CutterShape.Flat, 0, (-36, -36, 36, 36));
        Assert.True(r.Ok, r.Error);
        return r.Operation!;
    }

    /// <summary>
    /// Refaz o percurso no bloco: nenhum G00 no material, nenhum corte dentro da peça, descida inclinada até o ângulo. Devolve o material no
    /// fim e a maior altura atravessada em descida reta.
    /// </summary>
    private static (HeightMap Map, double Plunge) Corre(CamOperation op, TriangleMesh part)
    {
        var map = HeightMap.CreateForStock(Stock.Block(-30, 30, -30, 30, -7, 0));
        ITipCutter wall = SurfaceCutters.Create(part, CutterShape.Flat, Topo.Radius - 0.02, 0);
        var profile = new ToolProfile(ToolTipShape.Flat, Topo.Radius, 0);
        double plunge = 0;
        foreach ((ToolMove a, ToolMove b) in op.Moves.Zip(op.Moves.Skip(1)))
        {
            if (b.Kind == MoveKind.Rapid)
            {
                Assert.True(map.HighestIn(b.X, b.Y, 0, Topo.Radius) <= b.Z, $"G00 no material em X{b.X} Y{b.Y} Z{b.Z}");
                continue;
            }

            double r = b.IsArc ? Dist(a.X, a.Y, b.Center.X, b.Center.Y) : 0, flat = b.IsArc ? Math.PI * r : Dist(a.X, a.Y, b.X, b.Y), down = a.Z - b.Z;
            if (flat < 1e-9)
            {
                if (a.Kind != MoveKind.Rapid)
                {
                    continue; // degrau de 0,015 mm no canto da peça, não é entrada
                }

                plunge = Math.Max(plunge, map.HighestIn(b.X, b.Y, 0, Topo.Radius) - b.Z);
            }
            else if (down > 1e-6)
            {
                Assert.True(Math.Atan(down / flat) * 180 / Math.PI <= Angle + 0.01, $"{Math.Atan(down / flat) * 180 / Math.PI}°");
                Assert.True(b.Feed * down / Math.Sqrt((flat * flat) + (down * down)) <= Topo.FeedZ + 1e-6);
            }

            if (b.IsArc)
            {
                Assert.Equal(r, Dist(b.X, b.Y, b.Center.X, b.Center.Y), 6);
            }

            double start = Math.Atan2(a.Y - b.Center.Y, a.X - b.Center.X);
            int n = Math.Max(1, (int)Math.Ceiling(flat / 0.1));
            for (int i = 1; i <= n; i++)
            {
                double t = (double)i / n, x = a.X + ((b.X - a.X) * t), y = a.Y + ((b.Y - a.Y) * t), z = a.Z - (down * t);
                if (b.IsArc)
                {
                    (x, y) = (b.Center.X + (r * Math.Cos(start + (Math.PI * t))), b.Center.Y + (r * Math.Sin(start + (Math.PI * t))));
                }

                Assert.True(wall.TipHeight(x, y) is not { } tip || z >= tip - 1e-6, $"dentro da peça em X{x} Y{y} Z{z}");
                map.CutProfile(x, y, profile, z);
            }
        }

        return (map, plunge);
    }

    private static double Dist(double x0, double y0, double x1, double y1) => Math.Sqrt(((x1 - x0) * (x1 - x0)) + ((y1 - y0) * (y1 - y0)));

    private static bool Avisa(CamOperation op, string start, CamWarningLevel level) =>
        op.Warnings.Any(w => w.StartsWith(start, StringComparison.Ordinal) && CamWarnings.Classify(w, false) == level);

    [Theory]
    [InlineData(false, RoughEntryKind.Ramp)]
    [InlineData(true, RoughEntryKind.Ramp)]
    [InlineData(false, RoughEntryKind.Helix)]
    [InlineData(true, RoughEntryKind.Helix)]
    public void Area_fechada_entra_pela_entrada_escolhida_e_limpa_o_bolsao(bool loops, RoughEntryKind kind)
    {
        CamOperation op = Bloco(CamDesbasteVoltas01Tests.Bolsao(40), loops, kind, helix: 16);
        (HeightMap map, double plunge) = Corre(op, CamDesbasteVoltas01Tests.Bolsao(40));
        Assert.True(plunge < 0.1, $"{plunge} mm a prumo");
        // o bolsão todo no fundo, menos os cantos que a fresa não alcança
        for (double x = -19; x <= 19; x += 0.5)
        {
            Assert.All(new[] { -14.0, 0, 14 }, y => Assert.Equal(-6, map.GetHeightAt(x, y), 2));
        }

        Assert.Equal(kind == RoughEntryKind.Helix, op.Moves.Any(m => m.Kind == MoveKind.ArcCcw));
        Assert.True(Avisa(op, kind == RoughEntryKind.Helix ? "Entrada em hélice de Ø16 mm em 3 pontos" : "Entrada em rampa de até ", CamWarningLevel.Reminder), string.Join("; ", op.Warnings));
        Assert.DoesNotContain(op.Warnings, w => w.StartsWith("Entrada a prumo", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Helice_que_nao_cabe_entra_em_rampa_e_diz_quantas(bool loops)
    {
        CamOperation op = Bloco(CamDesbasteVoltas01Tests.Bolsao(24), loops, RoughEntryKind.Helix, helix: 28);
        Assert.DoesNotContain(op.Moves, m => m.IsArc);
        Assert.True(Corre(op, CamDesbasteVoltas01Tests.Bolsao(24)).Plunge < 0.1);
        Assert.True(Avisa(op, "Entrada em hélice não coube em 3 pontos", CamWarningLevel.Reminder), string.Join("; ", op.Warnings));
        Assert.True(Avisa(op, "Entrada em rampa de até ", CamWarningLevel.Reminder));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Trecho_curto_demais_entra_a_prumo_e_avisa(bool loops)
    {
        CamOperation op = Bloco(CamDesbasteVoltas01Tests.Bolsao(11.5), loops, RoughEntryKind.Ramp);
        Assert.True(Avisa(op, "Entrada a prumo em ", CamWarningLevel.Check));
    }

    [Theory]
    [InlineData(false, RoughEntryKind.Plunge)]
    [InlineData(false, RoughEntryKind.Ramp)]
    [InlineData(false, RoughEntryKind.Helix)]
    [InlineData(true, RoughEntryKind.Plunge)]
    [InlineData(true, RoughEntryKind.Ramp)]
    [InlineData(true, RoughEntryKind.Helix)]
    public void Lado_aberto_desce_fora_do_bruto_em_qualquer_entrada(bool loops, RoughEntryKind kind)
    {
        CamOperation op = Bloco(CamDesbasteVoltas01Tests.Ilha(), loops, kind, helix: 16);
        (HeightMap map, double plunge) = Corre(op, CamDesbasteVoltas01Tests.Ilha());
        if (loops || kind != RoughEntryKind.Plunge) // nas linhas, a prumo é a descida de sempre: em cada trecho, também junto da ilha
        {
            Assert.True(plunge < 0.1, $"{plunge} mm a prumo");
            Assert.DoesNotContain(op.Warnings, w => w.StartsWith("Entrada", StringComparison.Ordinal));
        }

        Assert.Equal(-6, map.GetHeightAt(20, 20), 2);
        Assert.Equal(0, map.GetHeightAt(0, 0), 2);
    }

    [Fact]
    public void A_prumo_escolhida_nas_voltas_desce_reto_e_diz_para_conferir()
    {
        CamOperation op = Bloco(CamDesbasteVoltas01Tests.Bolsao(40), true, RoughEntryKind.Plunge);
        Assert.InRange(Corre(op, CamDesbasteVoltas01Tests.Bolsao(40)).Plunge, 1.9, 2.1);
        Assert.True(Avisa(op, "Entrada a prumo em 3 pontos, escolhida na operação", CamWarningLevel.Check), string.Join("; ", op.Warnings));
    }

    [Fact]
    public void Helice_menor_que_a_ferramenta_e_angulo_errado_sao_recusados()
    {
        string? Error(RoughEntry entry) => SurfaceRoughing.Run(CamDesbasteVoltas01Tests.Bolsao(40), Topo, new CamLevels(20, 5, 0, -6, 2), new RoughParams(4) { LineEntry = entry }, CutterShape.Flat, 0, null).Error;
        Assert.Contains("Ø da hélice", Error(new RoughEntry(3) { Kind = RoughEntryKind.Helix, HelixDiameter = 10 })!, StringComparison.Ordinal);
        Assert.Contains("ângulo da rampa", Error(new RoughEntry(0))!, StringComparison.Ordinal);
        Assert.Null(Error(new RoughEntry(0) { Kind = RoughEntryKind.Plunge }));
    }

    // ---------------------------------------------------------------- operação no trabalho

    [Fact]
    public void Entrada_Ø_e_angulo_vazios_travam_e_contam_so_onde_valem()
    {
        CamOperationSpec s = CamJobInfo.NewOperation(JobOpKind.Rough3D, ContourSide.Outside, -1);
        Assert.Contains(CamJobInfo.RoughEntryField, CamJobInfo.MissingFields(s));
        s = s with { MissingFields = [CamJobInfo.RoughEntryField] };
        CamOperationSpec helix = CamSurface3D.WithEntry(s, RoughEntryKind.Helix);
        Assert.Equal([CamJobInfo.RampAngleField, CamJobInfo.HelixDiameterField], CamJobInfo.MissingFields(helix));
        Assert.Equal([CamJobInfo.RampAngleField], CamJobInfo.MissingFields(CamSurface3D.WithEntry(helix, RoughEntryKind.Ramp)));
        Assert.Empty(CamJobInfo.MissingFields(CamSurface3D.WithEntry(helix, RoughEntryKind.Plunge)));
        Assert.DoesNotContain(CamJobInfo.RoughEntryField, CamJobInfo.NewOperation(JobOpKind.Finish3D, ContourSide.Outside, -1).MissingFields);

        CamJob job = F1();
        job.Operations.RemoveAll(o => o.Kind != JobOpKind.Rough3D);
        Assert.True(CamJobBuilder.Build(job, null).Ok);
        job.Operations[0] = CamJobInfo.SetMissing(job.Operations[0], CamJobInfo.RoughEntryField, true);
        Assert.False(CamJobBuilder.Build(job, null).Ok);
    }

    [Fact]
    public void Trabalho_salvo_sem_entrada_abre_pedindo_a_escolha()
    {
        CamJob job = F1();
        CamOperationSpec s = job.Operations[Desbaste];
        job.Operations[Desbaste] = s with { Surface3D = s.Surface3D! with { Entry = null } };
        CamJob again = CamJobJson.FromJson(CamJobJson.ToJson(job)).Job!;
        Assert.Equal([CamJobInfo.RoughEntryField], CamJobInfo.MissingFields(again.Operations[Desbaste]));
    }

    [Theory]
    [InlineData(CamDialect.Fanuc, false)]
    [InlineData(CamDialect.Fanuc, true)]
    [InlineData(CamDialect.Siemens, false)]
    [InlineData(CamDialect.Siemens, true)]
    public void Helice_salva_abre_e_gera_o_mesmo_programa(CamDialect dialect, bool loops)
    {
        CamJob job = F1();
        CamOperationSpec s = CamSurface3D.WithEntry(CamSurface3D.WithLoops(job.Operations[Desbaste], loops), RoughEntryKind.Helix);
        s = s with { Surface3D = s.Surface3D! with { HelixDiameter = 7, LoopRampAngle = 2.5 }, MissingFields = [] };
        job.Operations.Clear();
        job.Operations.Add(s);
        job.Dialect = dialect;
        CamJob again = CamJobJson.FromJson(CamJobJson.ToJson(job)).Job!;
        again.PartMesh = F1Part.Mesh;
        Assert.Equal(s.Surface3D, again.Operations[0].Surface3D);
        JobBuild build = CamJobBuilder.Build(job, null);
        Assert.True(build.Ok, string.Join("; ", build.Errors));
        Assert.Equal(build.Program, CamJobBuilder.Build(again, null).Program);
        Assert.Contains("G3 ", build.Program.Replace("G03", "G3", StringComparison.Ordinal), StringComparison.Ordinal);
    }

    private const int Desbaste = 6;

    private static CamJob F1()
    {
        CamJob job = CamJobJson.FromJson(F1Part.Read(F1Part.MainName + ".casillas-job")).Job!;
        job.PartMesh = F1Part.Mesh;
        return job;
    }

    // ---------------------------------------------------------------- alcance e limite de descida a prumo

    private const int Acabamento = 9;

    /// <summary>O que as mensagens da fresa dizem das operações 3D da F1, com a mudança pedida nelas.</summary>
    private static IReadOnlyList<CamWarning> Avisos(Func<int, Surface3DParams, Surface3DParams> change)
    {
        CamJob job = F1();
        foreach (int i in new[] { Desbaste, Acabamento })
        {
            job.Operations[i] = job.Operations[i] with { Surface3D = change(i, job.Operations[i].Surface3D!) };
        }

        ToolBank bank = F1Part.Bank();
        JobBuild build = CamJobBuilder.Build(job, null, bank);
        Assert.True(build.Ok, string.Join("; ", build.Errors));
        CamStockTimeline timeline = CamStockTimeline.Compute(job, null, bank);
        CamLeftover leftover = CamLeftover.Create(timeline, job, CamStockCompare.Create(timeline, job, F1Part.Mesh, out _)!);
        return CamWarnings.List(new CamWarningInput(job, build)
        {
            Bank = bank, States = timeline.States, Leftover = new CamLeftoverCheck(leftover.End()), Path = PathCheck.Run(job, build, null, bank, timeline, F1Part.Mesh),
        });
    }

    private static bool Tem(IReadOnlyList<CamWarning> list, int op, CamWarningLevel level, string start) =>
        list.Any(w => w.Level == level && w.Operations.Contains(op) && w.Text.StartsWith(start, StringComparison.Ordinal));

    [Fact]
    public void F1_avisa_o_que_o_desbaste_nao_alcancou_e_nao_desce_a_prumo()
    {
        IReadOnlyList<CamWarning> list = Avisos((_, p) => p);
        CamWarning reach = Assert.Single(list, w => w.Text.StartsWith("O desbaste não alcançou ", StringComparison.Ordinal));
        Assert.Equal((CamWarningLevel.Check, Desbaste), (reach.Level, reach.Operation));
        // a T2 Ø6 para em Z−5,2 e o fundo do rebaixo é Z−10
        Assert.Contains("até 4,8 mm de altura", reach.Text, StringComparison.Ordinal);
        Assert.DoesNotContain(list, w => w.Level == CamWarningLevel.Grave);
        Assert.DoesNotContain(list, w => w.Text.Contains(PathCheck.PlungeWords, StringComparison.Ordinal) && (w.Operations.Contains(Desbaste) || w.Operations.Contains(Acabamento)));
    }

    [Fact]
    public void Descida_ate_o_limite_sai_do_conferir_e_acima_sugere_outro_desbaste()
    {
        // a prumo de propósito, camadas de 2,4 mm: sem limite avisa; com 3 não; com 1 avisa e diz o que fazer
        IReadOnlyList<CamWarning> At(double limit) => Avisos((i, p) => i == Desbaste ? p with { Entry = RoughEntryKind.Plunge, PlungeLimit = limit } : p);
        IReadOnlyList<CamWarning> none = At(0), within = At(3), over = At(1);
        Assert.True(Tem(none, Desbaste, CamWarningLevel.Check, "Desce 2,4 mm a prumo em material cheio"));
        Assert.True(Tem(none, Desbaste, CamWarningLevel.Check, "Entrada a prumo em "));
        Assert.DoesNotContain(within, w => w.Operations.Contains(Desbaste) && w.Text.StartsWith("Desce ", StringComparison.Ordinal));
        Assert.True(Tem(within, Desbaste, CamWarningLevel.Reminder, "Entrada a prumo em "));
        Assert.True(Tem(over, Desbaste, CamWarningLevel.Check, "Entrada a prumo em "));
        Assert.Equal("passa do limite de 1 mm da operação: faça outro desbaste antes", over.Single(w => w.Operations.Contains(Desbaste) && w.Text.StartsWith("Desce ", StringComparison.Ordinal)).Detail);
    }

    [Fact]
    public void Limite_de_descida_vai_no_arquivo_e_nao_muda_o_percurso()
    {
        CamJob job = F1();
        CamOperationSpec s = job.Operations[Acabamento];
        CamOperation before = CamSurface3D.Build(job, s).Operation!;
        job.Operations[Acabamento] = s with { Surface3D = s.Surface3D! with { PlungeLimit = 1.5 } };
        Assert.Equal(before.Moves, CamSurface3D.Build(job, job.Operations[Acabamento]).Operation!.Moves);
        Assert.DoesNotContain("limitePrumo", F1Part.Read(F1Part.MainName + ".casillas-job"), StringComparison.Ordinal);
        Assert.Equal(1.5, CamJobJson.FromJson(CamJobJson.ToJson(job)).Job!.Operations[Acabamento].Surface3D!.PlungeLimit);
    }
}
