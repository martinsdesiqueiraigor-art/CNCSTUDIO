using System.Diagnostics;
using System.Globalization;

namespace CncStudio.Web;

/// <summary>
/// SIM-FLUIDO-01 S0: medida da simulação no navegador, desligada por padrão (liga com localStorage
/// <c>cc.simdiag = 1</c>). Cada "episódio" vai de um novo alvo do 3D até ele chegar: quadros, tempo de
/// relógio, tempo simulando, montando a malha e enviando ao navegador, e bytes enviados.
/// O resultado vai ao console e a <c>window.ccSimDiag</c>; nada aparece na tela.
/// </summary>
public partial class MainView
{
    private bool? _simDiagOn;
    private bool SimDiagOn => _simDiagOn ??= Stored("cc.simdiag") == "1";

    private sealed class DiagEpisode
    {
        public string Kind = "";
        public long StartMs;
        public int Frames;
        public double RunMs, RefreshMs, SyncMs, AnimMs;
        public long BytesAtStart;
        public int MovesFrom, MovesTo;
    }

    private DiagEpisode? _diag;
    private string _diagKind = "salto";

    /// <summary>Marca o que causou o próximo alvo (play, salto, barra) para o nome do episódio.</summary>
    private void DiagKind(string kind) => _diagKind = kind;

    private void DiagBegin(int from, int to)
    {
        if (!SimDiagOn || _scene3DView is null)
        {
            return;
        }

        _diag ??= new DiagEpisode
        {
            Kind = _diagKind,
            StartMs = _clock.ElapsedMilliseconds,
            BytesAtStart = _scene3DView.BytesSent,
            MovesFrom = from,
        };
        _diag.MovesTo = to;
    }

    private void DiagFrame(double runMs, double refreshMs, double syncMs)
    {
        if (_diag is not { } d)
        {
            return;
        }

        d.Frames++;
        d.RunMs += runMs;
        d.RefreshMs += refreshMs;
        d.SyncMs += syncMs;
    }

    private void DiagAnim(double ms)
    {
        if (_diag is { } d)
        {
            d.AnimMs += ms;
        }
    }

    private void DiagEnd()
    {
        if (_diag is not { } d || _scene3DView is null)
        {
            return;
        }

        _diag = null;
        static string F(double v) => v.ToString("0.0", CultureInfo.InvariantCulture);
        long wall = _clock.ElapsedMilliseconds - d.StartMs;
        long bytes = _scene3DView.BytesSent - d.BytesAtStart;
        string json = "{\"tipo\":\"" + d.Kind + "\",\"de\":" + d.MovesFrom.ToString(CultureInfo.InvariantCulture)
            + ",\"ate\":" + d.MovesTo.ToString(CultureInfo.InvariantCulture)
            + ",\"quadros\":" + d.Frames.ToString(CultureInfo.InvariantCulture)
            + ",\"relogioMs\":" + wall.ToString(CultureInfo.InvariantCulture)
            + ",\"simularMs\":" + F(d.RunMs) + ",\"malhaMs\":" + F(d.RefreshMs) + ",\"enviarMs\":" + F(d.SyncMs)
            + ",\"animarMs\":" + F(d.AnimMs)
            + ",\"MB\":" + F(bytes / 1e6) + "}";
        try
        {
            WebInterop.SimDiag(json);
        }
        catch
        {
            // fora do navegador (testes): sem console
        }
    }

    private static double Ms(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;
}
