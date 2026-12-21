using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;

namespace CncStudio.App;

/// <summary>
/// DESK-FAIXA-01 S3: o Code reabre como foi fechado: tamanho e posição da janela, largura do editor em cada modo,
/// 2D/3D e vista do gráfico, lista de erros aberta. Tudo opcional no config.json (ausente = como antes).
/// </summary>
public partial class MainWindow
{
    private bool _layoutRestored;

    /// <summary>Tamanho e posição antes de mostrar a janela; fora de todas as telas (monitor desligado) = no centro.</summary>
    private void RestoreWindowPlacement()
    {
        if (_settings.WindowWidth is { } w && _settings.WindowHeight is { } h && w >= MinWidth && h >= MinHeight)
        {
            Width = w;
            Height = h;
        }

        if (_settings.WindowX is { } x && _settings.WindowY is { } y)
        {
            var corner = new PixelPoint(x + 40, y + 20);
            if (Screens.All.Any(s => s.WorkingArea.Contains(corner)))
            {
                WindowStartupLocation = WindowStartupLocation.Manual;
                Position = new PixelPoint(x, y);
            }
        }

        if (_settings.WindowMaximized == true)
        {
            WindowState = WindowState.Maximized;
        }

        if (_settings.DiagnosticsOpen == true)
        {
            DiagnosticsExpand.IsChecked = true;
        }

        // O gráfico decide o modo ao abrir o programa; a escolha guardada vem depois
        Dispatcher.UIThread.Post(RestoreGraphLayout, DispatcherPriority.Background);
    }

    private void RestoreGraphLayout()
    {
        _layoutRestored = true;
        ToggleButton? mode = _settings.GraphMode switch
        {
            "2D" => Graphics.Mode2D,
            "2D3D" => Graphics.Mode2D3D,
            "3D" => Graphics.Mode3D,
            _ => null,
        };
        if (mode is { IsVisible: true, IsChecked: not true })
        {
            mode.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        }

        ToggleButton? view = _settings.GraphView switch
        {
            "Iso" => Graphics.IsoView,
            "Top" => Graphics.TopView,
            "Front" => Graphics.FrontView,
            "Side" => Graphics.SideView,
            _ => null,
        };
        if (view is { IsChecked: not true })
        {
            view.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        }
    }

    /// <summary>Guarda a janela e o layout (chamado ao fechar).</summary>
    private void SaveLayout()
    {
        RememberEditorShare();
        _settings.WindowMaximized = WindowState == WindowState.Maximized;
        if (WindowState == WindowState.Normal)
        {
            _settings.WindowWidth = Width;
            _settings.WindowHeight = Height;
            _settings.WindowX = Position.X;
            _settings.WindowY = Position.Y;
        }

        if (_layoutRestored)
        {
            _settings.GraphMode = Graphics.Mode3D.IsChecked == true ? "3D" : Graphics.Mode2D3D.IsChecked == true ? "2D3D" : Graphics.Mode2D.IsChecked == true ? "2D" : _settings.GraphMode;
            _settings.GraphView = Graphics.IsoView.IsChecked == true ? "Iso" : Graphics.TopView.IsChecked == true ? "Top"
                : Graphics.FrontView.IsChecked == true ? "Front" : Graphics.SideView.IsChecked == true ? "Side" : _settings.GraphView;
        }

        _settings.DiagnosticsOpen = DiagnosticsExpand.IsChecked == true;
    }

    /// <summary>Guarda a largura que o editor tem agora no modo atual (depois de arrastar a divisória).</summary>
    private void RememberEditorShare()
    {
        ColumnDefinitions columns = MainArea.ColumnDefinitions;
        bool plain = !_editorCollapsed && !SetupHost.IsVisible && !MachineHost.IsVisible && ViewPane.IsVisible;
        double editor = columns[0].ActualWidth, graph = columns[2].ActualWidth;
        if (!plain || editor <= 0 || graph <= 0 || _codeLayout == LayoutEdit)
        {
            return;
        }

        double share = Math.Clamp(editor / (editor + graph), 0.15, 0.85);
        if (_codeLayout == LayoutSim)
        {
            _settings.EditorShareSim = share;
        }
        else
        {
            _settings.EditorShareSplit = share;
        }
    }

    /// <summary>Parte do editor guardada para o modo (null = a de sempre).</summary>
    private double? EditorShare(string layout) => layout switch
    {
        LayoutSim => _settings.EditorShareSim,
        LayoutSplit => _settings.EditorShareSplit,
        _ => null,
    };
}
