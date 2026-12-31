using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace CncStudio.App;

/// <summary>
/// DESK-FAIXA-01 S1: faixa de ferramentas da aba (imagens 1 a 3 aprovadas em 21/12). Os botões continuam os mesmos
/// (barra do editor, menu ⋯ e barra do gráfico, com os mesmos nomes, ações e dicas); aqui eles só mudam de lugar
/// conforme a aba, para cada comando aparecer uma vez por tela:
/// Editar = Edição, Programa, Ver e ⋯ (fundo colorido); Dividida = Edição curta, Programa e ⋯, só sobre o editor; Simular = sem faixa.
/// CODE-TELA-01: os botões da vista flutuam no gráfico (GraphicsPanel.Bar.cs) e o Setup e as Estatísticas ficam no cabeçalho.
/// Arquivo, Ajuda e Config. não têm faixa (são páginas).
/// </summary>
public partial class MainWindow
{
    private string _stripKey = "";

    private void InitStrip()
    {
        foreach (Control c in new Control[] { Graphics.SetupButton, Graphics.StatsButton })
        {
            Detach(c);
            HeaderTools.Children.Add(c);
        }

        // Janela estreita: Setup só com o nome e Estatísticas só com o ícone, para não encostar nas abas
        SizeChanged += (_, e) => HeaderTools.Classes.Set("tight", e.NewSize.Width < 1400);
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
        string mode = page ? "page" : _codeLayout;
        string key = mode;
        ToolStrip.IsVisible = !page && mode != LayoutSim;
        HeaderTools.IsVisible = !page && mode != LayoutEdit;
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

        Control[] moreItems = [ReplaceButton, GoToLineButton, NcFunctionsButton, FontRow, CodeHelpCheck, LineTintCheck];
        // Tira os botões de onde estão (faixa, ⋯ ou barra do gráfico) antes de pôr no lugar novo
        Control[] all = [FindButton, ReplaceButton, GoToLineButton, UndoButton, RedoButton, PrevToolButton, NextToolButton,
            CycleButton, NcFunctionsButton, FontRow, CodeHelpCheck, LineTintCheck, EditorMoreButton];
        foreach (Control c in all)
        {
            Detach(c);
        }

        bool compact = mode == LayoutSplit;
        Decorator host = compact ? EditorStripHost : TopStripHost;
        if (ToolStrip.Parent != host)
        {
            Detach(ToolStrip);
            host.Child = ToolStrip;
        }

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
            // sem os rótulos: a faixa tem só a largura do editor
            AddGroup("", FindButton, UndoButton, RedoButton);
            AddGroup("", PrevToolButton, NextToolButton, CycleButton);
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
        if (label.Length > 0)
        {
            row.Children.Add(new TextBlock { Text = label, Classes = { "stripLabel" } });
        }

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
