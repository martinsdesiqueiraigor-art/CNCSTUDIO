using System.Globalization;
using Avalonia.Controls;
using CncStudio.Core.Cam;

namespace CncStudio.App.Modules;

/// <summary>CAM-TORNO-PADRAO-01: árvore de operações do torno, com as mesmas peças (<see cref="CamTree"/>) e regras da árvore da fresa.</summary>
public partial class LatheJobView
{
    // só da tela: o que está aberto na árvore
    private bool _partOpen, _toolsOpen, _setupOpen = true;

    /// <summary>CAM-GEOM-01: as duas partes da árvore, com uma escolha só, como na fresa.</summary>
    private CamTreePair Rows { get; }

    private readonly CamTreeSplit _split;
    private readonly CamTreeHeader _setupHeader = new("Peça e fixação", folds: true);
    private readonly CamTreeHeader _opsHeader = new("Operações", folds: false);
    private string _setupPending = "";
    private readonly HashSet<int> _closedGroups = [];
    private bool _allOpsOpen; // depois do Expandir, todas as operações ficam abertas
    private readonly Dictionary<int, CamGroupRow> _groupRows = [];

    private int? SelectedGroup() => Rows.SelectedItem?.Tag is TreeTag { Kind: "group" } t ? t.Index : null;

    private CamTreeDrag? _drag;

    /// <summary>Linhas que recebem a operação arrastada, de cima para baixo.</summary>
    private IEnumerable<CamDropRow> DropRows()
    {
        foreach (CamOperationBlock block in CamOperationGroups.Blocks(_job))
        {
            if (block.Group is { } g && _groupRows.TryGetValue(g.Id, out CamGroupRow? title))
            {
                yield return new CamDropRow(title, true, g.Id);
                if (_closedGroups.Contains(g.Id))
                {
                    continue;
                }
            }

            foreach (int i in block.Operations)
            {
                if (_opViews.TryGetValue(i, out OpView? view))
                {
                    yield return new CamDropRow(view.Row, false, i);
                }
            }
        }
    }

    private void DropOperation(int index, CamDrop drop) => Reorder(job => drop.Kind switch
    {
        "group" => CamOperationGroups.MoveToGroup(job, index, drop.Id),
        "end" => CamOperationGroups.MoveToEnd(job, index),
        _ => CamOperationGroups.MoveNextTo(job, index, drop.Id, drop.Kind == "after"),
    }, index);

    /// <summary>Botões do pé da árvore conforme o que está escolhido.</summary>
    private void UpdateTreeButtons()
    {
        bool op = SelectedOp() is not null, group = SelectedGroup() is not null;
        UpButton.IsEnabled = DownButton.IsEnabled = op || group;
        DuplicateButton.IsEnabled = op;
        RemoveButton.IsEnabled = op || group;
        ToolTip.SetTip(RemoveButton, group ? "Desfazer o grupo (as operações ficam)" : "Remover operação");
    }

    /// <summary>Faixa do pé: avisos das operações e o que falta no trabalho (perfil, bruto, programa e zero).</summary>
    private void ShowFooter(int opNotes)
    {
        List<string> job = [.. LatheJobProgram.Problems(_job), .. LatheZero.Problems(_job)];
        if (_job.Profile is null)
        {
            job.Add("Peça: falta o perfil");
        }

        if (LatheJobInfo.StockProblem(_job) is { } stock)
        {
            job.Add(stock);
        }

        TreeFooter.Show(opNotes + job.Count, _job.Groups.Count, _job.Operations.Count, TotalTime.Text ?? "–",
            string.Join("\n", [.. job, .. opNotes == 0 ? Array.Empty<string>() : ["Os avisos das operações aparecem ao escolher cada uma com \"!\"."]]));
    }

