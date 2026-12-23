using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using CncStudio.App.Graphics;
using CncStudio.Core.Scene;

namespace CncStudio.App.Modules;

/// <summary>
/// Vista 3D do Trabalho torno. CAM-TORNO-PADRAO-01: a peça depois da operação escolhida, com o que ela cortou na cor dela e só a
/// trajetória dela, como na fresa. A cena vem do Core (<see cref="Core.Cam.LatheStockTimeline.Scene"/>). Não promete colisão.
/// </summary>
public sealed class JobSceneView : Grid
{
    private readonly GlSceneView _gl = new() { ShowPath = true, ShowRapids = true };
    private readonly TextBlock _status = new()
    {
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
        TextAlignment = TextAlignment.Center,
        TextWrapping = TextWrapping.Wrap,
        Opacity = 0.7,
        Margin = new Thickness(24),
    };

    // legenda das cores da trajetória, como na fresa
    private readonly Border _legend = new()
    {
        HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Top,
        Margin = new Thickness(8, 8, 64, 8),
        Background = Brush.Parse("#cc131922"),
        CornerRadius = new CornerRadius(6),
        Padding = new Thickness(8, 3),
        IsHitTestVisible = false,
        IsVisible = false,
    };

    private readonly StackPanel _legendKeys = new() { Orientation = Orientation.Horizontal, Spacing = 12 };
    private readonly TextBlock _legendHint = new() { FontSize = 11, Foreground = CamColors.MutedBrush };

    private bool _fitted;
    private bool _failed;

    public JobSceneView()
    {
        ScenePalette palette = ScenePalette.Realistic;
        _legendKeys.Children.Add(MillJobSceneView.LegendKey("Corte", palette.FeedPath, dashed: false));
        _legendKeys.Children.Add(MillJobSceneView.LegendKey("Entrada", palette.EntryPath, dashed: false));
        _legendKeys.Children.Add(MillJobSceneView.LegendKey("Rápido", palette.RapidPath, dashed: true));
        _legend.Child = new Panel { Children = { _legendKeys, _legendHint } };
        Children.Add(_gl);
        Children.Add(_status);
        Children.Add(_legend);
        _gl.Failed += (_, message) =>
        {
            _failed = true;
            _gl.IsVisible = _legend.IsVisible = false;
            _status.Text = "3D pela placa de vídeo indisponível (" + message + "). Use a vista 2D.";
            _status.IsVisible = true;
        };
    }

    /// <summary>
    /// Mostra a cena. <paramref name="hint"/>: o texto no lugar da legenda das cores quando não há trajetória na tela; vazio = sem legenda
    /// (Trajetória desligada); null = as cores.
    /// </summary>
    public void Show(SceneSnapshot scene, string? hint)
    {
        if (_failed)
        {
            return;
        }

        _status.IsVisible = false;
        _gl.IsVisible = true;
        _gl.Show(scene);
        _legend.IsVisible = hint is not { Length: 0 };
        _legendKeys.IsVisible = hint is null;
        _legendHint.IsVisible = hint is not null;
        _legendHint.Text = hint;
        if (!_fitted)
        {
            _fitted = true;
            // espera o controle ter tamanho antes de enquadrar
            Dispatcher.UIThread.Post(() => _gl.Fit(SceneView.Isometric), DispatcherPriority.Background);
        }
    }

    /// <summary>Sem cena para mostrar agora: o motivo. Com <paramref name="keep"/>, a cena de antes fica atrás do aviso.</summary>
    public void ShowStatus(string text, bool keep)
    {
        if (_failed)
        {
            return;
        }

        _gl.IsVisible = keep && _fitted;
        _legend.IsVisible = false;
        _status.Text = text;
        _status.IsVisible = true;
    }

    /// <summary>Enquadra de novo (vista pronta).</summary>
    public void Fit(SceneView view) => _gl.Fit(view);
}
