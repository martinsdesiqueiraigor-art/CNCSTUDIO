using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using CncStudio.Core.Execution;
using CncStudio.Core.Scene;
using CncStudio.Core.Statistics;
using CncStudio.Core.Trajectory;

namespace CncStudio.Web;

/// <summary>
/// WEB-SIM-BARRA-01: a barra da simulação fica suspensa dentro do gráfico. No 2D é o painel do Avalonia
/// (<c>SimFooter</c>, por cima do backplot); no 3D sozinho o scene3d.js desenha a mesma barra em HTML,
/// porque o 3D do navegador fica por cima de tudo do app. Os dois leem e gravam a mesma borda
/// (embaixo ou em cima) e o mesmo "recolhida".
/// </summary>
public partial class MainView
{
    private const string BarEdgeKey = "cc.simbar.edge";
    private const string BarCollapsedKey = "cc.simbar.min";

    /// <summary>Largura da barra a partir da qual a linha do tempo entra na linha dos botões (PC).</summary>
    private const double BarWideWidth = 600;

    /// <summary>Altura do painel de posição (HUD) no canto de cima: a barra em cima fica abaixo dele.</summary>
    private const int HudInset = 60;

    /// <summary>Largura do painel de posição aberto (PC).</summary>
    private const int PanelWidth = 260;

    /// <summary>Altura do painel no canto (recolhido ou aberto, como o control-panel.js decide e guarda).</summary>
    private static int PanelInset(double width)
    {
        string? saved = Stored("cc.panel.collapsed");
        bool collapsed = saved is null ? width < 520 : saved == "1";
        return collapsed ? HudInset : 200;
    }

    private bool PanelShown => _panelWanted && _panelView is not null;

    private bool _barTop;
    private bool _barCollapsed;
    private Point? _gripStart;
    private bool _gripMoved;
    private Point _gripLast;
    private string _simCompact = "";

    private void WireSimBar()
    {
        _barTop = Stored(BarEdgeKey) == "top";
        _barCollapsed = Stored(BarCollapsedKey) == "1";
        VisualLabel.IsVisible = false; // só o olho, como no 3D

        SimGrip.PointerPressed += (_, e) =>
        {
            _gripStart = _gripLast = e.GetPosition(PlotsGrid);
            _gripMoved = false;
            e.Pointer.Capture(SimGrip);
            e.Handled = true;
        };
        SimGrip.PointerMoved += (_, e) =>
        {
            if (_gripStart is not { } start)
            {
                return;
            }

            Point p = e.GetPosition(PlotsGrid);
            _gripLast = p;
            if (!_gripMoved && Math.Abs(p.Y - start.Y) < 8 && Math.Abs(p.X - start.X) < 8)
            {
                return;
            }

            _gripMoved = true;
            SimFooter.RenderTransform = new TranslateTransform(0, p.Y - start.Y);
            e.Handled = true;
        };
        SimGrip.PointerReleased += (_, e) =>
        {
            _gripLast = e.GetPosition(PlotsGrid);
            EndGripDrag();
            e.Pointer.Capture(null);
            e.Handled = true;
        };
        SimGrip.PointerCaptureLost += (_, _) => EndGripDrag();

        SimCollapseButton.Click += (_, _) => SetBarCollapsed(!_barCollapsed);
        SimInfoButton.Click += (_, _) =>
        {
            GraphInfo.IsVisible = !GraphInfo.IsVisible;
            ApplySimBarLayout();
        };
        SimFooter.SizeChanged += (_, _) => ApplySimBarLayout();
        FloatTools.SizeChanged += (_, _) => ApplySimBarLayout();
        Backplot.SizeChanged += (_, _) => ApplySimBarLayout();

        // As estatísticas abriam pelo chip "Ciclo" do gráfico: agora ficam no status completo
        var stats = new Button { Content = "Estatísticas ›", FontSize = 12, MinHeight = 30, Padding = new Thickness(10, 2), Margin = new Thickness(0, 4, 0, 2) };
        stats.Click += (_, _) => OpenStats();
        GraphInfo.Children.Add(stats);
        ApplySimBarLayout();
    }

    /// <summary>Fim do arraste da alça: um toque troca de borda; arrastada, gruda na borda mais perto de onde soltou.</summary>
    private void EndGripDrag()
    {
        if (_gripStart is null)
        {
            return;
        }

        _gripStart = null;
        SetBarEdge(_gripMoved ? _gripLast.Y < PlotsGrid.Bounds.Height / 2 : !_barTop);
    }

