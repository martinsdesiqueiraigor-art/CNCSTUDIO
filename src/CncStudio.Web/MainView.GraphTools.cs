using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using CncStudio.Core.Execution;

namespace CncStudio.Web;

/// <summary>
/// WEB-GRAFICO-02: no celular a barra de cima do gráfico some. Setup (escrito), Ajustar e as vistas
/// ficam soltos no canto direito do gráfico, como o Cotas: no 3D em HTML dentro do div do three.js,
/// no 2D num painel do Avalonia por cima do backplot, no mesmo lugar e com o mesmo visual.
/// </summary>
public partial class MainView
{
    // Mesmos desenhos dos ícones do XAML (sem o "F0", que no SVG vira fill-rule)
    private const string IconIsoPath = "M12,2 L21,7 V17 L12,22 L3,17 V7 Z M12,4.3 L5.3,8 L12,11.7 L18.7,8 Z";
    private const string IconTopPath = "M3,3 H21 V21 H3 Z M5,9 V19 H19 V9 Z";
    private const string IconFrontPath = "M3,3 H21 V21 H3 Z M5,5 V15 H19 V5 Z";
    private const string IconAxisPath = "M12,3 A9,9 0 1 0 12,21 A9,9 0 1 0 12,3 Z M10.8,12 H13.2 V5.5 H10.8 Z";
    private const string IconFitPath = "M3,3 H9 V5 H5 V9 H3 Z M15,3 H21 V9 H19 V5 H15 Z M3,15 H5 V19 H9 V21 H3 Z M19,15 H21 V21 H15 V19 H19 Z";

    /// <summary>Largura que o Ajustar deixa livre à direita no 2D (coluna dos botões soltos).</summary>
    private const double FloatToolsWidth = 76;

    private sealed record GraphTool(string Id, string? Text, string? Icon, string Title, bool Accent = false, bool On = false, bool View = false);

    private string _graphToolsKey = "";

    /// <summary>Os botões soltos do momento: só no celular; as vistas só onde valem (no torno, só no 3D).</summary>
    private List<GraphTool> CurrentGraphTools()
    {
        var list = new List<GraphTool>(); // WEB-CEL-02: os botões soltos valem também no PC

        list.Add(new("setup", "Setup", null, "Setup: bruto, G54 e fixação", Accent: true));
        list.Add(new("fit", "Ajustar", IconFitPath, "Ajustar: mostra a peça inteira"));
        bool lathe = _analysis?.ToolPath.Machine == MachineKind.Lathe;
        if (!lathe || _view3D)
        {
            list.Add(new("iso", null, IconIsoPath, "Isométrica", On: _millViewChoice == MillView.Iso, View: true));
            list.Add(new("top", null, IconTopPath, "Vista de cima (XY)", On: _millViewChoice == MillView.Top, View: true));
            list.Add(new("front", null, IconFrontPath, "Vista de frente (XZ)", On: _millViewChoice == MillView.Front, View: true));
            if (AxisViewButton.IsVisible)
            {
                list.Add(new("axis", null, IconAxisPath, "De frente para o eixo rotativo", On: _millViewChoice == MillView.Axis, View: true));
            }
        }

        return list;
    }

    /// <summary>Atualiza a barra de cima (some no celular) e os botões soltos no 2D e no 3D.</summary>
    private void UpdateGraphTools()
    {
        bool phone = true; // WEB-CEL-02: PC com a mesma coluna de botões do celular
        bool lathe = _analysis?.ToolPath.Machine == MachineKind.Lathe;
        MillViews.IsVisible = !phone && (!lathe || _view3D);
        GraphTools.IsVisible = !phone;
        LatheLabel.IsVisible = !phone && lathe && _mode != PlotMode.ThreeD && !_landscape;

        List<GraphTool> tools = CurrentGraphTools();
        bool tall = PlotsGrid.Bounds.Height <= 0 || PlotsGrid.Bounds.Height >= 420;
        string key = string.Join('|', tools.Select(t => t.Id + (t.On ? "*" : ""))) + (tall ? "T" : "L") + (_view3D ? "3" : "2");
        Backplot.FitPadding = new Thickness(0, 8, phone ? FloatToolsWidth : 0, 34);
        if (_scene3DView is not null)
        {
            _scene3DView.FitReserve = phone ? 56 : 0;
            _scene3DView.GraphTools = phone && _view3D ? GraphToolsJson(tools) : "";
        }

        FloatTools.IsVisible = phone && !_view3D && tools.Count > 0;
        if (key == _graphToolsKey)
        {
            return;
        }

        _graphToolsKey = key;
        BuildFloatTools2D(tools, tall);
    }

