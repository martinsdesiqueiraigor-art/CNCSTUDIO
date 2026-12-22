using System.Diagnostics;
using System.Text;

namespace CncStudio.App.Modules;

/// <summary>CAM-FOLHA-01: grava a folha num arquivo temporário e abre no navegador, de onde se imprime ou salva em PDF.</summary>
internal static class CamSheetFile
{
    public const string ActionId = "folha-setup";

    public const string Hint = "Folha de setup do trabalho (ferramentas, operações, fixação, zero e avisos do Validar): abre no navegador para imprimir.";

    /// <summary>Devolve a frase para a barra de avisos.</summary>
    public static string Open(string html, string jobName)
    {
        try
        {
            string safe = string.Concat(jobName.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).Trim();
            string folder = Path.Combine(Path.GetTempPath(), "CncStudio");
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, $"Folha_{(safe.Length > 0 ? safe : "trabalho")}.html");
            File.WriteAllText(path, html, Encoding.UTF8);
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            return $"Folha de setup aberta no navegador ({path}). Para PDF: Ctrl+P → Salvar como PDF.";
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            return "Não foi possível abrir a folha de setup: " + e.Message;
        }
    }
}