    private void SetBarEdge(bool top)
    {
        _barTop = top;
        Store(BarEdgeKey, top ? "top" : "bottom");
        SimFooter.RenderTransform = null;
        ApplySimBarLayout();
        UpdateCompactStatus(); // leva a borda à barra do 3D
    }

    private void SetBarCollapsed(bool collapsed)
    {
        _barCollapsed = collapsed;
        Store(BarCollapsedKey, collapsed ? "1" : "0");
        ApplySimBarLayout();
        UpdateCompactStatus();
    }

    /// <summary>A barra do 3D mudou de borda ou foi recolhida: a do 2D acompanha (o JS já gravou).</summary>
    private void SyncBarFrom3D(string command, double value)
    {
        if (command == "edge")
        {
            _barTop = value > 0;
        }
        else
        {
            _barCollapsed = value > 0;
        }

        ApplySimBarLayout();
        UpdateCompactStatus();
    }

    /// <summary>Borda, recolhida e disposição (linha do tempo na linha dos botões quando a barra é larga).</summary>
    private void ApplySimBarLayout()
    {
        bool c = _barCollapsed;
        SimFooter.VerticalAlignment = _barTop ? VerticalAlignment.Top : VerticalAlignment.Bottom;
        SimFooter.HorizontalAlignment = c ? HorizontalAlignment.Center : HorizontalAlignment.Stretch;
        // Em cima, a barra não cobre a coluna de botões soltos da direita
        double reserve = !_barTop || !FloatTools.IsVisible ? 0 : FloatTools.Bounds.Width > 0 ? FloatTools.Bounds.Width + 8 : FloatToolsWidth;
        double area = Backplot.Bounds.Width > 0 ? Backplot.Bounds.Width : PlotsGrid.Bounds.Width; // a barra do 2D mora na coluna do 2D
        // Em cima e com folga (PC): a barra encosta à direita, ao lado do painel; senão fica abaixo dele
        bool beside = _barTop && area - 16 - reserve >= 760 + PanelWidth;
        SimFooter.Margin = new Thickness(8, _barTop && PanelShown && !beside ? 8 + PanelInset(area) : 8, 8 + reserve, 8);
        bool roomy = area <= 0 || area - 16 - reserve >= 380; // estreita: Visual e velocidade saem
        SimFooter.CornerRadius = new CornerRadius(c ? 24 : 14);
        foreach (Control control in new Control[] { SimStartButton, SimBackButton, SimStepButton, SimEndButton })
        {
            control.IsVisible = !c;
        }

        VisualButton.IsVisible = !c && roomy;
        SpeedButton.IsVisible = !c && roomy;

        SimStatusRow.IsVisible = !c;
        GraphInfo.IsVisible = GraphInfo.IsVisible && !c;
        SimFooter.Width = beside && !c ? 760 : double.NaN;
        if (beside)
        {
            SimFooter.HorizontalAlignment = HorizontalAlignment.Right;
        }

        SimCollapseIcon.Data = Geometry.Parse(c ? "M2,8 L10,8 L6,3 Z" : "M2,4 L10,4 L6,9 Z");
        SimInfoIcon.Data = Geometry.Parse(GraphInfo.IsVisible ? "M2,8 L10,8 L6,3 Z" : "M2,4 L10,4 L6,9 Z");
        ToolTip.SetTip(SimCollapseButton, c ? "Abrir a barra" : "Recolher a barra");

        // Recolhida: alça, play, passo/total e ▴ numa pílula
        bool wide = !c && SimFooter.Bounds.Width >= BarWideWidth;
        SimProgress.IsVisible = !c;
        if (c)
        {
            Grid.SetRow(SimProgressRow, 0);
            Grid.SetColumn(SimProgressRow, 2);
            Grid.SetColumnSpan(SimProgressRow, 1);
        }
        else if (wide)
        {
            Grid.SetRow(SimProgressRow, 0);
            Grid.SetColumn(SimProgressRow, 2);
            Grid.SetColumnSpan(SimProgressRow, 1);
        }
        else
        {
            Grid.SetRow(SimProgressRow, 1);
            Grid.SetColumn(SimProgressRow, 0);
            Grid.SetColumnSpan(SimProgressRow, 4);
        }

        SimBarAnchor.VerticalAlignment = _barTop ? VerticalAlignment.Top : VerticalAlignment.Bottom;
        SimBarAnchor.Margin = _barTop ? new Thickness(0, 70, 0, 0) : new Thickness(0, 0, 0, 70);
    }

