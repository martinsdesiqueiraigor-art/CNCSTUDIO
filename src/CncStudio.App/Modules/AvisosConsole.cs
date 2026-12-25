using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace CncStudio.App.Modules;

/// <summary>Nível de uma mensagem do console, do mais grave ao menos grave.</summary>
public enum AvisoNivel { Erro, Aviso, Conferir, Info }

/// <summary>
/// Console de avisos (UI-PRO-P2), embaixo da vista do Trabalho fresa e torno. Junta num lugar só o que antes eram linhas laranja
/// sob o 3D (avisos do programa e T em conflito com o banco) e o texto vermelho da coluna da árvore (mensagens de andamento e
/// de erro). Cada linha tem nível: Erro, Aviso, Conferir ou Info. Recolhe e abre; recolhido, mostra a contagem. Só tela: os
/// textos vêm do Core e das telas, sem mudar. CAM-AVISOS-01: na fresa as linhas são a lista única do Core
/// (<see cref="ShowList"/>, em AvisosConsole.List.cs); o torno continua com os níveis de antes.
/// </summary>
public sealed partial class AvisosConsole : Border
{
    private readonly TextBlock _title = new() { FontSize = 12, FontWeight = FontWeight.SemiBold, Foreground = CamColors.TextBrush, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _arrow = new() { FontSize = 11, Foreground = CamColors.MutedBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };
    private readonly Button _header = new() { Padding = new Thickness(0), Background = Brushes.Transparent, BorderThickness = new Thickness(0), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch };
    private readonly ScrollViewer _scroll = new() { MaxHeight = 92, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled, AllowAutoHide = false, Margin = new Thickness(0, 4, 0, 0) };
    private readonly StackPanel _rows = new() { Spacing = 2 };

    private IReadOnlyList<string> _warnings = [];
    private IReadOnlyList<string> _derived = [];
    private IReadOnlyList<string> _checks = [];
    private bool _open; // CAM-GEOM-01: começa recolhido, em uma linha, na fresa e no torno

    /// <summary>Mensagens de andamento e de erro das telas (o que antes era o texto vermelho da árvore).</summary>
    public MessageChannel Messages { get; }

    public AvisosConsole()
    {
        Messages = new MessageChannel(this);
        _graveBox = new Border { Child = _graveTag, Background = UiKit.Status("bad").Bg, CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 0), Margin = new Thickness(8, 0), VerticalAlignment = VerticalAlignment.Center, IsVisible = false };
        Background = CamColors.PanelBrush;
        BorderBrush = CamColors.BorderBrush;
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(8);
        Padding = new Thickness(10, 5);
        _header.Click += (_, _) => { ToggleOpen(); Render(); };
        ToolTip.SetTip(_header, "Recolher ou abrir o console de avisos");
        _scroll.Content = _rows;
        Child = new StackPanel { Children = { BuildHeader(), _scroll } };
        Render();
    }

    /// <summary>Avisos do programa (do Core) e T em conflito com o banco ativo (nível Conferir).</summary>
    public void SetWarnings(IEnumerable<string> warnings, IEnumerable<string> checks, IEnumerable<string>? infos = null)
    {
        _warnings = [.. warnings.Distinct()];
        _checks = [.. checks.Distinct()];
        _infos = [.. (infos ?? []).Distinct()];
        Render();
    }

    // CAM-RESTO-01: linhas do programa que só informam (nível Info)
    private List<string> _infos = [];

    /// <summary>Erros calculados pela tela (CAM-STOCK-03b: gouge da peça × bruto); nível Erro, trocados a cada cálculo.</summary>
    public void SetDerivedErrors(IEnumerable<string> errors)
    {
        List<string> next = [.. errors.Distinct()];
        if (next.SequenceEqual(_derived))
        {
            return;
        }

        _derived = next;
        Render();
    }

    /// <summary>Quantas mensagens há agora, por nível.</summary>
    public int Count(AvisoNivel level) => Entries().Count(e => e.Level == level);

    private IEnumerable<(AvisoNivel Level, string Text)> Entries()
    {
        var all = new List<(AvisoNivel, string)>();
        all.AddRange(Messages.Entries);
        all.AddRange(_derived.Select(w => (AvisoNivel.Erro, w)));
        all.AddRange(_warnings.Select(w => (AvisoNivel.Aviso, w)));
        all.AddRange(_checks.Select(w => (AvisoNivel.Conferir, w)));
        all.AddRange(_infos.Select(w => (AvisoNivel.Info, w)));
        return all.OrderBy(e => (int)e.Item1);
    }

