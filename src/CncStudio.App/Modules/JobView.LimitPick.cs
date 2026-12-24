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

    /// <summary>Lista do limite (peça inteira ou contorno do trabalho) e o botão da aresta.</summary>
    private void LimitSection(int i, CamOperationSpec s)
    {
        Section("Limite de área");
        CamJob job = PanelJob(i);
        string? fromPart = JobGeometry.LimitName(job, s);
        var limit = new ComboBox { HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch };
        limit.Items.Add(new ComboBoxItem { Content = "Peça inteira" });
        for (int c = 0; c < job.Contours.Count; c++)
        {
            limit.Items.Add(new ComboBoxItem { Content = fromPart is not null && c == s.ContourIndex ? fromPart + " (da peça)" : CamJobInfo.ContourTitle(job.Contours[c], c) });
        }

        limit.SelectedIndex = Math.Clamp(s.ContourIndex + 1, 0, Math.Max(0, limit.Items.Count - 1));
        limit.SelectionChanged += (_, _) =>
        {
            int chosen = limit.SelectedIndex - 1;
            if (chosen != s.ContourIndex)
            {
                EndLimitPick();
                Edit(i, x => CamJobFromGeometry.WithListLimit(x, chosen), rebuild: true);
            }
        };
        PropsPanel.Children.Add(limit);
        TrackCombo("Limite de área", limit, n => ((ComboBoxItem)limit.Items[n]!).Content as string ?? "");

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

    private void StartLimitPick(int i)
    {
        _limitPick = i;
        _partSelection.Clear();
        _partEdges.Clear();
        Errors.Text = "";
        _partOpen = true;
        if (Tree.Items.Count > 0 && Tree.Items[0] is TreeViewItem part)
        {
            part.IsExpanded = true;
        }

        Open("arestas");
        Open(PartGroup.ClosedEdges.ToString());
        View3DButton.IsChecked = true;
        Scene3D.Banner = $"Op. {i + 1}: clique na aresta do limite · Esc cancela";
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
        Scene3D.Banner = null;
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
