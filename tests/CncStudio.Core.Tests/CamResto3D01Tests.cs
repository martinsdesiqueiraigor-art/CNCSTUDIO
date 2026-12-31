using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>CAM-RESTO3D-01: a F1 e a F2 para os testes do resto 3D.</summary>
internal static class Resto3D
{
    public static string F2Path(string file) => Path.Combine(Path.GetDirectoryName(F1Part.Folder)!, "F2", file);

    public static TriangleMesh F2Mesh() => StlReader.Read(File.ReadAllBytes(F2Path("F2.stl"))).Mesh!;

    /// <summary>O armário da F1 mais topos e esféricas menores, só para medir.</summary>
    public static ToolBank Bank()
    {
        ToolBank f1 = F1Part.Bank();
        BankTool Mill(int f, BankToolType type, double d) => new(f) { Name = $"{type} D{d}", Type = type, Diameter = d, Flutes = 2, CuttingLength = 12, OverallLength = 50, Rpm = 12000, FeedXY = 600, FeedZ = 150 };
        return f1 with
        {
            Tools = [.. f1.Tools, Mill(8, BankToolType.EndMill, 3), Mill(9, BankToolType.EndMill, 4), Mill(10, BankToolType.EndMill, 5),
                Mill(11, BankToolType.BallEndMill, 4), Mill(12, BankToolType.BallEndMill, 3), Mill(13, BankToolType.BallEndMill, 2)],
        };
    }

    public static CamJob Load(string path, TriangleMesh mesh)
    {
        JobLoadResult read = CamJobJson.FromJson(File.ReadAllText(path));
        Assert.True(read.Ok, read.Error);
        read.Job!.PartMesh = mesh;
        return read.Job!;
    }

    public static (CamStockTimeline Timeline, CamLeftover Leftover) Simulate(CamJob job, CamStockTimeline? previous = null)
    {
        CamStockTimeline timeline = CamStockTimeline.Compute(job, null, Bank(), previous: previous);
        CamStockCompare? compare = CamStockCompare.Create(timeline, job, job.PartMesh!, out string? problem);
        Assert.True(compare is not null, problem);
        return (timeline, CamLeftover.Create(timeline, job, compare!));
    }

    public static CamRest3D Open(CamJob job, int source)
    {
        (CamStockTimeline timeline, CamLeftover leftover) = Simulate(job);
        CamRest3D? rest = CamRest3D.Open(job, timeline, leftover, source, Bank(), out string? problem);
        Assert.True(rest is not null, problem);
        return rest!;
    }

    public static BankTool T(int f) => Bank().Tools.Single(t => t.Number == f);

    public static void Fill(CamJob job, int i, double stepOver, double stepDown) => job.Operations[i] = job.Operations[i] with
    {
        Surface3D = job.Operations[i].Surface3D! with { StepOver = stepOver },
        Levels = job.Operations[i].Levels with { StepDown = stepDown },
        MissingFields = [],
    };

    public static CamJob F2() => Load(F2Path("F2.casillas-job"), F2Mesh());

    /// <summary>O trabalho com o resto já criado e preenchido (passo 1).</summary>
    public static (CamJob Job, IReadOnlyList<int> Made) With(CamJob job, int source, double stepDown, params int[] mills)
    {
        IReadOnlyList<int> made = CamRest3D.Add(job, source, Open(job, source).Last, mills.Select(T), 0.05);
        foreach (int i in made)
        {
            Fill(job, i, 1, stepDown);
        }

        return (job, made);
    }

    /// <summary>A ponta nunca abaixo da altura de contato com a peça, também entre os pontos; avanço de descida até o de Z.</summary>
    public static void NeverCutsPart(CamJob job, CamOperation op)
    {
        ITipCutter cutter = SurfaceCutters.Create(job.PartMesh!, CutterShape.Flat, op.Tool.Radius);
        for (int k = 1; k < op.Moves.Count; k++)
        {
            ToolMove a = op.Moves[k - 1], b = op.Moves[k];
            double dx = b.X - a.X, dy = b.Y - a.Y, dz = b.Z - a.Z, length = Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
            int n = Math.Max(1, (int)Math.Ceiling(length / 0.2));
            for (int i = 1; i <= n; i++)
            {
                double t = (double)i / n, z = a.Z + (dz * t);
                if (cutter.TipHeight(a.X + (dx * t), a.Y + (dy * t)) is { } contact)
                {
                    Assert.True(z >= contact - 0.02, $"X{a.X + (dx * t):0.###} Y{a.Y + (dy * t):0.###}: ponta em {z:0.###}, peça em {contact:0.###}");
                }
            }

            if (b.Kind == MoveKind.Feed && dz < 0)
            {
                Assert.True(b.Feed * -dz / length <= op.Tool.FeedZ + 1e-6);
            }
        }
    }
}

