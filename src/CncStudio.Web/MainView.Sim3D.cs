using Avalonia.Controls;
using System.Diagnostics;
using Avalonia.Threading;
using CncStudio.Core.Execution;
using CncStudio.Core.Geometry;
using CncStudio.Core.Trajectory;
using CncStudio.Core.Scene;
using CncStudio.Core.Simulation;

namespace CncStudio.Web;

/// <summary>Seletor do gráfico: só 2D, 2D ao lado do 3D (no torno, o plano ZX) ou só 3D.</summary>
public enum PlotMode { TwoD, TwoDPlus3D, ThreeD }

/// <summary>
/// Simulação 3D na web (Fase 1): remoção de material com o mesmo Core do desktop, simulada em
/// fatias de tempo (a tela não trava) e desenhada pelo three.js. Acompanha os passos da
/// simulação 2D: o material fica sempre removido até o passo atual.
/// </summary>
public partial class MainView
{
    private Scene3DView? _scene3DView;
    private MaterialSimulationParts? _material;
    private SimulationDriver? _driver;
    private SimulationScene? _scene;
    private int _collisionsShown;

    /// <summary>CODE-TORNO-01: avisos da forma da ferramenta no torno (aresta de trás, suporte, forma não conferida).</summary>
    private TurningCheckResult _turningChecks = TurningCheckResult.Empty;
    private int _collisionsReported;
    private PlotMode _mode = PlotMode.TwoD;
    private bool _view3D => _mode != PlotMode.TwoD;
    private MillView _millViewChoice = MillView.Iso;
    private bool _transparent;
    private bool _loading3D;
    private bool _technical;

    /// <summary>WEB-GRAFICO-01: cores fortes no modo técnico (opção, guardada em cc.strongcolors).</summary>
    private bool _strongColors;

    /// <summary>WEB-GRAFICO-01: definição alta do 3D (opção desligada por padrão, guardada em cc.hd).</summary>
    private bool _highDetail;

    /// <summary>Paleta do 3D conforme as opções: realista, técnico ou técnico com cores fortes.</summary>
    private ScenePalette Palette3D => !_technical ? ScenePalette.Realistic : _strongColors ? ScenePalette.TechnicalStrong : ScenePalette.Technical;
    private bool _showTool3D = true;
    private bool _quarterSection = true;

    /// <summary>Torno: peça com 1/4 removido (mostra o perfil e o furo por dentro).</summary>
    private void SetQuarterSection(bool on)
    {
        _quarterSection = on;
        if (_scene is not null)
        {
            _scene.QuarterSection = on;
            _scene3DView?.Sync();
        }
    }
    private SceneView _sceneView = SceneView.Isometric;

    /// <summary>Linha de ajuda sobre o limite da simulação (sem prometer colisão garantida).</summary>
    private const string Limit3D = "3D em 3 eixos: rebaixos laterais e 4/5 eixos não aparecem; não substitui a conferência na máquina.";

    private void Wire3D()
    {
        Mode2DButton.Click += async (_, _) => await SetModeAsync(PlotMode.TwoD);
        // SIM-INICIO-01: trocar de vista não mexe na simulação (fica no passo em que estava)
        Mode2D3DButton.Click += async (_, _) => await SetModeAsync(PlotMode.TwoDPlus3D);
        Mode3DButton.Click += async (_, _) => await SetModeAsync(PlotMode.ThreeD);
        ToolColorsButton.IsCheckedChanged += (_, _) =>
        {
            if ((ToolColorsButton.IsChecked == true) != _technical)
            {
                SetTechnical3D(ToolColorsButton.IsChecked == true);
            }
        };
        GraphHost.SizeChanged += (_, _) => ApplyPlotsLayout();
        Backplot.SizeChanged += (_, _) =>
        {
            if (_refit2D)
            {
                _refit2D = false;
                Backplot.Fit();
            }
        };
    }

    private void SyncModeChecks()
    {
        Mode2DButton.IsChecked = _mode == PlotMode.TwoD;
        Mode2D3DButton.IsChecked = _mode == PlotMode.TwoDPlus3D;
        Mode3DButton.IsChecked = _mode == PlotMode.ThreeD;
        UpdateGraphTools(); // WEB-SIM-BARRA-01: o 2D | 3D está nos botões soltos
    }

