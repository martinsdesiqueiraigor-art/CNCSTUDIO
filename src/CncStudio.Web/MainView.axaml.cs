using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;
using CncStudio.App.Highlighting;
using CncStudio.Core;
using CncStudio.Core.Dialects;
using CncStudio.Core.Editing;
using CncStudio.Core.Execution;
using CncStudio.Core.Parsing;
using CncStudio.Core.Statistics;
using CncStudio.Core.Trajectory;
using CncStudio.Core.Reports;
using CncStudio.Core.Setup;
using CncStudio.Core.Scene;

namespace CncStudio.Web;

/// <summary>
/// Tela única da versão web: editor básico + backplot 2D.
/// PC (tela larga): editor e gráfico lado a lado. Celular: um de cada vez, com botões para alternar.
/// </summary>
public partial class MainView : UserControl
{
    /// <summary>Abaixo desta largura (px) a tela vira o modo celular.</summary>
    private const double NarrowWidth = 760;

    /// <summary>Abaixo desta altura (celular deitado) tudo fica mais compacto para o gráfico caber.</summary>
    private const double CompactHeight = 520;

    /// <summary>Exemplo aberto na primeira vez.</summary>
    private const string FirstExample = "REBAIXO_CANAL.nc";

    private readonly GCodeColorizer _colorizer = new();
    private readonly LineMotionRenderer _lineMotion = new();
    private readonly DiagnosticRenderer _diagnosticMarks = new();
    private CncStudio.App.Highlighting.ProblemMarks _problemMarks = null!; // WEB-MARCAS-01
    private int _problemIndex = -1;
    private bool? _compact;
    private readonly DispatcherTimer _analysisTimer;

    // Ícones do botão de executar/pausar
    private static readonly Geometry PlayIcon = StreamGeometry.Parse("M0,0 L11,6 L0,12 Z");
    private static readonly Geometry PauseIcon = StreamGeometry.Parse("M0,0 H4 V12 H0 Z M7,0 H11 V12 H7 Z");

    /// <summary>Aparelho de toque: a edição usa o editor nativo do navegador.</summary>
    private readonly bool _touch;

    // Simulação linha a linha: _stepEnds[k] = quantos movimentos existem até o fim do passo k
    private int[] _stepEnds = [];
    private int[] _stepPass = [];      // passe do ciclo neste passo (1, 2, 3…)
    private int[] _stepPassCount = []; // total de passes da linha (1 = linha comum)
    private int[] _stepLines = []; // LINHA-SIM-01: linha do último movimento de cada passo
    private int _step; // passos já executados (== _stepEnds.Length → trajetória completa)

    private string _fileName = "sem título.nc";
    private bool _loading;
    private bool? _narrow;
    private ProgramAnalysis? _analysis;

    public MainView()
    {
        InitializeComponent();

        Editor.TextArea.TextView.LineTransformers.Add(_colorizer);
        Editor.TextArea.TextView.BackgroundRenderers.Add(_lineMotion);
        Editor.TextArea.TextView.BackgroundRenderers.Add(_diagnosticMarks);
        // WEB-MARCAS-01: ícone na margem, número colorido e recuo do texto, como no desktop (o sublinhado ondulado já é do web)
        _problemMarks = new CncStudio.App.Highlighting.ProblemMarks(Editor) { DrawUnderline = false, IconWidth = 26, IconClicked = OpenProblemAt };
        _problemMarks.Attach();
        BuildProblemsCard();
        ProblemsButton.Click += (_, _) => OpenProblemsCard();
        Editor.Options.HighlightCurrentLine = true;
        Editor.TextChanged += (_, _) =>
        {
            RefreshMatches(keepNearCaret: false); // CODE-EDITAR-01: a contagem da busca acompanha o texto
            UpdateEditorStatus();
            ScheduleAnalysis();
            if (!_loading && !_dirty)
            {
                _dirty = true;
                UpdateTitle();
            }
        };
        Editor.TextArea.Caret.PositionChanged += (_, _) => OnCaretMoved();

        // No navegador não há threads: a análise roda na thread da tela, um instante depois de parar de digitar
        _analysisTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
        _analysisTimer.Tick += (_, _) =>
        {
            _analysisTimer.Stop();
            Analyze(keepView: true);
            FollowCaret(); // LINHA-SIM-01: digitando, a simulação vai à linha que está sendo escrita
        };

        // No celular o teclado virtual não funciona bem dentro do editor desenhado pelo Avalonia:
        // o texto fica só para leitura e o botão "Editar" abre o editor nativo do aparelho
        try
        {
            _touch = WebInterop.IsTouch();
        }
        catch
        {
            _touch = false;
        }

        Editor.IsReadOnly = _touch;
        NativeInput.Enabled = _touch; // campos de uma linha (busca, ciclos) também abrem o campo nativo
        EditButton.IsVisible = _touch;
        EditButton.Click += async (_, _) => await EditNativeAsync();
        BuildToolsMenu();
        _ = InitControlPanelAsync();
        InitEditorKeyboard();

        // Sem licença nem teste, a simulação (reproduzir e passo a passo) fica travada
        SimStartButton.Click += async (_, _) => await SimCommandAsync("start", 0);
        SimBackButton.Click += async (_, _) => await SimCommandAsync("back", 0);
        SimStepButton.Click += async (_, _) => await SimCommandAsync("step", 0);
        SimEndButton.Click += async (_, _) => await SimCommandAsync("end", 0);
        SimPlayButton.Click += async (_, _) => await SimCommandAsync("play", 0);
        BuildSpeedFlyout();
        SpeedSlider.PropertyChanged += (_, e) =>
        {
            if (e.Property == Slider.ValueProperty)
            {
                UpdateSpeed();
            }
        };
        UpdateSpeed();

        IsoViewButton.Click += (_, _) => SetMillView(MillView.Iso);
        TopViewButton.Click += (_, _) => SetMillView(MillView.Top);
        FrontViewButton.Click += (_, _) => SetMillView(MillView.Front);
        AxisViewButton.Click += (_, _) => SetMillView(MillView.Axis);
        SetupButton.Click += async (_, _) => await EditMachiningSetupAsync();
        ProgramToolsButton.Click += (_, _) => UseProgramTools(); // SIM-TORNO-01

        OpenButton.Click += async (_, _) => await OpenFromDeviceAsync();
        // Campo de arquivo nativo por cima do botão "Abrir" (o toque cai direto nele)
        _openNative = new NativeFileButton(OpenButton, "open", multiple: false);
        _openNative.Picked += (_, files) =>
        {
            StopSimulation();
            CloseLibrary();
            LoadProgram(files[0].Name, files[0].Text);
        };

        // Biblioteca de programas
        Library.CurrentProgram = () => (_fileName, Editor.Text);
        Library.OpenRequested += (_, item) =>
        {
            if (_pickingForCompare)
            {
                // Escolhendo o arquivo da direita da comparação: não abre no editor
                _pickingForCompare = false;
                CloseLibrary();
                SetCompareVisible(true);
                string pickedName = item.Path.Contains('/') ? item.Path[(item.Path.LastIndexOf('/') + 1)..] : item.Path;
                CompareView.SetRight(item.Text, pickedName);
                return;
            }

            StopSimulation();
            CloseLibrary();
            string name = item.Path.Contains('/') ? item.Path[(item.Path.LastIndexOf('/') + 1)..] : item.Path;
            LoadProgram(name, item.Text, item.Path);
        };
        Library.Saved += (_, path) => MarkSaved(path);
        Library.Message += (_, text) => SetStatus(text);
        Library.AllowSave = () => EnsureFullAccessAsync();
        Library.Closed += (_, _) =>
        {
            CloseLibrary();
            if (_pickingForCompare)
            {
                _pickingForCompare = false; // desistiu de escolher: volta para a comparação
                SetCompareVisible(true);
            }
        };

        // Comparar programas
        CompareView.Closed += (_, _) => SetCompareVisible(false);
        CompareView.PickFromLibraryRequested += async (_, _) =>
        {
            _pickingForCompare = true;
            SetCompareVisible(false);
            await OpenLibraryAsync();
        };
        CompareView.LineRequested += (_, line) =>
        {
            SetCompareVisible(false);
            ShowPage(graph: false);
            GoToLine(line);
        };

        // Botão "Instalar": aparece quando o navegador avisa que o app pode ser instalado
        var installCheck = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        installCheck.Tick += (_, _) =>
        {
            try
            {
                InstallButton.IsVisible = WebInterop.CanInstall();
            }
            catch
            {
                installCheck.Stop();
            }
        };
        installCheck.Start();
        InstallButton.Click += async (_, _) =>
        {
            try
            {
                await WebInterop.PromptInstallAsync();
            }
            catch
            {
                // navegador sem suporte: o usuário pode instalar pelo menu do navegador
            }

            InstallButton.IsVisible = false;
        };
        _lineMotion.Tint = Stored("cc.linetint") == "1"; // antes do menu Ver, que mostra a opção marcada
        BuildDisplayMenu();

        // Velocidade em passos de 1 com − e +
        SpeedDownButton.Click += (_, _) => ChangeSpeed(false);
        SpeedUpButton.Click += (_, _) => ChangeSpeed(true);

        // Vibração curta em qualquer botão (opcional, menu Exibir)
        AddHandler(Button.ClickEvent, (_, _) =>
        {
            if (_vibrate)
            {
                try
                {
                    WebInterop.Vibrate(12);
                }
                catch
                {
                    // sem suporte: segue sem vibrar
                }
            }
        }, Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);

        VersionText.Text = AppVersion();

        // Lembrar onde parou: salva pouco depois de cada mudança e quando o app vai para segundo plano
        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _saveTimer.Tick += (_, _) =>
        {
            _saveTimer.Stop();
            SaveState();
        };
        try
        {
            WebInterop.OnHidden(SaveState);
            WebInterop.OnCmyk(on =>
            {
                ApplyCmyk(on);
                if (_cmykBox is not null)
                {
                    _cmykBox.IsChecked = on;
                }
            });
        }
        catch
        {
            // navegador sem suporte: salva só pelo temporizador
        }
        try
        {
            WebInterop.OnPlatform(id => _ = OpenPlatformModuleAsync(id));
        }
        catch
        {
            // navegador sem suporte: a tela inicial continua, mas Academy e Macro abrem só pelo menu
        }
        FitButton.Click += (_, _) => Fit3DOr2D();
        Wire3D();
        WireSimBar();
        DialectCombo.SelectionChanged += (_, _) =>
        {
            UpdateEditorStatus();
            if (!_loading)
            {
                Analyze(keepView: true, keepStep: true);
            }
        };
        Backplot.LineRequested += (_, line) => GoToLine(line);
        TimeChip.Click += (_, _) => OpenStats();
        // Barra de progresso: arrastar vai a qualquer passo; tocar numa marca vai à troca de ferramenta
        WireTimeSlider(); // SIM-FLUIDO-01: a barra é o tempo de máquina; arrastar mostra, soltar salta
        ToolMarks.MarkClicked += (_, change) =>
        {
            StopSimulation();
            int index = Array.FindIndex(_stepEnds, end => end > change.MoveIndex);
            if (index >= 0)
            {
                SetStep(index + 1);
            }
        };
        CollapseEditorButton.Click += (_, _) => SetEditorCollapsed(!_editorCollapsed);
        StatsView.Closed += (_, _) => StatsHost.IsVisible = false;
        StatsView.SetupSheetRequested += async (_, _) => await OpenSetupSheetAsync();
        StatsView.AccountRequested += async (_, _) =>
        {
            StatsHost.IsVisible = false;
            await OpenAccountAsync();
        };
        // Espaço ocupado pelos botões (em cima) e pelas informações (embaixo) ao enquadrar a peça
        Backplot.FitPadding = new Thickness(0, 8, 0, 34);

        FilePageButton.Click += (_, _) => ShowPage(MobilePage.File);
        CodePageButton.Click += (_, _) => ShowPage(MobilePage.Edit);
        GraphPageButton.Click += (_, _) => ShowPage(MobilePage.Simulate);
        SettingsPageButton.Click += (_, _) => ShowPage(MobilePage.Settings);
        SplitPageButton.Click += (_, _) => ShowPage(MobilePage.Split);
        MachinePageButton.Click += (_, _) => ShowPage(MobilePage.Machine); // DNC-01
        RailMachineButton.Click += (_, _) => ShowPage(MobilePage.Machine);
        RailFileButton.Click += (_, _) => ShowPage(MobilePage.File);
        RailCodeButton.Click += (_, _) => ShowPage(MobilePage.Edit);
        RailGraphButton.Click += (_, _) => ShowPage(MobilePage.Simulate);
        RailSettingsButton.Click += (_, _) => ShowPage(MobilePage.Settings);
        RailHomeButton.Click += (_, _) => WebInterop.GoHome();
        BuildModulesMenu();
        BuildVisualMenu();
        HeaderCodeButton.Click += (_, _) => ShowPage(MobilePage.Edit);
        HeaderGraphButton.Click += (_, _) => ShowPage(MobilePage.Simulate);

        FillExamplesMenu();
        if (Stored("cc.cmyk") == "1")
        {
            ApplyCmyk(true);
        }

        if (Stored("cc.theme") == "light")
        {
            ApplyTheme(true);
        }

        if (!RestoreState())
        {
            LoadExample(FirstExample);
        }

        // 3D: volta como estava (só carrega o motor 3D se a pessoa deixou aberto)
        _technical = Stored("cc.technical") == "1";
        _strongColors = Stored("cc.strongcolors") == "1";
        _highDetail = Stored("cc.hd") == "1";
        ToolColorsButton.IsChecked = _technical;
        PlotMode savedMode = Stored("cc.mode") switch
        {
            "3d" => PlotMode.ThreeD,
            "2d3d" => PlotMode.TwoDPlus3D,
            "2d" => PlotMode.TwoD,
            _ => Stored("cc.view3d") == "1" ? PlotMode.TwoDPlus3D : PlotMode.TwoD, // versão anterior
        };
        if (savedMode != PlotMode.TwoD)
        {
            Dispatcher.UIThread.Post(async () => await SetModeAsync(savedMode), DispatcherPriority.Background);
        }

        // Conta: confere a situação ao abrir (e pede para entrar se não houver conta)
        Dispatcher.UIThread.Post(async () => await RefreshAccountAsync(askLogin: true), DispatcherPriority.Background);
    }

