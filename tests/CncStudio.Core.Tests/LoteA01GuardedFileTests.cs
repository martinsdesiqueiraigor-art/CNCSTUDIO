using CncStudio.Core.Files;

namespace CncStudio.Core.Tests;

/// <summary>Lote A (D2): o config.json não se perde quando o arquivo estraga nem quando a gravação falha.</summary>
public sealed class LoteA01GuardedFileTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("casillas-config-").FullName;

    private string Config => Path.Combine(_folder, "config.json");

    public void Dispose() => Directory.Delete(_folder, true);

    private (GuardedRead Read, string? Text) Read()
    {
        string? text = null;
        GuardedRead read = GuardedTextFile.Read(Config, t =>
        {
            using var json = System.Text.Json.JsonDocument.Parse(t);
            text = t;
            return true;
        });
        return (read, text);
    }

    [Fact]
    public void Sem_arquivo_comeca_do_zero_sem_aviso()
    {
        Assert.Equal(new GuardedRead(GuardedReadState.Missing, null, true), Read().Read);
        Assert.Empty(Directory.GetFiles(_folder));
    }

    [Theory]
    [InlineData("{\"zeros\":[1,2")] // cortado no meio
    [InlineData("")]
    [InlineData("\0\0\0\0")] // falta de luz
    public void Arquivo_estragado_volta_da_ultima_copia_boa_e_fica_guardado(string broken)
    {
        Assert.True(GuardedTextFile.TryWrite(Config, "{\"zeros\":[1,2,3]}"));
        Assert.Equal(GuardedReadState.Ok, Read().Read.State);
        File.WriteAllText(Config, broken);

        (GuardedRead read, string? text) = Read();
        Assert.Equal(GuardedReadState.Recovered, read.State);
        Assert.True(read.SafeToWrite);
        Assert.Equal("{\"zeros\":[1,2,3]}", text);
        Assert.Equal(broken, File.ReadAllText(read.KeptAs!));
    }

    [Fact]
    public void Sem_copia_boa_avisa_que_perdeu_mas_guarda_o_estragado()
    {
        File.WriteAllText(Config, "{\"zeros\":[1,2");
        (GuardedRead read, string? text) = Read();
        Assert.Equal(GuardedReadState.Lost, read.State);
        Assert.Null(text);
        Assert.Equal("{\"zeros\":[1,2", File.ReadAllText(read.KeptAs!));

        // abrir de novo no mesmo segundo não apaga o primeiro guardado
        Assert.NotEqual(read.KeptAs, Read().Read.KeptAs);
    }

    [Fact]
    public void Gravacao_que_falha_deixa_o_anterior_inteiro_e_sem_sobra()
    {
        Assert.True(GuardedTextFile.TryWrite(Config, "{\"a\":1}"));
        Directory.CreateDirectory($"{Config}.{Environment.ProcessId}.tmp"); // o temporário não pode ser criado
        Assert.False(GuardedTextFile.TryWrite(Config, "{\"a\":2}"));
        Assert.Equal("{\"a\":1}", File.ReadAllText(Config));
        Directory.Delete($"{Config}.{Environment.ProcessId}.tmp");

        Assert.True(GuardedTextFile.TryWrite(Config, "{\"a\":3}"));
        Assert.Equal([Config], Directory.GetFiles(_folder));
        Assert.Equal("{\"a\":3}", File.ReadAllText(Config));
    }
}
