using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using CncStudio.Core.Geometry;
using CncStudio.Core.Trajectory;

namespace CncStudio.Web;

/// <summary>
/// SIM-FLUIDO-01: um laço só, no ritmo da tela (<see cref="TopLevel.RequestAnimationFrame"/>), em vez de três
/// timers. A cada quadro: avança o relógio do play pelo tempo de máquina, atualiza o 2D, simula o 3D dentro
/// do orçamento e envia o que mudou. Parado e em dia, o laço não roda.
/// Saltos (fim, início, passos, soltar a barra) não animam: o 3D fica na imagem de antes até chegar.
/// </summary>
public partial class MainView
{
    /// <summary>Velocidades do play: quantas vezes o tempo real da máquina.</summary>
    private static readonly int[] SpeedPresets = [1, 2, 5, 10, 20, 50, 100];

    private const int DefaultSpeed = 10;

    private bool _playing;
    private bool _frameRequested;
    private TimeSpan? _lastFrame;
    private MoveTiming? _timing;
    private double _playTime;
    private int _speedFactor = DefaultSpeed;

    /// <summary>Barra sendo arrastada: o 2D e a ferramenta seguem o dedo; o material completa ao soltar.</summary>
    private bool _seeking;
    private double _seekTime;

    /// <summary>Pede o próximo quadro (no máximo um pendente).</summary>
    private void RequestFrame()
    {
        if (_frameRequested || TopLevel.GetTopLevel(this) is not { } top)
        {
            return;
        }

        _frameRequested = true;
        top.RequestAnimationFrame(OnFrame);
    }

    private void OnFrame(TimeSpan now)
    {
        _frameRequested = false;
        double dt = _lastFrame is { } last ? Math.Clamp((now - last).TotalSeconds, 0, 0.1) : 0;
        _lastFrame = now;
        if (_playing)
        {
            AdvancePlay(dt);
        }

        bool busy3D = Frame3D();
        if (_playing || busy3D)
        {
            RequestFrame();
        }
        else
        {
            _lastFrame = null;
        }
    }

    // ───────────────────────── Relógio ─────────────────────────

    /// <summary>Movimentos já feitos ao fim dos passos completos.</summary>
    private int MovesDone => _step >= _stepEnds.Length ? (_analysis?.ToolPath.Moves.Count ?? 0) : _step == 0 ? 0 : _stepEnds[_step - 1];

    /// <summary>Instante (s de máquina) mostrado na barra: o relógio do play, o dedo na barra ou o fim do passo atual.</summary>
    private double CurrentTime =>
        _timing is null ? 0 : _seeking ? _seekTime : _playing ? Math.Min(_playTime, _timing.Total) : _timing.StartOf(MovesDone);

    private double TotalTime => _timing?.Total ?? 0;

    /// <summary>Passos completos quando "done" movimentos já terminaram.</summary>
    private int StepsDoneAt(int done)
    {
        int index = Array.BinarySearch(_stepEnds, done);
        return index >= 0 ? index + 1 : ~index;
    }

    /// <summary>Passo (1..N) que contém o movimento "move": soltar a barra completa o passo em que o dedo está.</summary>
    private int StepContaining(int move)
    {
        int index = Array.BinarySearch(_stepEnds, move + 1);
        return Math.Min(_stepEnds.Length, (index >= 0 ? index : ~index) + 1);
    }

    /// <summary>"m:ss" (ou "h:mm:ss") do tempo de máquina.</summary>
    private static string Clock(double seconds)
    {
        var t = TimeSpan.FromSeconds(Math.Max(0, Math.Round(seconds)));
        return t.TotalHours >= 1
            ? t.ToString(@"h\:mm\:ss", CultureInfo.InvariantCulture)
            : $"{(int)t.TotalMinutes:00}:{t.Seconds:00}";
    }

    /// <summary>Posição (0 a 1) de uma troca de ferramenta na barra: o instante dela no tempo de máquina.</summary>
    private double ToolChangeFraction(int moveIndex) =>
        _timing is { Total: > 0 } t ? t.StartOf(moveIndex) / t.Total : 0;

    private string TimeCountText => _stepEnds.Length == 0 ? "" : $"{Clock(CurrentTime)} / {Clock(TotalTime)}";

    // ───────────────────────── Play ─────────────────────────

    private void TogglePlay()
    {
        if (_playing)
        {
            StopSimulation();
            return;
        }

        if (_stepEnds.Length == 0 || _timing is null)
        {
            return;
        }

        if (_step >= _stepEnds.Length)
        {
            SetStep(0); // estava completo: recomeça do início
        }

        _playTime = _timing.StartOf(MovesDone);
        _playing = true;
        _lastFrame = null;
        SimPlayIcon.Data = PauseIcon;
        RefreshFloatingBar();
        RequestFrame();
    }

