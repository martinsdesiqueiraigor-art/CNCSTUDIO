using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using CncStudio.Core;
using CncStudio.Core.Cam;

namespace CncStudio.App.Modules;

/// <summary>
/// CAM-AR-01b: "começar no material" na tela (referência: Fusion, aba Heights, "Top Height from Stock top" e "Feed Height").
/// O Core (<see cref="CamStockStart"/>) decide as alturas; aqui ficam a escolha na aba Alturas, o selo da árvore, a chave da faixa
/// para operações novas e o programa feito a partir do bruto por operação calculado fora da tela (a tela nunca simula).
/// Enquanto o cálculo não volta, o programa fica "calculando o material" e não sai (Enviar e Copiar travados).
/// </summary>
public partial class JobView
{
    private const string StartPendingTitle = "Código CNC: calculando o material… (começar no material)";

    private bool _startPending;
    private bool _newOpsFromStock;
    private StackPanel? _startSection;
    private readonly Dictionary<int, Border> _startChips = [];

    /// <summary>Alguma operação ligada começa no material: o programa sai do bruto por operação.</summary>
    // CAM-RESTO-01: o desbaste de resto também sai do bruto por operação, calculado em ordem
    private bool UsesStockStart => CamJobBuilder.InOrder(_job);

    /// <summary>Chave "Operações novas: começar no material" vinda das preferências do app (nasce desligada).</summary>
    public bool NewOpsFromStock
    {
        get => _newOpsFromStock;
        set
        {
            _newOpsFromStock = value;
            SyncStartToggle();
        }
    }

    /// <summary>Guarda a chave nas preferências do app (nunca no trabalho).</summary>
    public Action<bool>? SaveNewOpsFromStock { get; set; }

    private void InitStart()
    {
        NewOpsStockToggle.IsCheckedChanged += (_, _) =>
        {
            bool on = NewOpsStockToggle.IsChecked == true;
            if (on == _newOpsFromStock)
            {
                return;
            }

            _newOpsFromStock = on;
            SyncStartToggle();
            SaveNewOpsFromStock?.Invoke(on);
        };
        SyncStartToggle();
    }

    private void SyncStartToggle()
    {
        CamShell.ShowToggle(NewOpsStockToggle, "Novas no material", _newOpsFromStock, "Ligado", "Desligado",
            "Operações novas (Faceamento, Contorno, Bolsão) nascem com \"Topo a partir de: Material\": começam no bruto que sobrou das operações anteriores. "
            + "Muda o G-code; confira na simulação. As operações que já existem não mudam.");
    }

    /// <summary>Operações criadas a partir de <paramref name="before"/>: nascem com a escolha da faixa (só onde vale).</summary>
    private void MarkNewOps(int before)
    {
        if (!_newOpsFromStock)
        {
            return;
        }

        for (int k = Math.Max(0, before); k < _job.Operations.Count; k++)
        {
            CamOperationSpec s = _job.Operations[k];
            if (CamStockStart.Applies(s.Kind) && s.Face is null)
            {
                _job.Operations[k] = s with { TopFromStock = true };
            }
        }
    }

    /// <summary>Programa do Refresh: com "começar no material", o digitado só para a árvore até o cálculo voltar.</summary>
    private JobBuild BuildNow(MachineProfile? machine)
    {
        _startPending = UsesStockStart;
        return _startPending ? CamJobBuilder.BuildFrom(_job, machine, null, ActiveBank) : CamJobBuilder.Build(_job, machine, ActiveBank);
    }

    /// <summary>
    /// CAM-ARVORE-02: desbaste de resto esperando o bruto das operações anteriores, ou acabamento 3D esperando a leitura fina da peça. Até o cálculo voltar não é erro nem falta: a trajetória
    /// ainda vai sair.
    /// </summary>
    private bool WaitsStock(int index) => index < _build.Items.Count && index < _job.Operations.Count && _job.Operations[index].Enabled
        && ((_startPending && CamJobBuilder.WaitsRest(_build.Items[index])) || CamJobBuilder.WaitsFine(_build.Items[index]));

    /// <summary>O bruto por operação voltou (ou falhou): refaz o programa a partir dele, sem simular na tela.</summary>
    private void ApplyStartBuild()
    {
        if (!UsesStockStart)
        {
            return;
        }

        MachineProfile? machine = MachineSource?.Invoke();
        CamStockTimeline? t = _stockTimeline is { } tl && tl.Items.Count == _job.Operations.Count ? tl : null;
        _build = CamJobBuilder.BuildFrom(_job, machine, t, ActiveBank);
        _builtWith = DataStamp.OfMachine(machine);
        _startPending = false;
        ShowBuildOutput();
        StartTimes();
        UpdateStatus();
        UpdatePreview();
        Update3D();
        FillStartSection();
    }

