using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using CncStudio.App.Graphics;
using CncStudio.Core;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Dialects;
using CncStudio.Core.Geometry;
using CncStudio.Core.Rendering;
using CncStudio.Core.Scene;
using CncStudio.Core.Trajectory;

namespace CncStudio.App.Modules;

/// <summary>
/// Vista 3D do Trabalho fresa (UX-04d): bruto inteiro, peça (contornos em Z 0), trajetória e eixos do zero,
/// SEM remover material (a simulação fica no Casillas Code). Barra de chips em cima, à esquerda; a cena vem do
/// Core (<see cref="CamJobScene"/>). Não promete colisão.
/// </summary>
public sealed class MillJobSceneView : Grid
{
    private readonly GlSceneView _gl = new() { ShowPath = true, ShowRapids = true };
    private readonly TextBlock _status = new()
    {
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
        TextAlignment = TextAlignment.Center,
        TextWrapping = TextWrapping.Wrap,
        Opacity = 0.7,
        Margin = new Thickness(24),
        IsVisible = false,
    };

    private readonly WrapPanel _bar = new()
    {
        Orientation = Orientation.Horizontal,
        HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Top,
        ItemSpacing = 6,
        LineSpacing = 6,
    };

    private readonly Button _stockChip = Chip();
    private readonly Button _partChip = Chip();
    private readonly Button _paintChip = Chip();
    private readonly ToggleButton _edgesChip = Toggle("Arestas", "Mostra as quinas do bruto.");
    private readonly ToggleButton _pathChip = Toggle("Trajetória", "Mostra a trajetória da operação escolhida e das que estão com o olho aceso.");
    private readonly ToggleButton _rapidsChip = Toggle("Rápidos", "Mostra os rápidos G00 (amarelo).");
    private readonly ToggleButton _axesChip = Toggle("Eixos do zero", "Setas no zero da peça escolhido no cartão Zero (G5x da fixação): X vermelho, Y verde, Z azul. Só visualização: não verifica colisão nem simula.");

    private readonly ToggleButton _drawingChip = Toggle("Desenho 2D", DrawingTip);
    private const string DrawingTip = "Mostra os contornos do desenho por cima da peça.";

    // CAM-VISTA3D-01: legenda das cores da trajetória
    private readonly Border _legend = new()
    {
        HorizontalAlignment = HorizontalAlignment.Left,
        Background = Brush.Parse("#cc131922"),
        CornerRadius = new CornerRadius(6),
        Padding = new Thickness(8, 3),
        IsHitTestVisible = false,
    };

    private readonly StackPanel _legendKeys = new() { Orientation = Orientation.Horizontal, Spacing = 12 };
    private readonly StackPanel _leftoverKeys = new() { Orientation = Orientation.Horizontal, Spacing = 12 };
    private readonly Panel _pathKeys;
    private readonly TextBlock _legendHint = new() { FontSize = 11, Foreground = CamColors.MutedBrush, Text = "Escolha uma operação para ver a trajetória dela." };

    private CamViewOptions _options = CamViewOptions.Default;
    private StockSolid? _stock;
    private IReadOnlyList<Contour> _contours = [];
    private IReadOnlyList<CamOperationPath> _paths = [];
    private HashSet<int> _shown = [];
    private Point3 _zero;
    private int _generation;
    private bool _fitted;

    /// <summary>Id da malha da peça STEP na cena.</summary>
    private const string PartId = "peca-step";

    private int _partVersion = 1;

    // CAM-STOCK-02: bruto depois de uma operação (malha do material, no referencial do programa); null = o bruto inteiro de antes
    private IReadOnlyList<SceneObjectState>? _material;
    private Point3 _materialZero;
    private int _materialVersion = 1;

    // CAM-STOCK-03b e CAM-SOBRA-01: gouge e sobra sobre o material (malhas de cor, no referencial do programa); null = sem cores
    private CamLeftoverScene? _compare;
    private Point3 _compareZero;
    private int _compareVersion = 1;

    private readonly StackPanel _stepBar = new()
    {
        Orientation = Orientation.Horizontal,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Bottom,
        Margin = new Thickness(8),
        Spacing = 2,
        IsVisible = false,
    };

    private readonly ToggleButton _whole = StepButton("Bruto inteiro", "Mostra o bruto antes de qualquer operação.");
    private readonly ToggleButton _before = StepButton("Antes da operação", "Mostra o bruto antes da operação escolhida.");
    private readonly ToggleButton _after = StepButton("Depois da operação", "Mostra o bruto depois da operação escolhida.");
    private readonly ToggleButton _leftoverChip = StepButton("Ver sobra", LeftoverTip);
    private readonly Border _stepLine = new() { Width = 1, Margin = new Thickness(4, 3), Background = Brush.Parse("#3a3f47") };
    private bool _failed;
    private bool _syncing;

