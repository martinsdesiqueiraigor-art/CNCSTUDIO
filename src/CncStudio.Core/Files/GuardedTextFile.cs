namespace CncStudio.Core.Files;

/// <summary>Como terminou a leitura de um <see cref="GuardedTextFile"/>.</summary>
public enum GuardedReadState
{
    /// <summary>Lido e aceito.</summary>
    Ok,

    /// <summary>Não existe: primeira vez neste computador.</summary>
    Missing,

    /// <summary>O arquivo não serve; valeu a cópia da última vez que ele abriu certo.</summary>
    Recovered,

    /// <summary>O arquivo não serve e não há cópia boa.</summary>
    Lost,
}

/// <param name="State">Como terminou.</param>
/// <param name="KeptAs">Onde o arquivo ilegível foi guardado (null = não havia, ou não deu para guardar).</param>
/// <param name="SafeToWrite">false: o arquivo ilegível continua no lugar e sem cópia. Gravar por cima apagaria a única chance de salvar algo.</param>
public sealed record GuardedRead(GuardedReadState State, string? KeptAs, bool SafeToWrite);

/// <summary>
/// Lote A (D2): arquivo de texto do usuário que não pode se perder. Grava num temporário e troca, então uma falha no meio deixa o anterior
/// inteiro. Guarda uma cópia da última leitura boa. Arquivo ilegível nunca é apagado: fica guardado ao lado, com outro nome.
/// </summary>
public static class GuardedTextFile
{
    /// <summary>Cópia da última leitura boa.</summary>
    public static string LastGoodOf(string path) => path + ".anterior";

    /// <summary>Lê o arquivo; <paramref name="accept"/> diz se o texto serve (exceção = não serve).</summary>
    public static GuardedRead Read(string path, Func<string, bool> accept)
    {
        if (!File.Exists(path))
        {
            return new GuardedRead(GuardedReadState.Missing, null, true);
        }

        if (TryText(path) is { } text && Accepts(accept, text))
        {
            TryWrite(LastGoodOf(path), text); // sem a cópia o programa segue igual
            return new GuardedRead(GuardedReadState.Ok, null, true);
        }

        string? kept = Keep(path);
        bool recovered = TryText(LastGoodOf(path)) is { } last && Accepts(accept, last);
        return new GuardedRead(recovered ? GuardedReadState.Recovered : GuardedReadState.Lost, kept, kept is not null);
    }

    /// <summary>Grava inteiro ou não grava. false = não gravou, e o arquivo que havia continua como estava.</summary>
    public static bool TryWrite(string path, string text)
    {
        // um nome por processo: duas janelas do programa não escrevem no mesmo temporário
        string temporary = $"{path}.{Environment.ProcessId}.tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(System.Text.Encoding.UTF8.GetBytes(text));
                stream.Flush(flushToDisk: true); // antes da troca: sem isto, falta de luz pode deixar o nome certo com conteúdo vazio
            }

            File.Move(temporary, path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (IsFileProblem(ex))
        {
            try
            {
                File.Delete(temporary);
            }
            catch (Exception again) when (IsFileProblem(again))
            {
                // sobra um temporário, sem efeito
            }

            return false;
        }
    }

    private static string? Keep(string path)
    {
        string stem = Path.Combine(Path.GetDirectoryName(path)!, Path.GetFileNameWithoutExtension(path) + "-ilegivel-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture));
        try
        {
            string target = stem + Path.GetExtension(path);
            for (int n = 2; File.Exists(target); n++)
            {
                target = $"{stem}-{n}{Path.GetExtension(path)}";
            }

            File.Copy(path, target);
            return target;
        }
        catch (Exception ex) when (IsFileProblem(ex))
        {
            return null;
        }
    }

    private static string? TryText(string path)
    {
        try
        {
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }
        catch (Exception ex) when (IsFileProblem(ex))
        {
            return null;
        }
    }

    private static bool Accepts(Func<string, bool> accept, string text)
    {
        try
        {
            return accept(text);
        }
        catch (Exception)
        {
            return false; // qualquer erro ao ler o conteúdo quer dizer a mesma coisa: não serve
        }
    }

    private static bool IsFileProblem(Exception ex) => ex is IOException or UnauthorizedAccessException or NotSupportedException or System.Security.SecurityException;
}
