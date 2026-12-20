namespace CncStudio.Core.Dnc;

/// <summary>O que fazer agora no envio.</summary>
public enum DncPacerAction
{
    /// <summary>Escrever na porta o pedaço <see cref="DncPacerStep.Offset"/>..+<see cref="DncPacerStep.Count"/>.</summary>
    Write,
    /// <summary>Esperar <see cref="DncPacerStep.WaitSeconds"/> (a linha ainda transmite o bloco anterior).</summary>
    Wait,
    /// <summary>A máquina pediu pausa (XOFF ou CTS desligado): esperar um pouco e perguntar de novo.</summary>
    Paused,
    /// <summary>Tudo entregue: esperar <see cref="DncPacerStep.WaitSeconds"/> a linha terminar e fechar.</summary>
    Done,
    /// <summary>Parar pedido: abandonar o que falta.</summary>
    Stopped,
}

/// <summary>Um passo do envio.</summary>
/// <param name="LongPause">Em pausa há mais que o "aviso de pausa" do perfil (mostrar aviso).</param>
public readonly record struct DncPacerStep(DncPacerAction Action, int Offset, int Count, double WaitSeconds, bool LongPause);

/// <summary>
/// DESK-DNC-01: ritmo do envio pela porta, sem E/S (a mesma regra do dnc.js do web, agora testável).
/// Blocos do tamanho do perfil, no máximo um bloco na fila do adaptador (para parar logo depois do XOFF),
/// XON/XOFF pelos bytes que a máquina manda (DC1 retoma, DC3 pausa) e RTS/CTS pelo sinal.
/// O tempo vem de fora (segundos), para o teste rodar sem relógio.
/// </summary>
public sealed class DncSendPacer
{
    public const byte Xon = 0x11;
    public const byte Xoff = 0x13;

    private readonly int[] _lineEnds;
    private readonly int _block;
    private readonly double _byteSeconds;
    private readonly DncFlow _flow;
    private readonly double _pauseWarning;
    private double _lineBusyUntil = double.NegativeInfinity;
    private double? _pausedSince;
    private bool _xoff;
    private bool _clearToSend = true;
    private bool _stop;

    public DncSendPacer(DncPrepared prepared, DncProfile profile)
    {
        ArgumentNullException.ThrowIfNull(prepared);
        ArgumentNullException.ThrowIfNull(profile);
        if (!prepared.CanSend) throw new ArgumentException("Programa com problema: não pode enviar.", nameof(prepared));
        if (profile.MissingForSend().Count > 0) throw new ArgumentException("Perfil incompleto.", nameof(profile));
        Bytes = prepared.Bytes;
        _lineEnds = prepared.LineEnds;
        _block = profile.BlockSize!.Value;
        _byteSeconds = ByteSeconds(profile);
        _flow = profile.Flow!.Value;
        _pauseWarning = profile.PauseWarningSeconds!.Value;
    }

    /// <summary>Bytes que saem na porta.</summary>
    public byte[] Bytes { get; }

    /// <summary>Bytes já entregues à porta.</summary>
    public int Sent { get; private set; }

    public int Total => Bytes.Length;

    /// <summary>Linhas do programa já entregues por inteiro (0 a <see cref="LineCount"/>).</summary>
    public int LinesSent
    {
        get
        {
            int i = Array.BinarySearch(_lineEnds, Sent);
            return i >= 0 ? i + 1 : ~i;
        }
    }

    public int LineCount => _lineEnds.Length;

    /// <summary>A máquina está pedindo pausa agora.</summary>
    public bool Holding => _flow switch
    {
        DncFlow.XonXoff => _xoff,
        DncFlow.RtsCts => !_clearToSend,
        _ => false,
    };

    /// <summary>Segundos que um byte leva na linha (start + dados + paridade + stop).</summary>
    public static double ByteSeconds(DncProfile profile)
    {
        int bits = 1 + profile.DataBits!.Value + (profile.Parity == DncParity.None ? 0 : 1) + profile.StopBits!.Value;
        return (double)bits / profile.BaudRate!.Value;
    }

    /// <summary>Bytes que chegaram da máquina durante o envio: só o XON/XOFF conta (com XON/XOFF ligado).</summary>
    public void Received(ReadOnlySpan<byte> data)
    {
        if (_flow != DncFlow.XonXoff) return;
        foreach (byte b in data)
        {
            if (b == Xoff) _xoff = true;
            else if (b == Xon) _xoff = false;
        }
    }

    /// <summary>Sinal CTS lido da porta (com RTS/CTS ligado).</summary>
    public void ClearToSend(bool on) => _clearToSend = on;

    /// <summary>Parar no meio: o próximo passo é <see cref="DncPacerAction.Stopped"/>.</summary>
    public void Stop() => _stop = true;

    /// <summary>
    /// Próximo passo no instante <paramref name="now"/> (segundos).
    /// Quando devolve Write, o pedaço já conta como entregue: escrever na porta em seguida.
    /// </summary>
    public DncPacerStep Next(double now)
    {
        if (_stop) return new DncPacerStep(DncPacerAction.Stopped, Sent, 0, 0, false);
        if (Sent >= Bytes.Length)
            return new DncPacerStep(DncPacerAction.Done, Sent, 0, Math.Max(0, _lineBusyUntil - now), false);
        if (Holding)
        {
            _pausedSince ??= now;
            return new DncPacerStep(DncPacerAction.Paused, Sent, 0, 0, now - _pausedSince.Value > _pauseWarning);
        }
        _pausedSince = null;
        if (_lineBusyUntil > now)
            return new DncPacerStep(DncPacerAction.Wait, Sent, 0, _lineBusyUntil - now, false);
        int count = Math.Min(_block, Bytes.Length - Sent);
        var step = new DncPacerStep(DncPacerAction.Write, Sent, count, 0, false);
        _lineBusyUntil = Math.Max(now, _lineBusyUntil) + count * _byteSeconds;
        Sent += count;
        return step;
    }
}