    /// <summary>"Começar no material" desta operação no último cálculo (null sem cálculo ou sem estado).</summary>
    private CamStockState? StartState(int index) =>
        !_startPending && !_stockBusy && _stockTimeline is { } t && index < t.States.Count && t.Items.Count == _job.Operations.Count ? t.States[index] : null;

    /// <summary>Selo da árvore: "parte em Z…" quando ajustada; nada quando a operação não pede.</summary>
    private (string Text, string Kind, string Tip)? StartBadge(int index)
    {
        // CAM-FURO-02: selo do furo passante ("passa 1" ou saída vazia)
        if (index < _job.Operations.Count && _job.Operations[index] is { Enabled: true, Kind: JobOpKind.Drilling, Drill.TipThrough: true } drill)
        {
            return CamJobInfo.Unknown(drill, CamJobInfo.DrillExitField)
                ? ("● saída", "pending", "Furo passante: falta a saída abaixo do fundo.")
                : ($"passa {StartFmt(drill.Drill!.Exit)}", "info", "Furo passante: a ponta da broca passa do fundo; o Ø cheio passa a saída digitada.");
        }

        // CAM-LIMITE3D-01: selo da operação 3D com limite de área
        if (index < _job.Operations.Count && _job.Operations[index] is { Enabled: true, Kind: JobOpKind.Rough3D or JobOpKind.Finish3D, ContourIndex: >= 0, Surface3D: { } lim } limited)
        {
            string how = lim.Containment == BoundaryContainment.Inside ? "ferramenta inteira dentro" : "centro da ferramenta até o limite";
            return ("limite", "info", $"Corta só dentro {(JobGeometry.LimitName(_job, limited) is { } edge ? "da aresta da peça " + edge : $"do contorno {limited.ContourIndex + 1}")} ({how}, folga {StartFmt(lim.BoundaryOffset)} mm).");
        }

        // CAM-RESTO-01: selo do desbaste de resto
        if (index < _job.Operations.Count && _job.Operations[index] is { Enabled: true, PocketParams: { Rest: true, Strategy: PocketStrategy.Adaptive } } rest)
        {
            if (CamJobInfo.Unknown(rest, CamJobInfo.RestThinField))
            {
                return ("● sobra", "pending", "Desbaste de resto: falta \"ignorar resto mais fino que\".");
            }

            if (_startPending || _stockBusy)
            {
                return ("resto…", "info", "Desbaste de resto: calculando o bruto das operações anteriores.");
            }

            JobOpResult? item = index < _build.Items.Count ? _build.Items[index] : null;
            return item is { Ok: true }
                ? ("resto", "ok", "Corta só o que as operações acima deixaram.\n" + string.Join("\n", item.Result!.Operation!.Warnings.Where(w => w.StartsWith("Desbaste de resto:", StringComparison.Ordinal))))
                : ("sem resto", "bad", item?.Error ?? CamOperations.RestUnavailable);
        }

        // CAM-RESTO3D-01: idem para o resto 3D
        if (index < _job.Operations.Count && _job.Operations[index] is { Enabled: true, Surface3D.Rest: not null } rest3D)
        {
            JobOpResult? item = index < _build.Items.Count ? _build.Items[index] : null;
            int source = CamRest3D.SourceOf(_job, index);
            return CamJobInfo.MissingFields(rest3D).Count > 0 ? ("● resto", "pending", "Resto 3D: falta preencher " + string.Join(", ", CamJobInfo.MissingFields(rest3D)) + ".")
                : _startPending || _stockBusy ? ("resto…", "info", "Resto 3D: calculando o bruto das operações anteriores.")
                : item is { Ok: true } ? ("resto", "ok", $"Corta só a sobra da op. {source + 1}.") : ("sem resto", "bad", item?.Error ?? CamSurface3D.RestUnavailable);
        }

        if (index >= _job.Operations.Count || _job.Operations[index] is not { Enabled: true, TopFromStock: true })
        {
            return null;
        }

        if (_startPending || _stockBusy)
        {
            return ("mat.…", "info", "Começar no material: calculando o bruto das operações anteriores.");
        }

        CamStockState? st = StartState(index);
        if (st?.Start is { Adjusted: true } s)
        {
            return ($"Z{StartFmt(s.Levels.TopZ)} mat.", "ok", "Parte em Z" + StartFmt(s.Levels.TopZ) + " (começar no material).\n" + (st.StartNote ?? ""));
        }

        // CAM-ACHADOS-01: material no topo digitado não é pendência (nada a ajustar)
        return st is { Start: { Adjusted: false, Reason: null }, StartNote: null }
            ? ("digitado", "neutral", OnTypedTopNote)
            : ("digitado", "pending", st?.StartNote ?? "Começar no material não aplicado: gera pelo topo digitado.");
    }

