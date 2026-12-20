using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using CncStudio.Core;
using CncStudio.Core.Geometry;
using CncStudio.Core.Scene;
using CncStudio.Core.Statistics;

namespace CncStudio.App.Views;

/// <summary>
/// DESK-ESTAT-01 (imagem 08): quatro cartões (tempo, percurso, ferramentas, limites), tempo por ferramenta com barra, tempo por
/// operação (comentários do programa; clique vai à linha) e, recolhidos, os detalhes de antes (Ø, avanço, Z mín., distâncias).
/// As tabelas são montadas em código (Grid simples), sem pacote de DataGrid.
/// </summary>
public partial class StatisticsPanel : UserControl
{
    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
    private static readonly string Mono = "Consolas, Cascadia Mono, DejaVu Sans Mono, monospace";
    // Cinza semitransparente: funciona no tema claro e no escuro
    private static readonly IBrush HeaderBrush = new SolidColorBrush(Color.FromArgb(48, 128, 128, 128));
    private static readonly IBrush HoverBrush = new SolidColorBrush(Color.FromArgb(70, 128, 128, 128));

    private readonly StackPanel _body = new() { Margin = new Thickness(16, 14, 16, 14), Spacing = 12 };
    private string _summary = "";

    public StatisticsPanel()
    {
        InitializeComponent();
        Scroll.Content = _body;
        Show(null, "");
    }

    /// <summary>Diâmetro de cada ferramenta (T → mm), só para exibir na tabela.</summary>
    public Func<int, double> DiameterOf { get; set; } = _ => 10;

    /// <summary>DESK-CODE-01: no torno, a descrição da ferramenta no lugar do Ø (null = sem cadastro).</summary>
    public Func<int, string?> LatheToolText { get; set; } = _ => null;

    /// <summary>DESK-CODE-01: operação e código de cada T, lidos dos comentários do programa (a mesma fonte do web).</summary>
    public Func<int, (string? Operation, string? Code)> NoteOf { get; set; } = _ => (null, null);

    private bool _lathe;

    /// <summary>Nome da ferramenta no banco (T → nome); null = sem nome cadastrado (nada suposto).</summary>
    public Func<int, string?> NameOf { get; set; } = _ => null;

    /// <summary>CAM-13: o Ø deste T veio do CAM para este programa (a célula ganha a etiqueta "do CAM").</summary>
    public Func<int, bool> FromCam { get; set; } = _ => false;

    /// <summary>O usuário clicou numa ferramenta ou operação: ir para a linha informada no editor.</summary>
    public event EventHandler<int>? LineRequested;

    /// <summary>Resumo em texto (para o botão Copiar).</summary>
    public string SummaryText => _summary;

