using Avalonia.Platform.Storage;
using CncStudio.App.Dialogs;
using CncStudio.Core.Preferences;

namespace CncStudio.App;

/// <summary>
/// DESK-FAIXA-01 S8: exportar e importar as configurações num .json (Config. › Levar para outro PC). Sem internet.
/// Importar mostra o que vai mudar e pede confirmação; arquivo de outro programa dá aviso e não muda nada.
/// </summary>
public partial class MainWindow
{
    private PortableSettings CurrentPortable() => new()
    {
        Machine = _settings.Machine,
        TravelLimitsEnabled = _settings.TravelLimitsEnabled,
        LimitMinX = _settings.LimitMinX,
        LimitMaxX = _settings.LimitMaxX,
        LimitMinY = _settings.LimitMinY,
        LimitMaxY = _settings.LimitMaxY,
        LimitMinZ = _settings.LimitMinZ,
        LimitMaxZ = _settings.LimitMaxZ,
        RapidRate = _settings.RapidRate,
        MaxSpindleSpeed = _settings.MaxSpindleSpeed,
        FanucIntegersAsThousandths = _settings.FanucIntegersAsThousandths,
        Theme = _settings.Theme,
        Cmyk = _settings.Cmyk,
        EditorFontSize = _settings.EditorFontSize,
        ShowCodeHelp = _settings.ShowCodeHelp,
        LineMotionTint = _settings.LineMotionTint,
        SimSpeed = _settings.SimSpeed ?? Graphics.SpeedFactor,
    };