    private async Task SetModeAsync(PlotMode mode, bool startAtBeginning = false)
    {
        bool wasFlat = _mode == PlotMode.TwoD;
        bool on = mode != PlotMode.TwoD;
        if (_loading3D)
        {
            SyncModeChecks();
            return;
        }

        if (on && _scene3DView is null)
        {
            _loading3D = true;
            SetStatus("Carregando o 3D…");
            try
            {
                await Scene3DInterop.LoadAsync();
            }
            catch (Exception ex)
            {
                _mode = PlotMode.TwoD;
                SyncModeChecks();
                SetStatus("Não foi possível abrir o 3D neste navegador: " + ex.Message);
                return;
            }
            finally
            {
                _loading3D = false;
            }

            _scene3DView = new Scene3DView
            {
                LightTheme = Stored("cc.theme") == "light",
                LightBackground = Stored("cc.bg3d") == "1",
                ShowRapids = _showRapids3D,
                ShowPath = _showPath3D,
            };
            // Barra da simulação flutuante dentro do 3D: os comandos voltam por aqui
            _scene3DView.SimBarCommand = (command, value) => _ = SimCommandAsync(command, value);
            Scene3DSlot.Children.Add(_scene3DView);
            RefreshFloatingBar();
        }

        _mode = mode;
        SyncModeChecks();
        ApplyPlotsLayout();
        UpdateTimeChip();
        UpdateBackplotView();
        UpdateViewButtons();
        Store("cc.mode", mode switch { PlotMode.ThreeD => "3d", PlotMode.TwoDPlus3D => "2d3d", _ => "2d" });
        if (on)
        {
            Rebuild3D();
            if (startAtBeginning && wasFlat && _stepEnds.Length > 0)
            {
                // Abrindo o 3D: peça inteira e ferramenta no início; o play corta, o ▶| vai ao fim
                StopSimulation();
                SetStep(0);
            }

            RequestFrame(); // SIM-FLUIDO-01: o laço único leva o 3D ao passo
            SetStatus(Limit3D);
        }
        else
        {
            RapidsButton.IsVisible = false;
        }
    }

    /// <summary>
    /// Vista do 2D: na fresa só em 2D puro vale a isométrica 2,5D; ao lado do 3D o 2D mostra o perfil
    /// (cima ou frente) — nunca dois 3D na tela. O torno é sempre o plano ZX.
    /// </summary>
    private void UpdateBackplotView()
    {
        MillView view = _mode == PlotMode.TwoDPlus3D && _millViewChoice == MillView.Iso ? MillView.Top : _millViewChoice;
        Backplot.MillView = view == MillView.Axis && !HasRotatedPart ? MillView.Top : view;
    }

    /// <summary>O programa atual gira a peça (A/B ≠ 0 com perfil de máquina): vale a vista de frente para o eixo.</summary>
    private bool HasRotatedPart => _analysis?.ToolPath is { } p && p.PartFrame is not null && p.Modals.Any(m => m.Rotary.IsRotated);

    /// <summary>Mostra o botão da vista de frente para o eixo só quando o programa gira a peça; sem giro, volta à vista de cima.</summary>
    private void UpdateAxisViewButton()
    {
        bool rotated = HasRotatedPart;
        AxisViewButton.IsVisible = rotated;
        if (!rotated && _millViewChoice == MillView.Axis)
        {
            SetMillView(MillView.Top);
        }
        else
        {
            UpdateBackplotView();
        }

        UpdateGraphTools();
    }

    /// <summary>Área do gráfico com espaço para 2D e 3D lado a lado (PC).</summary>
    private const double SideBySideWidth = 620;

    private string _plotsColumns = "*,0,0";
    private bool _refit2D;

