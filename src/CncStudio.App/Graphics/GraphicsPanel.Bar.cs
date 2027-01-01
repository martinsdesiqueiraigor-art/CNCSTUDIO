using Avalonia;
using Avalonia.Controls;
using CncStudio.Core.Scene;

namespace CncStudio.App.Graphics;

/// <summary>CODE-TELA-01: a barra de botões que flutua no gráfico e o cubo de vistas do 3D.</summary>
public partial class GraphicsPanel
{
    private const double BarMargin = 8;

    /// <summary>Quanto a barra encolheu: 0 = inteira; 1 = Trajetória, Rápidos e Ferramenta só no Mostrar; 2 = vistas só com o ícone.</summary>
    internal int BarLevel { get; private set; }

    private void InitBar()
    {
        Cube.Pick = ChooseView;
        GraphArea.SizeChanged += (_, _) => FitBar();
        PanelOverlay.PlaceChanged += (_, _) => FitBar();
    }

    /// <summary>A barra fica no maior tamanho que cabe ao lado do painel Posição; se nem o menor cabe, o painel no lugar de fábrica desce.</summary>
    internal void FitBar()
    {
        double area = GraphArea.Bounds.Width;
        if (area <= 0)
        {
            return;
        }

        double beside = area - 2 * BarMargin - (PanelOverlay.IsPlaced ? 0 : ControlPanelOverlay.Edge + PanelOverlay.PlacedWidth);
        double width = 0;
        for (int level = 0; level <= 2; level++)
        {
            BarLevel = level;
            QuickChecks.IsVisible = level == 0;
            ViewIcons.Classes.Set("textOnly", level < 2);
            ViewIcons.Classes.Set("iconOnly", level == 2);
            FitButton.Classes.Set("iconOnly", level == 2);
            GraphicsToolbar.InvalidateMeasure();
            GraphicsToolbar.Measure(Size.Infinity);
            width = GraphicsToolbar.DesiredSize.Width;
            if (width <= beside)
            {
                break;
            }
        }

        PanelOverlay.DefaultTop = width <= beside ? ControlPanelOverlay.Edge : ControlPanelOverlay.Edge + 42;
    }

    /// <summary>O cubo só vale no 3D.</summary>
    private void UpdateCube() => Cube.IsVisible = _show3D;
}
