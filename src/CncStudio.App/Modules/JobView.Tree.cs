using System.Globalization;
using Avalonia.Controls;
using CncStudio.Core.Cam;
using CncStudio.Core.Setup;

namespace CncStudio.App.Modules;

/// <summary>CAM-ARVORE-01: árvore de operações da fresa (as peças são de <see cref="CamTree"/>, comuns com o torno).</summary>
public partial class JobView
{
    // só da tela: o que está aberto na árvore
    private bool _partOpen, _toolsOpen;

    /// <summary>Cor da operação na árvore e no 3D: é dela e não muda quando troca de lugar.</summary>
    private uint OpColor(int index) => CamColors.OperationColor(index < _job.Operations.Count ? _job.Operations[index].Color ?? index : index);

    private void InitTree()
    {
        TreeActions.Children.Add(CamTree.IconButton("refazer-tudo", "Recalcular trajetórias", () => Refresh(keep: true)));
        CamTree.SetIcon(UpButton, "subir", "Mover para cima");
        CamTree.SetIcon(DownButton, "descer", "Mover para baixo");
    }

    /// <summary>Máquina e material: valem para o trabalho todo.</summary>
    private void FillGlobalPills(MachineProfile? machine)
    {
        GlobalPills.Children.Clear();
        (string kind, string text) = CamJobInfo.MillMachineState(machine, _job.Dialect);
        GlobalPills.Children.Add(CamTree.Pill("maquina", "Máquina:", machine?.Name ?? "3 eixos (sem perfil)", kind == "ok" ? null : text, "Vale para todas as fixações."));
        // material ainda não existe no CAM: aparece sem valor suposto
        Border material = CamTree.Pill("material", "Material:", "não definido", null, "Em breve: o material entra numa próxima etapa.");
        material.Opacity = 0.7;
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
        if (SelectedOp() is { } i && i < _job.Operations.Count)
        {
            Snap();
            CamOperationGroups.RemoveOperation(_job, i);
            Reposition(p => p == i ? null : p > i ? p - 1 : p);
            Refresh(op: Math.Min(i, _job.Operations.Count - 1));
        }
    }

    private void MoveSelected(int delta)
    {
        if (SelectedOp() is { } i)
        {
            Reorder(() => CamOperationGroups.Step(_job, i, delta), i);
        }
    }

    /// <summary>Faz uma mudança de lugar do Core com Desfazer; a operação <paramref name="op"/> continua escolhida.</summary>
    private void Reorder(Func<IReadOnlyList<int>?> move, int? op)
    {
        bool could = _undo.CanUndo;
        Snap();
        if (move() is not { } order)
        {
            _undo.Undo(_job, out _); // nada mudou: não deixa um Desfazer vazio
            UndoButton.IsEnabled = could;
            return;
        }

        List<int> list = [.. order];
        Reposition(p => list.IndexOf(p));
        Refresh(op: op is { } o ? list.IndexOf(o) : null);
    }

    /// <summary>Leva junto o que a tela guarda por posição da operação (olhos acesos e geometria aberta).</summary>
    private void Reposition(Func<int, int?> to)
    {
        _pinnedPaths = [.. _pinnedPaths.Select(to).OfType<int>()];
        int[] open = [.. _geoExpanded.Select(to).OfType<int>()];
        _geoExpanded.Clear();
        _geoExpanded.UnionWith(open);
    }

    // ---------------------------------------------------------------- árvore

