using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using CncStudio.Core.Editing;

namespace CncStudio.App;

/// <summary>
/// DESK-TEMA-01: topo com abas grandes (telas aprovadas em 19/12). Arquivo abre a página de arquivos; Editar, Dividida e
/// Simular mudam o modo da tela (salvo nas preferências); Config. abre o menu. Os botões da faixa antiga continuam com os
/// mesmos nomes, ações e atalhos, só mudaram de lugar (página Arquivo, barra do editor, Setup ▾ e ⋯).
/// </summary>
public partial class MainWindow
{
    private const string LayoutSplit = "Split";
    private const string LayoutEdit = "Edit";
    private const string LayoutSim = "Sim";


    private string _codeLayout = LayoutSplit;

    private void InitRibbon()
    {
        TabFileButton.Click += (_, _) => ShowFilePage(!FilePage.IsVisible);
        TabEditButton.Click += (_, _) => SetCodeLayout(LayoutEdit);
        TabSplitButton.Click += (_, _) => SetCodeLayout(LayoutSplit);
        TabSimButton.Click += (_, _) => SetCodeLayout(LayoutSim);

        // Os comandos da página Arquivo voltam para a tela do programa
        foreach (Button b in new[] { NewButton, OpenButton, SaveButton, SaveAsButton, SetupSheetButton, CompareButton })
        {
            b.Click += (_, _) => ShowFilePage(false);
        }

        // Máquina: o texto no topo abre o mesmo menu do combo de antes (Automático, Fresa, Torno)
        MachineAutoItem.Click += (_, _) => MachineCombo.SelectedIndex = 0;
        MachineMillItem.Click += (_, _) => MachineCombo.SelectedIndex = 1;
        MachineLatheItem.Click += (_, _) => MachineCombo.SelectedIndex = 2;
        AccountChip.Click += async (_, _) => await OpenAccountAsync();

        // ◂T e T▸: troca de ferramenta anterior ou a próxima (como no Code web)
        PrevToolButton.Click += (_, _) => JumpTool(next: false);
        NextToolButton.Click += (_, _) => JumpTool(next: true);

        // Estatísticas: alterna com o gráfico (botão na barra do gráfico)
        Graphics.StatisticsRequested += (_, _) => ShowStatistics(!StatisticsPane.IsVisible);
        StatsGraphTab.Click += (_, _) => ShowStatistics(false);
        StatsStatsTab.Click += (_, _) => ShowStatistics(true);
        StatsCompareTab.Click += (_, _) => CompareButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        StatsSheetButton.Click += (_, _) => SetupSheetButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        StatsCopyButton.Click += async (_, _) =>
        {
            if (Clipboard is { } clipboard && Statistics.SummaryText.Length > 0)
            {
                await clipboard.SetTextAsync(Statistics.SummaryText);
                AnalysisStatus.Text = "Resumo das estatísticas copiado.";
            }
        };

        // UI-C4: erros e avisos numa linha; a lista abre ao clicar (140 px, com a divisória de antes)
        DiagnosticsExpand.IsCheckedChanged += (_, _) => SetDiagnosticsOpen(DiagnosticsExpand.IsChecked == true);
        // UI-C2: painel do comando aberto ou recolhido, guardado nas preferências do app
        Graphics.CommandPanel.SetOpen(_settings.CodePanelOpen);
        Graphics.CommandPanel.OpenChanged += open =>
        {
            _settings.CodePanelOpen = open;
            _settings.Save();
        };
        // CODE-TELA-01: lugar e tamanho escolhidos com o mouse
        Graphics.CommandPanel.Place(_settings is { CodePanelX: { } px, CodePanelY: { } py } ? new Avalonia.Point(px, py) : null, _settings.CodePanelScale ?? 1);
        Graphics.CommandPanel.PlaceChanged += (place, scale) =>
        {
            _settings.CodePanelX = place?.X;
            _settings.CodePanelY = place?.Y;
            _settings.CodePanelScale = scale == 1 ? null : scale;
            _settings.Save();
        };

        SetCodeLayout(_settings.CodeLayout ?? LayoutSplit, save: false);
    }

    /// <summary>Muda o modo da tela do Code. Valor desconhecido ou ausente = Dividida.</summary>
    private void SetCodeLayout(string layout, bool save = true)
    {
        if (save)
        {
            RememberEditorShare(); // DESK-FAIXA-01 S3: a largura arrastada fica guardada para o modo que sai
        }

        _codeLayout = layout is LayoutEdit or LayoutSim ? layout : LayoutSplit;
        if (save && _settings.CodeLayout != _codeLayout)
        {
            _settings.CodeLayout = _codeLayout;
            _settings.Save();
        }

        ShowFilePage(false);
        if (IsHelpPageOpen)
        {
            ShowHelpPage(false);
        }

        if (IsConfigPageOpen)
        {
            ShowConfigPage(false);
        }

        if (MachineHost.IsVisible)
        {
            ShowMachinePage(false);
        }

        if (_editorCollapsed && _codeLayout != LayoutSim)
        {
            SetEditorCollapsed(false);
        }
        else
        {
            ApplyCodeColumns();
        }
    }

