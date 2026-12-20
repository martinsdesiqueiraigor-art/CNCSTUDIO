using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO.Ports;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CncStudio.Core.Dnc;

namespace CncStudio.App.Dnc;

/// <summary>Estado do envio para a tela.</summary>
public enum DncSendState { Sending, Paused, LongPause }

/// <summary>Andamento do envio: bytes e linhas entregues.</summary>
public readonly record struct DncSendProgress(int Sent, int Total, int LinesSent, int LineCount, DncSendState State);

/// <summary>Resultado de uma transmissão: "ok", "parado" ou erro (com a mensagem).</summary>
public sealed record DncResult(bool Ok, bool Stopped, string? Error, byte[] Received)
{
    public static DncResult Fail(string message) => new(false, false, message, []);
}

/// <summary>
/// DESK-DNC-01: porta serial do Windows (RS-232, cabo USB-RS232) para o DNC do .exe.
/// O texto vem pronto do Core (DncText.Prepare) e o ritmo do DncSendPacer; aqui só se abre a porta e se movem bytes.
/// XON/XOFF é feito pelo programa (como no web), RTS/CTS pelo driver da porta.
/// </summary>
public static class SerialDncPort
{
    private const int PollMs = 20;

    /// <summary>Portas que o sistema mostra agora (COM3, COM4… no Windows).</summary>
    public static IReadOnlyList<string> PortNames()
    {
        try
        {
            return SerialPort.GetPortNames().Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(n => n.Length).ThenBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
        }
        catch (Exception)
        {
            return [];
        }
    }

    private static SerialPort Open(string portName, DncProfile p)
    {
        var port = new SerialPort(portName, p.BaudRate!.Value, p.Parity switch
        {
            DncParity.Even => Parity.Even,
            DncParity.Odd => Parity.Odd,
            _ => Parity.None,
        }, p.DataBits!.Value, p.StopBits == 2 ? StopBits.Two : StopBits.One)
        {
            Handshake = p.Flow == DncFlow.RtsCts ? Handshake.RequestToSend : Handshake.None,
            ReadTimeout = 500,
            WriteTimeout = 5000,
            ReadBufferSize = 64 * 1024,
            WriteBufferSize = 4096,
        };
        try
        {
            port.Open();
            // muitas máquinas só falam com DTR ligado (RTS fica com o driver no RTS/CTS); porta sem esse fio segue sem ele
            try { port.DtrEnable = true; } catch (System.IO.IOException) { }
        }
        catch (Exception e)
        {
            port.Dispose();
            throw new InvalidOperationException($"Não abriu a porta {portName}: {e.Message} (outro programa usando? cabo solto?)", e);
        }
        return port;
    }

    private static byte[] ReadAvailable(SerialPort port)
    {
        int n = port.BytesToRead;
        if (n <= 0) return [];
        var buf = new byte[n];
        int got = port.Read(buf, 0, n);
        return got == n ? buf : buf[..got];
    }

    /// <summary>Envia o programa preparado. Cancelar = Parar.</summary>
    public static Task<DncResult> SendAsync(string portName, DncProfile profile, DncPrepared prepared,
        IProgress<DncSendProgress>? progress, CancellationToken cancel) => Task.Run(async () =>
    {
        DncSendPacer pacer;
        try { pacer = new DncSendPacer(prepared, profile); }
        catch (ArgumentException e) { return DncResult.Fail(e.Message); }
        SerialPort port;
        try { port = Open(portName, profile); }
        catch (InvalidOperationException e) { return DncResult.Fail(e.Message); }
        using (port)
        {
            try
            {
                var clock = Stopwatch.StartNew();
                progress?.Report(new DncSendProgress(0, pacer.Total, 0, pacer.LineCount, DncSendState.Sending));
                for (;;)
                {
                    if (cancel.IsCancellationRequested) pacer.Stop();
                    pacer.Received(ReadAvailable(port));
                    if (profile.Flow == DncFlow.RtsCts) pacer.ClearToSend(port.CtsHolding);
                    var step = pacer.Next(clock.Elapsed.TotalSeconds);
                    switch (step.Action)
                    {
                        case DncPacerAction.Write:
                            port.Write(pacer.Bytes, step.Offset, step.Count);
                            progress?.Report(new DncSendProgress(pacer.Sent, pacer.Total, pacer.LinesSent, pacer.LineCount, DncSendState.Sending));
                            break;
                        case DncPacerAction.Wait:
                            await Task.Delay(Math.Clamp((int)Math.Ceiling(step.WaitSeconds * 1000), 1, PollMs));
                            break;
                        case DncPacerAction.Paused:
                            progress?.Report(new DncSendProgress(pacer.Sent, pacer.Total, pacer.LinesSent, pacer.LineCount,
                                step.LongPause ? DncSendState.LongPause : DncSendState.Paused));
                            await Task.Delay(50);
                            break;
                        case DncPacerAction.Done:
                            // espera a linha terminar de transmitir antes de fechar
                            await Task.Delay((int)Math.Ceiling(step.WaitSeconds * 1000) + 50);
                            return new DncResult(true, false, null, []);
                        case DncPacerAction.Stopped:
                            try { port.DiscardOutBuffer(); } catch (Exception) { /* já fechada */ }
                            return new DncResult(false, true, null, []);
                    }
                }
            }
            catch (TimeoutException)
            {
                return DncResult.Fail("A porta não aceitou os dados (máquina sem pedir dados? cabo ou fluxo RTS/CTS?).");
            }
            catch (Exception e)
            {
                return DncResult.Fail(e.Message);
            }
        }
    }, CancellationToken.None);

