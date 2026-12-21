using Avalonia.Threading;
using CncStudio.App.Dnc;
using CncStudio.Core.Dialects;

namespace CncStudio.App;

/// <summary>
/// DESK-DNC-01: aba Máquina do topo. O painel do DNC abre no lugar do gráfico, ao lado do programa (como o Setup);
/// Editar, Dividida ou Simular voltam ao gráfico. Durante o envio o editor fica só leitura (o que sai é o texto do Enviar).
/// </summary>
public partial class MainWindow
{
    private DncPanel? _dncPanel;
    private DispatcherTimer? _dncRefresh;

    /// <summary>Painel do DNC (null = ainda não aberto). Para as fotos sem tela.</summary>
    internal DncPanel? MachinePanel => _dncPanel;

    private void InitMachineTab()
    {
        TabMachineButton.Click += (_, _) => ShowMachinePage(true);
    }

    /// <summary>Programa mudou (texto ou aba): prepara de novo a prévia do envio, sem pesar a digitação.</summary>
    private void RefreshMachineSoon()
    {
        if (_dncPanel is null || !MachineHost.IsVisible)
        {
            return;
        }

        _dncRefresh ??= new DispatcherTimer(TimeSpan.FromMilliseconds(400), DispatcherPriority.Background, (_, _) =>
        {
            _dncRefresh!.Stop();
            _dncPanel?.RefreshSend();
        });
        _dncRefresh.Stop();
        _dncRefresh.Start();
    }

    internal void ShowMachinePage(bool show)
    {
        if (show && _setupPanel is not null)
        {
            return; // o Setup aberto fica até ser fechado (Cancelar ou Salvar)
        }

        if (!show && _dncPanel?.IsBusy == true)
        {
            AnalysisStatus.Text = "Transmissão em andamento na aba Máquina: Parar antes de sair.";
            return;
        }

        if (show && IsHelpPageOpen)
        {
            ShowHelpPage(false); // DESK-FAIXA-01: a aba Máquina fecha a Ajuda e a Config.
        }

        if (show && IsConfigPageOpen)
        {
            ShowConfigPage(false);
        }

        if (show)
        {
            CycleHost.IsVisible = false;
            ShowFilePage(false);
            Graphics.PauseSimulation();
            if (_dncPanel is null)
            {
                _dncPanel = new DncPanel(_settings, () => new DncProgram(Editor.Text, _active.DisplayName, CurrentDialect switch
                {
                    Dialect.Siemens => "Siemens",
                    Dialect.Mcs => "MCS",
                    _ => "Fanuc",
                }));
                _dncPanel.LineSent += line =>
                {
                    if (line >= 1 && line <= Editor.Document.LineCount)
                    {
                        Editor.TextArea.Caret.Line = line;
                        Editor.ScrollToLine(line);
                    }
                };
                _dncPanel.Received += (name, text) => Dispatcher.UIThread.Post(() => LoadText(text, null, name));
                _dncPanel.BusyChanged += busy => Editor.IsReadOnly = busy;
            }

            MachineHost.Content = _dncPanel;
            _dncPanel.RefreshSend();
        }

        MachineHost.IsVisible = show;
        StatisticsPane.IsVisible = false;
        Graphics.IsVisible = !show && _setupPanel is null;
        if (show && _editorCollapsed)
        {
            SetEditorCollapsed(false);
        }

        ApplyCodeColumns();
    }
}
