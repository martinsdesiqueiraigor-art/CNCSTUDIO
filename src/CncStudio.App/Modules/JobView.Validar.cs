using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using CncStudio.Core.Cam;

namespace CncStudio.App.Modules;

/// <summary>
/// Painel Validar trabalho da fresa (FRESA-VALIDAR-01): as linhas de <see cref="CamJobValidation.Check"/>, como no torno. Só informa:
/// nada aqui trava Gerar.
/// </summary>
public partial class JobView
{
    private const string ValidarActionId = "validar";

    /// <summary>O painel direito mostra o Validar (botão da faixa) até a árvore mudar de seleção.</summary>
    private bool _validarOpen;

    /// <summary>Programa já simulado e os G00 achados: o painel é refeito várias vezes e a simulação não precisa repetir.</summary>
    private (string Program, IReadOnlyList<int>? Lines)? _rapids;

    /// <summary>Último resultado do porta, do mesmo bruto e do mesmo banco.</summary>
    private (CamStockTimeline Timeline, ToolBank? Bank, IReadOnlyList<CamHolderResult> Results)? _holder;

    private static readonly CamPaletteGroup ConferirGroup = new("conferir", "Conferir", true,
        [CamPaletteItem.File(ValidarActionId, "Validar", ValidarActionId, ValidarActionId, "Confere o trabalho: bruto, zero, operações, ferramentas, passe em Z e G00 no material. Não trava nada."),
         CamPaletteItem.File(CamSheetFile.ActionId, "Folha de setup", "folha", CamSheetFile.ActionId, CamSheetFile.Hint)]);

    private void OpenValidar()
    {
        _holePanelOpen = false;
        _validarOpen = true;
        SetTab(1);
        BuildProps();
    }

    private void ValidarProps()
    {
        PropsPanel.Children.Add(new TextBlock { Text = "Validar trabalho", FontSize = 18, FontWeight = FontWeight.Bold });
        IReadOnlyList<LatheCheckItem> items = ValidarItems();
        bool clean = items.All(x => x.State is LatheCheckState.Ok or LatheCheckState.Info);
        PropsPanel.Children.Add(UiKit.StatusNote(LatheJobValidation.Summary(items) + LeftoverSummary(items), clean ? "ok" : items.Any(x => x.State == LatheCheckState.Error) ? "bad" : "pending"));
        AddLeftoverRows(items);
        PropsPanel.Children.Add(CheckTitle("CONFERÊNCIA DO TRABALHO"));
        foreach (LatheCheckItem item in items.Where(i => !CamJobValidation.IsLeftover(i)))
        {
            PropsPanel.Children.Add(CamShell.CheckRow(item, Go(item)));
        }

        var close = new Button { Content = "Fechar", HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 6, 0, 0) };
        close.Click += (_, _) =>
        {
            _validarOpen = false;
            BuildProps();
        };
        PropsPanel.Children.Add(close);
    }

    private IReadOnlyList<LatheCheckItem> ValidarItems() => CamJobValidation.Check(_job, MachineSource?.Invoke(), ActiveBank, _build,
        _compareOn && !_stockBusy ? _compareSummary : null, Rapids(), Holder(), LeftoverCheck());

    /// <summary>CAM-FOLHA-01: só com o programa gerável; os tempos saem do mesmo programa da tela.</summary>
    private async Task OpenSetupSheet()
    {
        if (!_build.Ok || _build.Program.Length == 0)
        {
            Errors.Text = "• Folha de setup: complete o trabalho primeiro (ela só sai quando o programa pode ser gerado).";
            return;
        }

        string program = _build.Program;
        var ops = _build.Items.Where(x => !x.Skipped && x.Result?.Operation is not null).Select(x => (x.Index, x.Result!.Operation!.Name)).ToList();
        bool siemens = _job.Dialect == CamDialect.Siemens;
        Errors.Text = "• Montando a folha de setup…";
        Dictionary<int, TimeSpan?> times = await Task.Run(() => CamOpTimes.Estimate(program, ops, siemens, false));
        Errors.Text = "• " + CamSheetFile.Open(CamSetupSheet.Mill(_job, ActiveBank, MachineSource?.Invoke(), times, ValidarItems(), DateTime.Now), _job.Name);
    }

    /// <summary>CAM-SUPORTE-01: sobre o bruto por operação que a tela já calculou; sem ele, "não conferido".</summary>
    private IReadOnlyList<CamHolderResult>? Holder()
    {
        if (_stockBusy || _stockTimeline is not { } timeline)
        {
            return null;
        }

        ToolBank? bank = ActiveBank;
        if (_holder is not { } done || !ReferenceEquals(done.Timeline, timeline) || !ReferenceEquals(done.Bank, bank))
        {
            _holder = done = (timeline, bank, timeline.CheckHolder(_job, bank));
        }

        return done.Results;
    }

    private IReadOnlyList<int>? Rapids()
    {
        if (!_build.Ok || _build.Program.Length == 0)
        {
            return null;
        }

        if (_rapids is not { } done || done.Program != _build.Program)
        {
            _rapids = done = (_build.Program, CamJobValidation.RapidsInStock(_build.Program, _job.Dialect));
        }

        return done.Lines;
    }

    /// <summary>Aonde "Ir ao campo" leva: o mesmo lugar da pendência correspondente na barra.</summary>
    private Action? Go(LatheCheckItem item) => item.Target switch
    {
        "part" => () =>
        {
            SetTab(1);
            GoToTree(t => t.Kind == "part");
        },
        "stock" => () => GoToCard("part", PrepStock),
        "zero" => () => GoToCard("zero", PrepOrigin),
        "program" => () => GoToCard("fixture", PrepFixture),
        "fixation" => () =>
        {
            GoToCard("fixture", PrepFixture);
            _prepFixtureKind?.Focus(NavigationMethod.Tab);
        },
        "op" when item.Operation is { } op && op < _job.Operations.Count => () =>
        {
            _validarOpen = false;
            SetTab(1);
            GoToTree(t => t.Kind == "op" && t.Index == op);
            BuildProps();
            FocusMissingField(op);
        },
        _ => null,
    };

    private void GoToCard(string treeKind, Control card)
    {
        _validarOpen = false;
        GoToTree(t => t.Kind == treeKind);
        SetTab(0);
        card.BringIntoView();
    }
}
