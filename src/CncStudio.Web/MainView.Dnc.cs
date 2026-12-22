using System.Runtime.InteropServices.JavaScript;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using CncStudio.Core.Dnc;

namespace CncStudio.Web;

/// <summary>DNC-01: funções da porta serial em wwwroot/dnc.js (Web Serial).</summary>
internal static partial class DncPort
{
    public const string Module = "dnc";
    private static Task? _loading;

    public static Task LoadAsync() => _loading ??= JSHost.ImportAsync(Module, "../dnc.js");

    [JSImport("supported", Module)]
    [return: JSMarshalAs<JSType.Boolean>]
    public static partial bool Supported();

    [JSImport("knownPort", Module)]
    [return: JSMarshalAs<JSType.Promise<JSType.String>>]
    public static partial Task<string?> KnownPortAsync();

    [JSImport("choosePort", Module)]
    [return: JSMarshalAs<JSType.Promise<JSType.String>>]
    public static partial Task<string?> ChoosePortAsync();

    [JSImport("stop", Module)]
    public static partial void Stop();

    [JSImport("send", Module)]
    [return: JSMarshalAs<JSType.Promise<JSType.String>>]
    public static partial Task<string?> SendAsync(
        [JSMarshalAs<JSType.String>] string base64,
        [JSMarshalAs<JSType.String>] string optionsJson,
        [JSMarshalAs<JSType.Function<JSType.Number, JSType.Number>>] Action<double, double> onProgress);

    [JSImport("receive", Module)]
    [return: JSMarshalAs<JSType.Promise<JSType.String>>]
    public static partial Task<string?> ReceiveAsync(
        [JSMarshalAs<JSType.String>] string optionsJson,
        [JSMarshalAs<JSType.Function<JSType.Number>>] Action<double> onProgress);

    [JSImport("loopback", Module)]
    [return: JSMarshalAs<JSType.Promise<JSType.String>>]
    public static partial Task<string?> LoopbackAsync([JSMarshalAs<JSType.String>] string optionsJson);
}

/// <summary>
/// DNC-01: aba "Máquina". Escolher a porta, perfil da máquina (campos vazios até o Igor preencher pelo manual),
/// enviar o programa aberto com progresso e Parar, receber da máquina e Testar cabo (jumper 2–3).
/// </summary>
public partial class MainView
{
    private const string DncProfilesKey = "cc.dnc.perfis";
    private const string DncSelectedKey = "cc.dnc.perfil";
    private const string DncLogKey = "cc.dnc.registro";

