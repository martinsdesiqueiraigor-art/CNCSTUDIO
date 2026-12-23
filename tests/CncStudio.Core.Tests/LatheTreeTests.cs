using CncStudio.Core.Cam;
using CncStudio.Core.Geometry;
using CncStudio.Core.Scene;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>CAM-TORNO-PADRAO-01: árvore do torno (grupos, cor, mover com sangramento) e a peça e a trajetória separadas por operação.</summary>
public class LatheTreeTests
{
    private const int Bore = 7, Parting = 9; // na T1: desbaste interno e sangramento

    private static readonly Lazy<(LatheJob Job, LatheStockTimeline Timeline)> T1 = new(() =>
    {
        LatheJob job = Load();
        return (job, LatheStockTimeline.Compute(job, LatheJobBuilder.Build(job))!);
    });

    private static LatheJob Load() => LatheJobJson.FromJson(T1Part.Read("T1.casillas-job")).Job!;

    private static string[] Names(LatheJob job) => [.. job.Operations.Select((o, i) => LatheJobInfo.OpTitle(0, o))];

    [Fact]
    public void T1_em_grupos_salva_abre_igual_e_gera_o_mesmo_programa()
    {
        LatheJob job = Load();
        Assert.DoesNotContain("grupos", LatheJobJson.ToJson(job), StringComparison.Ordinal);
        int a = CamOperationGroups.Add(job), b = CamOperationGroups.Add(job);
        CamOperationGroups.Rename(job, a, "Externo");
        for (int i = 0; i < 5; i++)
        {
            job.Operations[i] = job.Operations[i] with { Group = a };
        }

        job.Operations[Parting] = job.Operations[Parting] with { Group = b };
        CamOperationGroups.AssignColors(job);
        LatheJob read = LatheJobJson.FromJson(LatheJobJson.ToJson(job)).Job!;
        Assert.Equal(job.Operations.Select(o => (o.Group, o.Color)), read.Operations.Select(o => (o.Group, o.Color)));
        Assert.Equal(["Externo", "Grupo Personalizado 2"], read.Groups.Select(g => g.Name).Order());
        Assert.Equal(LatheOpKind.Parting, read.Operations[^1].Kind);
        Assert.Equal(LatheJobJson.ToJson(job), LatheJobJson.ToJson(read));
        Assert.Equal(T1Part.Read("T1.nc").TrimEnd(), LatheJobBuilder.Build(read).Program.Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd());
    }

    [Fact]
    public void Grupo_invalido_no_arquivo_solta_as_operacoes_e_avisa()
    {
        LatheJob job = Load();
        job.Operations[2] = job.Operations[2] with { Group = 5 };
        var read = LatheJobJson.FromJson(LatheJobJson.ToJson(job));
        Assert.Null(read.Job!.Operations[2].Group);
        Assert.Contains(read.Warnings, w => w.Contains("Grupos do arquivo", StringComparison.Ordinal));
    }

    [Fact]
    public void Nada_passa_para_depois_do_sangramento()
    {
        LatheJob job = Load();
        string[] before = Names(job);
        int g = CamOperationGroups.Add(job); // grupo vazio no fim
        Assert.Null(job.Reorder(j => CamOperationGroups.Step(j, Parting, -1), out string? error));
        Assert.Equal(LatheParting.LastOperation, error);
        Assert.Null(job.Reorder(j => CamOperationGroups.MoveToGroup(j, 0, g), out error));
        Assert.Equal(LatheParting.LastOperation, error);
        Assert.Null(job.Reorder(j => CamOperationGroups.MoveNextTo(j, 3, Parting, after: true), out error));
        Assert.Equal(LatheParting.LastOperation, error);
        Assert.Null(job.StepInOrder(Parting - 1, 1, out error));
        Assert.Equal(LatheParting.LastOperation, error);
        Assert.Equal(before, Names(job));
        Assert.All(job.Operations, o => Assert.Null(o.Group));
        Assert.Single(job.Groups);

        // o próprio sangramento pode entrar no grupo do fim, e as outras podem trocar entre si
        Assert.NotNull(job.Reorder(j => CamOperationGroups.MoveToGroup(j, Parting, g), out error));
        Assert.Null(error);
        Assert.NotNull(job.Reorder(j => CamOperationGroups.Step(j, 4, 1), out error));
        Assert.Null(error);
        Assert.Equal(LatheOpKind.Parting, job.Operations[^1].Kind);
    }

