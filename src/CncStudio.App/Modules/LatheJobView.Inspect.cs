using Avalonia.Controls;
using Avalonia.Input;
using CncStudio.App.Graphics;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;

namespace CncStudio.App.Modules;

/// <summary>
/// CAM-GEOM-01, Inspecionar no torno: chave do menu do botão direito. Ligada, o clique continua escolhendo a geometria (ou preenchendo a
/// operação) e também mostra as medidas; Shift + clique mede a distância até a de antes sem mudar a escolha.
/// </summary>
public partial class LatheJobView
{
    private bool _inspect;

    /// <summary>Geometrias com medida na tela, a última clicada por último.</summary>
    private readonly List<LatheGeoPick> _measured = [];
    private (LatheGeoPick A, LatheGeoPick B)? _measuredGap;
    private string? _measuredNote;

    private void InitInspect()
    {
        InspectPill.Child = InspectOverlay.Pill();
        Preview.LegendResized += height => Pills.Margin = new Avalonia.Thickness(8, height + 6, 64, 8);
        Preview.MenuRequested += (_, _) => OpenInspectMenu(Preview, null);
        Scene3D.MenuRequested += (_, _) => OpenInspectMenu(Scene3D, _geo.Items.Count == 0 ? null : () => Scene3D.Frame(_geo.Mesh.Bounds));
    }

    private void OpenInspectMenu(Control on, Action? frame) =>
        InspectOverlay.OpenMenu(on, _inspect, () => SetInspect(!_inspect), frame, _chosen.Count > 0 ? ClearChoice : null);

    private void SetInspect(bool on)
    {
        _inspect = Preview.Inspecting = on;
        ClearMeasures();
    }

    /// <summary>Apaga as medidas; a escolha fica.</summary>
    private void ClearMeasures()
    {
        _measured.Clear();
        (_measuredGap, _measuredNote) = (null, null);
        ShowMeasures();
    }

    /// <summary>Mostra a medida do clique. True = foi só medida (Shift): a escolha não muda.</summary>
    private bool Measure(LatheGeoPick pick, KeyModifiers keys)
    {
        if (!_inspect)
        {
            return false;
        }

        bool shift = keys.HasFlag(KeyModifiers.Shift);
        LatheGeoPick? before = shift ? _measured.LastOrDefault() : null;
        (_measuredGap, _measuredNote) = (null, null);
        if (before is not null && (before.Item.Key != pick.Item.Key || before.Triangle != pick.Triangle))
        {
            if (LatheInspect.Gap(_geo, before, pick) is not null)
            {
                _measuredGap = (before, pick);
            }
            else
            {
                _measuredNote = "Não são paralelas: sem distância entre elas.";
            }
        }

        _measured.RemoveAll(m => m.Item.Key == pick.Item.Key);
        _measured.Add(pick);
        ShowMeasures();
        return shift;
    }

    private void ShowMeasures()
    {
        InspectPill.IsVisible = InspectPill.Child!.IsVisible = _inspect;
        ((TextBlock)((Border)InspectPill.Child).Child!).Text = "Inspecionar ligado" + (_measuredNote is not null && View3DButton.IsChecked != true ? " · não são paralelas" : "");
        Preview.SetCotas([.. _measured.Select(m => m.Item)], _measuredGap is { } g ? (g.A.Item, g.B.Item) : null);
        if (_measured.LastOrDefault() is not { } last)
        {
            Scene3D.SetInspect(null, null);
            return;
        }

        IEnumerable<int> blue = _measuredGap is { } two ? two.A.Item.Triangles.Concat(two.B.Item.Triangles).Distinct() : last.Item.Triangles;
        InspectGap? gap = _measuredGap is { } pair ? LatheInspect.Gap(_geo, pair.A, pair.B) : null;
        Scene3D.SetInspect(_geo.Mesh.Subset(blue).ToSolidMesh(MillJobSceneView.Linear(CamColors.Measured)), LatheInspect.Of(last.Item), last.At, gap, _measuredNote);
    }
}