    private DncProfileList _dncProfiles = new();
    private int _dncIndex = -1;
    private bool _dncBusy;
    private bool _dncBuilt;
    private bool _dncEditing;
    private readonly TextBlock _dncSummary = new() { FontSize = 12.5, TextWrapping = TextWrapping.Wrap, LineHeight = 19 };
    private readonly Button _dncEditButton = new() { Content = "Editar perfil", Classes = { "bar" } };
    private string _dncPortName = "";
    private readonly StackPanel _dncProfileRows = new() { Spacing = 0 };
    private readonly TextBlock _dncPortText = new() { FontSize = 12.5, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _dncPortStatus = new() { FontSize = 12, TextWrapping = TextWrapping.Wrap, Opacity = 0.9 };
    private MenuFlyout? _dncProfileMenu;
    private readonly Button _dncProfileButton = new() { Classes = { "bar" }, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left };
    private readonly TextBlock _dncFileText = new() { FontSize = 12.5, TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _dncPreview = new() { FontSize = 12, TextWrapping = TextWrapping.NoWrap };
    private readonly TextBlock _dncProblems = new() { FontSize = 12, TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(Color.Parse("#E3B341")) };
    private readonly ProgressBar _dncProgress = new() { Minimum = 0, Maximum = 1, Height = 10, MinHeight = 10 };
    private readonly TextBlock _dncSendStatus = new() { FontSize = 12, TextWrapping = TextWrapping.Wrap };
    private readonly Button _dncSendButton = new() { Content = "▶  Enviar", Classes = { "bar", "primary" }, MinWidth = 120 };
    private readonly Button _dncStopButton = new() { Content = "■  Parar", Classes = { "bar" }, MinWidth = 110, IsEnabled = false };
    private readonly Button _dncReceiveButton = new() { Content = "Receber programa", Classes = { "bar" }, MinWidth = 180 };
    private readonly TextBlock _dncReceiveStatus = new() { FontSize = 12, TextWrapping = TextWrapping.Wrap, Opacity = 0.9 };
    private readonly TextBlock _dncLogText = new() { FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Opacity = 0.75 };

    private static readonly IBrush DncWarn = new SolidColorBrush(Color.Parse("#E3B341"));
    private static readonly IBrush DncOk = new SolidColorBrush(Color.Parse("#3FB950"));
    private static readonly IBrush DncRed = new SolidColorBrush(Color.Parse("#F85149"));

    private DncProfile? DncCurrent => _dncIndex >= 0 && _dncIndex < _dncProfiles.Profiles.Count ? _dncProfiles.Profiles[_dncIndex] : null;

    /// <summary>Monta a aba na primeira vez que ela abre (carrega o dnc.js só então).</summary>
    private async void EnsureMachinePage()
    {
        if (_dncBuilt)
        {
            RefreshDncSend();
            return;
        }

        _dncBuilt = true;
        bool supported = false;
        try
        {
            await DncPort.LoadAsync();
            supported = DncPort.Supported();
        }
        catch
        {
            // sem o módulo: trata como navegador sem porta
        }

        BuildMachinePanel(supported);
        if (supported)
        {
            try
            {
                _dncPortName = await DncPort.KnownPortAsync() ?? "";
            }
            catch
            {
                _dncPortName = "";
            }

            RefreshDncSend();
        }
    }

    private void BuildMachinePanel(bool supported)
    {
        MachinePanel.Children.Clear();
        if (!supported)
        {
            MachinePanel.Children.Add(DncBox("Máquina (DNC)", new TextBlock
            {
                Text = "Este navegador não tem porta serial. Use o Chrome ou o Edge no PC, ou o Chrome do Android (cabo OTG + adaptador USB-RS232). iPhone, iPad e Firefox não têm.",
                TextWrapping = TextWrapping.Wrap, FontSize = 13,
            }, DncWarn));
            return;
        }

        (DncProfileList list, string? warning) = DncProfileJson.Parse(Stored(DncProfilesKey));
        _dncProfiles = list;
        _dncIndex = Math.Clamp(int.TryParse(Stored(DncSelectedKey), out int i) ? i : 0, -1, _dncProfiles.Profiles.Count - 1);

        // ① Porta
        var choose = new Button { Content = "Escolher porta", Classes = { "bar" } };
        choose.Click += async (_, _) =>
        {
            string? name = await DncPort.ChoosePortAsync();
            if (!string.IsNullOrEmpty(name))
            {
                _dncPortName = name;
            }

            RefreshDncSend();
        };
        var cable = new Button { Content = "Testar cabo", Classes = { "bar" } };
        ToolTip.SetTip(cable, "Ligue um fio entre os pinos 2 e 3 do adaptador: o que sai tem de voltar igual.");
        cable.Click += async (_, _) => await DncLoopbackAsync();
        var portRow = new WrapPanel { Orientation = Orientation.Horizontal };
        portRow.Children.Add(new Border { Child = _dncPortText, Margin = new Thickness(0, 0, 10, 6), VerticalAlignment = VerticalAlignment.Center });
        portRow.Children.Add(new Border { Child = choose, Margin = new Thickness(0, 0, 6, 6) });
        portRow.Children.Add(new Border { Child = cable, Margin = new Thickness(0, 0, 6, 6) });

        var profileMenu = new MenuFlyout();
        Hide3DWhileOpen(profileMenu);
        _dncProfileButton.Flyout = profileMenu;
        _dncProfileMenu = profileMenu;
        var port = new StackPanel { Spacing = 6 };
        port.Children.Add(portRow);
        _dncEditButton.Click += (_, _) => { _dncEditing = !_dncEditing; RefreshDncProfile(); };
        var profileRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        profileRow.Children.Add(_dncProfileButton);
        Grid.SetColumn(_dncEditButton, 1);
        _dncEditButton.Margin = new Thickness(6, 0, 0, 0);
        profileRow.Children.Add(_dncEditButton);
        port.Children.Add(profileRow);
        port.Children.Add(_dncSummary);
        port.Children.Add(_dncProfileRows);
        port.Children.Add(_dncPortStatus);
        if (warning is not null)
        {
            port.Children.Add(new TextBlock { Text = warning, Foreground = DncWarn, FontSize = 12, TextWrapping = TextWrapping.Wrap });
        }

        MachinePanel.Children.Add(DncBox("① Porta e perfil da máquina", port));

        // ② Enviar
        _dncPreview.FontFamily = new FontFamily("avares://CncStudio.Web/Assets/Fonts#DejaVu Sans Mono");
        _dncSendButton.Click += async (_, _) => await DncSendAsync();
        _dncStopButton.Click += (_, _) => DncPort.Stop();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        buttons.Children.Add(_dncSendButton);
        buttons.Children.Add(_dncStopButton);
        var send = new StackPanel { Spacing = 6 };
        send.Children.Add(_dncFileText);
        send.Children.Add(new TextBlock { Text = "Como vai sair (primeiras linhas, com o perfil):", FontSize = 11.5, Opacity = 0.75 });
        send.Children.Add(new Border
        {
            Child = new ScrollViewer { Content = _dncPreview, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled },
            Padding = new Thickness(8, 6), CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Color.Parse("#30363D")), Background = new SolidColorBrush(Color.Parse("#0D1117")),
        });
        send.Children.Add(_dncProblems);
        send.Children.Add(_dncProgress);
        send.Children.Add(_dncSendStatus);
        send.Children.Add(buttons);
        MachinePanel.Children.Add(DncBox("② Enviar para a máquina", send));

        // ③ Receber
        _dncReceiveButton.Click += async (_, _) => await DncReceiveAsync();
        var receive = new StackPanel { Spacing = 6 };
        receive.Children.Add(_dncReceiveButton);
        receive.Children.Add(_dncReceiveStatus);
        _dncReceiveStatus.Text = "Aperte Receber e depois mande da máquina (no Fanuc: EDIT › PUNCH). O recebido abre no editor; nada é gravado na biblioteca sozinho.";
        MachinePanel.Children.Add(DncBox("③ Receber da máquina", receive));

        MachinePanel.Children.Add(new TextBlock
        {
            Text = "⚠ Confira o programa no comando antes de rodar. Simulação é verificação, nunca garantia.",
            FontSize = 11.5, Opacity = 0.75, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 2, 2, 0),
        });
        MachinePanel.Children.Add(_dncLogText);
        _dncLogText.Text = Stored(DncLogKey) ?? "";
        RefreshDncProfile();
    }