    /// <summary>
    /// WEB-CEL-02: menu Módulos do cabeçalho. Início da plataforma separado; depois Calculadoras, Macro e CAM
    /// (a barra de baixo Início | Code saiu do Code). O Code aparece apagado: é onde a pessoa está.
    /// </summary>
    private void BuildModulesMenu()
    {
        var menu = new MenuFlyout { Placement = PlacementMode.BottomEdgeAlignedRight };
        Hide3DWhileOpen(menu);
        MenuItem Item(string header, string icon, Action action)
        {
            var item = new MenuItem
            {
                Header = header,
                MinHeight = 40,
                Icon = new PathIcon { Width = 16, Height = 16, Data = Geometry.Parse(icon) },
            };
            item.Click += (_, _) => action();
            return item;
        }

        menu.Items.Add(Item("Início da plataforma", "M3,11 L12,3 L21,11 L19,11 L19,21 L14,21 L14,15 L10,15 L10,21 L5,21 L5,11 Z", WebInterop.GoHome));
        menu.Items.Add(new Separator());
        menu.Items.Add(Item("Calculadoras", "M6,2 H18 A1,1 0 0 1 19,3 V21 A1,1 0 0 1 18,22 H6 A1,1 0 0 1 5,21 V3 A1,1 0 0 1 6,2 Z M7,4 V8 H17 V4 Z M7,10 V12 H9 V10 Z M11,10 V12 H13 V10 Z M15,10 V12 H17 V10 Z M7,14 V16 H9 V14 Z M11,14 V16 H13 V14 Z M15,14 V20 H17 V14 Z M7,18 V20 H13 V18 Z",
            () => WebInterop.OpenModule("calculadoras")));
        menu.Items.Add(Item("Macro", "M3,3 H21 V21 H3 Z M5,9 V19 H8 V9 Z M10,9 V19 H19 V9 Z M5,5 V7 H19 V5 Z", () => WebInterop.OpenModule("macro")));
        menu.Items.Add(Item("CAM", "M3,17 L9,11 L13,15 L19.5,8.5 L17,6 H23 V12 L20.5,9.5 L13,17 L9,13 L4.5,17.5 Z", () => WebInterop.OpenModule("cam")));
        var here = Item("Code (você está aqui)", "M8,7 L3,12 L8,17 L9.4,15.6 L5.8,12 L9.4,8.4 Z M16,7 L14.6,8.4 L18.2,12 L14.6,15.6 L16,17 L21,12 Z", () => { });
        here.IsEnabled = false;
        menu.Items.Add(here);
        ModulesButton.Flyout = menu;
    }

    private Dialect CurrentDialect => DialectCombo.SelectedIndex switch { 1 => Dialect.Siemens, 2 => Dialect.Mcs, _ => Dialect.Fanuc };

    // ───────────────────────── Arquivos ─────────────────────────