/// <summary>CAM-RESTO3D-01: previsão, percurso e operação do resto 3D na F2.</summary>
public class CamResto3D01Tests
{
    private const int Dome = 2; // acabamento 3D da calota

    [Fact]
    public void Previsao_por_fresa_bate_com_as_medidas_da_ficha()
    {
        CamRest3D rest = Resto3D.Open(Resto3D.F2(), Dome);
        Assert.InRange(rest.Now.Volume, 167, 169);
        Assert.Equal(3, rest.Now.Height, 1);
        Assert.Equal(3, rest.Last); // o contorno da parede também corta na área
        Assert.Equal([1, 2, 6, 10, 9, 11, 8, 12, 13], CamRest3D.Tools(Resto3D.Bank()).Select(t => t.Number));
        double Left(int f) => rest.Predict(Resto3D.T(f)).Volume;
        Assert.Equal(rest.Now.Volume, Left(1), 1); // Ø16 não entra
        Assert.InRange(Left(2), 160, 168);
        Assert.InRange(Left(10), 108, 122);
        Assert.InRange(Left(9), 24, 32);
        Assert.InRange(Left(8), 0, 1);
        Assert.InRange(Left(6), 122, 142);
        Assert.InRange(Left(13), 3, 9);

        Assert.True(rest.Clears(rest.Predict(Resto3D.T(8))));
        Assert.False(rest.Clears(rest.Predict(Resto3D.T(9))));
        Assert.Equal(3, rest.LargestFlat());
        Assert.InRange(rest.Together([rest.Predict(Resto3D.T(9)), rest.Predict(Resto3D.T(8))]).Volume, 0, 1);
    }

