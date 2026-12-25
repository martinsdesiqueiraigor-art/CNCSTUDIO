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
using CncStudio.Core.Rendering;
using CncStudio.Core.Scene;

namespace CncStudio.App.Modules;

/// <summary>
/// CAM-GEOM-01: geometrias da peça de torno na árvore, ligadas ao 3D e ao Perfil. Sem operação escolhida, o clique escolhe a geometria (Ctrl soma,
/// Esc limpa); com uma operação escolhida, o clique preenche os campos dela. A escolha é só da tela: não vai para o arquivo.
/// </summary>
public partial class LatheJobView
{
    /// <summary>Malha do arquivo 3D já na posição do torno; null = a peça do 3D é o perfil girado.</summary>
    private TriangleMesh? _placedMesh;
    private LatheGeometryList _geo = LatheGeometryList.Empty;
    private (LatheProfile?, LatheProfile?, LatheProfile?, TriangleMesh?) _geoFrom;

    /// <summary>Chaves das geometrias escolhidas, na ordem do clique.</summary>
    private readonly List<string> _chosen = [];
    private LatheGeoItem? _hovered;
    private readonly HashSet<LatheGeoGroup> _closedSections = [];
    private readonly Dictionary<string, (TreeViewItem Item, CamGeoRow Row)> _geoRows = [];

    private void InitGeometry()
    {
        Preview.GeometryClicked += (_, hit) => OnGeometryClicked(_geo.PickOf(hit.Item), hit.Keys);
        Preview.GeometryHovered += (_, item) => Hover(item);
        Scene3D.SceneClicked += (_, e) => OnGeometryClicked(_geo.Pick(e.Origin, e.Direction),
            (e.Additive ? KeyModifiers.Control : KeyModifiers.None) | (e.Shift ? KeyModifiers.Shift : KeyModifiers.None));
        Scene3D.SceneHovered += (_, e) => Hover(e is null ? null : _geo.Pick(e.Origin, e.Direction)?.Item, e?.Screen);
        InitInspect();
        SetupTree.AddHandler(PointerPressedEvent, OnGeometryRowPressed, RoutingStrategies.Tunnel);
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

    /// <summary>Refaz a lista só quando o perfil ou a malha mudou.</summary>
    private void UpdateGeometry()
    {
        var from = (_job.Profile, _job.Bore, _job.FaceProfile, _placedMesh);
        if (from == _geoFrom)
        {
            return;
        }

        _geoFrom = from;
        _geo = LatheGeometryList.Of(from.Profile, from.Bore, from.FaceProfile, from._placedMesh);
        _hovered = null;
        ClearMeasures();
        _chosen.RemoveAll(k => _geo.Find(k) is null);
    }

    private IReadOnlyList<LatheGeoItem> Chosen() => [.. _chosen.Select(_geo.Find).OfType<LatheGeoItem>()];

    // ---------------------------------------------------------------- árvore

    /// <summary>Faces, diâmetros, furo e o que não é de torno, no alto da parte de cima. Devolve a linha a escolher.</summary>
    private TreeViewItem? AddGeometryRows(bool select)
    {
        _geoRows.Clear();
        TreeViewItem? selected = null;
        foreach (LatheGeoGroup group in Enum.GetValues<LatheGeoGroup>())
        {
            IReadOnlyList<LatheGeoItem> items = _geo.Of(group);
            if (items.Count == 0)
            {
                continue;
            }

            StackPanel title = CamTree.CountRow(LatheGeometryList.GroupName(group), items.Sum(i => i.Count));
            if (group == LatheGeoGroup.NotTurned)
            {
                ((TextBlock)title.Children[0]).Foreground = CamColors.NotTurnedTextBrush;
            }

            TreeViewItem section = UiKit.StateItem(title, new TreeTag("section", (int)group));
            section.IsExpanded = !_closedSections.Contains(group);
            section.Expanded += (_, _) => _closedSections.Remove(group);
            section.Collapsed += (_, _) => _closedSections.Add(group);
            foreach (LatheGeoItem item in items)
            {
                var row = new CamGeoRow(item.Name, item.ZText);
                TreeViewItem node = UiKit.StateItem(row, new TreeTag("pick", 0));
                row.PointerEntered += (_, _) => Hover(item);
                row.PointerExited += (_, _) => Hover(null);
                _geoRows[item.Key] = (node, row);
                section.Items.Add(node);
                if (select && _chosen.Count > 0 && _chosen[^1] == item.Key)
                {
                    selected = node;
                }
            }

            SetupTree.Items.Add(section);
        }

        return selected;
    }

    private void StyleGeometryRows()
    {
        int? op = SelectedOp() is { } i && i < _job.Operations.Count ? i : null;
        foreach ((string key, (TreeViewItem item, CamGeoRow row)) in _geoRows)
        {
            LatheGeoItem geo = _geo.Find(key)!;
            IReadOnlyList<int> uses = LatheFromGeometry.UsedIn(_job, geo);
            bool chosen = _chosen.Contains(key), hovered = _hovered?.Key == key, used = op is { } o && uses.Contains(o + 1);
            row.Show(chosen, hovered, used, uses, geo.Group == LatheGeoGroup.NotTurned);
            item.Background = hovered ? CamColors.SelectBgBrush : chosen ? CamColors.AccentBgBrush : used ? CamColors.SelectBgBrush : Brushes.Transparent;
            item.BorderBrush = hovered ? CamColors.HoverBrush : chosen ? CamColors.AccentBrush : used ? CamColors.SelectBrush : Brushes.Transparent;
        }
    }

    private void OnGeometryRowPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(SetupTree).Properties.IsLeftButtonPressed || e.Source is not Visual source || source.FindAncestorOfType<ToggleButton>(includeSelf: true) is not null
            || source.FindAncestorOfType<TreeViewItem>(includeSelf: true) is not { } item || _geoRows.FirstOrDefault(r => ReferenceEquals(r.Value.Item, item)).Key is not { } key)
        {
            return;
        }