    private void Render()
    {
        if (_list is not null)
        {
            RenderList();
            return;
        }

        var entries = Entries().ToList();
        _rows.Children.Clear();
        foreach ((AvisoNivel level, string text) in entries)
        {
            _rows.Children.Add(Row(level, text));
        }

        _arrow.Text = _open ? "▾" : "▸";
        _title.Text = "Avisos";
        (_state.Text, bool error) = Summary(entries);
        _state.IsVisible = true;
        _state.FontWeight = entries.All(e => e.Level == AvisoNivel.Info) ? FontWeight.Normal : FontWeight.SemiBold;
        _state.Foreground = entries.All(e => e.Level == AvisoNivel.Info) ? CamColors.MutedBrush : UiKit.Status(error ? "bad" : "pending").Fg;
        // recolhido, o erro (ou, sem erro, a última mensagem de um comando) aparece na própria linha
        string? line = _open ? null : error ? entries[0].Text : Messages.Entries.Select(e => e.Item2).FirstOrDefault();
        _graveText.IsVisible = line is not null;
        _graveText.Text = line;
        _graveText.Margin = new Thickness(10, 0, 8, 0);
        ToolTip.SetTip(_graveText, line);
        Background = error && !_open ? GraveLineBrush : CamColors.PanelBrush;
        BorderBrush = error && !_open ? GraveBorderBrush : CamColors.BorderBrush;
        _scroll.IsVisible = _open && entries.Count > 0;
        IsVisible = true;
    }

    private static (string Text, bool Error) Summary(List<(AvisoNivel Level, string Text)> entries)
    {
        int errors = entries.Count(e => e.Level == AvisoNivel.Erro), infos = entries.Count(e => e.Level == AvisoNivel.Info);
        int check = entries.Count - errors - infos;
        List<string> parts = [];
        if (errors > 0)
        {
            parts.Add(errors == 1 ? "1 erro" : $"{errors} erros");
        }

        if (check > 0)
        {
            parts.Add($"{check} para conferir");
        }

        return (parts.Count == 0 ? "nada para conferir" : string.Join(" · ", parts), errors > 0);
    }

    private static Grid Row(AvisoNivel level, string text, bool oneLine = false)
    {
        (IBrush fg, IBrush bg) = level switch
        {
            AvisoNivel.Erro => UiKit.Status("bad"),
            AvisoNivel.Aviso => UiKit.Status("pending"),
            AvisoNivel.Conferir => (CamColors.SelectBrush, CamColors.SelectBgBrush),
            _ => UiKit.Status("neutral"),
        };
        string label = level switch { AvisoNivel.Erro => "Erro", AvisoNivel.Aviso => "Aviso", AvisoNivel.Conferir => "Conferir", _ => "Info" };
        var tag = new Border
        {
            Background = bg,
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 1),
            Margin = new Thickness(0, 1, 8, 0),
            MinWidth = 56,
            VerticalAlignment = VerticalAlignment.Top,
            Child = new TextBlock { Text = label, FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = fg, HorizontalAlignment = HorizontalAlignment.Center },
        };
        var body = new TextBlock
        {
            Text = text, FontSize = 12, Foreground = CamColors.TextBrush, TextWrapping = oneLine ? TextWrapping.NoWrap : TextWrapping.Wrap,
            TextTrimming = oneLine ? TextTrimming.CharacterEllipsis : TextTrimming.None,
        };
        if (oneLine)
        {
            ToolTip.SetTip(body, text);
        }

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        grid.Children.Add(tag);
        Grid.SetColumn(body, 1);
        grid.Children.Add(body);
        return grid;
    }

    /// <summary>
    /// Mantém a escrita de antes (<c>Errors.Text = "• ..."</c>) das telas: cada linha vira uma mensagem do console, com o nível
    /// decidido pelo texto (Info para andamento, Conferir para coisa a olhar, Erro para falha). Texto vazio limpa.
    /// </summary>
    public sealed class MessageChannel
    {
        private readonly AvisosConsole _owner;
        private string _text = "";
        internal MessageChannel(AvisosConsole owner) => _owner = owner;

        internal List<(AvisoNivel, string)> Entries { get; private set; } = [];

        public string Text
        {
            get => _text;
            set
            {
                _text = value ?? "";
                Entries = [.. _text.Split('\n')
                    .Select(l => l.Trim().TrimStart('•', '⚠').Trim())
                    .Where(l => l.Length > 0)
                    
                    .Select(l => (_owner._list is null ? Classify(l) : ClassifyMill(l), l))];
                _owner.Render();
            }
        }

        /// <summary>Nível pelo texto da mensagem. Fora das listas abaixo, a mensagem é tratada como erro (o mais seguro).</summary>
        internal static AvisoNivel Classify(string line)
        {
            string[] check = ["STL lida em mm", "descarta", "ficaram Incompletas", "não foram achadas", "não desenha bruto", "O desenho já tem", "não é a mesma peça", "Preencha antes", "Não é de revolução", "o torno não faz"];
            string[] info = ["achada ao lado do trabalho", "Lendo ", "lido em", "Operação criada", "criada(s)", "criadas na árvore", "criado nas faces escolhidas", "Trabalho novo", "Trabalho de torno novo", "Programa enviado", "trocada", "escolhida(s)", "Clique nas faces", "Abra o DXF do perfil", "Programa salvo:", ": clique n", "folha de setup…", "Folha de setup aberta"];
            if (check.Any(k => line.Contains(k, StringComparison.OrdinalIgnoreCase)))
                return AvisoNivel.Conferir;
            if (info.Any(k => line.Contains(k, StringComparison.OrdinalIgnoreCase)))
                return AvisoNivel.Info;
            return AvisoNivel.Erro;
        }
    }
}
