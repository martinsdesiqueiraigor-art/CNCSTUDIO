using System.Text;
using CncStudio.Core.Dnc;
using Xunit;

namespace CncStudio.Core.Tests.Dnc;

/// <summary>DNC-01 S1: preparar o programa para a porta e limpar o que volta da máquina.</summary>
public class DncTests
{
    private static DncProfile Fanuc() => new()
    {
        Name = "Torno Fanuc", BaudRate = 9600, DataBits = 7, Parity = DncParity.Even, StopBits = 2,
        Flow = DncFlow.XonXoff, LineEnd = DncLineEnd.Lf, LeaderNulls = 10, TrailerNulls = 5,
        Marker = DncMarker.Percent, SiemensHeader = false, BlockSize = 32, PauseWarningSeconds = 30,
        ReceiveEnd = DncReceiveEnd.Marker,
    };

    private static DncProfile Siemens() => new()
    {
        Name = "Fresa Siemens", BaudRate = 19200, DataBits = 8, Parity = DncParity.None, StopBits = 1,
        Flow = DncFlow.XonXoff, LineEnd = DncLineEnd.Lf, LeaderNulls = 0, TrailerNulls = 0,
        Marker = DncMarker.None, SiemensHeader = true, BlockSize = 64, PauseWarningSeconds = 30,
        ReceiveEnd = DncReceiveEnd.Silence, SilenceSeconds = 5,
    };

    private static DncProfile Mcs() => new()
    {
        Name = "Torno MCS", BaudRate = 9600, DataBits = 8, Parity = DncParity.None, StopBits = 1,
        Flow = DncFlow.XonXoff, LineEnd = DncLineEnd.CrLf, LeaderNulls = 0, TrailerNulls = 0,
        Marker = DncMarker.None, SiemensHeader = false, BlockSize = 32, PauseWarningSeconds = 30,
        ReceiveEnd = DncReceiveEnd.Silence, SilenceSeconds = 5,
    };

    [Fact]
    public void PerfilNovoVemVazioETravaEnvioERecepcao()
    {
        var p = new DncProfile();
        Assert.Contains("Velocidade (baud)", p.MissingForSend());
        Assert.Contains("Controle de fluxo", p.MissingForSend());
        Assert.Contains("Fim da recepção", p.MissingForReceive());
        DncPrepared r = DncText.Prepare("G0 X0\n", "a.nc", p);
        Assert.False(r.CanSend);
        Assert.Empty(r.Bytes);
        Assert.All(r.Problems, x => Assert.StartsWith("Perfil incompleto", x.Message));
    }

    [Fact]
    public void PerfisCompletosPassam()
    {
        Assert.Empty(Fanuc().MissingForSend());
        Assert.Empty(Fanuc().MissingForReceive());
        Assert.Empty(Siemens().MissingForReceive());
        Assert.Empty(Mcs().MissingForSend());
    }

    [Fact]
    public void VelocidadeForaDaListaTrava()
    {
        DncProfile p = Fanuc();
        p.BaudRate = 9601;
        Assert.Contains("Velocidade (baud)", p.MissingForSend());
    }

    [Fact]
    public void ReceberPeloPorcentoExigeMarcadorPorcento()
    {
        DncProfile p = Mcs();
        p.ReceiveEnd = DncReceiveEnd.Marker;
        Assert.Single(p.MissingForReceive());
    }

    [Fact]
    public void FanucGanhaPorcentoENulosSemMudarAsLinhas()
    {
        DncPrepared r = DncText.Prepare("O1001\nG0 X10.\nM30", "o1001.nc", Fanuc());
        Assert.True(r.CanSend);
        string sent = Encoding.ASCII.GetString(r.Bytes);
        Assert.Equal(new string('\0', 10) + "%\nO1001\nG0 X10.\nM30\n%\n" + new string('\0', 5), sent);
        Assert.Equal(3, r.LineEnds.Length);
        Assert.Equal(10 + "%\nO1001\n".Length, r.LineEnds[0]);
        Assert.StartsWith("⟨10 nulos⟩\n%\nO1001", r.Preview);
    }