        e.Handled = true;
        item.Focus(); // grava o campo que estava sendo digitado; a árvore pode ser refeita aqui
        if (_geo.Find(key) is { } geo && !Measure(_geo.PickOf(geo), e.KeyModifiers))
        {
            Choose(geo, e.KeyModifiers.HasFlag(KeyModifiers.Control));
        }
    }

    // ---------------------------------------------------------------- escolha

    /// <summary>Clique no Perfil ou no 3D (null = fora da peça).</summary>
    private void OnGeometryClicked(LatheGeoPick? pick, KeyModifiers keys)
    {
        if (pick is null || Measure(pick, keys))
        {
            return;
        }

        LatheGeoItem item = pick.Item;
        if (SelectedOp() is { } op && op < _job.Operations.Count)
        {
            FillOperation(op, item);
        }
        else
        {
            Choose(item, keys.HasFlag(KeyModifiers.Control));
        }
    }

    private void Choose(LatheGeoItem item, bool add)
    {
        if (!add)
        {
            _chosen.Clear();
        }

        if (!_chosen.Remove(item.Key))
        {
            _chosen.Add(item.Key);
        }

        ChoiceChanged();
    }

    private void ClearChoice()
    {
        if (_chosen.Count > 0)
        {
            _chosen.Clear();
            ChoiceChanged();
        }
    }

    private void ChoiceChanged()
    {
        _validarOpen = false;
        TreeViewItem? row = _chosen.Count > 0 && _geoRows.TryGetValue(_chosen[^1], out (TreeViewItem Item, CamGeoRow Row) r) ? r.Item : null;
        if (row?.Parent is TreeViewItem section)
        {
            section.IsExpanded = true;
        }

        _busy = true;
        Rows.SelectedItem = row;
        _busy = false;
        if (row is not null)
        {
            Dispatcher.UIThread.Post(() => row.BringIntoView(), DispatcherPriority.Background);
        }

        BuildProps();
        UpdatePreview();
    }

    /// <summary>Operação ou grupo escolhido: a escolha de geometria acaba (o painel é um só).</summary>
    private void DropChoiceForOperation()
    {
        if (SelectedOp() is not null || SelectedGroup() is not null)
        {
            _chosen.Clear();
        }

        StyleGeometryRows();
    }

    private void OnEscape(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || e.Handled || !IsEffectivelyVisible || _tab != 1 || e.Source is TextBox)
        {
            return;
        }

        if (_measured.Count > 0)
        {
            e.Handled = true; // o primeiro Esc apaga só as medidas
            ClearMeasures();
        }
        else if (_chosen.Count > 0)
        {
            e.Handled = true;
            ClearChoice();
        }
    }

    private void Hover(LatheGeoItem? item, Point? mouse = null)
    {
        if (_hovered?.Key != item?.Key)
        {
            _hovered = item;
            StyleGeometryRows();
            Preview.SetMarks(Chosen(), item);
            Scene3D.SetHover(item is null ? null : _geo.Mesh.Subset(item.Triangles).ToSolidMesh(MillJobSceneView.Linear(CamColors.Hover)));
        }

        Scene3D.ShowLabel(item is null || mouse is null ? null : $"{item.Title} · {item.ZText}", mouse ?? default);
    }

    // ---------------------------------------------------------------- campos da operação escolhida

    /// <summary>Z de trás da peça, para saber se o furo é passante; null = sem face de trás no desenho.</summary>
    private double? PartBackZ => _geo.Items.FirstOrDefault(x => x.IsBack)?.ZBack;

    /// <summary>O clique preenche os campos da operação; no torneamento, marca ou tira o trecho.</summary>
    private void FillOperation(int i, LatheGeoItem item)
    {
        LatheOperationSpec s = _job.Operations[i];
        if (item.Group == LatheGeoGroup.NotTurned)
        {
            Errors.Text = "• " + item.Name + ": " + LatheFromGeometry.NotTurned;
            return;
        }

        if (s is { Kind: LatheOpKind.Turning, Turning: not null })
        {
            if (item.Contour is LatheContourKind.Outside or LatheContourKind.Bore)
            {
                ToggleTrecho(i, item.Contour.Value, item.Number);
            }
            else
            {
                Errors.Text = "• Torneamento: clique nos trechos do contorno. Para a face, use Faceamento.";
            }

            return;
        }

        (LatheOperationSpec? filled, string? why) = LatheFromGeometry.Fill(s, item, PartBackZ);
        if (filled is null)
        {
            Errors.Text = "• " + why;
            return;
        }

        _opTab = "passes"; // onde estão as medidas que entraram
        Edit(i, _ => filled, rebuild: true);
    }

    /// <summary>Dica embaixo do desenho: o que clicar agora.</summary>
    private void ShowPickHint()
    {
        bool op = SelectedOp() is { } i && i < _job.Operations.Count;
        LatheOpKind? kind = op ? _job.Operations[SelectedOp()!.Value].Kind : null;
        string? text = _geo.Items.Count == 0 ? null : kind switch
        {
            null => "Clique na peça, no perfil ou na lista. Ctrl soma.",
            LatheOpKind.Facing => "Faceamento: clique na face da frente para o Z final.",
            LatheOpKind.Drilling => "Furação: clique no furo para o Z do fundo. No passante, a ponta da broca escolhida já soma.",
            LatheOpKind.Threading => "Rosca: clique no diâmetro para Ø e Z.",
            LatheOpKind.Grooving => "Canal: clique no fundo para Ø, Z e largura.",
            LatheOpKind.Parting => "Sangramento: clique na face de trás para o Z.",
            _ => null,
        };
        List<LatheGeoItem> lines = op ? [.. _geo.Items.Where(x => x.Line is not null && LatheFromGeometry.Uses(_job, _job.Operations[SelectedOp()!.Value], x))] : [];
        Preview.SetNames(lines);
        PickPill.IsVisible = op && _geo.Items.Count > 0 && View3DButton.IsChecked != true;
        PickPillText.Text = op ? $"{SelectedOp() + 1} · {(_job.Operations[SelectedOp()!.Value] is { Label.Length: > 0 } named ? named.Label : LatheJobInfo.KindName(_job.Operations[SelectedOp()!.Value]))}: {(lines.Count == 1 ? "1 linha" : $"{lines.Count} linhas")}" : null;
        ShowMeasures();
        PickHint.IsVisible = text is not null;
        PickHintText.Text = text;
        PickHintText.Foreground = op ? CamColors.AccentTextBrush : CamColors.MutedBrush;
    }

    // ---------------------------------------------------------------- 3D

    /// <summary>Peça no 3D sem simulação: a escolhida em laranja, a da operação na cor dela e o que não é de torno em violeta.</summary>
    private void ShowPartIn3D()
    {
        TriangleMesh mesh = _geo.Mesh;
        IReadOnlyList<LatheGeoItem> chosen = Chosen();
        List<LatheGeoItem> loose = [.. _geo.Of(LatheGeoGroup.NotTurned).Except(chosen)];
        int? op = SelectedOp() is { } i && i < _job.Operations.Count ? i : null;
        List<LatheGeoItem> used = op is { } o ? [.. _geo.Items.Where(x => LatheFromGeometry.Uses(_job, _job.Operations[o], x))] : [];
        bool clear = ViewBar.Options.Part == LathePartDisplay.Transparent;
        var objects = new List<SceneObjectState>();
        int[] painted = [.. chosen.Concat(loose).Concat(used).SelectMany(x => x.Triangles)];
        _partVersion++;
        Put("peca", clear ? SceneRole.Part : SceneRole.Fixture, painted.Length == 0 ? mesh : mesh.Subset(painted, invert: true), CamColors.PartBase);
        Put("peca/operacao", SceneRole.PaintedFace, mesh.Subset(used.SelectMany(x => x.Triangles)), op is { } c ? OpColor(c) : 0);
        Put("peca/fora", SceneRole.PaintedFace, mesh.Subset(loose.SelectMany(x => x.Triangles)), CamColors.NotTurned);
        Put("peca/escolha", SceneRole.PaintedFace, mesh.Subset(chosen.SelectMany(x => x.Triangles)), CamColors.Chosen);
        Bounds3 bounds = Bounds3.Empty.Include(mesh.Bounds.Min).Include(mesh.Bounds.Max);
        Scene3D.ShowPart(new SceneSnapshot(objects, [], bounds, ScenePalette.Realistic) { IsLathe = true, PartOpacity = clear ? 0.3f : 1f }, _geo, _geo.Of(LatheGeoGroup.NotTurned).Count > 0);

        void Put(string id, SceneRole role, TriangleMesh part, uint color)
        {
            if (part.TriangleCount > 0)
            {
                objects.Add(new SceneObjectState(id, role, part.ToSolidMesh(MillJobSceneView.Linear(color)), _partVersion, Core.Geometry.Point3.Origin, true));
            }
        }
    }

    private int _partVersion;

    // ---------------------------------------------------------------- painel

    /// <summary>Painel da escolha: as medidas lidas do desenho e onde ela é usada.</summary>
    private void GeometryProps()
    {
        IReadOnlyList<LatheGeoItem> chosen = Chosen();
        LatheGeoItem first = chosen[0];
        PropsPanel.Children.Add(new TextBlock { Text = "Geometria", FontSize = 18, FontWeight = FontWeight.Bold });
        PropsPanel.Children.Add(new TextBlock { Text = chosen.Count == 1 ? first.Title : $"{chosen.Count} geometrias", Opacity = 0.75, TextWrapping = TextWrapping.Wrap, FontSize = 12 });
        double front = chosen.Max(i => i.ZFront), back = chosen.Min(i => i.ZBack);
        Fact("Z", PartGeometryList.Range(front, back)[2..]);
        if (front - back > 0.005)
        {
            Fact("Comprimento", PartGeometryList.Number(front - back) + " mm");
        }

        if (chosen.Count == 1 && first.Diameter > 0)
        {
            Fact("Diâmetro", PartGeometryList.Number(first.Diameter) + " mm");
        }

        List<int> uses = [.. chosen.SelectMany(i => LatheFromGeometry.UsedIn(_job, i)).Distinct().Order()];
        if (uses.Count > 0)
        {
            Fact("Usada em", "op. " + string.Join(", ", uses));
        }

        if (chosen.Any(i => i.Group == LatheGeoGroup.NotTurned))
        {
            foreach (LatheGeoItem loose in chosen.Where(i => i.Group == LatheGeoGroup.NotTurned))
            {
                PropsPanel.Children.Add(new Border
                {
                    Background = CamColors.NotTurnedBackBrush, BorderBrush = CamColors.NotTurnedBrush, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(10, 7), Margin = new Thickness(0, 6, 0, 0),
                    Child = new StackPanel
                    {
                        Spacing = 3,
                        Children =
                        {
                            new TextBlock { Text = loose.Name, FontSize = 12, FontWeight = FontWeight.SemiBold, Foreground = CamColors.NotTurnedTextBrush, TextWrapping = TextWrapping.Wrap },
                            Note(LatheFromGeometry.NotTurned + " Ficam na lista e não mudam o perfil."),
                        },
                    },
                });
            }

            return;
        }

        PropsPanel.Children.Add(Caps("CRIAR OPERAÇÃO"));
        IReadOnlyList<LatheGeoChoice> choices = LatheFromGeometry.Choices(chosen);
        string? why = _job.Operations.Any(o => o.Kind == LatheOpKind.Parting) ? LatheParting.LastOperation : null;
        foreach (LatheGeoChoice choice in choices)
        {
            Button button = Choice(choice.Label, false, why is null ? () => CreateFrom(choice) : null, why);
            button.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch;
            button.Margin = new Thickness(0, 0, 0, 4);
            if (choice == choices[0] && why is null)
            {
                button.Classes.Add("accent");
                button.ClearValue(BackgroundProperty);
                button.ClearValue(BorderBrushProperty);
                button.ClearValue(ForegroundProperty);
            }

            PropsPanel.Children.Add(button);
        }

        PropsPanel.Children.Add(Note(why ?? (choices.Count > 0
            ? "A operação já nasce com este trecho marcado. O que o desenho não diz (ferramenta, passo da rosca, avanço) fica vazio para você preencher."
            : chosen.Count > 1 ? "Para criar uma operação com vários trechos, escolha trechos seguidos do mesmo contorno." : "Nenhuma operação usa só esta face. No torneamento, some o diâmetro vizinho com Ctrl.")));

        void Fact(string name, string value)
        {
            var row = new DockPanel { MinHeight = 22 };
            var number = new TextBlock { Text = value, FontSize = 12, FontWeight = FontWeight.SemiBold };
            DockPanel.SetDock(number, Dock.Right);
            row.Children.Add(number);
            row.Children.Add(new TextBlock { Text = name, FontSize = 12, Foreground = CamColors.MutedBrush });
            PropsPanel.Children.Add(row);
        }
    }

    /// <summary>Operação nova com a geometria escolhida já marcada.</summary>
    private void CreateFrom(LatheGeoChoice choice)
    {
        (LatheOperationSpec? spec, string? why) = LatheFromGeometry.Create(choice, Chosen(), _job.Stock, PartBackZ);
        if (spec is null)
        {
            Errors.Text = "• " + why;
            return;
        }

        Errors.Text = "";
        Snap();
        _job.Operations.Add(spec);
        Refresh(op: _job.Operations.Count - 1);
    }
}
