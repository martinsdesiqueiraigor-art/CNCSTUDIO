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
        [CamPaletteItem.File("validar", "Validar", "validar", "validar", "Confere o trabalho: bruto, castanha, folga, operações e G00 no material. Não trava nada."),
         CamPaletteItem.File(CamSheetFile.ActionId, "Folha de setup", "folha", CamSheetFile.ActionId, CamSheetFile.Hint)]);

    private void OpenValidar()
    {
        _validarOpen = true;
        SetTab(1);
        BuildProps();
    }

    private void ValidarProps()
    {
        PropsPanel.Children.Add(new TextBlock { Text = "Validar trabalho", FontSize = 18, FontWeight = FontWeight.Bold });
        IReadOnlyList<LatheCheckItem> items = ValidarItems();
        bool clean = items.All(x => x.State == LatheCheckState.Ok);
        PropsPanel.Children.Add(UiKit.StatusNote(LatheJobValidation.Summary(items), clean ? "ok" : items.Any(x => x.State == LatheCheckState.Error) ? "bad" : "pending"));
        foreach (LatheCheckItem item in items)
        {
            PropsPanel.Children.Add(CamShell.CheckRow(item, Go(item)));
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

    private IReadOnlyList<LatheCheckItem> ValidarItems()
    {
        // CODE-TORNO-01: G00 no material, suporte e aresta de trás pela simulação do programa gerado (forma das ferramentas do cabeçalho)
        Core.Simulation.TurningCheckResult? shape = _build.Ok && _build.Program.Length > 0 ? LatheJobValidation.ShapeChecks(_build.Program, _job.Dialect) : null;
        return LatheJobValidation.Check(_job, MachineSource?.Invoke()?.MaxSpindleRpm, ActiveBank, shape?.Rapids, shape);
    }

    /// <summary>CAM-FOLHA-01: só com o programa gerável; os tempos saem do mesmo programa da tela.</summary>
    private async Task OpenSetupSheet()
    {
        if (!_build.Ok || _build.Program.Length == 0 || BankBlocked)
        {
            Errors.Text = "• Folha de setup: complete o trabalho primeiro (ela só sai quando o programa pode ser gerado).";
            return;
        }

        string program = _build.Program;
        var ops = _build.Items.Where(x => !x.Skipped && x.Result?.Operation is not null).Select(x => (x.Index, x.Result!.Operation!.Name)).ToList();
        bool siemens = _job.Dialect == CamDialect.Siemens;
        Errors.Text = "• Montando a folha de setup…";
        Dictionary<int, TimeSpan?> times = await Task.Run(() => CamOpTimes.Estimate(program, ops, siemens, true));
        Errors.Text = "• " + CamSheetFile.Open(CamSetupSheet.Lathe(_job, MachineSource?.Invoke()?.Name, times, ValidarItems(), DateTime.Now), _job.Name);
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
