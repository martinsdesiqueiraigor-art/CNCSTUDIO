using CncStudio.Core.Cam;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>CAM-ARVORE-01: grupos da árvore, mudança de lugar, cor da operação, Desfazer e arquivo.</summary>
public class CamOperationGroupsTests
{
    private static CamOperationSpec Op(string name, int? group = null) =>
        new(JobOpKind.Facing, new CamTool(1, 50, 2000, 500, 200, "F"), new CamLevels(20, 2, 0, -1, 1)) { ContourIndex = 0, Label = name, Group = group };

    /// <summary>Monta "a b [1: c d] [2: e] f": letra solta ou grupo com as operações dele (grupo vazio = "[3:]").</summary>
    private static CamJob Job(string text)
    {
        var job = new CamJob { Zero = JobZero.Legacy };
        job.Contours.Add(Contour.Rectangle(0, 0, 40, 40));
        int? group = null;
        foreach (string raw in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            string t = raw;
            if (t.StartsWith('['))
            {
                group = int.Parse(t[1..].TrimEnd(']', ':'), System.Globalization.CultureInfo.InvariantCulture);
                job.Groups.Add(new CamOperationGroup(group.Value, "G" + group, job.Operations.Count));
                if (t.EndsWith(']'))
                {
                    group = null;
                }

                continue;
            }

            job.Operations.Add(Op(t.TrimEnd(']'), group));
            if (t.EndsWith(']'))
            {
                group = null;
            }
        }

        return job;
    }

    private static string Text(CamJob job) => string.Join(' ', CamOperationGroups.Blocks(job).Select(b =>
    {
        string ops = string.Join(' ', b.Operations.Select(i => job.Operations[i].Label));
        return b.Group is null ? ops : b.Operations.Count == 0 ? $"[{b.Group.Id}:]" : $"[{b.Group.Id}: {ops}]";
    }));

    [Theory]
    [InlineData("a b c")]
    [InlineData("a [1: b c] d [2: e]")]
    [InlineData("[1:] a [2: b] [3:] c [4:]")]
    public void ArvoreMostraGruposESoltasNaOrdemDaLista(string text) => Assert.Equal(text, Text(Job(text)));

    [Theory]
    // dentro do grupo e soltas: troca com a vizinha
    [InlineData("a b c", 1, -1, "b a c")]
    [InlineData("[1: a b] c", 0, 1, "[1: b a] c")]
    // no limite: fim do grupo de cima, começo do grupo de baixo
    [InlineData("[1: a b] [2: c d]", 2, -1, "[1: a b c] [2: d]")]
    [InlineData("[1: a b] [2: c d]", 1, 1, "[1: a] [2: b c d]")]
    // sem grupo ao lado: sai do grupo, sem trocar a ordem; solta ao lado de grupo entra nele
    [InlineData("[1: a b]", 0, -1, "a [1: b]")]
    [InlineData("[1: a b] c", 1, 1, "[1: a] b c")]
    [InlineData("a [1: b]", 0, 1, "[1: a b]")]
    // o grupo que esvazia fica no lugar, e grupo vazio recebe
    [InlineData("[1: a] [2: b] c", 1, -1, "[1: a b] [2:] c")]
    [InlineData("a [1:]", 0, 1, "[1: a]")]
    public void SetasPassamDeGrupo(string from, int index, int delta, string to)
    {
        CamJob job = Job(from);
        string[] names = [.. job.Operations.Select(o => o.Label)];
        IReadOnlyList<int>? order = CamOperationGroups.Step(job, index, delta);
        Assert.Equal(to, Text(job));
        Assert.Equal(job.Operations.Select(o => o.Label), order!.Select(i => names[i]));
    }

    [Theory]
    [InlineData("a b", 0, -1)]
    [InlineData("[1:] a b", 2, 1)]
    [InlineData("a b", 1, 1)]
    public void SetaSemParaOndeIrNaoMuda(string text, int index, int delta)
    {
        CamJob job = Job(text);
        Assert.Null(CamOperationGroups.Step(job, index, delta));
        Assert.Equal(text, Text(job));
    }