    public MillJobSceneView()
    {
        Children.Add(_gl);
        Children.Add(_status);
        _legendKeys.Children.Add(LegendKey("Corte", ScenePalette.Realistic.FeedPath, dashed: false));
        _legendKeys.Children.Add(LegendKey("Entrada", ScenePalette.Realistic.EntryPath, dashed: false));
        _legendKeys.Children.Add(LegendKey("Rápido", ScenePalette.Realistic.RapidPath, dashed: true));
        _pathKeys = new Panel { Children = { _legendKeys, _legendHint } };
        _leftoverKeys.Children.Add(LegendKey("Sobra", CamColors.Leftover, dashed: false));
        _leftoverKeys.Children.Add(LegendKey("Sobremetal programado", CamColors.ProgrammedStock, dashed: false));
        _leftoverKeys.Children.Add(LegendKey("Corte além da peça", JobView.GougeColor, dashed: false));
        _legend.Child = _pathKeys;
        Children.Add(new StackPanel
        {
            // à direita fica o botão 3D da vista
            Margin = new Thickness(8, 8, 64, 8),
            Spacing = 6,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Children = { _bar, _banner, _inspectPill, _legend },
        });
        _stepBar.Children.Add(_whole);
        _stepBar.Children.Add(_before);
        _stepBar.Children.Add(_after);
        _stepBar.Children.Add(_stepLine);
        _stepBar.Children.Add(_leftoverChip);
        _leftoverChip.Click += (_, _) =>
        {
            if (!_syncing)
            {
                LeftoverToggled?.Invoke(this, _leftoverChip.IsChecked == true);
            }
        };
        Children.Add(new Border
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(8),
            Padding = new Thickness(3),
            CornerRadius = new CornerRadius(6),
            Background = Brush.Parse("#e61b1d22"),
            BorderBrush = Brush.Parse("#2c3037"),
            BorderThickness = new Thickness(1),
            Child = _stepBar,
            [!IsVisibleProperty] = _stepBar[!IsVisibleProperty],
        });
        Children.Add(_regionLegend);
        Children.Add(_inspect = new InspectOverlay(_gl));
        Children.Add(_hoverLabel);
        Children.Add(_axisLabels = new AxisLabelOverlay(_gl));
        _whole.Click += (_, _) => PickStep(StockStep.Whole);
        _before.Click += (_, _) => PickStep(StockStep.Before);
        _after.Click += (_, _) => PickStep(StockStep.After);
        SyncSteps();
        _gl.Failed += (_, message) =>
        {
            _failed = true;
            _gl.IsVisible = false;
            _bar.IsVisible = false;
            _legend.IsVisible = false;
            _regionLegend.IsVisible = false;
            _status.Text = "3D pela placa de vídeo indisponível (" + message + "). Use a vista 2D.";
            _status.IsVisible = true;
        };

        _bar.Children.Add(_stockChip);
        _bar.Children.Add(_partChip);
        _bar.Children.Add(_paintChip);
        _bar.Children.Add(_edgesChip);
        _bar.Children.Add(_pathChip);
        _bar.Children.Add(_rapidsChip);
        _bar.Children.Add(_axesChip);
        _bar.Children.Add(_drawingChip);

        _stockChip.Flyout = Menu(
            ("Sólido", () => Set(_options with { Stock = StockDisplay.Solid }), () => _options.Stock == StockDisplay.Solid, null),
            ("Transparente", () => Set(_options with { Stock = StockDisplay.Transparent }), () => _options.Stock == StockDisplay.Transparent, null),
            ("Oculto", () => Set(_options with { Stock = StockDisplay.Hidden }), () => _options.Stock == StockDisplay.Hidden, null));
        // CAM-ILHAS-02: com peça STEP, Sólida e Transparente valem; só com contornos 2D ficam apagadas com a dica
        Func<string?> noSolid = () => _part is null ? CamViewOptions.MissingPartHeight : null;
        _partChip.Flyout = Menu(
            ("Sólida", () => Set(_options with { Part = PartDisplay.Solid }), () => ShownPart == PartDisplay.Solid, noSolid),
            ("Transparente", () => Set(_options with { Part = PartDisplay.Transparent }), () => ShownPart == PartDisplay.Transparent, noSolid),
            ("Aramado", () => Set(_options with { Part = PartDisplay.Wireframe }), () => ShownPart == PartDisplay.Wireframe, null),
            ("Oculta", () => Set(_options with { Part = PartDisplay.Hidden }), () => _options.Part == PartDisplay.Hidden, null));

        _paintChip.Flyout = Menu(
            ("Superfície", () => Set(_options with { RemovedVolume = false }), () => !_options.RemovedVolume, null),
            ("Volume", () => Set(_options with { RemovedVolume = true }), () => _options.RemovedVolume, null),
            ("Só a operação escolhida", () => Set(_options with { PaintAll = false }), () => !_options.PaintAll, null),
            ("Todas as operações", () => Set(_options with { PaintAll = true }), () => _options.PaintAll, null));
        ((MenuFlyout)_paintChip.Flyout).Items.Insert(2, new Separator());
        ToolTip.SetTip(_paintChip, "O que é pintado: a superfície que a operação deixou ou o volume que ela tirou; só a escolhida ou todas juntas, cada uma na cor dela. Usa o Bruto por operação.");

