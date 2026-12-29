using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Rendering;
using CncStudio.Core.Scene;
using CncStudio.Core.Simulation;
using CncStudio.Core.Trajectory;

namespace CncStudio.App.Modules;

/// <summary>
/// CAM-STOCK-02: bruto depois de cada operação de fresa. O Core (<see cref="CamStockTimeline"/>) calcula fora da tela, numa cópia
/// do trabalho; aqui ficam o selo de cada operação na árvore, o material no 3D, a seção das propriedades e a chave da faixa.
/// Nada vai para o arquivo nem para o G-code. Simulação é verificação, nunca garantia.
/// </summary>
public partial class JobView
{
    private CamStockTimeline? _stockTimeline;
    private CancellationTokenSource? _stockCancel;
    private int _stockVersion;
    private int _stockSceneVersion;
    private bool _stockBusy;

    /// <summary>CAM-ADAPT-01c: por que o bruto por operação não pôde ser calculado (trabalho com campo inválido); null = sem problema.</summary>
    private string? _stockProblem;
    private bool _stockOn = true;
    private readonly Dictionary<int, Border> _stockChips = [];
    private StackPanel? _stockSection;

    /// <summary>Chave "Bruto por operação" vinda das preferências do app (nasce ligada).</summary>
    public bool StockSteps
    {
        get => _stockOn;
        set
        {
            _stockOn = value;
            SyncStockToggle();
            Refresh(keep: true);
        }
    }

    /// <summary>Guarda a chave nas preferências do app (nunca no trabalho).</summary>
    public Action<bool>? SaveStockSteps { get; set; }

    private void InitStock()
    {
        StockStepsToggle.IsCheckedChanged += (_, _) =>
        {
            bool on = StockStepsToggle.IsChecked == true;
            if (on == _stockOn)
            {
                return;
            }

            _stockOn = on;
            SyncStockToggle();
            SaveStockSteps?.Invoke(on);
            Refresh(keep: true);
        };
        Scene3D.StepChanged += (_, _) =>
        {
            ForgetLeftoverJump();
            UpdateStockScene();
        };
        SyncStockToggle();
        InitStart();
        InitCompare();
    }

    private void SyncStockToggle()
    {
        CamShell.ShowToggle(StockStepsToggle, "Bruto por operação", _stockOn, "Ligado", "Desligado", _stockOn
            ? "Calcula o bruto depois de cada operação (fora da tela). Clique numa operação para ver no 3D. Desligue para voltar ao 3D de antes."
            : "Ligue para calcular o bruto depois de cada operação e ver no 3D.");
    }

    /// <summary>Cópia do trabalho para calcular fora da tela.</summary>
    private CamJob CopyJob()
    {
        JobLoadResult again = CamJobJson.FromJson(CamJobJson.ToJson(CamFixtures.Alone(_job)));
        if (!again.Ok)
        {
            throw new InvalidOperationException(again.Error);
        }

        CamJob copy = again.Job!;
        copy.PartMesh = _job.PartMesh; // CAM-3D-01: a malha não vai para o arquivo
        copy.FinePart = _job.FinePart;
        copy.Carried = _job.Carried;
        copy.Contours.Clear();
        copy.Contours.AddRange(_job.Contours);
        return copy;
    }

    /// <summary>A peça 3D na posição do trabalho (null = sem ela).</summary>
    private TriangleMesh? PlacedPart => _partMesh is { } pm && _job.PartStep?.Path == pm.Path ? pm.Placed : null;