    /// <summary>
    /// PC: 2D e 3D lado a lado, com divisor ajustável. Celular (ou área estreita): só um, alternando
    /// pelo botão 3D.
    /// </summary>
    private void ApplyPlotsLayout()
    {
        bool wide = GraphHost.Bounds.Width >= SideBySideWidth && !_landscape; // deitado no celular: um de cada vez, 3D grande
        Mode2D3DButton.IsVisible = wide;
        bool side = _mode == PlotMode.TwoDPlus3D && wide;
        bool only3D = _mode == PlotMode.ThreeD || (_mode == PlotMode.TwoDPlus3D && !wide);
        string columns = !_view3D ? "*,0,0" : side ? "*,6,*" : "0,0,*";
        if (columns != _plotsColumns)
        {
            // Só ao mudar de modo (assim o divisor arrastado pela pessoa fica onde ela deixou)
            _plotsColumns = columns;
            PlotsGrid.ColumnDefinitions = new ColumnDefinitions(columns);
            // O 2D vai mudar de largura: enquadra de novo quando o novo tamanho chegar
            _refit2D = true;
        }

        Backplot.IsVisible = !only3D;
        PlotsSplitter.IsVisible = side;
        RefreshNativeLayers();

        // WEB-SIM-BARRA-01: 3D sozinho, a barra suspensa é a do HTML (o 3D fica por cima do app);
        // com o 2D na tela, a barra do Avalonia fica suspensa por cima do 2D
        if (_scene3DView is not null)
        {
            _scene3DView.SimBarVisible = only3D && _view3D;
        }

        SimFooter.IsVisible = !(only3D && _view3D);
        UpdateTimeChip();
        UpdateGraphTools(); // WEB-SIM-BARRA-01: o "2D + 3D" do seletor depende da largura
    }

    private bool _editorCollapsed;

    /// <summary>Seta no topo do editor (PC): recolhe o código e deixa o gráfico com a tela toda.</summary>
    private void SetEditorCollapsed(bool collapsed)
    {
        _editorCollapsed = collapsed && _narrow != true;
        if (_narrow == true)
        {
            return;
        }

        Workspace.ColumnDefinitions = new ColumnDefinitions(_editorCollapsed ? "44,0,*" : "*,6,*");
        Splitter.IsVisible = !_editorCollapsed;
        Editor.IsVisible = !_editorCollapsed;
        FileNameText.IsVisible = !_editorCollapsed;
        EditButton.IsVisible = _touch && !_editorCollapsed;
        EditorActions.IsVisible = !_editorCollapsed;
        EditorToolbarScroll.IsVisible = !_editorCollapsed;
        EditorBarHost.IsVisible = EditorBarHost.IsVisible && !_editorCollapsed;
        EditorPosText.IsVisible = false; // WEB-CEL-02: a posição está no botão Linha
        ProblemsButton.IsVisible = !_editorCollapsed && ((_analysis?.ErrorCount ?? 0) + (_analysis?.WarningCount ?? 0) + (_analysis?.InfoCount ?? 0)) > 0;
        CollapseEditorButton.Content = new Avalonia.Controls.PathIcon
        {
            Data = Avalonia.Media.Geometry.Parse(_editorCollapsed ? "F1 M9,5 L16,12 L9,19 Z" : "F1 M15,5 L8,12 L15,19 Z"),
        };
        ToolTip.SetTip(CollapseEditorButton, _editorCollapsed ? "Mostrar o editor" : "Recolher o editor");
        _refit2D = true;
    }

