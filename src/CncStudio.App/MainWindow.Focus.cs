using System.Diagnostics;
using Avalonia.Controls;

namespace CncStudio.App;

/// <summary>
/// DESK-FAIXA-01 S2: rodapé que responde ao clique (Ln/Col abre Ir para linha; o arquivo abre a pasta) e o modo
/// Foco (F11): esconde o topo, a faixa, a coluna de módulos e o rodapé para sobrar só o código e o gráfico.
/// F11 ou Esc voltam. Máquina e controle ficam como texto no rodapé: já se trocam no topo e no chip do editor.
/// </summary>
public partial class MainWindow
{
    private bool _focusMode;

    private void InitFooter()
    {
        CaretButton.Click += async (_, _) => await AskGoToLineAsync();
        FileButton.Click += (_, _) => OpenFileFolder(_active.FilePath);
    }

    private static void OpenFileFolder(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return;
        }

        try
        {
            if (OperatingSystem.IsWindows() && File.Exists(path))
            {
                // Abre o Explorer com o arquivo selecionado
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = false });
                return;
            }

            string? folder = Path.GetDirectoryName(path);
            if (folder is not null && Directory.Exists(folder))
            {
                Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
            }
        }
        catch (Exception)
        {
            // sem programa para abrir a pasta: nada a fazer
        }
    }

    /// <summary>Liga ou desliga o Foco (F11).</summary>
    private void SetFocusMode(bool on)
    {
        _focusMode = on;
        TopPane.IsVisible = !on;
        RailPane.IsVisible = !on;
        StatusBar.IsVisible = !on;
        LayoutStrip();
    }
}