    /// <summary>Cor de destaque; null volta à cor do tema (Foreground = null deixaria o texto invisível).</summary>
    private static void DncColor(TextBlock text, IBrush? brush)
    {
        if (brush is null)
        {
            text.ClearValue(TextBlock.ForegroundProperty);
        }
        else
        {
            text.Foreground = brush;
        }
    }

    private static Border DncBox(string title, Control content, IBrush? border = null)
    {
        var head = new TextBlock { Text = title, FontSize = 13, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 0, 0, 8) };
        head.Bind(TextBlock.ForegroundProperty, head.GetResourceObservable("BrandOrange"));
        var stack = new StackPanel();
        stack.Children.Add(head);
        stack.Children.Add(content);
        var box = new Border { Child = stack, Padding = new Thickness(12, 10), CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 0, 10) };
        if (border is not null)
        {
            box.BorderBrush = border;
        }
        else
        {
            box.Bind(Border.BorderBrushProperty, box.GetResourceObservable("SubtleBorder"));
        }

        return box;
    }

    // ───────────── Perfis ─────────────

    private void FillDncProfileMenu(MenuFlyout menu)
    {
        menu.Items.Clear();
        for (int i = 0; i < _dncProfiles.Profiles.Count; i++)
        {
            int index = i;
            var item = new MenuItem { Header = (i == _dncIndex ? "● " : "   ") + _dncProfiles.Profiles[i].Name };
            item.Click += (_, _) => { _dncIndex = index; SaveDncProfiles(); RefreshDncProfile(); };
            menu.Items.Add(item);
        }

        if (menu.Items.Count > 0)
        {
            menu.Items.Add(new Separator());
        }

        var add = new MenuItem { Header = "+ Novo perfil…" };
        add.Click += async (_, _) =>
        {
            string? name = (await WebInterop.PromptTextAsync("Nome do perfil (ex.: Torno MCS)", "", "Criar"))?.Trim();
            if (string.IsNullOrEmpty(name))
            {
                return;
            }

            _dncProfiles.Profiles.Add(new DncProfile { Name = name });
            _dncIndex = _dncProfiles.Profiles.Count - 1;
            SaveDncProfiles();
            RefreshDncProfile();
        };
        menu.Items.Add(add);
        if (_dncProfiles.Profiles.Count > 0)
        {
            var export = new MenuItem { Header = "Exportar para a caixa DNC (casillas-dnc.json)…" };
            export.Click += async (_, _) => await ExportDncProfilesAsync();
            menu.Items.Add(export);
        }

        if (DncCurrent is { } current)
        {
            var rename = new MenuItem { Header = "Renomear este perfil…" };
            rename.Click += async (_, _) =>
            {
                string? name = (await WebInterop.PromptTextAsync("Novo nome do perfil", current.Name, "Renomear"))?.Trim();
                if (!string.IsNullOrEmpty(name))
                {
                    current.Name = name;
                    SaveDncProfiles();
                    RefreshDncProfile();
                }
            };
            var delete = new MenuItem { Header = "Apagar este perfil…" };
            delete.Click += async (_, _) =>
            {
                if (await WebInterop.ConfirmAsync($"Apagar o perfil \"{current.Name}\"?", "Apagar", true))
                {
                    _dncProfiles.Profiles.Remove(current);
                    _dncIndex = _dncProfiles.Profiles.Count - 1;
                    SaveDncProfiles();
                    RefreshDncProfile();
                }
            };
            menu.Items.Add(rename);
            menu.Items.Add(delete);
        }
    }

    private void SaveDncProfiles()
    {
        Store(DncProfilesKey, DncProfileJson.Serialize(_dncProfiles));
        Store(DncSelectedKey, _dncIndex.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    private void RefreshDncProfile()
    {
        // O menu é montado antes de abrir: montado só no Opening, ele abria vazio e não aparecia no navegador.
        if (_dncProfileMenu is { } profileMenu)
        {
            FillDncProfileMenu(profileMenu);
        }

        DncProfile? p = DncCurrent;
        _dncProfileButton.Content = p is null ? "Perfil: nenhum  ›  (crie um para a máquina)" : $"Perfil: {p.Name}  ›";
        _dncProfileRows.Children.Clear();
        bool editing = p is not null && (_dncEditing || p.MissingForSend().Count > 0 || p.MissingForReceive().Count > 0);
        _dncEditButton.IsVisible = p is not null && p.MissingForSend().Count == 0 && p.MissingForReceive().Count == 0;
        _dncEditButton.Content = editing ? "Pronto" : "Editar perfil";
        _dncSummary.IsVisible = p is not null && !editing;
        if (p is not null)
        {
            string parity = p.Parity switch { DncParity.Even => "E", DncParity.Odd => "O", _ => "N" };
            _dncSummary.Text = $"Velocidade  {p.BaudRate} baud · {p.DataBits}{parity}{p.StopBits}\n"
                + $"Fluxo  {DncFlowText(p.Flow)} · fim de linha {p.LineEnd switch { DncLineEnd.CrLf => "CR LF", DncLineEnd.Cr => "CR", _ => "LF" }}\n"
                + $"Início e fim  {(p.Marker == DncMarker.Percent ? "% … %" : "nada")}{(p.SiemensHeader == true ? " · cabeçalho Siemens" : "")} · {p.LeaderNulls} nulos antes\n"
                + $"Recepção  {(p.ReceiveEnd == DncReceiveEnd.Marker ? "termina no 2º %" : $"termina com {p.SilenceSeconds} s de silêncio")}\n"
                + $"Gotejamento  {DncDripText(p.DripFeed) ?? "a definir"}";
        }

        if (p is not null && editing)
        {
            const string manual = "conferir no manual ou no parâmetro da máquina";
            DncChoice(p, "Velocidade (baud)", p.BaudRate?.ToString(System.Globalization.CultureInfo.InvariantCulture),
                DncProfile.BaudRates.Select(b => (b.ToString(System.Globalization.CultureInfo.InvariantCulture), (Action)(() => p.BaudRate = b))), "Fanuc e MCS costumam 4800 ou 9600; " + manual);
            DncChoice(p, "Bits de dados", p.DataBits?.ToString(System.Globalization.CultureInfo.InvariantCulture),
                [("7", () => p.DataBits = 7), ("8", () => p.DataBits = 8)], "8 sem paridade 1 stop (8N1) ou 7 par 2 stop (7E2); " + manual);
            DncChoice(p, "Paridade", p.Parity switch { DncParity.None => "nenhuma", DncParity.Even => "par (E)", DncParity.Odd => "ímpar (O)", _ => null },
                [("nenhuma", () => p.Parity = DncParity.None), ("par (E)", () => p.Parity = DncParity.Even), ("ímpar (O)", () => p.Parity = DncParity.Odd)], manual);
            DncChoice(p, "Stop bits", p.StopBits?.ToString(System.Globalization.CultureInfo.InvariantCulture),
                [("1", () => p.StopBits = 1), ("2", () => p.StopBits = 2)], manual);
            DncChoice(p, "Controle de fluxo", p.Flow switch { DncFlow.None => "nenhum", DncFlow.XonXoff => "XON/XOFF (DC1/DC3)", DncFlow.RtsCts => "RTS/CTS (fios)", _ => null },
                [("nenhum", () => p.Flow = DncFlow.None), ("XON/XOFF (DC1/DC3)", () => p.Flow = DncFlow.XonXoff), ("RTS/CTS (fios)", () => p.Flow = DncFlow.RtsCts)], "MCS e Fanuc costumam XON/XOFF; " + manual);
            DncChoice(p, "Fim de linha", p.LineEnd switch { DncLineEnd.Lf => "LF", DncLineEnd.CrLf => "CR LF", DncLineEnd.Cr => "CR", _ => null },
                [("LF", () => p.LineEnd = DncLineEnd.Lf), ("CR LF", () => p.LineEnd = DncLineEnd.CrLf), ("CR", () => p.LineEnd = DncLineEnd.Cr)], manual);
            DncChoice(p, "Início e fim", p.Marker switch { DncMarker.None => "nada", DncMarker.Percent => "% … %", _ => null },
                [("% … %", () => p.Marker = DncMarker.Percent), ("nada", () => p.Marker = DncMarker.None)], "Fanuc usa %; " + manual);
            DncChoice(p, "Cabeçalho Siemens", p.SiemensHeader switch { true => "sim (%_N_NOME_MPF)", false => "não", _ => null },
                [("não", () => p.SiemensHeader = false), ("sim (%_N_NOME_MPF)", () => p.SiemensHeader = true)], "só no Siemens; o nome vem do arquivo");
            DncNumber(p, "Nulos antes", p.LeaderNulls, v => p.LeaderNulls = v, "0 a 1000; leitores antigos pedem alguns");
            DncNumber(p, "Nulos depois", p.TrailerNulls, v => p.TrailerNulls = v, "0 a 1000");
            DncNumber(p, "Bloco de envio (bytes)", p.BlockSize, v => p.BlockSize = v, "pequeno para parar logo no XOFF; ex.: 32");
            DncNumber(p, "Aviso de pausa (s)", p.PauseWarningSeconds, v => p.PauseWarningSeconds = v, "tempo parado até avisar");
            DncChoice(p, "Fim da recepção", p.ReceiveEnd switch { DncReceiveEnd.Marker => "no 2º %", DncReceiveEnd.Silence => "silêncio", _ => null },
                [("no 2º %", () => p.ReceiveEnd = DncReceiveEnd.Marker), ("silêncio", () => p.ReceiveEnd = DncReceiveEnd.Silence)], "sem % no programa: silêncio");
            if (p.ReceiveEnd == DncReceiveEnd.Silence)
            {
                DncNumber(p, "Silêncio (s)", p.SilenceSeconds, v => p.SilenceSeconds = v, "segundos sem nada que encerram");
            }

            DncChoice(p, "Gotejamento", DncDripText(p.DripFeed),
                [("não (grava na memória)", () => p.DripFeed = false), ("sim (executa enquanto recebe)", () => p.DripFeed = true)], "usado pela caixa DNC; o envio daqui é o mesmo");
        }

        RefreshDncPort();
        RefreshDncSend();
    }

    private static string? DncDripText(bool? drip) => drip switch { true => "sim (executa enquanto recebe)", false => "não (grava na memória)", _ => null };

    /// <summary>Baixa (ou compartilha) casillas-dnc.json com todos os perfis, para a raiz do pendrive da caixa DNC.</summary>
    private async Task ExportDncProfilesAsync()
    {
        string json = System.Text.Json.JsonSerializer.Serialize(
            new List<Dictionary<string, string>> { new() { ["name"] = "casillas-dnc.json", ["text"] = DncProfileJson.Serialize(_dncProfiles) } },
            LibraryJson.Default.ListDictionaryStringString);
        try
        {
            string? result = await WebInterop.ShareFilesAsync(json, "casillas-dnc.json");
            SetStatus(result == "downloaded"
                ? "casillas-dnc.json baixado. Copie na raiz do pendrive da caixa DNC."
                : "casillas-dnc.json pronto. Copie na raiz do pendrive da caixa DNC.");
        }
        catch (Exception ex)
        {
            SetStatus("Não foi possível exportar: " + ex.Message);
        }
    }

    private static string DncFlowText(DncFlow? flow) => flow switch { DncFlow.XonXoff => "XON/XOFF", DncFlow.RtsCts => "RTS/CTS", _ => "nenhum" };

    private void DncChoice(DncProfile p, string label, string? value, IEnumerable<(string Text, Action Set)> options, string hint)
    {
        var menu = new MenuFlyout();
        foreach ((string text, Action set) in options)
        {
            var item = new MenuItem { Header = text };
            item.Click += (_, _) => { set(); SaveDncProfiles(); RefreshDncProfile(); };
            menu.Items.Add(item);
        }

        Hide3DWhileOpen(menu);
        _dncProfileRows.Children.Add(DncRow(label, value, hint, b => b.Flyout = menu));
    }

    private void DncNumber(DncProfile p, string label, int? value, Action<int?> set, string hint)
    {
        _dncProfileRows.Children.Add(DncRow(label, value?.ToString(System.Globalization.CultureInfo.InvariantCulture), hint, b => b.Click += async (_, _) =>
        {
            string? text = await WebInterop.PromptTextAsync(label, value?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "", "OK");
            if (text is null)
            {
                return;
            }

            set(int.TryParse(text.Trim(), out int n) ? n : null);
            SaveDncProfiles();
            RefreshDncProfile();
        }));
    }

    private Control DncRow(string label, string? value, string hint, Action<Button> wire)
    {
        var button = new Button
        {
            Content = value ?? "— preencher",
            Classes = { "bar" }, MinHeight = 30, Padding = new Thickness(10, 3), MinWidth = 130,
            HorizontalContentAlignment = HorizontalAlignment.Left,
        };
        if (value is null)
        {
            button.Foreground = DncWarn;
        }

        wire(button);
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("150,Auto,*"), Margin = new Thickness(0, 2) };
        grid.Children.Add(new TextBlock { Text = label, FontSize = 12.5, Opacity = 0.8, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
        Grid.SetColumn(button, 1);
        grid.Children.Add(button);
        var tip = new TextBlock { Text = hint, FontSize = 11, Opacity = 0.55, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(8, 0, 0, 0) };
        Grid.SetColumn(tip, 2);
        grid.Children.Add(tip);
        if (_narrow == true)
        {
            // Celular em pé: a dica vai para baixo (não cabe ao lado)
            grid.ColumnDefinitions = new ColumnDefinitions("120,*");
            grid.RowDefinitions = new RowDefinitions("Auto,Auto");
            Grid.SetColumn(tip, 1);
            Grid.SetRow(tip, 1);
            tip.Margin = new Thickness(0, 1, 0, 3);
        }

        return grid;
    }

    // ───────────── Estado ─────────────

    private void RefreshDncPort()
    {
        _dncPortText.Text = string.IsNullOrEmpty(_dncPortName) ? "Nenhuma porta escolhida" : "● " + _dncPortName;
        DncColor(_dncPortText, string.IsNullOrEmpty(_dncPortName) ? DncWarn : DncOk);
        DncProfile? p = DncCurrent;
        IReadOnlyList<string> missing = p?.MissingForSend() ?? [];
        _dncPortStatus.Text = p is null ? "" : missing.Count == 0 ? "Perfil completo." : "Falta preencher: " + string.Join(", ", missing) + ".";
        DncColor(_dncPortStatus, missing.Count == 0 ? null : DncWarn);
        _dncReceiveButton.IsEnabled = !_dncBusy && p is not null && p.MissingForReceive().Count == 0 && !string.IsNullOrEmpty(_dncPortName);
    }

    private DncPrepared? _dncPrepared;

    /// <summary>Prepara de novo o programa aberto (arquivo, prévia, problemas) quando a aba abre ou o perfil muda.</summary>
    private void RefreshDncSend()
    {
        if (!_dncBuilt || _dncBusy)
        {
            return;
        }

        string text = Editor.Text;
        int lines = Editor.Document.LineCount;
        _dncFileText.Text = $"{_fileName} · {lines} linhas · {System.Text.Encoding.UTF8.GetByteCount(text) / 1024.0:0.0} KB";
        DncProfile? p = DncCurrent;
        if (p is null)
        {
            _dncPrepared = null;
            _dncPreview.Text = "";
            _dncProblems.Text = "Crie um perfil para a máquina em ①.";
        }
        else
        {
            _dncPrepared = DncText.Prepare(text, _fileName, p);
            _dncPreview.Text = _dncPrepared.Preview;
            if (_dncPrepared.LineEnds.Length > 0)
            {
                _dncFileText.Text = $"{_fileName} · {_dncPrepared.LineEnds.Length} linhas · {_dncPrepared.Bytes.Length / 1024.0:0.0} KB na porta";
            }
            _dncProblems.Text = string.Join("\n", _dncPrepared.Problems.Take(6).Select(x => (x.Line > 0 ? $"Linha {x.Line}: " : "") + x.Message))
                + (_dncPrepared.Problems.Count > 6 ? $"\n… e mais {_dncPrepared.Problems.Count - 6}" : "");
        }

        _dncProblems.IsVisible = _dncProblems.Text.Length > 0;
        _dncSendButton.IsEnabled = _dncPrepared is { CanSend: true } && !string.IsNullOrEmpty(_dncPortName);
        _dncSendStatus.Text = _dncPrepared is { CanSend: true } && string.IsNullOrEmpty(_dncPortName) ? "Escolha a porta em ①." : "";
        DncColor(_dncSendStatus, null);
        if (_dncPrepared is { CanSend: true })
        {
            _dncProgress.Value = 0;
        }

        RefreshDncPort();
    }

    private string DncOptions(DncProfile p) => JsonSerializer.Serialize(new Dictionary<string, object?>
    {
        ["baudRate"] = p.BaudRate,
        ["dataBits"] = p.DataBits,
        ["parity"] = p.Parity switch { DncParity.Even => "even", DncParity.Odd => "odd", _ => "none" },
        ["stopBits"] = p.StopBits,
        ["flow"] = p.Flow switch { DncFlow.XonXoff => "xonxoff", DncFlow.RtsCts => "rtscts", _ => "none" },
        ["blockSize"] = p.BlockSize ?? 32,
        ["pauseWarningSeconds"] = p.PauseWarningSeconds ?? 30,
        ["receiveEnd"] = p.ReceiveEnd == DncReceiveEnd.Marker ? "marker" : "silence",
        ["silenceSeconds"] = p.SilenceSeconds ?? 0,
    }, DncWebJson.Default.DictionaryStringObject);

    private void SetDncBusy(bool busy)
    {
        _dncBusy = busy;
        _dncStopButton.IsEnabled = busy;
        _dncSendButton.IsEnabled = !busy && _dncPrepared is { CanSend: true } && !string.IsNullOrEmpty(_dncPortName);
        _dncProfileButton.IsEnabled = !busy;
        _dncProfileRows.IsEnabled = !busy;
        Editor.IsReadOnly = busy; // o que sai é o texto do momento do Enviar
        RefreshDncPort();
    }

    private void DncLog(string line)
    {
        string stamp = DateTime.Now.ToString("dd/MM HH:mm", System.Globalization.CultureInfo.InvariantCulture);
        var lines = (Stored(DncLogKey) ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries).ToList();
        lines.Insert(0, $"{stamp} {line}");
        string text = string.Join("\n", lines.Take(5));
        Store(DncLogKey, text);
        _dncLogText.Text = text;
    }

    // ───────────── Ações ─────────────

    private async Task DncSendAsync()
    {
        RefreshDncSend();
        if (_dncPrepared is not { CanSend: true } prepared || DncCurrent is not { } p)
        {
            return;
        }

        string name = _fileName;
        int total = prepared.LineEnds.Length;
        int shownLine = 0;
        SetDncBusy(true);
        _dncProgress.Value = 0;
        DncColor(_dncSendStatus, null);
        _dncSendStatus.Text = "Abrindo a porta…";
        void Progress(double sent, double state)
        {
            int line = Array.FindIndex(prepared.LineEnds, end => end > sent);
            line = line < 0 ? total : line + 1;
            _dncProgress.Value = prepared.Bytes.Length == 0 ? 1 : sent / prepared.Bytes.Length;
            string where = $"Linha {Math.Min(line, total)} de {total} · {100 * _dncProgress.Value:0}%";
            _dncSendStatus.Text = state switch
            {
                1 => where + " · máquina pediu pausa (XOFF), esperando…",
                2 => where + " · máquina parada há muito tempo: confira o comando (Parar cancela)",
                _ => where,
            };
            DncColor(_dncSendStatus, state == 0 ? null : DncWarn);
            if (line != shownLine && _narrow != true)
            {
                shownLine = line;
                GoToLine(Math.Min(line, Editor.Document.LineCount));
            }
        }

        string result;
        try
        {
            result = await DncPort.SendAsync(Convert.ToBase64String(prepared.Bytes), DncOptions(p),
                (s, st) => Dispatcher.UIThread.Post(() => Progress(s, st))) ?? "erro: sem resposta";
        }
        catch (Exception e)
        {
            result = "erro: " + e.Message;
        }

        SetDncBusy(false);
        if (result == "ok")
        {
            _dncProgress.Value = 1;
            _dncSendStatus.Text = $"Enviado: {total} linhas. Confira o programa no comando.";
            DncColor(_dncSendStatus, DncOk);
            DncLog($"enviado {name} ({total} linhas) · {p.Name} · ok");
        }
        else if (result == "parado")
        {
            _dncSendStatus.Text = "Parado no meio. O comando recebeu só uma parte: apague-o lá ou envie de novo.";
            DncColor(_dncSendStatus, DncWarn);
            DncLog($"parado {name} · {p.Name}");
        }
        else
        {
            _dncSendStatus.Text = "Não enviou: " + result.Replace("erro: ", "", StringComparison.Ordinal);
            DncColor(_dncSendStatus, DncRed);
        }
    }

    private async Task DncReceiveAsync()
    {
        if (DncCurrent is not { } p || p.MissingForReceive().Count > 0)
        {
            return;
        }

        SetDncBusy(true);
        DncColor(_dncReceiveStatus, null);
        _dncReceiveStatus.Text = "Esperando a máquina… mande o programa do comando agora (Parar cancela).";
        string result;
        try
        {
            result = await DncPort.ReceiveAsync(DncOptions(p), n => Dispatcher.UIThread.Post(() =>
                _dncReceiveStatus.Text = $"Recebendo… {n:0} bytes")) ?? "erro: sem resposta";
        }
        catch (Exception e)
        {
            result = "erro: " + e.Message;
        }

        SetDncBusy(false);
        int colon = result.IndexOf(':', StringComparison.Ordinal);
        string kind = colon > 0 ? result[..colon] : result;
        if (kind is not ("ok" or "parado"))
        {
            _dncReceiveStatus.Text = "Não recebeu: " + result.Replace("erro: ", "", StringComparison.Ordinal);
            DncColor(_dncReceiveStatus, DncRed);
            return;
        }

        string text = DncText.Extract(Convert.FromBase64String(result[(colon + 1)..]), p);
        if (text.Length == 0)
        {
            _dncReceiveStatus.Text = "Nada chegou da máquina.";
            DncColor(_dncReceiveStatus, DncWarn);
            return;
        }

        if (_dirty && !await WebInterop.ConfirmAsync("O programa aberto tem mudanças não salvas. Abrir o recebido no lugar dele?", "Abrir o recebido", false))
        {
            _dncReceiveStatus.Text = "Recebido, mas não aberto (o programa atual ficou). Receba de novo quando quiser.";
            return;
        }

        string name = "recebido_" + DateTime.Now.ToString("HHmm", System.Globalization.CultureInfo.InvariantCulture) + ".nc";
        int lines = text.Count(c => c == '\n');
        LoadProgram(name, text);
        _dncReceiveStatus.Text = (kind == "ok" ? "Recebido: " : "Parado no meio, recebido até ali: ") + $"{lines} linhas, aberto no editor como {name}. Salve se quiser guardar.";
        DncColor(_dncReceiveStatus, kind == "ok" ? DncOk : DncWarn);
        DncLog($"recebido {lines} linhas · {p.Name}");
        RefreshDncSend();
    }

    private async Task DncLoopbackAsync()
    {
        if (DncCurrent is not { } p || p.BaudRate is null || p.DataBits is null || p.Parity is null || p.StopBits is null || p.Flow is null)
        {
            _dncPortStatus.Text = "Para testar o cabo, preencha velocidade, bits, paridade, stop e fluxo do perfil.";
            DncColor(_dncPortStatus, DncWarn);
            return;
        }

        if (string.IsNullOrEmpty(_dncPortName))
        {
            _dncPortName = await DncPort.ChoosePortAsync() ?? "";
            RefreshDncPort();
            if (string.IsNullOrEmpty(_dncPortName))
            {
                return;
            }
        }

        SetDncBusy(true);
        _dncPortStatus.Text = "Testando (jumper entre os pinos 2 e 3)…";
        string result = await DncPort.LoopbackAsync(DncOptions(p)) ?? "erro";
        SetDncBusy(false);
        _dncPortStatus.Text = result == "ok"
            ? "Cabo OK: o texto voltou igual pelo jumper 2–3. Tire o jumper e ligue na máquina."
            : "Teste do cabo: " + result + (result == "nada voltou" ? " (confira o jumper entre os pinos 2 e 3, ou o adaptador)" : "");
        DncColor(_dncPortStatus, result == "ok" ? DncOk : DncRed);
    }
}

[System.Text.Json.Serialization.JsonSerializable(typeof(Dictionary<string, object?>))]
[System.Text.Json.Serialization.JsonSerializable(typeof(int))]
[System.Text.Json.Serialization.JsonSerializable(typeof(string))]
internal partial class DncWebJson : System.Text.Json.Serialization.JsonSerializerContext;