    /// <summary>JSON à mão (no navegador a reflexão do System.Text.Json é cortada).</summary>
    private static string GraphToolsJson(List<GraphTool> tools)
    {
        if (tools.Count == 0)
        {
            return "";
        }

        static string Str(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        var sb = new StringBuilder("[");
        foreach (GraphTool t in tools)
        {
            if (sb.Length > 1)
            {
                sb.Append(',');
            }

            sb.Append("{\"id\":").Append(Str(t.Id)).Append(",\"title\":").Append(Str(t.Title));
            if (t.Text is { } text)
            {
                sb.Append(",\"text\":").Append(Str(text));
            }

            if (t.Icon is { } icon)
            {
                sb.Append(",\"icon\":").Append(Str(icon));
            }

            sb.Append(CultureInfo.InvariantCulture, $",\"accent\":{(t.Accent ? "true" : "false")},\"on\":{(t.On ? "true" : "false")},\"view\":{(t.View ? "true" : "false")}}}");
        }

        return sb.Append(']').ToString();
    }

    /// <summary>Os mesmos botões no 2D: coluna no canto direito; deitado (gráfico baixo) as vistas numa linha.</summary>
    private void BuildFloatTools2D(List<GraphTool> tools, bool tall)
    {
        FloatTools.Children.Clear();
        var views = new StackPanel { Orientation = tall ? Orientation.Vertical : Orientation.Horizontal, Spacing = 6, HorizontalAlignment = HorizontalAlignment.Right };
        foreach (GraphTool t in tools)
        {
            object content = t.Icon is { } icon
                ? t.Text is { } label
                    ? new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 5,
                        Children = { new PathIcon { Width = 16, Height = 16, Data = Geometry.Parse("F0 " + icon) }, new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center } },
                    }
                    : new PathIcon { Width = 16, Height = 16, Data = Geometry.Parse("F0 " + icon) }
                : t.Text ?? "";
            Button button = t.View ? new ToggleButton { IsChecked = t.On } : new Button();
            button.Content = content;
            button.MinHeight = 36;
            button.MinWidth = 36;
            button.Padding = new Thickness(t.Text is null ? 4 : 9, 4);
            button.FontSize = 12;
            button.FontWeight = FontWeight.SemiBold;
            button.HorizontalAlignment = HorizontalAlignment.Right;
            button.HorizontalContentAlignment = HorizontalAlignment.Center;
            button.Classes.Add("view");
            if (t.Accent)
            {
                button.Classes.Add("setup");
            }

            ToolTip.SetTip(button, t.Title);
            AutomationProperties.SetName(button, t.Text ?? t.Title);
            string id = t.Id;
            button.Click += async (_, _) => await GraphToolAsync(id);
            (t.View ? views.Children : FloatTools.Children).Add(button);
        }

        if (views.Children.Count > 0)
        {
            FloatTools.Children.Add(views);
        }
    }

    /// <summary>Toque num botão solto (do 2D ou do 3D): os mesmos comandos da barra do PC.</summary>
    private async Task GraphToolAsync(string id)
    {
        switch (id)
        {
            case "setup":
                await EditMachiningSetupAsync();
                break;
            case "fit":
                Fit3DOr2D();
                break;
            case "iso":
                SetMillView(MillView.Iso);
                break;
            case "top":
                SetMillView(MillView.Top);
                break;
            case "front":
                SetMillView(MillView.Front);
                break;
            case "axis":
                SetMillView(MillView.Axis);
                break;
        }
    }
}