    private void StopSimulation()
    {
        bool wasPlaying = _playing;
        _playing = false;
        SimPlayIcon.Data = PlayIcon;
        if (wasPlaying)
        {
            // Pausou no meio do passo: 2D e 3D voltam ao fim do último passo inteiro
            _animTip = null;
            Backplot.ClearPartial();
            if (_stepEnds.Length > 0)
            {
                Backplot.VisibleMoves = _step >= _stepEnds.Length ? null : MovesDone;
            }

            OnStepChanged3D();
        }

        RefreshFloatingBar();
    }

    /// <summary>O passo mudou por fora durante o play (cursor no editor): o relógio vai ao início do próximo passo.</summary>
    private void ResetPlayClock()
    {
        if (_timing is not null)
        {
            _playTime = _timing.StartOf(MovesDone);
        }
    }

    /// <summary>
    /// Um quadro do play: o relógio anda "dt × velocidade" segundos de máquina. Os passos que terminaram entram
    /// de uma vez (parando no primeiro com alarme, como a máquina); o movimento em andamento é desenhado em parte.
    /// </summary>
    private void AdvancePlay(double dt)
    {
        if (_timing is null || _analysis is not { } analysis || _stepEnds.Length == 0)
        {
            StopSimulation();
            return;
        }

        _playTime += dt * _speedFactor;
        if (_playTime >= _timing.Total)
        {
            if (!StepTo(_stepEnds.Length))
            {
                return; // alarme no caminho
            }

            StopSimulation();
            return;
        }

        TimedPose pose = _timing.At(_playTime);
        int done = pose.MoveIndex + (pose.Fraction >= 1 ? 1 : 0);
        if (StepsDoneAt(done) is int steps && steps != _step && !StepTo(steps))
        {
            return;
        }

        IReadOnlyList<Move> moves = analysis.ToolPath.Moves;
        Move current = moves[Math.Min(pose.MoveIndex, moves.Count - 1)];
        Backplot.VisibleMoves = pose.MoveIndex;
        if (pose.Fraction < 1)
        {
            Backplot.SetPartial(pose.MoveIndex, pose.Fraction);
        }
        else
        {
            Backplot.ClearPartial();
            Backplot.VisibleMoves = pose.MoveIndex + 1;
        }

        _animTip = current.PointAt(pose.Fraction);
        _animTool = current.Tool;
        if (_driver is not null)
        {
            _driver.Target = done;
        }

        RefreshFloatingBar();
    }

    /// <summary>Leva os passos completos até "steps", parando no primeiro passo com alarme. False se parou.</summary>
    private bool StepTo(int steps)
    {
        steps = Math.Clamp(steps, 0, _stepEnds.Length);
        if (_analysis is { } a && steps > _step)
        {
            int fromLine = _step == 0 ? 1 : _stepLines[_step - 1] + 1;
            for (int s = _step; s < steps; s++)
            {
                if (ErrorBetween(fromLine, _stepLines[s]) is not null)
                {
                    SetStep(s + 1); // SetStep mostra o alarme e para
                    return false;
                }

                fromLine = _stepLines[s] + 1;
            }
        }

        SetStep(steps);
        return _playing || steps >= _stepEnds.Length;
    }

    // ───────────────────────── Velocidade ─────────────────────────

    private string SpeedLabel => $"{_speedFactor}×";

    /// <summary>Barra: troca para a velocidade pronta seguinte (mais rápida ou mais devagar).</summary>
    private void ChangeSpeed(bool faster)
    {
        int index = Array.IndexOf(SpeedPresets, _speedFactor);
        index = Math.Clamp(index + (faster ? 1 : -1), 0, SpeedPresets.Length - 1);
        SpeedSlider.Value = index;
    }

    // ───────────────────────── Barra: arrastar e soltar ─────────────────────────

    /// <summary>
    /// Dedo na barra no instante "seconds": o 2D e a ferramenta vão para lá na hora, o material segue dentro do
    /// orçamento e o balão mostra a linha. Nada vai ao editor até soltar.
    /// </summary>
    private void SeekPreview(double seconds)
    {
        if (_timing is null || _analysis is not { } analysis || analysis.ToolPath.Moves.Count == 0)
        {
            return;
        }

        if (_playing)
        {
            StopSimulation();
        }

        _seeking = true;
        _seekTime = Math.Clamp(seconds, 0, _timing.Total);
        TimedPose pose = _timing.At(_seekTime);
        IReadOnlyList<Move> moves = analysis.ToolPath.Moves;
        Move m = moves[pose.MoveIndex];
        int done = pose.MoveIndex + (pose.Fraction >= 1 ? 1 : 0);
        Backplot.VisibleMoves = pose.MoveIndex;
        if (pose.Fraction < 1 && _seekTime > 0)
        {
            Backplot.SetPartial(pose.MoveIndex, pose.Fraction);
        }
        else
        {
            Backplot.ClearPartial();
            Backplot.VisibleMoves = _seekTime <= 0 ? 0 : done;
        }

        _previewTip = _seekTime <= 0 ? moves[0].Start : m.PointAt(pose.Fraction);
        _previewTool = m.Tool;
        if (_driver is not null)
        {
            _driver.Target = _seekTime <= 0 ? 0 : done;
            _drag3D = true;
            _jump = false; // arrastando: o material segue o dedo aos poucos, não é salto
        }

        ShowSeekBalloon(m, _seekTime);
        SyncSlider();
        RequestFrame();
    }