    [Fact]
    public void PorcentoQueOProgramaJaTemNaoSeRepete()
    {
        DncPrepared r = DncText.Prepare("%\nO1001\nM30\n%\n", "o.nc", Fanuc());
        string sent = Encoding.ASCII.GetString(r.Bytes).Trim('\0');
        Assert.Equal("%\nO1001\nM30\n%\n", sent);
    }

    [Fact]
    public void SiemensGanhaCabecalhoComONomeDoArquivo()
    {
        DncPrepared r = DncText.Prepare("G0 X0\nM30\n", "eixo_01.mpf", Siemens());
        Assert.Equal("%_N_EIXO_01_MPF\n;$PATH=/_N_MPF_DIR\nG0 X0\nM30\n", Encoding.ASCII.GetString(r.Bytes));
    }

    [Fact]
    public void SiemensSubprogramaVaiComoSpf()
    {
        DncPrepared r = DncText.Prepare("G0 X0\nM17\n", "furo.spf", Siemens());
        Assert.StartsWith("%_N_FURO_SPF\n;$PATH=/_N_SPF_DIR\n", Encoding.ASCII.GetString(r.Bytes));
    }

    [Fact]
    public void SiemensComCabecalhoProprioNaoGanhaOutro()
    {
        DncPrepared r = DncText.Prepare("%_N_PECA_MPF\nG0 X0\nM30\n", "outro.mpf", Siemens());
        Assert.Equal("%_N_PECA_MPF\nG0 X0\nM30\n", Encoding.ASCII.GetString(r.Bytes));
    }

    [Theory]
    [InlineData("peça 1.mpf")]
    [InlineData("a.mpf")]
    public void SiemensNomeInvalidoTrava(string file)
    {
        DncPrepared r = DncText.Prepare("G0 X0\n", file, Siemens());
        Assert.False(r.CanSend);
        Assert.Contains(r.Problems, p => p.Message.Contains("Siemens", StringComparison.Ordinal));
    }

    [Fact]
    public void SiemensComPorcentoSozinhoNoInicioTrava()
    {
        DncPrepared r = DncText.Prepare("%\nO1\nM30\n%\n", "peca.mpf", Siemens());
        Assert.False(r.CanSend);
        Assert.Equal(1, r.Problems[0].Line);
    }