    [Fact]
    public void Grupo_novo_fica_antes_do_sangramento_e_recebe_operacoes()
    {
        LatheJob job = Load();
        int g = job.AddGroup();
        Assert.NotNull(job.Reorder(j => CamOperationGroups.MoveToGroup(j, 0, g), out string? error));
        Assert.Null(error);
        Assert.Equal(g, job.Operations[Parting - 1].Group);
        Assert.Equal(LatheOpKind.Parting, job.Operations[^1].Kind);
        Assert.Null(job.Operations[^1].Group);
    }

    [Fact]
    public void Seta_da_Sequencia_troca_a_ordem_mesmo_no_limite_do_grupo()
    {
        LatheJob job = Load();
        int g = CamOperationGroups.Add(job);
        job.Operations[0] = job.Operations[0] with { Group = g };
        job.Operations[1] = job.Operations[1] with { Group = g };
        string second = Names(job)[1], third = Names(job)[2];
        Assert.NotNull(job.StepInOrder(1, 1, out string? error));
        Assert.Null(error);
        Assert.Equal((third, second), (Names(job)[1], Names(job)[2]));
        Assert.Null(job.StepInOrder(0, -1, out error));
        Assert.Null(error);
    }

    [Fact]
    public void Cor_do_tipo_na_primeira_e_a_copia_ganha_outra()
    {
        LatheJob job = Load();
        CamOperationGroups.AssignColors(job);
        Assert.Equal(job.Operations.Count, job.Operations.Select(o => o.Color).Distinct().Count());
        Assert.Equal((0, 2, 8, 9), (job.Operations[0].Color, job.Operations[1].Color, job.Operations[Bore].Color, job.Operations[Parting].Color));
        int copy = job.DuplicateOperation(1);
        Assert.Null(job.Operations[copy].Color);
        Assert.Equal(job.Operations[1].Group, job.Operations[copy].Group);
    }

    [Fact]
    public void Cada_operacao_ligada_tem_a_sua_trajetoria()
    {
        (LatheJob job, LatheStockTimeline t) = T1.Value;
        Assert.Equal(Enumerable.Range(0, job.Operations.Count), t.Paths.Select(p => p.Operation));
        Assert.All(t.Paths, p => Assert.True(p.Rapid.Length > 0, $"operação {p.Operation + 1} sem rápido"));

        // furação: a descida inteira é entrada, como na fresa
        foreach (CamOperationPath p in t.Paths.Where(p => job.Operations[p.Operation].Kind == LatheOpKind.Drilling))
        {
            Assert.Empty(p.Cut);
            Assert.NotEmpty(p.Entry);
        }

        // canal e sangramento: o mergulho é o corte; a entrada é só a chegada até o material
        CamOperationPath cutOff = t.Paths[Parting];
        Assert.True(Length(cutOff.Cut) > 5, $"corte {Length(cutOff.Cut)}");
        Assert.True(Length(cutOff.Entry) < 3, $"entrada {Length(cutOff.Entry)}");
        double bar = job.Operations.Count == 0 ? 0 : t.Surfaces(null).Max(s => Math.Max(s.A.Y, s.B.Y));
        for (int i = 0; i < cutOff.Cut.Length; i += 3)
        {
            Assert.True(cutOff.Cut[i] <= bar + 0.2, $"corte no ar em X{cutOff.Cut[i]}");
        }
    }

