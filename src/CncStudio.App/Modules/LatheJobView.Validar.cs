using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using CncStudio.Core.Cam;

namespace CncStudio.App.Modules;

/// <summary>
/// Painel Validar trabalho do torno (TORNO-PERFIL-02 F3): as linhas de <see cref="LatheJobValidation.Check"/> com ✓, ! ou ✗ e o atalho
/// "Ir ao campo". Só informa: nada aqui trava Gerar.
/// </summary>
public partial class LatheJobView
{
    /// <summary>O painel direito mostra o Validar (botão da faixa) até a árvore mudar de seleção.</summary>
    private bool _validarOpen;

    /// <summary>Grupo da faixa só do torno (fica na tela, não no Core: <c>LathePaletteMissingTests</c> fixa os grupos de operação).</summary>
    private static readonly CamPaletteGroup ConferirGroup = new("conferir", "Conferir", true,
        [CamPaletteItem.File("validar", "Validar", "validar", "validar", "Confere o trabalho: bruto, castanha, folga, operações e G00 no material. Não trava nada.")]);

    private void OpenValidar()
    {
        _validarOpen = true;
        SetTab(1);
        BuildProps();
    }

    private void ValidarProps()
    {
        PropsPanel.Children.Add(new TextBlock { Text = "Validar trabalho", FontSize = 18, FontWeight = FontWeight.Bold });
        // CODE-TORNO-01: G00 no material, suporte e aresta de trás pela simulação do programa gerado (forma das ferramentas do cabeçalho)
        Core.Simulation.TurningCheckResult? shape = _build.Ok && _build.Program.Length > 0 ? LatheJobValidation.ShapeChecks(_build.Program, _job.Dialect) : null;
        IReadOnlyList<LatheCheckItem> items = LatheJobValidation.Check(_job, MachineSource?.Invoke()?.MaxSpindleRpm, ActiveBank, shape?.Rapids, shape);
        bool clean = items.All(x => x.State == LatheCheckState.Ok);
        PropsPanel.Children.Add(UiKit.StatusNote(LatheJobValidation.Summary(items), clean ? "ok" : items.Any(x => x.State == LatheCheckState.Error) ? "bad" : "pending"));
        foreach (LatheCheckItem item in items)
        {
            PropsPanel.Children.Add(CheckRow(item));
        }

        PropsPanel.Children.Add(Note(LatheJobValidation.Legend));
        var close = new Button { Content = "Fechar", HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 6, 0, 0) };
        close.Click += (_, _) =>
        {
            _validarOpen = false;
            BuildProps();
        };
        PropsPanel.Children.Add(close);
    }

    private Control CheckRow(LatheCheckItem item)
    {
        (string mark, string kind) = item.State switch
        {
            LatheCheckState.Ok => ("✓", "ok"),
            LatheCheckState.Warning => ("!", "pending"),
            _ => ("✗", "bad"),
        };
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("22,*"), Margin = new Thickness(0, 3, 0, 0) };
        var badge = new TextBlock { Text = mark, FontWeight = FontWeight.Bold, FontSize = 13, Foreground = UiKit.Status(kind).Fg, VerticalAlignment = VerticalAlignment.Top };
        var body = new StackPanel { Spacing = 2 };
        body.Children.Add(new TextBlock { Text = item.Text, FontSize = 12, TextWrapping = TextWrapping.Wrap });
        if (item.State != LatheCheckState.Ok && Go(item) is { } go)
        {
            var link = new Button { Content = "Ir ao campo", FontSize = 11, Padding = new Thickness(6, 1), HorizontalAlignment = HorizontalAlignment.Left };
            link.Click += (_, _) => go();
            body.Children.Add(link);
        }

        Grid.SetColumn(body, 1);
        grid.Children.Add(badge);
        grid.Children.Add(body);
        return grid;
    }

    /// <summary>Aonde "Ir ao campo" leva: cartão da Preparação ou a operação na árvore.</summary>
    private Action? Go(LatheCheckItem item)
    {
        Control? card = item.Target switch
        {
            "part" => PrepProfileCard,
            "stock" => PrepStockCard,
            "fixation" or "program" => PrepFixationCard,
            "zero" => PrepOriginCard,
            _ => null,
        };
        if (card is not null)
        {
            return () =>
            {
                SetTab(0);
                card.BringIntoView();
            };
        }

        if (item.Target == "op" && item.Operation is { } op && op < _job.Operations.Count)
        {
            return () =>
            {
                _validarOpen = false;
                GoToOp(op);
                FocusMissingField(op);
            };
        }

        return null;
    }
}
