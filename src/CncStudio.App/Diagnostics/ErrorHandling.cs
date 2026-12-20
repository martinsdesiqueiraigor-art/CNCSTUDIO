using System.Reflection;
using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Threading;
using CncStudio.Core.Diagnostics;

namespace CncStudio.App.Diagnostics;

/// <summary>
/// DESK-ERROS-01: erro não previsto não fecha o programa calado. Grava o registro em
/// <c>%LOCALAPPDATA%\CncStudio\registros\erros-AAAA-MM-DD.log</c>, guarda o programa aberto em <c>registros\recuperar\</c> e mostra
/// o aviso. Erro na tela: o programa continua. Erro fora da tela: o programa fecha e o aviso aparece na próxima abertura.
/// Gravar o registro nunca gera outro erro.
/// </summary>
public static class ErrorHandling
{
    private const string LastCrashFile = "ultimo-fechamento.txt";
    private static readonly ErrorBurstFilter Burst = new();
    private static bool _showing;

    /// <summary>Versão deste executável (uma fonte só: CasillasVersion no Directory.Build.props, mais o build do CI).</summary>
    public static AppVersion Version { get; } = AppVersion.Parse(
        typeof(ErrorHandling).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);

    public static string Folder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CncStudio", "registros");

    /// <summary>Módulo aberto, nome e texto do programa do editor. Posto pela janela principal; lido só na linha da tela.</summary>
    public static Func<(string? Module, string? Name, string? Text)>? Snapshot { get; set; }

    /// <summary>Janela sobre a qual o aviso abre.</summary>
    public static Func<Window?>? Owner { get; set; }

    /// <summary>Erros fora da tela (qualquer linha) e tarefas esquecidas. Chamado antes do Avalonia.</summary>
    public static void InstallProcess()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception error)
            {
                Fatal(error);
            }
        };
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Record(e.Exception, fatal: false, recover: false, out string? _);
            e.SetObserved();
        };
        Cleanup();
    }

    /// <summary>Erros na linha da tela: marca como tratado e mostra o aviso; o programa continua.</summary>
    public static void InstallUi()
    {
        Dispatcher.UIThread.UnhandledException += (_, e) =>
        {
            e.Handled = true;
            Report(e.Exception);
        };
    }

    /// <summary>Erro que vai fechar o programa: registro e marca para o aviso da próxima abertura.</summary>
    public static void Fatal(Exception error)
    {
        string? report = Record(error, fatal: true);
        if (report is not null)
        {
            Safe(() => File.WriteAllText(Path.Combine(Folder, LastCrashFile), report));
        }
    }

    /// <summary>Erro na tela: registra, guarda o programa aberto e mostra o aviso (o mesmo erro repetido em 5 s, uma vez só).</summary>
    public static void Report(Exception error)
    {
        // repetido ou com aviso aberto: só o registro, sem outra cópia do programa
        bool show = !_showing && Burst.ShouldShow(ErrorReport.Summary(error), DateTime.Now);
        string? report = Record(error, fatal: false, show, out string? recovered);
        if (report is null || !show)
        {
            return;
        }

        Safe(() => _ = ShowAsync(new ErrorDialog(report, recovered, LogPath(), lastTime: false)));
    }

    /// <summary>Na abertura: o aviso "Na última vez o Casillas Code fechou por um erro", se houver.</summary>
    public static void ShowLastCrash()
    {
        string marker = Path.Combine(Folder, LastCrashFile);
        string? report = null;
        Safe(() =>
        {
            if (File.Exists(marker))
            {
                report = File.ReadAllText(marker);
                File.Delete(marker);
            }
        });
        if (!string.IsNullOrWhiteSpace(report))
        {
            Safe(() => _ = ShowAsync(new ErrorDialog(report, null, LogPath(), lastTime: true)));
        }
    }

    public static string LogPath() => Path.Combine(Folder, ErrorLogPolicy.FileName(DateTime.Now));

    private static async Task ShowAsync(ErrorDialog dialog)
    {
        _showing = true;
        try
        {
            if (Owner?.Invoke() is { IsVisible: true } owner)
            {
                await dialog.ShowDialog(owner);
            }
            else
            {
                // LICENCA-FIX-01 S4: sem janela dona o aviso não bloqueia; a trava só solta quando ele fecha
                var closed = new TaskCompletionSource();
                dialog.Closed += (_, _) => closed.TrySetResult();
                dialog.Show();
                await closed.Task;
            }
        }
        catch (Exception)
        {
            // o aviso não pode virar outro erro
        }
        finally
        {
            _showing = false;
        }
    }

    private static string? Record(Exception error, bool fatal) => Record(error, fatal, recover: fatal, out _);

    private static string? Record(Exception error, bool fatal, bool recover, out string? recovered)
    {
        recovered = null;
        string? module = null;
        string? name = null;
        string? text = null;
        if (Snapshot is { } snapshot)
        {
            try
            {
                if (Dispatcher.UIThread.CheckAccess())
                {
                    (module, name, text) = snapshot();
                }
                else
                {
                    // LICENCA-FIX-01 S4: erro fora da linha da tela: pede a cópia à linha da tela, sem travar se ela não responder
                    var pending = Dispatcher.UIThread.InvokeAsync(snapshot);
                    if (pending.GetTask().Wait(TimeSpan.FromSeconds(2)))
                    {
                        (module, name, text) = pending.GetTask().Result;
                    }
                }
            }
            catch (Exception)
            {
                // sem o contexto, o registro sai mesmo assim
            }
        }

        string? report = null;
        try
        {
            report = CncStudio.Core.Account.SecretRedactor.Redact(ErrorReport.Format(new ErrorContext(Version, SystemText(), module, DateTime.Now), error, fatal)); // LICENCA-DESK-01: nunca token no registro
            Directory.CreateDirectory(Folder);
            File.AppendAllText(LogPath(), report + Environment.NewLine + new string('-', 60) + Environment.NewLine);
        }
        catch (Exception)
        {
            // gravar o registro nunca gera outro erro
        }

        if (recover && !string.IsNullOrEmpty(text))
        {
            string file = Path.Combine(Folder, "recuperar", $"{SafeName(name)}-{DateTime.Now:yyyyMMdd-HHmmss}{Extension(name)}");
            if (Safe(() =>
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                File.WriteAllText(file, text);
            }))
            {
                recovered = file;
            }
        }

        return report;
    }

    private static void Cleanup()
    {
        Safe(() =>
        {
            if (Directory.Exists(Folder))
            {
                foreach (string file in ErrorLogPolicy.ToDelete(Directory.GetFiles(Folder), DateTime.Today))
                {
                    File.Delete(file);
                }
            }
        });
    }

    private static string SystemText() => $"{RuntimeInformation.OSDescription.Trim()} {RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant()}";

    private static string SafeName(string? name)
    {
        string stem = Path.GetFileNameWithoutExtension(name ?? "");
        string clean = new([.. stem.Where(c => char.IsLetterOrDigit(c) || c is '-' or '_')]);
        return clean.Length == 0 ? "programa" : clean;
    }

    private static string Extension(string? name)
    {
        string ext = Path.GetExtension(name ?? "");
        return ext.Length is > 1 and <= 6 && ext.Skip(1).All(char.IsLetterOrDigit) ? ext : ".nc";
    }

    private static bool Safe(Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
