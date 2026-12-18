using CncStudio.Core.Diagnostics;
using Xunit;

namespace CncStudio.Core.Tests;

/// <summary>DESK-ERROS-01: versão de uma fonte só, texto do registro de erro, limpeza dos registros e erros repetidos.</summary>
public class DeskErros01Tests
{
    [Theory]
    [InlineData("1.3.0", "1.3.0 (build local)")]
    [InlineData("1.3.0+412.703f369abcdef", "1.3.0 (build 412)")]
    [InlineData("1.3.0-previa.17+17.703f369", "1.3.0 prévia (build 17)")]
    [InlineData("", "0.0.0 (build local)")]
    public void Versao_para_a_tela(string informational, string display)
    {
        Assert.Equal(display, AppVersion.Parse(informational).Display);
    }

    [Fact]
    public void Versao_do_CI_traz_build_e_commit_curto()
    {
        AppVersion v = AppVersion.Parse("1.3.0+412.703f369abcdef");
        Assert.Equal(("1.3.0", "412", "703f369", (string?)null), (v.Number, v.Build, v.Commit, v.Channel));
        Assert.Equal("1.3.0 (build 412, commit 703f369)", v.Full);
    }

    [Fact]
    public void Versao_com_hash_do_SDK_sem_build_guarda_so_o_commit()
    {
        // o SDK do .NET acrescenta "+<commit>" sozinho quando o build não passa o número
        AppVersion v = AppVersion.Parse("1.3.0+703f369abcdef0123");
        Assert.Null(v.Build);
        Assert.Equal("703f369", v.Commit);
        Assert.Equal("1.3.0 (build local)", v.Display);
    }

    [Fact]
    public void Relatorio_tem_versao_sistema_modulo_e_pilha_sem_o_programa()
    {
        Exception error;
        try
        {
            throw new InvalidOperationException("teste de erro");
        }
        catch (InvalidOperationException e)
        {
            error = e;
        }

        var context = new ErrorContext(AppVersion.Parse("1.3.0+412.703f369"), "Windows 11 x64", "CAM torno", new DateTime(2026, 12, 18, 1, 12, 44));
        string text = ErrorReport.Format(context, error, fatal: false);
        Assert.StartsWith("Casillas Code 1.3.0 (build 412, commit 703f369) · Windows 11 x64", text);
        Assert.Contains("18/12/2026 01:12:44 · módulo CAM torno · o programa continuou", text);
        Assert.Contains("InvalidOperationException: teste de erro", text);
        Assert.Contains(nameof(Relatorio_tem_versao_sistema_modulo_e_pilha_sem_o_programa), text); // pilha
        Assert.Equal("InvalidOperationException: teste de erro", ErrorReport.Summary(new AggregateException(error)));
    }

    [Fact]
    public void Email_vai_para_o_suporte_com_assunto_e_corpo_cortado()
    {
        string report = "Casillas Code 1.3.0 (build 412) · Windows\n" + new string('x', 5000);
        string mail = ErrorReport.MailTo(report);
        Assert.StartsWith("mailto:casillas.usinagem.br@gmail.com?subject=Erro%20no%20Casillas%20Code%201.3.0", mail);
        Assert.DoesNotContain(" ", mail);
        Assert.True(mail.Length < 2400, $"mailto com {mail.Length} caracteres");
    }

    [Fact]
    public void Limpeza_guarda_30_dias_e_no_maximo_20_arquivos()
    {
        var today = new DateTime(2026, 12, 18);
        var files = Enumerable.Range(0, 40).Select(d => ErrorLogPolicy.FileName(today.AddDays(-d))).Append("outro.txt").ToList();
        IReadOnlyList<string> delete = ErrorLogPolicy.ToDelete(files, today);
        Assert.Equal(20, delete.Count);
        Assert.Contains("erros-2026-11-28.log", delete); // 21º mais novo
        Assert.DoesNotContain("erros-2026-11-29.log", delete);
        Assert.DoesNotContain("outro.txt", delete);

        IReadOnlyList<string> old = ErrorLogPolicy.ToDelete(["erros-2026-11-17.log", "erros-2026-11-18.log", "erros-x.log"], today);
        Assert.Equal(["erros-2026-11-17.log"], old);
    }

    [Fact]
    public void Mesmo_erro_em_menos_de_5_s_mostra_um_aviso_so()
    {
        var filter = new ErrorBurstFilter();
        var t = new DateTime(2026, 12, 18, 1, 0, 0);
        Assert.True(filter.ShouldShow("A", t));
        Assert.False(filter.ShouldShow("A", t.AddSeconds(2)));
        Assert.True(filter.ShouldShow("B", t.AddSeconds(3)));
        Assert.True(filter.ShouldShow("A", t.AddSeconds(4)));
        Assert.True(filter.ShouldShow("A", t.AddSeconds(10)));
    }
}
