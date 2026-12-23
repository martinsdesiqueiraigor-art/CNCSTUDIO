namespace CncStudio.Core.Cam;

/// <summary>
/// CAM-ARVORE-01: grupo de operações da árvore. Só organiza: a ordem do programa é sempre a da lista de operações
/// (<see cref="CamJob.Operations"/>). As operações do grupo ficam seguidas na lista e apontam para ele por
/// <see cref="CamOperationSpec.Group"/>.
/// </summary>
/// <param name="Id">Número do grupo no trabalho (não aparece na tela).</param>
/// <param name="Name">Nome dado pelo usuário.</param>
/// <param name="At">Só para grupo vazio: quantas operações vêm antes dele na lista. Com operações, o lugar é o delas.</param>
public sealed record CamOperationGroup(int Id, string Name, int At = 0);

/// <summary>Um trecho da árvore: um grupo com as posições das operações dele, ou uma operação solta (<see cref="Group"/> null).</summary>
public sealed record CamOperationBlock(CamOperationGroup? Group, IReadOnlyList<int> Operations);

/// <summary>
/// CAM-ARVORE-01: grupos, mudança de lugar e cor das operações. As mudanças de lugar devolvem a nova ordem (em cada posição nova, a
/// posição antiga da operação), para a tela levar junto o que guarda por posição; null = não mudou nada.
/// </summary>
public static class CamOperationGroups
{
    /// <summary>Quantas cores fortes existem para as operações; depois delas as cores se repetem.</summary>
    public const int ColorCount = 10;

    /// <summary>A árvore em ordem: grupos (também os vazios) e operações soltas.</summary>
    public static IReadOnlyList<CamOperationBlock> Blocks(CamJob job)
    {
        var blocks = new List<CamOperationBlock>();
        List<CamOperationGroup> empty = [.. job.Groups.Where(g => job.Operations.All(o => o.Group != g.Id)).OrderBy(g => g.At)];
        int i = 0;
        while (true)
        {
            // o grupo vazio entra na primeira divisa a partir do lugar dele (nunca no meio de outro grupo)
            foreach (CamOperationGroup g in empty.Where(g => g.At <= i || i >= job.Operations.Count).ToList())
            {
                blocks.Add(new CamOperationBlock(g, []));
                empty.Remove(g);
            }

            if (i >= job.Operations.Count)
            {
                return blocks;
            }

            CamOperationGroup? group = job.Operations[i].Group is { } id ? job.Groups.FirstOrDefault(g => g.Id == id) : null;
            int first = i++;
            while (group is not null && i < job.Operations.Count && job.Operations[i].Group == group.Id)
            {
                i++;
            }

            blocks.Add(new CamOperationBlock(group, [.. Enumerable.Range(first, i - first)]));
        }
    }

    /// <summary>Cria um grupo vazio no fim da árvore ("Grupo Personalizado N", com o primeiro N livre). Devolve o número dele.</summary>
    public static int Add(CamJob job)
    {
        int id = job.Groups.Count == 0 ? 1 : job.Groups.Max(g => g.Id) + 1;
        int n = 1;
        while (job.Groups.Any(g => g.Name == $"Grupo Personalizado {n}"))
        {
            n++;
        }

        job.Groups.Add(new CamOperationGroup(id, $"Grupo Personalizado {n}", job.Operations.Count));
        return id;
    }

    /// <summary>Troca o nome do grupo; nome vazio ou igual não muda nada (false).</summary>
    public static bool Rename(CamJob job, int id, string name)
    {
        int k = job.Groups.FindIndex(g => g.Id == id);
        string text = name.Trim();
        if (k < 0 || text.Length == 0 || text == job.Groups[k].Name)
        {
            return false;
        }

        job.Groups[k] = job.Groups[k] with { Name = text };
        return true;
    }

    /// <summary>Tira só o grupo: as operações dele ficam no mesmo lugar, soltas.</summary>
    public static bool Ungroup(CamJob job, int id)
    {
        if (job.Groups.RemoveAll(g => g.Id == id) == 0)
        {
            return false;
        }

        for (int i = 0; i < job.Operations.Count; i++)
        {
            if (job.Operations[i].Group == id)
            {
                job.Operations[i] = job.Operations[i] with { Group = null };
            }
        }

        return true;
    }

    /// <summary>Remove a operação; o grupo que ficar vazio continua no lugar.</summary>
    public static bool RemoveOperation(CamJob job, int index)
    {
        if (index < 0 || index >= job.Operations.Count)
        {
            return false;
        }

        Apply(job, blocks => blocks.ForEach(b => b.Items.Remove(index)));
        return true;
    }