    private async Task ExportSettingsAsync()
    {
        IStorageFile? file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Exportar configurações do Casillas Code",
            SuggestedFileName = "configuracoes-casillas-code.json",
            DefaultExtension = "json",
            FileTypeChoices = [new FilePickerFileType("Configurações do Casillas Code") { Patterns = ["*.json"] }],
        });
        if (file is null)
        {
            return;
        }

        await using Stream stream = await file.OpenWriteAsync();
        stream.SetLength(0);
        await using var writer = new StreamWriter(stream);
        await writer.WriteAsync(CurrentPortable().Write());
        AnalysisStatus.Text = $"Configurações exportadas para {file.Name}.";
    }

    private async Task ImportSettingsAsync()
    {
        IReadOnlyList<IStorageFile> files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Importar configurações do Casillas Code",
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType("Configurações do Casillas Code") { Patterns = ["*.json"] }],
        });
        if (files.Count == 0)
        {
            return;
        }

        string text;
        await using (Stream stream = await files[0].OpenReadAsync())
        using (var reader = new StreamReader(stream))
        {
            text = await reader.ReadToEndAsync();
        }

        var (read, limitsInFile, error) = PortableSettings.Read(text);
        if (read is null)
        {
            await new ConfirmDialog(error + "\n\nNada foi mudado.", ["OK"], defaultButton: 0, cancelButton: 0).ShowDialog<int?>(this);
            return;
        }

        PortableSettings now = CurrentPortable();
        var changes = new List<string>();
        void Add<T>(string label, T? current, T? incoming, Func<T?, string> show, bool present = true)
        {
            if (present && !EqualityComparer<T?>.Default.Equals(current, incoming))
            {
                changes.Add($"• {label}: {show(current)} → {show(incoming)}");
            }
        }

        string yes(bool? b) => b == true ? "sim" : "não";
        string num(double? d) => PortableSettings.Show(d);
        if (read.Machine is not null) Add("Máquina", now.Machine, read.Machine, m => m switch { "Mill" => "Fresa", "Lathe" => "Torno", _ => "Automático" });
        if (read.TravelLimitsEnabled is not null) Add("Avisar limites de curso", now.TravelLimitsEnabled, read.TravelLimitsEnabled, yes);
        Add("Limite X mínimo", now.LimitMinX, read.LimitMinX, num, limitsInFile.Contains("LimitMinX"));
        Add("Limite X máximo", now.LimitMaxX, read.LimitMaxX, num, limitsInFile.Contains("LimitMaxX"));
        Add("Limite Y mínimo", now.LimitMinY, read.LimitMinY, num, limitsInFile.Contains("LimitMinY"));
        Add("Limite Y máximo", now.LimitMaxY, read.LimitMaxY, num, limitsInFile.Contains("LimitMaxY"));
        Add("Limite Z mínimo", now.LimitMinZ, read.LimitMinZ, num, limitsInFile.Contains("LimitMinZ"));
        Add("Limite Z máximo", now.LimitMaxZ, read.LimitMaxZ, num, limitsInFile.Contains("LimitMaxZ"));
        if (read.RapidRate is not null) Add("G00 (mm/min)", now.RapidRate, read.RapidRate, num);
        if (read.MaxSpindleSpeed is not null) Add("Rotação máxima G96 (rpm)", now.MaxSpindleSpeed, read.MaxSpindleSpeed, num);
        if (read.FanucIntegersAsThousandths is not null) Add("Números sem ponto", now.FanucIntegersAsThousandths, read.FanucIntegersAsThousandths, b => b == true ? "X10 = 0,010 mm" : "X10 = 10 mm");
        if (read.Theme is not null) Add("Tema", now.Theme, read.Theme, t => t == "Light" ? "claro" : "escuro");
        if (read.Cmyk is not null) Add("CMYK", now.Cmyk, read.Cmyk, yes);
        if (read.EditorFontSize is not null) Add("Fonte do editor", now.EditorFontSize, read.EditorFontSize, num);
        if (read.ShowCodeHelp is not null) Add("Explicar ao parar o mouse", now.ShowCodeHelp, read.ShowCodeHelp, yes);
        if (read.LineMotionTint is not null) Add("Fundo colorido nas linhas", now.LineMotionTint, read.LineMotionTint, yes);
        if (read.SimSpeed is not null) Add("Velocidade do play", now.SimSpeed, read.SimSpeed, v => $"{v}×");

        if (changes.Count == 0)
        {
            await new ConfirmDialog("O arquivo tem as mesmas configurações deste computador. Nada a mudar.", ["OK"], defaultButton: 0, cancelButton: 0).ShowDialog<int?>(this);
            return;
        }

        var ask = new ConfirmDialog($"Importar {files[0].Name}? Vai mudar:\n\n{string.Join("\n", changes)}", ["Importar", "Cancelar"], defaultButton: 0, cancelButton: 1);
        if (await ask.ShowDialog<int?>(this) != 0)
        {
            return;
        }

        ApplyPortable(read, limitsInFile);
        AnalysisStatus.Text = $"Configurações importadas de {files[0].Name} ({changes.Count} mudança(s)).";
    }

    private void ApplyPortable(PortableSettings p, IReadOnlySet<string> limitsInFile)
    {
        _settings.TravelLimitsEnabled = p.TravelLimitsEnabled ?? _settings.TravelLimitsEnabled;
        if (limitsInFile.Contains("LimitMinX")) _settings.LimitMinX = p.LimitMinX;
        if (limitsInFile.Contains("LimitMaxX")) _settings.LimitMaxX = p.LimitMaxX;
        if (limitsInFile.Contains("LimitMinY")) _settings.LimitMinY = p.LimitMinY;
        if (limitsInFile.Contains("LimitMaxY")) _settings.LimitMaxY = p.LimitMaxY;
        if (limitsInFile.Contains("LimitMinZ")) _settings.LimitMinZ = p.LimitMinZ;
        if (limitsInFile.Contains("LimitMaxZ")) _settings.LimitMaxZ = p.LimitMaxZ;
        _settings.RapidRate = p.RapidRate ?? _settings.RapidRate;
        _settings.MaxSpindleSpeed = p.MaxSpindleSpeed ?? _settings.MaxSpindleSpeed;
        _settings.FanucIntegersAsThousandths = p.FanucIntegersAsThousandths ?? _settings.FanucIntegersAsThousandths;

        // O que tem controle na tela passa pelo controle (ele grava e aplica)
        if (p.Theme is { } theme)
        {
            ApplyTheme(theme);
        }

        if (p.Cmyk is { } cmyk)
        {
            CmykButton.IsChecked = cmyk;
        }

        if (p.EditorFontSize is { } font)
        {
            SetFontSize(font);
        }

        if (p.ShowCodeHelp is { } help)
        {
            CodeHelpCheck.IsChecked = help;
        }

        if (p.LineMotionTint is { } tint)
        {
            LineTintCheck.IsChecked = tint;
        }

        if (p.SimSpeed is { } speed)
        {
            Graphics.SpeedFactor = speed;
            _settings.SimSpeed = Graphics.SpeedFactor;
        }

        if (p.Machine is { } machine)
        {
            MachineCombo.SelectedIndex = machine switch { "Mill" => 1, "Lathe" => 2, _ => 0 };
        }

        _settings.Save();
        StartAnalysis();
        if (IsConfigPageOpen)
        {
            _configPage?.Open();
        }
    }
}