    /// <summary>Selo "parte em Z…" (fica ao lado do selo do bruto, na segunda linha da operação).</summary>
    private Border MakeStartChip(int index)
    {
        var text = new TextBlock { FontSize = 10, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        var chip = new Border
        {
            Child = text,
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(6, 0),
            Margin = new Thickness(6, 1, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        _startChips[index] = chip;
        PaintStartChip(index, chip);
        return chip;
    }

    private void PaintStartChip(int index, Border chip)
    {
        if (StartBadge(index) is not { } b)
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

    private void PaintStartChips()
    {
        foreach ((int index, Border chip) in _startChips)
        {
            PaintStartChip(index, chip);
        }
    }

    /// <summary>Aba Alturas: "Topo a partir de: Digitado / Material" e os números do último cálculo.</summary>
    private void StartSection(int i, CamOperationSpec s)
    {
        _startSection = null;
        Section("Topo a partir de");
        if (!CamStockStart.Applies(s.Kind))
        {
            PropsPanel.Children.Add(StartNoteText("Começar no material vale só para Faceamento, Contorno e Bolsão. Aqui o topo é sempre o digitado."));
            return;
        }

        if (s.Face is not null)
        {
            PropsPanel.Children.Add(StartNoteText("Face girada: o topo fica o digitado (começar no material vale nas operações de topo, também com o bruto em voxel)."));
            return;
        }

        Pick(i, "Topo", ["Digitado", "Material (bruto que sobrou)"], s.TopFromStock ? 1 : 0, (x, n) => x with { TopFromStock = n == 1 }, rebuild: true);
        if (!s.TopFromStock)
        {
            return;
        }

        _startSection = new StackPanel { Spacing = 3, Tag = i };
        PropsPanel.Children.Add(_startSection);
        FillStartSection();
    }

    private void FillStartSection()
    {
        if (_startSection is not { Tag: int index } panel)
        {
            return;
        }

        panel.Children.Clear();
        if (_shownPending)
        {
            panel.Children.Add(StartNoteText("Os números daqui saem depois do OK."));
            return;
        }

        if (_startPending || _stockBusy)
        {
            panel.Children.Add(StartNoteText("Calculando o bruto das operações anteriores…"));
            return;
        }

        CamStockState? st = StartState(index);
        if (st?.Start is { } s && s.Adjusted)
        {
            Row(panel, "Topo do material aqui", StartFmt(s.Levels.TopZ), UiKit.Status("ok").Fg);
            Row(panel, "Folga de segurança", StartFmt(s.Clearance), null);
            Row(panel, "Altura de avanço", StartFmt(s.Levels.ClearanceZ), CamColors.AccentBrush);
            Row(panel, "Passes em Z", $"{s.PassesBefore} → {s.PassesAfter}", null);
            panel.Children.Add(StartNoteText($"Folga = {StartFmt(CamStockStart.BaseClearance)} mm + célula do bruto. Passes contados do topo do material. "
                + (s.FromOperation < 0 ? "Pelo bruto inicial." : $"Pelo bruto depois da operação {s.FromOperation + 1}.") + " Acima do material nada é cortado."));
        }
        else
        {
            panel.Children.Add(st is { Start: { Adjusted: false, Reason: null }, StartNote: null }
                ? UiKit.StatusNote(OnTypedTopNote, "neutral")
                : UiKit.StatusNote(st?.StartNote ?? "Começar no material não aplicado: gera pelo topo digitado.", "pending"));
        }

        panel.Children.Add(UiKit.StatusNote("Isto muda o G-code. Verificação, nunca garantia: o bruto é o simulado e deve ser igual ao da máquina.", "pending"));
    }

    private static void Row(StackPanel panel, string label, string value, IBrush? color)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        g.Children.Add(new TextBlock { Text = label, FontSize = 12, Opacity = 0.85 });
        var v = new TextBlock { Text = value, FontSize = 12, FontFamily = new FontFamily("monospace") };
        if (color is not null)
        {
            v.Foreground = color;
        }

        Grid.SetColumn(v, 1);
        g.Children.Add(v);
        panel.Children.Add(g);
    }

    private const string OnTypedTopNote = "O material já está no topo digitado nesta área: nada a ajustar.";

    private static TextBlock StartNoteText(string text) => new() { Text = text, Opacity = 0.65, FontSize = 11, TextWrapping = TextWrapping.Wrap };

    private static string StartFmt(double v) => v.ToString("0.###", System.Globalization.CultureInfo.GetCultureInfo("pt-BR"));
}
