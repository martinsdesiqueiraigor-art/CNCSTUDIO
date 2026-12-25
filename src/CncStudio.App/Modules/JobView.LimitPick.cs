using Avalonia.Controls;
using Avalonia.Media;
using CncStudio.App.Graphics;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;

namespace CncStudio.App.Modules;

/// <summary>
/// CAM-GEOM-01: o limite de área do desbaste e do acabamento 3D pela aresta da peça. "Escolher na peça" deixa a tela esperando um clique
/// numa aresta fechada, na peça ou na árvore; Esc, outra operação ou a vista 2D cancelam.
/// </summary>
public partial class JobView
{
    /// <summary>Operação que espera a aresta do limite; null fora da escolha.</summary>
    private int? _limitPick;

    /// <summary>Azul das arestas que servem de limite, durante a escolha.</summary>
    private const uint LimitEdgeColor = 0x7DB8F2;

    private const string LimitHint = "Clique numa aresta fechada, na peça ou na árvore. Esc cancela.";

    /// <summary>
    /// Lista do limite (peça inteira ou contorno do trabalho) e o botão da aresta. No acabamento chama-se "Onde cortar" e tem também as
    /// faces escolhidas (CAM-FACE3D-01); vale uma opção por vez.
    /// </summary>
    private void LimitSection(int i, CamOperationSpec s)
    {
        bool finish = s.Kind == JobOpKind.Finish3D, onFaces = CamSurface3D.FacesOnly(s);
        string title = finish ? "Onde cortar" : "Limite de área";
        Section(title);
        CamJob job = PanelJob(i);
        string? fromPart = JobGeometry.LimitName(job, s);
        var limit = new ComboBox { HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch };
        limit.Items.Add(new ComboBoxItem { Content = "Peça inteira" });
        int first = finish ? 2 : 1; // linha do primeiro contorno
        if (finish)
        {
            limit.Items.Add(new ComboBoxItem { Content = onFaces ? $"Faces escolhidas ({s.Geometry!.Refs.Count})" : "Faces escolhidas" });
        }

        for (int c = 0; c < job.Contours.Count; c++)
        {
            limit.Items.Add(new ComboBoxItem { Content = fromPart is not null && c == s.ContourIndex ? fromPart + " (da peça)" : CamJobInfo.ContourTitle(job.Contours[c], c) });
        }

        limit.SelectedIndex = onFaces ? 1 : s.ContourIndex < 0 ? 0 : Math.Min(s.ContourIndex + first, limit.Items.Count - 1);
        int shown = limit.SelectedIndex;
        limit.SelectionChanged += (_, _) =>
        {
            int chosen = limit.SelectedIndex;
            if (chosen < 0 || chosen == shown)
            {
                return;
            }

            if (finish && chosen == 1)
            {
                CutOnChosenFaces(i);
                return;
            }

            EndLimitPick();
            Edit(i, x => CamJobFromGeometry.WithListLimit(x, chosen == 0 ? -1 : chosen - first), rebuild: true);
        };
        PropsPanel.Children.Add(limit);
        TrackCombo(title, limit, n => ((ComboBoxItem)limit.Items[n]!).Content as string ?? "");

        if (onFaces)
        {
            FacesSection(i, s);
            return;
        }

        if (_job.PartStep is not null)
        {
            bool picking = _limitPick == i;
            Button pick = Choice(picking ? "Escolhendo na peça…" : "Escolher na peça", picking,
                _partFeatures is null ? null : picking ? CancelLimitPick : () => StartLimitPick(i), "O limite passa a ser uma aresta fechada da peça.");
            pick.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch;
            pick.HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Center;
            if (picking)
            {
                pick.Background = CamColors.AccentBgBrush;
                pick.BorderBrush = CamColors.AccentBrush;
                pick.Foreground = CamColors.AccentTextBrush;
            }

            PropsPanel.Children.Add(pick);
            if (picking)
            {
                PropsPanel.Children.Add(Note(LimitHint));
            }
            else if (_partFeatures is null)
            {
                PropsPanel.Children.Add(Note("Mostre a peça no 3D para escolher uma aresta dela."));
            }
        }

        if (s.MissingFields.Contains(CamJobFromGeometry.ReselectField))
        {
            PropsPanel.Children.Add(UiKit.StatusNote("A aresta do limite não foi achada nesta peça. Escolha outra aresta ou um limite da lista.", "pending"));
        }
        else if (fromPart is not null)
        {
            PropsPanel.Children.Add(Note("O Z só identifica a aresta. O limite vale em X e Y; a profundidade continua nas Alturas."));
        }
    }