    [Fact]
    public void AcentoTravaEMostraALinha()
    {
        DncPrepared r = DncText.Prepare("O1\n(PEÇA)\nM30\n", "o.nc", Fanuc());
        Assert.False(r.CanSend);
        DncProblem p = Assert.Single(r.Problems);
        Assert.Equal(2, p.Line);
        Assert.Contains("Ç", p.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TabTrava()
    {
        DncPrepared r = DncText.Prepare("G0\tX0\n", "o.nc", Fanuc());
        Assert.Contains("TAB", Assert.Single(r.Problems).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ProgramaVazioTrava()
    {
        Assert.False(DncText.Prepare("\n\n", "o.nc", Fanuc()).CanSend);
    }

    /// <summary>O programa real do MCS (foto de 10/12) tem "FURAÇÃO" no nome do ciclo. Como o MCS manda isso pela porta
    /// ainda não se sabe (decisão pendente do Igor): por enquanto trava e aponta a linha, sem trocar letra nenhuma.</summary>
    [Fact]
    public void McsRealTravaSoNaLinhaComAcento()
    {
        string[] lines = Mcs01Tests.RealProgram.Replace("\r\n", "\n").Split('\n');
        int accented = Array.FindIndex(lines, l => l.Contains("FURAÇÃO", StringComparison.Ordinal)) + 1;
        DncPrepared r = DncText.Prepare(Mcs01Tests.RealProgram, "MCS-REAL.nc", Mcs());
        DncProblem p = Assert.Single(r.Problems);
        Assert.Equal(accented, p.Line);
        Assert.Contains("Ç Ã", p.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void McsSemAcentoSaiLinhaPorLinhaComCrLfEVoltaIgual()
    {
        string program = Mcs01Tests.RealProgram.Replace("\r\n", "\n").Replace("FURAÇÃO", "FURACAO", StringComparison.Ordinal).TrimEnd('\n') + "\n";
        DncPrepared r = DncText.Prepare(program, "MCS-REAL.nc", Mcs());
        Assert.True(r.CanSend, string.Join("; ", r.Problems.Select(x => x.Message)));
        Assert.Equal(program.Replace("\n", "\r\n", StringComparison.Ordinal), Encoding.ASCII.GetString(r.Bytes));
        Assert.Equal(r.Bytes.Length, r.LineEnds[^1]);
        Assert.Equal(program, DncText.Extract(r.Bytes, Mcs()));
    }

    [Fact]
    public void FanucIdaEVoltaDevolveOMesmoPrograma()
    {
        const string program = "%\nO1001 (EIXO)\nG0 X52. Z2.\nM30\n%\n";
        DncPrepared r = DncText.Prepare(program, "o.nc", Fanuc());
        Assert.Equal(program, DncText.Extract(r.Bytes, Fanuc()));
    }

    [Fact]
    public void RecebidoPerdeLeaderControlesEOQueVemDepoisDoPorcento()
    {
        byte[] raw = [0, 0, 0x12, .. Encoding.ASCII.GetBytes("\r\n%\r\nO0001\r\nG0 X1.\r\n%\r\nlixo"), 0x14, 0x7F];
        Assert.Equal("%\nO0001\nG0 X1.\n%\n", DncText.Extract(raw, Fanuc()));
    }

    [Fact]
    public void SeteBitsTiraOBitDeParidade()
    {
        byte[] raw = [(byte)('%' | 0x80), (byte)'\n', (byte)('G' | 0x80), (byte)'0', (byte)'\n', (byte)'%', (byte)'\n'];
        Assert.Equal("%\nG0\n%\n", DncText.Extract(raw, Fanuc()));
    }

    [Fact]
    public void RecepcaoComPorcentoTerminaNoSegundoPorcento()
    {
        DncProfile p = Fanuc();
        Assert.False(DncText.ReceiveComplete(Encoding.ASCII.GetBytes("\0\0%\nO1\nG0 X10%\n"), p));
        Assert.True(DncText.ReceiveComplete(Encoding.ASCII.GetBytes("\0\0%\nO1\nM30\n%"), p));
        Assert.False(DncText.ReceiveComplete(Encoding.ASCII.GetBytes("%\nO1\n%\n"), Mcs()));
    }

    [Fact]
    public void PerfisIdaEVoltaEmJson()
    {
        var list = new DncProfileList { Profiles = [Fanuc(), new DncProfile { Name = "Vazio" }] };
        string json = DncProfileJson.Serialize(list);
        Assert.Contains("\"XonXoff\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("BaudRate\":null", json, StringComparison.Ordinal);
        (DncProfileList back, string? warning) = DncProfileJson.Parse(json);
        Assert.Null(warning);
        Assert.Equal(2, back.Profiles.Count);
        Assert.Equal(DncParity.Even, back.Profiles[0].Parity);
        Assert.Null(back.Profiles[1].BaudRate);
    }

    [Fact]
    public void GotejamentoVaiNoJsonENaoTravaEnvio()
    {
        DncProfile p = Fanuc();
        Assert.Null(p.DripFeed);
        Assert.Empty(p.MissingForSend());
        p.DripFeed = true;
        string json = DncProfileJson.Serialize(new DncProfileList { Profiles = [p] });
        Assert.Contains("\"DripFeed\":true", json, StringComparison.Ordinal);
        Assert.True(DncProfileJson.Parse(json).List.Profiles[0].DripFeed);
        Assert.DoesNotContain("DripFeed", DncProfileJson.Serialize(new DncProfileList { Profiles = [Fanuc()] }), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("{quebrado")]
    [InlineData("{\"Version\":99,\"Profiles\":[]}")]
    public void JsonRuimVoltaVazioComAviso(string json)
    {
        (DncProfileList list, string? warning) = DncProfileJson.Parse(json);
        Assert.Empty(list.Profiles);
        Assert.NotNull(warning);
    }
}