    /// <summary>Recalcula o bruto por operação depois de cada mudança (cancela o cálculo anterior; só da operação mudada em diante).</summary>
    private async void StartStock()
    {
        int version = ++_stockVersion;
        _stockCancel?.Cancel();
        _stockCancel = null;
        if ((!_stockOn && !UsesStockStart) || _job.Operations.Count == 0)
        {
            _stockTimeline = null;
            ForgetCompare();
            _stockBusy = false;
            ShowStockStates();
            UpdateStockScene();
            return;
        }

        if (FinePending)
        {
            // STEP-PRECISAO-01: falta a trajetória do acabamento 3D; o cálculo começa quando a leitura fina voltar (ReadFinePart)
            _stockBusy = true;
            ShowStockStates();
            return;
        }

        // cópia do trabalho feita aqui, na tela: o cálculo roda em outra thread
        CamJob copy;
        try
        {
            copy = CopyJob();
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            _stockTimeline = null;
            _stockProblem = e.Message; // antes ficava "calculando…" para sempre
            ForgetCompare();
            _stockBusy = false;
            ApplyStartBuild();
            ShowStockStates();
            UpdateStockScene();
            return;
        }

        MachineProfile? machine = MachineSource?.Invoke();
        ToolBank? bank = ActiveBank;
        CamStockTimeline? previous = _stockTimeline;
        // peça STEP na posição (a mesma do 3D); sem ela não há comparação
        TriangleMesh? partMesh = PlacedPart;
        _stockProblem = null;
        var cancel = new CancellationTokenSource();
        _stockCancel = cancel;
        _stockBusy = true;
        ShowStockStates();
        try
        {
            await Task.Delay(250, cancel.Token); // digitação seguida: espera parar
            (CamStockTimeline result, CamStockCompare? compare, IReadOnlyList<CamStockCompareSummary>? summary, LeftoverOfJob? leftover, string? problem) = await Task.Run(() =>
            {
                CamStockTimeline t = CamStockTimeline.Compute(copy, machine, bank, SimulationFactory.DesktopCells, previous, cancel.Token);
                // CAM-STOCK-03b: peça × bruto no mesmo cálculo (rápido perto da simulação); o Summary mexe no material, por isso o lock
                lock (t)
                {
                    CamStockCompare? c = CamStockCompare.Create(t, copy, partMesh, out string? why);
                    return (t, c, c?.Summary(), c is null ? null : LeftoverOfJob.Create(t, copy, c), why);
                }
            }, cancel.Token);
            if (version != _stockVersion)
            {
                return;
            }

            _stockTimeline = result;
            _compare = compare;
            _compareSummary = summary;
            _leftover = leftover;
            _compareProblem = problem;
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            if (version != _stockVersion)
            {
                return;
            }

            _stockTimeline = null; // sem bruto por operação: o resto da tela continua igual
            ForgetCompare();
        }

        _stockBusy = false;
        // CAM-AR-01b: o programa sai do bruto calculado (ou do digitado, com aviso, quando o cálculo falhou)
        ApplyStartBuild();
        ShowStockStates();
        UpdateStockScene();
    }

    /// <summary>Estado do bruto da operação para o selo: texto, tipo de cor e dica.</summary>
    private (string Text, string Kind, string Tip)? StockBadge(int index)
    {
        if (!_stockOn || index >= _job.Operations.Count || !_job.Operations[index].Enabled)
        {
            return null;
        }

        if (!_stockBusy && _stockProblem is { } why)
        {
            return ("sem estado", "pending", "Bruto por operação não calculado: " + why);
        }

        if (_stockBusy || _stockTimeline is null || index >= _stockTimeline.States.Count)
        {
            return ("calculando…", "info", "Bruto por operação: calculando fora da tela.");
        }

        CamStockState s = _stockTimeline.States[index];
        if (s.Status == CamStockStatus.Ready && CompareBadge(index) is { } verdict)
        {
            return verdict;
        }

        return s.Status switch
        {
            CamStockStatus.Ready => ("bruto ✓", "ok", $"Bruto depois desta operação calculado.\nTirou {Cm3(s.RemovedVolume)}; sobra {Cm3(s.Volume)}."),
            CamStockStatus.NoState when s.Reason?.StartsWith("Operação ", StringComparison.Ordinal) == true
                && s.Reason.EndsWith("anterior sem estado.", StringComparison.Ordinal) => ("sem estado", "neutral", s.Reason),
            CamStockStatus.NoState => ("sem estado", "pending", "Sem bruto depois desta operação: " + s.Reason),
            _ => null,
        };
    }