    /// <summary>CAM-FACE3D-01: as faces do acabamento, com tirar, trocar e somar.</summary>
    private void FacesSection(int i, CamOperationSpec s)
    {
        GeoSource geo = s.Geometry!;
        TextBlock changed = Note("Faces mudadas");
        changed.Foreground = CamColors.PendingBrush;
        changed.IsVisible = false;
        PropsPanel.Children.Add(changed);
        Track("Faces", () => string.Join("; ", geo.Refs), before => changed.IsVisible = before is not null);

        (IReadOnlyList<MeshFace> faces, _, IReadOnlyList<GeoRef> lost) = _partFeatures is { } features ? JobGeometry.Resolve(features, geo) : ([], [], []);
        foreach (GeoRef r in geo.Refs)
        {
            string name = _partFeatures is { } f && _partList is { } list && !lost.Contains(r) && JobGeometry.Find(f, r) is { } face ? list.Item(face).Title
                : JobGeometry.Describe(r) + (lost.Contains(r) ? " (não achada na peça)" : "");
            var row = new DockPanel { Margin = new Avalonia.Thickness(0, 1, 0, 0) };
            var remove = new Button { Content = "✕", Padding = new Avalonia.Thickness(6, 0), FontSize = 11, IsEnabled = geo.Refs.Count > 1 && _partFeatures is not null };
            ToolTip.SetTip(remove, geo.Refs.Count > 1 ? "Tirar esta face da operação." : "A operação precisa de ao menos uma face.");
            remove.Click += (_, _) => ChangeGeometry(i, [.. geo.Refs.Where(x => x != r)], geo.Loops);
            DockPanel.SetDock(remove, Dock.Right);
            row.Children.Add(remove);
            row.Children.Add(new TextBlock { Text = name, FontSize = 12, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
            PropsPanel.Children.Add(row);
        }

        if (_partFeatures is null)
        {
            PropsPanel.Children.Add(Note("Mostre a peça no 3D para trocar as faces desta operação."));
            return;
        }

        if (lost.Count > 0)
        {
            PropsPanel.Children.Add(UiKit.StatusNote("Há face que não foi achada nesta peça. Clique nas faces de novo e use Trocar seleção.", "pending"));
        }

        PropsPanel.Children.Add(Choices(
            Choice("Trocar seleção", false, HasSelection ? () => ChangeGeometry(i, SelectedRefs(), geo.Loops) : null, "Troca as faces da operação pelas escolhidas na peça. O que foi digitado fica."),
            Choice("+ Adicionar", false, HasSelection ? () => ChangeGeometry(i, [.. geo.Refs, .. SelectedRefs().Where(r => !geo.Refs.Contains(r))], geo.Loops) : null, "Soma as faces escolhidas na peça.")));
        PropsPanel.Children.Add(Note("Para trocar ou somar, clique nas faces da peça (Ctrl soma). Fora delas não corta."));
        if (lost.Count == 0)
        {
            ModelBottomButton(i, s, faces);
        }
    }

    /// <summary>"Faces escolhidas" na lista: usa o que está escolhido na peça; sem escolha, diz o que fazer e a lista volta.</summary>
    private void CutOnChosenFaces(int i)
    {
        EndLimitPick();
        if (HasSelection && _partFeatures is not null)
        {
            ChangeGeometry(i, SelectedRefs(), LoopFilter.All);
        }
        else
        {
            Errors.Text = "• Clique antes nas faces da peça (Ctrl soma) e depois escolha Faces escolhidas.";
        }

        // fora do evento da lista: refazer o painel a devolve ao que vale, também quando a escolha não serve
        Avalonia.Threading.Dispatcher.UIThread.Post(BuildProps);
    }

    private void StartLimitPick(int i)
    {
        _limitPick = i;
        _partSelection.Clear();
        _partEdges.Clear();
        Errors.Text = "";
        _partOpen = true;
        if (SetupTree.Items.Count > 0 && SetupTree.Items[0] is TreeViewItem part)
        {
            part.IsExpanded = true;
        }

        Open("arestas");
        Open(PartGroup.ClosedEdges.ToString());
        View3DButton.IsChecked = true;
        ShowBanner();
        StyleRows();
        ShowSelectedPath();
        BuildProps();
    }

    /// <summary>Sai da escolha sem refazer o painel; false se não havia escolha.</summary>
    private bool EndLimitPick()
    {
        if (_limitPick is null)
        {
            return false;
        }

        _limitPick = null;
        ShowBanner();
        HoverPick([]);
        ShowSelectedPath();
        return true;
    }

    private void CancelLimitPick()
    {
        if (EndLimitPick())
        {
            Errors.Text = "";
            BuildProps();
        }
    }

    /// <summary>Clique durante a escolha: a aresta que serve vira o limite; a que não serve diz por quê e a escolha continua.</summary>
    private void PickLimit(IReadOnlyList<PartItem> items)
    {
        if (_limitPick is not { } i || _partFeatures is not { } features || items.Count == 0)
        {
            return;
        }

        if (items is not [{ Kind: GeoKind.Edge } one])
        {
            Errors.Text = items[0].Kind == GeoKind.Face ? "• O limite é uma aresta, não uma face. " + LimitHint : "• Escolha uma aresta só. " + LimitHint;
            return;
        }

        MeshEdge edge = features.Edges[one.Id];
        if (CamJobFromGeometry.LimitError(edge) is { } why)
        {
            Errors.Text = "• " + why;
            return;
        }

        EndLimitPick();
        EditGeometry(i, job => CamJobFromGeometry.SetLimit(job, i, edge));
    }

    /// <summary>Arestas que servem de limite, acesas durante a escolha.</summary>
    private IEnumerable<(IReadOnlyList<Point3> Points, uint Color)> LimitEdges() =>
        _limitPick is null || _partFeatures is not { } f ? [] : f.Edges.Where(e => CamJobFromGeometry.LimitError(e) is null).Select(e => (e.Points, LimitEdgeColor));
}
