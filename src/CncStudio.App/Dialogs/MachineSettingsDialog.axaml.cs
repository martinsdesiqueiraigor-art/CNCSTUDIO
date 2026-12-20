using Avalonia.Controls;
using CncStudio.App.Settings;
using CncStudio.App.Setup;

namespace CncStudio.App.Dialogs;

/// <summary>
/// Edita o que é da máquina (limites de curso, números sem ponto, rápido, rotação máxima) sobre uma CÓPIA das configurações.
/// DESK-CODE-01: ferramentas e zeros ficam só no Setup de Usinagem. Fecha com a cópia editada (Salvar) ou null (Cancelar).
/// </summary>
public partial class MachineSettingsDialog : Window
{
    private readonly AppSettings _settings;

    // Construtor sem parâmetros exigido pelo carregador de XAML
    public MachineSettingsDialog()
        : this(new AppSettings())
    {
    }

    /// <summary>Passo do Setup pedido pelo aviso (null = só salvar).</summary>
    public int? RequestedStep { get; private set; }

    public MachineSettingsDialog(AppSettings settings)
    {
        InitializeComponent();
        _settings = settings.Clone();

        IntegerThousandthsOption.IsChecked = _settings.FanucIntegersAsThousandths;
        IntegerMmOption.IsChecked = !_settings.FanucIntegersAsThousandths;
        RapidRateInput.Value = (decimal)_settings.RapidRate;
        LimitsEnabledCheck.IsChecked = _settings.TravelLimitsEnabled;
        MinXInput.Value = (decimal?)_settings.LimitMinX;
        MaxXInput.Value = (decimal?)_settings.LimitMaxX;
        MinYInput.Value = (decimal?)_settings.LimitMinY;
        MaxYInput.Value = (decimal?)_settings.LimitMaxY;
        MinZInput.Value = (decimal?)_settings.LimitMinZ;
        MaxZInput.Value = (decimal?)_settings.LimitMaxZ;
        MaxSpindleInput.Value = (decimal)_settings.MaxSpindleSpeed;

        OkButton.Click += (_, _) => Close(BuildResult());
        CancelButton.Click += (_, _) => Close(null);
        VersionText.Text = "Casillas Code " + CncStudio.App.Diagnostics.ErrorHandling.Version.Display;
        AboutLicensesButton.Click += async (_, _) => await new ThirdPartyLicensesWindow().ShowDialog(this);
        AboutLogsButton.Click += (_, _) =>
        {
            try
            {
                System.IO.Directory.CreateDirectory(CncStudio.App.Diagnostics.ErrorHandling.Folder);
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(CncStudio.App.Diagnostics.ErrorHandling.Folder) { UseShellExecute = true });
            }
            catch (Exception)
            {
                // sem programa para abrir a pasta: nada a fazer
            }
        };
        OpenToolsButton.Click += (_, _) => CloseAndOpenSetup(SetupPanel.StepTools);
        OpenZerosButton.Click += (_, _) => CloseAndOpenSetup(SetupPanel.StepPosition);
    }

    private void CloseAndOpenSetup(int step)
    {
        RequestedStep = step;
        Close(BuildResult());
    }

    private AppSettings BuildResult()
    {
        _settings.FanucIntegersAsThousandths = IntegerThousandthsOption.IsChecked == true;
        _settings.RapidRate = (double)(RapidRateInput.Value ?? 10_000);
        _settings.TravelLimitsEnabled = LimitsEnabledCheck.IsChecked == true;
        _settings.LimitMinX = (double?)MinXInput.Value;
        _settings.LimitMaxX = (double?)MaxXInput.Value;
        _settings.LimitMinY = (double?)MinYInput.Value;
        _settings.LimitMaxY = (double?)MaxYInput.Value;
        _settings.LimitMinZ = (double?)MinZInput.Value;
        _settings.LimitMaxZ = (double?)MaxZInput.Value;
        _settings.MaxSpindleSpeed = (double)(MaxSpindleInput.Value ?? 4000);
        return _settings;
    }
}
