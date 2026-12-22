using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using CncStudio.App.Settings;
using CncStudio.Core.Dnc;

namespace CncStudio.App.Dnc;

/// <summary>Programa aberto no editor, como a aba Máquina precisa dele.</summary>
public readonly record struct DncProgram(string Text, string FileName, string Dialect);

/// <summary>
/// DESK-DNC-01: aba Máquina (imagem 06). ① porta e perfil da máquina, ② enviar o programa do editor (prévia, barra,
/// aviso de pausa, Parar), ③ receber numa aba nova e as últimas transmissões. Mesmas regras e textos do Code web
/// (DncText e DncProfile do Core); a porta é a serial do Windows (SerialDncPort). Funciona sem internet.
/// </summary>
public sealed class DncPanel : UserControl
{
    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
    private const string Manual = "conferir no manual ou no parâmetro da máquina";

    private readonly AppSettings _settings;
    private readonly Func<DncProgram> _program;
    private DncProfileList _profiles;
    private bool _editing;
    private bool _busy;
    private bool _receiving;
    private CancellationTokenSource? _cancel;
    private DncPrepared? _prepared;
    private string _preparedName = "";

    // ① porta e perfil
    private readonly Ellipse _portDot = new() { Width = 10, Height = 10, VerticalAlignment = VerticalAlignment.Center };
    internal readonly ComboBox PortBox = new() { MinWidth = 240, PlaceholderText = "Escolher a porta (COM)" };
    private readonly TextBlock _portStatus = new() { TextWrapping = TextWrapping.Wrap, FontSize = 12.5 };
    internal readonly ComboBox ProfileBox = new() { HorizontalAlignment = HorizontalAlignment.Stretch, PlaceholderText = "Perfil: nenhum (crie um para a máquina)" };
    private readonly Button _editButton = new() { Content = "Editar perfil" };
    private readonly Button _newButton = new() { Content = "+ Novo" };
    private readonly Button _exportButton = new() { Content = "Exportar para a caixa…" };
    private readonly Grid _summary = new() { ColumnDefinitions = new ColumnDefinitions("110,*,110,*"), Margin = new Thickness(0, 10, 0, 0) };
    private readonly StackPanel _editRows = new() { Spacing = 6, Margin = new Thickness(0, 10, 0, 0) };
    private readonly TextBlock _missing = new() { TextWrapping = TextWrapping.Wrap, FontSize = 12.5, Margin = new Thickness(0, 8, 0, 0) };