    private void BuildTree(int? selectOp, int? selectContour)
    {
        _timeLabels.Clear();
        _pathEyes.Clear();
        _geoRows.Clear();
        _stockChips.Clear();
        _hoverGeometry = null; // as linhas antigas somem: o mouse não está mais sobre nenhuma
        Tree.Items.Clear();
        TreeViewItem? select = null;
        MachineProfile? machine = MachineSource?.Invoke();
        FillGlobalPills(machine);

        // UX-04f: peça e bruto têm um estado só (o motivo diz o que falta); os contornos continuam dentro da peça
        (string Kind, string Text) partState = PartStockState();
        string? partPending = partState.Kind == "ok" ? null : partState.Text;
        bool hasPart = CamJobInfo.HasPart(_job);
        TreeViewItem part = UiKit.StateItem(CamTree.InfoRow("peca", "Peça:", PartText(), hasPart ? null : partPending), new TreeTag("part", 0));
        for (int i = 0; i < _job.Contours.Count; i++)
        {
            TreeViewItem c = UiKit.StateItem(CamTree.InfoRow("contorno", CamJobInfo.ContourTitle(_job.Contours[i], i), ""), new TreeTag("contour", i));
            part.Items.Add(c);
            if (selectContour == i)
            {
                select = c;
            }
        }

        part.IsExpanded = _partOpen;
        part.Expanded += (_, _) => _partOpen = true;
        part.Collapsed += (_, _) => _partOpen = false;
        Tree.Items.Add(part);

        IReadOnlyList<string> lines = CamJobInfo.ToolLines(_job);
        TreeViewItem tools = UiKit.StateItem(CamTree.InfoRow("ferramentas", "Ferramentas:", lines.Count == 0 ? "nenhuma" : lines.Count.ToString(CultureInfo.InvariantCulture)));
        foreach (string line in lines)
        {
            tools.Items.Add(UiKit.StateItem(CamTree.InfoRow("ferramentas", line, "")));
        }

        tools.IsExpanded = _toolsOpen;
        tools.Expanded += (_, _) => _toolsOpen = true;
        tools.Collapsed += (_, _) => _toolsOpen = false;
        Tree.Items.Add(tools);

        // Fixação 1: o trabalho tem uma fixação e um zero só (Core); dentro, o bruto, a origem e as operações
        string fixtureName = _job.Fixture is { } fx ? JobFixture.NameOf(fx.Kind) ?? fx.Kind : "não definida";
        IReadOnlyList<string> zeroProblems = CamJobZero.Problems(_job);
        // UX-04g: número ou G5x vazio ou inválido deixa a fixação pendente, com o motivo
        IReadOnlyList<string> programProblems = CamJobProgram.Problems(_job);
        (string Kind, string Text) setupState = programProblems.Count > 0 ? ("pending", string.Join(" · ", programProblems)) : CamJobInfo.FixtureState(_job.Fixture);
        DockPanel setupRow = CamTree.InfoRow("fixacao", $"Fixação 1 · {CamJobInfo.WorkOffsetName(_job)} · {fixtureName}", "", setupState.Kind == "pending" ? setupState.Text : null, setupState.Kind == "pending" ? null : setupState.Text);
        setupRow.Children.OfType<TextBlock>().First().FontWeight = Avalonia.Media.FontWeight.SemiBold;
        TreeViewItem setup = UiKit.StateItem(setupRow, new TreeTag("fixture", 0));
        setup.Items.Add(UiKit.StateItem(CamTree.InfoRow("bruto", "Bruto:", StockText(), hasPart ? partPending : null, "Clique para abrir na Preparação."), new TreeTag("stock", 0)));
        setup.Items.Add(UiKit.StateItem(CamTree.InfoRow("zero", "Origem:", CamJobInfo.OriginTitle(_job).Replace("Origem ", "", StringComparison.Ordinal),
            zeroProblems.Count > 0 ? string.Join(" · ", zeroProblems) : null, "Clique para abrir na Preparação."), new TreeTag("zero", 0)));
        for (int i = 0; i < _job.Operations.Count; i++)
        {
            TreeViewItem item = OpNode(i, machine);
            setup.Items.Add(item);
            if (selectOp == i)
            {
                select = item;
            }
        }

        Tree.Items.Add(setup);
        Library.Update(ToolLibraryRows());
        if (select is not null)
        {
            Tree.SelectedItem = select;
        }
    }

