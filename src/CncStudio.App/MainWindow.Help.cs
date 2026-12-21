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
            ConfigHost.IsVisible = false;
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

/// <summary>DESK-FAIXA-01 S5 (F1 sobre um código) e S7 (F5, F6 e F8 na simulação).</summary>
public partial class MainWindow
{
    /// <summary>
    /// F1: G ou M no cursor abre a Ajuda › Códigos já filtrada nele; ciclo de torno Fanuc (G70 a G76) abre a gaveta de
    /// ciclos; sem código no cursor, abre em Atalhos.
    /// </summary>
    private void HelpForCaret()
    {
        var caret = Editor.TextArea.Caret;
        var line = Editor.Document.GetLineByNumber(caret.Line);
        string text = Editor.Document.GetText(line.Offset, line.Length);
        string? code = CodeAt(text, caret.Column - 1);
        if (code is null)
        {
            ShowHelpPage(true);
            return;
        }

        bool fanucLathe = CurrentDialect == Dialect.Fanuc && CurrentAnalysis?.ToolPath.Machine == MachineKind.Lathe;
        if (fanucLathe && code is "G70" or "G71" or "G72" or "G73" or "G74" or "G75" or "G76")
        {
            OpenCycleDrawer();
            return;
        }

        ShowHelpPage(true, HelpPage.SectionCodes, code, $"Aberto pelo F1 na linha {caret.Line} ({code}).");
    }

    /// <summary>Código G ou M (G01, M08) que contém a coluna (base 0) ou termina logo antes dela; null se não houver.</summary>
    internal static string? CodeAt(string line, int column)
    {
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(line, @"\(.*?\)|;.*$|\b([GgMm])\s*(\d{1,3})(?![\d.])"))
        {
            if (!m.Groups[1].Success)
            {
                continue; // comentário
            }

            if (column >= m.Index && column <= m.Index + m.Length)
            {
                return char.ToUpperInvariant(m.Groups[1].Value[0]) + int.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture).ToString("00", System.Globalization.CultureInfo.InvariantCulture);
            }
        }

        return null;
    }

    /// <summary>F5 play/pausa, F6 passo à frente (Shift: atrás), F8 próxima ferramenta (Shift: anterior).</summary>
    private bool SimulationKey(Avalonia.Input.Key key, Avalonia.Input.KeyModifiers mods)
    {
        if (!ViewPane.IsVisible || Graphics.IsVisible == false || (mods != Avalonia.Input.KeyModifiers.None && mods != Avalonia.Input.KeyModifiers.Shift))
        {
            return false;
        }

        bool shift = mods == Avalonia.Input.KeyModifiers.Shift;
        Button? target = key switch
        {
            Avalonia.Input.Key.F5 when !shift => Graphics.PauseButton.IsEnabled ? Graphics.PauseButton : Graphics.PlayButton,
            Avalonia.Input.Key.F6 => shift ? Graphics.PreviousLineButton : Graphics.NextLineButton,
            Avalonia.Input.Key.F8 => shift ? Graphics.PreviousToolButton : Graphics.NextToolButton,
            _ => null,
        };
        if (target is null || !target.IsEnabled)
        {
            return target is not null;
        }

        target.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        return true;
    }
}
