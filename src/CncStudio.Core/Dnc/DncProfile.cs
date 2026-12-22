namespace CncStudio.Core.Dnc;

/// <summary>Paridade da porta serial.</summary>
public enum DncParity { None, Even, Odd }

/// <summary>Controle de fluxo: nenhum, XON/XOFF (DC1/DC3, feito pelo programa) ou RTS/CTS (pelos fios).</summary>
public enum DncFlow { None, XonXoff, RtsCts }

/// <summary>Fim de linha enviado à máquina.</summary>
public enum DncLineEnd { Lf, CrLf, Cr }

/// <summary>Marcador de início e fim do programa na transmissão.</summary>
public enum DncMarker { None, Percent }

/// <summary>Como a recepção sabe que o programa acabou.</summary>
public enum DncReceiveEnd { Marker, Silence }

/// <summary>
/// DNC-01: ajustes da porta de uma máquina. Nada suposto: campo null = não preenchido,
/// e o envio fica travado até o perfil estar completo (os valores vêm do manual ou do parâmetro da máquina).
/// </summary>
public sealed class DncProfile
{
    public string Name { get; set; } = "";
    public int? BaudRate { get; set; }
    public int? DataBits { get; set; }
    public DncParity? Parity { get; set; }
    public int? StopBits { get; set; }
    public DncFlow? Flow { get; set; }
    public DncLineEnd? LineEnd { get; set; }
    /// <summary>Caracteres nulos (0x00) antes do programa (leader da fita).</summary>
    public int? LeaderNulls { get; set; }
    /// <summary>Caracteres nulos depois do programa.</summary>
    public int? TrailerNulls { get; set; }
    public DncMarker? Marker { get; set; }
    /// <summary>Siemens: primeira linha "%_N_NOME_MPF" e ";$PATH=/_N_MPF_DIR".</summary>
    public bool? SiemensHeader { get; set; }
    /// <summary>Bytes por bloco escrito na porta (blocos pequenos param logo depois do XOFF).</summary>
    public int? BlockSize { get; set; }
    /// <summary>Segundos em XOFF (ou CTS desligado) até avisar que a máquina não retomou.</summary>
    public int? PauseWarningSeconds { get; set; }
    public DncReceiveEnd? ReceiveEnd { get; set; }
    /// <summary>Segundos sem receber nada que encerram a recepção (quando ReceiveEnd = Silence).</summary>
    public int? SilenceSeconds { get; set; }
    /// <summary>
    /// Gotejamento: a máquina executa enquanto recebe (true) ou grava na memória (false).
    /// Só informa (o envio é o mesmo); não entra em MissingForSend.
    /// </summary>
    public bool? DripFeed { get; set; }

    /// <summary>Valores aceitos pela porta do navegador (Web Serial).</summary>
    public static readonly int[] BaudRates = [110, 300, 600, 1200, 2400, 4800, 9600, 19200, 38400, 57600, 115200];

    /// <summary>Campos que faltam (ou estão fora do aceito) para enviar. Vazio = pode enviar.</summary>
    public IReadOnlyList<string> MissingForSend()
    {
        var missing = new List<string>();
        CheckPort(missing);
        if (LineEnd is null) missing.Add("Fim de linha");
        if (LeaderNulls is null or < 0 or > 1000) missing.Add("Nulos antes (0 a 1000)");
        if (TrailerNulls is null or < 0 or > 1000) missing.Add("Nulos depois (0 a 1000)");
        if (Marker is null) missing.Add("Início e fim (%)");
        if (SiemensHeader is null) missing.Add("Cabeçalho Siemens");
        if (BlockSize is null or < 1 or > 4096) missing.Add("Tamanho do bloco (1 a 4096 bytes)");
        if (PauseWarningSeconds is null or < 1) missing.Add("Aviso de pausa (segundos)");
        return missing;
    }

    /// <summary>Campos que faltam para receber. Vazio = pode receber.</summary>
    public IReadOnlyList<string> MissingForReceive()
    {
        var missing = new List<string>();
        CheckPort(missing);
        if (ReceiveEnd is null) missing.Add("Fim da recepção");
        else if (ReceiveEnd == DncReceiveEnd.Marker && Marker != DncMarker.Percent) missing.Add("Fim da recepção pelo % precisa de Início e fim = %");
        if (ReceiveEnd == DncReceiveEnd.Silence && SilenceSeconds is null or < 1) missing.Add("Segundos de silêncio");
        return missing;
    }

    private void CheckPort(List<string> missing)
    {
        if (string.IsNullOrWhiteSpace(Name)) missing.Add("Nome");
        if (BaudRate is not int baud || Array.IndexOf(BaudRates, baud) < 0) missing.Add("Velocidade (baud)");
        if (DataBits is not (7 or 8)) missing.Add("Bits de dados (7 ou 8)");
        if (Parity is null) missing.Add("Paridade");
        if (StopBits is not (1 or 2)) missing.Add("Stop bits (1 ou 2)");
        if (Flow is null) missing.Add("Controle de fluxo");
    }
}
