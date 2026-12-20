using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using CncStudio.Core.Account;

namespace CncStudio.App.Account;

/// <summary>
/// LICENCA-DESK-01: guarda a sessão (tokens) e a última situação confirmada em %LOCALAPPDATA%\CncStudio\conta,
/// cifradas com o DPAPI do Windows no escopo do usuário: outro usuário ou outro PC não lê. Nunca guarda a senha.
/// Fora do Windows (testes no Linux) grava sem cifrar, só com permissão do dono.
/// </summary>
public sealed class SessionVault(string folder)
{
    private const string SessionFile = "sessao.bin";
    private const string StatusFile = "situacao.bin";
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Casillas.LICENCA-DESK-01.v1");

    public static SessionVault CreateDefault() =>
        new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CncStudio", "conta"));

    public string Folder { get; } = folder;

    public AccountSession? LoadSession()
    {
        string? json = Read(SessionFile);
        if (json is null)
        {
            return null;
        }

        try
        {
            JsonNode? n = JsonNode.Parse(json);
            string? access = (string?)n?["access"];
            string? refresh = (string?)n?["refresh"];
            long? exp = (long?)n?["expires_at"];
            if (access is null || refresh is null || exp is null)
            {
                return null;
            }

            return new AccountSession(access, refresh, DateTimeOffset.FromUnixTimeSeconds(exp.Value), (string?)n?["email"] ?? "");
        }
        catch (Exception ex) when (ex is System.Text.Json.JsonException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    public void SaveSession(AccountSession s) => Write(SessionFile, new JsonObject
    {
        ["access"] = s.AccessToken,
        ["refresh"] = s.RefreshToken,
        ["expires_at"] = s.ExpiresAt.ToUnixTimeSeconds(),
        ["email"] = s.Email,
    }.ToJsonString());

    public AccessSnapshot? LoadSnapshot() => Read(StatusFile) is { } json ? AccessSnapshot.FromCacheJson(json) : null;

    public void SaveSnapshot(AccessSnapshot s) => Write(StatusFile, s.ToCacheJson());

    /// <summary>Último e-mail usado (para preencher a tela Entrar), lido da sessão ou do arquivo separado.</summary>
    public string? LastEmail
    {
        get
        {
            try
            {
                string f = Path.Combine(Folder, "email.txt");
                return File.Exists(f) ? File.ReadAllText(f).Trim() : null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return null; // LICENCA-FIX-01 S4: arquivo bloqueado não impede a tela Entrar
            }
        }
        set
        {
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(Path.Combine(Folder, "email.txt"), value ?? "");
            }
            catch (IOException)
            {
                // só conveniência
            }
            catch (UnauthorizedAccessException)
            {
                // só conveniência
            }
        }
    }

    /// <summary>Sair da conta: apaga sessão e situação deste PC (o e-mail fica, para a próxima entrada).</summary>
    public void Clear()
    {
        foreach (string f in new[] { SessionFile, StatusFile, SessionFile + ".tmp", StatusFile + ".tmp" }) // LICENCA-FIX-01 S4: sobra de gravação que falhou
        {
            try
            {
                File.Delete(Path.Combine(Folder, f));
            }
            catch (IOException)
            {
                // tenta de novo na próxima vez
            }
            catch (UnauthorizedAccessException)
            {
                // idem
            }
        }
    }

    private string? Read(string name)
    {
        try
        {
            string path = Path.Combine(Folder, name);
            if (!File.Exists(path))
            {
                return null;
            }

            byte[] data = File.ReadAllBytes(path);
            byte[]? plain = OperatingSystem.IsWindows() ? Dpapi.Unprotect(data, Entropy) : data;
            return plain is null ? null : Encoding.UTF8.GetString(plain);
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    private void Write(string name, string text)
    {
        Directory.CreateDirectory(Folder);
        string path = Path.Combine(Folder, name);
        byte[] plain = Encoding.UTF8.GetBytes(text);
        byte[] data = OperatingSystem.IsWindows() ? Dpapi.Protect(plain, Entropy) : plain;
        string tmp = path + ".tmp";
        File.Delete(tmp); // sobra antiga pode ter outra permissão
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite; // LICENCA-FIX-01 S4: já nasce só do dono
        }

        using (var stream = new FileStream(tmp, options))
        {
            stream.Write(data);
        }

        File.Move(tmp, path, overwrite: true);
    }

    /// <summary>DPAPI (crypt32) direto, sem pacote NuGet: CryptProtectData/CryptUnprotectData no escopo do usuário.</summary>
    private static class Dpapi
    {
        private const int UiForbidden = 0x1;

        [StructLayout(LayoutKind.Sequential)]
        private struct DataBlob
        {
            public int Size;
            public IntPtr Data;
        }

        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CryptProtectData(ref DataBlob dataIn, string? description, ref DataBlob entropy, IntPtr reserved, IntPtr prompt, int flags, out DataBlob dataOut);

        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CryptUnprotectData(ref DataBlob dataIn, IntPtr description, ref DataBlob entropy, IntPtr reserved, IntPtr prompt, int flags, out DataBlob dataOut);

        [DllImport("kernel32.dll")]
        private static extern IntPtr LocalFree(IntPtr mem);

        public static byte[] Protect(byte[] plain, byte[] entropy) =>
            Run(plain, entropy, protect: true) ?? throw new CryptographicException("DPAPI não cifrou a sessão");

        public static byte[]? Unprotect(byte[] data, byte[] entropy) => Run(data, entropy, protect: false);

        private static byte[]? Run(byte[] input, byte[] entropy, bool protect)
        {
            GCHandle inH = GCHandle.Alloc(input, GCHandleType.Pinned);
            GCHandle enH = GCHandle.Alloc(entropy, GCHandleType.Pinned);
            try
            {
                var inBlob = new DataBlob { Size = input.Length, Data = inH.AddrOfPinnedObject() };
                var enBlob = new DataBlob { Size = entropy.Length, Data = enH.AddrOfPinnedObject() };
                bool ok = protect
                    ? CryptProtectData(ref inBlob, "Casillas", ref enBlob, IntPtr.Zero, IntPtr.Zero, UiForbidden, out DataBlob outBlob)
                    : CryptUnprotectData(ref inBlob, IntPtr.Zero, ref enBlob, IntPtr.Zero, IntPtr.Zero, UiForbidden, out outBlob);
                if (!ok)
                {
                    return null; // outro usuário/PC ou arquivo mexido: vale como sem sessão
                }

                try
                {
                    byte[] result = new byte[outBlob.Size];
                    Marshal.Copy(outBlob.Data, result, 0, outBlob.Size);
                    return result;
                }
                finally
                {
                    LocalFree(outBlob.Data);
                }
            }
            finally
            {
                inH.Free();
                enH.Free();
            }
        }
    }
}