    /// <summary>
    /// Recebe da máquina até o % que fecha (perfil com marcador) ou os segundos de silêncio do perfil.
    /// Cancelar = Parar (devolve o que chegou). progress = bytes recebidos.
    /// </summary>
    public static Task<DncResult> ReceiveAsync(string portName, DncProfile profile,
        IProgress<int>? progress, CancellationToken cancel) => Task.Run(async () =>
    {
        var missing = profile.MissingForReceive();
        if (missing.Count > 0) return DncResult.Fail("Perfil incompleto: " + string.Join(", ", missing));
        SerialPort port;
        try { port = Open(portName, profile); }
        catch (InvalidOperationException e) { return DncResult.Fail(e.Message); }
        using (port)
        {
            var data = new List<byte>();
            try
            {
                var clock = Stopwatch.StartNew();
                double lastData = 0;
                for (;;)
                {
                    if (cancel.IsCancellationRequested)
                        return new DncResult(false, true, null, data.ToArray());
                    byte[] got = ReadAvailable(port);
                    if (got.Length > 0)
                    {
                        data.AddRange(got);
                        lastData = clock.Elapsed.TotalSeconds;
                        progress?.Report(data.Count);
                        if (DncText.ReceiveComplete(data.ToArray(), profile))
                            return new DncResult(true, false, null, data.ToArray());
                    }
                    else if (profile.ReceiveEnd == DncReceiveEnd.Silence && data.Count > 0
                             && clock.Elapsed.TotalSeconds - lastData > profile.SilenceSeconds!.Value)
                    {
                        return new DncResult(true, false, null, data.ToArray());
                    }
                    await Task.Delay(PollMs);
                }
            }
            catch (Exception e)
            {
                return new DncResult(false, false, e.Message, data.ToArray());
            }
        }
    }, CancellationToken.None);
    /// <summary>
    /// Testar cabo: com um jumper entre os pinos 2 e 3 do adaptador, o que sai volta (como no web).
    /// Resultado: "ok", "nada voltou", "voltou diferente: ..." ou "erro: ...".
    /// </summary>
    public static Task<string> LoopbackAsync(string portName, DncProfile profile) => Task.Run(async () =>
    {
        const string text = "CASILLAS TESTE 0123456789 G01 X-12.5 Z3.\r\n";
        byte[] output = System.Text.Encoding.ASCII.GetBytes(text);
        SerialPort port;
        try { port = Open(portName, profile); }
        catch (InvalidOperationException e) { return "erro: " + e.Message; }
        using (port)
        {
            try
            {
                port.DiscardInBuffer();
                port.Write(output, 0, output.Length);
                var back = new List<byte>();
                double limit = 1.5 + output.Length * DncSendPacer.ByteSeconds(profile);
                var clock = Stopwatch.StartNew();
                while (back.Count < output.Length && clock.Elapsed.TotalSeconds < limit)
                {
                    back.AddRange(ReadAvailable(port));
                    await Task.Delay(PollMs);
                }

                if (back.Count == 0) return "nada voltou";
                string got = System.Text.Encoding.ASCII.GetString(back.ToArray());
                return got == text ? "ok" : "voltou diferente: " + (got.Length > 60 ? got[..60] : got).ReplaceLineEndings(" ");
            }
            catch (Exception e)
            {
                return "erro: " + e.Message;
            }
        }
    });
}
