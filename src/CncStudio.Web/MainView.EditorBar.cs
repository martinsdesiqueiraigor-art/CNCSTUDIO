using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;

namespace CncStudio.Web;

/// <summary>
/// CODE-EDITAR-01: barra do Editar no topo (ideia do CIMCO Edit, sem copiar o visual). Grupos IR, EDITAR e NC;
/// rola para o lado no celular. No celular a barra de baixo (Renumerar, Formatar, Desfazer) sai; no PC fica.
/// </summary>
public partial class MainView
{
    private const int MinFontSize = 10;
    private const int MaxFontSize = 24;
    private const int DefaultFontSize = 14;

    /// <summary>Monta a barra (chamado depois dos menus de Renumerar e Formatar).</summary>
    private void BuildEditorToolbar(Flyout renumFlyout, Flyout formatFlyout)
    {
        Editor.FontSize = int.TryParse(Stored("cc.fontsize"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int size)
            ? Math.Clamp(size, MinFontSize, MaxFontSize)
            : DefaultFontSize;

        EditorToolbar.Children.Clear();
        Group("IR");
        _findToolButton = Tool("M10,2 A8,8 0 0 1 16.3,14.9 L22,20.6 L20.6,22 L14.9,16.3 A8,8 0 1 1 10,2 Z M10,4 A6,6 0 1 0 10,16 A6,6 0 1 0 10,4 Z", "Buscar", "Buscar e trocar no programa", ToggleFindBar);
        Tool("M2,12 L9,5 V19 Z M11,6 H22 V9 H18 V19 H15 V9 H11 Z", "ant.", "Troca de ferramenta anterior", () => JumpTool(next: false));
        Tool("M2,6 H13 V9 H9 V19 H6 V9 H2 Z M15,5 L22,12 L15,19 Z", "próx.", "Próxima troca de ferramenta", () => JumpTool(next: true));
        _lineToolButton = Tool("M9,2 H11 L10.4,8 H15.4 L16,2 H18 L17.4,8 H22 V10 H17.2 L16.6,15 H21 V17 H16.4 L15.8,22 H13.8 L14.4,17 H9.4 L8.8,22 H6.8 L7.4,17 H2 V15 H7.6 L8.2,10 H3 V8 H8.4 Z M10.2,10 L9.6,15 H14.6 L15.2,10 Z", "Linha", "Ir para uma linha (Início e Fim)", ToggleLineBar);
        Group("EDITAR");
        Tool("M12.5,8 C9.9,8 7.5,9 5.6,10.6 L2,7 V16 H11 L7.4,12.4 C8.8,11.2 10.6,10.5 12.5,10.5 C16,10.5 19,12.8 20.1,16 L22.4,15.2 C21,11 17.1,8 12.5,8 Z", "Desfazer", "Desfazer a última alteração", UndoEditor);
        Tool("M11.5,8 C14.1,8 16.5,9 18.4,10.6 L22,7 V16 H13 L16.6,12.4 C15.2,11.2 13.4,10.5 11.5,10.5 C8,10.5 5,12.8 3.9,16 L1.6,15.2 C3,11 6.9,8 11.5,8 Z", "Refazer", "Refazer o que foi desfeito", RedoEditor);
        Tool(null, "A−", "Fonte menor", () => ChangeFontSize(-1), big: "A−");
        Tool(null, "A+", "Fonte maior", () => ChangeFontSize(1), big: "A+");
        Group("NC");
        Button renumber = Tool(null, "Renumerar", "Renumerar os blocos (N) ou remover a numeração", null, big: "N10");
        renumber.Click += (_, _) => ShowBelow(renumFlyout, renumber);
        Button format = Tool("M3,5 H21 V7 H3 Z M3,11 H21 V13 H3 Z M3,17 H21 V19 H3 Z", "Formatar", "Espaçar ou juntar o código e converter para maiúsculas", null);
        format.Click += (_, _) => ShowBelow(formatFlyout, format);
    }

    private Button? _findToolButton;
    private Button? _lineToolButton;

    /// <summary>Rótulo do grupo, de pé, em laranja (IR, EDITAR, NC).</summary>
    private void Group(string name)
    {
        var label = new TextBlock
        {
            Text = name,
            FontSize = 9,
            FontWeight = FontWeight.Bold,
            Foreground = (IBrush?)this.FindResource("BrandOrange") ?? Brushes.Orange,
            VerticalAlignment = VerticalAlignment.Center,
        };
        EditorToolbar.Children.Add(new LayoutTransformControl
        {
            LayoutTransform = new RotateTransform(-90),
            Child = label,
            Margin = new Thickness(EditorToolbar.Children.Count == 0 ? 0 : 6, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
        });
    }

    /// <summary>Botão da barra: ícone (ou texto grande) em cima e o nome embaixo.</summary>
    private Button Tool(string? icon, string label, string tip, Action? action, string? big = null)
    {
        Control top = icon is not null
            ? new PathIcon { Width = 18, Height = 18, Data = Geometry.Parse("F0 " + icon) }
            : new TextBlock { Text = big ?? label, FontSize = 15, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center };
        var stack = new StackPanel { Spacing = 1, HorizontalAlignment = HorizontalAlignment.Center };
        stack.Children.Add(top);
        if (big is null || big != label)
        {
            stack.Children.Add(new TextBlock { Text = label, FontSize = 10.5, Opacity = 0.85, HorizontalAlignment = HorizontalAlignment.Center });
        }

        var button = new Button
        {
            Content = stack,
            MinWidth = 46,
            MinHeight = 44,
            Padding = new Thickness(6, 3),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Focusable = false,
        };
        button.Classes.Add("bar");
        ToolTip.SetTip(button, tip);
        AutomationProperties.SetName(button, label);
        if (action is not null)
        {
            button.Click += (_, _) => action();
        }

        EditorToolbar.Children.Add(button);
        return button;
    }

    /// <summary>Os menus de Renumerar e Formatar abrem para cima na barra de baixo; na barra do topo abrem para baixo.</summary>
    private static void ShowBelow(Flyout flyout, Control target)
    {
        PlacementMode original = flyout.Placement;
        flyout.Placement = PlacementMode.BottomEdgeAlignedLeft;
        void Restore(object? s, EventArgs e)
        {
            flyout.Placement = original;
            flyout.Closed -= Restore;
        }

        flyout.Closed += Restore;
        flyout.ShowAt(target);
    }

    private void UndoEditor()
    {
        if (Editor.CanUndo)
        {
            StopSimulation();
            Editor.Undo();
            _statusNote = "Desfeito";
        }
    }

    private void RedoEditor()
    {
        if (Editor.CanRedo)
        {
            StopSimulation();
            Editor.Redo();
            _statusNote = "Refeito";
        }
    }

    /// <summary>A− e A+: fonte do código de 10 a 24, guardada neste aparelho; os números das linhas acompanham.</summary>
    private void ChangeFontSize(int delta)
    {
        int size = Math.Clamp((int)Math.Round(Editor.FontSize) + delta, MinFontSize, MaxFontSize);
        Editor.FontSize = size;
        Store("cc.fontsize", size.ToString(CultureInfo.InvariantCulture));
        SetStatus($"Fonte do código: {size}");
    }

    // Preenchidos nas fatias seguintes (S2 busca, S3 linha e ferramentas)
    private void ToggleFindBar()
    {
    }

    private void ToggleLineBar()
    {
    }

    private void JumpTool(bool next)
    {
    }
}