    /// <summary>
    /// Sobe (-1) ou desce (+1) a operação. No limite do grupo ela passa para o grupo vizinho (fim do de cima, começo do de baixo) ou, sem
    /// grupo ao lado, fica solta. Solta ao lado de um grupo, entra nele.
    /// </summary>
    public static IReadOnlyList<int>? Step(CamJob job, int index, int delta)
    {
        if (index < 0 || index >= job.Operations.Count || delta is not (-1 or 1))
        {
            return null;
        }

        return Apply(job, blocks =>
        {
            int b = blocks.FindIndex(x => x.Items.Contains(index));
            Block own = blocks[b];
            int k = own.Items.IndexOf(index);
            if (k + delta >= 0 && k + delta < own.Items.Count)
            {
                own.Items.RemoveAt(k);
                own.Items.Insert(k + delta, index);
                return;
            }

            Block? next = b + delta >= 0 && b + delta < blocks.Count ? blocks[b + delta] : null;
            if (next is null && own.Group is null)
            {
                return; // já é a primeira ou a última
            }

            own.Items.RemoveAt(k);
            if (next?.Group is not null)
            {
                next.Items.Insert(delta < 0 ? next.Items.Count : 0, index);
            }
            else if (own.Group is not null)
            {
                blocks.Insert(delta < 0 ? b : b + 1, new Block(null, [index])); // sai do grupo, sem trocar a ordem
            }
            else
            {
                blocks.RemoveAt(b);
                blocks.Insert(b + delta, new Block(null, [index]));
            }
        });
    }

    /// <summary>Sobe (-1) ou desce (+1) o grupo inteiro, passando pelo grupo ou pela operação solta ao lado.</summary>
    public static IReadOnlyList<int>? StepGroup(CamJob job, int id, int delta) => delta is not (-1 or 1) ? null : Apply(job, blocks =>
    {
        int b = blocks.FindIndex(x => x.Group?.Id == id);
        if (b >= 0 && b + delta >= 0 && b + delta < blocks.Count)
        {
            Block own = blocks[b];
            blocks.RemoveAt(b);
            blocks.Insert(b + delta, own);
        }
    });

    /// <summary>Arrastar e soltar sobre outra operação: entra antes dela (ou depois, com <paramref name="after"/>), no mesmo grupo dela.</summary>
    public static IReadOnlyList<int>? MoveNextTo(CamJob job, int index, int target, bool after)
    {
        if (index == target || index < 0 || target < 0 || index >= job.Operations.Count || target >= job.Operations.Count)
        {
            return null;
        }

        return Apply(job, blocks =>
        {
            blocks.ForEach(x => x.Items.Remove(index));
            int b = blocks.FindIndex(x => x.Items.Contains(target));
            if (blocks[b].Group is null)
            {
                blocks.Insert(after ? b + 1 : b, new Block(null, [index]));
            }
            else
            {
                blocks[b].Items.Insert(blocks[b].Items.IndexOf(target) + (after ? 1 : 0), index);
            }
        });
    }

    /// <summary>Arrastar e soltar sobre o título do grupo: vira a primeira dele.</summary>
    public static IReadOnlyList<int>? MoveToGroup(CamJob job, int index, int id)
    {
        if (index < 0 || index >= job.Operations.Count || job.Groups.All(g => g.Id != id))
        {
            return null;
        }

        return Apply(job, blocks =>
        {
            blocks.ForEach(x => x.Items.Remove(index));
            blocks.First(x => x.Group?.Id == id).Items.Insert(0, index);
        });
    }

    /// <summary>Arrastar e soltar depois da última linha: fica solta, no fim da lista.</summary>
    public static IReadOnlyList<int>? MoveToEnd(CamJob job, int index) => index < 0 || index >= job.Operations.Count ? null : Apply(job, blocks =>
    {
        blocks.ForEach(x => x.Items.Remove(index));
        blocks.Add(new Block(null, [index]));
    });

    /// <summary>Caixa do grupo: true = todas no programa, false = nenhuma, null = parte delas. Grupo vazio = false.</summary>
    public static bool? EnabledState(CamJob job, int id)
    {
        List<CamOperationSpec> ops = [.. job.Operations.Where(o => o.Group == id)];
        return ops.Count == 0 || ops.All(o => !o.Enabled) ? false : ops.All(o => o.Enabled) ? true : null;
    }

    /// <summary>Põe ou tira do programa todas as operações do grupo.</summary>
    public static void SetEnabled(CamJob job, int id, bool enabled)
    {
        for (int i = 0; i < job.Operations.Count; i++)
        {
            if (job.Operations[i].Group == id)
            {
                job.Operations[i] = job.Operations[i] with { Enabled = enabled };
            }
        }
    }

    /// <summary>
    /// Cor de cada tipo, na ordem do exemplo do Igor (23/12): faceamento, bolsão, contorno, furação, rosca, 3D, chanfro, ranhura,
    /// mandrilamento e gravação.
    /// </summary>
    private static int KindColor(CamOperationSpec s) => s.Kind switch
    {
        JobOpKind.Facing => 0,
        JobOpKind.Pocket => 1,
        JobOpKind.Contour => 2,
        JobOpKind.Drilling => s.Drill?.Cycle == DrillCycleKind.Tap ? 4 : 3,
        JobOpKind.Rough3D or JobOpKind.Finish3D => 5,
        JobOpKind.Chamfer => 6,
        _ => 9,
    };

