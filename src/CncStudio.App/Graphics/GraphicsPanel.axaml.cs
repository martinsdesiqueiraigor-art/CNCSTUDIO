using System.Diagnostics;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using CncStudio.Core.Editing;
using CncStudio.Core.Execution;
using CncStudio.Core.Geometry;
using CncStudio.Core.Rendering;
using CncStudio.Core.Simulation;
using CncStudio.Core.Setup;
using CncStudio.Core.Scene;
using CncStudio.Core.Trajectory;

namespace CncStudio.App.Graphics;

/// <summary>
/// Área gráfica única: vistas, opções de exibição, sólido + trajetória + ferramenta, painel de
/// coordenadas e barra de reprodução (linha a linha ou contínua, com pausa).
///
/// Todo o trabalho pesado (remover material e renderizar o sólido) roda numa fila serial em
/// segundo plano; a thread da interface só recebe quadros prontos.
/// </summary>
public partial class GraphicsPanel : UserControl
{
    private const int MaxImagePixels = 1100;

    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(30) };
    private readonly Stopwatch _clock = new();
    private TimeSpan _lastTick;

    private ToolPath? _path;
    private int[] _passStarts = [];
    private int[] _moveLines = []; // DESK-SIM-01: linha de cada movimento (o cursor leva a simulação ao fim da linha)
    private IMaterialSimulation? _simulation;
    private HeightMap? _map;
    private TurningStock? _turning;
    private Bounds3 _stockBounds = Bounds3.Empty;
    private int _generation;
    private bool _fitOnNextFrame = true;
    private bool _updatingSlider;
    private int? _deferredTarget;
    private int _lastReportedLine;
    private GraphicsFrame? _lastFrame;

    // Fila serial em segundo plano e cache da última imagem do sólido
    private Task _workQueue = Task.CompletedTask;
    private int _pendingWork;
    private (int Generation, int Version, GraphicsViewKind View, bool Section)? _imageKey;
    private SolidImage? _cachedImage;

    public GraphicsPanel()
    {
        InitializeComponent();

        Gl.Failed += (_, message) => OnGlFailed(message);
        Mode2D.Click += (_, _) => SetMode(ViewMode.TwoD);
        Mode2D3D.Click += (_, _) => SetMode(ViewMode.TwoDPlus3D);
        Mode3D.Click += (_, _) => SetMode(ViewMode.ThreeD);
        InitBar();
        IsoView.Click += (_, _) => ChooseView(SceneView.Isometric);
        TopView.Click += (_, _) => ChooseView(SceneView.Top);
        FrontView.Click += (_, _) => ChooseView(SceneView.Front);
        SideView.Click += (_, _) => ChooseView(SceneView.Side);
        TechnicalCheck.IsCheckedChanged += (_, _) => Enqueue(null);
        TransparentCheck.IsCheckedChanged += (_, _) => Enqueue(null);
        StrongColorsCheck.IsCheckedChanged += (_, _) => { Enqueue(null); OptionsChanged?.Invoke(this, EventArgs.Empty); };
        HighDetailCheck.IsCheckedChanged += (_, _) => { ApplyHighDetail(); OptionsChanged?.Invoke(this, EventArgs.Empty); };

        SolidCheck.IsCheckedChanged += (_, _) => { View.ShowSolid = Gl.ShowSolid = SolidCheck.IsChecked == true; Enqueue(null); };
        // Uma só opção de trajetória para o 2D e o 3D
        PathCheck.IsCheckedChanged += (_, _) =>
        {
            View.ShowPath = Gl.ShowPath = PathCheck.IsChecked == true;
            View.Redraw();
            Gl.RequestNextFrameRendering();
        };
        RapidsCheck.IsCheckedChanged += (_, _) =>
        {
            View.ShowRapids = Gl.ShowRapids = RapidsCheck.IsChecked == true;
            View.Redraw();
            Gl.RequestNextFrameRendering();
        };
        Gl.ShowPath = PathCheck.IsChecked == true;
        PathFollowRadio.IsCheckedChanged += (_, _) => // SIM-FLUIDA-01
        {
            View.PathFollowsTool = Gl.PathFollowsTool = PathFollowRadio.IsChecked == true;
            View.Redraw();
            Gl.RequestNextFrameRendering();
            OptionsChanged?.Invoke(this, EventArgs.Empty);
        };
        LightBgCheck.IsCheckedChanged += (_, _) => ApplyGlBackground();
        ToolCheck.IsCheckedChanged += (_, _) => { View.ShowTool = Gl.ShowTool = ToolCheck.IsChecked == true; View.Redraw(); Gl.RequestNextFrameRendering(); };
        SectionCheck.IsCheckedChanged += (_, _) =>
        {
            View.HalfSection = SectionCheck.IsChecked == true;
            View.Redraw();
            Enqueue(null);
        };
        FitButton.Click += (_, _) => FitToContent();
        Dimensions.Scene = Gl; // DESK-3D-01 S5
        DimensionsToggle.IsCheckedChanged += (_, _) => UpdateDimensions();
        MeasureToggle.IsCheckedChanged += (_, _) => View.MeasureMode = MeasureToggle.IsChecked == true;
        StockMenuItem.Click += (_, _) => StockSettingsRequested?.Invoke(this, EventArgs.Empty);
        ToolsMenuItem.Click += (_, _) => ToolSettingsRequested?.Invoke(this, EventArgs.Empty);
        StatsButton.Click += (_, _) => StatisticsRequested?.Invoke(this, EventArgs.Empty);
        View.MoveClicked += (_, index) =>
        {
            if (_path is not null && index < _path.Moves.Count)
            {
                LineRequested?.Invoke(this, _path.Moves[index].LineNumber);
            }
        };

        PlayButton.Click += (_, _) =>
        {
            if (CncStudio.App.Account.LicenseGate.Check("simular"))
            {
                Play();
            }
        };
        PauseButton.Click += (_, _) => Pause();
        ResetButton.Click += (_, _) => { Pause(); Enqueue(s => s.Reset()); };
        EndButton.Click += (_, _) => { Pause(); if (CncStudio.App.Account.LicenseGate.Check("simular")) { _reportEnd = true; Enqueue(s => s.RunToEnd()); } };
        NextLineButton.Click += (_, _) => { Pause(); if (CncStudio.App.Account.LicenseGate.Check("simular")) { Enqueue(s => s.AdvanceLine()); } };
        PreviousLineButton.Click += (_, _) => { Pause(); PreviousLine(); };
        NextPassButton.Click += (_, _) => { Pause(); if (CncStudio.App.Account.LicenseGate.Check("simular")) { NextPass(); } };
        PreviousPassButton.Click += (_, _) => { Pause(); PreviousPass(); };
        PositionSlider.PropertyChanged += (_, e) =>
        {
            if (e.Property == Slider.ValueProperty && !_updatingSlider)
            {
                Pause();
                GoToMove(MoveAtTime(PositionSlider.Value));
            }
        };
        // DESK-SIM-01 S2: − e + passam pela lista 1×…100× (como no web)
        SpeedDownButton.Click += (_, _) => SetSpeedIndex(_speedIndex - 1, user: true);
        SpeedUpButton.Click += (_, _) => SetSpeedIndex(_speedIndex + 1, user: true);
        foreach (int factor in SpeedPresets)
        {
            int index = Array.IndexOf(SpeedPresets, factor);
            var item = new Button { Content = factor + "×", HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch, Padding = new Avalonia.Thickness(10, 4) };
            item.Click += (_, _) =>
            {
                SetSpeedIndex(index, user: true);
                SpeedButton.Flyout?.Hide();
            };
            SpeedList.Children.Add(item);
        }
        ToolMarks.MarkClicked += (_, change) => GoToToolChange(change);
        PreviousToolButton.Click += (_, _) => GoToToolChange(ToolChangeNear(next: false));
        NextToolButton.Click += (_, _) => GoToToolChange(ToolChangeNear(next: true));
        // DESK-SIM-01 S3: balão com a linha, a ferramenta e o tempo do ponto da barra sob o mouse (ou arrastado)
        PositionSlider.PointerMoved += (_, e) => ShowBarBalloon(e.GetPosition(PositionSlider).X);
        PositionSlider.PointerExited += (_, _) => ToolTip.SetIsOpen(PositionSlider, false);

        // DESK-CICLOS-01: botões e barra são da pessoa: a linha alcançada volta a levar o cursor do editor
        foreach (Button b in new[] { PlayButton, ResetButton, EndButton, NextLineButton, PreviousLineButton, NextPassButton, PreviousPassButton, PreviousToolButton, NextToolButton })
        {
            b.AddHandler(Button.ClickEvent, (_, _) => _quietLine = false, Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);
        }

        PositionSlider.AddHandler(PointerPressedEvent, (_, _) => _quietLine = false, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        ToolMarks.MarkClicked += (_, _) => _quietLine = false;
        _busyTimer.Tick += OnBusyTick; // SIM-FLUIDA-01
        _timer.Tick += OnTick;
        SetSpeedIndex(DefaultSpeedIndex, user: false);
        SyncModeChecks();
        ApplyMode();
    }

    // ───────────────────────── API para a janela principal ─────────────────────────

    /// <summary>Diâmetro de cada ferramenta (T → mm).</summary>
    public Func<int, double> DiameterOf { get; set; } = _ => 10;

    /// <summary>
    /// Perfil de corte de cada ferramenta na fresa (topo reto, esférica, toroidal, broca).
    /// Null = topo reto com <see cref="DiameterOf"/>.
    /// </summary>
    public Func<int, ToolProfile>? ProfileOf { get; set; }

    /// <summary>UX-04h D5: o T vem do pacote do CAM (mesma regra das Estatísticas)? Então a linha "Ferr." ganha "· do CAM".</summary>
    public Func<int, bool> FromCam { get; set; } = _ => false;

    /// <summary>Bruto que a simulação usa (null = automático); sai da montagem.</summary>
    public Stock? Stock { get; private set; }

    public event EventHandler? ToolSettingsRequested;

    /// <summary>SIM-FLUIDA-01: trajetória "Acompanhando a usinagem" (false = "Completa").</summary>
    public bool PathFollowsTool
    {
        get => PathFollowRadio.IsChecked == true;
        set => (value ? PathFollowRadio : PathFullRadio).IsChecked = true;
    }

    /// <summary>DESK-3D-01: "Cores fortes", "HD" ou o tipo de trajetória mudou (a janela guarda no config.json).</summary>
    public event EventHandler? OptionsChanged;

    /// <summary>DESK-3D-01: cores fortes no modo técnico.</summary>
    public bool StrongColors
    {
        get => StrongColorsCheck.IsChecked == true;
        set => StrongColorsCheck.IsChecked = value;
    }

    /// <summary>DESK-3D-01: alta definição (torno com o dobro de divisões e tolerância de 0,005 mm, como o HD do web).</summary>
    public bool HighDetail
    {
        get => HighDetailCheck.IsChecked == true;
        set => HighDetailCheck.IsChecked = value;
    }

    /// <summary>Tolerância do perfil do torno com o HD ligado (a mesma do web).</summary>
    private const double LatheToleranceHigh = 0.005;
    public event EventHandler? StockSettingsRequested;

    /// <summary>DESK-TEMA-01: botão Estatísticas da barra do gráfico.</summary>
    public event EventHandler? StatisticsRequested;

    /// <summary>Clicou na trajetória: ir para a linha no editor.</summary>
    public event EventHandler<int>? LineRequested;

    /// <summary>A execução chegou a outra linha do programa: o editor acompanha.</summary>
    public event EventHandler<int>? LineReached;

    private bool IsLatheProgram => _path?.Machine == MachineKind.Lathe;

    private GraphicsViewKind ViewKind => View.View;

    public void SetHighlightedLine(int line) => View.SetHighlightedLine(line);

    /// <summary>
    /// DESK-SIM-01 S1 (LINHA-SIM-01 do web): a simulação vai ao fim da linha do cursor, pausada se estava parada (ciclo = último passe;
    /// linha sem movimento = fim da linha anterior com movimento). Com play rodando, continua dali.
    /// </summary>
    public void FollowLine(int line)
    {
        if (_path is null || _moveLines.Length == 0)
        {
            return;
        }

        int target = LineStep.StepsForLine(_moveLines, line);
        int current = _deferredTarget ?? _lastFrame?.MoveIndex ?? -1;
        if (target != current)
        {
            GoToMove(target);
        }

        _quietLine = true; // DESK-CICLOS-01: quem escolheu a linha foi o cursor; a simulação não puxa o cursor para outra
    }

    /// <summary>Salto pedido pelo cursor do editor: não avisa a linha alcançada (até o próximo play, botão ou barra).</summary>
    private bool _quietLine;

    public void FitToContent()
    {
        View.FitToContent();
        if (_show3D)
        {
            Gl.Fit(_viewChoice);
        }
    }

    /// <summary>DESK-3D-01 S5: texto do programa (o comentário BRUTO dá as cotas quando o setup não tem bruto).</summary>
    public string ProgramText { get; set; } = "";

    /// <summary>Cotas do bruto pela mesma regra do web: só com bruto conhecido (setup ou BRUTO), nunca o automático.</summary>
    private void SetDimensions(ToolPath path)
    {
        string json = "";
        if (_setup is { } setup)
        {
            try
            {
                // peça virada só no M00: na primeira fixação o bruto está na posição dele e as cotas valem
                bool turning = SimulationFactory.UsesVoxels(path, setup) && (!path.HasPoses || SimulationFactory.TurnsPart(path));
                json = CncStudio.Web.StockDimensions.For(setup, path.Machine, ProgramText, path.CuttingBounds, turning);
            }
            catch (Exception)
            {
                json = ""; // cota é só ajuda visual: se algo falhar, o 3D segue sem ela
            }
        }

        Dimensions.SetJson(json);
        UpdateDimensions();
    }

    private ProgramFixture? _shownFixture;

    /// <summary>
    /// CODE-FIXACOES-01: troca a faixa, o 2D, as cotas e a câmera para a fixação mostrada. As cotas são do bruto da primeira: nas outras a
    /// medida que sobrou não está no programa, então somem.
    /// </summary>
    private void ShowFixture(ProgramFixture? fixture, ProgramFixture? stop)
    {
        StopNote.IsVisible = stop is not null;
        if (stop is not null)
        {
            StopNoteText.Text = $"M00 · linha {stop.StopLine}   {FixtureTexts.Stop(stop)}";
            StopNote.BorderBrush = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse(stop.Doubt is null ? "#E3B341" : "#FF7B72"));
            StopNote.Background = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse(stop.Doubt is null ? "#F22A2412" : "#F52D1517"));
        }

        int count = _path?.Fixtures.Count ?? 0;
        FixtureBar.IsVisible = count > 1 && fixture is not null;
        if (fixture == _shownFixture)
        {
            return;
        }

        if (fixture?.Pose != _shownFixture?.Pose && _glFitted && !_stockBounds.IsEmpty)
        {
            Point3 At(ProgramFixture? f) => (f?.Pose?.FromFirst(_stockBounds) ?? _stockBounds) is var b ? Point3.Lerp(b.Min, b.Max, 0.5) : default;
            Gl.Camera = Gl.Camera with { Target = Gl.Camera.Target + (At(fixture) - At(_shownFixture)) }; // a peça continua no meio da vista
        }

        _shownFixture = fixture;
        if (fixture is not null && count > 1)
        {
            FixtureText.Text = FixtureTexts.Bar(fixture, count);
            ToolTip.SetTip(FixtureBar, FixtureText.Text);
            FixtureBar.BorderBrush = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse(fixture.Doubt is null ? "#F08A24" : "#FF7B72"));
        }

        ToolMarks.CurrentFixture = fixture is null ? -1 : fixture.Number - 1;
        View.SetFixture(count > 1 ? fixture : null);
        UpdateDimensions();
    }

    private void UpdateDimensions()
    {
        bool offered = DimensionsToggle.IsVisible;
        DimensionsToggle.IsVisible = _show3D && Dimensions.HasDimensions && _shownFixture?.Pose is null;
        Dimensions.IsVisible = _show3D && Dimensions.HasDimensions && _shownFixture?.Pose is null && DimensionsToggle.IsChecked == true;
        if (offered != DimensionsToggle.IsVisible)
        {
            FitBar(); // CODE-TELA-01: o botão Cotas muda a largura da barra
        }
    }

    /// <summary>Setup do programa (fixações e ferramentas desenhadas no 3D). Vale na próxima trajetória.</summary>
    public MachiningSetup? Setup
    {
        get => _setup;
        set
        {
            _setup = value;
            MachiningSetup? setup = value;
            View.LatheShapeOf = tool => LatheToolShape.Of(setup?.ToolOf(tool));
        }
    }

    private MachiningSetup? _setup;

    /// <summary>Nova trajetória: recria o bruto. Programa novo começa no início; edição mostra a peça pronta.</summary>
    public void SetToolPath(ToolPath path, IReadOnlyList<PathPolyline> figures, bool fit, double rapidRate)
    {
        _timing = rapidRate > 0 ? MoveTiming.Build(path, rapidRate) : null; // DESK-SIM-01: relógio do play pelo tempo de máquina
        Pause();
        bool machineChanged = _path?.Machine != path.Machine;
        _path = path;
        _passStarts = PathPasses.Starts(path.Moves);
        _moveLines = path.Moves.Select(m => m.LineNumber).ToArray();
        View.SetToolPath(path, figures);
        SetDimensions(path);

        // O que faz sentido para o tipo de máquina
        bool lathe = path.Machine == MachineKind.Lathe;
        SectionCheck.IsVisible = lathe;
        YLabel.IsVisible = !lathe;
        YBox.IsVisible = !lathe;
        double total = Math.Max(1e-9, TotalTime);
        ToolMarks.SetFixtures(path.Fixtures.Count < 2 ? [] : [.. path.Fixtures.Select(f =>
            new CncStudio.App.Controls.ToolMarksStrip.FixtureSpan(TimeAtMove(f.FirstMove) / total, TimeAtMove(f.EndMove) / total, FixtureTexts.Span(f), f.Doubt is not null))]);
        ShowFixture(path.Fixtures.FirstOrDefault(), null);
        ToolMarks.SetMarks(path.ToolChanges, change => TimeAtMove(change.MoveIndex) / total, TimeAtMove(path.Moves.Count) / total);
        if (machineChanged)
        {
            ApplyMode();
        }

        _updatingSlider = true;
        PositionSlider.Maximum = Math.Max(1e-6, TotalTime);
        PositionSlider.Value = PositionSlider.Maximum;
        _updatingSlider = false;

        _fitOnNextFrame |= fit;
        Rebuild();
        // Programa novo (fit): começa no início, peça inteira e ferramenta no ponto de partida (o play corta).
        // Edição do mesmo programa: continua mostrando a peça pronta.
        // LICENCA-FIX-01: só leitura não simula nem ao editar (fica no bruto)
        Enqueue(fit || !CncStudio.App.Account.LicenseGate.FullAccess ? (s => s.Reset()) : (s => s.RunToEnd()));
    }

    /// <summary>Recria o bruto e a simulação (ex.: diâmetros mudaram).</summary>
    public void Refresh()
    {
        Rebuild();
        Enqueue(CncStudio.App.Account.LicenseGate.FullAccess ? (s => s.RunToEnd()) : (s => s.Reset()));
    }

    /// <summary>DESK-CODE-01: grade da fresa com HD ligado; só no gráfico do Code (o CAM fica com a grade do PC).</summary>
    private const int HighDetailCells = 800;

    /// <summary>DESK-CODE-01: na fresa em mapa de alturas o HD muda a grade: refaz o bruto e volta ao mesmo movimento.</summary>
    private void ApplyHighDetail()
    {
        if (_map is null || _simulation is null)
        {
            Enqueue(null); // torno (perfil mais redondo) e voxels: só redesenha
            return;
        }

        int at = _simulation.CurrentMoveIndex;
        Rebuild();
        Enqueue(s => s.RunToMove(at));
    }

    /// <summary>
    /// CONFERIDOR-01: a mesma simulação da tela, separada, para conferir o programa inteiro sem esperar o play. Os dados são lidos aqui, na
    /// tela; a função devolvida monta o material e pode rodar em outra linha de execução.
    /// </summary>
    public Func<MaterialSimulationParts>? SimulationForCheck()
    {
        if (_path is not { Moves.Count: > 0 } path)
        {
            return null;
        }

        MachiningSetup? setup = Setup?.Clone();
        string text = ProgramText;
        Dictionary<int, double> diameters = path.Moves.Select(m => m.Tool).Concat(path.Tools).Append(0).Distinct().ToDictionary(t => t, DiameterOf);
        Dictionary<int, ToolProfile> profiles = path.Machine == MachineKind.Lathe ? []
            : diameters.ToDictionary(d => d.Key, d => ProfileOf?.Invoke(d.Key) ?? ToolProfile.Flat(d.Value));
        return () => SimulationFactory.Create(path, setup, text, SimulationFactory.DesktopCells, t => profiles[t], t => diameters[t]);
    }

    private void Rebuild()
    {
        Pause();
        if (_path is null)
        {
            return;
        }

        // SIM-UNICA-01: a mesma montagem da conferência, do CAM e da web
        Func<int, double> diameterOf = DiameterOf;
        Func<int, ToolProfile> profileOf = ProfileOf ?? (tool => ToolProfile.Flat(diameterOf(tool)));
        MaterialSimulationParts parts = SimulationFactory.Create(_path, Setup, ProgramText,
            HighDetailCheck.IsChecked == true ? HighDetailCells : SimulationFactory.DesktopCells, profileOf, diameterOf);
        Stock = parts.Stock;
        _simulation = parts.Simulation;
        _map = parts.Map;
        _turning = parts.Bar;
        _turningChecks = TurningCheckResult.Empty;
        _sceneCollisions = 0;
        if (parts.Bar is { } bar)
        {
            _scene = SimulationScene.ForLathe(bar, _path, Setup);
            // CODE-TORNO-01: aresta de trás e suporte, conferidos no programa inteiro (duas simulações de fundo, uma vez por montagem)
            ToolPath checkedPath = _path;
            MachiningSetup? checkedSetup = Setup;
            _turningChecks = TurningChecks.Run(checkedPath.Moves, () => SimulationFactory.LatheStock(parts.Stock, checkedPath), diameterOf, t => checkedSetup?.ToolOf(t));
            _stockBounds = Bounds3.Empty.Include(new Point3(0, 0, bar.MinZ)).Include(new Point3(bar.Radius, 0, bar.MaxZ));
        }
        else if (parts.Voxels is { } voxels)
        {
            // Eixo rotativo com a peça girada: material em voxels (o corte vem de lado ou inclinado)
            _scene = SimulationScene.ForVoxels(voxels, _path, profileOf, Setup);
            _stockBounds = voxels.Bounds;
        }
        else
        {
            HeightMap map = parts.Map!;
            _scene = SimulationScene.ForMill(map, _path, profileOf, Setup);
            _stockBounds = Bounds3.Empty
                .Include(new Point3(map.OriginX, map.OriginY, map.BottomZ))
                .Include(new Point3(map.OriginX + map.Width, map.OriginY + map.Height, map.TopZ));
        }

        _generation++;
        _reportEnd = false;
        _glFitted = false;
        _rapidsShown = -1;
        _imageKey = null;
        _cachedImage = null;
    }

    // ───────────────────────── Execução ─────────────────────────

    /// <summary>DESK-SIM-01 S2: velocidades do play em vezes o tempo real da máquina (as mesmas do web).</summary>
    public static readonly int[] SpeedPresets = [1, 2, 5, 10, 20, 50, 100];

    private const int DefaultSpeedIndex = 3; // 10×

    private int _speedIndex = DefaultSpeedIndex;
    private MoveTiming? _timing;
    private double _playTime;
    private (int Generation, int Move, double Travelled) _moveBase = (-1, -1, 0); // só na fila de fundo

    /// <summary>Velocidade escolhida (vezes o tempo real). A janela guarda nas configurações.</summary>
    public int SpeedFactor
    {
        get => SpeedPresets[_speedIndex];
        set => SetSpeedIndex(Array.IndexOf(SpeedPresets, value) is >= 0 and var i ? i : DefaultSpeedIndex, user: false);
    }

    /// <summary>O usuário mudou a velocidade (para guardar).</summary>
    public event EventHandler? SpeedChanged;

    private void SetSpeedIndex(int index, bool user)
    {
        _speedIndex = Math.Clamp(index, 0, SpeedPresets.Length - 1);
        SpeedButton.Content = $"⏱ {SpeedPresets[_speedIndex]}× ▾";
        SpeedDownButton.IsEnabled = _speedIndex > 0;
        SpeedUpButton.IsEnabled = _speedIndex < SpeedPresets.Length - 1;
        for (int i = 0; i < SpeedList.Children.Count; i++)
        {
            SpeedList.Children[i].Classes.Set("selected", i == _speedIndex);
            if (SpeedList.Children[i] is Button b)
            {
                b.FontWeight = i == _speedIndex ? Avalonia.Media.FontWeight.Bold : Avalonia.Media.FontWeight.Normal;
            }
        }

        if (user)
        {
            SpeedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Tempo de máquina (s) no início do movimento: onde o relógio do play recomeça depois de um salto (sem tempos: o índice).</summary>
    private double TimeAtMove(int moveIndex) => _timing?.StartOf(moveIndex) ?? moveIndex;

    /// <summary>Tempo total do programa (s); sem tempos, o número de movimentos.</summary>
    private double TotalTime => _timing?.Total ?? _path?.Moves.Count ?? 0;

    /// <summary>Movimentos feitos no instante "seconds" (o em andamento conta quando já terminou).</summary>
    private int MoveAtTime(double seconds)
    {
        if (_timing is null)
        {
            return (int)Math.Round(seconds);
        }

        if (seconds >= _timing.Total)
        {
            return _timing.Count;
        }

        TimedPose pose = _timing.At(seconds);
        return pose.MoveIndex + (pose.Fraction >= 1 ? 1 : 0);
    }

    /// <summary>"m:ss" (ou "h:mm:ss") do tempo de máquina, como no web.</summary>
    internal static string Clock(double seconds)
    {
        var t = TimeSpan.FromSeconds(Math.Max(0, Math.Round(seconds)));
        return t.TotalHours >= 1
            ? t.ToString(@"h\:mm\:ss", System.Globalization.CultureInfo.InvariantCulture)
            : $"{(int)t.TotalMinutes}:{t.Seconds:00}";
    }

    /// <summary>Troca de ferramenta antes ou depois da posição atual (null = não há).</summary>
    private ToolChange? ToolChangeNear(bool next)
    {
        if (_path is null)
        {
            return null;
        }

        int position = _deferredTarget ?? _lastFrame?.MoveIndex ?? 0;
        IReadOnlyList<ToolChange> changes = _path.ToolChanges;
        return next ? changes.FirstOrDefault(c => c.MoveIndex > position) : changes.LastOrDefault(c => c.MoveIndex < position);
    }

    private void GoToToolChange(ToolChange? change)
    {
        if (change is not { } c)
        {
            return;
        }

        Pause();
        GoToMove(c.MoveIndex);
        LineRequested?.Invoke(this, c.LineNumber);
    }

    private void ShowBarBalloon(double x)
    {
        if (_path is not { Moves.Count: > 0 } path)
        {
            return;
        }

        const double edge = 10; // o controle deslizante reserva metade do botão de cada lado
        double fraction = Math.Clamp((x - edge) / Math.Max(1, PositionSlider.Bounds.Width - 2 * edge), 0, 1);
        double seconds = fraction * TotalTime;
        int move = Math.Clamp(MoveAtTime(seconds), 0, path.Moves.Count - 1);
        Move m = path.Moves[move];
        ToolTip.SetTip(PositionSlider, $"linha {m.LineNumber} · T{m.Tool} · {Clock(seconds)}");
        ToolTip.SetIsOpen(PositionSlider, true);
    }

    /// <summary>
    /// Leva a simulação ao ponto "fraction" do movimento "move" (fila de fundo). O começo do movimento fica guardado em
    /// <see cref="_moveBase"/>, para medir o que já foi andado dentro dele.
    /// </summary>
    private void AdvanceTo(IMaterialSimulation s, int generation, int move, double fraction, double length)
    {
        if (s.IsFinished || s.CurrentMoveIndex > move)
        {
            return;
        }

        if (s.CurrentMoveIndex < move)
        {
            s.RunToMove(move);
            _moveBase = (generation, move, s.Travelled);
        }
        else if (_moveBase.Generation != generation || _moveBase.Move != move)
        {
            _moveBase = (generation, move, s.Travelled); // chegou aqui por um salto: está no começo do movimento
        }

        double distance = _moveBase.Travelled + fraction * length - s.Travelled;
        if (distance > 1e-9)
        {
            s.Advance(distance);
        }
    }

    private void Play()
    {
        if (_simulation is null || _path is null || _path.Moves.Count == 0)
        {
            return;
        }

        if (_lastFrame is { IsFinished: true })
        {
            Enqueue(s => s.Reset()); // terminou: recomeça do bruto
            _playTime = 0;
        }
        else
        {
            _playTime = TimeAtMove(_deferredTarget ?? _lastFrame?.MoveIndex ?? 0);
        }

        _clock.Restart();
        _lastTick = TimeSpan.Zero;
        _timer.Start();
        PlayButton.IsEnabled = false;
        PauseButton.IsEnabled = true;
    }

    /// <summary>SETUP-DESK-01: pausa ao abrir o Setup (o painel fica no lugar do gráfico).</summary>
    public void PauseSimulation() => Pause();

    /// <summary>SETUP-DESK-01: "Salvar e simular" começa a simulação depois da análise nova.</summary>
    public void PlaySimulation() => Play();

    private void Pause()
    {
        _timer.Stop();
        PlayButton.IsEnabled = true;
        PauseButton.IsEnabled = false;
    }

    /// <summary>SIM-FLUIDA-01: até 4 quadros por segundo a velocidade escolhida é respeitada; mais lento que isso, a simulação atrasa em vez de saltar.</summary>
    private const double MaxTickSeconds = 0.25;

    private void OnTick(object? sender, EventArgs e)
    {
        if (_pendingWork > 0)
        {
            return; // quadro anterior ainda sendo calculado: não acumula trabalho
        }

        if (!CncStudio.App.Account.LicenseGate.FullAccess)
        {
            Pause(); // LICENCA-FIX-01: o teste venceu durante o play
            return;
        }

        TimeSpan now = _clock.Elapsed;
        double seconds = Math.Min(MaxTickSeconds, (now - _lastTick).TotalSeconds);
        _lastTick = now;

        // DESK-SIM-01 S2: o relógio anda no tempo da máquina × velocidade; cada movimento dura o que a máquina levaria
        if (_timing is null || _path is null || _path.Moves.Count == 0)
        {
            Pause();
            return;
        }

        double before = _playTime;
        _playTime += seconds * SpeedFactor;
        // CODE-FIXACOES-01: o play para no M00, como a máquina; o próximo play continua dali
        if (_path.Fixtures.Skip(1).FirstOrDefault(f => TimeAtMove(f.FirstMove) is var at && before < at && _playTime >= at) is { } stop)
        {
            _playTime = TimeAtMove(stop.FirstMove);
            Enqueue(s => s.RunToMove(stop.FirstMove));
            Pause();
            return;
        }

        if (_playTime >= _timing.Total)
        {
            _reportEnd = true;
            Enqueue(s => s.RunToEnd());
            Pause();
            return;
        }

        TimedPose pose = _timing.At(_playTime);
        int move = Math.Min(pose.MoveIndex, _path.Moves.Count - 1);
        double fraction = Math.Clamp(pose.Fraction, 0, 1), length = _path.Moves[move].Length;
        int generation = _generation;
        Enqueue(s => AdvanceTo(s, generation, move, fraction, length));
    }

    private void NextPass()
    {
        int position = _lastFrame?.MoveIndex ?? 0;
        if (_path is not null && position < _path.Moves.Count && _passStarts.Length > 0)
        {
            GoToMove(PathPasses.EndOf(_passStarts, PathPasses.PassOf(_passStarts, position), _path.Moves.Count));
        }
    }

    private void PreviousPass()
    {
        int position = _lastFrame?.MoveIndex ?? 0;
        if (position > 0 && _passStarts.Length > 0)
        {
            GoToMove(_passStarts[PathPasses.PassOf(_passStarts, position - 1)]);
        }
    }

    /// <summary>Volta ao começo da linha anterior do programa (todos os movimentos dela).</summary>
    private void PreviousLine()
    {
        int position = _lastFrame?.MoveIndex ?? 0;
        if (_path is null || position <= 0)
        {
            return;
        }

        IReadOnlyList<Move> moves = _path.Moves;
        int index = Math.Min(position, moves.Count) - 1;
        int line = moves[index].LineNumber;
        while (index > 0 && moves[index - 1].LineNumber == line)
        {
            index--;
        }

        GoToMove(index);
    }

    private void GoToMove(int moveIndex)
    {
        // LICENCA-FIX-01 S1: barra, Anterior, ir para a linha e marcas também simulam; no só leitura a barra volta e o aviso sai uma vez
        if (!CncStudio.App.Account.LicenseGate.CheckThrottled("simular"))
        {
            _deferredTarget = null;
            _updatingSlider = true;
            PositionSlider.Value = TimeAtMove(_lastFrame?.MoveIndex ?? 0);
            _updatingSlider = false;
            return;
        }

        _playTime = TimeAtMove(moveIndex); // com play rodando, continua dali (DESK-SIM-01)
        if (_pendingWork > 0)
        {
            _deferredTarget = moveIndex;
            return;
        }

        Enqueue(s => s.RunToMove(moveIndex));
    }

    /// <summary>Executa a ação na simulação (em segundo plano, em ordem) e gera o quadro da vista atual.</summary>
    private void Enqueue(Action<IMaterialSimulation>? action)
    {
        IMaterialSimulation? simulation = _simulation;
        ToolPath? path = _path;
        if (simulation is null || path is null)
        {
            return;
        }

        GraphicsViewKind view = ViewKind;
        bool flat = View.IsVisible; // SIM-FLUIDA-01: só no 3D, o 2D escondido não é pintado
        int generation = _generation;
        bool solid = SolidCheck.IsChecked == true;
        bool section = SectionCheck.IsChecked == true;
        HeightMap? map = _map;
        TurningStock? turning = _turning;
        SimulationScene? scene = _show3D ? _scene : null;
        ScenePalette palette = TechnicalCheck.IsChecked != true ? ScenePalette.Realistic
            : StrongColorsCheck.IsChecked == true ? ScenePalette.TechnicalStrong : ScenePalette.Technical;
        bool transparent = TransparentCheck.IsChecked == true;
        bool highDetail = HighDetailCheck.IsChecked == true;
        Bounds3 stockBounds = _stockBounds;
        Interlocked.Increment(ref _pendingWork);
        WatchBusy();

        _workQueue = _workQueue.ContinueWith(_ =>
        {
            try
            {
                action?.Invoke(simulation);
                GraphicsFrame frame = Capture(simulation, path, view, flat, generation, solid, section, map, turning, stockBounds);
                if (scene is not null)
                {
                    frame = frame with { Scene = SceneOf(scene, simulation, ShownMove(path, simulation), section, palette, transparent, highDetail) };
                }

                Dispatcher.UIThread.Post(() => ShowFrame(frame));
            }
            catch (Exception ex)
            {
                Dispatcher.UIThread.Post(() => StatusText.Text = $"Erro na simulação: {ex.Message}");
            }
            finally
            {
                Interlocked.Decrement(ref _pendingWork);
            }
        }, TaskScheduler.Default);
    }

    // ───────────────────────── 3D pela placa de vídeo ─────────────────────────

    private SimulationScene? _scene;
    private int _sceneCollisions;
    private bool _glFailed;
    private bool _glFitted;

    private bool _show3D;

    private bool _appLight;

    /// <summary>Tema claro: fundo claro também no 3D.</summary>
    public bool LightTheme
    {
        get => _appLight;
        set
        {
            _appLight = value;
            ApplyGlBackground();
        }
    }

    // Fundo do 3D (degradê): claro no tema claro do app ou quando a opção "Fundo claro" está marcada
    private void ApplyGlBackground()
    {
        Gl.LightTheme = _appLight || LightBgCheck.IsChecked == true;
        Gl.RequestNextFrameRendering();
    }

    // ───────────────────────── Modo do gráfico: 2D | 2D + 3D | 3D ─────────────────────────

    private enum ViewMode { TwoD, TwoDPlus3D, ThreeD }

    private ViewMode _mode = ViewMode.TwoDPlus3D;

    // Vista pedida nos ícones (vale para a câmera do 3D e, na fresa, para o desenho 2D)
    private SceneView _viewChoice = SceneView.Isometric;

    // Desenho 2D da fresa (nunca dois 3D: com o 3D ao lado, a esquerda é topo, frente ou lado)
    private GraphicsViewKind _left2D = GraphicsViewKind.Top;

    private void SetMode(ViewMode mode)
    {
        _mode = mode == ViewMode.TwoDPlus3D && _glFailed ? ViewMode.TwoD : mode;
        if (_mode == ViewMode.TwoD && !IsLatheProgram)
        {
            _viewChoice = _left2D switch
            {
                GraphicsViewKind.Front => SceneView.Front,
                GraphicsViewKind.Side => SceneView.Side,
                GraphicsViewKind.Iso => SceneView.Isometric,
                _ => SceneView.Top,
            };
        }

        SyncModeChecks();
        ApplyMode();
        _fitOnNextFrame = true;
        _glFitted = false;
        Enqueue(null);
    }

    private void SyncModeChecks()
    {
        Mode2D.IsChecked = _mode == ViewMode.TwoD;
        Mode2D3D.IsChecked = _mode == ViewMode.TwoDPlus3D;
        Mode3D.IsChecked = _mode == ViewMode.ThreeD;
    }

    private void ChooseView(SceneView view)
    {
        _viewChoice = view;
        if (!IsLatheProgram)
        {
            if (view != SceneView.Isometric)
            {
                _left2D = view switch { SceneView.Front => GraphicsViewKind.Front, SceneView.Side => GraphicsViewKind.Side, _ => GraphicsViewKind.Top };
            }
            else if (_mode == ViewMode.TwoD)
            {
                _left2D = GraphicsViewKind.Iso; // só o 2D aberto: a isométrica é desenhada pela CPU
            }
        }

        ApplyMode();
        if (_show3D)
        {
            Gl.Fit(view);
        }

        _fitOnNextFrame = true;
        Enqueue(null);
    }

    /// <summary>Desenho da esquerda para o modo e a máquina atuais.</summary>
    private GraphicsViewKind LeftKind()
    {
        bool cpu3D = _mode == ViewMode.ThreeD && _glFailed; // sem OpenGL, o "3D" é o desenho por CPU
        if (IsLatheProgram)
        {
            return cpu3D ? GraphicsViewKind.Lathe3D : GraphicsViewKind.LatheZX;
        }

        if (cpu3D)
        {
            return GraphicsViewKind.Iso;
        }

        return _mode == ViewMode.TwoDPlus3D && _left2D == GraphicsViewKind.Iso ? GraphicsViewKind.Top : _left2D;
    }

    /// <summary>Aplica o modo: qual desenho fica à esquerda, se o 3D aparece e quais ícones de vista valem.</summary>
    private void ApplyMode()
    {
        bool show3D = _mode != ViewMode.TwoD && !_glFailed;
        bool glOnly = show3D && _mode == ViewMode.ThreeD;
        View.View = LeftKind();
        View.IsVisible = !glOnly;
        ShowGl(show3D, glOnly);

        // Torno só no 2D: o perfil ZX não tem outras vistas
        ViewIcons.IsVisible = !(IsLatheProgram && !show3D);
        IsoView.IsChecked = _viewChoice == SceneView.Isometric;
        TopView.IsChecked = _viewChoice == SceneView.Top;
        FrontView.IsChecked = _viewChoice == SceneView.Front;
        SideView.IsChecked = _viewChoice == SceneView.Side;
        FitBar();
    }

    private void ShowGl(bool on, bool glOnly = false)
    {
        _show3D = on;
        ViewsGrid.ColumnDefinitions = new ColumnDefinitions(!on ? "*,0,0" : glOnly ? "0,0,*" : "*,6,*");
        Gl.IsVisible = on;
        ViewsSplitter.IsVisible = on && !glOnly;
        UpdateCube();
        UpdateDimensions();
        if (on && !Gl.GlReady)
        {
            // O Avalonia não avisa quando não há OpenGL (computador sem placa de vídeo): se o 3D não
            // iniciar em alguns segundos, volta ao desenho por CPU
            DispatcherTimer.RunOnce(() =>
            {
                if (Gl.IsVisible && !Gl.GlReady && !_glFailed)
                {
                    OnGlFailed("não iniciou");
                }
            }, TimeSpan.FromSeconds(3));
        }
    }

    private int _rapidsShown = -1;

    /// <summary>CODE-TORNO-01: avisos da forma da ferramenta no torno (aresta de trás, suporte, forma não conferida).</summary>
    private TurningCheckResult _turningChecks = TurningCheckResult.Empty;

    /// <summary>Botão com a lista dos G00 que encostaram no material (só muda quando a lista muda).</summary>
    private void UpdateRapidsButton(GraphicsFrame frame)
    {
        if (frame.CollisionMoves.Length == _rapidsShown || _path is not { } path)
        {
            return;
        }

        _rapidsShown = frame.CollisionMoves.Length;
        TurningCheckResult checks = _turningChecks;
        int shapeCount = checks.BackEdge.Count + checks.Holder.Count + checks.Threads.Count;
        RapidsButton.IsVisible = _rapidsShown > 0 || shapeCount > 0;
        if (!RapidsButton.IsVisible)
        {
            return;
        }

        var parts = new List<string>();
        if (_rapidsShown > 0)
        {
            parts.Add($"{_rapidsShown} G00 no material");
        }

        if (checks.Holder.Count > 0)
        {
            parts.Add($"{checks.Holder.Count} suporte");
        }

        if (checks.BackEdge.Count > 0)
        {
            parts.Add($"{checks.BackEdge.Count} aresta de trás");
        }

        if (checks.Threads.Count > 0)
        {
            parts.Add($"{checks.Threads.Count} rosca"); // CODE-ROSCA-02: furo menor que o Dmin
        }

        RapidsButton.Content = "⚠ " + string.Join(" · ", parts);
        var menu = new MenuFlyout();
        foreach ((int move, int line) in frame.CollisionMoves.Zip(frame.CollisionMoveLines).Take(40))
        {
            var item = new MenuItem { Header = $"G00 no material: linha {line} (movimento {move + 1})" };
            item.Click += (_, _) =>
            {
                Pause();
                LineRequested?.Invoke(this, line);
                GoToMove(move + 1); // fim do G00: a ferramenta já dentro do material
            };
            menu.Items.Add(item);
        }

        foreach ((string what, IReadOnlyList<int> lines) in new[] { ("Suporte encosta no material", checks.Holder), ("Pastilha corta além do caminho da ponta", checks.BackEdge) })
        {
            foreach (int line in lines.Take(20))
            {
                var item = new MenuItem { Header = $"{what}: linha {line}" };
                item.Click += (_, _) => LineRequested?.Invoke(this, line);
                menu.Items.Add(item);
            }
        }

        foreach ((int line, string text) in checks.Threads) // CODE-ROSCA-02
        {
            var item = new MenuItem { Header = $"{text}: linha {line}" };
            item.Click += (_, _) => LineRequested?.Invoke(this, line);
            menu.Items.Add(item);
        }

        if (checks.NoShape.Count > 0)
        {
            menu.Items.Add(new MenuItem { Header = $"Forma não conferida: T{string.Join(", T", checks.NoShape)} (sem cadastro)", IsEnabled = false });
        }

        RapidsButton.Flyout = menu;
    }

    // Sem OpenGL: volta ao desenho por CPU
    private void OnGlFailed(string message)
    {
        _glFailed = true;
        Mode2D3D.IsVisible = false;
        if (_mode == ViewMode.TwoDPlus3D)
        {
            _mode = ViewMode.TwoD;
        }

        SyncModeChecks();
        ApplyMode();
        _fitOnNextFrame = true;
        Enqueue(null);

        StatusText.Text = "3D pela placa de vídeo indisponível (" + message + "): usando o desenho por CPU.";
    }


    /// <summary>O movimento que a tela mostra: parado no M00, ainda o último da fixação de antes (a peça não foi virada).</summary>
    private static int ShownMove(ToolPath path, IMaterialSimulation s) =>
        path.StopAt(s.CurrentMoveIndex, s.ToolPosition) is null ? s.CurrentMoveIndex : s.CurrentMoveIndex - 1;

    /// <summary>Atualiza a cena 3D com a simulação (na fila de segundo plano, dona da cena) e tira a foto.</summary>
    private SceneSnapshot SceneOf(SimulationScene scene, IMaterialSimulation simulation, int move, bool section, ScenePalette palette, bool transparent, bool highDetail = false)
    {
        scene.QuarterSection = section;
        // DESK-3D-01 S4: HD como no web; sem HD, o desenho de sempre do desktop (tolerância 0 = perfil inteiro)
        scene.HighDetail = highDetail;
        scene.LatheTolerance = highDetail ? LatheToleranceHigh : 0;
        scene.TransparentMaterial = transparent;
        scene.Palette = palette;
        scene.Refresh();
        scene.SetTool(simulation.CurrentTool, simulation.ToolPosition, move);
        scene.SetCurrentMove(move);
        if (simulation.RapidCollisions.Count != _sceneCollisions)
        {
            _sceneCollisions = simulation.RapidCollisions.Count;
            scene.SetRapidCollisions(simulation.RapidCollisions);
        }

        return scene.Snapshot();
    }

    /// <summary>Monta o quadro (roda na fila de segundo plano). Reaproveita a imagem se nada mudou.</summary>
    private GraphicsFrame Capture(IMaterialSimulation simulation, ToolPath path, GraphicsViewKind view, bool flat, int generation,
        bool solid, bool section, HeightMap? map, TurningStock? turning, Bounds3 stockBounds)
    {
        SolidImage? image = null;
        TurningProfile? profile = null;

        if (flat && solid && view != GraphicsViewKind.Orbit3D && view.Camera() is { } camera)
        {
            var key = (generation, simulation.Version, view, section);
            if (_imageKey == key && _cachedImage is not null)
            {
                image = _cachedImage;
            }
            else
            {
                image = turning is not null
                    ? LatheSolidRenderer.Render(turning, camera, section, MaxImagePixels)
                    : map is not null ? MillSolidRenderer.Render(map, camera, MaxImagePixels) : null;
                _imageKey = key;
                _cachedImage = image;
            }
        }

        if (flat && turning is not null && view == GraphicsViewKind.LatheZX)
        {
            profile = new TurningProfile(turning.MinZ, turning.SliceLength, turning.Outer.ToArray(), turning.Inner.ToArray(), turning.InitialOuter)
            {
                Gaps = turning.GapOuter.IndexOfAnyExcept(0f) >= 0 ? (turning.GapInner.ToArray(), turning.GapOuter.ToArray()) : null,
            };
        }

        IReadOnlyList<int> collisions = simulation.RapidCollisions;
        ProgramFixture? stop = path.StopAt(simulation.CurrentMoveIndex, simulation.ToolPosition);
        ProgramFixture? fixture = path.FixtureAt(ShownMove(path, simulation));
        return new GraphicsFrame
        {
            Generation = generation,
            View = view,
            Image = image,
            Profile = profile,
            StockBounds = fixture?.Pose?.FromFirst(stockBounds) ?? stockBounds,
            Fixture = fixture,
            Stop = stop,
            ToolPosition = simulation.ToolPosition,
            ToolDiameter = simulation.CurrentToolDiameter,
            Tool = simulation.CurrentTool,
            MoveIndex = simulation.CurrentMoveIndex,
            MoveCount = path.Moves.Count,
            CurrentMove = simulation.CurrentMove,
            LineNumber = stop?.StopLine ?? simulation.CurrentLineNumber,
            IsFinished = simulation.IsFinished,
            Travelled = simulation.Travelled,
            Message = path.MessageAt(simulation.CurrentMoveIndex),
            CollisionLines = collisions.Select(simulation.RapidCollisionLine).Distinct().Take(6).ToArray(),
            CollisionCount = collisions.Count,
            CollisionMoves = [.. collisions],
            CollisionMoveLines = [.. collisions.Select(simulation.RapidCollisionLine)],
        };
    }

    private void ShowFrame(GraphicsFrame frame)
    {
        if (frame.Generation != _generation)
        {
            return; // quadro de um programa antigo
        }

        _lastFrame = frame;
        ShowFixture(frame.Fixture, frame.Stop);
        View.ShowFrame(frame, _fitOnNextFrame);
        if (frame.Scene is { } scene)
        {
            Gl.Show(scene);
            if (_fitOnNextFrame || !_glFitted)
            {
                _glFitted = true;
                Gl.Fit(_viewChoice);
            }
        }

        _fitOnNextFrame = false;

        // Trajetória: executado colorido, o resto apagado (no fim, tudo colorido)
        bool atEnd = frame.MoveIndex >= frame.MoveCount;
        (int, int)? pass = null;
        if (!atEnd && frame.MoveIndex > 0 && _passStarts.Length > 0)
        {
            int p = PathPasses.PassOf(_passStarts, frame.MoveIndex - 1);
            pass = (_passStarts[p], PathPasses.EndOf(_passStarts, p, frame.MoveCount));
        }

        if (View.IsVisible)
        {
            View.SetProgress(atEnd ? null : frame.MoveIndex, pass); // escondido, só ao voltar para o 2D (SetMode pede um quadro)
        }

        UpdateCoordinates(frame);
        UpdateRapidsButton(frame);

        if (_deferredTarget is { } target)
        {
            _deferredTarget = null;
            if (CncStudio.App.Account.LicenseGate.FullAccess)
            {
                Enqueue(s => s.RunToMove(target));
            }
        }

        // SIM-FLUIDA-01: com outro cálculo na fila (ex.: voltar ao início), o quadro do fim é antigo e não para o play
        if (frame.IsFinished && _pendingWork == 0)
        {
            Pause();
        }
    }

    /// <summary>SIM-FLUIDA-01: chegou ao fim pelo play ou pelo botão: o editor vai à última linha (ao editar o programa, não).</summary>
    private bool _reportEnd;

    /// <summary>SIM-FLUIDA-01: cálculo demorado com a simulação parada (ir ao fim, HD, saltos): mostra "Calculando…" até acabar.</summary>
    private readonly DispatcherTimer _busyTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };

    private void WatchBusy()
    {
        if (!_timer.IsEnabled && !_busyTimer.IsEnabled)
        {
            _busyTimer.Start();
        }
    }

    private void OnBusyTick(object? sender, EventArgs e)
    {
        bool busy = _pendingWork > 0 && !_timer.IsEnabled;
        BusyNote.IsVisible = busy;
        if (!busy)
        {
            _busyTimer.Stop();
        }
    }

    /// <summary>Dialeto do programa, para o painel do comando escrever os G (G99/G95…) como no controle.</summary>
    public CncStudio.Core.Dialects.Dialect PanelDialect { get; set; } = CncStudio.Core.Dialects.Dialect.Fanuc;

    /// <summary>Painel do comando sobre o gráfico (UI-C2).</summary>
    public ControlPanelOverlay CommandPanel => PanelOverlay;

    /// <summary>
    /// Painel do comando no ponto da simulação: a posição é a da ferramenta, também no meio do movimento (CODE-TELA-01), e a falta é
    /// até o fim dele; no fim do programa, todos os movimentos estão executados.
    /// </summary>
    private void UpdateCommandPanel(GraphicsFrame frame)
    {
        if (_path is not { } path || path.Moves.Count == 0)
        {
            PanelOverlay.Show(null);
            return;
        }

        int executed = frame.IsFinished ? path.Moves.Count : Math.Clamp(frame.MoveIndex, 0, path.Moves.Count);
        PanelOverlay.Show(CncStudio.Core.Panel.ControlPanel.At(path, executed, PanelDialect, frame.ToolPosition));
    }

    private void UpdateCoordinates(GraphicsFrame frame)
    {
        UpdateCommandPanel(frame);
        CultureInfo culture = CultureInfo.CurrentCulture;
        Point3 p = frame.ToolPosition;
        bool lathe = IsLatheProgram;

        XText.Text = lathe ? (p.X * 2).ToString("0.000", culture) + " Ø" : p.X.ToString("0.000", culture);
        YText.Text = p.Y.ToString("0.000", culture);
        ZText.Text = p.Z.ToString("0.000", culture);
        ToolText.Text = frame.Tool == 0 ? "—" : lathe ? $"T{frame.Tool}" : $"T{frame.Tool} Ø{frame.ToolDiameter:0.##}" + (FromCam(frame.Tool) ? " · do CAM" : "");
        LineText.Text = frame.LineNumber > 0 ? frame.LineNumber.ToString(culture) : "—";
        double total = _path?.TotalLength ?? 0;
        DistanceText.Text = PathMarks.FormatDistance(PathMarks.DisplayTravelled(frame.Travelled, total, frame.IsFinished), culture)
                            + " / " + PathMarks.FormatDistance(total, culture);

        if (frame.CurrentMove is { } move)
        {
            MotionText.Text = move.Motion switch
            {
                MotionMode.Rapid => "G00",
                MotionMode.Linear => "G01",
                MotionMode.ClockwiseArc => "G02",
                _ => "G03",
            };
            FeedText.Text = move.IsRapid ? "rápido"
                : _path is { } path && CncStudio.Core.Panel.ControlPanel.FeedPerTurn(path, move) is { } turn ? $"{turn.ToString("0.####", culture)} mm/rot"
                : $"{move.Feed:0} mm/min";
        }

        int pass = _passStarts.Length == 0 ? 0 : PathPasses.PassOf(_passStarts, Math.Min(frame.MoveIndex, Math.Max(0, frame.MoveCount - 1))) + 1;
        PassText.Text = _passStarts.Length == 0 ? "—" : $"{pass} / {_passStarts.Length}";

        // DESK-SIM-01 S3: a barra e o relógio em tempo de máquina (no play, o relógio do play; parado, o começo do movimento)
        double now = frame.IsFinished ? TotalTime : _timer.IsEnabled ? Math.Min(_playTime, TotalTime) : TimeAtMove(frame.MoveIndex);
        _updatingSlider = true;
        PositionSlider.Value = now;
        _updatingSlider = false;
        TimeText.Text = Clock(now) + " / " + Clock(TotalTime);

        string state = frame.IsFinished ? "Peça pronta (⏮ volta ao bruto)" : frame.Stop is not null ? $"Parado no M00 · {frame.MoveIndex} de {frame.MoveCount} movimentos feitos" : $"Movimento {frame.MoveIndex + 1} de {frame.MoveCount}";
        if (frame.CollisionCount > 0)
        {
            state = $"⚠ G00 dentro do material: linha(s) {string.Join(", ", frame.CollisionLines)}" +
                    (frame.CollisionCount > frame.CollisionLines.Length ? "…" : "") + " · " + state;
        }

        if (frame.Message is { } message)
        {
            state += $" · MSG: {message}";
        }

        string stock = Stock is not null && (Stock.Machine == MachineKind.Lathe) == lathe ? "bruto informado" : "bruto automático";
        StatusText.Text = $"{state} · {stock}";

        bool atEnd = frame.IsFinished && _reportEnd;
        _reportEnd &= !frame.IsFinished;
        if (frame.LineNumber > 0 && frame.LineNumber != _lastReportedLine && (!frame.IsFinished || atEnd) && (!_quietLine || atEnd))
        {
            _lastReportedLine = frame.LineNumber;
            LineReached?.Invoke(this, frame.LineNumber);
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        _quietLine = false; // atalhos do play são da pessoa (DESK-CICLOS-01)
        if (e.Key == Key.Escape && MeasureToggle.IsChecked == true)
        {
            MeasureToggle.IsChecked = false;
            e.Handled = true;
        }
        else if (e.Key == Key.Space)
        {
            if (_timer.IsEnabled) Pause(); else Play();
            e.Handled = true;
        }

        base.OnKeyDown(e);
    }
}