    /// <summary>Mostra as estatísticas da análise (null = limpa). "programText" é o texto analisado (tempo por operação).</summary>
    public void Show(ProgramAnalysis? analysis, string programText)
    {
        ProgramStatistics stats = analysis?.Statistics ?? ProgramStatistics.Empty;
        IReadOnlyList<OperationStatistics> ops = analysis is null ? [] : OperationTimes.Compute(programText, analysis.ToolPath, stats.RapidRate);
        _body.Children.Clear();
        _lathe = analysis?.ToolPath.Machine == CncStudio.Core.Execution.MachineKind.Lathe;

        // ── Cartões ──
        var cards = new UniformGrid { Rows = 1, Columns = 4 };
        string time = stats.TotalTime == TimeSpan.Zero && analysis is null ? "—" : Long(stats.TotalTime);
        cards.Children.Add(Card("Tempo estimado", time,
            $"corte {Clock(stats.CuttingTime)} · rápido {Clock(stats.RapidTime)}" + (stats.DwellTime > TimeSpan.Zero ? $" · espera {Clock(stats.DwellTime)}" : "")));
        cards.Children.Add(Card("Percurso", Distance(stats.CuttingDistance + stats.RapidDistance),
            $"corte {Distance(stats.CuttingDistance)} · rápido {Distance(stats.RapidDistance)}"));
        int toolCount = stats.Tools.Count(t => t.Tool != 0);
        ToolStatistics? repeated = stats.Tools.FirstOrDefault(t => t.Tool != 0 && stats.Tools.Count(x => x.Tool == t.Tool) > 1);
        cards.Children.Add(Card("Ferramentas", toolCount.ToString(Br), string.Format(Br, "{0} trocas · {1:N0} movimentos", stats.ToolChanges, stats.MoveCount)));
        Bounds3 cut = analysis?.ToolPath.CuttingBounds ?? Bounds3.Empty;
        cards.Children.Add(cut.IsEmpty
            ? Card("Limites (X Y Z)", "—", "sem corte")
            : Card("Limites do corte", $"X {N(cut.Min.X)} a {N(cut.Max.X)}", $"Y {N(cut.Min.Y)} a {N(cut.Max.Y)} · Z {N(cut.Min.Z)} a {N(cut.Max.Z)}"));
        _ = repeated;
        _body.Children.Add(cards);

        string notes = $"Rápido considerado: {stats.RapidRate.ToString("N0", Br)} mm/min (Config. → Configuração da máquina → Programa). " +
                       "Estimativa pelo avanço programado, sem aceleração: com muitos movimentos curtos o tempo real é maior. Confira na máquina.";
        if (stats.MovesWithoutFeed > 0)
        {
            notes = $"Atenção: {stats.MovesWithoutFeed:N0} movimento(s) de corte sem avanço F não entraram no tempo. " + notes;
        }

        // ── Por ferramenta e por operação, lado a lado ──
        var two = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
        Border byTool = Section("POR FERRAMENTA", null, ToolsTable(stats));
        Border byOp = Section("POR OPERAÇÃO", ops.Count > 0 ? "comentários · clique = linha" : null, OperationsTable(ops));
        byOp.Margin = new Thickness(12, 0, 0, 0);
        Grid.SetColumn(byOp, 1);
        two.Children.Add(byTool);
        two.Children.Add(byOp);
        _body.Children.Add(two);

        _body.Children.Add(new TextBlock { Text = notes, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Opacity = 0.75 });

        // ── Detalhes (recolhidos): o que a tabela antiga tinha ──
        var details = new StackPanel { Spacing = 8, Margin = new Thickness(0, 6, 0, 0) };
        var toolsGrid = new Grid { HorizontalAlignment = HorizontalAlignment.Left };
        FillDetails(toolsGrid, stats);
        details.Children.Add(toolsGrid);
        details.Children.Add(new TextBlock { Text = "Limites da trajetória (mm)", FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 8, 0, 0) });
        var boundsGrid = new Grid { HorizontalAlignment = HorizontalAlignment.Left };
        FillBounds(boundsGrid, analysis);
        details.Children.Add(boundsGrid);
        _body.Children.Add(new Expander
        {
            Header = "Detalhes por ferramenta e limites",
            Content = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, Content = details },
        });

        _summary = BuildSummary(stats, ops, analysis is null);
    }

    // ───────────────────────── Cartões e seções ─────────────────────────

    private static Border Card(string title, string value, string sub) => new()
    {
        CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Padding = new Thickness(16, 12), Margin = new Thickness(0, 0, 10, 0),
        BorderBrush = Res("SubtleBorder", "#30363D"), Background = Res("CardBackground", "#1C2330"),
        Child = new StackPanel
        {
            Spacing = 4,
            Children =
            {
                new TextBlock { Text = title, FontSize = 13, Foreground = Res("TextMuted", "#8B98A5") },
                new TextBlock { Text = value, FontSize = 22, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis },
                new TextBlock { Text = sub, FontSize = 12.5, Foreground = Res("TextMuted", "#8B98A5"), TextWrapping = TextWrapping.Wrap },
            },
        },
    };

    private static Border Section(string title, string? hint, Control content)
    {
        var head = new DockPanel { Margin = new Thickness(16, 12, 16, 8) };
        if (hint is not null)
        {
            var h = new TextBlock { Text = hint, FontSize = 12.5, Foreground = Res("TextMuted", "#8B98A5"), VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(h, Dock.Right);
            head.Children.Add(h);
        }

        head.Children.Add(new TextBlock { Text = title, FontSize = 13.5, FontWeight = FontWeight.SemiBold, Foreground = Res("ActionText", "#F5B26B") });
        return new Border
        {
            CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), BorderBrush = Res("SubtleBorder", "#30363D"),
            Background = Res("CardBackground", "#1C2330"),
            Child = new StackPanel { Children = { head, content } },
        };
    }

    // ───────────────────────── Por ferramenta ─────────────────────────

    private Control ToolsTable(ProgramStatistics stats)
    {
        var grid = new Grid { Margin = new Thickness(8, 0, 8, 10), ColumnDefinitions = new ColumnDefinitions("36,*,54,64,66") };
        int row = 0;
        void Header(int c, string text, bool right = false)
        {
            var t = new TextBlock { Text = text, FontSize = 12.5, Foreground = Res("TextMuted", "#8B98A5"), Margin = new Thickness(8, 4), HorizontalAlignment = right ? HorizontalAlignment.Right : HorizontalAlignment.Left };
            Grid.SetColumn(t, c);
            grid.Children.Add(t);
        }

        grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        Header(0, "T"); Header(1, "Ferramenta"); Header(2, "Tempo", true); Header(4, "Corte mm", true);
        double max = stats.Tools.Count == 0 ? 1 : Math.Max(1, stats.Tools.Max(t => t.TotalTime.TotalSeconds));
        foreach (ToolStatistics tool in stats.Tools)
        {
            row++;
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            IBrush color = tool.Tool == 0 ? Res("TextMuted", "#8B98A5") : new SolidColorBrush(Color.FromUInt32(0xFF000000 | ScenePalette.ToolColor(tool.Tool, strong: false)));
            string name = tool.Tool == 0 ? "(antes do 1º T)" : ToolName(tool.Tool);
            if (tool.Tool != 0 && FromCam(tool.Tool)) name += " · do CAM";
            Place(grid, row, 0, new TextBlock { Text = tool.Tool == 0 ? "—" : $"T{tool.Tool}", FontWeight = FontWeight.SemiBold, Foreground = color, Margin = new Thickness(8, 6) });
            (string? op, string? code) = tool.Tool == 0 ? (null, null) : NoteOf(tool.Tool);
            string sub = string.Join(" · ", new[] { op, code }.Where(x => !string.IsNullOrWhiteSpace(x)));
            var nameCell = new StackPanel { Margin = new Thickness(8, 4), Children = { new TextBlock { Text = name, TextTrimming = TextTrimming.CharacterEllipsis } } };
            if (sub.Length > 0)
            {
                nameCell.Children.Add(new TextBlock { Text = sub, FontSize = 12, Foreground = Res("TextMuted", "#8B98A5"), TextTrimming = TextTrimming.CharacterEllipsis });
            }

            Place(grid, row, 1, nameCell);
            Place(grid, row, 2, new TextBlock { Text = Clock(tool.TotalTime), FontFamily = new FontFamily(Mono), HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(8, 6) });
            var bar = new Border { Height = 8, CornerRadius = new CornerRadius(4), Margin = new Thickness(8, 0), VerticalAlignment = VerticalAlignment.Center, Background = HeaderBrush };
            bar.Child = new Border { CornerRadius = new CornerRadius(4), Background = color, HorizontalAlignment = HorizontalAlignment.Left };
            double fraction = tool.TotalTime.TotalSeconds / max;
            bar.SizeChanged += (_, e) => ((Border)bar.Child!).Width = Math.Max(fraction > 0 ? 3 : 0, e.NewSize.Width * fraction);
            Place(grid, row, 3, bar);
            Place(grid, row, 4, new TextBlock { Text = tool.CuttingDistance.ToString("N0", Br), FontFamily = new FontFamily(Mono), HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(8, 6) });
            int line = tool.FirstLine;
            MakeClickable(grid, row, 5, () => LineRequested?.Invoke(this, line), "Clique para ir ao primeiro uso no editor");
        }

        if (stats.Tools.Count == 0)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            Place(grid, 1, 0, new TextBlock { Text = "Nenhum movimento no programa.", Foreground = Res("TextMuted", "#8B98A5"), Margin = new Thickness(8, 6) });
            Grid.SetColumnSpan(grid.Children[^1], 5);
        }

        return grid;
    }

    /// <summary>Torno: descrição do cadastro (Setup/banco do torno) ou "sem cadastro", nunca um Ø de fresa; fresa: nome do banco ou Ø.</summary>
    private string ToolName(int tool)
    {
        if (_lathe)
        {
            return LatheToolText(tool) is { Length: > 0 } d ? d : NameOf(tool) is { Length: > 0 } n ? n : "sem cadastro";
        }

        return NameOf(tool) is { Length: > 0 } m ? m : $"Ø{N(DiameterOf(tool))}";
    }

    private Control OperationsTable(IReadOnlyList<OperationStatistics> ops)
    {
        var grid = new Grid { Margin = new Thickness(8, 0, 8, 10), ColumnDefinitions = new ColumnDefinitions("*,34,50,56") };
        if (ops.Count == 0)
        {
            grid.Children.Add(new TextBlock
            {
                Text = "O programa não tem comentários entre os movimentos. Escreva o nome da operação em comentário, numa linha só, antes dela (ex.: (DESBASTE)).",
                TextWrapping = TextWrapping.Wrap, Foreground = Res("TextMuted", "#8B98A5"), Margin = new Thickness(8, 6),
            });
            Grid.SetColumnSpan(grid.Children[0], 4);
            return grid;
        }

        for (int i = 0; i < ops.Count; i++)
        {
            OperationStatistics op = ops[i];
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            IBrush color = op.Tool == 0 ? Res("TextMuted", "#8B98A5") : new SolidColorBrush(Color.FromUInt32(0xFF000000 | ScenePalette.ToolColor(op.Tool, strong: false)));
            Place(grid, i, 0, new TextBlock { Text = op.Name.ToUpperInvariant(), Margin = new Thickness(8, 6), TextTrimming = TextTrimming.CharacterEllipsis });
            Place(grid, i, 1, new TextBlock { Text = op.Tool == 0 ? "" : $"T{op.Tool}", FontWeight = FontWeight.SemiBold, Foreground = color, Margin = new Thickness(4, 6) });
            Place(grid, i, 2, new TextBlock { Text = Clock(op.Time), FontFamily = new FontFamily(Mono), HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(4, 6) });
            Place(grid, i, 3, new TextBlock { Text = "L" + op.Line.ToString(Br), FontSize = 12.5, Foreground = Res("TextMuted", "#8B98A5"), HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(4, 6, 8, 6) });
            int line = op.Line;
            MakeClickable(grid, i, 4, () => LineRequested?.Invoke(this, line), "Clique para ir à linha no editor");
        }

        return grid;
    }

    private static void Place(Grid grid, int row, int column, Control control)
    {
        Grid.SetRow(control, row);
        Grid.SetColumn(control, column);
        grid.Children.Add(control);
    }

    /// <summary>Faixa clicável da linha (fundo atrás das células); o clique nas células chega nela pelo evento.</summary>
    private static void MakeClickable(Grid grid, int row, int columns, Action onClick, string tip)
    {
        var background = new Border { Background = Brushes.Transparent, Cursor = new Cursor(StandardCursorType.Hand) };
        Grid.SetRow(background, row);
        Grid.SetColumnSpan(background, Math.Max(1, grid.ColumnDefinitions.Count));
        grid.Children.Insert(0, background);
        ToolTip.SetTip(background, tip);
        background.PointerEntered += (_, _) => background.Background = HoverBrush;
        background.PointerExited += (_, _) => background.Background = Brushes.Transparent;
        background.PointerPressed += (_, _) => onClick();
        foreach (Control c in grid.Children.OfType<Control>().Where(c => Grid.GetRow(c) == row && c != background))
        {
            c.IsHitTestVisible = false; // o clique passa para a faixa
        }
    }

    // ───────────────────────── Copiar ─────────────────────────

    private string BuildSummary(ProgramStatistics stats, IReadOnlyList<OperationStatistics> ops, bool empty)
    {
        if (empty)
        {
            return "";
        }

        var sb = new StringBuilder();
        sb.AppendLine($"Tempo estimado: {Long(stats.TotalTime)} (corte {Clock(stats.CuttingTime)}, rápido {Clock(stats.RapidTime)}, espera {Clock(stats.DwellTime)})");
        sb.AppendLine($"Percurso: {Distance(stats.CuttingDistance + stats.RapidDistance)} (corte {Distance(stats.CuttingDistance)}, rápido {Distance(stats.RapidDistance)})");
        sb.AppendLine($"Trocas de ferramenta: {stats.ToolChanges}");
        sb.AppendLine();
        sb.AppendLine("Por ferramenta (T · nome · tempo · corte em mm)");
        foreach (ToolStatistics t in stats.Tools)
        {
            sb.AppendLine($"{(t.Tool == 0 ? "—" : "T" + t.Tool)} · {(t.Tool == 0 ? "" : ToolName(t.Tool))} · {Clock(t.TotalTime)} · {t.CuttingDistance.ToString("N0", Br)}");
        }

        if (ops.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Por operação (operação · T · tempo · linha)");
            foreach (OperationStatistics o in ops)
            {
                sb.AppendLine($"{o.Name} · {(o.Tool == 0 ? "—" : "T" + o.Tool)} · {Clock(o.Time)} · L{o.Line}");
            }
        }

        sb.AppendLine();
        sb.AppendLine("Estimativa pelo avanço programado e pelo rápido do perfil da máquina, sem aceleração. Confira na máquina.");
        return sb.ToString();
    }

    private static string Clock(TimeSpan t)
    {
        long total = (long)Math.Round(Math.Max(0, t.TotalSeconds));
        return total >= 3600 ? $"{total / 3600}:{total % 3600 / 60:00}:{total % 60:00}" : $"{total / 60}:{total % 60:00}";
    }

    /// <summary>"12 min 29 s" (como no cartão da imagem 08).</summary>
    private static string Long(TimeSpan t)
    {
        long total = (long)Math.Round(Math.Max(0, t.TotalSeconds));
        long h = total / 3600, m = total % 3600 / 60, s = total % 60;
        return h > 0 ? $"{h} h {m:00} min" : m > 0 ? $"{m} min {s:00} s" : $"{s} s";
    }

    private static IBrush Res(string key, string fallback) =>
        Application.Current?.TryFindResource(key, Application.Current.ActualThemeVariant, out object? value) == true && value is IBrush brush
            ? brush
            : Brush.Parse(fallback);

    // ───────────────────────── Detalhes (tabela de antes) ─────────────────────────

    private void FillDetails(Grid grid, ProgramStatistics stats)
    {
        string[] headers = ["Ferramenta", _lathe ? "Geometria" : "Ø (mm)", "1ª linha", "Tempo", "Corte", "Rápido", "Espera", "Avanço (mm/min)", "Z mín. corte", "Distância corte", "Distância rápido"];
        PrepareGrid(grid, headers.Length, stats.Tools.Count);
        AddHeader(grid, headers);

        int row = 1;
        foreach (ToolStatistics tool in stats.Tools)
        {
            string feed = tool.MaxFeed <= 0
                ? "—"
                : tool.MinFeed == tool.MaxFeed ? $"{tool.MaxFeed:0.##}" : $"{tool.MinFeed:0.##} – {tool.MaxFeed:0.##}";
            string[] cells =
            [
                tool.Tool == 0 ? "(sem T)" : $"T{tool.Tool}",
                tool.Tool == 0 ? "—" : SizeText(tool.Tool) + (FromCam(tool.Tool) ? " · do CAM" : ""),
                tool.FirstLine.ToString(),
                DurationFormat.Format(tool.TotalTime),
                DurationFormat.Format(tool.CuttingTime),
                DurationFormat.Format(tool.RapidTime),
                DurationFormat.Format(tool.DwellTime),
                feed,
                tool.MinZ is { } z ? $"{z:0.###}" : "—",
                Distance(tool.CuttingDistance),
                Distance(tool.RapidDistance),
            ];

            int line = tool.FirstLine;
            AddRow(grid, row++, cells, () => LineRequested?.Invoke(this, line));
        }
    }

    /// <summary>Torno: a geometria do cadastro (broca e macho com Ø), "—" sem cadastro, nunca um Ø de fresa; fresa: o Ø.</summary>
    private string SizeText(int tool) => _lathe
        ? LatheToolText(tool) is { Length: > 0 } d ? d : "—"
        : $"{DiameterOf(tool):0.###}";

    private void FillBounds(Grid grid, ProgramAnalysis? analysis)
    {
        string[] headers = ["", "X mín.", "X máx.", "Y mín.", "Y máx.", "Z mín.", "Z máx."];
        PrepareGrid(grid, headers.Length, 2);
        AddHeader(grid, headers);

        if (analysis is null)
        {
            return;
        }

        AddRow(grid, 1, BoundsCells("Corte", analysis.ToolPath.CuttingBounds), null);
        AddRow(grid, 2, BoundsCells("Todos (com G00)", analysis.ToolPath.Bounds), null);
    }

    private static string[] BoundsCells(string label, Bounds3 b) => b.IsEmpty
        ? [label, "—", "—", "—", "—", "—", "—"]
        : [label, N(b.Min.X), N(b.Max.X), N(b.Min.Y), N(b.Max.Y), N(b.Min.Z), N(b.Max.Z)];

    // ───────────────────────── Montagem das tabelas ─────────────────────────

    private static void PrepareGrid(Grid grid, int columns, int rows)
    {
        grid.Children.Clear();
        grid.ColumnDefinitions.Clear();
        grid.RowDefinitions.Clear();
        for (int c = 0; c < columns; c++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        }

        for (int r = 0; r <= rows; r++)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        }
    }

    private static void AddHeader(Grid grid, string[] headers)
    {
        var background = new Border { Background = HeaderBrush };
        Grid.SetColumnSpan(background, headers.Length);
        grid.Children.Add(background);

        for (int c = 0; c < headers.Length; c++)
        {
            grid.Children.Add(Cell(headers[c], 0, c, bold: true));
        }
    }

    /// <summary>Linha da tabela; com "onClick", a linha fica clicável (com destaque ao passar o mouse).</summary>
    private static void AddRow(Grid grid, int row, string[] cells, Action? onClick)
    {
        var background = new Border { Background = Brushes.Transparent };
        Grid.SetRow(background, row);
        Grid.SetColumnSpan(background, cells.Length);
        grid.Children.Add(background);

        var texts = new List<TextBlock>();
        for (int c = 0; c < cells.Length; c++)
        {
            TextBlock text = Cell(cells[c], row, c, bold: c == 0);
            texts.Add(text);
            grid.Children.Add(text);
        }

        if (onClick is null)
        {
            return;
        }

        // O fundo fica atrás dos textos: os eventos dos textos também acionam a linha
        void Enter(object? s, PointerEventArgs e) => background.Background = HoverBrush;
        void Leave(object? s, PointerEventArgs e) => background.Background = Brushes.Transparent;
        void Click(object? s, PointerPressedEventArgs e) => onClick();

        foreach (Control control in texts.Cast<Control>().Prepend(background))
        {
            control.Cursor = new Cursor(StandardCursorType.Hand);
            control.PointerEntered += Enter;
            control.PointerExited += Leave;
            control.PointerPressed += Click;
        }

        ToolTip.SetTip(background, "Clique para ir à linha no editor");
    }

    private static TextBlock Cell(string text, int row, int column, bool bold)
    {
        var block = new TextBlock
        {
            Text = text,
            Margin = new Thickness(8, 4, 14, 4),
            FontSize = 12,
            FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal,
            HorizontalAlignment = column == 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetRow(block, row);
        Grid.SetColumn(block, column);
        return block;
    }

    private static string Distance(double mm) => mm >= 10_000 ? string.Format(Br, "{0:N2} m", mm / 1000) : string.Format(Br, "{0:N1} mm", mm);

    private static string N(double value) => value.ToString("0.###", Br);
}
