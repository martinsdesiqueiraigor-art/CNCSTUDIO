using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CncStudio.App.Graphics;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;

namespace CncStudio.App.Modules;

/// <summary>
/// CAM-GEOM-01: as faces e arestas da peça na árvore, ligadas ao 3D. O mouse acende a mesma geometria dos dois lados (branco); o clique
/// escolhe (laranja), Ctrl soma ou tira, Esc limpa. O painel direito mostra as alturas e as operações que a escolha permite. A escolha é
/// só da tela: não vai para o arquivo.
/// </summary>
public partial class JobView
{
    /// <summary>Faces e arestas da peça com nome e Z; null enquanto a peça não foi lida.</summary>
    private PartGeometryList? _partList;

    /// <summary>Grupos abertos da peça (só tela).</summary>
    private readonly HashSet<string> _openSections = [RegionSection];

    private readonly Dictionary<string, (TreeViewItem Item, Action Fill)> _sections = [];
    private readonly Dictionary<TreeViewItem, (CamGeoRow Row, IReadOnlyList<PartItem> Items)> _pickRows = [];
    private IReadOnlyList<PartItem> _hovered = [];

    /// <summary>Linhas por grupo na árvore; a peça com mais que isso continua inteira no 3D.</summary>
    private const int MostRows = 200;

    private const string ContourSection = "contornos";

    private void InitPartTree()
    {
        Scene3D.SceneHovered += OnPartHovered;
        InitInspect();
        SetupTree.AddHandler(PointerPressedEvent, OnTreePressed, RoutingStrategies.Tunnel);
        TopLevel? top = null;
        AttachedToVisualTree += (_, _) =>
        {
            top = TopLevel.GetTopLevel(this);
            top?.AddHandler(KeyDownEvent, OnEscape);
        };
        DetachedFromVisualTree += (_, _) =>
        {
            top?.RemoveHandler(KeyDownEvent, OnEscape);
            top = null;
        };
    }

    // ---------------------------------------------------------------- árvore

    /// <summary>Dentro de "Peça:": com a peça 3D, faces, arestas e os contornos do trabalho em grupos; só com desenho, os contornos direto.</summary>
    private void FillPartNode(TreeViewItem part)
    {
        _sections.Clear();
        _pickRows.Clear();
        _contourRows.Clear();
        _hovered = [];
        if (_job.PartStep is null)
        {
            FillContours(part);
            return;
        }

        if (_partList is { } list)
        {
            if (_partFeatures is { } features)
            {
                FillRegions(part, list, features);
            }

            AddSection(part, "faces", "Faces", Count(list, PartGroup.FloorsAndTops, PartGroup.HolesAndBosses, PartGroup.CurvesAndChamfers, PartGroup.Walls),
                node => FillGroups(node, list, PartGroup.FloorsAndTops, PartGroup.HolesAndBosses, PartGroup.CurvesAndChamfers, PartGroup.Walls));
            AddSection(part, "arestas", "Arestas", Count(list, PartGroup.ClosedEdges, PartGroup.OpenEdges),
                node => FillGroups(node, list, PartGroup.ClosedEdges, PartGroup.OpenEdges));
        }
        else
        {
            part.Items.Add(UiKit.StateItem(CamTree.InfoRow("peca", _partMesh is not null || _partReading ? "Lendo faces e arestas…" : "Faces e arestas: mostre a peça no 3D", "")));
        }

        AddSection(part, ContourSection, "Contornos do trabalho", _job.Contours.Count, FillContours);
    }

    private static int Count(PartGeometryList list, params PartGroup[] groups) => groups.Sum(list.CountOf);

    private void FillGroups(TreeViewItem node, PartGeometryList list, params PartGroup[] groups)
    {
        foreach (PartGroup g in groups)
        {
            AddSection(node, g.ToString(), PartGeometryList.GroupName(g), list.CountOf(g), group => FillRows(group, list.RowsOf(g)));
        }
    }