    [Fact]
    public void Desbaste_interno_pinta_so_o_furo()
    {
        (_, LatheStockTimeline t) = T1.Value;
        IReadOnlyList<LathePaintedSegment> lines = t.Surfaces(Bore);
        Assert.NotEmpty(lines);
        Assert.All(lines, s => Assert.Equal(Bore, s.Operation));
        double outer = t.Surfaces(1).Max(s => s.A.Y);
        Assert.All(lines, s => Assert.True(Math.Max(s.A.Y, s.B.Y) < outer, "pintou por fora"));
        Assert.All(lines, s => Assert.True(Math.Min(s.A.Y, s.B.Y) > 5, "tampou a boca do furo")); // furo Ø12 antes dela
        Assert.NotEmpty(t.Areas(Bore));
        Assert.True(t.Surfaces(null).Select(s => s.Operation).Distinct().Count() > 5);
        Assert.Empty(t.Surfaces(99));
    }

    [Fact]
    public void Cena_3D_pinta_a_escolhida_e_mostra_so_a_trajetoria_pedida()
    {
        (LatheJob job, LatheStockTimeline t) = T1.Value;
        uint[] colors = [.. job.Operations.Select((_, i) => 0xFF000000u + (uint)i + 1)];
        SceneSnapshot Scene(int? op, LatheViewOptions o, params int[] shown) => t.Scene(op, shown.ToHashSet(), o, colors, 0xFF808080, 0xFF404040);
        LatheViewOptions d = LatheViewOptions.Default;

        SceneSnapshot one = Scene(Bore, d, Bore);
        Assert.Single(one.Objects, x => x.Role == SceneRole.PaintedFace);
        Assert.Contains(one.Objects, x => x.Role == SceneRole.Section);
        Assert.Equal(Length(t.Paths[Bore].Cut), Length(one.Lines.Single(l => l.Role == SceneRole.FeedPath).Positions), 2);
        Assert.Contains(one.Lines, l => l.Role == SceneRole.RapidPath);

        Assert.DoesNotContain(Scene(Bore, d with { Rapids = false }, Bore).Lines, l => l.Role == SceneRole.RapidPath);
        Assert.Empty(Scene(Bore, d with { Path = false }, Bore).Lines);
        Assert.DoesNotContain(Scene(Bore, d with { Part = LathePartDisplay.Whole }).Objects, x => x.Role == SceneRole.Section);
        Assert.DoesNotContain(Scene(null, d).Objects, x => x.Role is SceneRole.PaintedFace or SceneRole.RemovedVolume);
        Assert.Contains(Scene(null, d with { PaintAll = true }).Objects, x => x.Role == SceneRole.PaintedFace);

        SceneSnapshot volume = Scene(Bore, d with { RemovedVolume = true }, Bore);
        Assert.Contains(volume.Objects, x => x.Role == SceneRole.RemovedVolume);
        Assert.DoesNotContain(volume.Objects, x => x.Role == SceneRole.PaintedFace);
    }

    [Fact]
    public void Preferencias_da_vista_vao_e_voltam()
    {
        var o = new LatheViewOptions { Part = LathePartDisplay.Transparent, RemovedVolume = true, PaintAll = true, Path = false, Rapids = false };
        Assert.Equal(o, LatheViewOptions.Parse(o.ToText()));
        Assert.Equal(LatheViewOptions.Default, LatheViewOptions.Parse("peca=outra;x"));
        Assert.Equal(LatheViewOptions.Default, LatheViewOptions.Parse(null));
    }

    private static double Length(float[] p)
    {
        double sum = 0;
        for (int i = 0; i + 5 < p.Length; i += 6)
        {
            sum += new Point3(p[i], p[i + 1], p[i + 2]).DistanceTo(new Point3(p[i + 3], p[i + 4], p[i + 5]));
        }

        return sum;
    }
}