    [Fact]
    public void ArrastarEntraAntesDaLinhaOuNoComecoDoGrupo()
    {
        CamJob job = Job("[1: a b] [2: c d] e");
        Assert.Equal([1, 2, 0, 3, 4], CamOperationGroups.MoveNextTo(job, 0, 3, after: false)!);
        Assert.Equal("[1: b] [2: c a d] e", Text(job));
        CamOperationGroups.MoveToGroup(job, 4, 1);
        Assert.Equal("[1: e b] [2: c a d]", Text(job));
        CamOperationGroups.MoveToEnd(job, 0);
        Assert.Equal("[1: b] [2: c a d] e", Text(job));
        CamOperationGroups.MoveNextTo(job, 0, 4, after: false);
        Assert.Equal("[1:] [2: c a d] b e", Text(job));
        CamOperationGroups.MoveNextTo(job, 3, 2, after: true);
        Assert.Equal("[1:] [2: c a d b] e", Text(job)); // depois da última do grupo: fica no grupo
        CamOperationGroups.MoveNextTo(job, 0, 4, after: true);
        Assert.Equal("[1:] [2: a d b] e c", Text(job));
        Assert.Null(CamOperationGroups.MoveNextTo(job, 2, 2, after: false));
        Assert.Null(CamOperationGroups.MoveToGroup(job, 0, 9));
    }

    [Fact]
    public void GrupoInteiroSobeEDesce()
    {
        CamJob job = Job("a [1: b c] [2: d]");
        Assert.Equal([0, 3, 1, 2], CamOperationGroups.StepGroup(job, 1, 1)!);
        Assert.Equal("a [2: d] [1: b c]", Text(job));
        Assert.Null(CamOperationGroups.StepGroup(job, 1, 1));
        CamOperationGroups.StepGroup(job, 2, -1);
        Assert.Equal("[2: d] a [1: b c]", Text(job));
    }

    [Fact]
    public void CriaRenomeiaEDesfazGrupo()
    {
        CamJob job = Job("a b");
        int id = CamOperationGroups.Add(job);
        Assert.Equal("a b [1:]", Text(job));
        Assert.Equal("Grupo Personalizado 1", job.Groups[0].Name);
        CamOperationGroups.Add(job);
        Assert.Equal("Grupo Personalizado 2", job.Groups[1].Name);
        Assert.True(CamOperationGroups.Rename(job, id, " Desbaste "));
        Assert.Equal("Desbaste", job.Groups[0].Name);
        Assert.False(CamOperationGroups.Rename(job, id, "  "));
        CamOperationGroups.Step(job, 1, 1);
        Assert.Equal("a [1: b] [2:]", Text(job));
        Assert.True(CamOperationGroups.Ungroup(job, id));
        Assert.Equal("a b [2:]", Text(job));
    }

    [Fact]
    public void RemoverEDuplicarMantemOsGruposNoLugar()
    {
        CamJob job = Job("[1: a] [2:] b [3:] c");
        Assert.Equal(1, job.DuplicateOperation(0));
        Assert.Equal("[1: a a] [2:] b [3:] c", Text(job));
        CamOperationGroups.RemoveOperation(job, 0);
        CamOperationGroups.RemoveOperation(job, 0);
        Assert.Equal("[1:] [2:] b [3:] c", Text(job));
        job.Operations.Add(Op("d"));
        Assert.Equal("[1:] [2:] b [3:] c d", Text(job));
    }

    [Fact]
    public void CaixaDoGrupoTemTresEstados()
    {
        CamJob job = Job("a [1: b c] [2:]");
        Assert.True(CamOperationGroups.EnabledState(job, 1));
        Assert.False(CamOperationGroups.EnabledState(job, 2));
        job.Operations[1] = job.Operations[1] with { Enabled = false };
        Assert.Null(CamOperationGroups.EnabledState(job, 1));
        CamOperationGroups.SetEnabled(job, 1, false);
        Assert.False(CamOperationGroups.EnabledState(job, 1));
        Assert.True(job.Operations[0].Enabled);
    }

    [Fact]
    public void CorFicaNaOperacaoQuandoElaTrocaDeLugar()
    {
        CamJob job = Job("a b c d e f");
        CamOperationGroups.AssignColors(job);
        Assert.Equal([0, 7, 4, 8, 9, 5], job.Operations.Select(o => o.Color!.Value)); // faceamentos: a primeira com a cor do tipo
        CamOperationGroups.Step(job, 1, 1);
        Assert.Equal(("b", 7), (job.Operations[2].Label, job.Operations[2].Color!.Value));
        job.DuplicateOperation(2);
        CamOperationGroups.AssignColors(job);
        Assert.Equal((7, 6), (job.Operations[2].Color!.Value, job.Operations[3].Color!.Value));
    }

