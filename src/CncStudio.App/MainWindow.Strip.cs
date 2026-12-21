using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace CncStudio.App;

/// <summary>
/// DESK-FAIXA-01 S1: faixa de ferramentas da aba (imagens 1 a 3 aprovadas em 21/12). Os botões continuam os mesmos
/// (barra do editor, menu ⋯ e barra do gráfico, com os mesmos nomes, ações e dicas); aqui eles só mudam de lugar
/// conforme a aba, para cada comando aparecer uma vez por tela:
/// Editar = Edição, Programa, Ver e ⋯ (fundo colorido); Dividida = Edição curta, Programa, Vista, Inspeção, Setup, Estatísticas e ⋯;
/// Simular = Vista, Inspeção, Setup e Estatísticas. Arquivo, Ajuda e Config. não têm faixa (são páginas).
/// </summary>
public partial class MainWindow
{
    private string _stripKey = "";

    private void InitStrip()
    {
        // A barra de cima do gráfico deixa de existir: os botões dela passam para a faixa
        Graphics.GraphicsToolbar.IsVisible = false;
        EditorTools.IsVisible = false;
        // O ⋯ passa a ter só os comandos que não cabem na faixa da Dividida (sem a divisória de antes)
        foreach (Border sep in MorePanel.Children.OfType<Border>().ToList())
        {
            MorePanel.Children.Remove(sep);
        }

        LayoutStrip();
    }

    /// <summary>Monta a faixa da aba atual. Não faz nada se nada mudou.</summary>
    private void LayoutStrip()
    {
        if (StripGroups is null)
        {
            return;
        }

        bool page = FilePage.IsVisible || IsHelpPageOpen || IsConfigPageOpen || _focusMode;
        bool machine = MachineHost.IsVisible;
        bool graphHidden = SetupHost.IsVisible || machine || StatisticsPane.IsVisible || !ViewPane.IsVisible;
        string mode = page ? "page" : _codeLayout;
        string key = mode + (graphHidden ? "-nograph" : "") + (StatisticsPane.IsVisible ? "-stats" : "");
        ToolStrip.IsVisible = !page;
        if (key == _stripKey)
        {
            return;
        }

        _stripKey = key;
        StripGroups.Children.Clear();
        StripRight.Children.Clear();
        if (page)
        {
            return;
        }

        var gr = Graphics;
        Control[] moreItems = [ReplaceButton, GoToLineButton, NcFunctionsButton, FontRow, CodeHelpCheck, LineTintCheck];
        // Tira os botões de onde estão (faixa, ⋯ ou barra do gráfico) antes de pôr no lugar novo
        Control[] all = [FindButton, ReplaceButton, GoToLineButton, UndoButton, RedoButton, PrevToolButton, NextToolButton,
            CycleButton, NcFunctionsButton, FontRow, CodeHelpCheck, LineTintCheck, EditorMoreButton,
            gr.ModeSeg, gr.ViewIcons, gr.FitButton, gr.MeasureToggle, gr.DimensionsToggle, gr.ViewMenuButton, gr.SetupButton, gr.StatsButton];
        foreach (Control c in all)
        {
            Detach(c);
        }

        bool compact = mode == LayoutSplit;
        // Dividida: vistas só com o nome (sem o ícone) para caber em 1280
        gr.ViewIcons.Classes.Set("textOnly", compact);
        foreach (Button b in new[] { UndoButton, RedoButton, PrevToolButton, NextToolButton })
        {
            b.Classes.Set("compact", compact);
        }

        if (mode == LayoutEdit)
        {
            AddGroup("EDIÇÃO", FindButton, ReplaceButton, GoToLineButton, UndoButton, RedoButton);
            AddGroup("PROGRAMA", PrevToolButton, NextToolButton, CycleButton, NcFunctionsButton);
            AddGroup("VER", FontRow, CodeHelpCheck);
            // O fundo colorido das linhas não cabe em 1280: fica no ⋯
            MorePanel.Children.Add(LineTintCheck);
            StripRight.Children.Add(EditorMoreButton);
            return;
        }

        if (mode == LayoutSplit)
        {
            AddGroup("EDIÇÃO", FindButton, UndoButton, RedoButton);
            AddGroup("PROGRAMA", PrevToolButton, NextToolButton, CycleButton);
        }

        if (!graphHidden)
        {
            AddGroup("VISTA", gr.ModeSeg, gr.ViewIcons, gr.FitButton);
            AddGroup("INSPEÇÃO", gr.MeasureToggle, gr.DimensionsToggle, gr.ViewMenuButton);
        }

        StripRight.Children.Add(gr.SetupButton);
        StripRight.Children.Add(gr.StatsButton);
        if (mode == LayoutSplit)
        {
            foreach (Control c in moreItems)
            {
                MorePanel.Children.Add(c);
            }

            StripRight.Children.Add(EditorMoreButton);
        }
    }

    private void AddGroup(string label, params Control[] items)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(new TextBlock { Text = label, Classes = { "stripLabel" } });
        foreach (Control c in items)
        {
            c.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(c);
        }

        StripGroups.Children.Add(new Border { Classes = { "stripGroup" }, Child = row });
    }

    private static void Detach(Control c)
    {
        switch (c.Parent)
        {
            case Panel p:
                p.Children.Remove(c);
                break;
            case Decorator d:
                d.Child = null;
                break;
            case ContentControl cc:
                cc.Content = null;
                break;
        }
    }
}
