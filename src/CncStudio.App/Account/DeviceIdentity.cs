using System.Security.Cryptography;
using System.Text;

namespace CncStudio.App.Account;

/// <summary>
/// LICENCA-DESK-01: identificador deste PC para a vaga de aparelho. Vem do MachineGuid do Windows (com sal do app,
/// em hash): reinstalar o .exe não gasta vaga nova e o número real da máquina não sai do PC.
/// </summary>
public static class DeviceIdentity
{
    private const string Salt = "casillas-desk-v1:";
    private static string? _cached;

    public static string Get(string fallbackFolder)
    {
        if (_cached is not null)
        {
            return _cached;
        }

        string seed = MachineSeed() ?? StoredRandom(fallbackFolder);
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(Salt + seed));
        _cached = "desk-" + Convert.ToHexString(hash, 0, 16).ToLowerInvariant();
        return _cached;
    }

    private static string? MachineSeed()
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                using Microsoft.Win32.RegistryKey? key = Microsoft.Win32.RegistryKey
                    .OpenBaseKey(Microsoft.Win32.RegistryHive.LocalMachine, Microsoft.Win32.RegistryView.Registry64)
                    .OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
                return key?.GetValue("MachineGuid") as string;
            }

            if (File.Exists("/etc/machine-id"))
            {
                string id = File.ReadAllText("/etc/machine-id").Trim();
                return id.Length > 0 ? id : null;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            // cai no sorteado
        }

        return null;
    }

    private static string StoredRandom(string folder)
    {
        string path = Path.Combine(folder, "aparelho.txt");
        try
        {
            if (File.Exists(path))
            {
                string s = File.ReadAllText(path).Trim();
                if (s.Length >= 8)
                {
                    return s;
                }
            }

            Directory.CreateDirectory(folder);
            string id = Guid.NewGuid().ToString("N");
            File.WriteAllText(path, id);
            return id;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Environment.MachineName + Environment.UserName;
        }
    }
}
