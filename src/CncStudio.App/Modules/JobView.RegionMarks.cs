using Avalonia.Controls;
using Avalonia.Media;
using CncStudio.Core;
using CncStudio.Core.Assist;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;

namespace CncStudio.App.Modules;

/// <summary>CAM-ASSIST-01 (telas 1 e 2, aprovadas em 29/12): já usinada em verde, a que pede outra fixação em amarelo, na árvore e na peça.</summary>
public partial class JobView
{
    private IReadOnlyList<RegionMark> _marks = [];
    private PlanDone? _regionDone;
    private StepPlanDrawing? _marksPlan;
    private string _marksKey = "";
    private CancellationTokenSource? _marksStop;

    /// <summary>Texto da direita de cada linha de região (o estado troca o texto e a cor sem refazer a árvore).</summary>
    private readonly Dictionary<TreeViewItem, TextBlock> _markTexts = [];

    private void ForgetRegionMarks()
    {
        _marksStop?.Cancel();
        (_marksStop, _marksPlan, _marksKey, _regionDone, _marks) = (null, null, "", null, []);
    }

    /// <summary>
    /// Lê o que já foi usinado até a fixação aberta, com a leitura do Assist, fora da tela. O verde some assim que algo muda e só volta com a
    /// leitura nova pronta.
    /// </summary>
    private async void ReadRegionMarks()
    {
        if (StepPlan is not { } plan)
        {
            return;
        }

        string done = PlanDoneKey, key = $"{done}|{ActiveBankId?.Invoke()}|{(MachineSource?.Invoke() is { } m ? MachineProfileJson.Serialize(m) : "")}";
        if (ReferenceEquals(plan, _marksPlan) && key == _marksKey)
        {
            return;
        }

        _marksStop?.Cancel();
        CancellationTokenSource stop = _marksStop = new CancellationTokenSource();
        (_marksPlan, _marksKey, _regionDone) = (plan, key, done.Length == 0 ? PlanDone.None : null);
        ShowRegionMarks();
        if (_regionDone is not null)
        {
            return;
        }

        PlanDone read;
        try
        {
            await Task.Delay(400, stop.Token); // mudanças seguidas: espera parar
            read = await ReadPlanDone(plan, stop.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            read = PlanDone.None with { NotChecked = "a leitura do que já foi usinado falhou", Fixture = CamFixtures.Index(_job) + 1 };
        }

        if (!ReferenceEquals(stop, _marksStop))
        {
            return; // mudou enquanto lia
        }

        _regionDone = read;
        ShowRegionMarks();
        if (ShowsChoice && !Pending && ChosenRegions().Count > 0)
        {
            BuildProps();
        }
    }

    private void ShowRegionMarks()
    {
        _marks = _marksPlan is { } plan ? RegionMarks.Of(NamedRegions.Regions, plan.RegionOf, _regionDone) : [];
        OrderRegionRows();
        StyleRows();
        ShowPartInScene();
    }

    /// <summary>As já usinadas vão para o fim da lista; o resto fica na ordem de sempre.</summary>
    private void OrderRegionRows()
    {
        if (_regionRows.Count == 0 || !_sections.TryGetValue(RegionSection, out (TreeViewItem Item, Action Fill) section))
        {
            return;
        }

        TreeViewItem[] order = [.. _regionRows.OrderBy(r => MarkOf(r.Value)?.State == RegionState.Done).ThenBy(r => r.Value).Select(r => r.Key)];
        if (section.Item.Items.Cast<object>().SequenceEqual(order))
        {
            return;
        }

        bool busy = _busy;
        TreeViewItem? selected = Rows.SelectedItem;
        _busy = true;
        section.Item.Items.Clear();
        foreach (TreeViewItem item in order)
        {
            section.Item.Items.Add(item);
        }

        if (selected is not null && _regionRows.ContainsKey(selected))
        {
            Rows.SelectedItem = selected;
        }

        _busy = busy;
    }

    private RegionMark? MarkOf(int region) => region < _marks.Count ? _marks[region] : null;

    /// <summary>Cor e texto da linha de uma região. Escolhida vence a situação; o texto continua dizendo por que ela pede outra fixação.</summary>
    private void StyleRegionRow(TreeViewItem item, CamGeoRow row, bool chosen, bool hovered)
    {
        if (!_regionRows.TryGetValue(item, out int region) || !_markTexts.TryGetValue(item, out TextBlock? text) || MarkOf(region) is not { } mark)
        {
            return;
        }

        IBrush? color = mark.State switch
        {
            RegionState.Done => RegionLegend.DoneBrush,
            RegionState.OtherSide => RegionLegend.ElsewhereBrush,
            _ => null,
        };
        text.Text = mark.Text;
        text.Foreground = mark.State is RegionState.Check or RegionState.Partial ? CamColors.PendingTextBrush : color ?? CamColors.MutedBrush;
        ToolTip.SetTip(item, mark.Why.Length > 0 ? mark.Why : null);
        if (color is not null && !chosen && !hovered && row.Children.OfType<Border>().FirstOrDefault(b => DockPanel.GetDock(b) == Dock.Left) is { } swatch)
        {
            swatch.Background = color;
        }
    }

    /// <summary>Triângulos das regiões nesta situação, fora as que estão escolhidas agora. Com uma operação escolhida, a cor é a dela.</summary>
    private int[] MarkedTriangles(RegionState state, MeshFeatures features) => _limitPick is not null || SelectedOp() is not null || _marks.Count == 0 ? []
        : [.. NamedRegions.Regions.Where((_, i) => MarkOf(i)?.State == state).SelectMany(r => r.Faces).Except(PaintedFaces()).SelectMany(f => features.Faces[f].Triangles).Distinct()];
}
