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

    /// <summary>
    /// CAM-ASSIST-01: as regiões escolhidas inteiras (índice em <see cref="NamedRegions"/>). As faces delas que servem para criar a operação
    /// também estão em <see cref="_partSelection"/>; as outras só aparecem em laranja.
    /// </summary>
    private readonly HashSet<int> _pickedRegions = [];

    /// <summary>A última região escolhida: a árvore fica na linha dela, não na da face.</summary>
    private int? _regionRow;

    /// <summary>Linhas de "Regiões a usinar" → índice da região.</summary>
    private readonly Dictionary<TreeViewItem, int> _regionRows = [];

    private void ClearFaces()
    {
        _partSelection.Clear();
        _pickedRegions.Clear();
        _regionRow = null;
    }

    private int? RegionOfFace(int face) => NamedRegions.Regions.Index().Where(r => r.Item.Faces.Contains(face)).Select(r => (int?)r.Index).FirstOrDefault();

    private int? RegionOfRow(IReadOnlyList<PartItem> items) => items is [{ Kind: GeoKind.Face } first, ..] ? RegionOfFace(first.Id) : null;

    /// <summary>Só esta região está escolhida, e inteira.</summary>
    private bool OnlyRegion(int region) => _pickedRegions.Count == 1 && _pickedRegions.Contains(region) && ChosenRegion() == region;

    /// <summary>Soma ou tira a região inteira. Devolve a face dela que a árvore mostra.</summary>
    private PartItem? SetRegion(int region, bool on)
    {
        if (_partFeatures is not { } features || _partList is not { } list)
        {
            return null;
        }

        PartRegion r = NamedRegions.Regions[region];
        IReadOnlyList<int> pick = PartRegions.PickFaces(features, r);
        _partSelection.ExceptWith(r.Faces);
        _pickedRegions.Remove(region);
        if (on)
        {
            _partSelection.UnionWith(pick);
            _pickedRegions.Add(region);
        }

        return list.Item(features.Faces[pick[0]]);
    }

    /// <summary>Depois de cada escolha: a região que perdeu uma face deixa de estar inteira, e a árvore fica em <paramref name="region"/> ou, se ela saiu, noutra escolhida.</summary>
    private void ShowRowOf(int? region)
    {
        IReadOnlyList<PartRegion> regions = NamedRegions.Regions;
        _pickedRegions.RemoveWhere(r => _partFeatures is not { } f || !PartRegions.PickFaces(f, regions[r]).All(_partSelection.Contains));
        _regionRow = region is { } at && !_pickedRegions.Contains(at) ? _pickedRegions.Select(r => (int?)r).FirstOrDefault() : region;
    }

    /// <summary>
    /// CAM-ASSIST-01: as regiões escolhidas em cada fixação (índice da fixação), enquanto o trabalho está aberto. Guarda a região e não o número
    /// dela: ao virar a peça a leitura é outra, e ela é achada pelo lugar. Não vai para o arquivo.
    /// </summary>
    private Dictionary<int, IReadOnlyList<PartRegion>> _fixtureRegions = [];

    private void RememberRegions()
    {
        if (_partFeatures is not null) // com a peça ainda sendo lida, vale o que já estava guardado
        {
            IReadOnlyList<PartRegion> regions = NamedRegions.Regions;
            _fixtureRegions[CamFixtures.Index(_job)] = [.. _pickedRegions.Order().Select(r => regions[r])];
        }
    }

    private void ForgetRemovedFixtures()
    {
        int count = CamFixtures.Count(_job);
        foreach (int gone in _fixtureRegions.Keys.Where(k => k >= count).ToList())
        {
            _fixtureRegions.Remove(gone);
        }
    }

    /// <summary>A peça desta fixação foi lida: volta a escolha dela.</summary>
    private void RestoreRegions()
    {
        if (_partSelection.Count > 0 || !_fixtureRegions.TryGetValue(CamFixtures.Index(_job), out IReadOnlyList<PartRegion>? kept))
        {
            return;
        }

        IReadOnlyList<PartRegion> regions = NamedRegions.Regions;
        foreach (PartRegion r in kept)
        {
            if (PartRegions.Find(regions, r.Kind, r.Diameter, r.Depth, r.Place) is { } at)
            {
                SetRegion(at, true);
            }
        }
    }

    /// <summary>O que fica em laranja: as faces escolhidas e, da região inteira, também as paredes.</summary>
    private IEnumerable<int> PaintedFaces() => _pickedRegions.Count == 0 ? _partSelection : _partSelection.Union(_pickedRegions.SelectMany(r => NamedRegions.Regions[r].Faces));

    private bool IsRowChosen(TreeViewItem item, IReadOnlyList<PartItem> items) =>
        _regionRows.TryGetValue(item, out int region) ? _pickedRegions.Contains(region) : items.All(IsChosen);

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
            _regionRows.Clear();
            _markTexts.Clear();
            foreach ((int i, PartRegion r) in regions.Index())
            {
                TreeViewItem item = PickRow(r.Name, "", RegionItems(list, features, r));
                var text = new TextBlock { Text = PartRegions.ShortText(regions, r), FontSize = 11, Foreground = CamColors.MutedBrush, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center, Margin = new Thickness(8, 0, 6, 0) };
                DockPanel.SetDock(text, Dock.Right);
                _pickRows[item].Row.Children.Insert(0, text);
                (_regionRows[item], _markTexts[item]) = (i, text);
                StyleRow(item);
                node.Items.Add(item);
            }

            OrderRegionRows();
        });
    }

    private static IReadOnlyList<PartItem> RegionItems(PartGeometryList list, MeshFeatures features, PartRegion region) => [.. PartRegions.PickFaces(features, region).Select(f => list.Item(features.Faces[f]))];

    /// <summary>As regiões escolhidas, na ordem da árvore; vazio = há face ou aresta escolhida fora delas.</summary>
    private IReadOnlyList<int> ChosenRegions() => _partFeatures is { } f && _partEdges.Count == 0 && _pickedRegions.Count > 0
        && _partSelection.SetEquals(_pickedRegions.SelectMany(r => PartRegions.PickFaces(f, NamedRegions.Regions[r]))) ? [.. _pickedRegions.Order()] : [];

    /// <summary>A região escolhida inteira, sozinha; null = a escolha é outra.</summary>
    private int? ChosenRegion() => ChosenRegions() is [var one] ? one : null;

    /// <summary>A linha da região escolhida na árvore, se foi por ela que a escolha entrou.</summary>
    private TreeViewItem? RevealRegion()
    {
        if (_regionRow is not { } at || !_sections.ContainsKey(RegionSection))
        {
            return null;
        }

        Open(RegionSection);
        return _regionRows.FirstOrDefault(r => r.Value == at).Key;
    }

    private bool IsRegionRow(TreeViewItem item) => _regionRows.ContainsKey(item);

    /// <summary>Painel Geometria com a região: nome, medidas, por onde abre e Renomear. False = a escolha não é uma região.</summary>
    private bool RegionTitle()
    {
        IReadOnlyList<PartRegion> regions = NamedRegions.Regions;
        IReadOnlyList<int> chosen = ChosenRegions();
        if (chosen.Count == 0)
        {
            return false;
        }

        if (chosen.Count > 1)
        {
            PropsPanel.Children.Add(new TextBlock { Text = $"{chosen.Count} regiões: {PartRegions.And([.. chosen.Select(r => regions[r].Name)])}", FontSize = 13, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
            foreach (int other in chosen.Where(c => MarkOf(c)?.State == RegionState.OtherSide))
            {
                PropsPanel.Children.Add(UiKit.StatusNote($"{regions[other].Name}: {CamWarning.LowerFirst(MarkOf(other)!.Why)}", "pending"));
            }

            return true;
        }

        int at = chosen[0];

        PartRegion r = regions[at];
        PropsPanel.Children.Add(new TextBlock { Text = $"{r.Name} · {PartRegions.MeasuresText(regions, r)}", FontSize = 13, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
        PropsPanel.Children.Add(RegionNameLine.Create("Abre " + PartRegions.OpensText(regions, r), r.Name, r.AutoName, typed => RenameRegion(at, typed)));
        if (MarkOf(at) is { Why.Length: > 0 } mark)
        {
            PropsPanel.Children.Add(UiKit.StatusNote(mark.Why, mark.State == RegionState.Done ? "ok" : "pending"));
        }

        return true;
    }
}
