using Avalonia.Threading;
using CncStudio.App.Dialogs;
using CncStudio.App.Setup;
using CncStudio.Core.Cam;
using CncStudio.Core.Dialects;
using CncStudio.Core.Geometry;
using CncStudio.Core.Execution;
using CncStudio.Core.Setup;
using CncStudio.Core.Simulation;

namespace CncStudio.App;

/// <summary>
/// SETUP-DESK-01: o Setup de Usinagem abre no lugar do gráfico, ao lado do programa (substitui o antigo diálogo do bruto). A
/// simulação pausa enquanto ele está aberto; o gráfico volta ao fechar. "Salvar e simular" refaz a análise e dá play.
/// </summary>
public partial class MainWindow
{
    private SetupPanel? _setupPanel;
    private bool _playAfterAnalysis;

    /// <summary>Setup aberto agora (null = gráfico à vista). Para as fotos sem tela.</summary>
    internal SetupPanel? OpenSetup => _setupPanel;

    internal void OpenSetupPanel()
    {
        if (_setupPanel is not null)
        {
            _setupPanel.Focus();
            return;
        }

        MachineKind machine = CurrentAnalysis?.ToolPath.Machine ?? MachineKind.Mill;
        Bounds3 cutting = CurrentAnalysis?.ToolPath.CuttingBounds ?? Bounds3.Empty;
        OpenProgram doc = _active;

        // CAM-13: o bruto que veio do CAM aparece com a etiqueta "do CAM"; salvar sem editar não o converte em bloco
        bool fromCam = CamHandoffCode.StockFromCam(doc.Setup, doc.CamPackage);
        string? camNote = CamNoteFor(HandoffNoticeKind.StockDiffers, HandoffNoticeKind.StepStock, HandoffNoticeKind.NoStock);
        string dialect = CurrentDialect switch { Dialect.Siemens => "Siemens", Dialect.Mcs => "MCS", _ => "Fanuc" };
        // T que o programa chama (número e linha); porta-ferramenta da fresa nova = o último salvo (1ª vez BT40 com ER32: Ø50 × 60, como no web)
        var used = CurrentAnalysis?.ToolPath.ToolChanges.Select(c => (c.Tool, c.LineNumber)).ToList() ?? [];
        (double, double) holder = (_settings.LastHolderDiameter is > 0 and { } hd ? hd : 50, _settings.LastHolderLength is > 0 and { } hl ? hl : 60);
        var panel = new SetupPanel(doc.Setup, machine, cutting, Editor.Text, dialect, fromCam, camNote, used, holder);
        panel.Finished += result => CloseSetupPanel(doc, result);
        _setupPanel = panel;

        Graphics.PauseSimulation();
        ShowFilePage(false);
        StatisticsPane.IsVisible = false;
        Graphics.IsVisible = false;
        SetupHost.Content = panel;
        SetupHost.IsVisible = true;
        if (_editorCollapsed)
        {
            SetEditorCollapsed(false);
        }

        ApplyCodeColumns();
        Dispatcher.UIThread.Post(() => panel.Focus(), DispatcherPriority.Background);
    }

    private void CloseSetupPanel(OpenProgram doc, SetupPanelResult? result)
    {
        SetupHost.Content = null;
        SetupHost.IsVisible = false;
        Graphics.IsVisible = true;
        _setupPanel = null;
        ApplyCodeColumns();
        Editor.Focus();
        if (result is null)
        {
            return;
        }

        bool changed = ApplySetupResult(doc, result);
        if (result.Simulate && doc == _active)
        {
            if (changed)
            {
                _playAfterAnalysis = true; // a análise nova termina e dá play
            }
            else
            {
                Graphics.PlaySimulation();
            }
        }
    }

    /// <summary>Guarda o bruto e a fixação escolhidos no setup do programa (ferramentas e o resto são preservados). false = nada mudou.</summary>
    private bool ApplySetupResult(OpenProgram doc, SetupPanelResult result)
    {
        StockChoice choice = result.Stock;
        if (result.LastHolder is { } last)
        {
            (_settings.LastHolderDiameter, _settings.LastHolderLength) = (last.D, last.L);
        }

        if (choice.Unchanged && result.Fixtures is null && result.Tools is null)
        {
            _settings.Save();
            return false;
        }

        MachiningSetup setup = doc.Setup.Clone();
        if (!choice.Unchanged)
        {
            if (choice.Stock is { } stock)
            {
                stock.Material = setup.Stock?.Material ?? "Aço";
            }

            setup.Stock = choice.Stock;
        }

        if (result.Fixtures is { } fixtures)
        {
            setup.Fixtures = fixtures;
        }

        if (result.Tools is { } tools)
        {
            setup.Tools = tools;
        }

        doc.Setup = setup;
        _settings.SetSetup(doc.SetupKey, setup);
        _settings.Save();
        if (doc == _active)
        {
            StartAnalysis(); // redesenha backplot e refaz a simulação com o bruto novo
            return true;
        }

        return false;
    }

    /// <summary>Chamado ao fim de cada análise: dá play quando o Setup pediu "Salvar e simular".</summary>
    private void PlayIfAsked()
    {
        if (!_playAfterAnalysis)
        {
            return;
        }

        _playAfterAnalysis = false;
        Dispatcher.UIThread.Post(Graphics.PlaySimulation, DispatcherPriority.Background);
    }
}