    /// <summary>
    /// Linha da operação: caixa (no programa ou fora), selo ✓ (pronta) ou ! (incompleta: campo vazio ou inválido, ou erro ao gerar),
    /// ícone, título e olho (só mostra ou esconde a trajetória, CAM-VISTA3D-01). O motivo fica na dica.
    /// </summary>
    private TreeViewItem OpNode(int i, MachineProfile? machine)
    {
        int index = i;
        CamOperationSpec spec = _job.Operations[i];
        (string Kind, string Text) st = TreeState(CamJobInfo.OpState(i < _build.Items.Count ? _build.Items[i] : null, spec, machine?.MaxSpindleRpm));
        bool incomplete = OpIncomplete(i);
        (string mark, string kind) = !spec.Enabled ? ("–", "neutral") : incomplete ? ("!", "pending") : st.Kind == "ok" ? ("✓", "ok") : ("!", "pending");
        Border badge = CamShell.Badge(mark, kind);
        Button eye = CamShell.PathEye(_pinnedPaths.Contains(i), SelectedOp() == i, () => TogglePath(index));
        _pathEyes[i] = eye;
        var lead = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 6 };
        lead.Children.Add(CamShell.ProgramCheck(spec.Enabled, on =>
        {
            if (!_busy)
            {
                SetEnabled(index, on);
            }
        }));
        lead.Children.Add(badge);
        lead.Children.Add(UiKit.Icon(OpIcon(spec), CamColors.Muted, 15));
        string tip = CamJobInfo.OpTitle(i, spec) + "\n" + (incomplete && st.Kind == "ok" ? "Incompleta: falta preencher campo" : st.Text);
        if (OpOrigin.Describe(spec.Origin) is { } origin)
        {
            tip += "\n" + origin.Text;
        }

        Grid row = TreeRow(CamJobInfo.OpTitle(i, spec), ("neutral", " "), lead, eye, tip);
        KeepTimeLabel(i, row);
        AddStockChip(i, row);
        row.Opacity = spec.Enabled ? 1 : 0.55;
        TreeViewItem opItem = UiKit.StateItem(row, new TreeTag("op", i));
        if (GeometryNode(i, spec) is { } geometry)
        {
            opItem.Items.Add(geometry);
        }

        return opItem;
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
            if (_timeLabels.TryGetValue(i, out TextBlock? label))
            {
                label.Text = !_job.Operations[i].Enabled ? "desligada" : known ? CamOpTimes.Text(t) + (t is null ? "" : " estimado") : "";
            }

            if (!_job.Operations[i].Enabled)
            {
                continue;
            }

            string? error = i < _build.Items.Count ? _build.Items[i].Error : null;
            string kind = error is not null ? "bad" : OpIncomplete(i) || i >= _build.Items.Count || !_build.Items[i].Ok ? "pending" : "ok";
            items.Add(new CamTimelineItem(i, CamJobInfo.OpTitle(i, _job.Operations[i]), kind, known ? t : null));
        }

        TotalTime.Text = CamTree.ShortTime(SumTime(Enumerable.Range(0, _job.Operations.Count)));
        Timeline.Show(items, SelectedOp());
    }

    /// <summary>Soma dos tempos das operações no programa; null = nenhuma com estimativa.</summary>
    private TimeSpan? SumTime(IEnumerable<int> ops)
    {
        List<TimeSpan> known = [.. ops.Where(i => _job.Operations[i].Enabled).Select(i => _opTimes.GetValueOrDefault(i)).OfType<TimeSpan>()];
        return known.Count == 0 ? null : TimeSpan.FromSeconds(known.Sum(t => t.TotalSeconds));
    }

    /// <summary>Segunda linha (pequena) da operação na árvore, onde vai o tempo estimado.</summary>
    private void KeepTimeLabel(int index, Grid row)
    {
        if (row.Children.OfType<TextBlock>().FirstOrDefault(t => Grid.GetRow(t) == 1) is { } label)
        {
            label.Foreground = CamColors.MutedBrush;
            _timeLabels[index] = label;
        }
    }
}
