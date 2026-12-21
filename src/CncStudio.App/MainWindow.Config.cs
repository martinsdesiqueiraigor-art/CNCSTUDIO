using CncStudio.App.Settings;
using CncStudio.Core.Dialects;

namespace CncStudio.App;

/// <summary>
/// DESK-FAIXA-01 S8: a aba Config. abre a página de configurações (no lugar do menu e da janela de antes).
/// Salvar grava só os campos de Máquina e Programa; o resto da página vale na hora, como nos menus de antes.
/// </summary>
public partial class MainWindow
{
    private ConfigPage? _configPage;

    private bool IsConfigPageOpen => ConfigHost.IsVisible;

    private void InitConfigPage()
    {
        TabConfigButton.Flyout = null;
        TabConfigButton.Click += (_, _) => ShowConfigPage(!IsConfigPageOpen);
    }

    private void ShowConfigPage(bool show, string section = ConfigPage.Machine)
    {
        if (show)
        {
            _configPage ??= CreateConfigPage();
            FilePage.IsVisible = false;
            HelpHost.IsVisible = false;
            HelpChip.Classes.Set("on", false);
            _configPage.Open(section);
        }

        ConfigHost.IsVisible = show;
        UpdateTopTabs();
    }

    private ConfigPage CreateConfigPage()
    {
        var page = new ConfigPage
        {
            GetSettings = () => _settings,
            GetMachineLabel = () => (MachineChipText.Text ?? "", CurrentDialect switch { Dialect.Siemens => "Siemens", Dialect.Mcs => "MCS", _ => "Fanuc" }),
            GetLive = () => new LiveOptions(
                LightTheme: _settings.Theme == "Light",
                Cmyk: CmykButton.IsChecked == true,
                FontSize: Editor.FontSize,
                Explain: CodeHelpCheck.IsChecked == true,
                LineTint: LineTintCheck.IsChecked == true,
                Speed: Graphics.SpeedFactor,
                HighDetail: Graphics.HighDetailCheck.IsChecked == true,
                SectionAvailable: Graphics.SectionCheck.IsVisible,
                Section: Graphics.SectionCheck.IsChecked == true),
        };
        page.SaveRequested += edited =>
        {
            // Só os campos da página (Máquina e Programa); fonte, tema e velocidade já foram gravados na hora
            _settings.TravelLimitsEnabled = edited.TravelLimitsEnabled;
            _settings.LimitMinX = edited.LimitMinX;
            _settings.LimitMaxX = edited.LimitMaxX;
            _settings.LimitMinY = edited.LimitMinY;
            _settings.LimitMaxY = edited.LimitMaxY;
            _settings.LimitMinZ = edited.LimitMinZ;
            _settings.LimitMaxZ = edited.LimitMaxZ;
            _settings.RapidRate = edited.RapidRate;
            _settings.MaxSpindleSpeed = edited.MaxSpindleSpeed;
            _settings.FanucIntegersAsThousandths = edited.FanucIntegersAsThousandths;
            _settings.Save();
            ShowConfigPage(false);
            StartAnalysis(); // números sem ponto e limites mudam a trajetória; a simulação é refeita junto
            AnalysisStatus.Text = "Configurações salvas.";
        };
        page.CancelRequested += () => ShowConfigPage(false);
        page.LiveChanged += (key, value) =>
        {
            switch (key)
            {
                case "theme":
                    ApplyTheme((string)value);
                    break;
                case "cmyk":
                    CmykButton.IsChecked = (bool)value;
                    break;
                case "font":
                    SetFontSize((double)value);
                    break;
                case "explain":
                    CodeHelpCheck.IsChecked = (bool)value;
                    break;
                case "tint":
                    LineTintCheck.IsChecked = (bool)value;
                    break;
                case "speed":
                    Graphics.SpeedFactor = (int)value;
                    _settings.SimSpeed = (int)value;
                    break;
                case "hd":
                    Graphics.HighDetailCheck.IsChecked = (bool)value;
                    break;
                case "section":
                    Graphics.SectionCheck.IsChecked = (bool)value;
                    break;
            }

            _settings.Save();
        };
        page.ToolsRequested += () =>
        {
            ShowConfigPage(false);
            OpenSetupAt(Setup.SetupPanel.StepTools);
        };
        page.DncRequested += () =>
        {
            ShowConfigPage(false);
            ShowMachinePage(true);
        };
        page.AccountRequested += async () => await OpenAccountAsync();
        page.ExportRequested += async () => await ExportSettingsAsync();
        page.ImportRequested += async () => await ImportSettingsAsync();
        ConfigHost.Content = page;
        return page;
    }
}
