using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using CncStudio.App.Graphics;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;
using CncStudio.Core.Rendering;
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

    // CAM-GEOM-01: legenda da peça sem simulação
    private readonly StackPanel _partKeys = new() { Orientation = Orientation.Horizontal, Spacing = 12 };
    private readonly Control _looseKey = MillJobSceneView.LegendKey("Não é de torno", CamColors.NotTurned, dashed: false);
    private readonly Border _label = new()
    {
        HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Top,
        Background = Brush.Parse("#f014161b"),
        BorderBrush = CamColors.HoverBrush,
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(5),
        Padding = new Thickness(8, 3),
        IsHitTestVisible = false,
        IsVisible = false,
        Child = new TextBlock { FontSize = 12, FontWeight = FontWeight.SemiBold, Foreground = CamColors.TextBrush },
    };

    private readonly InspectOverlay _inspect;
    private SolidMesh? _measured;
    private int _measuredVersion;
    private SceneSnapshot? _scene;
    private SolidMesh? _hover;
    private int _hoverVersion;
    private object? _fittedPart;

    private bool _fitted;
    private bool _failed;

    public JobSceneView()
    {
        ScenePalette palette = ScenePalette.Realistic;
        _legendKeys.Children.Add(MillJobSceneView.LegendKey("Corte", palette.FeedPath, dashed: false));
        _legendKeys.Children.Add(MillJobSceneView.LegendKey("Entrada", palette.EntryPath, dashed: false));
        _legendKeys.Children.Add(MillJobSceneView.LegendKey("Rápido", palette.RapidPath, dashed: true));
        _legend.Child = new Panel { Children = { _legendKeys, _legendHint, _partKeys } };
        _partKeys.Children.Add(MillJobSceneView.LegendKey("Escolhida", CamColors.Chosen, dashed: false));
        _partKeys.Children.Add(_looseKey);
        Children.Add(_gl);
        Children.Add(_status);
        Children.Add(_legend);
        Children.Add(_inspect = new InspectOverlay(_gl));
        Children.Add(_label);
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

        Present(scene);
        _legend.IsVisible = hint is not { Length: 0 };
        _partKeys.IsVisible = false;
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

    /// <summary>
    /// Peça sem simulação, para escolher as geometrias. <paramref name="part"/>: a peça; quando muda, a vista enquadra de novo.
    /// </summary>
    public void ShowPart(SceneSnapshot scene, object part, bool notTurned)
    {
        if (_failed)
        {
            return;
        }

        Present(scene);
        _legend.IsVisible = _partKeys.IsVisible = true;
        _legendKeys.IsVisible = _legendHint.IsVisible = false;
        _looseKey.IsVisible = notTurned;
        if (!ReferenceEquals(part, _fittedPart))
        {
            _fittedPart = part;
            _fitted = true;
            Dispatcher.UIThread.Post(() => _gl.Fit(SceneView.Isometric), DispatcherPriority.Background);
        }
    }

    private void Present(SceneSnapshot scene)
    {
        _scene = scene;
        _status.IsVisible = false;
        _gl.IsVisible = true;
        List<SceneObjectState> objects = [.. scene.Objects];
        if (_measured is not null)
        {
            objects.Add(new SceneObjectState("medida", SceneRole.PaintedFace, _measured, _measuredVersion, Point3.Origin, true));
        }

        if (_hover is not null)
        {
            objects.Add(new SceneObjectState("mouse", SceneRole.PaintedFace, _hover, _hoverVersion, Point3.Origin, true));
        }

        _gl.Show(scene with { Objects = objects });
    }

    /// <summary>Acende em branco o que está sob o mouse; null apaga.</summary>
    public void SetHover(SolidMesh? faces)
    {
        if (faces is null && _hover is null)
        {
            return;
        }

        _hover = faces;
        _hoverVersion++;
        Again();
    }

    private void Again()
    {
        if (_scene is { } scene && _gl.IsVisible && !_status.IsVisible)
        {
            Present(scene);
        }
    }

    /// <summary>Inspecionar: pinta a geometria medida de azul e mostra o quadro; <paramref name="facts"/> null apaga.</summary>
    public void SetInspect(SolidMesh? faces, InspectFacts? facts, Point3 at = default, InspectGap? gap = null, string? note = null)
    {
        _inspect.Show(facts, at, gap, note);
        if (faces is not null || _measured is not null)
        {
            _measured = faces;
            _measuredVersion++;
            Again();
        }
    }

    /// <summary>Botão direito parado na vista.</summary>
    public event EventHandler? MenuRequested
    {
        add => _gl.MenuRequested += value;
        remove => _gl.MenuRequested -= value;
    }

    public void Frame(Bounds3 box) => _gl.Frame(box);

    /// <summary>Etiqueta ao lado do mouse; null esconde.</summary>
    public void ShowLabel(string? text, Point at)
    {
        _label.IsVisible = text is not null;
        if (text is null)
        {
            return;
        }

        ((TextBlock)_label.Child!).Text = text;
        _label.Measure(Size.Infinity);
        Size size = _label.DesiredSize.Deflate(_label.Margin);
        _label.Margin = new Thickness(Math.Clamp(at.X + 14, 0, Math.Max(0, Bounds.Width - size.Width)), Math.Clamp(at.Y + 18, 0, Math.Max(0, Bounds.Height - size.Height)), 0, 0);
    }

    /// <summary>Clique e mouse na vista 3D (raio na cena).</summary>
    public event EventHandler<SceneClickEventArgs>? SceneClicked
    {
        add => _gl.SceneClicked += value;
        remove => _gl.SceneClicked -= value;
    }

    public event EventHandler<SceneClickEventArgs?>? SceneHovered
    {
        add => _gl.SceneHovered += value;
        remove => _gl.SceneHovered -= value;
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