    private void FillRows(TreeViewItem group, IReadOnlyList<PartRow> rows)
    {
        foreach (PartRow r in rows.Take(MostRows))
        {
            TreeViewItem item = PickRow(r.Name, r.ZText, r.Items);
            group.Items.Add(item);
            if (r.Items.Count > 1)
            {
                Fold(item, RowKey(r), () =>
                {
                    foreach (PartItem one in r.Items.Take(MostRows))
                    {
                        item.Items.Add(PickRow(one.Name, one.Place, [one]));
                    }
                });
            }
        }

        if (rows.Count > MostRows)
        {
            group.Items.Add(UiKit.StateItem(CamTree.InfoRow("peca", $"Mais {rows.Count - MostRows}: clique na peça", "")));
        }
    }

    private static string RowKey(PartRow r) => $"{r.Group}/{r.Name}/{r.ZText}";

    private TreeViewItem PickRow(string name, string right, IReadOnlyList<PartItem> items)
    {
        var row = new CamGeoRow(name, right);
        TreeViewItem item = UiKit.StateItem(row, new TreeTag("pick", 0));
        _pickRows[item] = (row, items);
        row.PointerEntered += (_, _) => HoverPick(items);
        row.PointerExited += (_, _) => HoverPick([]);
        StyleRow(item);
        return item;
    }

    /// <summary>Contornos do trabalho; na peça 3D cada um diz as operações que o usam.</summary>
    private void FillContours(TreeViewItem node)
    {
        for (int i = 0; i < _job.Contours.Count; i++)
        {
            int index = i;
            DockPanel row = CamTree.InfoRow("contorno", CamJobInfo.ContourTitle(_job.Contours[i], i), "");
            string used = string.Join(", ", _job.Operations.Index().Where(o => CamJobFromGeometry.UsesContour(o.Item, index)).Select(o => o.Index + 1));
            if (_job.PartStep is not null && used.Length > 0)
            {
                var text = new TextBlock { Text = "op. " + used, FontSize = 11, Foreground = CamColors.MutedBrush, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center, Margin = new Thickness(6, 0, 8, 0) };
                DockPanel.SetDock(text, Dock.Right);
                row.Children.Insert(0, text);
            }

            TreeViewItem item = UiKit.StateItem(row, new TreeTag("contour", i));
            _contourRows[i] = item;
            StyleContourRow(i);
            node.Items.Add(item);
        }
    }

    /// <summary>Linha do contorno; abre o grupo dele por dentro se ainda não foi montado.</summary>
    private TreeViewItem? ContourItem(int index)
    {
        if (_sections.TryGetValue(ContourSection, out (TreeViewItem Item, Action Fill) section))
        {
            section.Fill();
        }

        return Rows.Items.FirstOrDefault(x => x.Tag is TreeTag { Kind: "contour" } t && t.Index == index)
            ?? section.Item?.Items.OfType<TreeViewItem>().FirstOrDefault(x => x.Tag is TreeTag { Kind: "contour" } t && t.Index == index);
    }

    private void AddSection(TreeViewItem parent, string key, string title, int count, Action<TreeViewItem> fill)
    {
        if (count == 0)
        {
            return;
        }

        TreeViewItem item = UiKit.StateItem(CamTree.CountRow(title, count), new TreeTag("section", 0));
        parent.Items.Add(item);
        Fold(item, key, () => fill(item));
    }

    /// <summary>Item que abre e fecha e só monta o que tem dentro quando é aberto (peça grande tem milhares de faces).</summary>
    private void Fold(TreeViewItem item, string key, Action fill)
    {
        bool filled = false;
        void Fill()
        {
            if (!filled)
            {
                filled = true;
                item.Items.Clear();
                fill();
            }
        }

        _sections[key] = (item, Fill);
        bool open = _openSections.Contains(key);
        if (open)
        {
            Fill();
        }
        else
        {
            item.Items.Add(new TreeViewItem()); // só para mostrar a seta de abrir
        }

        item.IsExpanded = open;
        item.Expanded += (_, e) =>
        {
            if (ReferenceEquals(e.Source, item))
            {
                _openSections.Add(key);
                Fill();
            }
        };
        item.Collapsed += (_, e) =>
        {
            if (ReferenceEquals(e.Source, item))
            {
                _openSections.Remove(key);
            }
        };
    }

    private void Open(string key)
    {
        if (_sections.TryGetValue(key, out (TreeViewItem Item, Action Fill) section))
        {
            _openSections.Add(key);
            section.Fill();
            section.Item.IsExpanded = true;
        }
    }