    // ② enviar
    private readonly TextBlock _fileName = new() { FontSize = 15, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _fileInfo = new() { FontSize = 13.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
    private readonly Border _checkBadge = new() { CornerRadius = new CornerRadius(12), Padding = new Thickness(10, 3), BorderThickness = new Thickness(1) };
    private readonly TextBlock _checkText = new() { FontSize = 12.5 };
    private readonly TextBlock _problems = new() { TextWrapping = TextWrapping.Wrap, FontSize = 12.5 };
    private readonly TextBlock _preview = new() { FontFamily = new FontFamily("Consolas, Cascadia Mono, DejaVu Sans Mono, monospace"), FontSize = 13, TextWrapping = TextWrapping.Wrap };
    internal readonly ProgressBar Progress = new() { Minimum = 0, Maximum = 1, Height = 10, MinHeight = 10, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _progressText = new() { FontFamily = new FontFamily("Consolas, Cascadia Mono, DejaVu Sans Mono, monospace"), FontSize = 14, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
    private readonly Border _pauseBadge = new() { CornerRadius = new CornerRadius(12), Padding = new Thickness(10, 3), BorderThickness = new Thickness(1), IsVisible = false };
    private readonly TextBlock _pauseText = new() { FontSize = 13 };
    private readonly TextBlock _sendStatus = new() { TextWrapping = TextWrapping.Wrap, FontSize = 13, VerticalAlignment = VerticalAlignment.Center };
    internal readonly Button SendButton = new() { Content = "▶  Enviar para a máquina", Padding = new Thickness(16, 7) };
    internal readonly Button StopButton = new() { Content = "■  Parar", Padding = new Thickness(16, 7), IsEnabled = false };

    // ③ receber
    internal readonly Button ReceiveButton = new() { Content = "⇩  Receber programa", Padding = new Thickness(16, 7) };
    private readonly TextBlock _receiveNote = new() { TextWrapping = TextWrapping.Wrap, FontSize = 13, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
    private readonly TextBlock _receiveStatus = new() { TextWrapping = TextWrapping.Wrap, FontSize = 13 };
    private readonly Grid _log = new() { ColumnDefinitions = new ColumnDefinitions("130,110,*,Auto") };

    /// <summary>Ir para a linha N do editor (a linha enviada fica marcada).</summary>
    public event Action<int>? LineSent;

    /// <summary>Abrir o recebido numa aba nova (nome, texto).</summary>
    public event Action<string, string>? Received;

    /// <summary>Envio ou recepção em andamento (o editor fica só leitura durante o envio).</summary>
    public event Action<bool>? BusyChanged;

    public DncPanel(AppSettings settings, Func<DncProgram> program)
    {
        _settings = settings;
        _program = program;
        (_profiles, string? warning) = DncProfileJson.Parse(settings.DncProfiles);
        Content = Build();
        if (warning is not null) SetText(_portStatus, warning, Warn);

        PortBox.SelectionChanged += (_, _) =>
        {
            if (PortBox.SelectedItem is string name && name != _settings.DncPort)
            {
                _settings.DncPort = name;
                _settings.Save();
            }
            RefreshPort();
        };
        ProfileBox.SelectionChanged += (_, _) =>
        {
            if (ProfileBox.SelectedIndex >= 0 && ProfileBox.SelectedIndex != _settings.DncSelected)
            {
                _settings.DncSelected = ProfileBox.SelectedIndex;
                _settings.Save();
                _editing = false;
            }
            RefreshProfile();
        };
        _editButton.Click += (_, _) => { _editing = !_editing; RefreshProfile(); };
        _newButton.Click += (_, _) => NewProfile();
        _exportButton.Click += async (_, _) => await ExportProfilesAsync();
        SendButton.Click += async (_, _) => await SendAsync();
        StopButton.Click += (_, _) => _cancel?.Cancel();
        ReceiveButton.Click += async (_, _) =>
        {
            if (_receiving) _cancel?.Cancel(); // durante a recepção o mesmo botão é o Parar
            else await ReceiveAsync();
        };

        FillPorts();
        FillProfiles();
        FillLog();
    }

    private DncProfile? Current =>
        ProfileBox.SelectedIndex >= 0 && ProfileBox.SelectedIndex < _profiles.Profiles.Count ? _profiles.Profiles[ProfileBox.SelectedIndex] : null;

    private string? PortName => PortBox.SelectedItem as string;

    /// <summary>Envio ou recepção em andamento.</summary>
    public bool IsBusy => _busy;

    // ───────────── Montagem ─────────────

    private Control Build()
    {
        var help = new Button { Content = "Ajuda do cabo" };
        help.Flyout = new Flyout { Content = CableHelp(), Placement = PlacementMode.BottomEdgeAlignedRight };
        var title = new DockPanel { Margin = new Thickness(16, 10, 16, 10) };
        DockPanel.SetDock(help, Dock.Right);
        title.Children.Add(help);
        title.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock { Text = "⇄ Máquina (DNC)", FontSize = 17, FontWeight = FontWeight.SemiBold, Foreground = Res("TextPrimary", "#E6EDF3") },
                new TextBlock { Text = "enviar e receber pela RS-232 · funciona sem internet", FontSize = 13.5, Foreground = Res("TextMuted", "#8B98A5"), VerticalAlignment = VerticalAlignment.Center },
            },
        });

        // ① porta e perfil
        var refresh = new Button { Content = "Trocar porta" };
        ToolTip.SetTip(refresh, "Procura de novo as portas (ligue o cabo USB-RS232 antes)");
        refresh.Click += (_, _) => { FillPorts(); PortBox.IsDropDownOpen = PortBox.ItemCount > 1; };
        var cable = new Button { Content = "Testar cabo" };
        ToolTip.SetTip(cable, "Com um jumper entre os pinos 2 e 3 do adaptador, o texto enviado tem que voltar igual");
        cable.Click += async (_, _) => await LoopbackAsync();
        var portRow = new DockPanel();
        var portRight = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { refresh, cable } };
        DockPanel.SetDock(portRight, Dock.Right);
        portRow.Children.Add(portRight);
        portRow.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { _portDot, PortBox } });

