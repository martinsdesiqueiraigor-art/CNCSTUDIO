using System.Diagnostics;
using Avalonia.Controls;
using CncStudio.App.Diagnostics;
using CncStudio.App.Dialogs;
using CncStudio.App.Help;
using CncStudio.Core.Dialects;
using CncStudio.Core.Editing;
using CncStudio.Core.Execution;

namespace CncStudio.App;

/// <summary>DESK-FAIXA-01 S4: página Ajuda (botão "?" no topo). Ela fica por cima do editor e do gráfico.</summary>
public partial class MainWindow
{
    private HelpPage? _helpPage;

    private bool IsHelpPageOpen => HelpHost.IsVisible;

    private void InitHelp()
    {
        HelpChip.Click += (_, _) => ShowHelpPage(!IsHelpPageOpen);
    }

    /// <summary>Abre ou fecha a Ajuda. Abrir fecha a página Arquivo; qualquer aba fecha a Ajuda.</summary>
    private void ShowHelpPage(bool show, string section = HelpPage.SectionShortcuts, string search = "", string note = "")
    {
        if (show)
        {
            _helpPage ??= CreateHelpPage();
            _helpPage.VersionText = "Casillas Code " + ErrorHandling.Version.Display;
            _helpPage.Show(section, search, note);
            FilePage.IsVisible = false;
        }

        HelpHost.IsVisible = show;
        HelpChip.Classes.Set("on", show);
        UpdateTopTabs();
    }

    private HelpPage CreateHelpPage()
    {
        var page = new HelpPage
        {
            GetCodes = () =>
            {
                MachineKind machine = CurrentAnalysis?.ToolPath.Machine ?? MachineKind.Mill;
                string label = (CurrentDialect switch { Dialect.Siemens => "Siemens", Dialect.Mcs => "MCS", _ => "Fanuc" })
                    + " · " + (machine == MachineKind.Lathe ? "Torno" : "Fresa");
                return (GCodeHelp.Entries(CurrentDialect, machine), label);
            },
            CyclesUnavailable = () => CurrentDialect == Dialect.Fanuc && CurrentAnalysis?.ToolPath.Machine == MachineKind.Lathe
                ? null
                : "A ajuda de ciclos existe por enquanto para torno Fanuc. O programa aberto não é de torno Fanuc.",
        };
        page.CyclesRequested += () =>
        {
            ShowHelpPage(false);
            OpenCycleDrawer();
        };
        page.LicensesRequested += async () => await new ThirdPartyLicensesWindow().ShowDialog(this);
        page.AccountRequested += async () => await OpenAccountAsync();
        page.LogsRequested += () => OpenPath(ErrorHandling.Folder, createFolder: true);
        page.MailRequested += () => OpenPath("mailto:" + HelpPage.SupportEmail + "?subject=Casillas%20Code%20" + Uri.EscapeDataString(ErrorHandling.Version.Display));
        page.CopyRequested += async text =>
        {
            if (Clipboard is { } clipboard)
            {
                await clipboard.SetTextAsync(text);
                AnalysisStatus.Text = "E-mail do suporte copiado.";
            }
        };
        HelpHost.Content = page;
        return page;
    }

    /// <summary>Abre uma pasta ou endereço no programa padrão do sistema. Sem programa para abrir: nada a fazer.</summary>
    private static void OpenPath(string target, bool createFolder = false)
    {
        try
        {
            if (createFolder)
            {
                Directory.CreateDirectory(target);
            }

            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch (Exception)
        {
            // sem programa para abrir: nada a fazer
        }
    }
}