    private static IEnumerable<string> ExampleNames() =>
        typeof(MainView).Assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith("samples/", StringComparison.Ordinal))
            .Select(n => n["samples/".Length..])
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase);

    /// <summary>Menu "Arquivos": biblioteca, salvar, salvar como, compartilhar, novo e exemplos.</summary>
    private void FillExamplesMenu()
    {
        var menu = new MenuFlyout { Placement = PlacementMode.BottomEdgeAlignedRight };
        Hide3DWhileOpen(menu);
        ExamplesButton.Flyout = menu;
        // WEB-GRAFICO-01: os mesmos itens na página Arquivo do celular, com botões grandes
        FilePanel.Children.Clear();
        void AddPage(string header, Func<Task> action)
        {
            var button = new Button { Content = header, Classes = { "pageitem" } };
            button.Click += async (_, _) => await action();
            FilePanel.Children.Add(button);
        }

        void Add(string header, Func<Task> action)
        {
            var item = new MenuItem { Header = header };
            item.Click += async (_, _) => await action();
            menu.Items.Add(item);
            AddPage(header, action);
        }

        // WEB-UI-01: os mesmos itens, em blocos com título (Arquivo, Ferramentas do programa, Conta)
        void Title(string text)
        {
            if (menu.Items.Count > 0)
            {
                menu.Items.Add(new Separator());
            }

            var header = new TextBlock { Text = text, FontSize = 10.5, FontWeight = FontWeight.SemiBold };
            header.Bind(TextBlock.ForegroundProperty, header.GetResourceObservable("BrandOrange"));
            menu.Items.Add(new MenuItem { Header = header, IsHitTestVisible = false, Focusable = false, MinHeight = 24 });
            var pageHeader = new TextBlock { Text = text, FontSize = 11, FontWeight = FontWeight.SemiBold, Margin = new Thickness(4, 14, 4, 2) };
            pageHeader.Bind(TextBlock.ForegroundProperty, pageHeader.GetResourceObservable("BrandOrange"));
            FilePanel.Children.Add(pageHeader);
        }

        Title("ARQUIVO");
        Add("Abrir…", OpenFromDeviceAsync);
        Add("Novo programa (colar ou digitar)…", NewFromPasteAsync);
        Add("Salvar", SaveAsync);
        Add("Salvar como…", SaveAsAsync);
        Add("Compartilhar / exportar", ShareCurrentAsync);
        Add("Biblioteca…", OpenLibraryAsync);
        menu.Items.Add(BuildExamplesMenu());
        // Na página, "Exemplos" abre os mesmos grupos num menu
        MenuItem pageExamples = BuildExamplesMenu();
        var examplesFlyout = new MenuFlyout { Placement = PlacementMode.Bottom };
        foreach (object child in pageExamples.Items.Cast<object>().ToList())
        {
            pageExamples.Items.Remove(child);
            examplesFlyout.Items.Add(child);
        }

        FilePanel.Children.Add(new Button { Content = "Exemplos  ›", Classes = { "pageitem" }, Flyout = examplesFlyout });
        Title("FERRAMENTAS DO PROGRAMA");
        Add("Comparar com outro programa…", () => { OpenCompare(); return Task.CompletedTask; });
        // Geradores (Macro), Academy e Otimizador abrem pela barra inferior da plataforma
        Add("Estatísticas", () => { OpenStats(); return Task.CompletedTask; });
        Add("Folha de setup…", OpenSetupSheetAsync);
        AddPage("Setup (bruto, G54 e ferramentas)…", EditMachiningSetupAsync);
        Title("CONTA");
        Add("Conta…", OpenAccountAsync);
    }

    /// <summary>Grupos do menu Exemplos: pasta em samples/exemplos → título.</summary>
    private static readonly (string Folder, string Title)[] ExampleGroups =
    [
        ("fanuc-torno", "Fanuc · Torno"),
        ("fanuc-fresa", "Fanuc · Fresa"),
        ("siemens-torno", "Siemens · Torno"),
        ("siemens-fresa", "Siemens · Fresa"),
    ];

    /// <summary>Exemplos agrupados por comando e máquina, um por ciclo/método de repetição; os antigos em "Programas completos".</summary>
    private MenuItem BuildExamplesMenu()
    {
        var examples = new MenuItem { Header = "Exemplos" };
        List<string> names = ExampleNames().ToList();

        MenuItem Entry(string name)
        {
            // "fanuc-torno/04_G71_G70_DESBASTE.nc" → "04  G71 G70 DESBASTE"
            string file = Path.GetFileNameWithoutExtension(name.Split('/')[^1]);
            int underscore = file.IndexOf('_');
            string label = underscore is > 0 and <= 3 && file[..underscore].All(char.IsAsciiDigit)
                ? file[..underscore] + "  " + file[(underscore + 1)..].Replace('_', ' ')
                : file.Replace('_', ' ');
            var item = new MenuItem { Header = label };
            item.Click += (_, _) =>
            {
                CloseLibrary();
                LoadExample(name);
            };
            return item;
        }

        foreach ((string folder, string title) in ExampleGroups)
        {
            string prefix = "exemplos/" + folder + "/";
            var group = new MenuItem { Header = title };
            foreach (string name in names.Where(n => n.StartsWith(prefix, StringComparison.Ordinal)))
            {
                group.Items.Add(Entry(name));
            }

            if (group.Items.Count > 0)
            {
                examples.Items.Add(group);
            }
        }

        // Peças de teste do CAM: o cabeçalho traz bruto e ferramentas, então o setup já abre preenchido
        var testParts = new MenuItem { Header = "Peças de teste (bruto e ferramentas no programa)" };
        foreach (string name in names.Where(n => n.StartsWith("pecas-teste/", StringComparison.Ordinal)))
        {
            testParts.Items.Add(Entry(name));
        }

        if (testParts.Items.Count > 0)
        {
            examples.Items.Add(testParts);
        }

        var complete = new MenuItem { Header = "Programas completos" };
        foreach (string name in names.Where(n => !n.StartsWith("exemplos/", StringComparison.Ordinal) && !n.StartsWith("pecas-teste/", StringComparison.Ordinal)))
        {
            complete.Items.Add(Entry(name));
        }

        examples.Items.Add(complete);
        return examples;
    }

    private void LoadExample(string name)
    {
        using Stream? stream = typeof(MainView).Assembly.GetManifestResourceStream("samples/" + name);
        if (stream is null)
        {
            return;
        }

        using var reader = new StreamReader(stream);
        LoadProgram(name.Split('/')[^1], reader.ReadToEnd());
    }

    private readonly NativeFileButton _openNative;

    /// <summary>Caminho do programa aberto na biblioteca (null = não está salvo nela).</summary>
    private string? _libraryPath;

    /// <summary>Há alterações ainda não salvas na biblioteca.</summary>
    private bool _dirty;

    private void UpdateTitle() => FileNameText.Text = (_dirty ? "• " : "") + (_libraryPath ?? _fileName);

    private void MarkSaved(string path)
    {
        string oldKey = SetupKey;
        _libraryPath = path;
        _fileName = path.Contains('/') ? path[(path.LastIndexOf('/') + 1)..] : path;
        if (SetupKey != oldKey && Stored(oldKey) is { Length: > 0 })
        {
            // "Salvar como": o setup acompanha o programa no endereço novo
            _machiningSetup.ProjectKey = _libraryPath ?? _fileName;
            Store(SetupKey, SetupJson.Serialize(_machiningSetup));
        }
        _dirty = false;
        UpdateTitle();
        ScheduleSave();
    }

    // ───────────────────────── Estatísticas e folha de setup ─────────────────────────

    /// <summary>Botão "Ciclo 3min 07s" no gráfico: aparece com as informações do rodapé do gráfico.</summary>
    private void UpdateTimeChip()
    {
        bool has = _analysis is { } a && a.ToolPath.Moves.Count > 0;
        // No 3D o chip ficaria embaixo da vista 3D (elemento do navegador, sempre por cima)
        TimeChip.IsVisible = false; // WEB-SIM-BARRA-01: tempo no status da barra; Estatísticas no status completo
        if (has)
        {
            TimeChip.Content = "Ciclo " + DurationFormat.Format(_analysis!.Statistics.TotalTime) + "  ›";
        }
    }

    /// <summary>Dados da folha de setup do programa aberto (bruto: setup → comentário "BRUTO ..." → não informado).</summary>
    private SetupSheet? BuildSetupSheet()
    {
        if (_analysis is not { } analysis)
        {
            return null;
        }

        string text = Editor.Text;
        SetupSheet sheet = SetupSheetBuilder.Build(text, analysis, _fileName, _libraryPath, _ => null);
        EffectiveStockResult stock = SetupBinding.EffectiveStock(SimSetup, sheet.Machine, text, sheet.CuttingBounds);
        if (stock.Stock is { } effective && (stock.Source == StockSource.Setup || sheet.Stock is null))
        {
            sheet = sheet with { Stock = effective.Describe(BrazilianCulture.Instance) };
        }

        return sheet;
    }

    private bool _pickingForCompare;

    private void SetCompareVisible(bool visible)
    {
        CompareHost.IsVisible = visible;
        RefreshNativeLayers(); // o 3D e o painel (elementos do navegador) ficariam por cima
        Dispatcher.UIThread.Post(() => CompareView.RefreshNative(), DispatcherPriority.Background);
    }

    /// <summary>Abre a comparação: o programa do editor à esquerda; a direita a pessoa escolhe.</summary>
    private void OpenCompare(string? leftText = null, string? leftName = null)
    {
        StopSimulation();
        CloseLibrary();
        StatsHost.IsVisible = false;
        CompareView.Open(leftText ?? Editor.Text, leftName ?? _fileName, CurrentDialect);
        SetCompareVisible(true);
    }

    private void OpenStats()
    {
        if (BuildSetupSheet() is not { } sheet)
        {
            return;
        }

        CloseLibrary();
        StatsView.Show(sheet, _fullAccess);
        StatsHost.IsVisible = true;
    }

    /// <summary>Folha de setup em tela cheia; depois do teste grátis, sem licença, com marca d'água.</summary>
    private async Task OpenSetupSheetAsync()
    {
        if (BuildSetupSheet() is not { } sheet || _analysis is not { } analysis)
        {
            return;
        }

        StopSimulation();
        try
        {
            List<PathPolyline> figures = PathPolylineBuilder.Build(analysis.ToolPath.Moves, PathPolylineBuilder.ScreenTolerance(analysis.ToolPath));
            string html = SetupSheetHtml.Render(sheet, figures, BrazilianCulture.Instance, printHint: false,
                watermark: _fullAccess ? null : "VERSÃO DE AVALIAÇÃO");
            string fileBase = "Setup_" + Path.GetFileNameWithoutExtension(_fileName);
            await WebInterop.ShowSetupSheetAsync(html, fileBase);
        }
        catch (Exception ex)
        {
            SetStatus("Não foi possível montar a folha de setup: " + ex.Message);
        }
    }

    // ───────────────────────── Conta e licença ─────────────────────────

    /// <summary>Última situação da conta (JSON do account.js).</summary>
    private string _accountJson = "{}";

    /// <summary>Trial ou licença ativa: salvar e exportar liberados.</summary>
    private bool _fullAccess;

    private bool _accountChecked;

    private static (bool SignedIn, string State, bool Recovery) ReadAccount(string json)
    {
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(json);
            System.Text.Json.JsonElement root = doc.RootElement;
            bool signedIn = root.TryGetProperty("signedIn", out var a) && a.ValueKind == System.Text.Json.JsonValueKind.True;
            string state = root.TryGetProperty("state", out var b) && b.ValueKind == System.Text.Json.JsonValueKind.String ? b.GetString()! : "";
            bool recovery = root.TryGetProperty("recovery", out var c) && c.ValueKind == System.Text.Json.JsonValueKind.True;
            return (signedIn, state, recovery);
        }
        catch (System.Text.Json.JsonException)
        {
            return (false, "", false);
        }
    }

    /// <summary>
    /// Confere a conta no servidor (ou a última confirmação, sem internet) e aplica as restrições.
    /// askLogin: sem conta, mostra a tela de entrar.
    /// </summary>
    private async Task RefreshAccountAsync(bool askLogin, string reason = "")
    {
        try
        {
            string json = await WebInterop.AccountCheckAsync() ?? "{}";
            var account = ReadAccount(json);

            if (account.Recovery && await WebInterop.AccountNewPasswordAsync())
            {
                _statusNote = "Senha nova salva";
            }

            if (!account.SignedIn && askLogin && await WebInterop.AccountLoginAsync(reason) == "ok")
            {
                json = await WebInterop.AccountCheckAsync() ?? "{}";
                account = ReadAccount(json);
            }

            ApplyAccount(json);
            if (account.SignedIn && account.State is "device_limit" or "device_revoked")
            {
                await OpenAccountAsync(); // explica e oferece "Sair da conta"
            }
        }
        catch (Exception ex)
        {
            // Sem o módulo da conta (navegador antigo): o app segue funcionando sem restrição
            _fullAccess = true;
            SetStatus("Não foi possível conferir a conta: " + ex.Message);
        }
    }

    private void ApplyAccount(string json)
    {
        _accountJson = json;
        _accountChecked = true;
        var account = ReadAccount(json);
        _fullAccess = account.SignedIn && account.State is "licensed" or "trial";
        string summary;
        try
        {
            summary = WebInterop.AccountSummary(json);
        }
        catch
        {
            summary = "";
        }

        // Duas linhas curtas: cabe no celular sem empurrar os botões
        VersionText.Text = summary.Length == 0 ? AppVersion() : AppVersion() + "\n" + summary;
        if (_analysis is not null)
        {
            ShowSummary();
        }
    }

    /// <summary>Menu Arquivos › Conta: situação, aparelhos e "Sair da conta".</summary>
    private async Task OpenAccountAsync()
    {
        string? action = await WebInterop.AccountPanelAsync(_accountJson);
        switch (action)
        {
            case "signout":
                await WebInterop.AccountSignOutAsync();
                ApplyAccount("{}");
                _statusNote = "Você saiu da conta";
                await RefreshAccountAsync(askLogin: true);
                break;
            case "login":
                await RefreshAccountAsync(askLogin: true);
                break;
            case "refresh":
                await RefreshAccountAsync(askLogin: false);
                break;
        }
    }

    /// <summary>
    /// Salvar e exportar: liberados no trial e com licença. Sem isso, explica e oferece entrar
    /// (ou ver a conta). Retorna true se pode seguir.
    /// </summary>
    private async Task<bool> EnsureSimAccessAsync() =>
        _fullAccess || await EnsureFullAccessAsync("A simulação precisa de uma conta. Crie a sua e use tudo grátis por 30 dias.");

    private async Task<bool> EnsureFullAccessAsync(string? loginReason = null)
    {
        if (!_accountChecked)
        {
            await RefreshAccountAsync(askLogin: false);
        }

        if (_fullAccess)
        {
            return true;
        }

        var account = ReadAccount(_accountJson);
        if (!account.SignedIn)
        {
            await RefreshAccountAsync(askLogin: true, loginReason ?? "Salvar e exportar precisam de uma conta. Crie a sua e use tudo grátis por 30 dias.");
        }
        else
        {
            await OpenAccountAsync();
        }

        return _fullAccess;
    }

    // ───────────────────────── Biblioteca ─────────────────────────

    private async Task OpenLibraryAsync()
    {
        StopSimulation();
        LibraryHost.IsVisible = true;
        string folder = _libraryPath is { } p && p.Contains('/') ? p[..p.LastIndexOf('/')] : "";
        await Library.ShowFolderAsync(folder);
        Dispatcher.UIThread.Post(() => { Library.RefreshNativeButtons(); _openNative.Refresh(); }, DispatcherPriority.Background);
    }

    private void CloseLibrary()
    {
        if (!LibraryHost.IsVisible)
        {
            return;
        }

        LibraryHost.IsVisible = false;
        Dispatcher.UIThread.Post(() => Library.RefreshNativeButtons(), DispatcherPriority.Background);
    }

    /// <summary>Salvar: se o programa já está na biblioteca, grava por cima; senão, "Salvar como".</summary>
    private async Task SaveAsync()
    {
        if (!await EnsureFullAccessAsync())
        {
            return;
        }

        if (_libraryPath is null)
        {
            await SaveAsAsync();
            return;
        }

        try
        {
            await WebInterop.LibWriteAsync(_libraryPath, Editor.Text);
            MarkSaved(_libraryPath);
            SetStatus("Salvo: " + _libraryPath);
        }
        catch (Exception ex)
        {
            SetStatus("Não foi possível salvar: " + ex.Message);
        }
    }

    /// <summary>Salvar como: abre a biblioteca na pasta atual e pede o nome (avisa antes de substituir).</summary>
    private async Task SaveAsAsync()
    {
        if (!await EnsureFullAccessAsync())
        {
            return;
        }

        await OpenLibraryAsync();
        await Library.SaveHereAsync();
    }

    /// <summary>Compartilha o programa aberto (WhatsApp, Drive, e-mail...) ou baixa o arquivo.</summary>
    private async Task ShareCurrentAsync()
    {
        if (!await EnsureFullAccessAsync())
        {
            return;
        }

        string json = System.Text.Json.JsonSerializer.Serialize(
            new List<Dictionary<string, string>> { new() { ["name"] = _fileName, ["text"] = Editor.Text } },
            LibraryJson.Default.ListDictionaryStringString);
        try
        {
            string? result = await WebInterop.ShareFilesAsync(json, _fileName);
            if (result == "downloaded")
            {
                SetStatus("Arquivo baixado (pasta Downloads do aparelho).");
            }
        }
        catch (Exception ex)
        {
            SetStatus("Não foi possível compartilhar: " + ex.Message);
        }
    }

    /// <summary>Programa novo: abre o editor nativo vazio para colar ou digitar (funciona mesmo onde o seletor de arquivos não abre).</summary>
    private async Task NewFromPasteAsync()
    {
        StopSimulation();
        string? text = await WebInterop.EditTextAsync("", 1, "Novo programa — cole ou digite");
        if (!string.IsNullOrWhiteSpace(text))
        {
            LoadProgram("novo.nc", text.Replace("\r\n", "\n"));
        }
    }

    /// <summary>Menu "Exibir": rápidos, percurso à frente na simulação e ferramenta.</summary>
    private bool _vibrate = true;
    private CheckBox? _cmykBox;

    /// <summary>Tema claro ou escuro para o app inteiro: telas, editor e gráfico.</summary>
    private void ApplyTheme(bool light)
    {
        if (Application.Current is { } app)
        {
            app.RequestedThemeVariant = light ? Avalonia.Styling.ThemeVariant.Light : Avalonia.Styling.ThemeVariant.Dark;
        }

        _colorizer.LightTheme = light;
        Backplot.LightTheme = light;
        if (_scene3DView is not null)
        {
            _scene3DView.LightTheme = light;
        }
        Editor.TextArea.TextView.Redraw();
    }
    /// <summary>Tema opcional CMYK (ciano de destaque, fundo azul-petróleo); o visual atual continua o padrão.</summary>
    private void ApplyCmyk(bool on)
    {
        if (Application.Current is not { } app)
        {
            return;
        }

        string accent = on ? "#00AEEF" : "#F0883E";
        app.Resources["BrandOrange"] = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse(accent));
        if (app.Resources.ThemeDictionaries.TryGetValue(Avalonia.Styling.ThemeVariant.Dark, out var found) && found is Avalonia.Controls.ResourceDictionary dark)
        {
            void Set(string key, string color) => dark[key] = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse(color));
            Set("AppBackground", on ? "#0B1418" : "#0D1117");
            Set("BarBackground", on ? "#13242B" : "#161B22");
            Set("HeaderBackground", on ? "#10303B" : "#1C2738");
            Set("SubtleBorder", on ? "#24414C" : "#30363D");
            Set("BrandBlue", on ? "#EC008C" : "#58A6FF");
            Set("HudBackground", on ? "#C80B1418" : "#C80D1117");
        }

        try
        {
            WebInterop.SetAccent(accent);
            WebInterop.SetCmyk(on);
        }
        catch
        {
        }
    }

    private readonly DispatcherTimer _saveTimer;
    private bool _restoring;

    /// <summary>Versão desta publicação ("v1.0.150"); o CI grava o número na compilação.</summary>
    private static string AppVersion()
    {
        string? info = typeof(MainView).Assembly
            .GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
            .OfType<System.Reflection.AssemblyInformationalVersionAttribute>()
            .FirstOrDefault()?.InformationalVersion;
        string version = (info ?? "1.0.0").Split('+')[0];
        return version == "1.0.0" ? "dev" : "v" + version;
    }

    // WEB-UI-01: quebra de linha do código. Sem escolha salva, liga só na tela estreita (celular).
    private bool WrapWanted => Stored("cc.wrap") is { } wrap ? wrap == "1" : _narrow == true;

    private void SetWrap(bool on)
    {
        Store("cc.wrap", on ? "1" : "0");
        Editor.WordWrap = on;
    }

    private static string? Stored(string key)
    {
        try
        {
            return WebInterop.StorageGet(key);
        }
        catch
        {
            return null;
        }
    }

    private static void Store(string key, string value)
    {
        try
        {
            WebInterop.StorageSet(key, value);
        }
        catch
        {
            // sem armazenamento: o app só não lembra
        }
    }

    /// <summary>Guarda o programa aberto, a linha, a tela e a vista (para voltar ao mesmo ponto).</summary>
    private void SaveState()
    {
        if (_restoring)
        {
            return;
        }

        string text = Editor.Text;
        if (text.Length > 3_000_000)
        {
            return; // programa enorme: não cabe no armazenamento do navegador
        }

        Store("cc.name", _fileName);
        Store("cc.libpath", _libraryPath ?? "");
        Store("cc.dirty", _dirty ? "1" : "0");
        Store("cc.text", text);
        Store("cc.dialect", DialectCombo.SelectedIndex.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Store("cc.line", Editor.TextArea.Caret.Line.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Store("cc.page", _page switch { MobilePage.Simulate => "graph", MobilePage.File => "file", MobilePage.Settings => "settings", _ => "code" });
        Store("cc.view", Backplot.MillView.ToString());
        Store("cc.speedx", _speedFactor.ToString(System.Globalization.CultureInfo.InvariantCulture)); // SIM-FLUIDO-01: o cc.speed antigo (N/s) fica sem uso
        // SIM-INICIO-01: ao reabrir, a simulação volta pausada no mesmo passo
        Store("cc.step", _step >= _stepEnds.Length ? "fim" : _step.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    private void ScheduleSave()
    {
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    /// <summary>Reabre o último programa e volta à mesma linha, tela e vista. Falso se não havia nada guardado.</summary>
    private bool RestoreState()
    {
        string? text = Stored("cc.text");
        string? name = Stored("cc.name");
        if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(name))
        {
            return false;
        }

        _restoring = true;
        try
        {
            string? libPath = Stored("cc.libpath");
            LoadProgram(name, text, string.IsNullOrEmpty(libPath) ? null : libPath);
            if (Stored("cc.dirty") == "1")
            {
                _dirty = true;
                UpdateTitle();
            }

            if (int.TryParse(Stored("cc.dialect"), out int dialect) && dialect is 0 or 1 or 2 && dialect != DialectCombo.SelectedIndex)
            {
                DialectCombo.SelectedIndex = dialect;
            }

            if (Enum.TryParse(Stored("cc.view"), out MillView view))
            {
                SetMillView(view);
            }

            if (int.TryParse(Stored("cc.step"), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int savedStep) && savedStep < _stepEnds.Length)
            {
                SetStep(savedStep);
            }

            if (int.TryParse(Stored("cc.speedx"), out int speed) && Array.IndexOf(SpeedPresets, speed) is int preset and >= 0)
            {
                SpeedSlider.Value = preset;
            }

            if (int.TryParse(Stored("cc.line"), out int line) && line >= 1 && line <= Editor.Document.LineCount)
            {
                Editor.TextArea.Caret.Line = line;
                Editor.ScrollToLine(line);
            }

            switch (Stored("cc.page"))
            {
                case "graph":
                    ShowPage(graph: true);
                    break;
                case "file":
                    ShowPage(MobilePage.File);
                    break;
                case "settings":
                    ShowPage(MobilePage.Settings);
                    break;
            }
        }
        finally
        {
            _restoring = false;
        }

        return true;
    }

    private CheckBox? _sectionOption;

    /// <summary>Legenda das cores (no menu Ver, não solta sobre o gráfico).</summary>
    private static Control BuildLegend()
    {
        Control Row(uint rgb, string text)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(4, 1) };
            row.Children.Add(new Border
            {
                Width = 14,
                Height = 4,
                CornerRadius = new CornerRadius(2),
                VerticalAlignment = VerticalAlignment.Center,
                Background = new SolidColorBrush(Color.FromUInt32(0xFF000000 | rgb)),
            });
            row.Children.Add(new TextBlock { Text = text, FontSize = 12, Opacity = 0.85 });
            return row;
        }

        var legend = new StackPanel { Spacing = 0 };
        legend.Children.Add(new TextBlock { Text = "Legenda", FontSize = 12, FontWeight = FontWeight.SemiBold, Margin = new Thickness(4, 0, 4, 2) });
        legend.Children.Add(Row(0xFF7A1A, "Corte (avanço)"));
        legend.Children.Add(Row(0x4AA3FF, "Rápido (G00)"));
        legend.Children.Add(Row(0xE5484D, "Rápido que encosta no material"));
        legend.Children.Add(Row(ScenePalette.ToolColors[0], "Cores por ferramenta: uma cor por T (legenda embaixo do 3D)"));
        return legend;
    }

    private StackPanel? _displayPanel;
    private ScrollViewer? _displayScroll;

    /// <summary>
    /// WEB-GRAFICO-01: as opções do Ver são um painel só; no celular ele mora na aba Configurações
    /// (página inteira, sem esconder o 3D) e no PC volta para o menu Ver.
    /// </summary>
    private void MoveDisplayPanel(bool toPage)
    {
        if (_displayPanel is null || _displayScroll is null)
        {
            return;
        }

        if (toPage && SettingsPage.Content != _displayPanel)
        {

            _displayScroll.Content = null;
            _displayPanel.Margin = new Thickness(10, 4, 10, 16);
            SettingsPage.Content = _displayPanel;
        }
        else if (!toPage && _displayScroll.Content != _displayPanel)
        {
            SettingsPage.Content = null;
            _displayPanel.Margin = new Thickness(4);
            _displayScroll.Content = _displayPanel;
        }
    }

    // ───────────── Atalhos (WEB-GRAFICO-01): opções do Ver marcadas com o alfinete viram botões no Simular ─────────────

    /// <summary>
    /// Atalhos de fábrica: Cores por ferramenta, Rápidos, Ferramenta e Painel (WEB-GRAFICO-02: Cores saiu da barra do 3D).
    /// Vale só para quem nunca mexeu nos alfinetes: um cc.pins guardado é respeitado.
    /// </summary>
    private const string DefaultPins = "colors,rapids,tool,panel";

    private readonly List<(string Key, string Label, CheckBox Box)> _pinnables = [];
    private readonly List<ToggleButton> _pinButtons = [];
    private HashSet<string> _pins = [];

    /// <summary>Linha da opção com o alfinete à direita (o alfinete só aparece no celular, na aba Configurações).</summary>
    private Control Pinned(string key, string label, CheckBox box)
    {
        if (_pinnables.Count == 0)
        {
            _pins = [.. (Stored("cc.pins") ?? DefaultPins).Split(',', StringSplitOptions.RemoveEmptyEntries)];
        }

        _pinnables.Add((key, label, box));
        var pin = new ToggleButton
        {
            IsChecked = _pins.Contains(key),
            Width = 40,
            MinHeight = 36,
            Padding = new Thickness(0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            IsVisible = true, // WEB-CEL-02: alfinetes também no PC (aba Config.)
            Content = new PathIcon { Width = 16, Height = 16, Data = Geometry.Parse("M14.5,2 L22,9.5 L20.5,11 L19,10 L15,14 L15.5,19 L14,20.5 L10,16.5 L4,22.5 L2.5,22.5 L2.5,21 L8.5,15 L4.5,11 L6,9.5 L11,10 L15,6 L14,4.5 Z") },
        };
        ToolTip.SetTip(pin, "Mostrar como botão fixo no Simular");
        AutomationProperties.SetName(pin, "Atalho: " + label);
        void Paint() => pin.Opacity = pin.IsChecked == true ? 1 : 0.35;
        Paint();
        pin.IsCheckedChanged += (_, _) =>
        {
            Paint();
            if (pin.IsChecked == true)
            {
                _pins.Add(key);
            }
            else
            {
                _pins.Remove(key);
            }

            Store("cc.pins", string.Join(',', _pinnables.Select(p => p.Key).Where(_pins.Contains)));
            RebuildShortcuts();
        };
        _pinButtons.Add(pin);
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        row.Children.Add(box);
        Grid.SetColumn(pin, 1);
        row.Children.Add(pin);
        return row;
    }

    /// <summary>Refaz os botões de atalho: cada um liga e desliga a mesma caixa das Configurações.</summary>
    private void RebuildShortcuts()
    {
        ShortcutBar.Children.Clear();
        foreach ((string key, string label, CheckBox box) in _pinnables.Where(p => _pins.Contains(p.Key)))
        {
            var button = new ToggleButton { Content = label, IsChecked = box.IsChecked == true, MinHeight = 34, Padding = new Thickness(10, 2), FontSize = 12.5 };
            button.Classes.Add("view");
            AutomationProperties.SetName(button, label);
            button.Click += (_, _) => box.IsChecked = button.IsChecked == true;
            box.IsCheckedChanged += (_, _) => button.IsChecked = box.IsChecked == true;
            ShortcutBar.Children.Add(button);
        }

        UpdateShortcutBar();
    }

    /// <summary>WEB-CEL-02: os atalhos saíram da tela e moram no balão Visual (celular e PC).</summary>
    private void UpdateShortcutBar()
    {
        ShortcutBar.IsVisible = false;
        foreach (ToggleButton pin in _pinButtons)
        {
            pin.IsVisible = true;
        }
    }

    /// <summary>
    /// WEB-CEL-02: balão Visual do rodapé da simulação. Mostra as opções marcadas com o alfinete em Config.
    /// (as mesmas caixas, ligadas e desligadas daqui) e, embaixo, a legenda das ferramentas do programa.
    /// </summary>
    private void BuildVisualMenu()
    {
        var panel = new StackPanel { Spacing = 2, Margin = new Thickness(6, 4), MinWidth = 220 };
        var flyout = new Flyout { Content = panel, Placement = PlacementMode.TopEdgeAlignedRight };
        Hide3DWhileOpen(flyout);
        flyout.Opening += (_, _) =>
        {
            panel.Children.Clear();
            var header = new DockPanel { Margin = new Thickness(2, 0, 2, 4) };
            var hint = new TextBlock { Text = "alfinete em Config.", FontSize = 10.5, Opacity = 0.6, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(hint, Dock.Right);
            header.Children.Add(hint);
            header.Children.Add(new TextBlock { Text = "Visual", FontWeight = FontWeight.Bold, FontSize = 14, VerticalAlignment = VerticalAlignment.Center });
            panel.Children.Add(header);
            foreach ((string _, string label, CheckBox box) in _pinnables.Where(p => _pins.Contains(p.Key) && p.Box.IsVisible))
            {
                var toggle = new ToggleSwitch { IsChecked = box.IsChecked == true, OnContent = null, OffContent = null, MinHeight = 34, HorizontalAlignment = HorizontalAlignment.Right };
                toggle.IsCheckedChanged += (_, _) => box.IsChecked = toggle.IsChecked == true;
                AutomationProperties.SetName(toggle, label);
                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(2, 0) };
                row.Children.Add(new TextBlock { Text = label, FontSize = 13.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) });
                Grid.SetColumn(toggle, 1);
                row.Children.Add(toggle);
                panel.Children.Add(row);
            }

            if (panel.Children.Count == 1)
            {
                panel.Children.Add(new TextBlock { Text = "Nenhum atalho: marque o alfinete das opções em Config.", FontSize = 12, TextWrapping = TextWrapping.Wrap, MaxWidth = 220, Opacity = 0.8 });
            }

            WrapPanel legend = BuildToolLegend(names: true);
            if (legend.Children.Count > 0)
            {
                panel.Children.Add(new Separator { Margin = new Thickness(0, 4) });
                panel.Children.Add(legend);
            }
        };
        VisualButton.Flyout = flyout;
    }

    private void BuildDisplayMenu()
    {
        CheckBox Option(string text, bool initial, Action<bool> apply)
        {
            var box = new CheckBox { Content = text, IsChecked = initial, MinHeight = 36 };
            box.IsCheckedChanged += (_, _) => apply(box.IsChecked == true);
            return box;
        }

        var panel = new StackPanel { Spacing = 2, Margin = new Thickness(4), MinWidth = 250 };
        // WEB-UI-01: as opções em blocos com título (Gráfico, 3D, Código, Aparência)
        void Title(string text)
        {
            if (panel.Children.Count > 0)
            {
                panel.Children.Add(new Separator { Margin = new Thickness(0, 4) });
            }

            var header = new TextBlock { Text = text, FontSize = 10.5, FontWeight = FontWeight.SemiBold, Margin = new Thickness(4, 2, 4, 0) };
            header.Bind(TextBlock.ForegroundProperty, header.GetResourceObservable("BrandOrange"));
            panel.Children.Add(header);
        }

        Title("GRÁFICO");
        panel.Children.Add(Pinned("path", "Trajetória", Option("Trajetória", true, v =>
        {
            SetPath3D(v);
        })));
        panel.Children.Add(Pinned("rapids", "Rápidos", Option("Rápidos (G00)", true, v =>
        {
            Backplot.ShowRapids = v;
            SetRapids3D(v);
        })));
        panel.Children.Add(Pinned("tool", "Ferramenta", Option("Ferramenta", true, v =>
        {
            Backplot.ShowTool = v;
            SetTool3D(v);
        })));
        panel.Children.Add(Pinned("panel", "Painel", Option("Painel de controle (posição, G ativos)", Stored("cc.panel") != "0", SetPanelWanted)));
        _sectionOption = Option("Meia seção (torno)", true, SetQuarterSection);
        panel.Children.Add(Pinned("section", "Meia seção", _sectionOption));
        panel.Children.Add(Pinned("ahead", "À frente", Option("Percurso à frente (na simulação)", true, v => Backplot.ShowAhead = v)));
        Title("3D");
        _technicalOption = Option("Cores por ferramenta (modo técnico)", Stored("cc.technical") == "1", v =>
        {
            if (v != _technical)
            {
                SetTechnical3D(v);
            }
        });
        panel.Children.Add(Pinned("colors", "Cores", _technicalOption));
        panel.Children.Add(Pinned("strong", "Cores fortes", Option("Cores fortes (corte bem visível no bruto)", _strongColors, SetStrongColors3D)));
        panel.Children.Add(Pinned("hd", "HD", Option("Definição alta (mais pesada no celular)", _highDetail, SetHighDetail3D)));
        panel.Children.Add(Pinned("transparent", "Transp.", Option("Material transparente", false, SetTransparent3D)));
        panel.Children.Add(Pinned("light", "Fundo claro", Option("Fundo claro", Stored("cc.bg3d") == "1", SetLightBackground3D)));
        Title("CÓDIGO");
        panel.Children.Add(Option("Quebrar linhas longas", WrapWanted, SetWrap));
        panel.Children.Add(Option("Fundo colorido nas linhas de movimento", _lineMotion.Tint, v =>
        {
            _lineMotion.Tint = v;
            Store("cc.linetint", v ? "1" : "0");
            Editor.TextArea.TextView.InvalidateLayer(KnownLayer.Background);
        }));
        Title("APARÊNCIA");
        panel.Children.Add(Option("Modo claro do app (oficina com muita luz)", Stored("cc.theme") == "light", v =>
        {
            ApplyTheme(v);
            Store("cc.theme", v ? "light" : "dark");
        }));
        _cmykBox = Option("Tema CMYK (ciano, magenta, amarelo)", Stored("cc.cmyk") == "1", v =>
        {
            ApplyCmyk(v);
            Store("cc.cmyk", v ? "1" : "0");
        });
        panel.Children.Add(_cmykBox);
        _vibrate = Stored("cc.vibrate") != "0";
        panel.Children.Add(Option("Vibrar ao tocar nos botões", _vibrate, v =>
        {
            _vibrate = v;
            Store("cc.vibrate", v ? "1" : "0");
        }));
        panel.Children.Add(new Separator { Margin = new Thickness(0, 4) });
        panel.Children.Add(BuildLegend());
        // A vista 3D é um elemento do navegador e fica por cima de qualquer menu: enquanto o Ver está
        // aberto, ela some (e volta ao fechar). Menu com rolagem para caber em tela baixa (celular deitado).
        var scroll = new ScrollViewer { Content = panel, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        _displayPanel = panel;
        _displayScroll = scroll;
        RebuildShortcuts();
        var flyout = new Flyout { Content = scroll, Placement = PlacementMode.BottomEdgeAlignedRight };
        flyout.Opening += (_, _) => scroll.MaxHeight = Math.Max(180, Bounds.Height - 90);
        flyout.Opened += (_, _) => SetNativeHidden(true);
        flyout.Closed += (_, _) => SetNativeHidden(false);
        DisplayButton.Flyout = flyout;
    }

    private async Task OpenFromDeviceAsync()
    {
        try
        {
            // Seletor de arquivo nativo do navegador (funciona no Android e no PC)
            string? picked = await WebInterop.PickFileAsync();
            if (picked is null)
            {
                return;
            }

            int newline = picked.IndexOf('\n');
            LoadProgram(picked[..newline], picked[(newline + 1)..]);
        }
        catch (Exception ex)
        {
            SetStatus("Não foi possível abrir o arquivo: " + ex.Message);
        }
    }

    /// <summary>Edição no celular: editor de texto nativo em tela cheia, com o cursor na linha atual.</summary>
    // ───────────────────────── Funções do editor ─────────────────────────

    /// <summary>
    /// Menu "Funções": renumerar (início, incremento, todos os blocos ou só os que têm N),
    /// remover numeração e desfazer. Só listas e botões (sem digitação, que falha no Android).
    /// </summary>
    private void BuildToolsMenu()
    {
        static ComboBox Choice(int[] values, int selected) => new()
        {
            ItemsSource = values,
            SelectedItem = selected,
            MinWidth = 90,
        };

        int Read(string key, int fallback) =>
            int.TryParse(Stored(key), out int v) && v > 0 ? v : fallback;

        ComboBox start = Choice([1, 5, 10, 100, 1000], Read("cc.rn.start", 10));
        ComboBox increment = Choice([1, 2, 5, 10, 100], Read("cc.rn.step", 10));
        var all = new RadioButton { Content = "Todos os blocos (cria N onde falta)", GroupName = "rn", IsChecked = Stored("cc.rn.mode") != "existing" };
        var existing = new RadioButton { Content = "Só os blocos que já têm N", GroupName = "rn", IsChecked = Stored("cc.rn.mode") == "existing" };

        var renumber = new Button { Content = "Renumerar", Classes = { "bar", "primary" }, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center };
        var remove = new Button { Content = "Remover numeração", Classes = { "bar" }, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center };
        var insertSpaces = new Button { Content = "Espaçar código (N10 G01 X10)", Classes = { "bar" }, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center };
        var removeSpaces = new Button { Content = "Juntar código (N10G01X10)", Classes = { "bar" }, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center };
        var uppercase = new Button { Content = "Letras maiúsculas", Classes = { "bar" }, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center };

        Grid Row(string label, Control control)
        {
            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 2) };
            grid.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });
            Grid.SetColumn(control, 1);
            grid.Children.Add(control);
            return grid;
        }

        var renumPanel = new StackPanel { Spacing = 6, Margin = new Thickness(6), MinWidth = 260 };
        renumPanel.Children.Add(new TextBlock { Text = "Renumerar blocos (N)", FontWeight = FontWeight.Bold });
        renumPanel.Children.Add(Row("Começar em N", start));
        renumPanel.Children.Add(Row("Incremento", increment));
        renumPanel.Children.Add(all);
        renumPanel.Children.Add(existing);
        renumPanel.Children.Add(renumber);
        renumPanel.Children.Add(new Separator { Margin = new Thickness(0, 4) });
        renumPanel.Children.Add(remove);
        renumPanel.Children.Add(new TextBlock
        {
            Text = "P/Q do G70–G73, GOTO e M99 P acompanham a nova numeração. Dá para desfazer.",
            FontSize = 12,
            Opacity = 0.7,
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 260,
        });

        var formatPanel = new StackPanel { Spacing = 6, Margin = new Thickness(6), MinWidth = 260 };
        formatPanel.Children.Add(new TextBlock { Text = "Formatar o programa", FontWeight = FontWeight.Bold });
        formatPanel.Children.Add(insertSpaces);
        formatPanel.Children.Add(removeSpaces);
        formatPanel.Children.Add(uppercase);
        formatPanel.Children.Add(new TextBlock
        {
            Text = "Comentários e textos ficam como estão. Dá para desfazer.",
            FontSize = 12,
            Opacity = 0.7,
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 260,
        });

        var renumFlyout = new Flyout { Content = renumPanel, Placement = PlacementMode.TopEdgeAlignedLeft };
        var formatFlyout = new Flyout { Content = formatPanel, Placement = PlacementMode.TopEdgeAlignedRight };
        Hide3DWhileOpen(renumFlyout);
        Hide3DWhileOpen(formatFlyout);
        RenumberButton.Flyout = renumFlyout;
        FormatButton.Flyout = formatFlyout;
        UndoButton.Click += (_, _) => UndoEditor();
        BuildEditorToolbar(renumFlyout, formatFlyout); // CODE-EDITAR-01: barra no topo do Editar
        SetupScrollStrip();

        renumber.Click += (_, _) =>
        {
            int first = start.SelectedItem is int s ? s : 10;
            int step = increment.SelectedItem is int i ? i : 10;
            RenumberMode mode = existing.IsChecked == true ? RenumberMode.ExistingOnly : RenumberMode.AllBlocks;
            Store("cc.rn.start", first.ToString(System.Globalization.CultureInfo.InvariantCulture));
            Store("cc.rn.step", step.ToString(System.Globalization.CultureInfo.InvariantCulture));
            Store("cc.rn.mode", mode == RenumberMode.ExistingOnly ? "existing" : "all");
            renumFlyout.Hide();
            ApplyRenumber(new RenumberOptions(first, step, mode));
        };
        remove.Click += (_, _) =>
        {
            renumFlyout.Hide();
            ApplyRenumber(new RenumberOptions(Mode: RenumberMode.Remove));
        };
        insertSpaces.Click += (_, _) =>
        {
            formatFlyout.Hide();
            ApplyTextTool(text => NcTextTools.InsertSpaces(text, CurrentDialect), "Código espaçado", "O código já está espaçado.");
        };
        removeSpaces.Click += (_, _) =>
        {
            formatFlyout.Hide();
            ApplyTextTool(text => NcTextTools.RemoveSpaces(text, CurrentDialect), "Espaços removidos", "Não há espaços para remover.");
        };
        uppercase.Click += (_, _) =>
        {
            formatFlyout.Hide();
            ApplyTextTool(text => NcTextTools.ToUpperOutsideComments(text, CurrentDialect), "Convertido para maiúsculas", "O programa já está em maiúsculas.");
        };
    }

    /// <summary>Aplica a renumeração (ou remoção) ao programa inteiro, como uma única ação desfazível.</summary>
    private void ApplyRenumber(RenumberOptions options)
    {
        StopSimulation();
        Dialect dialect = CurrentDialect;
        string before = Editor.Text;
        int references = NcTextTools.ReferencedBlockNumbers(before, dialect).Count;
        string after;
        try
        {
            after = NcTextTools.RenumberBlocks(before, dialect, options);
        }
        catch (ArgumentException)
        {
            return;
        }

        if (after == before)
        {
            SetStatus(options.Mode == RenumberMode.Remove ? "O programa não tem numeração para remover." : "Nada mudou.");
            return;
        }

        int line = Editor.TextArea.Caret.Line;
        Editor.Document.Replace(0, Editor.Document.TextLength, after); // uma ação só no "Desfazer"
        GoToLine(Math.Min(line, Editor.Document.LineCount));

        _statusNote = options.Mode switch
        {
            RenumberMode.Remove when references > 0 =>
                $"Numeração removida; {references} bloco(s) ficaram com N por serem destino de P/Q, GOTO ou M99 P",
            RenumberMode.Remove => "Numeração removida",
            _ when references > 0 => $"Renumerado de N{options.Start} em {options.Increment}; {references} referência(s) atualizada(s)",
            _ => $"Renumerado de N{options.Start} em {options.Increment}",
        };
        _analysisTimer.Stop();
        Analyze(keepView: true);
        FollowCaret(); // LINHA-SIM-01
    }

    /// <summary>Aplica uma transformação de texto ao programa inteiro, como uma única ação desfazível.</summary>
    private void ApplyTextTool(Func<string, string> transform, string doneMessage, string unchangedMessage)
    {
        StopSimulation();
        string before = Editor.Text;
        string after = transform(before);
        if (after == before)
        {
            SetStatus(unchangedMessage);
            return;
        }

        int line = Editor.TextArea.Caret.Line;
        Editor.Document.Replace(0, Editor.Document.TextLength, after); // uma ação só no "Desfazer"
        GoToLine(Math.Min(line, Editor.Document.LineCount));
        _statusNote = doneMessage;
        _analysisTimer.Stop();
        Analyze(keepView: true);
        FollowCaret(); // LINHA-SIM-01
    }

    private async Task EditNativeAsync()
    {
        StopSimulation();
        string? edited = await WebInterop.EditTextAsync(Editor.Text, Editor.TextArea.Caret.Line, _fileName);
        if (edited is null || edited == Editor.Text)
        {
            return;
        }

        int line = Editor.TextArea.Caret.Line;
        Editor.Document.Text = edited.Replace("\r\n", "\n");
        _analysisTimer.Stop();
        Analyze(keepView: true);
        GoToLine(Math.Min(line, Editor.Document.LineCount));
        FollowCaret(); // o cursor pode não ter mudado de lugar
    }

    private void LoadProgram(string fileName, string text, string? libraryPath = null)
    {
        _loading = true;
        _camPartFrame = _pendingCamFrame;
        _pendingCamFrame = null;
        _fileName = fileName;
        _libraryPath = libraryPath;
        LoadMachiningSetup();
        _dirty = false;
        UpdateTitle();
        try
        {
            WebInterop.ProgramLoaded(fileName);
        }
        catch
        {
        }

        DialectCombo.SelectedIndex = DialectDetector.Detect(fileName, text) switch { Dialect.Siemens => 1, Dialect.Mcs => 2, _ => 0 }; // MCS-01: MCS pelo texto
        Editor.Document = new TextDocument(text);
        Editor.ScrollToHome();
        _loading = false;
        _analysisTimer.Stop();
        Analyze(keepView: false);
        // Programa novo: a simulação começa no início (peça inteira, ferramenta no ponto de partida)
        if (_stepEnds.Length > 0 && !_restoring)
        {
            StopSimulation();
            SetStep(0);
        }
    }

    // ───────────────────────── Análise ─────────────────────────

    private void ScheduleAnalysis()
    {
        if (_loading)
        {
            return;
        }

        _analysisTimer.Stop();
        _analysisTimer.Start();
    }

    /// <param name="keepStep">SIM-INICIO-01: setup ou comando mudou, o programa é o mesmo: a simulação fica no passo em que estava (pausada).</param>
    private void Analyze(bool keepView, bool keepStep = false)
    {
        int previousStep = _step;
        bool wasComplete = _step >= _stepEnds.Length;
        Dialect dialect = CurrentDialect;
        _colorizer.Dialect = dialect;

        try
        {
            // CODE-4EIXO-01: giro da mesa do CAM recém-gerado; senão, da linha "4O EIXO" do programa; senão, A/B girados com centro suposto no zero
            MachineSettings settings = SetupWithProgramTools.ApplyTo(MachineSettings.Default) with { StartUnknown = true };
            CncStudio.Core.Scene.RotaryPartFrame? frame = _camPartFrame ?? CncStudio.Core.Scene.RotaryProgramHeader.Read(Editor.Text);
            _analysis = ProgramAnalyzer.Analyze(Editor.Text, dialect, settings with { PartFrame = frame });
            if (frame is null && CncStudio.Core.Scene.RotaryProgramHeader.Supposed(_analysis.ToolPath) is { } guess)
            {
                _analysis = ProgramAnalyzer.Analyze(Editor.Text, dialect, settings with { PartFrame = guess });
                _analysis = _analysis with { Diagnostics = [.. _analysis.Diagnostics, CncStudio.Core.Scene.RotaryProgramHeader.SupposedWarning(_analysis.ToolPath)] };
            }
        }
        catch (Exception ex)
        {
            _analysis = null;
            SetStatus("Erro ao analisar: " + ex.Message);
            Backplot.SetPath(null, keepView);
            _diagnosticMarks.Update([]);
            _problemMarks.Update([]);
            UpdateProblemsButton();
            _stepEnds = [];
            _step = 0;
            Rebuild3D();
            return;
        }

        // WEB-02: o desenho 2D mostra o bruto que a simulação usa (o do programa, salvo "Outro bruto")
        Backplot.SetMachiningSetup(SimSetup);
        RefreshProgramToolsNote();

        StopSimulation();
        UpdateAxisViewButton();
        Backplot.SetPath(_analysis.ToolPath, keepView);
        _lineMotion.Update(_analysis.ToolPath);
        _lineMotion.ExecutingLine = 0;
        BuildSteps();
        if (keepStep && !wasComplete)
        {
            SetStep(previousStep);
        }

        ScheduleSave();
        _diagnosticMarks.Update(_analysis.Diagnostics);
        _problemMarks.Update(_analysis.Diagnostics);
        _problemIndex = -1;
        UpdateProblemsButton();
        bool lathe = _analysis.ToolPath.Machine == MachineKind.Lathe;
        UpdateViewButtons();
        Rebuild3D();
        Editor.TextArea.TextView.Redraw();
        UpdateTimeChip();
        if (StatsHost.IsVisible)
        {
            OpenStats(); // painel aberto acompanha a edição
        }

        ShowSummary();
    }

    /// <summary>Mensagem de uma ação (ex.: renumerar) mostrada junto do próximo resumo da análise.</summary>
    private string? _statusNote;

    private void ShowSummary()
    {
        if (_analysis is not { } a)
        {
            return;
        }

        string machine = a.ToolPath.Machine == MachineKind.Lathe ? "Torno" : "Fresa";
        string problems = a.ErrorCount + a.WarningCount == 0
            ? "sem problemas"
            : $"{a.ErrorCount} erro(s), {a.WarningCount} aviso(s)";
        string note = _statusNote is null ? "" : _statusNote + " · ";
        _statusNote = null;
        if (StockOverrideNote() is { } mismatch)
        {
            note = "⚠ " + mismatch + " · " + note;
        }

        SetStatus(note + $"{machine} · {a.BlockCount} blocos · {a.ToolPath.Moves.Count} movimentos · " +
                          $"tempo estimado {DurationFormat.Format(a.Statistics.TotalTime)} · {problems}");
    }

    /// <summary>Mensagem no rodapé da tela e também no rodapé do gráfico (que fica por cima do desenho).</summary>
    private void SetStatus(string text)
    {
        StatusText.Text = text;
        GraphStatusText.Text = text;
        UpdateCompactStatus();
    }

    /// <summary>No celular, com o gráfico na tela, o rodapé de baixo some: a informação está por cima do gráfico.</summary>
    private void UpdateStatusBar()
    {
        StatusBar.IsVisible = !(_narrow == true && _page is MobilePage.Simulate or MobilePage.Split);
    }

    // ───────────────────────── Editor ↔ gráfico ─────────────────────────

    /// <summary>Linha de estado do editor: "Ln 10, Col 1 · 36 linhas · FANUC".</summary>
    private void UpdateEditorStatus()
    {
        if (Editor.Document is null)
        {
            return;
        }

        var caret = Editor.TextArea.Caret;
        string dialect = DialectCombo.SelectedIndex switch { 1 => "SIEMENS", 2 => "MCS", _ => "FANUC" };
        EditorStatusText.Text = $"Ln {caret.Line}, Col {caret.Column} · {Editor.Document.LineCount} linha(s) · {dialect}";
        UpdateEditorPosition(); // CODE-EDITAR-01
    }

    private void OnCaretMoved()
    {
        UpdateEditorStatus();
        if (!_loading)
        {
            ScheduleSave();
        }

        int line = Editor.TextArea.Caret.Line;
        Backplot.HighlightLine(line);
        FollowCaret();
    }

    /// <summary>
    /// LINHA-SIM-01: a simulação (2D e 3D) acompanha a linha do cursor, mesmo sem play: vai ao fim da linha
    /// (ciclo: último passe; linha sem movimento: passo anterior). Com play rodando, continua dali.
    /// O passo só rola o editor (não mexe no cursor), então não há laço editor ↔ passo.
    /// </summary>
    private void FollowCaret()
    {
        // Carregando/restaurando: vale o passo guardado. Análise pendente (digitando): segue depois dela.
        if (_loading || _restoring || _analysis is null || _stepEnds.Length == 0 || _analysisTimer.IsEnabled)
        {
            return;
        }

        int target = LineStep.StepsForLine(_stepLines, Editor.TextArea.Caret.Line);
        if (target == _step)
        {
            return;
        }

        bool playing = _playing;
        if (playing && target >= _stepEnds.Length)
        {
            StopSimulation(); // foi ao fim: não há o que tocar
        }

        SetStep(target);
        if (_playing)
        {
            ResetPlayClock();
        }

        SyncSlider();
    }

    private void GoToLine(int line)
    {
        if (line < 1 || line > Editor.Document.LineCount)
        {
            return;
        }

        DocumentLine docLine = Editor.Document.GetLineByNumber(line);
        Editor.TextArea.Caret.Line = line;
        Editor.TextArea.Caret.Column = 1;
        Editor.ScrollToLine(line);
        _lineMotion.ExecutingLine = line;
        Editor.TextArea.TextView.InvalidateLayer(KnownLayer.Background);
        Backplot.HighlightLine(line);

        // No celular o editor está escondido: mostra a linha tocada no rodapé
        string text = Editor.Document.GetText(docLine).Trim();
        SetStatus($"Linha {line}: {text}");
    }

    // ───────────────────────── Simulação linha a linha ─────────────────────────

    /// <summary>
    /// Monta os passos da simulação: um passo por linha do programa que gera movimento.
    /// Ciclos (G71, G72, G74, G75, G76, G81–G83, CYCLE95…) geram muitos movimentos numa linha só:
    /// esses são divididos por penetração — cada passe = rápidos de posicionamento + cortes.
    /// </summary>
    private void BuildSteps()
    {
        var ends = new List<int>();
        var passes = new List<int>();
        var counts = new List<int>();
        IReadOnlyList<CncStudio.Core.Trajectory.Move> moves = _analysis?.ToolPath.Moves ?? [];

        int lineStart = 0;
        for (int i = 0; i < moves.Count; i++)
        {
            bool lastOfLine = i == moves.Count - 1 || moves[i + 1].LineNumber != moves[i].LineNumber;
            if (!lastOfLine)
            {
                continue;
            }

            // Fronteiras de passe dentro da linha: um rápido logo depois de um corte começa outro passe
            int firstStep = ends.Count;
            for (int k = lineStart; k < i; k++)
            {
                if (!moves[k].IsRapid && moves[k + 1].IsRapid)
                {
                    ends.Add(k + 1);
                }
            }

            ends.Add(i + 1);
            int total = ends.Count - firstStep;
            for (int n = 1; n <= total; n++)
            {
                passes.Add(n);
                counts.Add(total);
            }

            lineStart = i + 1;
        }

        _stepEnds = ends.ToArray();
        _stepLines = ends.Select(end => moves[end - 1].LineNumber).ToArray(); // LINHA-SIM-01
        _stepPass = passes.ToArray();
        _stepPassCount = counts.ToArray();
        _step = _stepEnds.Length;

        // Distância acumulada (para "percorrido / total") e marcas de troca de ferramenta
        _cumLength = new double[moves.Count + 1];
        for (int i = 0; i < moves.Count; i++)
        {
            _cumLength[i + 1] = _cumLength[i] + moves[i].Length;
        }

        // SIM-FLUIDO-01: relógio pelo tempo de máquina; as marcas das trocas ficam no instante delas
        _timing = _analysis is { } timed ? MoveTiming.Build(timed.ToolPath, timed.Statistics.RapidRate) : null;
        ToolMarks.SetMarks(_analysis?.ToolPath.ToolChanges ?? [], change => ToolChangeFraction(change.MoveIndex));
        SyncSlider();
        UpdateEditorPosition(); // as trocas de ferramenta mudaram com a nova análise
        UpdateScrollMarks();
        ShowSimPosition();
    }

    /// <summary>Vai para o passo pedido (0 = início, Length = trajetória completa).</summary>
    private void SetStep(int step)
    {
        _step = Math.Clamp(step, 0, _stepEnds.Length);
        Backplot.ClearPartial();
        OnStepChanged3D();
        if (_step >= _stepEnds.Length)
        {
            Backplot.VisibleMoves = null;
            _lineMotion.ExecutingLine = 0;
            Editor.TextArea.TextView.InvalidateLayer(KnownLayer.Background);
            ShowSummary();
            ShowSimPosition();
            return;
        }

        int visible = _step == 0 ? 0 : _stepEnds[_step - 1];
        Backplot.VisibleMoves = visible;

        if (_step > 0 && _analysis is { } a)
        {
            int line = a.ToolPath.Moves[visible - 1].LineNumber;
            _lineMotion.ExecutingLine = line;
            Editor.ScrollToLine(line);
            Editor.TextArea.TextView.InvalidateLayer(KnownLayer.Background);
            if (line >= 1 && line <= Editor.Document.LineCount)
            {
                string pass = _stepPassCount[_step - 1] > 1 ? $" · passe {_stepPass[_step - 1]} de {_stepPassCount[_step - 1]}" : "";
                SetStatus($"Linha {line}{pass}: {Editor.Document.GetText(Editor.Document.GetLineByNumber(line)).Trim()}");
            }

            // Como na máquina: chegou numa linha com erro, a execução para com alarme
            if (ErrorBetween(_step == 1 ? 1 : a.ToolPath.Moves[_stepEnds[_step - 2] - 1].LineNumber + 1, line) is { } alarm)
            {
                StopSimulation();
                SetStatus($"Alarme na linha {alarm.LineNumber}: {alarm.Message}");
            }
        }
        else
        {
            _lineMotion.ExecutingLine = 0;
            Editor.TextArea.TextView.InvalidateLayer(KnownLayer.Background);
            SetStatus("Início do programa");
        }

        ShowSimPosition();
    }

    /// <summary>Primeiro erro entre duas linhas (inclusive): as linhas sem movimento também contam.</summary>
    private ParseDiagnostic? ErrorBetween(int fromLine, int toLine) =>
        _analysis?.Diagnostics.FirstOrDefault(d =>
            d.Severity == DiagnosticSeverity.Error && d.LineNumber >= fromLine && d.LineNumber <= toLine);

    // ───────────────────────── Erros e avisos ─────────────────────────

    private void UpdateProblemsButton()
    {
        int errors = _analysis?.ErrorCount ?? 0;
        int warnings = _analysis?.WarningCount ?? 0;
        int infos = _analysis?.InfoCount ?? 0; // AVISOS-01: G28/G30 só informam
        ProblemsButton.IsVisible = errors + warnings + infos > 0 && !_editorCollapsed;
        ProblemsButton.Classes.Set("warnings", errors == 0 && warnings > 0);
        ProblemsButton.Classes.Set("infos", errors + warnings == 0);
        ProblemsButton.Content = errors > 0
            ? (errors == 1 ? "1 erro" : $"{errors} erros")
            : warnings > 0
                ? (warnings == 1 ? "1 aviso" : $"{warnings} avisos")
                : (infos == 1 ? "1 informação" : $"{infos} informações");
        Editor.TextArea.TextView.InvalidateLayer(KnownLayer.Selection);
    }

    private readonly TextBlock _problemTitle = new() { FontWeight = FontWeight.Bold, FontSize = 15 };
    private readonly TextBlock _problemMessage = new() { TextWrapping = TextWrapping.Wrap, FontSize = 14 };
    private readonly TextBlock _problemAdvice = new() { TextWrapping = TextWrapping.Wrap, FontSize = 13, Opacity = 0.85 };
    private readonly TextBlock _problemLine = new() { TextWrapping = TextWrapping.Wrap, FontFamily = new FontFamily("avares://CncStudio.Web/Assets/Fonts#DejaVu Sans Mono"), FontSize = 12, Opacity = 0.75 };

    private static readonly IBrush InfoBrush = new SolidColorBrush(Color.Parse("#79C0FF"));

    private List<ParseDiagnostic> OrderedProblems() =>
        _analysis is { } a
            ? [.. a.Diagnostics.OrderBy(d => SeverityOrder(d.Severity)).ThenBy(d => d.LineNumber)]
            : [];

    // AVISOS-01: erros primeiro, depois avisos, por último o que só informa
    private static int SeverityOrder(DiagnosticSeverity severity) => severity switch
    {
        DiagnosticSeverity.Error => 0,
        DiagnosticSeverity.Warning => 1,
        _ => 2,
    };

    /// <summary>Cartão do botão "N avisos/erros": o que é, em qual linha e como corrigir, com Anterior e Próximo.</summary>
    private void BuildProblemsCard()
    {
        var previous = new Button { Content = "‹ Anterior", Classes = { "bar" }, MinWidth = 96 };
        var next = new Button { Content = "Próximo ›", Classes = { "bar" }, MinWidth = 96 };
        previous.Click += (_, _) => StepProblem(-1);
        next.Click += (_, _) => StepProblem(1);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { previous, next } };
        var panel = new StackPanel
        {
            Spacing = 8,
            MaxWidth = 340,
            Children = { _problemTitle, _problemMessage, _problemLine, new TextBlock { Text = "Como corrigir", FontWeight = FontWeight.SemiBold, FontSize = 12, Opacity = 0.7 }, _problemAdvice, buttons },
        };
        var flyout = new Flyout { Content = panel, Placement = PlacementMode.BottomEdgeAlignedRight };
        ProblemsButton.Flyout = flyout;
    }

    /// <summary>Toque no botão: vai ao primeiro problema (ou ao seguinte se já estava em um) e mostra o cartão.</summary>
    private void OpenProblemsCard() => StepProblem(1);

    /// <summary>WEB-MARCAS-01: toque no ícone da margem abre o cartão naquele problema.</summary>
    private void OpenProblemAt(ParseDiagnostic target)
    {
        int index = OrderedProblems().FindIndex(d => d == target);
        if (index < 0)
        {
            return;
        }

        _problemIndex = index - 1;
        StepProblem(1);
        ProblemsButton.Flyout?.ShowAt(ProblemsButton);
    }

    private void StepProblem(int direction)
    {
        List<ParseDiagnostic> ordered = OrderedProblems();
        if (ordered.Count == 0)
        {
            ProblemsButton.Flyout?.Hide();
            return;
        }

        _problemIndex = ((_problemIndex + direction) % ordered.Count + ordered.Count) % ordered.Count;
        ParseDiagnostic d = ordered[_problemIndex];
        ShowPage(graph: false);
        GoToLine(d.LineNumber);
        string kind = d.Severity switch { DiagnosticSeverity.Error => "Erro", DiagnosticSeverity.Info => "Informação", _ => "Aviso" };
        _problemTitle.Text = $"{kind} {_problemIndex + 1} de {ordered.Count} · linha {d.LineNumber}";
        _problemTitle.Foreground = d.Severity switch { DiagnosticSeverity.Error => Brushes.IndianRed, DiagnosticSeverity.Info => InfoBrush, _ => Brushes.Goldenrod };
        _problemMessage.Text = d.Message;
        _problemLine.Text = LineText(d.LineNumber);
        _problemAdvice.Text = DiagnosticAdvice.For(d.Message, d.Severity);
        SetStatus($"{kind} {_problemIndex + 1}/{ordered.Count} · linha {d.LineNumber}: {d.Message}");
    }

    private string LineText(int lineNumber)
    {
        if (lineNumber < 1 || lineNumber > Editor.Document.LineCount)
        {
            return "";
        }

        var line = Editor.Document.GetLineByNumber(lineNumber);
        string text = Editor.Document.GetText(line.Offset, line.Length).Trim();
        return text.Length > 80 ? text[..80] + "…" : text;
    }

    // O navegador roda em modo invariante (sem "pt-BR"): vírgula decimal pela cultura invariante copiada
    private static readonly System.Globalization.CultureInfo PtCulture = MakePtCulture();

    private static System.Globalization.CultureInfo MakePtCulture()
    {
        var culture = (System.Globalization.CultureInfo)System.Globalization.CultureInfo.InvariantCulture.Clone();
        culture.NumberFormat.NumberDecimalSeparator = ",";
        return culture;
    }

    private double[] _cumLength = [0];

    private void SyncSlider()
    {
        _syncingSlider = true;
        SimSlider.Maximum = Math.Max(0.001, TotalTime); // SIM-FLUIDO-01: segundos de máquina
        SimSlider.Value = Math.Min(CurrentTime, SimSlider.Maximum);
        _syncingSlider = false;
        RefreshFloatingBar();
    }

    /// <summary>
    /// Linha de informações do ponto atual: posição, ferramenta, G, linha, passo, distância
    /// percorrida / total e avanço.
    /// </summary>
    private void ShowSimPosition()
    {
        RefreshControlPanel();
        SyncSlider();
        if (_stepEnds.Length == 0 || _analysis is not { } analysis)
        {
            SimPositionText.Text = "Sem movimentos";
            _simCompact = "";
            UpdateCompactStatus();
            return;
        }

        var culture = PtCulture;
        var moves = analysis.ToolPath.Moves;
        bool complete = _step >= _stepEnds.Length;
        int visible = complete ? moves.Count : _step == 0 ? 0 : _stepEnds[_step - 1];
        double total = analysis.ToolPath.TotalLength;
        string distance = $"{CncStudio.Core.Trajectory.PathMarks.FormatDistance(_cumLength[visible], culture)} / {CncStudio.Core.Trajectory.PathMarks.FormatDistance(total, culture)}";
        string step = complete
            ? $"Completo · {_stepEnds.Length} passos"
            : _step > 0 && _stepPassCount[_step - 1] > 1
                ? $"Passo {_step}/{_stepEnds.Length} · passe {_stepPass[_step - 1]}/{_stepPassCount[_step - 1]}"
                : $"Passo {_step}/{_stepEnds.Length}";
        if (visible == 0)
        {
            SimPositionText.Text = $"{step} · {distance}";
            _simCompact = "";
        }
        else
        {
            CncStudio.Core.Trajectory.Move m = moves[visible - 1];
            string x = (analysis.ToolPath.Machine == MachineKind.Lathe ? m.End.X * 2 : m.End.X).ToString("0.###", culture);
            string pos = analysis.ToolPath.Machine == MachineKind.Lathe
                ? $"X{x} Z{m.End.Z.ToString("0.###", culture)}"
                : $"X{x} Y{m.End.Y.ToString("0.###", culture)} Z{m.End.Z.ToString("0.###", culture)}";
            string g = m.Motion switch
            {
                CncStudio.Core.Trajectory.MotionMode.Rapid => "G00",
                CncStudio.Core.Trajectory.MotionMode.Linear => "G01",
                CncStudio.Core.Trajectory.MotionMode.ClockwiseArc => "G02",
                CncStudio.Core.Trajectory.MotionMode.CounterClockwiseArc => "G03",
                _ => "",
            };
            string tool = m.Tool != 0 ? $" · T{m.Tool}" : "";
            string feed = m.IsRapid ? "" : $" · F{m.Feed.ToString("0.###", culture)}";
            SimPositionText.Text = $"{pos}{tool} · {g} · L{m.LineNumber}{feed} · {step} · {distance}";
            _simCompact = $"{pos}{tool} · {g}";
        }

        SimPositionText.Text += Progress3D();
        UpdateCompactStatus();
    }

    /// <summary>
    /// Comandos da simulação, iguais para os botões do rodapé e para a barra flutuante do 3D.
    /// Sem licença nem teste, reproduzir e passo a passo ficam travados.
    /// </summary>
    private async Task SimCommandAsync(string command, double value)
    {
        if (command.StartsWith("tool:", StringComparison.Ordinal))
        {
            await GraphToolAsync(command[5..]); // WEB-GRAFICO-02: botões soltos do 3D
            return;
        }

        switch (command)
        {
            // WEB-SIM-BARRA-01: a barra do 3D pede os mesmos menus da barra do 2D
            case "visual":
                ShowBarFlyout(VisualButton.Flyout);
                return;
            case "edge" or "collapse":
                SyncBarFrom3D(command, value);
                return;
            case "speed":
                ShowBarFlyout(SpeedButton.Flyout);
                return;
            case "rapids":
                ShowBarFlyout(RapidsButton.Flyout);
                return;
            case "slower" or "faster":
                ChangeSpeed(command == "faster");
                return;
            case "cycle": // barra compacta: um toque troca a velocidade; no máximo volta à mais lenta
                if (_speedFactor >= SpeedPresets[^1]) { SpeedSlider.Value = 0; } else { ChangeSpeed(true); }
                return;
            case "seek": // SIM-FLUIDO-01: arrastando a barra do 3D (valor em ms de máquina)
                DiagKind("barra");
                SeekPreview(value / 1000);
                return;
            case "seekend":
                SeekCommit(value / 1000);
                return;
        }

        if (!await EnsureSimAccessAsync())
        {
            return;
        }

        switch (command)
        {
            case "start": DiagKind("inicio"); StopSimulation(); SetStep(0); break;
            case "back": DiagKind("voltar"); StopSimulation(); SetStep(Math.Min(_step, _stepEnds.Length) - 1); break;
            case "step": DiagKind("avancar"); StopSimulation(); SetStep(_step >= _stepEnds.Length ? 1 : _step + 1); break;
            case "end": DiagKind("fim"); StopSimulation(); SetStep(_stepEnds.Length); break;
            case "play": DiagKind("play"); TogglePlay(); break;
        }
    }

    /// <summary>Manda o estado da simulação para a barra flutuante do 3D.</summary>
    private void RefreshFloatingBar()
    {
        // SIM-FLUIDO-01: barra pelo tempo de máquina (ms) e "tempo / total"
        _scene3DView?.UpdateSimBar(_playing, (int)Math.Round(CurrentTime * 1000), (int)Math.Round(TotalTime * 1000), SpeedLabel, TimeCountText);
        SimCountText.Text = TimeCountText;
        if (_playing)
        {
            _syncingSlider = true;
            SimSlider.Value = Math.Min(CurrentTime, SimSlider.Maximum);
            _syncingSlider = false;
        }
    }

    // Velocidade num menu (menos poluição na faixa de baixo); controles criados aqui porque
    // nomes de x:Name dentro de um Flyout não são encontrados pelo código gerado.
    // SIM-FLUIDO-01: posição na lista de velocidades (1× a 100× o tempo real)
    private Slider SpeedSlider = new() { Minimum = 0, Maximum = 6, Value = 3, Width = 150, TickFrequency = 1, IsSnapToTickEnabled = true, VerticalAlignment = VerticalAlignment.Center };
    private TextBlock SpeedText = new() { Text = "10×", VerticalAlignment = VerticalAlignment.Center, FontSize = 13, MinWidth = 40, Margin = new Thickness(4, 0, 0, 0) };
    private Button SpeedDownButton = new() { Content = "−", MinWidth = 44, MinHeight = 44 };
    private Button SpeedUpButton = new() { Content = "+", MinWidth = 44, MinHeight = 44 };

    /// <summary>
    /// O 3D é um elemento do navegador e fica por cima de tudo que o Avalonia desenha: sem isso o menu aparece cortado.
    /// Enquanto um menu está aberto o 3D some; ao fechar, volta.
    /// </summary>
    private void Hide3DWhileOpen(Avalonia.Controls.Primitives.FlyoutBase flyout)
    {
        flyout.Opened += (_, _) => SetNativeHidden(true);
        flyout.Closed += (_, _) => SetNativeHidden(false);
    }

    private void BuildSpeedFlyout()
    {
        ToolTip.SetTip(SpeedSlider, "Velocidade (vezes o tempo real da máquina)");
        ToolTip.SetTip(SpeedDownButton, "Mais devagar");
        ToolTip.SetTip(SpeedUpButton, "Mais rápido");
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Margin = new Thickness(2) };
        row.Children.Add(SpeedDownButton);
        row.Children.Add(SpeedSlider);
        row.Children.Add(SpeedUpButton);
        row.Children.Add(SpeedText);
        // O 3D (elemento do navegador) ficaria por cima do menu: some enquanto o menu está aberto
        var flyout = new Flyout { Content = row, Placement = PlacementMode.TopEdgeAlignedRight };
        flyout.Opened += (_, _) => SetNativeHidden(true);
        flyout.Closed += (_, _) => SetNativeHidden(false);
        SpeedButton.Flyout = flyout;
    }

    private bool _syncingSlider;

    private void UpdateSpeed()
    {
        _speedFactor = SpeedPresets[Math.Clamp((int)Math.Round(SpeedSlider.Value), 0, SpeedPresets.Length - 1)];
        SpeedText.Text = SpeedLabel;
        SpeedButton.Content = SpeedLabel;
        RefreshFloatingBar();
    }

    private void SetMillView(MillView view)
    {
        IsoViewButton.IsChecked = view == MillView.Iso;
        TopViewButton.IsChecked = view == MillView.Top;
        FrontViewButton.IsChecked = view == MillView.Front;
        AxisViewButton.IsChecked = view == MillView.Axis;
        _millViewChoice = view;
        UpdateBackplotView();
        if (view != MillView.Axis)
        {
            SetSceneView(view switch { MillView.Top => SceneView.Top, MillView.Front => SceneView.Front, MillView.Side => SceneView.Side, _ => SceneView.Isometric });
        }

        UpdateGraphTools();
    }

    // ───────────────────────── Layout PC / celular ─────────────────────────

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        UpdateKeyboardSize();
        // WEB-GRAFICO-01: celular deitado (tela baixa e toque) vira uma aba por vez, como em pé, mesmo com a tela larga
        // Tela baixa e em pé = teclado do celular aberto: não é deitado (antes trocava o layout e escondia o campo)
        bool landscape = _touch && e.NewSize.Height < CompactHeight && e.NewSize.Width > e.NewSize.Height;
        ApplyLandscape(landscape);
        ApplyCompact(e.NewSize.Height < CompactHeight);
        bool narrow = e.NewSize.Width < NarrowWidth || landscape;
        _width = e.NewSize.Width;
        if (narrow == _narrow)
        {
            ApplyPageSwitchPlace();
            UpdateGraphTools(); // a altura do gráfico decide coluna ou linha das vistas soltas
            return;
        }

        _narrow = narrow;
        Editor.WordWrap = WrapWanted;
        GraphHeader.Classes.Set("tight", narrow);
        SimBar.Classes.Set("tight", narrow);
        VisualLabel.IsVisible = false; // WEB-SIM-BARRA-01: na barra suspensa só o olho
        HeaderPages.IsVisible = narrow && _compact == true && !_landscape;
        ApplyPageSwitchPlace();
        ApplyHeaderLayout();
        UpdateStatusBar();

        // WEB-CEL-02: celular e PC com as mesmas abas; o que muda é só a disposição (ShowPage)
        CollapseEditorButton.IsVisible = false; // a aba Simular faz o papel da seta de recolher
        if (_editorCollapsed)
        {
            SetEditorCollapsed(false);
        }

        EditorActions.IsVisible = false; // CODE-EDITAR-01: a barra do topo tem Renumerar, Formatar e Desfazer
        ApplyScrollStrip(narrow);
        MoveDisplayPanel(toPage: true);
        UpdateShortcutBar();
        UpdateGraphTools();
        if (!_pageRestored)
        {
            _pageRestored = true;
            _page = Stored("cc.view") switch
            {
                "edit" => MobilePage.Edit,
                "sim" => MobilePage.Simulate,
                "split" => MobilePage.Split,
                _ => narrow ? MobilePage.Edit : MobilePage.Split,
            };
        }

        ShowPage(_page);
    }

    private bool _pageRestored;
    private double _width = 1280;

    /// <summary>
    /// WEB-CEL-02: as abas ficam numa linha própria no celular em pé e no cabeçalho do PC (largura que sobra
    /// entre a marca e o Módulos). Deitado ficam na coluna da esquerda; com o teclado aberto, Código/Gráfico no topo.
    /// </summary>
    private void ApplyPageSwitchPlace()
    {
        bool narrow = _narrow == true;
        PageSwitch.IsVisible = !_landscape && !(narrow && _compact == true);
        if (narrow)
        {
            Grid.SetRow(PageSwitch, 1);
            PageSwitch.HorizontalAlignment = HorizontalAlignment.Stretch;
            PageSwitch.VerticalAlignment = VerticalAlignment.Top;
            PageSwitch.Width = double.NaN;
            PageSwitch.Margin = new Thickness(8, 6, 8, 0);
            PageSwitch.ZIndex = 0;
        }
        else
        {
            Grid.SetRow(PageSwitch, 0);
            PageSwitch.HorizontalAlignment = HorizontalAlignment.Center;
            PageSwitch.VerticalAlignment = VerticalAlignment.Center;
            PageSwitch.Width = Math.Clamp(_width - 460, 300, 660); // DNC-01: 6 abas
            PageSwitch.Margin = new Thickness(0, 0, 40, 2);
            PageSwitch.ZIndex = 3;
        }
    }

    /// <summary>
    /// Tela baixa (celular deitado): botões Código/Gráfico sobem para o cabeçalho, os botões da vista
    /// flutuam sobre o gráfico e a linha da legenda some — o gráfico fica com quase toda a altura.
    /// </summary>
    private void ApplyCompact(bool compact)
    {
        if (compact == _compact)
        {
            return;
        }

        _compact = compact;
        bool narrow = _narrow == true;
        ApplyPageSwitchPlace();
        HeaderPages.IsVisible = narrow && compact && !_landscape;
        UpdateWorkspaceMargin();
        ApplyHeaderLayout();
    }

    /// <summary>
    /// Cabeçalho: uma linha só. Marca com a versão embaixo à esquerda e as ações à direita; celular em pé usa
    /// botões mais justos para caber; deitado, só o símbolo (e a versão) para sobrar altura.
    /// </summary>
    private void ApplyHeaderLayout()
    {
        bool narrow = _narrow == true;
        bool compact = _compact == true;
        bool phonePortrait = narrow && !compact;

        HeaderActions.HorizontalAlignment = HorizontalAlignment.Right;
        HeaderActions.Spacing = phonePortrait ? 4 : 6;
        BrandText.FontSize = phonePortrait ? 16 : 19;
        BrandSymbol.Height = phonePortrait ? 26 : 30;
        VersionText.FontSize = phonePortrait ? 9.5 : 11;
        double buttonWidth = phonePortrait ? 38 : 44;
        OpenButton.MinWidth = buttonWidth;
        ExamplesButton.MinWidth = buttonWidth;
        ExamplesButton.Padding = phonePortrait ? new Thickness(6, 6) : new Thickness(12, 6);
        OpenButton.Padding = phonePortrait ? new Thickness(6, 2) : new Thickness(12, 2); // ícone + "Abrir" embaixo (WEB-UI-01)
        BrandText.IsVisible = !(narrow && compact); // deitado no celular: só o símbolo
        // WEB-GRAFICO-01: no celular Abrir e o menu de arquivos ficam na aba Arquivo, e o Ver na aba Configurações
        // WEB-CEL-02: também no PC Abrir e o menu de arquivos ficam na aba Arquivo, e o Ver na aba Config.
        OpenButton.IsVisible = false;
        ExamplesButton.IsVisible = false;
        DisplayButton.IsVisible = false;
        HeaderGrid.Margin = compact ? new Thickness(10, 5) : phonePortrait ? new Thickness(10, 6) : new Thickness(12, 10);
    }

    /// <summary>Abas (WEB-GRAFICO-01; WEB-CEL-02: Dividida e as mesmas abas no PC).</summary>
    private enum MobilePage
    {
        File,
        Edit,
        Split,
        Simulate,
        Settings,
        Machine,
    }

    private MobilePage _page = MobilePage.Edit;

    /// <summary>Pedido de mostrar o código ou o gráfico: na aba Dividida os dois já estão na tela.</summary>
    private void ShowPage(bool graph)
    {
        if (_page == MobilePage.Split && !_landscape)
        {
            ShowPage(MobilePage.Split);
            return;
        }

        ShowPage(graph ? MobilePage.Simulate : MobilePage.Edit);
    }

    private void ShowPage(MobilePage page)
    {
        _page = page;
        string? view = page switch { MobilePage.Edit => "edit", MobilePage.Split => "split", MobilePage.Simulate => "sim", _ => null };
        if (view is not null && _pageRestored)
        {
            Store("cc.view", view); // WEB-CEL-02: a última tela escolhida volta na próxima abertura
        }

        // Deitado não há Dividida: mostra a simulação (a coluna da esquerda não tem essa aba)
        bool graphOnly = page == MobilePage.Simulate || (page == MobilePage.Split && _landscape);
        FilePageButton.IsChecked = page == MobilePage.File;
        CodePageButton.IsChecked = page == MobilePage.Edit;
        SplitPageButton.IsChecked = page == MobilePage.Split;
        GraphPageButton.IsChecked = page == MobilePage.Simulate;
        SettingsPageButton.IsChecked = page == MobilePage.Settings;
        MachinePageButton.IsChecked = page == MobilePage.Machine;
        RailMachineButton.IsChecked = page == MobilePage.Machine;
        HeaderCodeButton.IsChecked = page == MobilePage.Edit;
        HeaderGraphButton.IsChecked = graphOnly;
        RailFileButton.IsChecked = page == MobilePage.File;
        RailCodeButton.IsChecked = page == MobilePage.Edit;
        RailGraphButton.IsChecked = graphOnly;
        RailSettingsButton.IsChecked = page == MobilePage.Settings;
        HeaderBar.IsVisible = !(_landscape && graphOnly); // deitado no Simular: o 3D fica com a altura toda
        UpdateStatusBar();
        if (_narrow is null)
        {
            return;
        }

        bool split = page == MobilePage.Split && !_landscape;
        bool stacked = split && _narrow == true; // celular em pé: código em cima, simulação embaixo
        // DNC-01: no PC a aba Máquina fica à direita do código (mostra a linha que está saindo); no celular, tela inteira
        bool machine = page == MobilePage.Machine;
        bool machineBeside = machine && _narrow != true && !_landscape;
        MachinePage.IsVisible = machine;
        Grid.SetColumn(MachinePage, machineBeside ? 2 : 0);
        Grid.SetColumnSpan(MachinePage, machineBeside ? 1 : 3);
        Grid.SetRow(MachinePage, 0);
        Grid.SetRowSpan(MachinePage, 3);
        if (machine)
        {
            EnsureMachinePage();
        }

        EditorHost.IsVisible = page == MobilePage.Edit || split || machineBeside;
        GraphHost.IsVisible = graphOnly || split;
        FilePage.IsVisible = page == MobilePage.File;
        SettingsPage.IsVisible = page == MobilePage.Settings;
        Splitter.IsVisible = split;
        Grid.SetColumnSpan(FilePage, 3);
        Grid.SetColumnSpan(SettingsPage, 3);
        Grid.SetRowSpan(FilePage, 3);
        Grid.SetRowSpan(SettingsPage, 3);
        if (stacked)
        {
            Workspace.ColumnDefinitions = new ColumnDefinitions("*,0,0");
            Workspace.RowDefinitions = new RowDefinitions("*,6,*");
            Splitter.ResizeDirection = GridResizeDirection.Rows;
            Grid.SetColumn(EditorHost, 0);
            Grid.SetColumn(Splitter, 0);
            Grid.SetColumn(GraphHost, 0);
            Grid.SetRow(Splitter, 1);
            Grid.SetRow(GraphHost, 2);
        }
        else
        {
            Workspace.ColumnDefinitions = new ColumnDefinitions(split ? "*,6,*" : machineBeside ? "5*,6,6*" : "*,0,0");
            Workspace.RowDefinitions = new RowDefinitions("*");
            Splitter.ResizeDirection = GridResizeDirection.Columns;
            Grid.SetColumn(EditorHost, 0);
            Grid.SetColumn(Splitter, 1);
            Grid.SetColumn(GraphHost, split ? 2 : 0);
            Grid.SetRow(Splitter, 0);
            Grid.SetRow(GraphHost, 0);
        }

        Dispatcher.UIThread.Post(Fit3DOr2D, DispatcherPriority.Background);
    }

    // ───────────────────────── Celular deitado (WEB-GRAFICO-01) ─────────────────────────

    private bool _landscape;
    private readonly Dictionary<Control, Thickness> _railBaseMargins = [];

    private void UpdateWorkspaceMargin() =>
        Workspace.Margin = new Thickness(_landscape ? 64 : 0, _compact == true ? 2 : 6, 0, 0);

    /// <summary>
    /// Celular deitado: abas e Início numa coluna à esquerda, botões do gráfico numa coluna à direita,
    /// a barra da simulação embaixo (fora do 3D), sem textos de posição (o painel mostra) nem rodapé.
    /// </summary>
    private void ApplyLandscape(bool landscape)
    {
        if (landscape == _landscape)
        {
            return;
        }

        _landscape = landscape;
        SideRail.IsVisible = landscape;
        foreach (Control c in new Control[] { HeaderBar, PageSwitch, StatsHost, CompareHost, LibraryHost, StatusBar })
        {
            if (!_railBaseMargins.TryGetValue(c, out Thickness m))
            {
                _railBaseMargins[c] = m = c.Margin;
            }

            c.Margin = landscape ? new Thickness(m.Left + 64, m.Top, m.Right, m.Bottom) : m;
        }

        UpdateWorkspaceMargin();
        HeaderBar.IsVisible = !(landscape && _page == MobilePage.Simulate);
        HeaderPages.IsVisible = _narrow == true && _compact == true && !landscape;

        // Barra do gráfico: em coluna à direita do 3D
        GraphHost.ColumnDefinitions = new ColumnDefinitions(landscape ? "*,Auto" : "*");
        Grid.SetRowSpan(GraphHeaderScroll, landscape ? 4 : 1);
        Grid.SetColumn(GraphHeaderScroll, landscape ? 1 : 0);
        GraphHeaderScroll.VerticalScrollBarVisibility = landscape ? ScrollBarVisibility.Hidden : ScrollBarVisibility.Disabled;
        GraphHeader.ColumnDefinitions = new ColumnDefinitions(landscape ? "Auto" : "Auto,Auto,*,Auto");
        GraphHeader.RowDefinitions = landscape ? new RowDefinitions("Auto,Auto,*,Auto") : [];
        Control[] parts = [ModeSegHost, MillViews, LatheLabel, GraphTools];
        for (int i = 0; i < parts.Length; i++)
        {
            Grid.SetRow(parts[i], landscape ? i : 0);
            Grid.SetColumn(parts[i], landscape ? 0 : i);
        }

        Orientation orientation = landscape ? Orientation.Vertical : Orientation.Horizontal;
        ModeSeg.Orientation = orientation;
        MillViews.Orientation = orientation;
        GraphTools.Orientation = orientation;
        MillViews.Margin = landscape ? new Thickness(0, 8, 0, 0) : new Thickness(6, 0, 0, 0);
        GraphTools.VerticalAlignment = landscape ? VerticalAlignment.Bottom : VerticalAlignment.Center;
        foreach (Control view in MillViews.Children)
        {
            if (view.Margin.Left > 0 || view.Margin.Top > 0)
            {
                view.Margin = landscape ? new Thickness(0, 4, 0, 0) : new Thickness(4, 0, 0, 0);
            }
        }

        // Rodapé do gráfico numa linha: a posição está no painel por cima do 3D
        // WEB-SIM-BARRA-01: as linhas completas ficam no status aberto pelo ⌄ da barra
        UpdateStatusBar();
        UpdateShortcutBar();
        ApplyPlotsLayout();
        // A área do gráfico mudou muito de forma: enquadra a peça de novo depois do novo tamanho
        Dispatcher.UIThread.Post(Fit3DOr2D, DispatcherPriority.Background);
    }
}