        var profileRow = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
        var profileRight = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(10, 0, 0, 0), Children = { _editButton, _newButton, _exportButton } };
        DockPanel.SetDock(profileRight, Dock.Right);
        profileRow.Children.Add(profileRight);
        profileRow.Children.Add(ProfileBox);

        var card1 = Card("1", "Porta e perfil da máquina", new StackPanel
        {
            Children = { portRow, _portStatus, profileRow, _summary, _editRows, _missing },
        });

        // ② enviar
        var fileRow = new DockPanel();
        _checkBadge.Child = _checkText;
        DockPanel.SetDock(_checkBadge, Dock.Right);
        fileRow.Children.Add(_checkBadge);
        fileRow.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { _fileName, _fileInfo } });
        var previewBox = new Border
        {
            CornerRadius = new CornerRadius(6), Padding = new Thickness(12, 8), BorderThickness = new Thickness(1),
            BorderBrush = Res("SubtleBorder", "#30363D"), Background = Res("EditorBackground", "#0D1117"), Child = _preview,
        };
        var bar = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
        DockPanel.SetDock(_progressText, Dock.Right);
        bar.Children.Add(_progressText);
        bar.Children.Add(Progress);
        Progress.Foreground = Res("ActionBrush", "#F08A24");
        _pauseBadge.Child = _pauseText;
        var pauseRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Margin = new Thickness(0, 10, 0, 0), Children = { _pauseBadge, _sendStatus } };
        SendButton.Background = Res("ActionBrush", "#F08A24");
        SendButton.Foreground = Brushes.White;
        StopButton.BorderBrush = Res("ErrorBrush", "#FF7B72");
        StopButton.Foreground = Res("ErrorBrush", "#FF7B72");
        StopButton.BorderThickness = new Thickness(1);
        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 12, Margin = new Thickness(0, 10, 0, 0),
            Children =
            {
                SendButton, StopButton,
                new TextBlock { Text = "a linha enviada fica marcada no editor", FontSize = 13, Foreground = Res("TextMuted", "#8B98A5"), VerticalAlignment = VerticalAlignment.Center },
            },
        };
        var card2 = Card("2", "Enviar para a máquina", new StackPanel
        {
            Children =
            {
                fileRow, _problems,
                new TextBlock { Text = "Como vai sair (com o perfil):", FontSize = 13, Foreground = Res("TextMuted", "#8B98A5"), Margin = new Thickness(0, 10, 0, 4) },
                previewBox, bar, pauseRow, actions,
            },
        });

        // ③ receber
        var receiveRow = new DockPanel();
        DockPanel.SetDock(ReceiveButton, Dock.Left);
        receiveRow.Children.Add(ReceiveButton);
        receiveRow.Children.Add(_receiveNote);
        var card3 = Card("3", "Receber da máquina", new StackPanel
        {
            Spacing = 6,
            Children =
            {
                receiveRow, _receiveStatus,
                new TextBlock { Text = "Últimas transmissões", FontSize = 13, Foreground = Res("TextMuted", "#8B98A5"), Margin = new Thickness(0, 8, 0, 0) },
                _log,
            },
        });

        var body = new StackPanel { Spacing = 12, Margin = new Thickness(16, 0, 16, 16), Children = { card1, card2, card3 } };
        var root = new DockPanel { Background = Res("PanelBackground", "#0D1117") };
        var head = new Border { BorderThickness = new Thickness(0, 0, 0, 1), BorderBrush = Res("SubtleBorder", "#30363D"), Child = title, Margin = new Thickness(0, 0, 0, 12) };
        DockPanel.SetDock(head, Dock.Top);
        root.Children.Add(head);
        root.Children.Add(new ScrollViewer { Content = body, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });
        return root;
    }

    private Border Card(string number, string title, Control content)
    {
        var badge = new Border
        {
            Width = 26, Height = 26, CornerRadius = new CornerRadius(13), Background = Res("ActionBrush", "#F08A24"),
            Child = new TextBlock { Text = number, Foreground = Brushes.White, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
        var head = new Border
        {
            Padding = new Thickness(16, 10), BorderThickness = new Thickness(0, 0, 0, 1), BorderBrush = Res("SubtleBorder", "#30363D"),
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 12,
                Children = { badge, new TextBlock { Text = title, FontSize = 15.5, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center } },
            },
        };
        return new Border
        {
            CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), BorderBrush = Res("SubtleBorder", "#30363D"),
            Background = Res("CardBackground", "#1C2330"),
            Child = new StackPanel { Children = { head, new Border { Padding = new Thickness(16, 12, 16, 14), Child = content } } },
        };
    }

    private Control CableHelp()
    {
        static TextBlock Line(string text, bool bold = false) => new()
        {
            Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 13, MaxWidth = 440,
            FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal,
        };
        return new StackPanel
        {
            Spacing = 6, Margin = new Thickness(4),
            Children =
            {
                Line("Cabo do PC até a máquina", bold: true),
                Line("Null modem DB9 (PC ↔ máquina): pino 2 ↔ 3, 3 ↔ 2 e 5 ↔ 5 (terra)."),
                Line("MCS antigo com DB25: 2 ↔ 2, 3 ↔ 3 e 5 ↔ 7. Conferir no manual da máquina."),
                Line("Adaptador USB-RS232", bold: true),
                Line("Instale o driver do adaptador (CH340, FTDI, PL2303 ou CP210x). A porta aparece como COM3, COM4… no Gerenciador de Dispositivos do Windows; é ela que se escolhe aqui."),
                Line("Testar cabo", bold: true),
                Line("Ponha um jumper entre os pinos 2 e 3 do adaptador e clique em Testar cabo: o texto enviado tem que voltar igual. Depois tire o jumper e ligue na máquina."),
                Line("Velocidade, paridade, stop e fluxo vêm do manual ou do parâmetro da máquina: o perfil não inventa valor."),
            },
        };
    }

    // ───────────── Porta ─────────────

    private void FillPorts()
    {
        var names = SerialDncPort.PortNames().ToList();
        if (!string.IsNullOrEmpty(_settings.DncPort) && !names.Contains(_settings.DncPort, StringComparer.OrdinalIgnoreCase) && PortBox.SelectedItem is string chosen && chosen == _settings.DncPort)
        {
            names.Add(chosen); // continua a escolhida (ex.: porta virtual) até o usuário trocar
        }

        PortBox.ItemsSource = names;
        string? pick = names.FirstOrDefault(n => string.Equals(n, _settings.DncPort, StringComparison.OrdinalIgnoreCase))
            ?? (names.Count == 1 ? names[0] : null);
        PortBox.SelectedItem = pick;
        RefreshPort();
    }

    /// <summary>Usa uma porta que não está na lista do sistema (fotos e testes com porta virtual).</summary>
    internal void UsePort(string name)
    {
        var names = (PortBox.ItemsSource as IEnumerable<string>)?.ToList() ?? [];
        if (!names.Contains(name)) names.Add(name);
        PortBox.ItemsSource = names;
        PortBox.SelectedItem = name;
    }

    private void RefreshPort()
    {
        bool has = PortName is not null;
        _portDot.Fill = has ? Res("ReadyBrush", "#3DBE6A") : Res("PendingBrush", "#E3B341");
        if (!has)
        {
            SetText(_portStatus, PortBox.ItemCount == 0
                ? "Nenhuma porta encontrada. Ligue o cabo USB-RS232 e clique em Trocar porta (veja a Ajuda do cabo)."
                : "Escolha a porta do cabo.", Warn);
        }
        else if (_portStatus.Tag as string != "teste")
        {
            _portStatus.Text = "";
        }

        _portStatus.IsVisible = _portStatus.Text?.Length > 0;
        RefreshButtons();
    }

    // ───────────── Perfis ─────────────

    private void FillProfiles()
    {
        ProfileBox.ItemsSource = _profiles.Profiles.Select(p => "Perfil: " + (p.Name.Length > 0 ? p.Name : "(sem nome)")).ToList();
        int index = _settings.DncSelected ?? 0;
        ProfileBox.SelectedIndex = _profiles.Profiles.Count == 0 ? -1 : Math.Clamp(index, 0, _profiles.Profiles.Count - 1);
        RefreshProfile();
    }

    private void SaveProfiles()
    {
        _settings.DncProfiles = DncProfileJson.Serialize(_profiles);
        _settings.DncSelected = ProfileBox.SelectedIndex;
        _settings.Save();
    }

    private void NewProfile()
    {
        // Nada suposto: só o nome; o resto fica vazio até preencher
        _profiles.Profiles.Add(new DncProfile { Name = $"Máquina {_profiles.Profiles.Count + 1}" });
        _settings.DncSelected = _profiles.Profiles.Count - 1;
        SaveProfiles();
        _editing = true;
        FillProfiles();
    }

    private void RenameCurrentInList()
    {
        int index = ProfileBox.SelectedIndex;
        var items = _profiles.Profiles.Select(p => "Perfil: " + (p.Name.Length > 0 ? p.Name : "(sem nome)")).ToList();
        ProfileBox.ItemsSource = items;
        ProfileBox.SelectedIndex = index;
    }

    private void RefreshProfile()
    {
        DncProfile? p = Current;
        bool complete = p is not null && p.MissingForSend().Count == 0 && p.MissingForReceive().Count == 0;
        bool editing = p is not null && (_editing || !complete);
        _editButton.IsVisible = p is not null && complete;
        _editButton.Content = editing ? "Pronto" : "Editar perfil";
        _summary.IsVisible = p is not null && !editing;
        _editRows.IsVisible = editing;
        _summary.Children.Clear();
        _editRows.Children.Clear();
        if (p is not null && !editing)
        {
            string parity = p.Parity switch { DncParity.Even => "E", DncParity.Odd => "O", _ => "N" };
            Summary(0, 0, "Velocidade", $"{p.BaudRate} baud · {p.DataBits}{parity}{p.StopBits}");
            Summary(0, 2, "Fluxo", FlowText(p.Flow));
            Summary(1, 0, "Fim de linha", LineEndText(p.LineEnd));
            Summary(1, 2, "Início e fim", (p.Marker == DncMarker.Percent ? "%" : "nada") + $" · {p.LeaderNulls} nulos antes" + (p.SiemensHeader == true ? " · cabeçalho Siemens" : ""));
            Summary(2, 0, "Recepção", p.ReceiveEnd == DncReceiveEnd.Marker ? "termina no 2º %" : $"termina com {p.SilenceSeconds} s de silêncio");
            Summary(2, 2, "Bloco", $"{p.BlockSize} bytes · aviso de pausa {p.PauseWarningSeconds} s");
            Summary(3, 0, "Gotejamento", DripText(p.DripFeed) ?? "a definir");
        }

        if (p is not null && editing)
        {
            BuildEditRows(p);
        }

        if (p is null)
        {
            SetText(_missing, "Nenhum perfil ainda. Clique em + Novo e preencha com os valores do manual da máquina.", Warn);
        }
        else
        {
            var missing = p.MissingForSend().Concat(p.MissingForReceive()).Distinct().ToList();
            SetText(_missing, missing.Count == 0 ? "" : "Falta preencher: " + string.Join(", ", missing) + ".", Warn);
        }

        _missing.IsVisible = _missing.Text?.Length > 0;
        _receiveNote.Text = p?.ReceiveEnd switch
        {
            DncReceiveEnd.Marker => "abre numa aba nova; nunca grava por cima. Termina no % que fecha o programa.",
            DncReceiveEnd.Silence => $"abre numa aba nova; nunca grava por cima. Termina com {p.SilenceSeconds?.ToString(CultureInfo.InvariantCulture) ?? "?"} s de silêncio.",
            _ => "abre numa aba nova; nunca grava por cima.",
        };
        RefreshSend();
    }

    private static string? DripText(bool? drip) => drip switch { true => "sim (executa enquanto recebe)", false => "não (grava na memória)", _ => null };

    /// <summary>Grava todos os perfis em casillas-dnc.json, para copiar na raiz do pendrive da caixa DNC.</summary>
    private async Task ExportProfilesAsync()
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage) return;
        Avalonia.Platform.Storage.IStorageFile? file = await storage.SaveFilePickerAsync(new Avalonia.Platform.Storage.FilePickerSaveOptions
        {
            Title = "Exportar perfis para a caixa DNC (raiz do pendrive)",
            SuggestedFileName = "casillas-dnc.json",
            DefaultExtension = "json",
            FileTypeChoices = [new Avalonia.Platform.Storage.FilePickerFileType("Perfis da caixa DNC") { Patterns = ["*.json"] }],
        });
        if (file is null) return;
        await using System.IO.Stream stream = await file.OpenWriteAsync();
        stream.SetLength(0);
        await using var writer = new System.IO.StreamWriter(stream);
        await writer.WriteAsync(DncProfileJson.Serialize(_profiles));
        SetText(_portStatus, $"{_profiles.Profiles.Count} perfil(is) exportado(s) para {file.Name}. Copie na raiz do pendrive da caixa.", Res("ReadyBrush", "#3DBE6A"));
        _portStatus.IsVisible = true;
    }

    private void Summary(int row, int column, string label, string value)
    {
        while (_summary.RowDefinitions.Count <= row) _summary.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        var l = new TextBlock { Text = label, FontSize = 13.5, Foreground = Res("TextMuted", "#8B98A5"), Margin = new Thickness(0, 2) };
        var v = new TextBlock { Text = value, FontSize = 13.5, Margin = new Thickness(0, 2), TextWrapping = TextWrapping.Wrap };
        Grid.SetRow(l, row); Grid.SetColumn(l, column);
        Grid.SetRow(v, row); Grid.SetColumn(v, column + 1);
        _summary.Children.Add(l);
        _summary.Children.Add(v);
    }

    private void BuildEditRows(DncProfile p)
    {
        var name = new TextBox { Text = p.Name, Watermark = "Nome do perfil (ex.: Torno MCS 500)" };
        name.LostFocus += (_, _) =>
        {
            string text = name.Text?.Trim() ?? "";
            if (text == p.Name) return;
            p.Name = text;
            SaveProfiles();
            RenameCurrentInList();
        };
        _editRows.Children.Add(Row("Nome", name, "como aparece na lista"));
        Choice(p, "Velocidade (baud)", p.BaudRate?.ToString(CultureInfo.InvariantCulture),
            DncProfile.BaudRates.Select(b => (b.ToString(CultureInfo.InvariantCulture), (Action)(() => p.BaudRate = b))), "Fanuc e MCS costumam 4800 ou 9600; " + Manual);
        Choice(p, "Bits de dados", p.DataBits?.ToString(CultureInfo.InvariantCulture),
            [("7", () => p.DataBits = 7), ("8", () => p.DataBits = 8)], "8 sem paridade 1 stop (8N1) ou 7 par 2 stop (7E2); " + Manual);
        Choice(p, "Paridade", p.Parity switch { DncParity.None => "nenhuma", DncParity.Even => "par (E)", DncParity.Odd => "ímpar (O)", _ => null },
            [("nenhuma", () => p.Parity = DncParity.None), ("par (E)", () => p.Parity = DncParity.Even), ("ímpar (O)", () => p.Parity = DncParity.Odd)], Manual);
        Choice(p, "Stop bits", p.StopBits?.ToString(CultureInfo.InvariantCulture),
            [("1", () => p.StopBits = 1), ("2", () => p.StopBits = 2)], Manual);
        Choice(p, "Controle de fluxo", p.Flow switch { DncFlow.None => "nenhum", DncFlow.XonXoff => "XON/XOFF (DC1/DC3)", DncFlow.RtsCts => "RTS/CTS (fios)", _ => null },
            [("nenhum", () => p.Flow = DncFlow.None), ("XON/XOFF (DC1/DC3)", () => p.Flow = DncFlow.XonXoff), ("RTS/CTS (fios)", () => p.Flow = DncFlow.RtsCts)], "MCS e Fanuc costumam XON/XOFF; " + Manual);
        Choice(p, "Fim de linha", p.LineEnd switch { DncLineEnd.Lf => "LF", DncLineEnd.CrLf => "CR LF", DncLineEnd.Cr => "CR", _ => null },
            [("LF", () => p.LineEnd = DncLineEnd.Lf), ("CR LF", () => p.LineEnd = DncLineEnd.CrLf), ("CR", () => p.LineEnd = DncLineEnd.Cr)], Manual);
        Choice(p, "Início e fim", p.Marker switch { DncMarker.None => "nada", DncMarker.Percent => "% … %", _ => null },
            [("% … %", () => p.Marker = DncMarker.Percent), ("nada", () => p.Marker = DncMarker.None)], "Fanuc usa %; " + Manual);
        Choice(p, "Cabeçalho Siemens", p.SiemensHeader switch { true => "sim (%_N_NOME_MPF)", false => "não", _ => null },
            [("não", () => p.SiemensHeader = false), ("sim (%_N_NOME_MPF)", () => p.SiemensHeader = true)], "só no Siemens; o nome vem do arquivo");
        Number(p, "Nulos antes", p.LeaderNulls, v => p.LeaderNulls = v, "0 a 1000; leitores antigos pedem alguns");
        Number(p, "Nulos depois", p.TrailerNulls, v => p.TrailerNulls = v, "0 a 1000");
        Number(p, "Bloco de envio (bytes)", p.BlockSize, v => p.BlockSize = v, "pequeno para parar logo no XOFF; ex.: 32");
        Number(p, "Aviso de pausa (s)", p.PauseWarningSeconds, v => p.PauseWarningSeconds = v, "tempo parado até avisar");
        Choice(p, "Fim da recepção", p.ReceiveEnd switch { DncReceiveEnd.Marker => "no 2º %", DncReceiveEnd.Silence => "silêncio", _ => null },
            [("no 2º %", () => p.ReceiveEnd = DncReceiveEnd.Marker), ("silêncio", () => p.ReceiveEnd = DncReceiveEnd.Silence)], "sem % no programa: silêncio");
        if (p.ReceiveEnd == DncReceiveEnd.Silence)
        {
            Number(p, "Silêncio (s)", p.SilenceSeconds, v => p.SilenceSeconds = v, "segundos sem nada que encerram");
        }

        Choice(p, "Gotejamento", DripText(p.DripFeed),
            [("não (grava na memória)", () => p.DripFeed = false), ("sim (executa enquanto recebe)", () => p.DripFeed = true)], "usado pela caixa DNC; o envio daqui é o mesmo");

        var delete = new Button { Content = "Excluir este perfil", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 6, 0, 0) };
        delete.Click += (_, _) =>
        {
            if (delete.Tag is not true)
            {
                delete.Tag = true;
                delete.Content = "Clique de novo para excluir";
                delete.Foreground = Res("ErrorBrush", "#FF7B72");
                return;
            }

            _profiles.Profiles.Remove(p);
            _settings.DncSelected = Math.Max(0, _profiles.Profiles.Count - 1);
            _editing = false;
            SaveProfiles();
            FillProfiles();
        };
        _editRows.Children.Add(delete);
    }

    private void Choice(DncProfile p, string label, string? value, IEnumerable<(string Text, Action Set)> options, string hint)
    {
        var list = options.ToList();
        var box = new ComboBox
        {
            ItemsSource = list.Select(o => o.Text).ToList(), PlaceholderText = "— preencher", MinWidth = 220,
            SelectedItem = value,
        };
        box.SelectionChanged += (_, _) =>
        {
            int i = box.SelectedIndex;
            if (i < 0 || list[i].Text == value) return;
            list[i].Set();
            SaveProfiles();
            Dispatcher.UIThread.Post(RefreshProfile);
        };
        _editRows.Children.Add(Row(label, box, hint));
    }

    private void Number(DncProfile p, string label, int? value, Action<int?> set, string hint)
    {
        var box = new TextBox { Text = value?.ToString(CultureInfo.InvariantCulture) ?? "", Watermark = "— preencher", MinWidth = 220, HorizontalAlignment = HorizontalAlignment.Left };
        box.LostFocus += (_, _) =>
        {
            int? n = int.TryParse(box.Text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : null;
            if (n == value) return;
            set(n);
            SaveProfiles();
            Dispatcher.UIThread.Post(RefreshProfile);
        };
        _editRows.Children.Add(Row(label, box, hint));
    }

    private Control Row(string label, Control input, string hint)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("170,240,*") };
        var l = new TextBlock { Text = label, FontSize = 13.5, VerticalAlignment = VerticalAlignment.Center };
        var h = new TextBlock { Text = hint, FontSize = 12, Foreground = Res("TextMuted", "#8B98A5"), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
        Grid.SetColumn(input, 1);
        Grid.SetColumn(h, 2);
        grid.Children.Add(l);
        grid.Children.Add(input);
        grid.Children.Add(h);
        return grid;
    }

    private static string FlowText(DncFlow? flow) => flow switch { DncFlow.XonXoff => "XON/XOFF", DncFlow.RtsCts => "RTS/CTS", _ => "nenhum" };

    private static string LineEndText(DncLineEnd? end) => end switch { DncLineEnd.CrLf => "CR LF", DncLineEnd.Cr => "CR", _ => "LF" };

    // ───────────── Envio ─────────────

    /// <summary>Prepara de novo o programa do editor (quando a aba abre, o programa ou o perfil mudam).</summary>
    public void RefreshSend()
    {
        if (_busy) return;
        DncProgram program = _program();
        DncProfile? p = Current;
        int lines = program.Text.Length == 0 ? 0 : program.Text.Split('\n').Length - (program.Text.EndsWith('\n') ? 1 : 0);
        _fileName.Text = program.FileName;
        _fileInfo.Text = string.Format(Br, "{0:N0} linhas · {1:0.0} KB · {2}", lines, System.Text.Encoding.UTF8.GetByteCount(program.Text) / 1024.0, program.Dialect);
        _fileInfo.Foreground = Res("TextMuted", "#8B98A5");
        _prepared = p is null ? null : DncText.Prepare(program.Text, program.FileName, p);
        _preparedName = program.FileName;
        if (_prepared is null)
        {
            Badge(_checkBadge, _checkText, "crie um perfil em ①", Warn);
            _preview.Text = "";
            _problems.IsVisible = false;
        }
        else
        {
            _preview.Text = _prepared.Preview.Length > 0 ? _prepared.Preview : "—";
            var problems = _prepared.Problems;
            bool profileMissing = problems.Any(x => x.Line == 0 && x.Message.StartsWith("Perfil incompleto", StringComparison.Ordinal));
            if (problems.Count == 0)
            {
                Badge(_checkBadge, _checkText, "✓ pronto para enviar", Ok);
            }
            else
            {
                Badge(_checkBadge, _checkText, profileMissing ? "perfil incompleto" : $"⚠ {problems.Count} problema(s)", profileMissing ? Warn : Bad);
            }

            _problems.Text = profileMissing ? "" : string.Join("\n", problems.Take(6).Select(x => (x.Line > 0 ? $"Linha {x.Line}: " : "") + x.Message))
                + (problems.Count > 6 ? $"\n… e mais {problems.Count - 6}" : "");
            _problems.Foreground = Res("ErrorBrush", "#FF7B72");
            _problems.IsVisible = _problems.Text.Length > 0;
            _problems.Margin = new Thickness(0, 6, 0, 0);
        }

        Progress.Value = 0;
        _progressText.Text = $"0 / {_prepared?.LineEnds.Length ?? lines}";
        _pauseBadge.IsVisible = false;
        _sendStatus.Text = _prepared is { CanSend: true } && PortName is null ? "Escolha a porta em ①." : "";
        _sendStatus.Foreground = Res("TextMuted", "#8B98A5");
        RefreshButtons();
    }

    private void RefreshButtons()
    {
        DncProfile? p = Current;
        SendButton.IsEnabled = !_busy && _prepared is { CanSend: true } && PortName is not null;
        ReceiveButton.IsEnabled = _receiving || (!_busy && p is not null && p.MissingForReceive().Count == 0 && PortName is not null);
        ReceiveButton.Content = _receiving ? "■  Parar a recepção" : "⇩  Receber programa";
        StopButton.IsEnabled = _busy;
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        PortBox.IsEnabled = !busy;
        ProfileBox.IsEnabled = !busy;
        _editButton.IsEnabled = !busy;
        _newButton.IsEnabled = !busy;
        _editRows.IsEnabled = !busy;
        RefreshButtons();
        BusyChanged?.Invoke(busy);
    }

    private async Task SendAsync()
    {
        RefreshSend();
        if (_prepared is not { CanSend: true } prepared || Current is not { } p || PortName is not { } port) return;
        string name = _preparedName;
        int total = prepared.LineEnds.Length;
        int shown = 0;
        _cancel = new CancellationTokenSource();
        SetBusy(true);
        _sendStatus.Text = "Abrindo a porta…";
        StopButton.BringIntoView(new Rect(0, 0, StopButton.Bounds.Width, StopButton.Bounds.Height + 20)); // o Parar fica à vista em tela baixa (1280×720)
        var progress = new Progress<DncSendProgress>(pr =>
        {
            Progress.Value = pr.Total == 0 ? 1 : (double)pr.Sent / pr.Total;
            _progressText.Text = $"{pr.LinesSent} / {pr.LineCount}";
            _pauseBadge.IsVisible = pr.State != DncSendState.Sending;
            if (pr.State == DncSendState.Paused)
            {
                Badge(_pauseBadge, _pauseText, "❚❚ máquina pediu pausa (XOFF)", Warn);
                SetText(_sendStatus, "continua sozinho quando ela liberar", null);
            }
            else if (pr.State == DncSendState.LongPause)
            {
                Badge(_pauseBadge, _pauseText, "❚❚ máquina parada há muito tempo", Warn);
                SetText(_sendStatus, "confira o comando; Parar cancela", Warn);
            }
            else
            {
                SetText(_sendStatus, $"Enviando… {100 * Progress.Value:0}%", null);
            }

            // linha em transmissão (a próxima depois das já entregues) marcada no editor
            int line = Math.Min(pr.LinesSent + 1, pr.LineCount);
            if (line != shown)
            {
                shown = line;
                LineSent?.Invoke(line);
            }
        });
        DncResult result = await SerialDncPort.SendAsync(port, p, prepared, progress, _cancel.Token);
        // o último relatório de andamento pode chegar depois do fim: deixa ele passar
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
        SetBusy(false);
        _pauseBadge.IsVisible = false;
        if (result.Ok)
        {
            Progress.Value = 1;
            _progressText.Text = $"{total} / {total}";
            SetText(_sendStatus, $"Enviado: {total} linhas. Confira o programa no comando.", Ok);
            AddLog("enviado", name, string.Format(Br, "{0:N0} linhas", total));
        }
        else if (result.Stopped)
        {
            SetText(_sendStatus, "Parado no meio. O comando recebeu só uma parte: apague-o lá ou envie de novo.", Warn);
            AddLog("parado", name, $"linha {Math.Max(0, shown - 1)} de {total}");
        }
        else
        {
            SetText(_sendStatus, "Não enviou: " + result.Error, Bad);
        }
    }

    // ───────────── Recepção ─────────────

    private async Task ReceiveAsync()
    {
        if (Current is not { } p || p.MissingForReceive().Count > 0 || PortName is not { } port) return;
        _cancel = new CancellationTokenSource();
        _receiving = true;
        SetBusy(true);
        SetText(_receiveStatus, "Esperando a máquina… mande o programa do comando agora.", null);
        _receiveStatus.BringIntoView();
        var progress = new Progress<int>(n => _receiveStatus.Text = string.Format(Br, "Recebendo… {0:N0} bytes", n));
        DncResult result = await SerialDncPort.ReceiveAsync(port, p, progress, _cancel.Token);
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
        _receiving = false;
        SetBusy(false);
        if (!result.Ok && !result.Stopped && result.Received.Length == 0)
        {
            SetText(_receiveStatus, "Não recebeu: " + result.Error, Bad);
            return;
        }

        string text = DncText.Extract(result.Received, p);
        if (text.Length == 0)
        {
            SetText(_receiveStatus, result.Stopped ? "Parado: nada chegou da máquina." : "Nada chegou da máquina.", Warn);
            return;
        }

        string name = "recebido_" + DateTime.Now.ToString("HHmm", CultureInfo.InvariantCulture) + ".nc";
        int lines = text.Count(c => c == '\n');
        Received?.Invoke(name, text);
        SetText(_receiveStatus, (result.Ok ? "Recebido: " : "Parado no meio, recebido até ali: ")
            + $"{lines} linhas, aberto numa aba nova como {name}. Salve se quiser guardar.", result.Ok ? Ok : Warn);
        AddLog("recebido", name, string.Format(Br, "{0:N0} linhas", lines));
    }

    private async Task LoopbackAsync()
    {
        if (Current is not { } p || p.BaudRate is null || p.DataBits is null || p.Parity is null || p.StopBits is null || p.Flow is null)
        {
            SetText(_portStatus, "Para testar o cabo, preencha velocidade, bits, paridade, stop e fluxo do perfil.", Warn, "teste");
            _portStatus.IsVisible = true;
            return;
        }

        if (PortName is not { } port) return;
        SetBusy(true);
        SetText(_portStatus, "Testando (jumper entre os pinos 2 e 3)…", null, "teste");
        _portStatus.IsVisible = true;
        string result = await SerialDncPort.LoopbackAsync(port, p);
        SetBusy(false);
        SetText(_portStatus, result == "ok"
            ? "Cabo OK: o texto voltou igual pelo jumper 2–3. Tire o jumper e ligue na máquina."
            : "Teste do cabo: " + result + (result == "nada voltou" ? " (confira o jumper entre os pinos 2 e 3, ou o adaptador)" : ""),
            result == "ok" ? Ok : Bad, "teste");
        _portStatus.IsVisible = true;
    }

    // ───────────── Últimas transmissões ─────────────

    private void AddLog(string kind, string name, string detail)
    {
        var list = _settings.DncLog ?? [];
        list.Insert(0, new DncLogEntry { When = DateTime.Now, Kind = kind, Name = name, Detail = detail });
        if (list.Count > 8) list.RemoveRange(8, list.Count - 8);
        _settings.DncLog = list;
        _settings.Save();
        FillLog();
    }

    private void FillLog()
    {
        _log.Children.Clear();
        _log.RowDefinitions.Clear();
        var list = _settings.DncLog ?? [];
        if (list.Count == 0)
        {
            _log.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var none = new TextBlock { Text = "Nenhuma transmissão ainda.", FontSize = 13, Foreground = Res("TextMuted", "#8B98A5") };
            Grid.SetColumnSpan(none, 4);
            _log.Children.Add(none);
            return;
        }

        for (int i = 0; i < list.Count && i < 5; i++)
        {
            DncLogEntry e = list[i];
            _log.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            IBrush kind = e.Kind switch { "enviado" => Ok, "parado" => Warn, _ => Res("TextPrimary", "#E6EDF3") };
            Cell(i, 0, When(e.When), Res("TextSecondary", "#C9D1D9"));
            Cell(i, 1, e.Kind, kind);
            Cell(i, 2, e.Name, Res("TextPrimary", "#E6EDF3"));
            Cell(i, 3, e.Detail, Res("TextSecondary", "#C9D1D9"));
        }
    }

    private void Cell(int row, int column, string text, IBrush brush)
    {
        var t = new TextBlock { Text = text, FontSize = 13.5, Foreground = brush, Margin = new Thickness(0, 4, 12, 4), TextTrimming = TextTrimming.CharacterEllipsis };
        Grid.SetRow(t, row);
        Grid.SetColumn(t, column);
        _log.Children.Add(t);
    }

    private static string When(DateTime when)
    {
        string hour = when.ToString("HH:mm", CultureInfo.InvariantCulture);
        return when.Date == DateTime.Today ? "hoje " + hour
            : when.Date == DateTime.Today.AddDays(-1) ? "ontem " + hour
            : when.ToString("dd/MM HH:mm", CultureInfo.InvariantCulture);
    }

    // ───────────── Cores ─────────────

    private IBrush Ok => Res("ReadyBrush", "#3DBE6A");
    private IBrush Warn => Res("PendingBrush", "#E3B341");
    private IBrush Bad => Res("ErrorBrush", "#FF7B72");

    private static void SetText(TextBlock block, string text, IBrush? brush, string? tag = null)
    {
        block.Text = text;
        block.Tag = tag;
        if (brush is not null) block.Foreground = brush;
        else block.ClearValue(TextBlock.ForegroundProperty);
    }

    private static void Badge(Border border, TextBlock text, string value, IBrush brush)
    {
        text.Text = value;
        text.Foreground = brush;
        border.BorderBrush = brush;
        border.Background = brush is ISolidColorBrush solid
            ? new SolidColorBrush(Color.FromArgb(0x22, solid.Color.R, solid.Color.G, solid.Color.B))
            : Brushes.Transparent;
    }

    private static IBrush Res(string key, string fallback) =>
        Application.Current?.TryFindResource(key, Application.Current.ActualThemeVariant, out object? value) == true && value is IBrush brush
            ? brush
            : Brush.Parse(fallback);
}
