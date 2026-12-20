using CncStudio.Core.Dnc;
using Xunit;

namespace CncStudio.Core.Tests.Dnc;

/// <summary>DESK-DNC-01 S1: ritmo do envio (DncSendPacer) com uma "máquina" falsa, sem porta.</summary>
public class DeskDnc01Tests
{
    private static DncProfile Profile(DncFlow flow, int block = 8) => new()
    {
        Name = "Teste", BaudRate = 9600, DataBits = 8, Parity = DncParity.None, StopBits = 1,
        Flow = flow, LineEnd = DncLineEnd.Lf, LeaderNulls = 0, TrailerNulls = 0,
        Marker = DncMarker.None, SiemensHeader = false, BlockSize = block, PauseWarningSeconds = 2,
    };

    private const string Program = "O0001\nG00 X10. Z2.\nG01 Z-20. F0.2\nM30\n";

    private static DncSendPacer Pacer(DncFlow flow, int block = 8)
    {
        var p = Profile(flow, block);
        return new DncSendPacer(DncText.Prepare(Program, "O0001.nc", p), p);
    }

    /// <summary>Roda o envio até o fim, juntando o que foi escrito; "máquina" opcional chamada a cada passo.</summary>
    private static (byte[] Out, double Time) Run(DncSendPacer pacer, Func<double, DncPacerStep, bool>? machine = null)
    {
        var output = new List<byte>();
        double t = 0;
        for (int guard = 0; guard < 100000; guard++)
        {
            var step = pacer.Next(t);
            if (machine is not null && !machine(t, step)) return (output.ToArray(), t);
            switch (step.Action)
            {
                case DncPacerAction.Write: output.AddRange(pacer.Bytes.AsSpan(step.Offset, step.Count).ToArray()); break;
                case DncPacerAction.Wait: t += step.WaitSeconds; break;
                case DncPacerAction.Paused: t += 0.05; break;
                case DncPacerAction.Done: return (output.ToArray(), t + step.WaitSeconds);
                case DncPacerAction.Stopped: return (output.ToArray(), t);
            }
        }
        throw new InvalidOperationException("Envio não terminou.");
    }

    [Fact]
    public void EnviaTudoEmBlocosNoRitmoDaPorta()
    {
        var pacer = Pacer(DncFlow.None);
        var writes = new List<int>();
        var (output, time) = Run(pacer, (_, s) => { if (s.Action == DncPacerAction.Write) writes.Add(s.Count); return true; });
        Assert.Equal(pacer.Bytes, output);
        Assert.All(writes.SkipLast(1), c => Assert.Equal(8, c));
        // 10 bits por byte a 9600: o tempo total é o da linha, nem menos (despejar) nem muito mais
        double expected = pacer.Total * 10.0 / 9600;
        Assert.InRange(time, expected - 1e-9, expected + 1e-6);
        Assert.Equal(pacer.LineCount, pacer.LinesSent);
    }

    [Fact]
    public void XoffPausaEXonRetomaSemPerderByte()
    {
        var pacer = Pacer(DncFlow.XonXoff);
        int pausedSteps = 0;
        bool sentXoff = false;
        var (output, _) = Run(pacer, (t, s) =>
        {
            if (!sentXoff && pacer.Sent >= 16) { pacer.Received([0x41, DncSendPacer.Xoff]); sentXoff = true; }
            if (s.Action == DncPacerAction.Paused && ++pausedSteps == 10) pacer.Received([DncSendPacer.Xon]);
            return true;
        });
        Assert.True(sentXoff);
        Assert.Equal(10, pausedSteps);
        Assert.Equal(pacer.Bytes, output);
    }

    [Fact]
    public void PausaLongaAvisaDepoisDoTempoDoPerfil()
    {
        var pacer = Pacer(DncFlow.XonXoff);
        pacer.Next(0);
        pacer.Received([DncSendPacer.Xoff]);
        Assert.False(pacer.Next(1).LongPause);
        Assert.False(pacer.Next(2.5).LongPause);
        Assert.True(pacer.Next(3.5).LongPause);
        pacer.Received([DncSendPacer.Xon]);
        Assert.NotEqual(DncPacerAction.Paused, pacer.Next(3.5).Action);
        // nova pausa conta do zero
        pacer.Received([DncSendPacer.Xoff]);
        Assert.False(pacer.Next(4).LongPause);
    }

    [Fact]
    public void SemXonXoffOsBytesDaMaquinaNaoPausam()
    {
        var pacer = Pacer(DncFlow.None);
        pacer.Received([DncSendPacer.Xoff]);
        Assert.False(pacer.Holding);
        Assert.Equal(DncPacerAction.Write, pacer.Next(0).Action);
    }

    [Fact]
    public void RtsCtsPausaPeloSinal()
    {
        var pacer = Pacer(DncFlow.RtsCts);
        pacer.Received([DncSendPacer.Xoff]);
        Assert.Equal(DncPacerAction.Write, pacer.Next(0).Action);
        pacer.ClearToSend(false);
        Assert.Equal(DncPacerAction.Paused, pacer.Next(1).Action);
        pacer.ClearToSend(true);
        Assert.Equal(DncPacerAction.Write, pacer.Next(1).Action);
    }

    [Fact]
    public void PararNoMeioNaoEscreveMais()
    {
        var pacer = Pacer(DncFlow.None);
        var (output, _) = Run(pacer, (_, _) => { if (pacer.Sent >= 16) pacer.Stop(); return true; });
        Assert.Equal(16, output.Length);
        Assert.Equal(DncPacerAction.Stopped, pacer.Next(100).Action);
    }

    [Fact]
    public void LinhaEnviadaAcompanhaOsBytes()
    {
        var pacer = Pacer(DncFlow.None, block: 1);
        var lines = new List<int>();
        Run(pacer, (_, s) => { if (s.Action == DncPacerAction.Write) lines.Add(pacer.LinesSent); return true; });
        Assert.Equal(0, lines[0]);
        Assert.Equal(4, pacer.LineCount);
        Assert.Equal(4, lines[^1]);
        Assert.True(lines.SequenceEqual(lines.Order()));
    }

    [Fact]
    public void PerfilIncompletoNaoCriaRitmo()
    {
        var full = Profile(DncFlow.None);
        var prepared = DncText.Prepare(Program, "O0001.nc", full);
        Assert.Throws<ArgumentException>(() => new DncSendPacer(prepared, new DncProfile()));
    }
}