    [Fact]
    public void PrimeiraDeCadaTipoFicaComACorDoTipoEDezSaemDiferentes()
    {
        CamJob job = CamJobJson.FromJson(F1Part.Read("F1.casillas-job")).Job!;
        CamOperationGroups.AssignColors(job);
        int First(JobOpKind k) => job.Operations.First(o => o.Kind == k).Color!.Value;
        Assert.Equal((0, 1, 2, 3), (First(JobOpKind.Facing), First(JobOpKind.Pocket), First(JobOpKind.Contour), First(JobOpKind.Drilling)));
        Assert.Equal(CamOperationGroups.ColorCount, job.Operations.Select(o => o.Color).Distinct().Count());
        Assert.All(job.Operations.GroupBy(o => o.Color), g => Assert.InRange(g.Count(), 1, 2));
    }

    [Fact]
    public void DesfazerVoltaOperacoesGruposEMarca()
    {
        CamJob job = Job("a [1: b]");
        var undo = new CamJobUndo<string>(2);
        undo.Push(job, "x");
        CamOperationGroups.Ungroup(job, 1);
        undo.Push(job, "y");
        CamOperationGroups.Step(job, 0, 1);
        Assert.True(undo.Undo(job, out string? mark));
        Assert.Equal(("a b", "y"), (Text(job), mark));
        Assert.True(undo.Undo(job, out mark));
        Assert.Equal(("a [1: b]", "x"), (Text(job), mark));
        Assert.Equal("G1", job.Groups[0].Name);
        Assert.False(undo.Undo(job, out _));
        for (int i = 0; i < 3; i++)
        {
            undo.Push(job, "z");
        }

        Assert.True(undo.Undo(job, out _));
        Assert.True(undo.Undo(job, out _));
        Assert.False(undo.CanUndo); // limite 2
    }

    [Fact]
    public void ArquivoGuardaGruposECorSoQuandoExistem()
    {
        CamJob plain = Job("a b");
        string text = CamJobJson.ToJson(plain);
        Assert.DoesNotContain("grupo", text, StringComparison.Ordinal);
        Assert.DoesNotContain("\"cor\"", text, StringComparison.Ordinal);

        CamJob job = Job("a [1: b c] [2:] d");
        CamOperationGroups.AssignColors(job);
        string saved = CamJobJson.ToJson(job);
        JobLoadResult back = CamJobJson.FromJson(saved);
        Assert.True(back.Ok, back.Error);
        Assert.Equal("a [1: b c] [2:] d", Text(back.Job!));
        Assert.Equal([0, 7, 4, 8], back.Job!.Operations.Select(o => o.Color!.Value));
        Assert.Equal("G1", back.Job.Groups[0].Name);
        Assert.Equal(saved, CamJobJson.ToJson(back.Job));
    }

    [Fact]
    public void GrupoEstragadoNoArquivoDeixaAOperacaoSolta()
    {
        CamJob job = Job("a b c d");
        job.Groups.Add(new CamOperationGroup(1, "G1"));
        job.Operations[0] = job.Operations[0] with { Group = 1 };
        job.Operations[2] = job.Operations[2] with { Group = 1 }; // longe da primeira do grupo
        job.Operations[3] = job.Operations[3] with { Group = 7 }; // grupo que não existe
        JobLoadResult back = CamJobJson.FromJson(CamJobJson.ToJson(job));
        Assert.Equal("[1: a] b c d", Text(back.Job!));
        Assert.Contains(back.Warnings, w => w.StartsWith("Grupos do arquivo", StringComparison.Ordinal));
    }

    [Fact]
    public void GrupoNaoMudaOPrograma()
    {
        // só a organização muda: o mesmo trabalho com e sem grupos gera o mesmo programa
        string json = F1Part.Read("F1.casillas-job");
        CamJob plain = CamJobJson.FromJson(json).Job!, grouped = CamJobJson.FromJson(json).Job!;
        int id = CamOperationGroups.Add(grouped);
        for (int i = 0; i < 3; i++)
        {
            grouped.Operations[^(i + 1)] = grouped.Operations[^(i + 1)] with { Group = id };
        }

        CamOperationGroups.AssignColors(grouped);
        Assert.Equal(CamJobBuilder.Build(plain, null).Program, CamJobBuilder.Build(grouped, null).Program);
    }
}
