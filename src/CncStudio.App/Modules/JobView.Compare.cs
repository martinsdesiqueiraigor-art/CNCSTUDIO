using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;
using CncStudio.Core.Scene;
using CncStudio.Core.Simulation;

namespace CncStudio.App.Modules;

/// <summary>
/// CAM-STOCK-03b: peça × bruto na tela. O Core (<see cref="CamStockCompare"/>) compara o bruto simulado com a peça STEP fora da tela;
/// aqui ficam as cores no 3D (gouge vermelho; a sobra fica em "Ver sobra", CAM-SOBRA-01), o selo de cada operação, a aba Verificação, o erro no console e a chave.
/// Só mostra: nada vai para o arquivo nem para o G-code. Verificação indicativa, nunca garantia.
/// </summary>
public partial class JobView
{
    /// <summary>Cor do gouge (cortou além da peça) no 3D e nas dicas.</summary>
    internal const uint GougeColor = 0xE05A5A;

    private enum CompareView
    {
        /// <summary>Bruto depois da operação escolhida na árvore.</summary>
        Operation,

        /// <summary>Bruto depois da última operação (fim do programa).</summary>
        Final,
    }

    private bool _compareOn = true;
    private CompareView _compareView = CompareView.Operation;
    private CamStockCompare? _compare;
    private IReadOnlyList<CamStockCompareSummary>? _compareSummary;
    private string? _compareProblem;
    private CompareRegion? _compareFocus;
    private StackPanel? _compareTab;

    /// <summary>Chave "Peça × bruto" vinda das preferências do app (nasce ligada).</summary>
    public bool StockCompare
    {
        get => _compareOn;
        set
        {
            _compareOn = value;
            OnCompareChanged();
        }
    }

    /// <summary>Guarda a chave nas preferências do app (nunca no trabalho).</summary>
    public Action<bool>? SaveStockCompare { get; set; }

    private void InitCompare()
    {
        StockCompareToggle.IsCheckedChanged += (_, _) => SetCompare(StockCompareToggle.IsChecked == true, save: true);
        Scene3D.LeftoverToggled += (_, on) => SetLeftoverView(on);
        SyncCompareToggle();
    }

    private void SetCompare(bool on, bool save)
    {
        if (on == _compareOn)
        {
            return;
        }

        _compareOn = on;
        if (save)
        {
            SaveStockCompare?.Invoke(on);
        }

        OnCompareChanged();
    }

    private void OnCompareChanged()
    {
        if (!_compareOn)
        {
            _compareFocus = null;
        }

        SyncCompareToggle();
        ShowStockStates();
        UpdateStockScene();
        ShowPartInScene();
    }

    /// <summary>Por que a comparação não está disponível agora (null = disponível).</summary>
    private string? CompareUnavailable()
    {
        if (!_stockOn)
        {
            return "Ligue o bruto por operação para comparar com a peça.";
        }

        if (_job.PartStep is null)
        {
            return CamStockCompare.NoPart;
        }

        return _stockBusy ? null : _compareProblem;
    }

    private void SyncCompareToggle()
    {
        string? why = CompareUnavailable();
        StockCompareToggle.IsChecked = _compareOn;
        StockCompareToggle.Content = "Peça × bruto: " + (_compareOn ? "Ligada" : "Desligada");
        ToolTip.SetTip(StockCompareToggle, why is null
            ? "Compara o bruto de cada operação com a peça STEP: gouge (cortou além) e sobra (material que ficou). Indicativo, nunca garantia."
            : "Sem comparação agora: " + why);
        if (why is not null && !_stockBusy)
        {
            SetLeftoverView(false);
        }

        Scene3D.SyncLeftoverChip(_leftoverOn, why is null, why);
    }

    /// <summary>Selo da comparação para a operação (texto, tipo de cor, dica) ou null para ficar com o selo do bruto.</summary>
    private (string Text, string Kind, string Tip)? CompareBadge(int index)
    {
        if (!_compareOn || _compare is null || _compareSummary is not { } list || index >= list.Count)
        {
            return null;
        }

        CamStockCompareSummary s = list[index];
        return s.Verdict switch
        {
            CamStockVerdict.Gouge => ("gouge", "bad", $"Cortou além da peça: {Cm3(s.GougeVolume)} (indicativo, nunca garantia)."),
            CamStockVerdict.SmallGouge => ("gouge pequeno", "pending", $"Gouge desprezível: {Mm3(s.GougeVolume)} (diferença de malha ou de grade; confira na simulação)."),
            CamStockVerdict.Excess when _leftover?.After[index] is { Volume: > 0 } left => (LeftoverBadge, "pending",
                $"Sobra até aqui: {Volume(left.Volume)}, até {left.Height.ToString("0.0", Br)} mm de altura. É esperado no meio do programa."),
            CamStockVerdict.Excess => ("sem sobra", "ok", "Sem sobra medida nas áreas já usinadas (indicativo)."),
            CamStockVerdict.Ok => ("ok", "ok", "Dentro da tolerância da peça (indicativo)."),
            _ => null,
        };
    }