    /// <summary>Larguras do editor e do gráfico conforme o modo e a seta de recolher (F4).</summary>
    private void ApplyCodeColumns()
    {
        ColumnDefinitions columns = MainArea.ColumnDefinitions;
        // SETUP-DESK-01: o Setup aberto divide a tela com o editor (editor 1/3, setup 2/3) em qualquer modo
        // DESK-DNC-01: a aba Máquina divide a tela do mesmo jeito
        bool setup = SetupHost.IsVisible || MachineHost.IsVisible;
        bool graph = setup || _editorCollapsed || _codeLayout != LayoutEdit;
        if (_editorCollapsed)
        {
            columns[0].Width = new GridLength(34);
        }
        else
        {
            columns[0].Width = setup ? new GridLength(1, GridUnitType.Star) : _codeLayout switch
            {
                LayoutEdit => new GridLength(1, GridUnitType.Star),
                LayoutSim => new GridLength(1, GridUnitType.Star),
                _ => new GridLength(2, GridUnitType.Star),
            };
            if (!setup && EditorShare(_codeLayout) is { } share)
            {
                // DESK-FAIXA-01 S3: largura guardada do modo (parte do editor na largura toda)
                columns[0].Width = new GridLength(share, GridUnitType.Star);
            }
        }

        columns[1].Width = graph && !_editorCollapsed ? new GridLength(4) : new GridLength(0);
        double? kept = !setup && !_editorCollapsed ? EditorShare(_codeLayout) : null;
        columns[2].Width = !graph ? new GridLength(0) : setup ? new GridLength(2, GridUnitType.Star)
            : kept is { } k ? new GridLength(1 - k, GridUnitType.Star) : new GridLength(3, GridUnitType.Star);
        columns[0].MinWidth = _editorCollapsed ? 0 : 300;
        // Simular: editor estreito, a barra do editor fica só com os ícones
        EditorTools.Classes.Set("compact", _codeLayout == LayoutSim || setup);
        EditorMoreButton.Classes.Set("compact", _codeLayout == LayoutSim || setup);
        ViewPane.IsVisible = graph;
        UpdateTopTabs();
    }

    private void UpdateTopTabs()
    {
        bool help = IsHelpPageOpen;
        bool config = !help && IsConfigPageOpen;
        bool file = !help && !config && FilePage.IsVisible;
        bool machine = !help && !config && !file && MachineHost.IsVisible;
        bool code = !help && !config && !file && !machine;
        TabConfigButton.Classes.Set("on", config);
        TabFileButton.Classes.Set("on", file);
        TabEditButton.Classes.Set("on", code && _codeLayout == LayoutEdit);
        TabSplitButton.Classes.Set("on", code && _codeLayout == LayoutSplit);
        TabSimButton.Classes.Set("on", code && _codeLayout == LayoutSim);
        TabMachineButton.Classes.Set("on", machine);
        LayoutStrip();
    }

    /// <summary>Página Arquivo por cima do editor e do gráfico; a lista dos recentes é refeita ao abrir.</summary>
    private void ShowFilePage(bool show)
    {
        if (show)
        {
            FillRecentList();
            HelpHost.IsVisible = false;
            HelpChip.Classes.Set("on", false);
            ConfigHost.IsVisible = false;
        }

        FilePage.IsVisible = show;
        UpdateTopTabs();
    }

    private void ShowStatistics(bool show)
    {
        StatisticsPane.IsVisible = show;
        Graphics.IsVisible = !show;
        LayoutStrip();
        if (show)
        {
            ShowStatisticsData(CurrentAnalysis);
        }
    }

    /// <summary>Vai para a troca de ferramenta anterior ou a próxima (mesma regra do Code web).</summary>
    private void JumpTool(bool next)
    {
        int[] lines = ToolChangeLines();
        int? target = EditorNavigation.ToolLine(lines, Editor.TextArea.Caret.Line, next);
        if (target is not { } line)
        {
            AnalysisStatus.Text = lines.Length == 0 ? "O programa não tem troca de ferramenta."
                : next ? "Já está na última ferramenta." : "Já está na primeira ferramenta.";
            return;
        }

        GoToLine(line);
    }

    /// <summary>Linhas das trocas de ferramenta (a linha do T), em ordem, pela análise atual.</summary>
    private int[] ToolChangeLines()
    {
        if (CurrentAnalysis is not { } analysis)
        {
            return [];
        }

        string[] lines = Editor.Text.Split('\n');
        var result = new List<int>();
        int floor = 0;
        foreach (var change in analysis.ToolPath.ToolChanges.Where(c => c.LineNumber > 0).OrderBy(c => c.LineNumber))
        {
            int line = EditorNavigation.ToolCallLine(lines, change.LineNumber, floor);
            if (result.Count == 0 || result[^1] != line)
            {
                result.Add(line);
            }

            floor = change.LineNumber;
        }

        return [.. result];
    }

    private void SetDiagnosticsOpen(bool open)
    {
        DiagnosticsList.IsVisible = open;
        DiagnosticsSplitter.IsVisible = open;
        ShowPathBrief();
        EditorPane.RowDefinitions[3].Height = new GridLength(open ? 4 : 0);
        EditorPane.RowDefinitions[4].Height = open ? new GridLength(140) : GridLength.Auto;
        DiagnosticsExpand.Content = open ? "▾ fechar" : "▸ abrir";
    }
}
