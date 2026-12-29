using System.Globalization;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using CncStudio.Core.Cam;
using CncStudio.Core.Setup;

namespace CncStudio.App.Modules;

/// <summary>CAM-ARVORE-01: árvore de operações da fresa (as peças são de <see cref="CamTree"/>, comuns com o torno).</summary>
public partial class JobView
{
    // só da tela: o que está aberto na árvore
    private bool _partOpen, _toolsOpen, _setupOpen = true;

    /// <summary>CAM-TELA-01: "Expandir" nas operações: todas abertas até o Recolher (sem isso, só a escolhida).</summary>
    private bool _allOpsOpen;

    /// <summary>As duas partes da árvore, com uma escolha só.</summary>
    private CamTreePair Rows { get; }

    private readonly CamTreeSplit _split;
    private readonly CamTreeHeader _setupHeader = new("Peça e fixação", folds: true);
    private readonly CamTreeHeader _opsHeader = new("Operações", folds: false);
    private readonly HashSet<int> _closedGroups = [];
    private readonly Dictionary<int, CamGroupRow> _groupRows = [];

    private int? SelectedGroup() => Rows.SelectedItem?.Tag is TreeTag { Kind: "group" } t ? t.Index : null;

    /// <summary>Cor da operação na árvore e no 3D: é dela e não muda quando troca de lugar.</summary>
    private uint OpColor(int index) => CamColors.OperationColor(index < _job.Operations.Count ? _job.Operations[index].Color ?? index : index);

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