    /// <summary>Selo do bruto na linha "Bruto" da operação aberta (CAM-ARVORE-01).</summary>
    private void AddStockChip(int index, DockPanel row)
    {
        var text = new TextBlock { FontSize = 10, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        var chip = new Border
        {
            Child = text,
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(6, 0),
            Margin = new Thickness(6, 1, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        // CAM-AR-01b: selo "parte em Z…" ao lado, na mesma linha
        var cell = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
        cell.Children.Add(chip);
        cell.Children.Add(MakeStartChip(index));
        DockPanel.SetDock(row.Children[^1], Dock.Left);
        row.Children.Add(cell);
        _stockChips[index] = chip;
        PaintStockChip(index, chip);
    }

    private void PaintStockChip(int index, Border chip)
    {
        if (StockBadge(index) is not { } b)
        {
            chip.IsVisible = false;
            return;
        }

        (IBrush fg, IBrush bg) = b.Kind == "info" ? (CamColors.SelectBrush, CamColors.SelectBgBrush) : UiKit.Status(b.Kind);
        chip.IsVisible = true;
        chip.Background = bg;
        ((TextBlock)chip.Child!).Text = b.Text;
        ((TextBlock)chip.Child!).Foreground = fg;
        ToolTip.SetTip(chip, b.Tip);
    }

    /// <summary>Selos, seção das propriedades e rodapé depois de um cálculo (sem refazer a árvore).</summary>
    private void ShowStockStates()
    {
        ShowWarnings();
        // FRESA-VALIDAR-01: o comparativo terminou (ou foi esquecido): o painel Validar aberto se refaz
        if (_validarOpen && !_stockBusy)
        {
            BuildProps();
        }

        foreach ((int index, Border chip) in _stockChips)
        {
            PaintStockChip(index, chip);
        }

        FillStockSection();
        FillCompareTab();
        PaintStartChips();
        FillStartSection();
        FillRestResult();
        FillLapSummary();
        RestStockReady();
        UpdateStockStatus();
        SyncCompareToggle();
    }

    private void UpdateStockStatus()
    {
        if (!_stockOn || _job.Operations.Count == 0)
        {
            StatusStock.Text = "";
            return;
        }

        if (!_stockBusy && _stockProblem is not null)
        {
            StatusStock.Text = "Bruto por operação: não calculado (veja a operação)";
            return;
        }

        if (_stockBusy || _stockTimeline is null)
        {
            StatusStock.Text = "Bruto por operação: calculando…";
            return;
        }

        if (_stockTimeline.Problem is { } problem)
        {
            StatusStock.Text = "Bruto por operação: " + problem.TrimEnd('.');
            return;
        }

        int ready = _stockTimeline.States.Count(s => s.Status == CamStockStatus.Ready);
        int none = _stockTimeline.States.Count(s => s.Status == CamStockStatus.NoState);
        StatusStock.Text = $"Bruto por operação: {ready} calculad{(ready == 1 ? "o" : "os")}" + (none > 0 ? $", {none} sem estado" : "");
    }

    /// <summary>Seção "Bruto depois desta operação" no fim das propriedades da operação.</summary>
    private void AddStockSection(int index)
    {
        _stockSection = null;
        if (!_stockOn)
        {
            return;
        }

        _stockSection = new StackPanel { Spacing = 4, Tag = index, Margin = new Thickness(0, 8, 0, 0) };
        OpPanel.Children.Add(_stockSection);
        FillStockSection();
    }

    private void FillStockSection()
    {
        if (_stockSection is not { Tag: int index } panel)
        {
            return;
        }

        panel.Children.Clear();
        panel.Children.Add(new TextBlock { Text = "BRUTO DEPOIS DESTA OPERAÇÃO", FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = CamColors.MutedBrush });
        panel.Opacity = _shownPending ? 0.75 : 1;
        if (_shownPending)
        {
            panel.Children.Add(new TextBlock { Text = "Conta de antes das mudanças", FontSize = 12, FontWeight = FontWeight.SemiBold, Foreground = CamColors.PendingBrush });
        }

        if (StockBadge(index) is not { } badge)
        {
            panel.Children.Add(new TextBlock { Text = "Operação desligada: o bruto passa igual.", FontSize = 12, Opacity = 0.75, TextWrapping = TextWrapping.Wrap });
            return;
        }

        CamStockState? s = !_stockBusy && _stockTimeline is { } t && index < t.States.Count ? t.States[index] : null;
        panel.Children.Add(Line("Estado", badge.Text));
        if (s is { Status: CamStockStatus.Ready })
        {
            panel.Children.Add(Line("Material tirado", Cm3(s.RemovedVolume)));
            panel.Children.Add(Line("Sobra no bruto", Cm3(s.Volume)));
            panel.Children.Add(Line("Motor", _stockTimeline!.UsesVoxels ? "voxels" : "grade de alturas"));
            panel.Children.Add(Line("Cálculo", s.Reused ? "reaproveitado" : s.Elapsed.TotalSeconds < 0.1 ? "menos de 0,1 s" : $"{s.Elapsed.TotalSeconds:0.0} s".Replace('.', ',')));
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Margin = new Thickness(0, 4, 0, 0) };
            var before = new Button { Content = "Ver antes", Padding = new Thickness(10, 3), FontSize = 12 };
            var after = new Button { Content = "Ver depois", Padding = new Thickness(10, 3), FontSize = 12 };
            before.Click += (_, _) => ShowStockStep(StockStep.Before);
            after.Click += (_, _) => ShowStockStep(StockStep.After);
            buttons.Children.Add(before);
            buttons.Children.Add(after);
            panel.Children.Add(buttons);
        }
        else if (s is { Reason: { } reason })
        {
            panel.Children.Add(new TextBlock { Text = reason, FontSize = 12, Opacity = 0.8, TextWrapping = TextWrapping.Wrap });
        }

        panel.Children.Add(UiKit.StatusNote("Verificação, nunca garantia: recalculado ao abrir e a cada mudança (só da operação mudada em diante). Nada vai para o arquivo nem para o G-code.", "neutral"));
    }

    private static Grid Line(string label, string value)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        g.Children.Add(new TextBlock { Text = label, FontSize = 12, Foreground = CamColors.MutedBrush, VerticalAlignment = VerticalAlignment.Center });
        var v = new TextBlock { Text = value, FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(v, 1);
        g.Children.Add(v);
        return g;
    }

    private void ShowStockStep(StockStep step)
    {
        if (View3DButton.IsChecked != true)
        {
            View3DButton.IsChecked = true;
        }

        Scene3D.ChooseStep(step);
    }

    private static string Cm3(double mm3) => (mm3 / 1000).ToString("0.0", System.Globalization.CultureInfo.GetCultureInfo("pt-BR")) + " cm³";

    /// <summary>
    /// 3D: com a chave ligada, uma operação escolhida e estado, mostra o material depois (ou antes) dela; senão o 3D de antes.
    /// A malha é montada fora da tela; um pedido novo descarta o anterior.
    /// </summary>
    // CAM-VISTA3D-01: região de onde a operação escolhida tirou material (malha pronta para um cálculo do bruto e uma operação)
    private (CamStockTimeline Timeline, int Op, bool Volume, SolidMesh? Mesh)? _region;
    private int _regionVersion;

    /// <summary>Região pronta da operação escolhida; null enquanto calcula, sem bruto por operação ou quando ela não tirou material.</summary>
    private SolidMesh? SelectedRegion() =>
        _stockOn && !_stockBusy && _region is { } r && ReferenceEquals(r.Timeline, _stockTimeline) && r.Op == RegionOp() ? r.Mesh : null;

    private const int AllOps = -1;

    /// <summary>Operação que o 3D pinta: a escolhida, ou <see cref="AllOps"/> com "Todas as operações" no chip Pintar.</summary>
    private int? RegionOp() => Scene3D.Options.PaintAll ? AllOps : SelectedOp();

    /// <summary>Monta fora da tela a região da operação escolhida e pinta quando fica pronta.</summary>
    private async void UpdateRegion()
    {
        int version = ++_regionVersion;
        bool volume = Scene3D.Options.RemovedVolume;
        if (!_stockOn || _stockBusy || _stockTimeline is not { } timeline || RegionOp() is not { } op || View3DButton.IsChecked != true
            || (_region is { } r && ReferenceEquals(r.Timeline, timeline) && r.Op == op && r.Volume == volume))
        {
            return;
        }

        SolidMesh? mesh = null;
        uint[] colors = [.. Enumerable.Range(0, _job.Operations.Count).Select(i => MillJobSceneView.Linear(OpColor(i)))];
        try
        {
            mesh = await Task.Run(() => op == AllOps ? timeline.AllRemoved(colors, volume)
                : volume ? timeline.RemovedVolumeMesh(op, colors[op]) : timeline.RemovedSurface(op, colors[op]));
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            // sem a região, fica a geometria da operação
        }

        if (version == _regionVersion)
        {
            _region = (timeline, op, volume, mesh);
            ShowPartInScene();
        }
    }

    private async void UpdateStockScene()
    {
        UpdateRegion();
        int version = ++_stockSceneVersion;
        CamStockTimeline? timeline = _stockTimeline;
        // com todas pintadas, o material é o do fim do programa
        bool all = Scene3D.Options.PaintAll;
        int? lastReady = timeline is { States.Count: > 0 } ? timeline.States.ToList().FindLastIndex(s => s.Status == CamStockStatus.Ready) is >= 0 and var last ? last : null : null;
        int? op = all ? lastReady : SelectedOp() ?? (_leftoverOn ? lastReady : null); // Ver sobra sem operação escolhida: fim do programa
        bool on = _stockOn && timeline is not null && !_stockBusy && op is { } o && o < timeline.States.Count && View3DButton.IsChecked == true;
        Scene3D.StepBarVisible = _stockOn && _job.Operations.Count > 0 && View3DButton.IsChecked == true;
        Scene3D.StepsVisible = !all && SelectedOp() is not null;
        if (!on || timeline!.States[op!.Value].Status == CamStockStatus.NoState)
        {
            ClearCompareScene();
            ShowWholeStock(version);
            return;
        }

        int index = all ? op.Value : Scene3D.Step switch { StockStep.Whole => -1, StockStep.Before => op.Value - 1, _ => op.Value };
        CamLeftover? leftover = _compareOn || _leftoverOn ? _leftover?.Source : null;
        if (leftover is not null && _compareView == CompareView.Final)
        {
            // fim do programa: o material e as cores são os da última operação com estado
            index = timeline.States.Count - 1;
        }

        if (index < 0 || !timeline.States.Take(index + 1).Any(s => s.Status == CamStockStatus.Ready))
        {
            ClearCompareScene();
            ShowWholeStock(version);
            return;
        }

        Core.Geometry.Point3 zero = CamJobZero.Position(_job) ?? default;
        IReadOnlyList<SceneObjectState>? material = null;
        CamLeftoverScene? overlay = null;
        CamLeftoverResult? result = null;
        bool view = _leftoverOn;
        try
        {
            (material, overlay, result) = await Task.Run(() => MaterialAndLeftover(timeline, leftover, index, view));
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            material = null;
            overlay = null;
            result = null;
        }

        if (version == _stockSceneVersion)
        {
            Scene3D.SetMaterial(material, zero);
            Scene3D.SetCompare(overlay, zero);
            _leftoverShown = result;
            FillCompareTab();
        }
    }

    private (string Key, StockSolid Box, IReadOnlyList<SceneObjectState> Mesh)? _carriedMesh;

    /// <summary>
    /// Bruto antes de qualquer operação: o sólido que o 3D já desenha ou, com a sobra de outra fixação que não é um bloco, a forma dela
    /// (CAM-FIXACOES-02). Aparece mesmo sem zero, sem operação e com o bruto por operação desligado: serve para pôr a peça na posição.
    /// </summary>
    private async void ShowWholeStock(int version)
    {
        if (_job.Carried is not { } carried || CamJobStock.Check(_job).Solid is not { } box)
        {
            Scene3D.SetMaterial(null, default);
            return;
        }

        if (_carriedMesh is not { } made || made.Key != carried.Key || made.Box != box)
        {
            IReadOnlyList<SceneObjectState>? mesh = null;
            try
            {
                mesh = await Task.Run<IReadOnlyList<SceneObjectState>>(() =>
                {
                    var tiles = new VoxelMesh(carried.Voxels(box));
                    return [.. tiles.Update().Select(i => new SceneObjectState($"material/{i}", SceneRole.Material, tiles.Tile(i), 0, default, true))];
                });
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                // sem a forma, fica o bloco com as medidas
            }

            if (version != _stockSceneVersion)
            {
                return;
            }

            if (mesh is null)
            {
                Scene3D.SetMaterial(null, default);
                return;
            }

            _carriedMesh = made = (carried.Key, box, mesh);
        }

        Scene3D.SetMaterial(made.Mesh, default);
    }

    private void ClearCompareScene()
    {
        Scene3D.SetCompare(null, default);
        _leftoverShown = null;
        FillCompareTab();
    }

    /// <summary>Esquece a comparação (sem bruto por operação, ou cálculo que falhou).</summary>
    private void ForgetCompare()
    {
        _compare = null;
        _compareSummary = null;
        _leftover = null;
        _leftoverShown = null;
        _compareProblem = null;
        _compareFocus = null;
    }

    /// <summary>Malha do material depois da operação <paramref name="index"/> (−1 = bruto inteiro). Um cálculo de cada vez por bruto.</summary>
    private static IReadOnlyList<SceneObjectState>? MaterialAfter(CamStockTimeline timeline, int index)
    {
        ToolPath? path = timeline.States.FirstOrDefault(s => s.Path is not null)?.Path;
        if (path is null)
        {
            return null;
        }

        lock (timeline)
        {
            if (!timeline.ShowAfter(index))
            {
                return null;
            }

            SimulationScene scene = (timeline.Solid ?? timeline.Voxels) is { } voxels
                ? SimulationScene.ForVoxels(voxels, path, timeline.Profiles)
                : SimulationScene.ForMill(timeline.Map!, path, timeline.Profiles);
            return [.. scene.Snapshot().Objects.Where(o => o.Role == SceneRole.Material)];
        }
    }
}