    /// <summary>Status curto da barra (posição, T, G, tempo e veredito) e o mesmo texto na barra do 3D.</summary>
    private void UpdateCompactStatus()
    {
        SimCountText.Text = TimeCountText; // SIM-FLUIDO-01: "tempo / total" no lugar de "passo/total"
        // Salto demorado: "3D nn%" na frente do status (a imagem só troca quando chega)
        string progress = Progress3D();
        var sb = new StringBuilder(progress.Length > 0 ? progress[3..] + " · indo ao passo…" : _simCompact);
        string verdict = "";
        bool ok = true;
        if (_analysis is { } a && a.ToolPath.Moves.Count > 0)
        {
            if (sb.Length > 0)
            {
                sb.Append(" · ");
            }

            sb.Append(DurationFormat.Format(a.Statistics.TotalTime));
            int problems = a.ErrorCount + a.WarningCount;
            ok = problems == 0;
            verdict = ok ? "sem problemas" : $"⚠ {problems} aviso(s)"; // a fonte do app não tem o ✓
        }

        SimCompactText.Inlines?.Clear();
        SimCompactText.Inlines ??= [];
        SimCompactText.Inlines.Add(new Avalonia.Controls.Documents.Run(sb.ToString()));
        if (verdict.Length > 0)
        {
            SimCompactText.Inlines.Add(new Avalonia.Controls.Documents.Run(" · " + verdict)
            {
                Foreground = new SolidColorBrush(Color.Parse(ok ? "#3FB950" : "#E3B341")),
            });
        }

        PushSimBarInfo(sb.ToString(), ok && verdict.Length > 0 ? "✓ " + verdict : verdict, ok);
    }

    /// <summary>JSON à mão (no navegador a reflexão do System.Text.Json é cortada).</summary>
    private void PushSimBarInfo(string compact, string verdict, bool ok)
    {
        if (_scene3DView is null)
        {
            return;
        }

        static string Str(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n") + "\"";
        string full = string.Join("\n", new[] { SimPositionText.Text, GraphStatusText.Text }.Where(t => !string.IsNullOrEmpty(t)));
        string warn = RapidsButton.IsVisible ? RapidsButton.Content?.ToString() ?? "" : "";
        var sb = new StringBuilder("{");
        sb.Append("\"compact\":").Append(Str(compact))
          .Append(",\"verdict\":").Append(Str(verdict))
          .Append(",\"ok\":").Append(ok ? "true" : "false")
          .Append(",\"full\":").Append(Str(full))
          .Append(",\"warn\":").Append(Str(warn))
          .Append(",\"edge\":").Append(_barTop ? "\"top\"" : "\"bottom\"")
          .Append(",\"min\":").Append(_barCollapsed ? "true" : "false")
          .Append(",\"top\":").Append(PanelShown ? PanelInset(PlotsGrid.Bounds.Width) : 0)
          .Append(",\"marks\":[");
        bool first = true;
        foreach (ToolChange change in _analysis?.ToolPath.ToolChanges ?? [])
        {
            double f = ToolChangeFraction(change.MoveIndex); // SIM-FLUIDO-01: no instante da troca
            uint rgb = ScenePalette.ToolColor(change.Tool, _strongColors);
            sb.Append(first ? "" : ",")
              .Append(CultureInfo.InvariantCulture, $"{{\"f\":{f:0.####},\"c\":\"#{rgb & 0xFFFFFF:X6}\",\"t\":\"T{change.Tool}\"}}");
            first = false;
        }

        sb.Append("]}");
        _scene3DView.SimBarInfo = sb.ToString();
    }

    /// <summary>Menus pedidos pela barra do 3D: abrem acima (ou abaixo) do lugar da barra.</summary>
    private void ShowBarFlyout(FlyoutBase? flyout)
    {
        if (flyout is PopupFlyoutBase popup)
        {
            popup.Placement = _barTop ? PlacementMode.Bottom : PlacementMode.Top;
        }

        flyout?.ShowAt(SimBarAnchor);
    }
}
