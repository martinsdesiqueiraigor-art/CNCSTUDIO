using Avalonia.Input;
using Avalonia.Threading;
using CncStudio.App.Diagnostics;

namespace CncStudio.App;

/// <summary>DESK-ERROS-01: versão no rodapé, contexto do registro de erro, aviso da última vez e atalhos de teste.</summary>
public partial class MainWindow
{
    /// <summary>Atalhos que provocam erro de propósito: só com CASILLAS_TESTE_ERRO=1 (sem a variável, não fazem nada).</summary>
    private static readonly bool ErrorTestKeys = Environment.GetEnvironmentVariable("CASILLAS_TESTE_ERRO") == "1";

    private void InitErrorHandling()
    {
        VersionStatus.Text = "Casillas Code " + ErrorHandling.Version.Display;
        ErrorHandling.Owner = () => this;
        ErrorHandling.Snapshot = () => (ModuleLabel(_currentModule), _active.DisplayName, Editor.Text);
        Opened += (_, _) => Dispatcher.UIThread.Post(ErrorHandling.ShowLastCrash, DispatcherPriority.Background);
    }

    private static string ModuleLabel(string id) => id switch
    {
        "code" => "Code",
        "cam" => "CAM",
        "inicio" => "Início",
        "otimizador" => "Otimizador",
        "macro" => "Macro",
        "assist" => "Assist",
        _ => id,
    };

    /// <summary>Ctrl+Shift+F12: erro na tela (o programa continua). Ctrl+Shift+F11: erro fora da tela (o programa fecha).</summary>
    private bool ErrorTestKey(KeyEventArgs e)
    {
        if (!ErrorTestKeys || e.KeyModifiers != (KeyModifiers.Control | KeyModifiers.Shift) || e.Key is not (Key.F11 or Key.F12))
        {
            return false;
        }

        e.Handled = true;
        if (e.Key == Key.F12)
        {
            Dispatcher.UIThread.Post(() => throw new InvalidOperationException("Erro de teste na tela (CASILLAS_TESTE_ERRO, Ctrl+Shift+F12)."));
        }
        else
        {
            new Thread(() => throw new InvalidOperationException("Erro de teste fora da tela (CASILLAS_TESTE_ERRO, Ctrl+Shift+F11).")) { IsBackground = true }.Start();
        }

        return true;
    }
}