    [Theory]
    [InlineData(CamDialect.Fanuc)]
    [InlineData(CamDialect.Siemens)]
    public void Topo_3_limpa_o_pe_da_calota_e_sai_no_programa(CamDialect dialect)
    {
        CamJob job = Resto3D.F2();
        job.Dialect = dialect;
        (_, IReadOnlyList<int> made) = Resto3D.With(job, Dome, 1, 8);
        int i = Assert.Single(made);
        (CamStockTimeline timeline, CamLeftover leftover) = Resto3D.Simulate(job);
        Assert.True(timeline.Items[i].Ok, timeline.Items[i].Error);
        CamOperation op = timeline.Items[i].Result!.Operation!;
        (RestForecast before, RestForecast after) = CamRest3D.Result(job, timeline, i)!.Value;
        Assert.InRange(before.Volume, 167, 169);
        Assert.InRange(after.Volume, 0, 2);
        CamLeftoverResult end = leftover.End()!;
        Assert.DoesNotContain(end.Operations, o => o.Operation == Dome);
        Assert.Equal(0, end.GougeVolume);
        Assert.Equal(0, timeline.States[i].RapidHits);
        Resto3D.NeverCutsPart(job, op);
        Assert.Contains(op.Warnings, w => w.StartsWith("Entrada em rampa de ", StringComparison.Ordinal));

        JobBuild build = CamJobBuilder.BuildFrom(job, null, timeline, Resto3D.Bank());
        Assert.True(build.Ok, string.Join("; ", build.Errors));
        Assert.Contains(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"T{job.Operations[i].Tool.Number}"), build.Program);
        ToolMove deepest = op.Moves.MinBy(m => m.Z)!;
        Assert.Contains("Z" + deepest.Z.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture), build.Program);
        // sem material por operação não gera, e diz por quê
        JobOpResult alone = CamJobBuilder.BuildOperations(job, null)[i];
        Assert.False(alone.Ok);
        Assert.True(CamJobBuilder.WaitsRest(alone));
    }

    [Fact]
    public void Nasce_com_os_campos_vazios_no_grupo_depois_da_ultima_que_corta_na_area()
    {
        CamJob job = Resto3D.F2();
        IReadOnlyList<int> made = CamRest3D.Add(job, Dome, 3, [Resto3D.T(8), Resto3D.T(9)], 0.05);
        Assert.Equal([4, 5], made);
        CamOperationSpec first = job.Operations[4], second = job.Operations[5];
        Assert.Equal((4.0, 3.0), (first.Tool.Diameter, second.Tool.Diameter)); // da maior para a menor
        Assert.Equal((9, 8), (first.Tool.F, second.Tool.F));
        Assert.NotEqual(first.Tool.Number, second.Tool.Number);
        Assert.DoesNotContain(first.Tool.Number, job.Operations.Take(4).Select(o => o.Tool.Number));
        Assert.Equal([CamNewOpValues.StepField, CamJobInfo.Surface3DStepOverField], CamJobInfo.MissingFields(first).Order());
        Assert.Equal("Resto da op. 3", job.Groups.Single(g => g.Id == first.Group).Name);
        Assert.Equal(first.Group, second.Group);
        Assert.Equal(job.Operations[Dome].Levels.BottomZ, first.Levels.BottomZ);
        Assert.Equal(Dome, CamRest3D.SourceOf(job, 5));
        Assert.False(CamRest3D.Applies(first));

        // valor inicial digitado pelo usuário entra; sem o mínimo, o campo fica pendente
        CamJob other = Resto3D.F2();
        other.NewOpValues = other.NewOpValues with { StepDown = 0.8 };
        int i = Assert.Single(CamRest3D.Add(other, Dome, 3, [Resto3D.T(8)], 0));
        Assert.Equal(0.8, other.Operations[i].Levels.StepDown);
        Assert.Equal([CamJobInfo.Surface3DStepOverField, CamJobInfo.RestThinField], CamJobInfo.MissingFields(other.Operations[i]).OrderByDescending(f => f == CamJobInfo.Surface3DStepOverField));
    }

    [Fact]
    public void Segunda_fresa_corta_so_o_que_a_primeira_deixou_e_a_origem_recalcula()
    {
        (CamJob job, IReadOnlyList<int> made) = Resto3D.With(Resto3D.F2(), Dome, 1, 9, 8);
        (CamStockTimeline timeline, _) = Resto3D.Simulate(job);
        (RestForecast now, RestForecast middle) = CamRest3D.Result(job, timeline, made[0])!.Value;
        (RestForecast same, RestForecast end) = CamRest3D.Result(job, timeline, made[1])!.Value;
        Assert.InRange(now.Volume, 167, 169);
        Assert.InRange(middle.Volume, 25, 40);
        Assert.Equal(middle.Volume, same.Volume, 1);
        Assert.InRange(end.Volume, 0, 2);
        IReadOnlyList<ToolMove> Moves(CamStockTimeline t, int i) => t.Items[i].Result!.Operation!.Moves;
        (CamJob alone, IReadOnlyList<int> one) = Resto3D.With(Resto3D.F2(), Dome, 1, 8);
        Assert.True(Moves(timeline, made[1]).Count < Moves(Resto3D.Simulate(alone).Timeline, one[0]).Count / 2);

        // acabamento da calota com passo maior: a sobra e o resto mudam sozinhos
        CamOperationSpec dome = job.Operations[Dome];
        job.Operations[Dome] = dome with { Surface3D = dome.Surface3D! with { StepOver = 3 } };
        (CamStockTimeline changed, _) = Resto3D.Simulate(job, timeline);
        Assert.True(changed.Items[made[0]].Ok, changed.Items[made[0]].Error);
        Assert.NotEqual(Moves(timeline, made[0]), Moves(changed, made[0]));

        // origem desligada, apagada ou depois do resto: não gera e diz o motivo
        job.Operations[Dome] = dome with { Enabled = false };
        Assert.Contains("está desligada", Resto3D.Simulate(job).Timeline.Items[made[0]].Error);
        job.Operations[Dome] = dome;
        CamOperationSpec rest = job.Operations[made[0]];
        job.Operations.RemoveAt(made[0]);
        job.Operations.Insert(Dome, rest);
        Assert.Contains("depois da operação de origem (op. 4)", Resto3D.Simulate(job).Timeline.Items[Dome].Error);
        job.Operations.RemoveAt(Dome + 1);
        Assert.Contains("não existe mais", CamStockTimeline.Compute(job, null, Resto3D.Bank()).Items[Dome].Error);
    }

    [Fact]
    public void Salvar_e_abrir_gera_o_mesmo_programa()
    {
        (CamJob job, IReadOnlyList<int> made) = Resto3D.With(Resto3D.F2(), Dome, 1, 8);
        JobLoadResult read = CamJobJson.FromJson(CamJobJson.ToJson(job));
        Assert.True(read.Ok, read.Error);
        read.Job!.PartMesh = job.PartMesh;
        Assert.Equal(job.Operations[made[0]].Surface3D, read.Job.Operations[made[0]].Surface3D);
        Assert.Equal(CamJobBuilder.Build(job, null, Resto3D.Bank()).Program, CamJobBuilder.Build(read.Job, null, Resto3D.Bank()).Program);
        Assert.DoesNotContain("resto", CamJobJson.ToJson(Resto3D.F2()), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Sem_forma_da_ferramenta_nao_abre_e_nao_gera()
    {
        (CamJob job, IReadOnlyList<int> made) = Resto3D.With(Resto3D.F2(), Dome, 1, 8);
        ToolBank bank = Resto3D.Bank();
        bank = bank with { Tools = [.. bank.Tools.Where(t => t.Number != 6)] };
        CamStockTimeline timeline = CamStockTimeline.Compute(job, null, bank);
        Assert.Contains("é desconhecida", timeline.Items[made[0]].Error);
        CamLeftover leftover = CamLeftover.Create(timeline, job, CamStockCompare.Create(timeline, job, job.PartMesh!, out _)!);
        Assert.Null(CamRest3D.Open(job, timeline, leftover, Dome, bank, out string? problem));
        Assert.Contains("é desconhecida", problem);
        Assert.Null(CamRest3D.Open(job, timeline, leftover, 0, bank, out _)); // bolsão 2D não tem o botão
    }

    /// <summary>Armário de teste da F2: o da F1 e a Topo Ø3 "a conferir".</summary>
    [Fact]
    public void Armario_da_F2_tem_a_topo_3_a_conferir()
    {
        ToolBank bank = F1Part.Bank();
        bank = bank with
        {
            Id = "f2-banco", Name = "F2 aluminio",
            Tools = [.. bank.Tools, new BankTool(8) { Name = "Topo D3", Type = BankToolType.EndMill, Diameter = 3, Flutes = 2, CuttingLength = 12, OverallLength = 50, Rpm = 12000, FeedXY = 600, FeedZ = 150, ToCheck = true }],
        };
        string path = Resto3D.F2Path("F2.casillas-ferramentas");
        if (F1Part.Rewrite)
        {
            File.WriteAllText(path, ToolBankJson.ToJson(bank));
        }

        ToolBank read = ToolBankJson.Parse(File.ReadAllText(path)).Bank!;
        Assert.Equal(ToolBankJson.ToJson(bank), ToolBankJson.ToJson(read));
        Assert.True(read.Tools.Single(t => t.Number == 8).ToCheck);
    }
}

/// <summary>CAM-RESTO3D-01: a F1 inteira (classe à parte para rodar junto com a F2).</summary>
public class CamResto3D01F1Tests
{
    [Fact]
    public void Topo_3_limpa_o_pe_da_calota_da_F1()
    {
        CamJob job = Resto3D.Load(F1Part.PathOf("F1.casillas-job"), F1Part.Mesh);
        const int dome = 9;
        CamRest3D rest = Resto3D.Open(job, dome);
        Assert.InRange(rest.Now.Volume, 150, 165); // CAM-DESBASTE-ENTRADAS-01: com a varredura de antes sobravam 552
        Assert.InRange(rest.Predict(Resto3D.T(8)).Volume, 0, 5);
        int i = Assert.Single(CamRest3D.Add(job, dome, rest.Last, [Resto3D.T(8)], 0.05));
        Resto3D.Fill(job, i, 1, 1.5);
        (CamStockTimeline timeline, CamLeftover leftover) = Resto3D.Simulate(job);
        Assert.InRange(CamRest3D.Result(job, timeline, i)!.Value.After.Volume, 0, 10); // o rascunho deixava 39
        Assert.Equal(0, timeline.States[i].RapidHits);
        Assert.Equal(0, leftover.End()!.GougeVolume);
        Resto3D.NeverCutsPart(job, timeline.Items[i].Result!.Operation!);
    }

    /// <summary>O resto do desbaste vem depois do acabamento que corta na mesma área, e a fresa em V do chanfro não o impede.</summary>
    [Fact]
    public void Resto_do_desbaste_da_F1_vem_depois_do_acabamento()
    {
        CamJob job = Resto3D.Load(F1Part.PathOf("F1.casillas-job"), F1Part.Mesh);
        // CAM-DESBASTE-ENTRADAS-01: na F1 de hoje o desbaste só vale na calota e o acabamento fica dono de tudo; aqui, na peça inteira
        job.Operations[6] = job.Operations[6] with { ContourIndex = -1 };
        CamRest3D rest = Resto3D.Open(job, 6);
        Assert.InRange(rest.Last, 9, 12);
        int i = Assert.Single(CamRest3D.Add(job, 6, rest.Last, [Resto3D.T(8)], 0.05));
        Resto3D.Fill(job, i, 1, 1.5);
        (CamStockTimeline timeline, CamLeftover leftover) = Resto3D.Simulate(job);
        Assert.True(timeline.Items[i].Ok, timeline.Items[i].Error);
        (RestForecast before, RestForecast after) = CamRest3D.Result(job, timeline, i)!.Value;
        Assert.InRange(before.Volume, 0, 40); // só o que o acabamento não alcançou
        Assert.True(after.Volume < before.Volume);
        Assert.Equal(0, timeline.States[i].RapidHits);
        Assert.Equal(0, leftover.End()!.GougeVolume);
    }
}