    /// <summary>Para a segunda operação do mesmo tipo em diante: primeiro as cores que não são de nenhum tipo do CAM de hoje.</summary>
    private static readonly int[] Spare = [7, 4, 8, 9, 5, 6, 3, 2, 1, 0];

    /// <summary>
    /// Dá cor às operações que ainda não têm: a do tipo, se estiver livre; senão a menos usada. Com até dez operações, todas saem
    /// diferentes. A cor fica na operação e não muda quando ela troca de lugar.
    /// </summary>
    public static void AssignColors(CamJob job)
    {
        int[] used = new int[ColorCount];
        foreach (int c in job.Operations.Select(o => o.Color).OfType<int>())
        {
            used[Slot(c)]++;
        }

        // primeiro a cor do tipo, para a primeira de cada tipo não perder a dela para uma repetida
        for (int i = 0; i < job.Operations.Count; i++)
        {
            if (job.Operations[i].Color is null && used[KindColor(job.Operations[i])] == 0)
            {
                Give(i, KindColor(job.Operations[i]));
            }
        }

        for (int i = 0; i < job.Operations.Count; i++)
        {
            if (job.Operations[i].Color is null)
            {
                Give(i, Spare.MinBy(c => used[c])); // empate: a ordem de Spare
            }
        }

        void Give(int i, int color)
        {
            used[color]++;
            job.Operations[i] = job.Operations[i] with { Color = color };
        }
    }

    /// <summary>Posição da cor entre as que existem.</summary>
    public static int Slot(int color) => ((color % ColorCount) + ColorCount) % ColorCount;

    /// <summary>
    /// Acerta grupos lidos de um arquivo: operação de grupo que não existe, ou longe das outras do mesmo grupo, fica solta. Devolve quantas
    /// operações ficaram soltas.
    /// </summary>
    internal static int Repair(CamJob job)
    {
        int loose = 0;
        var closed = new HashSet<int>();
        int? open = null;
        for (int i = 0; i < job.Operations.Count; i++)
        {
            int? id = job.Operations[i].Group;
            if (id != open && open is { } last)
            {
                closed.Add(last);
            }

            if (id is { } g && (closed.Contains(g) || job.Groups.All(x => x.Id != g)))
            {
                job.Operations[i] = job.Operations[i] with { Group = null };
                loose++;
                id = null;
            }

            open = id;
        }

        return loose;
    }

    private sealed record Block(CamOperationGroup? Group, List<int> Items);

    /// <summary>Muda os trechos e grava de volta: ordem das operações, grupo de cada uma e lugar dos grupos vazios.</summary>
    private static IReadOnlyList<int>? Apply(CamJob job, Action<List<Block>> change)
    {
        List<CamOperationSpec> ops = [.. job.Operations];
        List<Block> blocks = [.. Blocks(job).Select(b => new Block(b.Group, [.. b.Operations]))];
        string before = Signature(blocks);
        change(blocks);
        blocks.RemoveAll(b => b.Group is null && b.Items.Count == 0);
        if (Signature(blocks) == before)
        {
            return null;
        }

        var order = new List<int>();
        job.Operations.Clear();
        job.Groups.Clear();
        foreach (Block b in blocks)
        {
            if (b.Group is { } g)
            {
                job.Groups.Add(g with { At = order.Count });
            }

            foreach (int i in b.Items)
            {
                job.Operations.Add(ops[i].Group == b.Group?.Id ? ops[i] : ops[i] with { Group = b.Group?.Id });
                order.Add(i);
            }
        }

        return order;
    }

    private static string Signature(List<Block> blocks) => string.Join('|', blocks.Select(b => $"{b.Group?.Id}:{string.Join(',', b.Items)}"));
}

/// <summary>
/// CAM-ARVORE-01: Desfazer do Trabalho. Guarda as operações e os grupos juntos antes de cada mudança, com a marca que a tela quiser
/// levar junto (<typeparamref name="TMark"/>). Passa do limite? Descarta as mais antigas.
/// </summary>
public sealed class CamJobUndo<TMark>(int limit = 50)
{
    private sealed record State(IReadOnlyList<CamOperationSpec> Operations, IReadOnlyList<CamOperationGroup> Groups, TMark Mark);

    private readonly List<State> _states = [];

    public bool CanUndo => _states.Count > 0;

    /// <summary>Guarda o estado atual (chamar antes de mudar).</summary>
    public void Push(CamJob job, TMark mark)
    {
        _states.Add(new State([.. job.Operations], [.. job.Groups], mark));
        if (_states.Count > limit)
        {
            _states.RemoveAt(0);
        }
    }

    /// <summary>Volta o trabalho ao último estado guardado; false se não há nada a desfazer.</summary>
    public bool Undo(CamJob job, out TMark? mark)
    {
        mark = default;
        if (_states.Count == 0)
        {
            return false;
        }

        State last = _states[^1];
        _states.RemoveAt(_states.Count - 1);
        job.Operations.Clear();
        job.Operations.AddRange(last.Operations);
        job.Groups.Clear();
        job.Groups.AddRange(last.Groups);
        mark = last.Mark;
        return true;
    }

    public void Clear() => _states.Clear();
}