    /// <summary>Soltou a barra: completa o passo em que o dedo parou (salto, sem animar) e leva o editor à linha.</summary>
    private void SeekCommit(double seconds)
    {
        if (_timing is null || _stepEnds.Length == 0)
        {
            _seeking = false;
            HideSeekBalloon();
            return;
        }

        double t = Math.Clamp(seconds, 0, _timing.Total);
        _seeking = false;
        _previewTip = null;
        _drag3D = false;
        HideSeekBalloon();
        TimedPose pose = _timing.At(t);
        int step = t <= 0 ? 0 : t >= _timing.Total ? _stepEnds.Length : StepContaining(pose.MoveIndex);
        SetStep(step);
        SyncSlider();
    }

    private Point3? _previewTip;
    private int _previewTool;

    private string SeekBalloonTitle(Move m, double seconds) =>
        $"Linha {m.LineNumber}{(m.Tool != 0 ? $" · T{m.Tool}" : "")} · {Clock(seconds)}";

    private string SeekBalloonCode(Move m) => LineText(m.LineNumber);

    /// <summary>Balão acima do dedo no 2D (o do 3D é HTML) com a linha, a ferramenta e o tempo.</summary>
    private void ShowSeekBalloon(Move m, double seconds)
    {
        string title = SeekBalloonTitle(m, seconds);
        string code = SeekBalloonCode(m);
        _scene3DView?.SetSeekBalloon(title, code);
        if (!SimFooter.IsVisible || _timing is null)
        {
            return;
        }

        SeekBalloonTitle2D.Text = title;
        SeekBalloonCode2D.Text = code;
        SeekBalloon.IsVisible = true;
        SeekBalloon.Measure(Size.Infinity);
        double fraction = _timing.Total > 0 ? seconds / _timing.Total : 0;
        Point? origin = SimSlider.TranslatePoint(new Point(0, 0), PlotsGrid);
        if (origin is not { } o)
        {
            return;
        }

        const double thumbHalf = 10; // a pista do Slider começa e termina meio polegar para dentro
        double x = o.X + thumbHalf + Math.Max(0, SimSlider.Bounds.Width - 2 * thumbHalf) * fraction;
        Size size = SeekBalloon.DesiredSize;
        double left = Math.Clamp(x - size.Width / 2, 4, Math.Max(4, PlotsGrid.Bounds.Width - size.Width - 4));
        // Acima da barra inteira (abaixo dela quando a barra está em cima)
        Point? bar = SimFooter.TranslatePoint(new Point(0, 0), PlotsGrid);
        double barTop = bar?.Y ?? o.Y, barBottom = barTop + SimFooter.Bounds.Height;
        double top = _barTop ? barBottom + 10 : barTop - size.Height - 10;
        SeekBalloon.Margin = new Thickness(left, Math.Max(4, top), 0, 0);
    }

    private void HideSeekBalloon()
    {
        SeekBalloon.IsVisible = false;
        _scene3DView?.SetSeekBalloon("", "");
    }

    /// <summary>Liga o arrastar da barra do 2D: valor = tempo; soltar (dedo ou mouse) confirma.</summary>
    private void WireTimeSlider()
    {
        SimSlider.PropertyChanged += (_, e) =>
        {
            if (e.Property != Slider.ValueProperty || _syncingSlider)
            {
                return;
            }

            DiagKind("barra");
            if (_sliderPressed)
            {
                SeekPreview(SimSlider.Value);
            }
            else
            {
                SeekCommit(SimSlider.Value); // teclado ou toque simples
            }
        };
        SimSlider.AddHandler(PointerPressedEvent, (_, _) => _sliderPressed = true, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
        SimSlider.AddHandler(PointerReleasedEvent, (_, _) => ReleaseSlider(), RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
        SimSlider.AddHandler(PointerCaptureLostEvent, (_, _) => ReleaseSlider(), RoutingStrategies.Bubble, handledEventsToo: true);
    }

    private bool _sliderPressed;

    private void ReleaseSlider()
    {
        if (!_sliderPressed)
        {
            return;
        }

        _sliderPressed = false;
        SeekCommit(_seeking ? _seekTime : SimSlider.Value);
    }
}