    /// <summary>Abre os grupos até a linha da geometria e a traz para a vista: a linha das iguais, se todas estão escolhidas, ou a própria.</summary>
    private TreeViewItem? Reveal(PartItem item)
    {
        if (_partList is not { } list || list.RowsOf(item.Group).FirstOrDefault(r => r.Items.Contains(item)) is not { } row)
        {
            return null;
        }

        _partOpen = true;
        if (SetupTree.Items.Count > 0 && SetupTree.Items[0] is TreeViewItem part)
        {
            part.IsExpanded = true;
        }

        if (RevealRegion() is { } region)
        {
            Dispatcher.UIThread.Post(() => region.BringIntoView(), DispatcherPriority.Background);
            return region;
        }

        Open(item.Kind == GeoKind.Face ? "faces" : "arestas");
        Open(item.Group.ToString());
        bool whole = row.Items.All(IsChosen) || (_used.Contains(item) && row.Items.All(_used.Contains));
        if (!whole)
        {
            Open(RowKey(row));
        }

        TreeViewItem? found = _pickRows.Where(p => !IsRegionRow(p.Key)).FirstOrDefault(p => whole ? p.Value.Items.Count == row.Items.Count && p.Value.Items[0] == row.Items[0] : p.Value.Items.Count == 1 && p.Value.Items[0] == item).Key;
        found ??= _sections.TryGetValue(item.Group.ToString(), out (TreeViewItem Item, Action Fill) section) ? section.Item : null; // linha além do limite
        if (found is not null)
        {
            Dispatcher.UIThread.Post(() => found.BringIntoView(), DispatcherPriority.Background);
        }

        return found;
    }

    // ---------------------------------------------------------------- escolha

    private PartItem? ItemOf(MeshFace? face, MeshEdge? edge) =>
        _partList is not { } list ? null : face is not null ? list.Item(face) : edge is not null ? list.Item(edge) : null;

    private bool IsChosen(PartItem i) => (i.Kind == GeoKind.Face ? _partSelection : _partEdges).Contains(i.Id);

    private IReadOnlyList<PartItem> Chosen() =>
        _partList is not { } list ? [] : [.. SelectedFaces().Select(list.Item), .. SelectedEdges().Select(list.Item)];

    private PartItem? FirstChosen() => Chosen().FirstOrDefault();

    /// <summary>O painel direito é o da escolha: a linha marcada na árvore é uma geometria da peça (ou o grupo dela, na peça muito grande).</summary>
    private bool ShowsChoice => HasSelection && Rows.SelectedItem?.Tag is TreeTag { Kind: "pick" or "section" };