    private void DropOperation(int index, CamDrop drop) => Reorder(() => drop.Kind switch
    {
        "group" => CamOperationGroups.MoveToGroup(_job, index, drop.Id),
        "end" => CamOperationGroups.MoveToEnd(_job, index),
        _ => CamOperationGroups.MoveNextTo(_job, index, drop.Id, drop.Kind == "after"),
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

    /// <summary>Faixa do pé: a contagem da lista única (CAM-AVISOS-01). Lembrete não conta.</summary>
    private void ShowFooter()
    {
        int groups = _job.Groups.Count, operations = _job.Operations.Count;
        string size = (groups == 0 ? "" : groups == 1 ? "1 grupo · " : $"{groups} grupos · ") + (operations == 1 ? "1 op" : $"{operations} ops");
        List<CamWarning> open = [.. _warnings.Where(w => w.Level <= CamWarningLevel.Check)];
        int blind = CamWarnings.Count(_warnings, CamWarningLevel.NotChecked);
        bool red = open.Any(w => w.Level <= CamWarningLevel.Grave);
        (string kind, string text) = operations == 0 ? ("neutral", "Nenhuma operação")
            : red ? ("bad", CamWarnings.Summary(open))
            : open.Count > 0 ? ("pending", $"Atenção: {CamWarnings.Summary(open)} · {size}")
            : Calculating ? ("neutral", $"Calculando o material… · {size}")
            : blind > 0 ? ("pending", $"{CamWarnings.Summary(_warnings.Where(w => w.Level == CamWarningLevel.NotChecked))} · {size}") : ("ok", $"Pronto para gerar · {size}");
        const int most = 12;
        string tip = string.Join("\n", open.Take(most).Select(w => $"{w.Tag} · {w.Text}")) + (open.Count > most ? $"\n+ {open.Count - most}" : "");
        TreeFooter.ShowState(kind, text, operations == 0 ? "" : TotalTime.Text ?? "–", tip);
    }

    private void Recalculate()
    {
        if (!AskFirst(Recalculate))
        {
            Refresh(keep: true);
        }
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
        _opsHeader.AddAction("refazer-tudo", "Recalcular trajetórias", Recalculate);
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
        (string kind, string text) = CamJobInfo.MillMachineState(machine, _job.Dialect);
        GlobalPills.Children.Add(CamTree.Pill("maquina", "Máquina:", machine?.Name ?? "3 eixos (sem perfil)", kind == "ok" ? null : text, "Vale para todas as fixações."));
        // sem material escolhido, aparece sem valor suposto
        Border material = CamTree.Pill("material", "Material:", _job.Material ?? "não definido", null, "Entra quando você aplica um plano do Assist.");
        material.Opacity = _job.Material is null ? 0.7 : 1;
        Grid.SetColumn(material, 1);
        GlobalPills.Children.Add(material);
    }

    /// <summary>De onde vem a peça: o STEP ou os contornos do desenho.</summary>
    private string PartText() => _job.PartStep is { } step ? Path.GetFileName(step.Path)
        : _job.Contours.Count == 0 ? "não definida" : _job.Contours.Count == 1 ? "1 contorno" : $"{_job.Contours.Count} contornos";

    private string StockText()
    {
        string title = CamJobStock.Title(_job);
        return title.StartsWith("Bruto: ", StringComparison.Ordinal) ? title[7..] : title.StartsWith("Bruto ", StringComparison.Ordinal) ? title[6..] : title;
    }

    // ---------------------------------------------------------------- botões

    private void DuplicateSelected()
    {
        if (AskFirst(DuplicateSelected))
        {
            return;
        }

        if (SelectedOp() is { } i && i < _job.Operations.Count)
        {
            Snap();
            int at = _job.DuplicateOperation(i);
            Reposition(p => p > i ? p + 1 : p);
            Refresh(op: at);
        }
    }

    private void RemoveSelected()
    {
        if (AskFirst(RemoveSelected))
        {
            return;
        }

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
            RefreshGroups(null, null);
        }
    }

    private void MoveSelected(int delta)
    {
        if (SelectedOp() is { } i)
        {
            Reorder(() => CamOperationGroups.Step(_job, i, delta), i);
        }
        else if (SelectedGroup() is { } id)
        {
            Reorder(() => CamOperationGroups.StepGroup(_job, id, delta), null, id);
        }
    }

    // ---------------------------------------------------------------- grupos

    /// <summary>Botões da parte de baixo: grupos e operações, com tudo o que há dentro delas.</summary>
    private void OpenOperations(bool open)
    {
        _allOpsOpen = open;
        _closedGroups.Clear();
        if (!open)
        {
            _closedGroups.UnionWith(_job.Groups.Select(g => g.Id));
        }

        foreach (TreeViewItem item in CamTreePair.All(Tree))
        {
            item.IsExpanded = open;
        }
    }

    /// <summary>Botões da parte de cima. Os grupos da peça só são montados quando abrem, e abrir um pode criar outros dentro.</summary>
    private void OpenSetup(bool open)
    {
        if (open)
        {
            var done = new HashSet<string>();
            while (_sections.Keys.Where(k => !done.Contains(k)).ToList() is { Count: > 0 } next)
            {
                done.UnionWith(next);
                next.ForEach(Open);
            }
        }

        foreach (TreeViewItem item in CamTreePair.All(SetupTree).ToList())
        {
            item.IsExpanded = open;
        }
    }

    /// <summary>Títulos das duas partes; com a de cima recolhida, o resumo e o que falta nela.</summary>
    private void ShowHeaders()
    {
        int tools = CamJobInfo.ToolLines(_job).Count;
        string summary = PartText() + (_split.IsOpen ? "" : $" · {(tools == 1 ? "1 ferramenta" : $"{tools} ferramentas")} · {CamJobInfo.WorkOffsetName(_job)} · {FixtureText()}");
        _setupHeader.Show(summary, _split.IsOpen, _split.IsOpen || _setupPending.Length == 0 ? null : _setupPending);
        _opsHeader.Show(_job.Operations.Count.ToString(CultureInfo.InvariantCulture), true, null);
    }

    private string _setupPending = "";

    private string FixtureText() => _job.Fixture is { } fx ? JobFixture.NameOf(fx.Kind) ?? fx.Kind : "não definida";

    /// <summary>Cria o grupo no fim e já abre a troca do nome.</summary>
    private void NewGroup()
    {
        if (AskFirst(NewGroup))
        {
            return;
        }

        Snap();
        int id = CamOperationGroups.Add(_job);
        RefreshGroups(null, id);
        if (_groupRows.TryGetValue(id, out CamGroupRow? row))
        {
            GoToTree(t => t.Kind == "group" && t.Index == id);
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

        if (AskFirst(() => RenameGroup(id, name)))
        {
            return;
        }

        Snap();
        CamOperationGroups.Rename(_job, id, name);
        RefreshGroups(null, id);
    }

    private void SetGroupEnabled(int id, bool enabled)
    {
        Snap();
        CamOperationGroups.SetEnabled(_job, id, enabled);
        if (Pending)
        {
            Refresh(keep: true); // a caixa vale na hora; a operação com mudança continua no painel
            return;
        }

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

    /// <summary>Faz uma mudança de lugar do Core com Desfazer; a operação <paramref name="op"/> (ou o grupo) continua à vista.</summary>
    private void Reorder(Func<IReadOnlyList<int>?> move, int? op, int? group = null)
    {
        if (AskFirst(() => Reorder(move, op, group)))
        {
            return;
        }

        Snap();
        if (move() is not { } order)
        {
            _undo.Undo(_job, out _); // nada mudou: não deixa um Desfazer vazio
            ShowUndo();
            return;
        }

        List<int> list = [.. order];
        Reposition(p => list.IndexOf(p));
        int? at = op is { } o ? list.IndexOf(o) : null;
        if (list.Index().All(x => x.Index == x.Item))
        {
            RefreshGroups(at, group); // só trocou de grupo: a ordem, e o programa, são os mesmos
        }
        else
        {
            Refresh(op: at, group: group);
        }
    }

    /// <summary>
    /// CAM-ARVORE-02: só os grupos mudaram. O grupo não muda o programa: refaz a árvore e o painel, sem gerar nem calcular o bruto de novo.
    /// </summary>
    private void RefreshGroups(int? op, int? group)
    {
        _busy = true;
        try
        {
            BuildTree(op, null, group);
        }
        finally
        {
            _busy = false;
        }

        UpdatePalette();
        BuildProps();
        Errors.Text = "";
        ShowOpNotes();
        ShowTimes();
        ShowSelectedPath();
        UpdateStockScene();
        UpdatePreview();
    }

    /// <summary>As operações de agora geram o mesmo programa que <paramref name="before"/> (só grupo ou cor mudou).</summary>
    private bool SameProgram(IReadOnlyList<CamOperationSpec> before) => before.Count == _job.Operations.Count
        && before.Zip(_job.Operations).All(x => (x.First with { Group = null, Color = null }) == (x.Second with { Group = null, Color = null }));

    /// <summary>Leva junto o que a tela guarda por posição da operação (olhos acesos e geometria aberta).</summary>
    private void Reposition(Func<int, int?> to)
    {
        _pinnedPaths = [.. _pinnedPaths.Select(to).OfType<int>()];
        int[] open = [.. _geoExpanded.Select(to).OfType<int>()];
        _geoExpanded.Clear();
        _geoExpanded.UnionWith(open);
    }

    // ---------------------------------------------------------------- árvore

    private void BuildTree(int? selectOp, int? selectContour, int? selectGroup = null)
    {
        _groupRows.Clear();
        _opViews.Clear();
        _pathEyes.Clear();
        _geoRows.Clear();
        _stockChips.Clear();
        HoverGeometry(null); // as linhas antigas somem: o mouse não está mais sobre nenhuma
        double setupAt = ScrollOf(SetupTree)?.Offset.Y ?? 0;
        SetupTree.Items.Clear();
        Tree.Items.Clear();
        TreeViewItem? select = null;
        MachineProfile? machine = MachineSource?.Invoke();
        FillGlobalPills(machine);

        // UX-04f: peça e bruto têm um estado só (o motivo diz o que falta); os contornos continuam dentro da peça
        (string Kind, string Text) partState = PartStockState();
        string? partPending = partState.Kind == "ok" ? null : partState.Text;
        bool hasPart = CamJobInfo.HasPart(_job);
        TreeViewItem part = UiKit.StateItem(CamTree.InfoRow("peca", "Peça:", PartText(), hasPart ? null : partPending), new TreeTag("part", 0));
        FillPartNode(part); // CAM-GEOM-01: faces, arestas e contornos
        if (selectContour is { } chosenContour)
        {
            select = ContourItem(chosenContour);
        }

        part.IsExpanded = _partOpen;
        part.Expanded += (_, e) => _partOpen |= ReferenceEquals(e.Source, part);
        part.Collapsed += (_, e) => _partOpen &= !ReferenceEquals(e.Source, part);
        SetupTree.Items.Add(part);

        IReadOnlyList<string> lines = CamJobInfo.ToolLines(_job);
        TreeViewItem tools = UiKit.StateItem(CamTree.InfoRow("ferramentas", "Ferramentas:", lines.Count == 0 ? "nenhuma" : lines.Count.ToString(CultureInfo.InvariantCulture)));
        foreach (string line in lines)
        {
            tools.Items.Add(UiKit.StateItem(CamTree.InfoRow("ferramentas", line, "")));
        }

        tools.IsExpanded = _toolsOpen;
        tools.Expanded += (_, _) => _toolsOpen = true;
        tools.Collapsed += (_, _) => _toolsOpen = false;
        SetupTree.Items.Add(tools);
        SetupTree.Items.Add(NewOpsNode());

        // a fixação aberta; dentro, o bruto e a origem
        string fixtureName = FixtureText();
        IReadOnlyList<string> zeroProblems = CamJobZero.Problems(_job);
        // UX-04g: número ou G5x vazio ou inválido deixa a fixação pendente, com o motivo
        IReadOnlyList<string> programProblems = CamJobProgram.Problems(_job);
        (string Kind, string Text) setupState = programProblems.Count > 0 ? ("pending", string.Join(" · ", programProblems)) : CamFixtures.OwnProblems(_job) is [var place, ..] ? ("pending", place) : CamJobInfo.FixtureState(_job.Fixture);
        DockPanel setupRow = CamTree.InfoRow("fixacao", ManyFixtures ? FixtureTitle(_job, CamFixtures.Index(_job)) : $"Fixação 1 · {CamJobInfo.WorkOffsetName(_job)} · {fixtureName}", "", setupState.Kind == "pending" ? setupState.Text : null, setupState.Kind == "pending" ? null : setupState.Text);
        setupRow.Children.OfType<TextBlock>().First().FontWeight = Avalonia.Media.FontWeight.SemiBold;
        TreeViewItem setup = UiKit.StateItem(setupRow, new TreeTag("fixture", 0));
        setup.Items.Add(UiKit.StateItem(CamTree.InfoRow("bruto", "Bruto:", StockText(), hasPart ? partPending : null, "Clique para abrir na Preparação."), new TreeTag("stock", 0)));
        if (TurnsPart)
        {
            setup.Items.Add(UiKit.StateItem(CamTree.InfoRow("zero", "Zeros:", _job.SideZeros ? "um G5x por lado" : "um zero só"), new TreeTag("zero", 3)));
            // lote B2: o lado com o zero e o centro do giro; o cartão abre ao lado do 3D
            TreeViewItem side = UiKit.StateItem(CamTree.InfoRow("zero", CamJobSides.Title(_job, CamJobSides.First), "", zeroProblems.Count > 0 ? string.Join(" · ", zeroProblems) : null), new TreeTag("zero", 0));
            side.Items.Add(UiKit.StateItem(CamTree.InfoRow("zero", "Zero:", CamJobInfo.OriginTitle(_job).Replace($"Origem {CamJobInfo.WorkOffsetName(_job)}: ", "", StringComparison.Ordinal)), new TreeTag("zero", 1)));
            MachineProfile? profile = MachineSource?.Invoke();
            foreach (string axis in _job.Zero?.Center is { } c ? [c.Axis] : CamRotaryCenter.Axes(_job))
            {
                RotaryCenterState s = CamRotaryCenter.State(_job, axis, profile);
                string state = s.Confirmed ? "✓" : CamRotaryCenter.StateText(s).Text;
                side.Items.Add(UiKit.StateItem(CamTree.InfoRow("zero", $"Centro do giro {axis}:", s.Filled ? $"{CamRotaryCenter.Text(s)} {state}" : state, s.Confirmed ? null : "Centro do giro " + state), new TreeTag("zero", 2)));
            }

            setup.Items.Add(side);
            AddSideNodes(setup);
        }
        else
        {
            setup.Items.Add(UiKit.StateItem(CamTree.InfoRow("zero", "Origem:", CamJobInfo.OriginTitle(_job).Replace("Origem ", "", StringComparison.Ordinal),
                zeroProblems.Count > 0 ? string.Join(" · ", zeroProblems) : null, "Clique para abrir na Preparação."), new TreeTag("zero", 0)));
        }

        setup.IsExpanded = _setupOpen;
        setup.Expanded += (_, _) => _setupOpen = true;
        setup.Collapsed += (_, _) => _setupOpen = false;
        OtherFixtureRows(after: false);
        SetupTree.Items.Add(setup);
        OtherFixtureRows(after: true);
        _setupPending = string.Join("\n", new[] { partPending, setupState.Kind == "pending" ? setupState.Text : null, zeroProblems.Count > 0 ? string.Join(" · ", zeroProblems) : null }.OfType<string>());
        if (selectOp is { } wanted && wanted < _job.Operations.Count && _job.Operations[wanted].Group is { } home)
        {
            _closedGroups.Remove(home); // a operação escolhida (ou que acabou de entrar no grupo) fica à vista
        }

        OtherOperationRows(after: false);
        int? headed = null;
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
                if (_job.SideZeros && (CamJobSides.SideOf(_job, _job.Operations[i]) ?? -1) is var at && at != headed)
                {
                    parent.Items.Add(SideHeader(at));
                    headed = at;
                }

                TreeViewItem item = OpNode(i, machine);
                parent.Items.Add(item);
                if (selectOp == i)
                {
                    select = item;
                }
            }
        }

        OtherOperationRows(after: true);
        ShowHeaders();
        Library.Update(ToolLibraryRows());
        if (select is not null)
        {
            Rows.SelectedItem = select;
        }

        // refazer a árvore não tira a lista de cima do lugar
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (ScrollOf(SetupTree) is { } view)
            {
                view.Offset = view.Offset.WithY(Math.Min(setupAt, Math.Max(0, view.Extent.Height - view.Viewport.Height)));
            }
        }, Avalonia.Threading.DispatcherPriority.Loaded);
        OpenSelectedOp();
    }

    private static ScrollViewer? ScrollOf(TreeView tree) => tree.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();

    /// <summary>O que cada operação tem na árvore, para acertar tempo, selo e avisos sem refazer tudo.</summary>
    private sealed record OpView(TreeViewItem Item, CamOpRow Row, TreeViewItem NotesItem, StackPanel Notes, TreeViewItem PathItem);

    private readonly Dictionary<int, OpView> _opViews = [];

    /// <summary>Linha da operação (<see cref="CamOpRow"/>); dentro dela, aberto só na escolhida: geometria, trajetória, bruto e avisos.</summary>
    private TreeViewItem OpNode(int i, MachineProfile? machine)
    {
        int index = i;
        CamOperationSpec spec = _job.Operations[i];
        Button eye = CamShell.PathEye(_pinnedPaths.Contains(i), SelectedOp() == i, () => TogglePath(index));
        _pathEyes[i] = eye;
        string name = spec.Label.Length > 0 ? spec.Label : CamJobInfo.KindName(spec);
        var row = new CamOpRow($"{i + 1} · {name}", ToolText(spec), OpIcon(spec), OpColor(i), spec.Enabled, eye, on =>
        {
            if (!_busy)
            {
                SetEnabled(index, on);
            }
        }, OpTip(i, machine));
        TreeViewItem item = UiKit.StateItem(row, new TreeTag("op", i));
        if (GeometryNode(i, spec) is { } geometry)
        {
            item.Items.Add(geometry);
        }

        TreeViewItem pathItem = Detail(PathRow(i));
        item.Items.Add(pathItem);
        DockPanel stock = CamTree.InfoRow("bruto", "Bruto:", "");
        AddStockChip(i, stock);
        item.Items.Add(Detail(stock));
        var notes = new StackPanel { Spacing = 2, Margin = new Avalonia.Thickness(0, 2, 12, 4) };
        TreeViewItem notesItem = Detail(notes);
        item.Items.Add(notesItem);
        _drag?.Attach(row.Handle, i);
        AttachRestMenu(row, i);
        _opViews[i] = new OpView(item, row, notesItem, notes, pathItem);
        row.SetUnapplied(PendingOp == i);
        return item;

        TreeViewItem Detail(Control content) => UiKit.StateItem(content, new TreeTag("geo", index));
    }

    /// <summary>Linha "Trajetória": refeita quando o bruto por operação termina, porque o desbaste de resto só sai depois dele.</summary>
    private DockPanel PathRow(int i) => CamTree.InfoRow("contorno-linha", "Trajetória:", !_job.Operations[i].Enabled ? "fora do programa"
        : WaitsStock(i) ? CamJobBuilder.WaitsFine(_build.Items[i]) ? "lendo a peça…" : "calculando o material…" : i < _build.Items.Count && _build.Items[i].Ok ? "gerada" : "não gerada");

    private string OpTip(int i, MachineProfile? machine)
    {
        CamOperationSpec spec = _job.Operations[i];
        (string Kind, string Text) st = TreeState(CamJobInfo.OpState(i < _build.Items.Count ? _build.Items[i] : null, spec, machine?.MaxSpindleRpm));
        string tip = CamJobInfo.OpTitle(i, spec) + "\n" + (WaitsStock(i) ? CamJobBuilder.WaitsFine(_build.Items[i]) ? "Lendo a peça na precisão do acabamento 3D" : "Calculando o material das operações anteriores"
            : OpIncomplete(i) && st.Kind == "ok" ? "Incompleta: falta preencher campo" : st.Text);
        return OpOrigin.Describe(spec.Origin) is { } origin ? tip + "\n" + origin.Text : tip;
    }

    /// <summary>"T2 (F5) Ø16"; "?" onde o campo está vazio.</summary>
    private static string ToolText(CamOperationSpec s) =>
        $"T{(CamJobInfo.Unknown(s, CamJobInfo.ToolNumberField) ? "?" : s.Tool.Number.ToString(CultureInfo.InvariantCulture))}"
        + (s.Tool.F is { } f ? $" (F{f})" : "")
        + $" Ø{(CamJobInfo.Unknown(s, CamJobInfo.DiameterField) ? "?" : s.Tool.Diameter.ToString("0.###", CultureInfo.InvariantCulture))}";

    /// <summary>
    /// Selo de cada operação e, na aberta, uma linha com a contagem (também quando o bruto por operação termina, sem refazer a árvore).
    /// Os textos ficam no console e no Validar; só com lembrete o selo é verde.
    /// </summary>
    private void ShowOpNotes()
    {
        MachineProfile? machine = MachineSource?.Invoke();
        foreach ((int i, OpView view) in _opViews)
        {
            if (i >= _job.Operations.Count)
            {
                continue;
            }

            List<CamWarning> mine = [.. _warnings.Where(w => w.Operations.Contains(i) && w.Level != CamWarningLevel.Ok)];
            view.Row.SetState(_job.Operations[i].Enabled, [.. mine.Where(w => w.Level <= CamWarningLevel.Check)
                .Select(w => new CamOpNote(w.Level <= CamWarningLevel.Grave ? "bad" : "pending", w.Text))]);
            FillOpCount(view.Notes, i, mine);
            view.NotesItem.IsVisible = mine.Count > 0;
            view.PathItem.Header = PathRow(i);
            view.Row.SetTip(OpTip(i, machine));
        }

        ShowFooter();
    }

    /// <summary>"1 para conferir · 2 lembretes": o clique mostra as linhas dela no console; se falta algo para gerar, leva ao campo.</summary>
    private void FillOpCount(StackPanel panel, int index, List<CamWarning> mine)
    {
        panel.Children.Clear();
        if (mine.Count == 0)
        {
            return;
        }

        string open = CamWarnings.Summary(mine);
        int reminders = CamWarnings.Count(mine, CamWarningLevel.Reminder);
        var line = new StackPanel { Orientation = Orientation.Horizontal };
        if (open.Length > 0)
        {
            line.Children.Add(new TextBlock
            {
                Text = open, FontSize = 11.5, FontWeight = FontWeight.SemiBold, Foreground = UiKit.Status(mine.Any(w => w.Level <= CamWarningLevel.Grave) ? "bad" : "pending").Fg,
            });
        }

        if (reminders > 0)
        {
            line.Children.Add(new TextBlock { Text = (open.Length > 0 ? " · " : "") + CamWarnings.ReminderCount(reminders), FontSize = 11.5, Foreground = CamColors.MutedBrush });
        }

        CamWarning? missing = mine.FirstOrDefault(w => w.Level == CamWarningLevel.Missing);
        var button = new Button
        {
            Content = line, Padding = new Avalonia.Thickness(0), MinHeight = 0, Background = Brushes.Transparent, BorderThickness = new Avalonia.Thickness(0),
            Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
        };
        Avalonia.Controls.ToolTip.SetTip(button, missing is null ? "Mostrar estas linhas em Avisos" : "Ir ao que falta");
        button.Click += (_, _) =>
        {
            if (missing is not null && Go(missing) is { } go)
            {
                go();
            }
            else
            {
                AvisosBox.Reveal(index);
            }
        };
        panel.Children.Add(button);
    }

    /// <summary>Só a operação escolhida fica aberta (ou todas, depois do Expandir); a geometria dela fica marcada em cima.</summary>
    private void OpenSelectedOp()
    {
        int? selected = SelectedOp();
        foreach ((int i, OpView view) in _opViews)
        {
            view.Item.IsExpanded = _allOpsOpen || i == selected;
        }

        if (selected is { } at && _opViews.TryGetValue(at, out OpView? chosen))
        {
            // a operação de cima fechou e as linhas subiram: a escolhida volta inteira à vista, com o nome dela
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                chosen.Item.BringIntoView();
                chosen.Row.BringIntoView();
            }, Avalonia.Threading.DispatcherPriority.Background);
        }

        ShowUsedGeometry();

        UpdateTreeButtons();
    }

    /// <summary>Linha da árvore em 240 px (comum com o torno: <see cref="CamShell.TreeRow"/>).</summary>
    private static Grid TreeRow(string title, (string Kind, string Text)? state, Control? lead, Control? right = null, string? tip = null) =>
        CamShell.TreeRow(title, state, lead, right, tip);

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
            string kind = error is not null && !WaitsStock(i) ? "bad" : OpIncomplete(i) || i >= _build.Items.Count || !_build.Items[i].Ok ? "pending" : "ok";
            items.Add(new CamTimelineItem(i, CamJobInfo.OpTitle(i, _job.Operations[i]), kind, known ? t : null));
        }

        foreach ((int id, CamGroupRow row) in _groupRows)
        {
            row.SetTime(CamTree.ShortTime(SumTime(GroupOps(id))));
        }

        TotalTime.Text = CamTree.ShortTime(SumTime(Enumerable.Range(0, _job.Operations.Count)));
        ShowFooter();
        Timeline.Show(items, SelectedOp());
    }

    /// <summary>Soma dos tempos das operações no programa; null = nenhuma com estimativa.</summary>
    private TimeSpan? SumTime(IEnumerable<int> ops)
    {
        List<TimeSpan> known = [.. ops.Where(i => _job.Operations[i].Enabled).Select(i => _opTimes.GetValueOrDefault(i)).OfType<TimeSpan>()];
        return known.Count == 0 ? null : TimeSpan.FromSeconds(known.Sum(t => t.TotalSeconds));
    }
}