    /// <summary>Uma linha de erro por operação com gouge, para o console (nível Erro).</summary>
    private IEnumerable<string> CompareErrors()
    {
        if (!_compareOn || _compareSummary is not { } list)
        {
            yield break;
        }

        foreach (CamStockCompareSummary s in list.Where(x => x.Verdict == CamStockVerdict.Gouge))
        {
            string name = s.Index < _job.Operations.Count ? CamJobInfo.OpTitle(s.Index, _job.Operations[s.Index]) : $"Operação {s.Index + 1}";
            yield return $"Gouge na operação {name}: cortou {Cm3(s.GougeVolume)} além da peça (verificação indicativa, confira na simulação).";
        }
    }

    /// <summary>CAM-ACHADOS-02: uma linha por operação com gouge desprezível, para o console (nível Conferir).</summary>
    private IEnumerable<string> CompareChecks()
    {
        if (!_compareOn || _compareSummary is not { } list)
        {
            yield break;
        }

        foreach (CamStockCompareSummary s in list.Where(x => x.Verdict == CamStockVerdict.SmallGouge))
        {
            string name = s.Index < _job.Operations.Count ? CamJobInfo.OpTitle(s.Index, _job.Operations[s.Index]) : $"Operação {s.Index + 1}";
            yield return $"Gouge pequeno na operação {name}: {Mm3(s.GougeVolume)} além da peça (diferença de malha ou de grade): confira na simulação.";
        }
    }

    private static string Mm3(double mm3) => mm3.ToString("0.##", Br) + " mm³";

    /// <summary>Retângulo da região escolhida em "Ver no 3D", no referencial do desenho, para somar aos laços da cena.</summary>
    private IReadOnlyList<(IReadOnlyList<Point3> Points, uint Color)> CompareFocusLoops()
    {
        // CAM-VOXEL-01: com voxel, o topo do bruto em voxel
        if (!_compareOn || _compareFocus is not { } r || (_stockTimeline?.Map?.TopZ ?? _stockTimeline?.Voxels?.Bounds.Max.Z) is not { } top)
        {
            return [];
        }

        Point3 zero = CamJobZero.Position(_job) ?? default;
        double z = top + zero.Z;
        Point3[] box =
        [
            new(r.MinX + zero.X, r.MinY + zero.Y, z), new(r.MaxX + zero.X, r.MinY + zero.Y, z),
            new(r.MaxX + zero.X, r.MaxY + zero.Y, z), new(r.MinX + zero.X, r.MaxY + zero.Y, z),
        ];
        return [(box, GougeColor)];
    }

    // ---------------------------------------------------------------- aba Verificação

    /// <summary>Conteúdo da aba Verificação da operação (painel da aba que o <see cref="OpTabs"/> criou).</summary>
    private void AddCompareTab(int index, StackPanel panel)
    {
        _compareTab = panel;
        panel.Tag = index;
        FillCompareTab();
    }

    private void FillCompareTab()
    {
        if (_compareTab is not { Tag: int index } panel)
        {
            return;
        }

        panel.Children.Clear();
        panel.Children.Add(new TextBlock { Text = _compareView == CompareView.Final ? "SOBRA NO FIM DO PROGRAMA" : "SOBRA DEPOIS DESTA OPERAÇÃO", FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = CamColors.MutedBrush });
        var modes = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        modes.Children.Add(ModeButton("Desligada", !_compareOn, () => SetCompare(false, save: true)));
        modes.Children.Add(ModeButton("Esta operação", _compareOn && _compareView == CompareView.Operation, () => PickCompareView(CompareView.Operation)));
        modes.Children.Add(ModeButton("Fim do programa", _compareOn && _compareView == CompareView.Final, () => PickCompareView(CompareView.Final)));
        panel.Children.Add(modes);

        if (CompareUnavailable() is { } why)
        {
            panel.Children.Add(UiKit.StatusNote(why, "neutral"));
            panel.Children.Add(UiKit.StatusNote(CamStockCompare.Disclaimer, "neutral"));
            return;
        }

        if (!_compareOn)
        {
            panel.Children.Add(new TextBlock { Text = "Comparação desligada.", FontSize = 12, Opacity = 0.75 });
            return;
        }

        if (_stockBusy || _compare is null)
        {
            panel.Children.Add(new TextBlock { Text = "Calculando…", FontSize = 12, Opacity = 0.75 });
            return;
        }

        FillLeftoverTab(index, panel);
    }

    private static ToggleButton ModeButton(string text, bool on, Action pick)
    {
        var b = new ToggleButton { Content = text, IsChecked = on, Padding = new Thickness(8, 3), FontSize = 11, MinHeight = 24 };
        b.Click += (_, _) => pick();
        return b;
    }

    private void PickCompareView(CompareView view)
    {
        _compareFocus = null;
        _leftoverJump = null;
        _compareView = view;
        if (!_compareOn)
        {
            SetCompare(true, save: true);
            return;
        }

        UpdateStockScene();
        ShowPartInScene();
        FillCompareTab();
    }
}