    /// <summary>Lista dos G00 que encostaram no material (botão vermelho na barra da simulação).</summary>
    private void UpdateRapidsButton()
    {
        IReadOnlyList<int> hits = _view3D && _material is not null ? _material.Simulation.RapidCollisions : [];
        TurningCheckResult checks = _view3D ? _turningChecks : TurningCheckResult.Empty;
        RapidsButton.IsVisible = hits.Count + checks.Holder.Count + checks.BackEdge.Count + checks.Threads.Count > 0;
        if (!RapidsButton.IsVisible || _analysis is not { } analysis)
        {
            return;
        }

        // AVISOS-01: diz o que é (o .exe escreve "G00 no material"; aqui a barra é estreita). CODE-TORNO-01: suporte e aresta de trás
        var parts = new List<string>();
        if (hits.Count > 0)
        {
            parts.Add($"{hits.Count} G00");
        }

        if (checks.Holder.Count > 0)
        {
            parts.Add($"{checks.Holder.Count} suporte");
        }

        if (checks.BackEdge.Count > 0)
        {
            parts.Add($"{checks.BackEdge.Count} aresta");
        }

        if (checks.Threads.Count > 0)
        {
            parts.Add($"{checks.Threads.Count} rosca"); // CODE-ROSCA-02: furo menor que o Dmin
        }

        RapidsButton.Content = "⚠ " + string.Join(" · ", parts);
        var list = new StackPanel { Spacing = 2, Margin = new Avalonia.Thickness(4) };
        list.Children.Add(new TextBlock { Text = hits.Count > 0 ? "G00 que encostaram no material" : "Avisos da ferramenta", FontWeight = Avalonia.Media.FontWeight.SemiBold, Margin = new Avalonia.Thickness(4, 2, 4, 6) });
        // WEB-01 S1: bruto do setup diferente do comentário é a causa mais comum de alarme falso
        if (StockOverrideNote() is { } mismatch)
        {
            list.Children.Add(new TextBlock { Text = mismatch, TextWrapping = Avalonia.Media.TextWrapping.Wrap, MaxWidth = 320, Foreground = Avalonia.Media.Brushes.Orange, Margin = new Avalonia.Thickness(4, 0, 4, 6) });
        }

        foreach ((string what, IReadOnlyList<int> lines) in new[] { ("Suporte encosta no material", checks.Holder), ("Pastilha corta além do caminho da ponta", checks.BackEdge) })
        {
            foreach (int line in lines.Take(15))
            {
                int move = Math.Max(0, analysis.ToolPath.Moves.ToList().FindIndex(m => m.LineNumber == line));
                var item = new Button { Content = $"{what}: linha {line}", HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch, MinHeight = 36 };
                item.Click += (_, _) =>
                {
                    RapidsButton.Flyout?.Hide();
                    GoToRapid(move, line);
                };
                list.Children.Add(item);
            }
        }

        foreach ((int line, string text) in checks.Threads) // CODE-ROSCA-02
        {
            int move = Math.Max(0, analysis.ToolPath.Moves.ToList().FindIndex(m => m.LineNumber == line));
            var item = new Button { Content = $"{text}: linha {line}", HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch, MinHeight = 36 };
            item.Click += (_, _) =>
            {
                RapidsButton.Flyout?.Hide();
                GoToRapid(move, line);
            };
            list.Children.Add(item);
        }

        if (checks.NoShape.Count > 0)
        {
            list.Children.Add(new TextBlock { Text = $"Forma não conferida: T{string.Join(", T", checks.NoShape)} (sem cadastro no setup)", TextWrapping = Avalonia.Media.TextWrapping.Wrap, MaxWidth = 320, Opacity = 0.7, Margin = new Avalonia.Thickness(4, 6, 4, 0) });
        }

        foreach (int move in hits.Take(30))
        {
            int line = _material!.Simulation.RapidCollisionLine(move);
            string code = line >= 1 && line <= Editor.Document.LineCount
                ? Editor.Document.GetText(Editor.Document.GetLineByNumber(line)).Trim()
                : "";
            var item = new Button
            {
                Content = $"Linha {line}: {(code.Length > 40 ? code[..40] + "…" : code)}",
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
                MinHeight = 36,
            };
            item.Click += (_, _) =>
            {
                RapidsButton.Flyout?.Hide();
                GoToRapid(move, line);
            };
            list.Children.Add(item);
        }

        var rapids = new Flyout { Content = new ScrollViewer { Content = list, MaxHeight = 360 } };
        Hide3DWhileOpen(rapids);
        RapidsButton.Flyout = rapids;
    }

    /// <summary>Leva o editor à linha do G00 e a simulação ao passo em que ele acontece.</summary>
    private void GoToRapid(int move, int line)
    {
        StopSimulation();
        int step = Array.FindIndex(_stepEnds, end => end > move);
        if (step >= 0)
        {
            SetStep(step + 1);
        }

        GoToLine(line);
    }

    /// <summary>Torno no 2D: só o plano ZX. No 3D, fresa e torno usam as câmeras prontas.</summary>
    private void UpdateViewButtons()
    {
        bool lathe = _analysis?.ToolPath.Machine == MachineKind.Lathe;
        if (_sectionOption is not null)
        {
            _sectionOption.IsVisible = lathe; // meia seção só existe no torno
        }

        ToolColorsButton.IsVisible = _view3D; // SIM-COR-01: torno, 4º eixo e 3+2 também pintam por ferramenta
        UpdateGraphTools(); // WEB-GRAFICO-02: vistas, rótulo do torno e botões soltos do celular
        UpdateToolLegend();
    }