    private void InitTree()
    {
        SetupHeaderSlot.Child = _setupHeader;
        _setupHeader.AddAction("recolher", "Recolher peça, ferramentas e fixação", () => OpenSetup(false));
        _setupHeader.AddAction("expandir", "Expandir peça, ferramentas e fixação", () => OpenSetup(true));
        _setupHeader.Folded += () =>
        {
            _split.SetOpen(!_split.IsOpen);
            ShowHeaders();
        };
        OpsHeaderSlot.Child = _opsHeader;
        _opsHeader.AddAction("recolher", "Recolher todas as operações", () => OpenOperations(false));
        _opsHeader.AddAction("expandir", "Expandir todas as operações", () => OpenOperations(true));
        _opsHeader.AddAction("refazer-tudo", "Recalcular trajetórias", () => Refresh(keep: true));
        CamTree.SetIcon(NewGroupButton, "pasta-mais", "Novo grupo");
        NewGroupButton.Click += (_, _) => NewGroup();
        CamTree.SetIcon(DuplicateButton, "duplicar", "Duplicar operação");
        CamTree.SetIcon(UndoButton, "desfazer", "Desfazer");
        CamTree.SetIcon(RemoveButton, "lixeira", "Remover", CamColors.ErrorText);
        _drag = new CamTreeDrag(Tree, DropMark, DropRows, DropOperation);
        Tree.KeyDown += (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.F2 && SelectedGroup() is { } id && _groupRows.TryGetValue(id, out CamGroupRow? row))
            {
                e.Handled = true;
                row.BeginRename();
            }
        };
        CamTree.SetIcon(UpButton, "subir", "Mover para cima");
        CamTree.SetIcon(DownButton, "descer", "Mover para baixo");
    }

    /// <summary>Máquina e material: valem para o trabalho todo.</summary>
    private void FillGlobalPills(MachineProfile? machine)
    {
        GlobalPills.Children.Clear();
        (string kind, string text) = CamJobInfo.MachineState(machine);
        GlobalPills.Children.Add(CamTree.Pill("maquina", "Máquina:", machine?.Name ?? "torno (sem perfil)", kind == "ok" ? null : text, "Vale para todas as fixações."));
        // material ainda não existe no CAM: aparece sem valor suposto
        Border material = CamTree.Pill("material", "Material:", "não definido", null, "Em breve: o material entra numa próxima etapa.");
        material.Opacity = 0.7;
        Grid.SetColumn(material, 1);
        GlobalPills.Children.Add(material);
    }

    private static string After(string prefix, string text) => text.StartsWith(prefix, StringComparison.Ordinal) ? text[prefix.Length..] : text;

    // ---------------------------------------------------------------- botões

    private void DuplicateSelected()
    {
        if (SelectedOp() is { } i && i < _job.Operations.Count)
        {
            // TORNO-T3: a cópia do sangramento ficaria depois dele
            if (_job.Operations[i].Kind == LatheOpKind.Parting)
            {
                Errors.Text = "• " + LatheParting.LastOperation;
                return;
            }

            Snap();
            int at = _job.DuplicateOperation(i);
            Reposition(p => p > i ? p + 1 : p);
            Refresh(op: at);
        }
    }

    private void RemoveSelected()
    {
        if (SelectedOp() is { } i && i < _job.Operations.Count)
        {
            Snap();
            CamOperationGroups.RemoveOperation(_job, i);
            Reposition(p => p == i ? null : p > i ? p - 1 : p);
            Refresh(op: Math.Min(i, _job.Operations.Count - 1));
        }
        else if (SelectedGroup() is { } id)
        {
            // com o grupo escolhido, some só o grupo: as operações ficam, soltas, na mesma ordem
            Snap();
            CamOperationGroups.Ungroup(_job, id);
            Refresh();
        }
    }

    private void MoveSelected(int delta)
    {
        if (SelectedOp() is { } i)
        {
            Reorder(job => CamOperationGroups.Step(job, i, delta), i);
        }
        else if (SelectedGroup() is { } id)
        {
            Reorder(job => CamOperationGroups.StepGroup(job, id, delta), null, id);
        }
    }

    // ---------------------------------------------------------------- grupos

    private void OpenSetup(bool open)
    {
        foreach (TreeViewItem item in CamTreePair.All(SetupTree).ToList())
        {
            item.IsExpanded = open;
        }
    }

    /// <summary>Títulos das duas partes; com a de cima recolhida, o resumo e o que falta nela.</summary>
    private void ShowHeaders()
    {
        int tools = LatheJobInfo.ToolLines(_job).Count;
        string summary = PartText() + (_split.IsOpen ? "" : $" · {(tools == 1 ? "1 ferramenta" : $"{tools} ferramentas")} · {LatheJobInfo.WorkOffsetName(_job.WorkOffset)}");
        _setupHeader.Show(summary, _split.IsOpen, _split.IsOpen || _setupPending.Length == 0 ? null : _setupPending);
        _opsHeader.Show(_job.Operations.Count.ToString(CultureInfo.InvariantCulture), true, null);
    }

    /// <summary>De onde vem a peça: o arquivo 3D ou o perfil.</summary>
    private string PartText() => _job.Model?.FileName ?? (_job.Profile is null ? "não definida" : After("Perfil: ", LatheJobInfo.ProfileTitle(_job.Profile)));

    /// <summary>Abre ou fecha os grupos e as operações.</summary>
    private void OpenOperations(bool open)
    {
        _allOpsOpen = open;
        _closedGroups.Clear();
        if (!open)
        {
            _closedGroups.UnionWith(_job.Groups.Select(g => g.Id));
        }

        foreach (TreeViewItem item in CamTreePair.All(Tree).ToList())
        {
            item.IsExpanded = open;
        }
    }

    /// <summary>Cria o grupo no fim (antes do sangramento) e já abre a troca do nome.</summary>
    private void NewGroup()
    {
        Snap();
        int id = _job.AddGroup();
        Refresh(group: id);
        if (_groupRows.TryGetValue(id, out CamGroupRow? row))
        {
            Rows.SelectedItem = Rows.Items.FirstOrDefault(x => x.Tag is TreeTag { Kind: "group" } t && t.Index == id);
            row.BeginRename();
        }
    }

    private void RenameGroup(int id, string name)
    {
        if (_busy)
        {
            // o campo perdeu o foco porque a árvore está sendo refeita: grava depois dela
            Avalonia.Threading.Dispatcher.UIThread.Post(() => RenameGroup(id, name));
            return;
        }

        if (_job.Groups.FirstOrDefault(g => g.Id == id) is not { } group || name.Trim().Length == 0 || name.Trim() == group.Name)
        {
            return;
        }

        Snap();
        CamOperationGroups.Rename(_job, id, name);
        Refresh(group: id);
    }

    private void SetGroupEnabled(int id, bool enabled)
    {
        Snap();
        CamOperationGroups.SetEnabled(_job, id, enabled);
        Refresh(group: id);
    }

    /// <summary>Olho do grupo: acende todas as trajetórias dele; todas acesas, apaga.</summary>
    private void ToggleGroupPaths(int id)
    {
        List<int> ops = GroupOps(id);
        if (ops.All(_pinnedPaths.Contains))
        {
            _pinnedPaths.ExceptWith(ops);
        }
        else
        {
            _pinnedPaths.UnionWith(ops);
        }

        Refresh(keep: true, props: false);
    }

    private List<int> GroupOps(int id) => [.. Enumerable.Range(0, _job.Operations.Count).Where(i => _job.Operations[i].Group == id)];

    private TreeViewItem GroupNode(CamOperationGroup group, IReadOnlyList<int> ops)
    {
        int id = group.Id;
        var row = new CamGroupRow(group.Name, ops.Count, CamOperationGroups.EnabledState(_job, id), ops.Count > 0 && ops.All(_pinnedPaths.Contains),
            on => SetGroupEnabled(id, on), () => ToggleGroupPaths(id), name => RenameGroup(id, name));
        _groupRows[id] = row;
        TreeViewItem item = UiKit.StateItem(row, new TreeTag("group", id));
        item.IsExpanded = !_closedGroups.Contains(id);
        item.Expanded += (_, e) => Remember(e, () => _closedGroups.Remove(id));
        item.Collapsed += (_, e) => Remember(e, () => _closedGroups.Add(id));
        return item;

        // o abrir e fechar das operações de dentro também passa por aqui
        void Remember(Avalonia.Interactivity.RoutedEventArgs e, Action change)
        {
            if (ReferenceEquals(e.Source, item))
            {
                change();
            }
        }
    }

    /// <summary>Painel direito com o grupo escolhido: o nome e o que ele faz.</summary>
    private void GroupProps(int id)
    {
        if (_job.Groups.FirstOrDefault(g => g.Id == id) is not { } group)
        {
            return;
        }

        PropsPanel.Children.Add(new TextBlock { Text = "Grupo", FontSize = 18, FontWeight = Avalonia.Media.FontWeight.Bold });
        var box = new TextBox { Text = group.Name, MinHeight = 26 };
        box.LostFocus += (_, _) => RenameGroup(id, box.Text ?? "");
        box.KeyDown += (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Enter)
            {
                RenameGroup(id, box.Text ?? "");
            }
        };
        PropsPanel.Children.Add(new TextBlock { Text = "Nome", FontSize = 12, Foreground = CamColors.MutedBrush });
        PropsPanel.Children.Add(box); // largura toda: o nome do grupo é longo
        PropsPanel.Children.Add(new TextBlock
        {
            Text = "O grupo só organiza a árvore. A ordem do programa é a ordem das operações, de cima para baixo.",
            Opacity = 0.75, FontSize = 12, TextWrapping = Avalonia.Media.TextWrapping.Wrap,
        });
    }

    /// <summary>
    /// Faz uma mudança de lugar do Core com Desfazer; a operação <paramref name="op"/> (ou o grupo) continua à vista. O sangramento fica por
    /// último: a mudança que passaria dele não acontece e o motivo aparece nos avisos.
    /// </summary>
    private void Reorder(Func<LatheJob, IReadOnlyList<int>?> move, int? op, int? group = null)
    {
        Snap();
        if (_job.Reorder(move, out string? error) is { } order)
        {
            Moved(order, op, group);
        }
        else
        {
            NotMoved(error);
        }
    }

    private void Moved(IReadOnlyList<int> order, int? op, int? group = null)
    {
        List<int> list = [.. order];
        Reposition(p => list.IndexOf(p));
        Refresh(op: op is { } o ? list.IndexOf(o) : null, group: group);
    }

    /// <summary>Nada mudou de lugar: não deixa um Desfazer vazio e mostra o motivo, se há.</summary>
    private void NotMoved(string? error)
    {
        _undo.Undo(_job, out _);
        UndoButton.IsEnabled = _undo.CanUndo;
        Errors.Text = error is null ? "" : "• " + error;
    }

    /// <summary>Leva junto os olhos acesos, que a tela guarda por posição da operação.</summary>
    private void Reposition(Func<int, int?> to) => _pinnedPaths = [.. _pinnedPaths.Select(to).OfType<int>()];

    private void TogglePath(int index)
    {
        if (!_pinnedPaths.Remove(index))
        {
            _pinnedPaths.Add(index);
        }

        ShowOperations();
    }

    private readonly Dictionary<int, Button> _pathEyes = [];

    // ---------------------------------------------------------------- árvore

    private void BuildTree(int? selectOp, string? selectTag = null, int? selectGroup = null)
    {
        _groupRows.Clear();
        _opViews.Clear();
        _pathEyes.Clear();
        SetupTree.Items.Clear();
        Tree.Items.Clear();
        TreeViewItem? select = null;
        MachineProfile? machine = MachineSource?.Invoke();
        FillGlobalPills(machine);

        TreeViewItem Info(string kind, Control row)
        {
            TreeViewItem item = UiKit.StateItem(row, new TreeTag(kind, 0));
            if (kind == selectTag)
            {
                select = item;
            }

            return item;
        }

        // TORNO-PERFIL-01: os contornos da peça, com a cor do desenho
        (LatheContourKind Kind, LatheProfile? Profile, string Color)[] contours =
            [(LatheContourKind.Outside, _job.Profile, "#4C9BE8"), (LatheContourKind.Bore, _job.Bore, "#6CC28A"), (LatheContourKind.Face, _job.FaceProfile, "#C792EA")];
        TreeViewItem part = Info("part", CamTree.InfoRow("peca", "Peça:", PartText(),
            _job.Profile is null ? "falta o perfil (DXF, 3D ou pontos)" : null, "Clique para abrir na Preparação."));
        foreach ((LatheContourKind kind, LatheProfile? p, string color) in contours)
        {
            if (p is not null)
            {
                DockPanel row = CamTree.InfoRow("contorno", LatheContours.TitleOf(kind, p), "");
                row.Children[0] = new Border
                {
                    Width = 8, Height = 8, CornerRadius = new Avalonia.CornerRadius(2), Background = Avalonia.Media.Brush.Parse(color),
                    Margin = new Avalonia.Thickness(3, 0, 9, 0), VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                };
                part.Items.Add(UiKit.StateItem(row, new TreeTag("part", 0)));
            }
        }

        part.IsExpanded = _partOpen;
        part.Expanded += (_, _) => _partOpen = true;
        part.Collapsed += (_, _) => _partOpen = false;
        SetupTree.Items.Add(part);

        IReadOnlyList<string> lines = LatheJobInfo.ToolLines(_job);
        TreeViewItem tools = UiKit.StateItem(CamTree.InfoRow("ferramentas", "Ferramentas:", lines.Count == 0 ? "nenhuma" : lines.Count.ToString(CultureInfo.InvariantCulture)));
        foreach (string line in lines)
        {
            tools.Items.Add(UiKit.StateItem(CamTree.InfoRow("ferramentas", line, "")));
        }

        tools.IsExpanded = _toolsOpen;
        tools.Expanded += (_, _) => _toolsOpen = true;
        tools.Collapsed += (_, _) => _toolsOpen = false;
        SetupTree.Items.Add(tools);

        // Fixação 1: o trabalho tem uma fixação e um zero só (Core); dentro, o bruto e a origem; as operações ficam na parte de baixo
        string fixationName = After("Fixação: ", LatheFixation.Title(_job.Fixation));
        IReadOnlyList<string> programProblems = LatheJobProgram.Problems(_job);
        (string Kind, string Text) setupState = programProblems.Count > 0 ? ("pending", string.Join(" · ", programProblems)) : LatheFixation.State(_job.Fixation);
        DockPanel setupRow = CamTree.InfoRow("fixacao", $"Fixação 1 · {LatheJobInfo.WorkOffsetName(_job.WorkOffset)} · {fixationName}", "", setupState.Kind == "pending" ? setupState.Text : null, setupState.Kind == "pending" ? null : setupState.Text);
        setupRow.Children.OfType<TextBlock>().First().FontWeight = Avalonia.Media.FontWeight.SemiBold;
        TreeViewItem setup = Info("fixation", setupRow);
        setup.IsExpanded = _setupOpen;
        setup.Expanded += (_, _) => _setupOpen = true;
        setup.Collapsed += (_, _) => _setupOpen = false;
        // bruto do trabalho (TORNO-T1), digitado na Preparação; sem ele, a linha mostra o Ø digitado nas operações
        setup.Items.Add(Info("stock", CamTree.InfoRow("bruto", "Bruto:", After("Bruto do trabalho: ", After("Bruto: ", LatheJobInfo.JobStockTitle(_job.Stock) ?? LatheJobInfo.StockTitle(_job))),
            LatheJobInfo.StockProblem(_job), "Clique para abrir na Preparação.")));
        IReadOnlyList<string> zeroProblems = LatheZero.Problems(_job);
        setup.Items.Add(Info("zero", CamTree.InfoRow("zero", "Origem:", After("Origem ", LatheJobInfo.OriginTitle(_job)),
            zeroProblems.Count > 0 ? string.Join(" · ", zeroProblems) : null, "Clique para abrir na Preparação.")));
        if (selectOp is { } wanted && wanted < _job.Operations.Count && _job.Operations[wanted].Group is { } home)
        {
            _closedGroups.Remove(home); // a operação escolhida (ou que acabou de entrar no grupo) fica à vista
        }

        foreach (CamOperationBlock block in CamOperationGroups.Blocks(_job))
        {
            ItemsControl parent = Tree;
            if (block.Group is { } group)
            {
                TreeViewItem node = GroupNode(group, block.Operations);
                Tree.Items.Add(node);
                parent = node;
                if (selectGroup == group.Id)
                {
                    select = node;
                }
            }

            foreach (int i in block.Operations)
            {
                TreeViewItem item = OpNode(i, machine);
                parent.Items.Add(item);
                if (selectOp == i)
                {
                    select = item;
                }
            }
        }

        SetupTree.Items.Add(setup);
        string?[] missing = [_job.Profile is null ? "Peça: falta o perfil" : null, LatheJobInfo.StockProblem(_job), .. programProblems, .. zeroProblems];
        _setupPending = string.Join(" · ", missing.OfType<string>());
        ShowHeaders();
        Library.Update(ToolLibraryRows());
        if (select is not null)
        {
            Rows.SelectedItem = select;
        }

        OpenSelectedOp();
    }

    /// <summary>O que cada operação tem na árvore, para acertar tempo, selo e avisos sem refazer tudo.</summary>
    private sealed record OpView(TreeViewItem Item, CamOpRow Row, TreeViewItem NotesItem, StackPanel Notes);

    private readonly Dictionary<int, OpView> _opViews = [];
    private int _footerNotes;

    /// <summary>Linha da operação (<see cref="CamOpRow"/>); dentro dela, aberto só na escolhida: geometria, trajetória e avisos.</summary>
    private TreeViewItem OpNode(int i, MachineProfile? machine)
    {
        int index = i;
        LatheOperationSpec spec = _job.Operations[i];
        LatheOpResult? built = i < _build.Items.Count ? _build.Items[i] : null;
        (string Kind, string Text) st = TreeState(LatheJobInfo.OpState(built, spec, machine?.MaxSpindleRpm));
        Button eye = CamShell.PathEye(_pinnedPaths.Contains(i), SelectedOp() == i, () => TogglePath(index));
        _pathEyes[i] = eye;
        string name = spec.Label.Length > 0 ? spec.Label : LatheJobInfo.KindName(spec);
        var row = new CamOpRow($"{i + 1} · {name}", ToolText(spec), OpIcon(spec), OpColor(i), spec.Enabled, eye, on =>
        {
            if (!_busy)
            {
                SetEnabled(index, on);
            }
        }, LatheJobInfo.OpTitle(i, spec) + "\n" + (OpIncomplete(i) && st.Kind == "ok" ? "Incompleta: falta preencher campo" : st.Text));
        TreeViewItem item = UiKit.StateItem(row, new TreeTag("op", i));
        if (spec is { Kind: LatheOpKind.Turning, Turning: { } t } && _job.ContourFor(spec) is { } contour && !spec.MissingFields.Contains(TrechosField))
        {
            item.Items.Add(Detail(CamTree.InfoRow("contorno", "Geometria:", LatheRegions.Describe(contour, t.Region, spec.IsInternal))));
        }

        item.Items.Add(Detail(CamTree.InfoRow("contorno-linha", "Trajetória:", !spec.Enabled ? "fora do programa" : built is { Ok: true } ? "gerada" : "não gerada")));
        var notes = new StackPanel { Spacing = 2, Margin = new Avalonia.Thickness(0, 2, 12, 4) };
        TreeViewItem notesItem = Detail(notes);
        item.Items.Add(notesItem);
        _drag?.Attach(row.Handle, i);
        _opViews[i] = new OpView(item, row, notesItem, notes);
        return item;

        TreeViewItem Detail(Control content) => UiKit.StateItem(content, new TreeTag("geo", index));
    }

    /// <summary>"T2 (F5) DESBASTE"; "?" onde o campo está vazio.</summary>
    private static string ToolText(LatheOperationSpec s) =>
        $"T{(s.MissingFields.Contains(LatheJobInfo.ToolNumberField) ? "?" : s.Tool.Number.ToString(CultureInfo.InvariantCulture))}"
        + (s.Tool.F is { } f ? $" (F{f})" : "") + (s.Tool.Name.Length > 0 ? " " + s.Tool.Name : "");

    /// <summary>
    /// Avisos da operação: o que falta preencher, erro ao gerar, rotação acima do fuso, avisos do percurso e ferramenta fora do banco. Some
    /// só quando a causa é corrigida.
    /// </summary>
    private List<CamOpNote> OpNotes(int i, IReadOnlyDictionary<int, string> outside)
    {
        var notes = new List<CamOpNote>();
        LatheOperationSpec s = _job.Operations[i];
        if (!s.Enabled)
        {
            return notes;
        }

        LatheOpResult? built = i < _build.Items.Count ? _build.Items[i] : null;
        (string kind, string text) = TreeState(LatheJobInfo.OpState(built, s, MachineSource?.Invoke()?.MaxSpindleRpm));
        if (OpIncomplete(i))
        {
            notes.Add(new CamOpNote("pending", kind == "ok" ? "Incompleta: falta preencher campo" : text));
        }
        else if (kind == "pending")
        {
            notes.Add(new CamOpNote("pending", char.ToUpper(text[0], CultureInfo.InvariantCulture) + text[1..]));
        }

        ToolBank? bank = ActiveBank;
        string? missing = outside.GetValueOrDefault(i); // trava o programa
        string?[] warnings = [missing is null ? ToolBankPick.LatheConflict(s, bank) : null, ToolBankPick.FaceGrooveToolNote(s), .. built?.Result?.Operation?.Warnings ?? []];
        if (missing is not null)
        {
            notes.Add(new CamOpNote("bad", "Erro: " + missing));
        }

        notes.AddRange(warnings.OfType<string>().Select(w => new CamOpNote("pending", "Aviso: " + w)));
        return notes;
    }

    /// <summary>Selo e avisos de cada operação e a conta do pé da árvore.</summary>
    private void ShowOpNotes()
    {
        int total = 0;
        Dictionary<int, string> outside = ToolBankPick.LatheOutsideBank(_job, ActiveBank).GroupBy(e => e.Index).ToDictionary(g => g.Key, g => g.First().Error);
        foreach ((int i, OpView view) in _opViews)
        {
            if (i >= _job.Operations.Count)
            {
                continue;
            }

            List<CamOpNote> notes = OpNotes(i, outside);
            total += notes.Count;
            view.Row.SetState(_job.Operations[i].Enabled, notes);
            CamOpRow.FillNotes(view.Notes, notes);
            view.NotesItem.IsVisible = notes.Count > 0;
        }

        ShowFooter(_footerNotes = total);
    }

    /// <summary>Só a operação escolhida fica aberta.</summary>
    private void OpenSelectedOp()
    {
        int? selected = SelectedOp();
        foreach ((int i, OpView view) in _opViews)
        {
            view.Item.IsExpanded = _allOpsOpen || i == selected;
        }

        UpdateTreeButtons();
    }

    /// <summary>Tempo na segunda linha de cada operação da árvore e as faixas da linha do tempo (operações ligadas).</summary>
    private void ShowTimes()
    {
        var items = new List<CamTimelineItem>();
        for (int i = 0; i < _job.Operations.Count; i++)
        {
            bool known = _opTimes.TryGetValue(i, out TimeSpan? t);
            if (_opViews.TryGetValue(i, out OpView? view))
            {
                view.Row.SetTime(!_job.Operations[i].Enabled ? "desligada" : known ? CamTree.ShortTime(t) : "", known ? CamOpTimes.Text(t) + (t is null ? "" : " estimado") : null);
            }

            if (!_job.Operations[i].Enabled)
            {
                continue;
            }

            string? error = i < _build.Items.Count ? _build.Items[i].Error : null;
            string kind = error is not null ? "bad" : OpIncomplete(i) || i >= _build.Items.Count || !_build.Items[i].Ok ? "pending" : "ok";
            items.Add(new CamTimelineItem(i, LatheJobInfo.OpTitle(i, _job.Operations[i]), kind, known ? t : null));
        }

        foreach ((int id, CamGroupRow row) in _groupRows)
        {
            row.SetTime(CamTree.ShortTime(SumTime(GroupOps(id))));
        }

        TotalTime.Text = CamTree.ShortTime(SumTime(Enumerable.Range(0, _job.Operations.Count)));
        ShowFooter(_footerNotes);
        Timeline.Show(items, SelectedOp());
    }

    /// <summary>Soma dos tempos das operações no programa; null = nenhuma com estimativa.</summary>
    private TimeSpan? SumTime(IEnumerable<int> ops)
    {
        List<TimeSpan> known = [.. ops.Where(i => _job.Operations[i].Enabled).Select(i => _opTimes.GetValueOrDefault(i)).OfType<TimeSpan>()];
        return known.Count == 0 ? null : TimeSpan.FromSeconds(known.Sum(t => t.TotalSeconds));
    }
}