        _edgesChip.IsCheckedChanged += (_, _) => FromToggle(o => o with { Edges = _edgesChip.IsChecked == true });
        _pathChip.IsCheckedChanged += (_, _) => FromToggle(o => o with { Path = _pathChip.IsChecked == true });
        _rapidsChip.IsCheckedChanged += (_, _) => FromToggle(o => o with { Rapids = _rapidsChip.IsChecked == true });
        _drawingChip.IsCheckedChanged += (_, _) => FromToggle(o => o with { Drawing = _drawingChip.IsChecked == true });
        _axesChip.IsCheckedChanged += (_, _) => FromToggle(o => o with { Axes = _axesChip.IsChecked == true });
        SyncChips();
    }

    /// <summary>Escolhas dos chips (vêm do config do app; não vão para o .casillas-job).</summary>
    public CamViewOptions Options
    {
        get => _options;
        set
        {
            _options = value;
            SyncChips();
            Rebuild();
        }
    }

    /// <summary>Avisa quando o usuário muda um chip (para guardar no config).</summary>
    public event EventHandler<CamViewOptions>? OptionsChanged;

    /// <summary>Qual bruto a barra de baixo pede (CAM-STOCK-02): inteiro, antes ou depois da operação escolhida.</summary>
    public StockStep Step { get; private set; } = StockStep.After;

    /// <summary>A barra de baixo mudou o passo do bruto.</summary>
    public event EventHandler<StockStep>? StepChanged;

    /// <summary>Mostra ou esconde a barra Bruto inteiro, Antes e Depois (só com bruto por operação ligado e uma operação escolhida).</summary>
    public bool StepBarVisible
    {
        get => _stepBar.IsVisible;
        set
        {
            _stepBar.IsVisible = value && !_failed;
            PlaceRegionLegend();
        }
    }

    /// <summary>Os três passos do bruto (só com uma operação escolhida); "Ver sobra" fica sempre na barra.</summary>
    public bool StepsVisible
    {
        get => _whole.IsVisible;
        set => _whole.IsVisible = _before.IsVisible = _after.IsVisible = _stepLine.IsVisible = value;
    }

    /// <summary>
    /// Material do bruto depois de uma operação (CAM-STOCK-02), no referencial do programa; <paramref name="zero"/> o leva ao
    /// referencial do desenho, como a trajetória. Null volta ao bruto inteiro de antes. Só mostra: simulação é verificação.
    /// </summary>
    public void SetMaterial(IReadOnlyList<SceneObjectState>? material, Point3 zero)
    {
        if (material is null && _material is null)
        {
            return;
        }

        _material = material;
        _materialZero = zero;
        _materialVersion++;
        SyncChips();
        Rebuild();
    }

    /// <summary>O botão "Ver sobra" da barra foi ligado ou desligado (CAM-SOBRA-01).</summary>
    public event EventHandler<bool>? LeftoverToggled;

    private const string LeftoverTip = "Deixa peça e operações em cinza e pinta a sobra (magenta), o sobremetal programado (bege) e o corte além da peça (vermelho). Verificação indicativa, nunca garantia.";

    /// <summary>Estado do botão "Ver sobra" (sem avisar de volta) e se ele pode ser usado; <paramref name="why"/> é a dica quando não pode.</summary>
    public void SyncLeftoverChip(bool on, bool enabled, string? why)
    {
        _syncing = true;
        _leftoverChip.IsChecked = on && enabled;
        _leftoverChip.IsEnabled = enabled;
        ToolTip.SetShowOnDisabled(_leftoverChip, true);
        ToolTip.SetTip(_leftoverChip, enabled ? LeftoverTip : why);
        _syncing = false;
    }

    /// <summary>A vista de antes de "Ver sobra": volta ao desligar. Null = modo desligado.</summary>
    private CamViewOptions? _optionsBefore;
    private SceneCamera? _cameraBefore;

    /// <summary>
    /// CAM-SOBRA-01: liga a vista da sobra. O bruto fica sólido e o resto some; os chips continuam valendo, mas o que mudar neles aqui não
    /// é guardado.
    /// </summary>
    public bool LeftoverMode
    {
        get => _optionsBefore is not null;
        set
        {
            if (value == LeftoverMode)
            {
                return;
            }

            if (value)
            {
                _optionsBefore = _options;
                _options = _options with { Stock = StockDisplay.Solid, Part = PartDisplay.Hidden, Path = false, Edges = false, Axes = false, Drawing = false, PaintAll = false };
            }
            else
            {
                _options = _optionsBefore!;
                _optionsBefore = null;
                if (_cameraBefore is { } camera)
                {
                    _gl.Camera = camera;
                    _cameraBefore = null;
                }
            }

            SyncChips();
            Rebuild();
        }
    }

    /// <summary>"Ver no 3D" da sobra: enquadra a caixa (referencial do desenho). Ao desligar "Ver sobra", a câmera volta.</summary>
    public void LookAt(Bounds3 box)
    {
        _cameraBefore ??= _gl.Camera;
        _gl.Fit(box, SceneView.Isometric);
        // mais de cima que a isométrica: a sobra costuma estar no pé de uma parede
        _gl.Camera = _gl.Camera with { Elevation = 52 };
    }

    /// <summary>
    /// CAM-STOCK-03b: cores do gouge e da sobra sobre o material (malhas, no referencial do programa); <paramref name="zero"/>
    /// as leva ao referencial do desenho, como o material. Null apaga. Só mostra.
    /// </summary>
    public void SetCompare(CamLeftoverScene? overlay, Point3 zero)
    {
        if (overlay is null && _compare is null)
        {
            return;
        }

        _compare = overlay;
        _compareZero = zero;
        _compareVersion++;
        Rebuild();
    }

    /// <summary>Escolhe o passo do bruto por fora (botões Ver antes e Ver depois das propriedades).</summary>
    public void ChooseStep(StockStep step) => PickStep(step);

    private void PickStep(StockStep step)
    {
        Step = step;
        SyncSteps();
        StepChanged?.Invoke(this, step);
    }

    private void SyncSteps()
    {
        _whole.IsChecked = Step == StockStep.Whole;
        _before.IsChecked = Step == StockStep.Before;
        _after.IsChecked = Step == StockStep.After;
    }

    /// <summary>
    /// Lê a trajetória do programa (segundo plano) e mostra bruto, peça e trajetória sem simular. <paramref name="operations"/>: índice e
    /// nome das operações que estão no programa, na ordem; <paramref name="surfaces"/>: as que cortam subindo e descendo (3D e cilindro).
    /// </summary>
    public async void Render(string program, Dialect dialect, StockSolid? stock, IReadOnlyList<Contour> contours, IReadOnlyList<(int Index, string Name)> operations, IReadOnlySet<int> surfaces, Point3 zero = default)
    {
        int generation = ++_generation;
        _zero = zero;
        _stock = stock;
        _contours = contours;
        if (_failed)
        {
            return;
        }

        IReadOnlyList<CamOperationPath> paths = [];
        if (!string.IsNullOrWhiteSpace(program))
        {
            try
            {
                paths = await Task.Run(() => CamOperationPaths.Split(ProgramAnalyzer.Analyze(program, dialect).ToolPath,
                    CamOperationPaths.Starts(program, operations, dialect == Dialect.Siemens), surfaces));
            }
            catch (Exception)
            {
                paths = []; // sem trajetória: bruto e peça continuam na tela
            }

            if (generation != _generation)
            {
                return; // chegou uma versão mais nova
            }
        }

        _paths = paths;
        _status.IsVisible = false;
        _gl.IsVisible = true;
        Rebuild();
        if (!_fitted)
        {
            _fitted = true;
            // espera o controle ter tamanho antes de enquadrar
            Dispatcher.UIThread.Post(() => _gl.Fit(SceneView.Isometric), DispatcherPriority.Background);
        }
    }

    /// <summary>CAM-VISTA3D-01: operações com a trajetória na tela (a escolhida e as de olho aceso). Não mexe no programa.</summary>
    public void SetShown(IEnumerable<int> operations)
    {
        HashSet<int> shown = [.. operations];
        if (!shown.SetEquals(_shown))
        {
            _shown = shown;
            Rebuild();
        }
    }

    /// <summary>Enquadra de novo (vista pronta).</summary>
    public void Fit(SceneView view) => _gl.Fit(view);

    /// <summary>Clique na vista 3D (raio na cena), para escolher faces da peça STEP (M3D-2).</summary>
    public event EventHandler<SceneClickEventArgs>? SceneClicked
    {
        add => _gl.SceneClicked += value;
        remove => _gl.SceneClicked -= value;
    }

    /// <summary>CAM-GEOM-01: o mouse sobre a vista (null = saiu), para acender a geometria embaixo dele.</summary>
    public event EventHandler<SceneClickEventArgs?>? SceneHovered
    {
        add => _gl.SceneHovered += value;
        remove => _gl.SceneHovered -= value;
    }

    // CAM-GEOM-01: o que está sob o mouse, em branco, por cima da cena pronta (não refaz a cena)
    private SceneSnapshot? _scene;
    private readonly InspectOverlay _inspect;
    private readonly Border _inspectPill = InspectOverlay.Pill();
    private SolidMesh? _measuredFaces;
    private float[] _measuredLines = [];
    private int _measuredVersion;

    /// <summary>Etiqueta "Inspecionar ligado".</summary>
    public bool Inspecting
    {
        set => _inspectPill.IsVisible = value;
    }

    /// <summary>Inspecionar: pinta de azul a geometria medida e mostra o quadro; <paramref name="facts"/> null apaga.</summary>
    public void SetInspect(IReadOnlyCollection<int> triangles, IEnumerable<IReadOnlyList<Point3>> lines, InspectFacts? facts, Point3 at = default, InspectGap? gap = null, string? note = null)
    {
        _inspect.Show(facts, at, gap, note);
        float[] segments = Segments(lines);
        if (triangles.Count > 0 || segments.Length > 0 || _measuredFaces is not null || _measuredLines.Length > 0)
        {
            _measuredFaces = triangles.Count > 0 ? _part?.Subset(triangles).ToSolidMesh(Linear(CamColors.Measured)) : null;
            _measuredLines = segments;
            _measuredVersion++;
            Present();
        }
    }

    /// <summary>Botão direito parado na vista.</summary>
    public event EventHandler? MenuRequested
    {
        add => _gl.MenuRequested += value;
        remove => _gl.MenuRequested -= value;
    }

    /// <summary>Enquadra a peça sem girar a vista.</summary>
    public void FramePart()
    {
        if (_part is { } part)
        {
            _gl.Frame(part.Bounds);
        }
        else
        {
            _gl.Fit(SceneView.Isometric);
        }
    }

    private readonly AxisLabelOverlay _axisLabels;
    private float[] _axisLines = [];
    private IReadOnlyList<(float[] Positions, uint Color)> _sideLines = [];

    /// <summary>Lote B2: linha de giro do 4º eixo, seta do sentido positivo e o rótulo com o centro. Vazio apaga. Só mostra.</summary>
    public void SetRotaryAxis(IEnumerable<IReadOnlyList<Point3>> lines, IReadOnlyList<(Point3 At, string Text)> labels,
        IReadOnlyList<(IReadOnlyList<IReadOnlyList<Point3>> Lines, uint Color)>? sides = null)
    {
        _axisLines = Segments(lines);
        _sideLines = [.. (sides ?? []).Select(s => (Segments(s.Lines), s.Color))];
        _axisLabels.Show(labels);
        Rebuild();
    }

    private SolidMesh? _hoverFaces;
    private float[] _hoverLines = [];
    private int _hoverVersion;
    private readonly Border _hoverLabel = new()
    {
        HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Top,
        Background = Brush.Parse("#f014161b"),
        BorderBrush = CamColors.HoverBrush,
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(5),
        Padding = new Thickness(8, 3),
        IsHitTestVisible = false,
        IsVisible = false,
        Child = new TextBlock { FontSize = 12, FontWeight = FontWeight.SemiBold, Foreground = CamColors.TextBrush },
    };

    private readonly Border _banner = new()
    {
        HorizontalAlignment = HorizontalAlignment.Left,
        Background = Brush.Parse("#f014161b"),
        BorderBrush = CamColors.AccentBrush,
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(5),
        Padding = new Thickness(8, 4),
        IsHitTestVisible = false,
        IsVisible = false,
        Child = new TextBlock { FontSize = 12, FontWeight = FontWeight.SemiBold, Foreground = CamColors.AccentTextBrush },
    };

    /// <summary>
    /// Acende em branco o que está sob o mouse (triângulos da peça e linhas), com a etiqueta ao lado do mouse ou, sem ele, do ponto
    /// <paramref name="anchor"/> da peça. Vazio apaga. Não aparece em "Ver sobra" nem com a peça oculta.
    /// </summary>
    public void SetHover(IReadOnlyCollection<int> triangles, IEnumerable<IReadOnlyList<Point3>> lines, string label = "", Point? mouse = null, Point3 anchor = default)
    {
        bool on = !LeftoverMode && _part is not null && ShownPart != PartDisplay.Hidden;
        float[] segments = on ? Segments(lines) : [];
        bool any = on && (triangles.Count > 0 || segments.Length > 0);
        if (any || _hoverFaces is not null || _hoverLines.Length > 0)
        {
            _hoverFaces = any && triangles.Count > 0 ? _part!.Subset(triangles).ToSolidMesh(Linear(CamColors.Hover)) : null;
            _hoverLines = segments;
            _hoverVersion++;
            Present();
        }

        ((TextBlock)_hoverLabel.Child!).Text = label;
        _hoverLabel.IsVisible = any && label.Length > 0;
        if (_hoverLabel.IsVisible)
        {
            MoveHoverLabel(mouse ?? _gl.ToScreen(anchor) ?? default);
        }
    }

    /// <summary>Leva a etiqueta para perto do mouse, sem sair da vista.</summary>
    public void MoveHoverLabel(Point at)
    {
        _hoverLabel.Measure(Size.Infinity);
        Size size = _hoverLabel.DesiredSize.Deflate(_hoverLabel.Margin);
        _hoverLabel.Margin = new Thickness(
            Math.Clamp(at.X + 14, 0, Math.Max(0, Bounds.Width - size.Width)), Math.Clamp(at.Y + 18, 0, Math.Max(0, Bounds.Height - size.Height)), 0, 0);
    }

    /// <summary>Faixa no alto da vista enquanto a tela espera um clique na peça (null = sem faixa).</summary>
    public string? Banner
    {
        set
        {
            _banner.IsVisible = value is not null;
            ((TextBlock)_banner.Child!).Text = value ?? "";
            Rebuild(); // a legenda dá lugar à faixa
        }
    }

    /// <summary>A cena pronta, com o que está sob o mouse por cima.</summary>
    private void Present()
    {
        if (_scene is not { } scene)
        {
            return;
        }

        if (_measuredFaces is { } blue)
        {
            scene = scene with { Objects = [.. scene.Objects, new SceneObjectState(PartId + "/medida", SceneRole.PaintedFace, blue, _measuredVersion, Point3.Origin, true)] };
        }

        if (_measuredLines.Length > 0)
        {
            scene = scene with { Lines = [.. scene.Lines, new SceneLinesState(SceneRole.Highlight, _measuredLines, CamColors.Measured)] };
        }

        if (_hoverFaces is { } faces)
        {
            scene = scene with { Objects = [.. scene.Objects, new SceneObjectState(PartId + "/mouse", SceneRole.PaintedFace, faces, _hoverVersion, Point3.Origin, true)] };
        }

        if (_hoverLines.Length > 0)
        {
            scene = scene with { Lines = [.. scene.Lines, new SceneLinesState(SceneRole.Highlight, _hoverLines, CamColors.Hover)] };
        }

        _gl.Show(scene);
    }

    private TriangleMesh? _part;
    private int[] _selected = [];
    private float[] _edgeLines = [];

    private int[] _doneFaces = [];
    private int[] _elsewhereFaces = [];
    private bool _hasRegions;

    /// <summary>CAM-ASSIST-01: a legenda das regiões, embaixo à esquerda.</summary>
    private readonly RegionLegend _regionLegend = new() { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, IsVisible = false };

    /// <summary>Triângulos das regiões já usinadas (verde) e das que pedem outra fixação (amarelo). Vale no próximo <see cref="SetPart"/>.</summary>
    public void SetRegions(bool any, int[] done, int[] elsewhere) => (_hasRegions, _doneFaces, _elsewhereFaces) = (any, done, elsewhere);

    /// <summary>A legenda aparece com as cores e sobe quando a barra do bruto está embaixo dela.</summary>
    private void PlaceRegionLegend()
    {
        _regionLegend.IsVisible = _hasRegions && !_failed && !LeftoverMode && ShownPart != PartDisplay.Hidden;
        _regionLegend.Margin = new Thickness(8, 8, 8, _stepBar.IsVisible ? 76 : 8);
    }

    private int[] _operationFaces = [];
    private float[] _operationLines = [];
    private uint _operationColor;
    private SolidMesh? _region;
    private bool _regionIsVolume;
    private Point3 _regionZero;

    /// <summary>
    /// CAM-VISTA3D-01: o que pintar da operação escolhida, na cor dela: a região de onde ela tirou material (<paramref name="region"/>, no
    /// referencial do programa, levada ao do desenho por <paramref name="zero"/>), triângulos da peça STEP e linhas (arestas ou contornos).
    /// Vale no próximo <see cref="SetPart"/>.
    /// </summary>
    public void SetOperation(IEnumerable<int> triangles, IEnumerable<IReadOnlyList<Point3>> lines, uint color, SolidMesh? region = null, Point3 zero = default, bool volume = false)
    {
        _regionIsVolume = volume;
        _region = region;
        _regionZero = zero;
        _operationFaces = [.. triangles];
        _operationLines = Segments(lines);
        _operationColor = color;
    }

    private static float[] Segments(IEnumerable<IReadOnlyList<Point3>> chains)
    {
        var segs = new List<float>();
        foreach (IReadOnlyList<Point3> chain in chains)
        {
            for (int k = 0; k + 1 < chain.Count; k++)
            {
                segs.AddRange([(float)chain[k].X, (float)chain[k].Y, (float)chain[k].Z, (float)chain[k + 1].X, (float)chain[k + 1].Y, (float)chain[k + 1].Z]);
            }
        }

        return [.. segs];
    }

    /// <summary>
    /// Peça STEP do Trabalho já na posição (M3D-1) e os triângulos das faces escolhidas (laranja). Null = sem peça 3D (só os contornos).
    /// Só mostra: não verifica colisão nem simula.
    /// </summary>
    public void SetPart(TriangleMesh? part, IReadOnlyCollection<int> selectedTriangles, IReadOnlyList<IReadOnlyList<Point3>>? edges = null)
    {
        _edgeLines = Segments(edges ?? []);

        bool newPart = part is not null && !ReferenceEquals(part, _part);
        _part = part;
        _selected = [.. selectedTriangles];
        SyncChips();
        Rebuild();
        if (newPart)
        {
            // DESK-01: peça nova enquadrada (antes o 3D abria no tamanho do bruto ou dos contornos e cortava a peça)
            Dispatcher.UIThread.Post(() => _gl.Fit(SceneView.Isometric), DispatcherPriority.Background);
        }
    }

    private (float[] Positions, uint Color)[] _loops = [];

    /// <summary>
    /// CAM-ILHAS-02: laços da face do bolsão automático, cada um na cor do papel (ilha, ignorado, borda aberta, misto).
    /// Linhas por cima de tudo; vazio apaga. Só mostra.
    /// </summary>
    public void SetLoops(IReadOnlyList<(IReadOnlyList<Point3> Points, uint Color)> loops)
    {
        _loops = [.. loops.GroupBy(l => l.Color).Select(g =>
        {
            var segs = new List<float>();
            foreach ((IReadOnlyList<Point3> pts, uint _) in g)
            {
                for (int k = 0; k < pts.Count; k++)
                {
                    Point3 a = pts[k], b = pts[(k + 1) % pts.Count];
                    // um fio acima da face, para não sumir dentro dela
                    segs.AddRange([(float)a.X, (float)a.Y, (float)(a.Z + 0.05), (float)b.X, (float)b.Y, (float)(b.Z + 0.05)]);
                }
            }

            return (segs.ToArray(), g.Key);
        })];
        Rebuild();
    }

    /// <summary>Modo da peça na tela: com o bruto de uma operação na tela, a peça sólida vira transparente para não esconder o material.</summary>
    private PartDisplay ShownPart
    {
        get
        {
            PartDisplay mode = _options.EffectivePart(hasSolidPart: _part is not null);
            return mode == PartDisplay.Solid && (_material is not null || _banner.IsVisible) && _part is not null ? PartDisplay.Transparent : mode;
        }
    }

    /// <summary>Opacidade da peça transparente e do aramado da peça STEP (as arestas continuam desenhadas).</summary>
    private const float PartTransparentOpacity = 0.3f, PartWireOpacity = 0.06f;

    /// <summary>
    /// A luz do 3D lê a cor da malha como linear e clareia o resultado; convertida antes, a face sai na cor cheia, a mesma das linhas.
    /// </summary>
    internal static uint Linear(uint rgb)
    {
        static uint One(uint c) => (uint)Math.Min(255, Math.Round(1.4 * 255 * Math.Pow(c / 255.0, 2.2))); // 1,4: o que a luz tira de uma face de topo
        return (One((rgb >> 16) & 0xFF) << 16) | (One((rgb >> 8) & 0xFF) << 8) | One(rgb & 0xFF);
    }

    private void Rebuild()
    {
        if (_failed)
        {
            return;
        }

        SceneSnapshot scene = CamJobScene.BuildResolved(_stock, _contours, null, _options, hasSolidPart: _part is not null, zero: _zero, operations: _paths, shown: _shown);
        if (_material is { } material && _options.Stock != StockDisplay.Hidden)
        {
            // CAM-STOCK-02: o material simulado no lugar do bloco inteiro (mesma posição: programa + zero)
            var objects = scene.Objects.Where(o => o.Id != CamJobScene.StockId).ToList();
            Point3 shift = new(_materialZero.X, _materialZero.Y, _materialZero.Z);
            Bounds3 b = scene.Bounds;
            foreach (SceneObjectState m in material)
            {
                objects.Add(m with { Id = "bruto-passo/" + m.Id, Version = _materialVersion, Offset = shift });
            }

            scene = scene with { Objects = objects, Bounds = b };
        }
        if (_compare is { } overlay && _material is not null)
        {
            var objects = scene.Objects.ToList();
            Point3 shift = new(_compareZero.X, _compareZero.Y, _compareZero.Z);
            foreach (SceneObjectState m in overlay.Objects)
            {
                objects.Add(m with { Id = "compara/" + m.Id, Version = _compareVersion, Offset = shift });
            }

            scene = scene with { Objects = objects };
            if (overlay.Outline.Length > 0)
            {
                var outline = new float[overlay.Outline.Length];
                for (int k = 0; k < outline.Length; k++)
                {
                    outline[k] = overlay.Outline[k] + (float)(k % 3 == 0 ? shift.X : k % 3 == 1 ? shift.Y : shift.Z);
                }

                scene = scene with { Lines = [.. scene.Lines, new SceneLinesState(SceneRole.Highlight, outline, CamColors.LeftoverEdge)] };
            }
        }

        PartDisplay partMode = ShownPart;
        if (_part is { TriangleCount: > 0 } part && partMode != PartDisplay.Hidden)
        {
            // peça STEP: sólida (papel de fixação, opaca mesmo com o bruto transparente), transparente sobre o material ou quase
            // invisível no aramado (papel peça, CAM-ILHAS-02); faces escolhidas em laranja, sempre opacas
            SceneRole role = partMode == PartDisplay.Solid ? SceneRole.Fixture : SceneRole.Part;
            var objects = scene.Objects.ToList();
            // CAM-VISTA3D-01: as faces da operação escolhida na cor dela; as que estão sendo escolhidas agora (laranja) vencem
            int[] operation = LeftoverMode ? [] : [.. _operationFaces.Except(_selected)];
            (int[] Triangles, uint Color, string Id)[] marks = LeftoverMode ? [] : [(_doneFaces, RegionLegend.Done, "/usinado"), (_elsewhereFaces, RegionLegend.Elsewhere, "/outra")];
            int[] painted = [.. operation, .. _selected, .. marks.SelectMany(p => p.Triangles)];
            objects.Add(new SceneObjectState(PartId, role, (painted.Length == 0 ? part : part.Subset(painted, invert: true)).ToSolidMesh(Linear(CamColors.PartBase)), _partVersion, Point3.Origin, true));
            foreach ((int[] triangles, uint color, string id) in marks.Where(p => p.Triangles.Length > 0))
            {
                objects.Add(new SceneObjectState(PartId + id, SceneRole.PaintedFace, part.Subset(triangles).ToSolidMesh(Linear(color)), _partVersion, Point3.Origin, true));
            }

            if (operation.Length > 0)
            {
                objects.Add(new SceneObjectState(PartId + "/operacao", SceneRole.PaintedFace, part.Subset(operation).ToSolidMesh(Linear(_operationColor)), _partVersion, Point3.Origin, true));
            }

            if (_selected.Length > 0)
            {
                objects.Add(new SceneObjectState(PartId + "/selecao", SceneRole.PaintedFace, part.Subset(_selected).ToSolidMesh(Linear(0xFF9F1C)), _partVersion, Point3.Origin, true));
            }

            Bounds3 b = scene.Bounds.Include(part.Bounds.Min).Include(part.Bounds.Max);
            scene = scene with
            {
                Objects = objects,
                Bounds = b,
                PartOpacity = partMode == PartDisplay.Wireframe ? PartWireOpacity : PartTransparentOpacity,
            };
            if (_edgeLines.Length > 0)
            {
                scene = scene with { Lines = [.. scene.Lines, new SceneLinesState(SceneRole.Highlight, _edgeLines, 0xFF9F1C)] };
            }
        }

        // em "Ver sobra" a operação não pinta nada: a sobra é a única cor forte
        if (!LeftoverMode && _region is { } region)
        {
            scene = scene with { Objects = [.. scene.Objects, new SceneObjectState("operacao/regiao", _regionIsVolume ? SceneRole.RemovedVolume : SceneRole.PaintedFace, region, 0, new(_regionZero.X, _regionZero.Y, _regionZero.Z), true)] };
        }

        if (!LeftoverMode && _operationLines.Length > 0)
        {
            scene = scene with { Lines = [.. scene.Lines, new SceneLinesState(SceneRole.Highlight, _operationLines, _operationColor)] };
        }

        if (!LeftoverMode && _axisLines.Length > 0)
        {
            scene = scene with { Lines = [.. scene.Lines, new SceneLinesState(SceneRole.Highlight, _axisLines, 0xF08A24)] };
        }

        if (!LeftoverMode && _sideLines.Count > 0)
        {
            scene = scene with { Lines = [.. scene.Lines, .. _sideLines.Select(l => new SceneLinesState(SceneRole.Highlight, l.Positions, l.Color))] };
        }

        if (_loops.Length > 0)
        {
            scene = scene with { Lines = [.. scene.Lines, .. _loops.Select(l => new SceneLinesState(SceneRole.Highlight, l.Positions, l.Color))] };
        }

        _partVersion++;
        _scene = scene;
        Present();
        PlaceRegionLegend();
        bool anyPath = _paths.Any(p => _shown.Contains(p.Operation));
        _legend.IsVisible = !_banner.IsVisible && (LeftoverMode || (_options.Path && _paths.Count > 0));
        _legend.Child = LeftoverMode ? _leftoverKeys : _pathKeys;
        _legendKeys.IsVisible = anyPath;
        _legendHint.IsVisible = !anyPath;
        _legendHint.Text = _shown.Count == 0 ? "Escolha uma operação para ver a trajetória dela." : "Sem trajetória: operação fora do programa ou que não gerou.";
        bool canDraw = _part is not null && _contours.Count > 0;
        _drawingChip.IsEnabled = canDraw;
        ToolTip.SetTip(_drawingChip, canDraw ? DrawingTip : _contours.Count > 0 ? "Sem peça STEP, o desenho já é a peça (chip Peça)." : "O trabalho não tem desenho 2D.");
        bool hasStock = _stock is { SizeX: > 0, SizeY: > 0, SizeZ: > 0 };
        _stockChip.IsEnabled = hasStock;
        ToolTip.SetTip(_stockChip, hasStock ? "Como o bruto aparece. O 3D não remove material: a simulação fica no Casillas Code." : "Sem bruto completo: defina o bruto na Preparação.");
        bool hasPart = _contours.Count > 0 || _part is not null;
        _partChip.IsEnabled = hasPart;
        ToolTip.SetTip(_partChip, hasPart ? "Como a peça aparece. Hoje a peça são os contornos 2D, desenhados em Z 0." : "Sem desenho: abra um DXF ou desenhe uma forma.");
    }

    private void Set(CamViewOptions options)
    {
        if (options == _options)
        {
            return;
        }

        _options = options;
        SyncChips();
        Rebuild();
        OptionsChanged?.Invoke(this, options);
    }

    private void FromToggle(Func<CamViewOptions, CamViewOptions> change)
    {
        if (!_syncing)
        {
            Set(change(_options));
        }
    }

    private void SyncChips()
    {
        _syncing = true;
        _stockChip.Content = "Bruto: " + _options.Stock switch { StockDisplay.Solid => "Sólido", StockDisplay.Hidden => "Oculto", _ => "Transparente" } + " ▾";
        // mostra o que está na tela: sem peça STEP não há sólido (os contornos 2D viram aramado)
        _partChip.Content = "Peça: " + ShownPart switch { PartDisplay.Solid => "Sólida", PartDisplay.Hidden => "Oculta", PartDisplay.Transparent => "Transparente", _ => "Aramado" } + " ▾";
        _paintChip.Content = "Pintar: " + (_options.PaintAll ? _options.RemovedVolume ? "Todas (vol.)" : "Todas" : _options.RemovedVolume ? "Volume" : "Superfície") + " ▾";
        _edgesChip.IsChecked = _options.Edges;
        _pathChip.IsChecked = _options.Path;
        _rapidsChip.IsChecked = _options.Rapids;
        _rapidsChip.IsEnabled = _options.Path;
        ToolTip.SetTip(_rapidsChip, _options.Path ? "Mostra os rápidos G00 (amarelo tracejado)." : "Ligue a Trajetória para ver os rápidos.");
        _axesChip.IsChecked = _options.Axes;
        _drawingChip.IsChecked = _options.Drawing;
        _syncing = false;
    }

    internal static MenuFlyout Menu(params (string Text, Action Pick, Func<bool> Current, Func<string?>? DisabledTip)[] items)
    {
        var flyout = new MenuFlyout { Placement = PlacementMode.BottomEdgeAlignedLeft };
        var entries = new List<(MenuItem Item, Func<bool> Current, string Text, Func<string?>? DisabledTip)>();
        foreach ((string text, Action pick, Func<bool> current, Func<string?>? disabledTip) in items)
        {
            var item = new MenuItem { Header = text, FontSize = 13 };
            item.Click += (_, _) => pick();
            entries.Add((item, current, text, disabledTip));
            flyout.Items.Add(item);
        }

        flyout.Opening += (_, _) =>
        {
            foreach ((MenuItem item, Func<bool> current, string text, Func<string?>? disabledTip) in entries)
            {
                // apagado com a dica do porquê enquanto não dá (ex.: peça sólida sem STEP)
                string? why = disabledTip?.Invoke();
                item.IsEnabled = why is null;
                item.Header = why is null ? text : text + " (contornos do DXF: em breve)";
                ToolTip.SetTip(item, why);
                ToolTip.SetShowOnDisabled(item, why is not null);
                item.Icon = current() && item.IsEnabled ? new TextBlock { Text = "✓", FontSize = 13 } : null;
            }
        };
        return flyout;
    }

    internal static StackPanel LegendKey(string text, uint color, bool dashed) => new()
    {
        Orientation = Orientation.Horizontal,
        Spacing = 5,
        Children =
        {
            new Avalonia.Controls.Shapes.Line
            {
                StartPoint = new Point(0, 0), EndPoint = new Point(22, 0), StrokeThickness = 3, VerticalAlignment = VerticalAlignment.Center,
                Stroke = new SolidColorBrush(Color.FromUInt32(0xFF000000 | color)), StrokeDashArray = dashed ? [2, 1.4] : null,
            },
            new TextBlock { Text = text, FontSize = 11, Foreground = CamColors.TextBrush },
        },
    };

    internal static Button Chip() => new()
    {
        Padding = new Thickness(10, 3),
        MinHeight = 26,
        FontSize = 12,
        CornerRadius = new CornerRadius(13),
        Background = Brush.Parse("#cc131922"),
        BorderBrush = Brush.Parse("#2c3746"),
        BorderThickness = new Thickness(1),
    };

    private static ToggleButton StepButton(string text, string tip)
    {
        var t = new ToggleButton
        {
            Content = text,
            Padding = new Thickness(10, 3),
            MinHeight = 26,
            FontSize = 11.5,
            CornerRadius = new CornerRadius(4),
            BorderThickness = new Thickness(0),
        };
        ToolTip.SetTip(t, tip);
        return t;
    }

    internal static ToggleButton Toggle(string text, string tip)
    {
        var t = new ToggleButton
        {
            Content = text,
            Padding = new Thickness(10, 3),
            MinHeight = 26,
            FontSize = 12,
            CornerRadius = new CornerRadius(13),
            BorderBrush = Brush.Parse("#2c3746"),
            BorderThickness = new Thickness(1),
        };
        ToolTip.SetTip(t, tip);
        ToolTip.SetShowOnDisabled(t, true);
        return t;
    }
}

/// <summary>Qual bruto mostrar com bruto por operação (CAM-STOCK-02).</summary>
public enum StockStep
{
    /// <summary>Depois da operação escolhida (padrão).</summary>
    After,

    /// <summary>Antes da operação escolhida (depois da anterior com estado).</summary>
    Before,

    /// <summary>O bruto inteiro, antes de qualquer operação.</summary>
    Whole,
}