    /// <summary>Clique numa linha de geometria: escolhe; com Ctrl, soma ou tira. A seta de abrir continua com a árvore.</summary>
    private void OnTreePressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(SetupTree).Properties.IsLeftButtonPressed || e.Source is not Visual source || source.FindAncestorOfType<ToggleButton>(includeSelf: true) is not null
            || source.FindAncestorOfType<TreeViewItem>(includeSelf: true) is not { } item)
        {
            return;
        }

        if (_limitPick is not null && item.Tag is TreeTag { Kind: "section" })
        {
            e.Handled = true; // escolhendo o limite: o grupo só abre e fecha
            item.IsExpanded = !item.IsExpanded;
            return;
        }

        if (!_pickRows.TryGetValue(item, out (CamGeoRow Row, IReadOnlyList<PartItem> Items) row))
        {
            return;
        }

        e.Handled = true;
        if (_limitPick is not null)
        {
            PickLimit(row.Items);
            return;
        }

        item.Focus();
        if (row.Items is [{ } one] && _partFeatures is { } features)
        {
            MeshFace? face = one.Kind == GeoKind.Face ? features.Faces[one.Id] : null;
            MeshEdge? edge = one.Kind == GeoKind.Edge ? features.Edges[one.Id] : null;
            if (Measure(face, edge, face?.Center ?? edge!.Points[0], e.KeyModifiers.HasFlag(KeyModifiers.Shift)))
            {
                return;
            }
        }

        bool add = e.KeyModifiers.HasFlag(KeyModifiers.Control), region = IsRegionRow(item);
        if (!AskFirst(() => Choose(row.Items, add, region)))
        {
            Choose(row.Items, add, region);
        }
    }

    private void Choose(IReadOnlyList<PartItem> items, bool add, bool region = false)
    {
        int? whole = region ? RegionOfRow(items) : null;
        bool remove = add && (whole is { } r ? _pickedRegions.Contains(r) : items.All(IsChosen));
        if (!add)
        {
            ClearFaces();
            _partEdges.Clear();
        }

        if (whole is { } at)
        {
            SetRegion(at, !remove);
        }

        foreach (PartItem i in whole is null ? items : [])
        {
            HashSet<int> set = i.Kind == GeoKind.Face ? _partSelection : _partEdges;
            if (remove)
            {
                set.Remove(i.Id);
            }
            else
            {
                set.Add(i.Id);
            }
        }

        ShowRowOf(whole);
        ChoiceChanged(items[0], fromPart: false);
    }

    /// <summary>A seta do teclado levou a árvore a uma linha de geometria: ela vira a escolha.</summary>
    private void ChooseSelectedRow()
    {
        if (Rows.SelectedItem is { } item && _pickRows.TryGetValue(item, out (CamGeoRow Row, IReadOnlyList<PartItem> Items) row) && !IsRowChosen(item, row.Items))
        {
            ClearFaces();
            _partEdges.Clear();
            foreach (PartItem i in row.Items)
            {
                (i.Kind == GeoKind.Face ? _partSelection : _partEdges).Add(i.Id);
            }

            int? region = IsRegionRow(item) ? RegionOfRow(row.Items) : null;
            if (region is { } at)
            {
                SetRegion(at, true);
            }

            ShowRowOf(region);
            StyleRows();
        }
    }

    /// <summary>
    /// A escolha mudou: marca as linhas, pinta a peça e mostra o painel dela. Clique na peça com uma operação do 3D aberta deixa a operação no
    /// painel, para Trocar seleção e + Adicionar.
    /// </summary>
    private void ChoiceChanged(PartItem? last, bool fromPart)
    {
        // com mudança à espera, escolher na peça nunca tira a operação do painel
        bool keepOp = Pending || fromPart && SelectedOp() is { } op && op < _job.Operations.Count && _job.Operations[op] is { Geometry: not null, Kind: not JobOpKind.Rough3D } or { Kind: JobOpKind.Finish3D };
        if (!keepOp && _partList is not null)
        {
            TreeViewItem? row = last is not null && IsChosen(last) ? Reveal(last) : FirstChosen() is { } other ? Reveal(other) : null;
            if (row is not null || ShowsPick)
            {
                _validarOpen = false;
                _holePanelOpen = false;
                CloseRest();
                ForgetLeftoverJump();
                _busy = true;
                Rows.SelectedItem = row;
                _busy = false;
                AvisosBox.Select(SelectedOp());
            }
        }

        StyleRows();
        ShowSelectedPath();
        if (View3DButton.IsChecked != true)
        {
            ShowPartInScene();
        }

        BuildProps();
        UpdatePreview();
        UpdatePalette();
    }

    private bool ShowsPick => Rows.SelectedItem?.Tag is TreeTag { Kind: "pick" };

    private void OnEscape(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || e.Handled || !IsEffectivelyVisible || !(HasSelection || _limitPick is not null || _measured is not null) || e.Source is TextBox)
        {
            return;
        }

        e.Handled = true;
        if (_limitPick is not null)
        {
            CancelLimitPick();
            return;
        }

        if (_measured is not null)
        {
            ClearMeasure(); // o primeiro Esc apaga só a medida
            return;
        }

        ClearPartChoice();
    }

    private void StyleRows()
    {
        foreach (TreeViewItem item in _pickRows.Keys)
        {
            StyleRow(item);
        }
    }

    private void StyleRow(TreeViewItem item)
    {
        (CamGeoRow row, IReadOnlyList<PartItem> items) = _pickRows[item];
        bool chosen = IsRowChosen(item, items), hovered = _hovered.Count > 0 && items.All(_hovered.Contains), used = _used.Count > 0 && items.All(_used.Contains);
        row.Show(chosen, hovered, used ? _usedBy + 1 : null);
        StyleRegionRow(item, row, chosen, hovered);
        item.Background = hovered ? CamColors.SelectBgBrush : chosen ? CamColors.AccentBgBrush : used ? CamColors.SelectBgBrush : Brushes.Transparent;
        item.BorderBrush = hovered ? CamColors.HoverBrush : chosen ? CamColors.AccentBrush : used ? CamColors.SelectBrush : Brushes.Transparent;
    }

    // ---------------------------------------------------------------- geometria da operação escolhida (CAM-TELA-01)

    /// <summary>Faces, arestas e contornos que a operação escolhida usa: azuis na parte de cima, com o número dela.</summary>
    private readonly HashSet<PartItem> _used = [];
    private readonly HashSet<int> _usedContours = [];
    private readonly Dictionary<int, TreeViewItem> _contourRows = [];
    private int? _usedBy;

    /// <summary>Acerta as linhas azuis; se a operação escolhida é outra e a peça está aberta, abre o grupo da primeira geometria e a traz para a vista.</summary>
    private void ShowUsedGeometry()
    {
        int? op = SelectedOp() is { } i && i < _job.Operations.Count ? i : null;
        bool other = op != _usedBy;
        _usedBy = op;
        _used.Clear();
        _usedContours.Clear();
        if (op is { } at)
        {
            CamOperationSpec spec = _job.Operations[at];
            if (spec.Geometry is { } geo && _partFeatures is { } features && _partList is { } list)
            {
                (IReadOnlyList<MeshFace> faces, IReadOnlyList<MeshEdge> edges, _) = JobGeometry.Resolve(features, geo);
                _used.UnionWith([.. faces.Select(list.Item), .. edges.Select(list.Item)]);
            }

            _usedContours.UnionWith(Enumerable.Range(0, _job.Contours.Count).Where(c => CamJobFromGeometry.UsesContour(spec, c)));
        }

        StyleRows();
        foreach (int c in _contourRows.Keys)
        {
            StyleContourRow(c);
        }

        if (!other || !_partOpen || !_split.IsOpen)
        {
            return;
        }

        if (_used.Count > 0)
        {
            Reveal(_used.First());
        }
        else if (_usedContours.Count > 0 && ContourItem(_usedContours.Min()) is { } row)
        {
            Open(ContourSection);
            Dispatcher.UIThread.Post(() => row.BringIntoView(), DispatcherPriority.Background);
        }
    }

    private void StyleContourRow(int index)
    {
        bool used = _usedContours.Contains(index);
        _contourRows[index].Background = used ? CamColors.SelectBgBrush : Brushes.Transparent;
        _contourRows[index].BorderBrush = used ? CamColors.SelectBrush : Brushes.Transparent;
    }

    // ---------------------------------------------------------------- mouse

    private void OnPartHovered(object? sender, SceneClickEventArgs? e)
    {
        if (e is null || _partFeatures is not { } features)
        {
            HoverPick([]);
            return;
        }

        (MeshFace? face, MeshEdge? edge) = features.Pick(e.Origin, e.Direction, e.Tolerance);
        HoverPick(ItemOf(face, edge) is { } item && (_limitPick is null || edge is not null) ? [item] : [], e.Screen);
    }

    /// <summary>Acende a geometria em branco na peça e na árvore. <paramref name="mouse"/> = onde está o mouse no 3D (null = veio da árvore).</summary>
    private void HoverPick(IReadOnlyList<PartItem> items, Point? mouse = null)
    {
        if (items.SequenceEqual(_hovered))
        {
            if (mouse is { } at && items.Count > 0)
            {
                Scene3D.MoveHoverLabel(at);
            }

            return;
        }

        _hovered = items;
        StyleRows();
        if (items.Count == 0 || _partFeatures is not { } features)
        {
            Scene3D.SetHover([], []);
            return;
        }

        PartItem first = items[0];
        string label = (items.Count > 1 ? $"{items.Count} × " : "") + first.Title;
        Scene3D.SetHover([.. items.Where(i => i.Kind == GeoKind.Face).SelectMany(i => features.Faces[i.Id].Triangles)],
            items.Where(i => i.Kind == GeoKind.Edge).Select(i => features.Edges[i.Id].Points), label, mouse, new Point3(first.X, first.Y, first.TopZ));
    }

    // ---------------------------------------------------------------- painel

    /// <summary>Painel da escolha: alturas lidas da malha e as operações que ela permite.</summary>
    private void ChoiceProps()
    {
        IReadOnlyList<PartItem> chosen = Chosen();
        PartItem first = chosen[0];
        bool same = chosen.All(i => i.Name == first.Name);
        int faces = chosen.Count(i => i.Kind == GeoKind.Face), edges = chosen.Count - faces;
        string Many(int n, string one, string more) => n == 0 ? "" : n == 1 ? "1 " + one : $"{n} {more}";
        string title = same ? (chosen.Count > 1 ? $"{chosen.Count} × " : "") + first.Name
            : string.Join(" e ", new[] { Many(faces, "face", "faces"), Many(edges, "aresta", "arestas") }.Where(t => t.Length > 0));
        PropsPanel.Children.Add(new TextBlock { Text = "Geometria", FontSize = 18, FontWeight = FontWeight.Bold });
        if (!RegionTitle())
        {
            PropsPanel.Children.Add(new TextBlock { Text = title, Opacity = 0.75, TextWrapping = TextWrapping.Wrap, FontSize = 12 });
        }

        if (chosen.All(i => i.Side) && chosen.Select(i => PartGeometryList.Number(i.CenterZ)).Distinct().Count() == 1)
        {
            Fact("Z do centro", first.CenterZ);
        }

        Fact("Z de cima", chosen.Max(i => i.TopZ));
        Fact("Z de baixo", chosen.Min(i => i.BottomZ));
        if (same && first.Diameter > 0)
        {
            Fact("Diâmetro", first.Diameter);
        }

        PropsPanel.Children.Add(Caps("CRIAR OPERAÇÃO COM ESTA ESCOLHA"));
        ChoiceOperations();
        PropsPanel.Children.Add(Caps("ESCOLHA"));
        PropsPanel.Children.Add(Note("Clique troca a escolha. Na peça, o clique escolhe a região e outro clique no mesmo lugar, só a face. Ctrl + clique soma ou tira. Esc limpa."));
        PropsPanel.Children.Add(Note("Medidas lidas da malha: confira no desenho."));

        void Fact(string name, double value)
        {
            var row = new DockPanel { MinHeight = 22 };
            var number = new TextBlock { Text = PartGeometryList.Number(value) + " mm", FontSize = 12, FontWeight = FontWeight.SemiBold };
            DockPanel.SetDock(number, Dock.Right);
            row.Children.Add(number);
            row.Children.Add(new TextBlock { Text = name, FontSize = 12, Foreground = CamColors.MutedBrush });
            PropsPanel.Children.Add(row);
        }
    }

    private static readonly JobFaceItem[] EdgeOperations =
    [
        new("contorno-fora", "Contorno por fora", JobOpKind.Contour, ContourSide.Outside),
        new("contorno-dentro", "Contorno por dentro", JobOpKind.Contour, ContourSide.Inside),
        new("contorno-linha", "Contorno sobre a linha", JobOpKind.Contour, ContourSide.OnLine),
    ];

    /// <summary>Um botão por operação do tipo da escolha (as do menu da face); a que não serve fica apagada, com o motivo escrito embaixo.</summary>
    private void ChoiceOperations()
    {
        MeshFeatures features = _partFeatures!;
        IReadOnlyList<MeshFace> faces = SelectedFaces();
        IReadOnlyList<MeshEdge> edges = SelectedEdges();
        List<JobFaceItem> items = faces.SelectMany(f => FaceMenuRules.ForJob(features, f, PartTopZ).Items).Concat(edges.Count > 0 ? EdgeOperations : [])
            .DistinctBy(i => i.Id).ToList();
        var reasons = new List<string>();
        foreach (JobFaceItem item in items)
        {
            string? why = CamJobFromGeometry.Unavailable(item.Kind, features, faces, edges, PartTopZ, item.Side);
            Button button = Choice(item.Label, false, why is null ? () => AddFrom(item, SelectedFaces(), SelectedEdges()) : null, why);
            button.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch;
            button.Margin = new Thickness(0, 0, 0, 4);
            PropsPanel.Children.Add(button);
            if (why is not null)
            {
                reasons.Add($"{item.Label} não serve: {CamWarning.LowerFirst(why)}");
            }
        }

        foreach (string r in reasons)
        {
            PropsPanel.Children.Add(Note(r));
        }

        if (items.Exists(i => i.Kind == JobOpKind.Finish3D))
        {
            PropsPanel.Children.Add(Note("O Acabamento 3D corta só nas faces escolhidas. Para desbastar, use Desbaste 3D em Operações."));
        }
    }
}
