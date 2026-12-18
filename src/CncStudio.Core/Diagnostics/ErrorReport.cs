using System.Globalization;
using System.Text;

namespace CncStudio.Core.Diagnostics;

/// <summary>Onde o programa estava quando o erro aconteceu. Nada do conteúdo do programa ou do trabalho do cliente.</summary>
public sealed record ErrorContext(AppVersion Version, string System, string? Module, DateTime When);

/// <summary>
/// DESK-ERROS-01: texto do registro de erro (o mesmo do "Copiar detalhes" e do e-mail). Só versão, sistema, módulo, hora, tipo e
/// pilha do erro: o G-code e o trabalho do cliente ficam fora.
/// </summary>
public static class ErrorReport
{
    /// <summary>Endereço do botão "Enviar por e-mail" (decisão do Igor, 18/12/2026).</summary>
    public const string SupportEmail = "casillas.usinagem.br@gmail.com";

    /// <summary>Tamanho máximo do corpo do e-mail (o mailto: longo demais não abre em todo programa de e-mail).</summary>
    public const int MaxMailBody = 1800;

    public static string Format(ErrorContext context, Exception error, bool fatal)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(error);
        var text = new StringBuilder();
        text.Append("Casillas Code ").Append(context.Version.Full).Append(" · ").AppendLine(context.System);
        text.Append(context.When.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture));
        if (!string.IsNullOrWhiteSpace(context.Module))
        {
            text.Append(" · módulo ").Append(context.Module);
        }

        text.AppendLine(fatal ? " · o programa fechou" : " · o programa continuou");
        text.AppendLine(error.ToString());
        return text.ToString();
    }

    /// <summary>Primeira linha útil do erro (tipo e mensagem), para o título do aviso e para juntar erros repetidos.</summary>
    public static string Summary(Exception error)
    {
        ArgumentNullException.ThrowIfNull(error);
        Exception inner = error;
        while (inner is AggregateException { InnerExceptions.Count: 1 } a)
        {
            inner = a.InnerExceptions[0];
        }

        return $"{inner.GetType().Name}: {inner.Message}";
    }

    /// <summary>Link mailto: com assunto e detalhes; o corpo é cortado em <see cref="MaxMailBody"/> caracteres.</summary>
    public static string MailTo(string report)
    {
        string body = report.Length > MaxMailBody ? report[..MaxMailBody] + "\n[…] (texto completo no registro)" : report;
        string firstLine = report.Split('\n', 2)[0].Trim();
        return $"mailto:{SupportEmail}?subject={Uri.EscapeDataString("Erro no " + firstLine)}&body={Uri.EscapeDataString(body)}";
    }
}
