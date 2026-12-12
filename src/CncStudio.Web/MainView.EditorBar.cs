using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using AvaloniaEdit.Document;
using CncStudio.Core.Editing;

namespace CncStudio.Web;

/// <summary>
/// CODE-EDITAR-01: barra do Editar no topo (ideia do CIMCO Edit, sem copiar o visual). Grupos IR, EDITAR e NC;
/// rola para o lado no celular. No celular a barra de baixo (Renumerar, Formatar, Desfazer) sai; no PC fica.
/// </summary>
public partial class MainView
{
    private const int MinFontSize = 10;
    private const int MaxFontSize = 24;
    private const int DefaultFontSize = 14;

    /// <summary>Monta a barra (chamado depois dos menus de Renumerar e Formatar).</summary>
    private void BuildEditorToolbar(Flyout renumFlyout, Flyout formatFlyout)
    {
        Editor.FontSize = int.TryParse(Stored("cc.fontsize"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int size)
            ? Math.Clamp(size, MinFontSize, MaxFontSize)
            : DefaultFontSize;

        EditorToolbar.Children.Clear();
        Group("IR");
        _findToolButton = Tool("M10,2 A8,8 0 0 1 16.3,14.9 L22,20.6 L20.6,22 L14.9,16.3 A8,8 0 1 1 10,2 Z M10,4 A6,6 0 1 0 10,16 A6,6 0 1 0 10,4 Z", "Buscar", "Buscar e trocar no programa", ToggleFindBar);
        Tool("M2,12 L9,5 V19 Z M11,6 H22 V9 H18 V19 H15 V9 H11 Z", "ant.", "Troca de ferramenta anterior", () => JumpTool(next: false));
        Tool("M2,6 H13 V9 H9 V19 H6 V9 H2 Z M15,5 L22,12 L15,19 Z", "próx.", "Próxima troca de ferramenta", () => JumpTool(next: true));
        _lineToolButton = Tool("M9,2 H11 L10.4,8 H15.4 L16,2 H18 L17.4,8 H22 V10 H17.2 L16.6,15 H21 V17 H16.4 L15.8,22 H13.8 L14.4,17 H9.4 L8.8,22 H6.8 L7.4,17 H2 V15 H7.6 L8.2,10 H3 V8 H8.4 Z M10.2,10 L9.6,15 H14.6 L15.2,10 Z", "Linha", "Ir para uma linha (Início e Fim)", ToggleLineBar);
        Group("EDITAR");
        Tool("M12.5,8 C9.9,8 7.5,9 5.6,10.6 L2,7 V16 H11 L7.4,12.4 C8.8,11.2 10.6,10.5 12.5,10.5 C16,10.5 19,12.8 20.1,16 L22.4,15.2 C21,11 17.1,8 12.5,8 Z", "Desfazer", "Desfazer a última alteração", UndoEditor);
        Tool("M11.5,8 C14.1,8 16.5,9 18.4,10.6 L22,7 V16 H13 L16.6,12.4 C15.2,11.2 13.4,10.5 11.5,10.5 C8,10.5 5,12.8 3.9,16 L1.6,15.2 C3,11 6.9,8 11.5,8 Z", "Refazer", "Refazer o que foi desfeito", RedoEditor);
        // WEB-CEL-02: A− tamanho A+ juntos (o carimbo "Fonte do código" do rodapé saiu)
        Tool(null, "A−", "Fonte menor", () => ChangeFontSize(-1), big: "A−");
        _fontSizeText = new TextBlock { FontSize = 15, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center };
        var fontStack = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0) };
        fontStack.Children.Add(_fontSizeText);
        fontStack.Children.Add(new TextBlock { Text = "fonte", FontSize = 10.5, Opacity = 0.85, HorizontalAlignment = HorizontalAlignment.Center });
        ToolTip.SetTip(fontStack, "Tamanho da fonte do código");
        EditorToolbar.Children.Add(fontStack);
        UpdateFontSizeText();
        Tool(null, "A+", "Fonte maior", () => ChangeFontSize(1), big: "A+");
        Group("NC");
        Button renumber = Tool(null, "Renumerar", "Renumerar os blocos (N) ou remover a numeração", null, big: "N10");
        renumber.Click += (_, _) => ShowBelow(renumFlyout, renumber);
        Button format = Tool("M3,5 H21 V7 H3 Z M3,11 H21 V13 H3 Z M3,17 H21 V19 H3 Z", "Formatar", "Espaçar ou juntar o código e converter para maiúsculas", null);
        format.Click += (_, _) => ShowBelow(formatFlyout, format);
        Button cycles = Tool("M12,2 A10,10 0 1 1 2,12 H4 A8,8 0 1 0 6.3,6.3 L9,9 H2 V2 L4.9,4.9 A10,10 0 0 1 12,2 Z M11,7 H13 V12.6 L16.5,14.7 L15.5,16.4 L11,13.7 Z", "Ciclo", "Ajuda de programação: escolher um ciclo e preencher", OpenCycles);
        cycles.Classes.Add("setup"); // laranja, como o Setup do gráfico
        EditorToolbar.Children.Remove(cycles); // WEB-CEL-02: fixo à direita, fora da rolagem
        EditorToolbarFixed.Child = cycles;
    }

    private TextBlock? _fontSizeText;

    private void UpdateFontSizeText()
    {
        if (_fontSizeText is not null)
        {
            _fontSizeText.Text = ((int)Math.Round(Editor.FontSize)).ToString(CultureInfo.InvariantCulture);
        }
    }

    private Button? _findToolButton;
    private Button? _lineToolButton;

    /// <summary>Rótulo do grupo, de pé, em laranja (IR, EDITAR, NC).</summary>
    private void Group(string name)
    {
        var label = new TextBlock
        {
            Text = name,
            FontSize = 9,
            FontWeight = FontWeight.Bold,
            Foreground = this.TryFindResource("BrandOrange", ActualThemeVariant, out object? orange) && orange is IBrush brush ? brush : new SolidColorBrush(Color.FromRgb(0xF0, 0x88, 0x3E)),
            VerticalAlignment = VerticalAlignment.Center,
        };
        EditorToolbar.Children.Add(new LayoutTransformControl
        {
            LayoutTransform = new RotateTransform(-90),
            Child = label,
            Margin = new Thickness(EditorToolbar.Children.Count == 0 ? 0 : 6, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
        });
    }

    /// <summary>Botão da barra: ícone (ou texto grande) em cima e o nome embaixo.</summary>
    private Button Tool(string? icon, string label, string tip, Action? action, string? big = null)
    {
        Control top = icon is not null
            ? new PathIcon { Width = 18, Height = 18, Data = Geometry.Parse("F0 " + icon) }
            : new TextBlock { Text = big ?? label, FontSize = 15, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center };
        var stack = new StackPanel { Spacing = 1, HorizontalAlignment = HorizontalAlignment.Center };
        stack.Children.Add(top);
        if (big is null || big != label)
        {
            stack.Children.Add(new TextBlock { Text = label, FontSize = 10.5, Opacity = 0.85, HorizontalAlignment = HorizontalAlignment.Center });
        }

        var button = new Button
        {
            Content = stack,
            MinWidth = 46,
            MinHeight = 44,
            Padding = new Thickness(6, 3),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Focusable = false,
        };
        button.Classes.Add("bar");
        ToolTip.SetTip(button, tip);
        AutomationProperties.SetName(button, label);
        if (action is not null)
        {
            button.Click += (_, _) => action();
        }

        EditorToolbar.Children.Add(button);
        return button;
    }

    /// <summary>Os menus de Renumerar e Formatar abrem para cima na barra de baixo; na barra do topo abrem para baixo.</summary>
    private static void ShowBelow(Flyout flyout, Control target)
    {
        PlacementMode original = flyout.Placement;
        flyout.Placement = PlacementMode.BottomEdgeAlignedLeft;
        void Restore(object? s, EventArgs e)
        {
            flyout.Placement = original;
            flyout.Closed -= Restore;
        }

        flyout.Closed += Restore;
        flyout.ShowAt(target);
    }

    private void UndoEditor()
    {
        if (Editor.CanUndo)
        {
            StopSimulation();
            Editor.Undo();
            _statusNote = "Desfeito";
        }
    }

    private void RedoEditor()
    {
        if (Editor.CanRedo)
        {
            StopSimulation();
            Editor.Redo();
            _statusNote = "Refeito";
        }
    }

    /// <summary>A− e A+: fonte do código de 10 a 24, guardada neste aparelho; os números das linhas acompanham.</summary>
    private void ChangeFontSize(int delta)
    {
        int size = Math.Clamp((int)Math.Round(Editor.FontSize) + delta, MinFontSize, MaxFontSize);
        Editor.FontSize = size;
        Store("cc.fontsize", size.ToString(CultureInfo.InvariantCulture));
        UpdateFontSizeText();
    }

    // ───────────── S2: Buscar e Trocar ─────────────

    private Grid? _findBar;
    private TextBox? _findBox;
    private TextBox? _replaceBox;
    private TextBlock? _findCount;
    private Grid? _replaceRow;
    private IReadOnlyList<int> _matches = [];
    private int _matchIndex = -1;

    /// <summary>Abre ou fecha a linha de busca (fecha a de ir para a linha, se aberta).</summary>
    private void ToggleFindBar()
    {
        if (EditorBarHost.IsVisible && EditorBarHost.Child == _findBar)
        {
            CloseEditorBar();
            return;
        }

        _findBar ??= BuildFindBar();
        EditorBarHost.Child = _findBar;
        EditorBarHost.IsVisible = true;
        // Texto selecionado curto vira a busca
        string selected = Editor.SelectedText;
        if (selected.Length is > 0 and < 40 && !selected.Contains('\n'))
        {
            _findBox!.Text = selected;
        }

        RefreshMatches(keepNearCaret: true);
        NativeInput.Focus(_findBox!, onDone: FindDone);
    }

    /// <summary>Enter no teclado do celular na busca: vai para a próxima ocorrência.</summary>
    private void FindDone(bool enter)
    {
        if (enter)
        {
            StepMatch(forward: true);
        }
    }

    private void CloseEditorBar()
    {
        NativeInput.Close();
        EditorBarHost.IsVisible = false;
        EditorBarHost.Child = null;
        Editor.TextArea.Focus();
    }

    private Grid BuildFindBar()
    {
        Button Small(string text, string tip, Action action)
        {
            var b = new Button { Content = text, MinWidth = 40, MinHeight = 38, Padding = new Thickness(8, 2), HorizontalContentAlignment = HorizontalAlignment.Center, Focusable = false };
            b.Classes.Add("bar");
            ToolTip.SetTip(b, tip);
            AutomationProperties.SetName(b, tip);
            b.Click += (_, _) => action();
            return b;
        }

        _findBox = new TextBox { Watermark = "Buscar", MinHeight = 38, VerticalContentAlignment = VerticalAlignment.Center, FontFamily = Editor.FontFamily };
        _findCount = new TextBlock { FontSize = 11.5, Opacity = 0.8, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0), MinWidth = 46, TextAlignment = TextAlignment.Center };
        _findBox.TextChanged += (_, _) => RefreshMatches(keepNearCaret: true);
        NativeInput.Attach(_findBox, onDone: FindDone);
        _findBox.KeyDown += (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Enter)
            {
                StepMatch(forward: (e.KeyModifiers & Avalonia.Input.KeyModifiers.Shift) == 0);
                e.Handled = true;
            }
            else if (e.Key == Avalonia.Input.Key.Escape)
            {
                CloseEditorBar();
                e.Handled = true;
            }
        };

        var row1 = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto,Auto,Auto,Auto"), ColumnSpacing = 4 };
        row1.Children.Add(_findBox);
        AddAt(row1, _findCount, 1);
        AddAt(row1, Small("▲", "Ocorrência anterior", () => StepMatch(forward: false)), 2);
        AddAt(row1, Small("▼", "Próxima ocorrência", () => StepMatch(forward: true)), 3);
        AddAt(row1, Small("Trocar", "Mostrar a troca", () =>
        {
            _replaceRow!.IsVisible = !_replaceRow.IsVisible;
            if (_replaceRow.IsVisible)
            {
                NativeInput.Focus(_replaceBox!);
            }
        }), 4);
        AddAt(row1, CloseButton("Fechar a busca"), 5);

        _replaceBox = new TextBox { Watermark = "Trocar por", MinHeight = 38, VerticalContentAlignment = VerticalAlignment.Center, FontFamily = Editor.FontFamily };
        NativeInput.Attach(_replaceBox);
        _replaceRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), ColumnSpacing = 4, IsVisible = false, Margin = new Thickness(0, 4, 0, 0) };
        _replaceRow.Children.Add(_replaceBox);
        AddAt(_replaceRow, Small("Trocar", "Trocar esta e ir para a próxima", ReplaceCurrent), 1);
        AddAt(_replaceRow, Small("Todos", "Trocar todas (um Desfazer volta tudo)", ReplaceAllMatches), 2);

        var bar = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto") };
        bar.Children.Add(row1);
        Grid.SetRow(_replaceRow, 1);
        bar.Children.Add(_replaceRow);
        return bar;
    }

    /// <summary>Botão de fechar com o X desenhado (a fonte do celular nem sempre tem o ✕).</summary>
    private Button CloseButton(string tip)
    {
        var b = new Button
        {
            Content = new PathIcon { Width = 12, Height = 12, Data = Geometry.Parse("M6,4 L12,10 L18,4 L20,6 L14,12 L20,18 L18,20 L12,14 L6,20 L4,18 L10,12 L4,6 Z") },
            MinWidth = 40,
            MinHeight = 38,
            Padding = new Thickness(8, 2),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            Focusable = false,
        };
        b.Classes.Add("bar");
        ToolTip.SetTip(b, tip);
        AutomationProperties.SetName(b, tip);
        b.Click += (_, _) => CloseEditorBar();
        return b;
    }

    private static void AddAt(Grid grid, Control control, int column)
    {
        Grid.SetColumn(control, column);
        grid.Children.Add(control);
    }

    /// <summary>Refaz a lista de ocorrências (busca ou texto mudou); com keepNearCaret mostra a primeira a partir do cursor.</summary>
    private void RefreshMatches(bool keepNearCaret)
    {
        if (_findBox is null || EditorBarHost.Child != _findBar)
        {
            return;
        }

        string query = _findBox.Text ?? "";
        _matches = EditorNavigation.FindAll(Editor.Text, query);
        if (keepNearCaret)
        {
            _matchIndex = EditorNavigation.NextMatch(_matches, Editor.SelectionLength > 0 ? Editor.SelectionStart : Editor.CaretOffset, forward: true);
            ShowMatch();
        }
        else
        {
            _matchIndex = Math.Min(_matchIndex, _matches.Count - 1);
            PaintCount();
        }
    }

    private void StepMatch(bool forward)
    {
        if (_matches.Count == 0)
        {
            return;
        }

        bool onMatch = _matchIndex >= 0 && Editor.SelectionStart == _matches[_matchIndex] && Editor.SelectionLength > 0;
        int from = forward ? (onMatch ? _matches[_matchIndex] + 1 : Editor.CaretOffset) : (onMatch ? _matches[_matchIndex] : Editor.CaretOffset);
        _matchIndex = EditorNavigation.NextMatch(_matches, from, forward);
        ShowMatch();
    }

    /// <summary>Seleciona a ocorrência atual, rola até ela e mostra "3 de 12".</summary>
    private void ShowMatch()
    {
        PaintCount();
        if (_matchIndex < 0)
        {
            return;
        }

        int offset = _matches[_matchIndex];
        int length = (_findBox?.Text ?? "").Length;
        Editor.Select(offset, length);
        Editor.TextArea.Caret.Offset = offset + length;
        int line = Editor.Document.GetLineByOffset(offset).LineNumber;
        Editor.ScrollToLine(line);
    }

    private void PaintCount()
    {
        if (_findCount is null)
        {
            return;
        }

        bool empty = string.IsNullOrEmpty(_findBox?.Text);
        _findCount.Text = empty ? "" : _matches.Count == 0 ? "nada" : _matchIndex < 0 ? $"{_matches.Count} achados" : $"{_matchIndex + 1} de {_matches.Count}";
    }

    /// <summary>Troca a ocorrência selecionada e vai para a próxima.</summary>
    private void ReplaceCurrent()
    {
        string query = _findBox?.Text ?? "";
        if (_matchIndex < 0 || query.Length == 0)
        {
            return;
        }

        int offset = _matches[_matchIndex];
        if (Editor.SelectionStart != offset || Editor.SelectionLength != query.Length)
        {
            ShowMatch(); // primeiro mostra; o segundo toque troca
            return;
        }

        StopSimulation();
        string replacement = _replaceBox?.Text ?? "";
        Editor.Document.Replace(offset, query.Length, replacement);
        _matches = EditorNavigation.FindAll(Editor.Text, query);
        _matchIndex = EditorNavigation.NextMatch(_matches, offset + replacement.Length, forward: true);
        ShowMatch();
    }

    /// <summary>Troca todas numa só ação de desfazer.</summary>
    private void ReplaceAllMatches()
    {
        string query = _findBox?.Text ?? "";
        if (query.Length == 0 || _matches.Count == 0)
        {
            return;
        }

        StopSimulation();
        string replacement = _replaceBox?.Text ?? "";
        TextDocument doc = Editor.Document;
        int count = _matches.Count;
        doc.BeginUpdate();
        try
        {
            for (int i = _matches.Count - 1; i >= 0; i--)
            {
                doc.Replace(_matches[i], query.Length, replacement);
            }
        }
        finally
        {
            doc.EndUpdate();
        }

        RefreshMatches(keepNearCaret: true);
        SetStatus($"{count} troca(s) feita(s). Desfazer volta todas.");
    }

    // ───────────── S3: ferramentas e linhas ─────────────

    private Grid? _lineBar;
    private TextBox? _lineBox;

    /// <summary>Linhas das trocas de ferramenta (o mesmo dado das marcas do Simular), em ordem.</summary>
    /// <remarks>A troca vale no primeiro movimento; aqui vale a linha do próprio T (procurada para cima).</remarks>
    private int[] ToolChangeLines() => ToolChangeMarks().Select(m => m.Line).ToArray();

    private object? _toolMarksFor;
    private (int Line, int Tool)[] _toolMarks = [];

    /// <summary>Trocas de ferramenta (linha do T e número), refeitas só quando a análise muda.</summary>
    private (int Line, int Tool)[] ToolChangeMarks()
    {
        if (_analysis is null || Editor.Document is null)
        {
            return [];
        }

        if (ReferenceEquals(_toolMarksFor, _analysis))
        {
            return _toolMarks;
        }

        string[] lines = Editor.Text.Split('\n');
        var marks = new List<(int Line, int Tool)>();
        int floor = 0;
        foreach (var change in _analysis.ToolPath.ToolChanges.Where(c => c.LineNumber > 0).OrderBy(c => c.LineNumber))
        {
            int line = EditorNavigation.ToolCallLine(lines, change.LineNumber, floor);
            if (marks.Count == 0 || marks[^1].Line != line)
            {
                marks.Add((line, change.Tool));
            }

            floor = change.LineNumber;
        }

        _toolMarksFor = _analysis;
        return _toolMarks = [.. marks];
    }

    /// <summary>◀T e T▶: vai para a troca de ferramenta anterior ou a próxima.</summary>
    private void JumpTool(bool next)
    {
        int[] lines = ToolChangeLines();
        int? target = EditorNavigation.ToolLine(lines, Editor.TextArea.Caret.Line, next);
        if (target is not { } line)
        {
            SetStatus(lines.Length == 0 ? "O programa não tem troca de ferramenta." : next ? "Já está na última ferramenta." : "Já está na primeira ferramenta.");
            return;
        }

        GoToLine(line);
    }

    /// <summary>"T3 de 9 · linha 88 de 203" ao lado do nome do arquivo.</summary>
    private void UpdateEditorPosition()
    {
        if (Editor.Document is null)
        {
            return;
        }

        int line = Editor.TextArea.Caret.Line;
        int[] tools = ToolChangeLines();
        string where = $"linha {line} de {Editor.Document.LineCount}";
        int index = EditorNavigation.ToolIndexAt(tools, line);
        EditorPosText.Text = tools.Length == 0 ? where : $"T{Math.Max(1, index)} de {tools.Length} · {where}";
        UpdateLineButton(line, Editor.Document.LineCount);
    }

    /// <summary>WEB-CEL-02: o botão Linha mostra "linha atual/total" (a posição saiu do lado do nome e do rodapé).</summary>
    private void UpdateLineButton(int line, int total)
    {
        if (_lineToolButton?.Content is StackPanel stack && stack.Children.Count > 1 && stack.Children[1] is TextBlock label)
        {
            label.Text = $"{line}/{total}";
        }
    }

    /// <summary>Abre ou fecha a linha de ir para uma linha, com Início e Fim.</summary>
    private void ToggleLineBar()
    {
        if (EditorBarHost.IsVisible && EditorBarHost.Child == _lineBar)
        {
            CloseEditorBar();
            return;
        }

        _lineBar ??= BuildLineBar();
        EditorBarHost.Child = _lineBar;
        EditorBarHost.IsVisible = true;
        _lineBox!.Text = "";
        _lineBox.Watermark = $"Linha (1 a {Editor.Document.LineCount})";
        NativeInput.Focus(_lineBox, number: true, onDone: _ =>
        {
            if (int.TryParse(_lineBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n))
            {
                GoToLine(Math.Clamp(n, 1, Editor.Document.LineCount));
            }
        });
    }

    private Grid BuildLineBar()
    {
        Button Small(string text, string tip, Action action)
        {
            var b = new Button { Content = text, MinWidth = 40, MinHeight = 38, Padding = new Thickness(10, 2), HorizontalContentAlignment = HorizontalAlignment.Center, Focusable = false };
            b.Classes.Add("bar");
            ToolTip.SetTip(b, tip);
            AutomationProperties.SetName(b, tip);
            b.Click += (_, _) => action();
            return b;
        }

        _lineBox = new TextBox { MinHeight = 38, VerticalContentAlignment = VerticalAlignment.Center };
        void Go()
        {
            if (int.TryParse(_lineBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n))
            {
                GoToLine(Math.Clamp(n, 1, Editor.Document.LineCount));
            }
        }

        NativeInput.Attach(_lineBox, number: true, onDone: _ => Go());
        _lineBox.KeyDown += (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Enter)
            {
                Go();
                e.Handled = true;
            }
            else if (e.Key == Avalonia.Input.Key.Escape)
            {
                CloseEditorBar();
                e.Handled = true;
            }
        };
        var bar = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto,Auto,Auto"), ColumnSpacing = 4 };
        bar.Children.Add(_lineBox);
        AddAt(bar, Small("Ir", "Ir para a linha", Go), 1);
        AddAt(bar, Small("Início", "Ir para o início do programa", () => GoToLine(1)), 2);
        AddAt(bar, Small("Fim", "Ir para o fim do programa", () => GoToLine(Editor.Document.LineCount)), 3);
        AddAt(bar, CloseButton("Fechar"), 4);
        return bar;
    }

    // ───────────── S4: rolagem larga ─────────────

    private void SetupScrollStrip()
    {
        ScrollStrip.ScrollRequested += f => Editor.ScrollToVerticalOffset(f * Editor.ExtentHeight);
        Editor.TextArea.TextView.ScrollOffsetChanged += (_, _) => UpdateScrollStrip();
        Editor.TextArea.TextView.VisualLinesChanged += (_, _) => UpdateScrollStrip();
    }

    /// <summary>Celular: faixa larga no lugar da rolagem fina do editor. PC: a rolagem de sempre.</summary>
    private void ApplyScrollStrip(bool phone)
    {
        ScrollStrip.IsVisible = phone;
        Editor.Margin = new Thickness(0, 0, phone ? 30 : 0, 0);
        Editor.VerticalScrollBarVisibility = phone ? Avalonia.Controls.Primitives.ScrollBarVisibility.Hidden : Avalonia.Controls.Primitives.ScrollBarVisibility.Auto;
        EditorFloatButtons.Margin = new Thickness(0, 0, phone ? 38 : 8, 8);
        UpdateScrollStrip();
        UpdateScrollMarks();
    }

    private void UpdateScrollStrip()
    {
        if (!ScrollStrip.IsVisible)
        {
            return;
        }

        double extent = Editor.ExtentHeight;
        if (extent <= 0)
        {
            ScrollStrip.SetViewport(0, 1);
            return;
        }

        ScrollStrip.SetViewport(Editor.VerticalOffset / extent, Editor.ViewportHeight / extent);
    }

    /// <summary>Marcas das trocas de ferramenta na faixa, com as cores por ferramenta do 3D.</summary>
    private void UpdateScrollMarks()
    {
        if (!ScrollStrip.IsVisible)
        {
            return;
        }

        int count = Math.Max(1, Editor.Document?.LineCount ?? 1);
        var marks = new List<(double, Color)>();
        foreach ((int line, int tool) in ToolChangeMarks())
        {
            if (tool <= 0)
            {
                continue;
            }

            uint rgb = CncStudio.Core.Scene.ScenePalette.ToolColor(tool, _strongColors);
            marks.Add(((line - 1) / (double)count, Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb)));
        }

        ScrollStrip.SetMarks(marks);
    }
}
