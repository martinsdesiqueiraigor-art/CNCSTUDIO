using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;

namespace CncStudio.App.Modules;

/// <summary>PECA-EXATA-01B (imagem 3, aprovada em 29/12): as regiões da peça na árvore e no painel, com o mesmo nome do Assist.</summary>
public partial class JobView
{
    private const string RegionSection = "regioes";

    /// <summary>A linha clicada na árvore é a de uma região: a escolha continua nela, não na linha da face.</summary>
    private bool _regionRow;

    /// <summary>As regiões da peça lida com os nomes digitados, e os nomes que não acharam a região deles.</summary>
    public (IReadOnlyList<PartRegion> Regions, IReadOnlyList<RegionName> Lost) NamedRegions => StepPlan is { } plan ? RegionNames.Apply(plan.Regions, _job.RegionNames) : ([], []);

    /// <summary>Grava o nome digitado no trabalho. Devolve por que não serve; null = gravou.</summary>
    public string? RenameRegion(int region, string typed)
    {
        IReadOnlyList<PartRegion> regions = NamedRegions.Regions;
        if (region < 0 || region >= regions.Count)
        {
            return "A peça mudou. Escolha a região de novo.";
        }

        if (RegionNames.Problem(regions, region, typed) is { } problem)
        {
            return problem;
        }

        _job.RegionNames = RegionNames.Rename(_job.RegionNames, regions, region, typed);
        ShowRegionNames();
        return null;
    }

    /// <summary>Tira do trabalho os nomes que não acharam a região deles.</summary>
    public void DropLostNames()
    {
        IReadOnlyList<RegionName> lost = NamedRegions.Lost;
        _job.RegionNames = [.. _job.RegionNames.Except(lost)];
        ShowRegionNames();
    }

    /// <summary>Só o texto mudou: refaz as linhas da peça, sem refazer a conta das operações.</summary>
    private void ShowRegionNames()
    {
        if (SetupTree.Items.Count == 0 || SetupTree.Items[0] is not TreeViewItem part)
        {
            return;
        }

        bool choice = ShowsChoice;
        int? contour = SelectedContour();
        _busy = true;
        part.Items.Clear();
        FillPartNode(part);
        if (choice && FirstChosen() is { } chosen)
        {
            Rows.SelectedItem = Reveal(chosen);
        }
        else if (contour is { } c)
        {
            Rows.SelectedItem = ContourItem(c);
        }

        _busy = false;
        StyleRows();
        foreach (int c in _contourRows.Keys)
        {
            StyleContourRow(c);
        }

        if (choice && !Pending)
        {
            BuildProps();
        }
    }

    private void FillRegions(TreeViewItem part, PartGeometryList list, MeshFeatures features)
    {
        (IReadOnlyList<PartRegion> regions, IReadOnlyList<RegionName> lost) = NamedRegions;
        if (lost.Count > 0)
        {
            DockPanel row = CamTree.InfoRow("peca", "Sem região: " + string.Join(", ", lost.Select(n => n.Name)), "", "A região não foi achada no mesmo lugar", "Nome digitado que não achou a região dele. O arquivo da peça mudou. Dê o nome de novo na região certa e descarte este.");
            Button drop = RegionNameLine.Link("Descartar", DropLostNames);
            drop.Margin = new Thickness(6, 0, 8, 0);
            DockPanel.SetDock(drop, Dock.Right);
            row.Children.Insert(0, drop);
            part.Items.Add(UiKit.StateItem(row));
        }

        AddSection(part, RegionSection, "Regiões a usinar", regions.Count, node =>
        {
            foreach (PartRegion r in regions)
            {
                node.Items.Add(PickRow(r.Name, PartRegions.ShortText(regions, r), RegionItems(list, features, r)));
            }
        });
    }

    private static IReadOnlyList<PartItem> RegionItems(PartGeometryList list, MeshFeatures features, PartRegion region) => [.. PartRegions.PickFaces(features, region).Select(f => list.Item(features.Faces[f]))];

    /// <summary>A região que tem exatamente as faces escolhidas; null = a escolha é outra.</summary>
    private int? ChosenRegion(IReadOnlyList<PartRegion> regions)
    {
        if (_partFeatures is not { } features || _partEdges.Count > 0 || _partSelection.Count == 0)
        {
            return null;
        }

        return regions.Index().Where(r => _partSelection.SetEquals(PartRegions.PickFaces(features, r.Item))).Select(r => (int?)r.Index).FirstOrDefault();
    }

    /// <summary>A linha da região escolhida na árvore, se foi por ela que a escolha entrou.</summary>
    private TreeViewItem? RevealRegion()
    {
        if (!_regionRow || !_sections.ContainsKey(RegionSection) || ChosenRegion(NamedRegions.Regions) is not { } at)
        {
            return null;
        }

        Open(RegionSection);
        return _sections[RegionSection].Item.Items.OfType<TreeViewItem>().ElementAtOrDefault(at);
    }

    private bool IsRegionRow(TreeViewItem item) => _sections.TryGetValue(RegionSection, out (TreeViewItem Item, Action Fill) s) && s.Item.Items.Contains(item);

    /// <summary>Painel Geometria com a região: nome, medidas, por onde abre e Renomear. False = a escolha não é uma região.</summary>
    private bool RegionTitle()
    {
        IReadOnlyList<PartRegion> regions = NamedRegions.Regions;
        if (ChosenRegion(regions) is not { } at)
        {
            return false;
        }

        PartRegion r = regions[at];
        PropsPanel.Children.Add(new TextBlock { Text = $"{r.Name} · {PartRegions.MeasuresText(regions, r)}", FontSize = 13, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
        PropsPanel.Children.Add(RegionNameLine.Create("Abre " + PartRegions.OpensText(regions, r), r.Name, r.AutoName, typed => RenameRegion(at, typed)));
        return true;
    }
}