    private CheckBox? _technicalOption;

    /// <summary>
    /// Legenda T1 ■ T2 ■ … das ferramentas do programa, com as cores do modo técnico.
    /// WEB-CEL-02: aparece sempre que o programa tem mais de uma ferramenta (as mesmas cores das marcas da linha do tempo).
    /// </summary>
    private void UpdateToolLegend()
    {
        WrapPanel built = BuildToolLegend(names: false);
        ToolLegend.Children.Clear();
        foreach (Control item in built.Children.ToList())
        {
            built.Children.Remove(item);
            ToolLegend.Children.Add(item);
        }

        ToolLegend.IsVisible = ToolLegend.Children.Count > 1;
    }

    /// <summary>Itens da legenda (quadrado na cor da ferramenta e o T); com nomes, também o tipo vindo do setup.</summary>
    private WrapPanel BuildToolLegend(bool names)
    {
        var panel = new WrapPanel { Orientation = Avalonia.Layout.Orientation.Horizontal };
        int[] tools = _analysis is { } a ? a.Statistics.Tools.Select(t => t.Tool).Where(t => t > 0).Distinct().Order().ToArray() : [];
        foreach (int tool in tools)
        {
            uint rgb = ScenePalette.ToolColor(tool, _strongColors);
            var item = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 4, Margin = new Avalonia.Thickness(0, 0, 10, 2) };
            item.Children.Add(new Border
            {
                Width = 10,
                Height = 10,
                CornerRadius = new Avalonia.CornerRadius(2),
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                Background = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.FromUInt32(0xFF000000 | rgb)),
            });
            item.Children.Add(new TextBlock { Text = "T" + tool, FontSize = names ? 12.5 : 11 });
            panel.Children.Add(item);
        }

        return panel;
    }

    /// <summary>Recria a simulação 3D para o programa analisado (programa, setup ou tela mudaram).</summary>
    private void Rebuild3D()
    {
        if (!_view3D || _scene3DView is null)
        {
            return;
        }

        _material = null;
        _driver = null;
        _scene = null;
        _collisionsShown = 0;
        _collisionsReported = 0;
        _scenePending = false;
        _jump = false;
        _meshStale = false;
        RapidsButton.IsVisible = false;
        if (_analysis is not { } analysis || analysis.ToolPath.Moves.Count == 0)
        {
            _scene3DView.SetScene(null);
            return;
        }

        int cells = SimulationFactory.CellsFor(GraphHost.Bounds.Width, GraphHost.Bounds.Height, _highDetail);
        Core.Setup.MachiningSetup simSetup = SimSetup;
        _material = SimulationFactory.Create(analysis, simSetup, Editor.Text, cells);
        // CODE-TORNO-01: aresta de trás e suporte no torno, conferidos uma vez no programa inteiro
        Stock? checkedStock = _material.Stock;
        _turningChecks = _material.Bar is not null
            ? TurningChecks.Run(analysis.ToolPath.Moves, () => SimulationFactory.LatheStock(checkedStock, analysis.ToolPath), analysis.ToolDiameterOf, simSetup.ToolOf)
            : TurningCheckResult.Empty;
        ScenePalette palette = Palette3D;
        _scene = _material.Bar is { } bar
            ? SimulationScene.ForLathe(bar, analysis.ToolPath, simSetup, palette)
            : _material.Voxels is { } voxels
                ? SimulationScene.ForVoxels(voxels, analysis.ToolPath, _material.Profiles, simSetup, palette)
                : SimulationScene.ForMill(_material.Map!, analysis.ToolPath, _material.Profiles, simSetup, palette);
        _scene3DView.Dimensions = StockDimensions.For(simSetup, analysis.ToolPath.Machine, Editor.Text, analysis.ToolPath.CuttingBounds, _material.Voxels is not null);
        _scene.QuarterSection = _quarterSection;
        _scene.HighDetail = _highDetail;
        // SIM-LEVE-01: peça do torno com o perfil simplificado (sem diferença visível; centenas de anéis a menos)
        _scene.LatheTolerance = _highDetail ? LatheToleranceHigh : LatheToleranceNormal;
        _scene.TransparentMaterial = _transparent;
        ApplyToolVisibility();
        _driver = new SimulationDriver(_material.Simulation) { Target = TargetMoves() };
        UpdateRapidsButton(); // CODE-TORNO-01: avisos da ferramenta aparecem já ao abrir
        UpdateCompactStatus(); // WEB-SIM-BARRA-01: o ⚠ vai também para a barra do 3D
        // SIM-INICIO-01: a cena nova só aparece depois de chegar ao passo atual. Antes o 3D cortava a peça do zero
        // na frente da pessoa (abrir o Code, voltar do setup), parecendo que a simulação tinha começado sozinha.
        _scenePending = !_driver.AtTarget && _driver.Target > 0;
        if (!_scenePending)
        {
            _scene3DView.SetScene(_scene);
        }

        _sceneView = SceneView.Isometric;
        RequestFrame();
    }

    /// <summary>Movimentos já executados no passo atual (todos quando a simulação está completa).</summary>
    /// <summary>SIM-INICIO-01: cena recriada ainda chegando ao passo atual (fora da tela até chegar).</summary>
    private bool _scenePending;

    private int TargetMoves()
    {
        int total = _analysis?.ToolPath.Moves.Count ?? 0;
        return _step >= _stepEnds.Length ? total : _step == 0 ? 0 : _stepEnds[_step - 1];
    }

    /// <summary>
    /// O passo mudou: o 3D passa a correr atrás do novo alvo. SIM-FLUIDO-01: fora do play é um salto (fim,
    /// início, passos, soltar a barra): a imagem fica parada até chegar e troca de uma vez, sem animar.
    /// </summary>
    private void OnStepChanged3D()
    {
        if (_driver is null)
        {
            return;
        }

        _driver.Target = TargetMoves();
        if (!_playing && !_driver.AtTarget)
        {
            if (!_jump)
            {
                _jumpStartMs = _clock.ElapsedMilliseconds;
            }

            _jump = true;
        }

        RequestFrame();
    }

    private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
    private Point3? _animTip;
    private int _animTool;

    /// <summary>SIM-FLUIDO-01: salto em andamento (sem desenhar o caminho até o alvo).</summary>
    private bool _jump;
    private long _jumpStartMs;

    /// <summary>Arrastando a barra: material atualizado no máximo a cada <see cref="DragRefreshMs"/>.</summary>
    private bool _drag3D;

    private long _lastRefreshMs = -100000;
    private bool _meshStale;

    /// <summary>Orçamento por quadro de um salto (a tela continua respondendo; nada é desenhado até chegar).</summary>
    private static readonly TimeSpan JumpBudget = TimeSpan.FromMilliseconds(30);

    /// <summary>Salto mais demorado que isto mostra "3D nn%" na barra.</summary>
    private const long JumpProgressAfterMs = 300;

    /// <summary>S5: intervalo mínimo entre duas malhas novas do material no play (torno: a peça inteira é refeita).</summary>
    private const long PlayRefreshMsLathe = 100, PlayRefreshMsMill = 66;

    /// <summary>S5: arrastando a barra, o material segue no máximo nesse ritmo; completa ao soltar.</summary>
    private const long DragRefreshMs = 150, DragRefreshMsLathe = 150;

    /// <summary>SIM-LEVE-01: tolerância (mm) do perfil simplificado do torno, na definição normal e na alta.</summary>
    private const double LatheToleranceNormal = 0.01, LatheToleranceHigh = 0.005;

    private int _jumpPercentShown = -1;

    /// <summary>
    /// Um quadro do 3D (chamado pelo laço). Simula um pedaço dentro do orçamento e envia ao navegador só o que
    /// mudou. Salto: simula sem desenhar e troca a imagem uma vez ao chegar. Play e arrasto: a ferramenta vai
    /// a cada quadro; a malha do material, com teto por segundo. Retorna true se ainda há trabalho.
    /// </summary>
    private bool Frame3D()
    {
        if (!_view3D || _driver is null || _scene is null || _material is null || _scene3DView is null)
        {
            _jump = false;
            return false;
        }

        IMaterialSimulation sim = _material.Simulation;
        if (!_driver.AtTarget)
        {
            DiagBegin(sim.CurrentMoveIndex, _driver.Target); // S0 (só com cc.simdiag)
        }

        bool jumping = _jump || _scenePending;
        long t0 = Stopwatch.GetTimestamp();
        bool ran = _driver.Run(jumping ? JumpBudget : SimulationDriver.DefaultBudget);
        double runMs = Ms(Stopwatch.GetTimestamp() - t0);
        long now = _clock.ElapsedMilliseconds;

        if (jumping && !_driver.AtTarget)
        {
            // Salto ainda a caminho: nada de malha nem ferramenta (era isso que parecia um play)
            if (now - (_scenePending ? now : _jumpStartMs) >= JumpProgressAfterMs || _scenePending)
            {
                ShowJumpProgress();
            }

            DiagFrame(runMs, 0, 0);
            return true;
        }

        bool arrived = jumping && _driver.AtTarget;
        bool sceneReady = arrived && _scenePending;
        if (arrived)
        {
            _jump = false;
            _scenePending = false;
            _jumpPercentShown = -1;
        }

        // A malha fica "atrasada" quando a simulação andou e ainda não foi redesenhada (teto por segundo)
        _meshStale |= ran;

        // SIM-LEVE-01: torno com a malha leve enquanto arrasta ou no play; ao parar, refaz na qualidade normal
        bool light = _drag3D || _playing;
        if (_scene.LatheLight != light)
        {
            _scene.LatheLight = light;
            _meshStale |= !light && _material.Bar is not null;
        }

        long limit = _drag3D ? (_material.Bar is not null ? DragRefreshMsLathe : DragRefreshMs) : _playing ? (_material.Bar is not null ? PlayRefreshMsLathe : PlayRefreshMsMill) : 0;
        bool refreshNow = _meshStale && (arrived || now - _lastRefreshMs >= limit);
        double refreshMs = 0;
        if (refreshNow)
        {
            t0 = Stopwatch.GetTimestamp();
            _lastRefreshMs = now;
            _meshStale = false;
            _scene.Refresh();
            bool currentChanged = _scene.SetCurrentMove(sim.CurrentMoveIndex);
            if (currentChanged)
            {
                _scene3DView.SyncLines();
            }

            if (sim.RapidCollisions.Count != _collisionsShown)
            {
                _collisionsShown = sim.RapidCollisions.Count;
                _scene.SetRapidCollisions(sim.RapidCollisions);
                _scene3DView.SyncLines();
                UpdateRapidsButton();
                UpdateCompactStatus();
            }

            if (_driver.AtTarget && sim.RapidCollisions.Count > 0 && _collisionsReported != sim.RapidCollisions.Count)
            {
                _collisionsReported = sim.RapidCollisions.Count;
                int hits = _collisionsReported;
                SetStatus($"{hits} {(hits == 1 ? "rápido (G00) encostou" : "rápidos (G00) encostaram")} no material: em vermelho no 3D.");
            }

            refreshMs = Ms(Stopwatch.GetTimestamp() - t0);
        }

        // Ferramenta: no play, a ponta animada; arrastando, a do dedo; senão, onde a simulação está
        if (_playing && _animTip is { } tip)
        {
            _scene.SetTool(_animTool, tip);
        }
        else if (_drag3D && _previewTip is { } preview)
        {
            _scene.SetTool(_previewTool, preview);
        }
        else if (refreshNow)
        {
            _scene.SetTool(sim.CurrentTool, sim.ToolPosition, sim.CurrentMoveIndex);
        }

        if (arrived)
        {
            ShowSimPosition();
        }

        t0 = Stopwatch.GetTimestamp();
        if (sceneReady)
        {
            _scene3DView.SetScene(_scene); // já no passo certo; SetScene envia e enquadra
        }
        else
        {
            _scene3DView.Sync();
        }

        if (ran)
        {
            DiagFrame(runMs, refreshMs, Ms(Stopwatch.GetTimestamp() - t0));
        }

        bool behind = !_driver.AtTarget || _meshStale;
        if (!behind && !_playing)
        {
            DiagEnd();
        }

        return behind;
    }

    /// <summary>"3D nn%" na barra durante um salto demorado (só quando o número muda).</summary>
    private void ShowJumpProgress()
    {
        if (_driver is null || _material is null)
        {
            return;
        }

        int total = Math.Max(1, _driver.Target);
        int percent = (int)Math.Min(99, 100.0 * _material.Simulation.CurrentMoveIndex / total);
        if (percent != _jumpPercentShown)
        {
            _jumpPercentShown = percent;
            ShowSimPosition();
        }
    }

    /// <summary>Salto do 3D ainda a caminho, já com mais de 0,3 s (para o status "3D nn%").</summary>
    private bool JumpSlow => (_jump && _clock.ElapsedMilliseconds - _jumpStartMs >= JumpProgressAfterMs) || _scenePending;

    /// <summary>Andamento do 3D para o rodapé do gráfico ("" quando em dia).</summary>
    private string Progress3D()
    {
        if (!_view3D || _driver is null || _material is null || _driver.AtTarget || !JumpSlow)
        {
            return "";
        }

        int total = Math.Max(1, _driver.Target);
        return $" · 3D {Math.Min(99, 100.0 * _material.Simulation.CurrentMoveIndex / total):0}%";
    }

    /// <summary>Botões de vista no 3D: câmeras prontas.</summary>
    private bool SetSceneView(SceneView view)
    {
        if (!_view3D || _scene3DView is null)
        {
            return false;
        }

        _sceneView = view;
        _scene3DView.Fit(view);
        return true;
    }

    private void Fit3DOr2D()
    {
        SetSceneView(_sceneView);
        if (Backplot.IsVisible)
        {
            Backplot.Fit();
        }
    }

    private bool _showRapids3D = true;
    private bool _showPath3D = true;

    /// <summary>Material transparente (Ver): enxerga o corte e a ferramenta por dentro da peça.</summary>
    private void SetTransparent3D(bool on)
    {
        _transparent = on;
        if (_scene is not null)
        {
            _scene.TransparentMaterial = on;
            _scene3DView?.Sync();
        }
    }

    /// <summary>Trajetória: a mesma opção liga as linhas no 2D e no 3D.</summary>
    private void SetPath3D(bool show)
    {
        _showPath3D = show;
        Backplot.ShowPath = show;
        if (_scene3DView is not null)
        {
            _scene3DView.ShowPath = show;
        }
    }

    private void SetLightBackground3D(bool light)
    {
        Store("cc.bg3d", light ? "1" : "0");
        if (_scene3DView is not null)
        {
            _scene3DView.LightBackground = light;
        }
    }

    private void SetRapids3D(bool show)
    {
        _showRapids3D = show;
        if (_scene3DView is not null)
        {
            _scene3DView.ShowRapids = show;
        }
    }

    private void SetTool3D(bool show)
    {
        _showTool3D = show;
        ApplyToolVisibility();
    }

    private void ApplyToolVisibility()
    {
        if (_scene is null)
        {
            return;
        }

        foreach (SceneObject o in _scene.Objects)
        {
            if (o.Role is SceneRole.Tool or SceneRole.Holder)
            {
                o.Visible = _showTool3D;
            }
        }
    }

    /// <summary>Modo técnico: o corte pintado com a cor de cada ferramenta.</summary>
    private void SetTechnical3D(bool on)
    {
        _technical = on;
        Store("cc.technical", on ? "1" : "0");
        // WEB-UI-01: o botão da barra e a opção do menu Ver andam juntos
        ToolColorsButton.IsChecked = on;
        if (_technicalOption is not null)
        {
            _technicalOption.IsChecked = on;
        }

        UpdateToolLegend();
        if (_scene is not null)
        {
            _scene.Palette = Palette3D;
            ApplyToolVisibility();
            _scene3DView?.SyncLines();
        }
    }

    /// <summary>WEB-GRAFICO-01: cores fortes (cor cheia e saturada) no corte do modo técnico.</summary>
    private void SetStrongColors3D(bool on)
    {
        _strongColors = on;
        Store("cc.strongcolors", on ? "1" : "0");
        UpdateToolLegend();
        if (_scene is not null)
        {
            _scene.Palette = Palette3D;
            ApplyToolVisibility();
            _scene3DView?.SyncLines();
        }
    }

    /// <summary>WEB-GRAFICO-01: definição alta (grade maior no celular, torno mais redondo). Refaz o 3D no passo atual.</summary>
    private void SetHighDetail3D(bool on)
    {
        _highDetail = on;
        Store("cc.hd", on ? "1" : "0");
        Rebuild3D();
    }
}
