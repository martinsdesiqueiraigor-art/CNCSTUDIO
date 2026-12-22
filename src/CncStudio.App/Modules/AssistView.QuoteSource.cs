using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using CncStudio.Core.Assist;
using CncStudio.Core.Execution;
using CncStudio.Core.Statistics;

namespace CncStudio.App.Modules;

/// <summary>
/// ASSIST-ORCAR-01: de onde vem o tempo do orçamento (Trabalho fresa do CAM ou programa aberto no Code), por que ele não sai e as partes
/// que o plano aplicado deixou fora. Depois que o usuário escolhe ou calcula, a origem nunca troca sozinha.
/// </summary>
public sealed partial class AssistView
{
    private readonly RadioButton _quoteFromJob = new() { GroupName = "quoteSource" };
    private readonly RadioButton _quoteFromCode = new() { Content = "Programa aberto no Code", GroupName = "quoteSource", IsChecked = true };
    private readonly Border _quoteLeftOut = new() { IsVisible = false };

    /// <summary>Resultado sem programa: o motivo fica junto da origem, no formulário.</summary>
    private const string NotCalculated = "Não calculado: sem programa na origem escolhida. O motivo está ao lado.";

    /// <summary>Origem do resultado à vista.</summary>
    private QuoteOrigin _quoteOrigin;

    /// <summary>O usuário já escolheu a origem (ou calculou com ela).</summary>
    private bool _originPicked;
    private bool _settingOrigin;

    private MillJobProgram? _millJob;
    private QuoteProgram? _jobQuote;
    private string? _jobQuoteError;
    private bool _jobQuoteBusy;
    private CancellationTokenSource? _jobQuoteCancel;

    /// <summary>O que o último plano aplicado deixou fora e em qual trabalho; vale só nesta sessão.</summary>
    private (int JobId, IReadOnlyList<string> Parts)? _appliedLeftOut;

    /// <summary>Programa gerado no Trabalho fresa, ou o que falta para ele sair.</summary>
    public Func<MillJobProgram>? MillJobSource { get; set; }

    /// <summary>Configurações do Code (rápido), as mesmas da simulação de lá.</summary>
    public Func<MachineSettings>? QuoteMachine { get; set; }

    private QuoteOrigin Origin => _quoteFromJob.IsChecked == true ? QuoteOrigin.MillJob : QuoteOrigin.CodeProgram;

    private StackPanel QuoteSourceRow()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        row.Children.Add(new TextBlock { Text = "Tempo de", VerticalAlignment = VerticalAlignment.Center, FontSize = 12 });
        row.Children.Add(_quoteFromJob);
        row.Children.Add(_quoteFromCode);
        _quoteFromJob.IsCheckedChanged += (_, _) =>
        {
            if (!_settingOrigin)
            {
                _originPicked = true;
                ShowQuoteProgram();
            }
        };
        return row;
    }

    /// <summary>O programa da origem escolhida; null se não há (o motivo está em <see cref="NoProgramReason"/>).</summary>
    private QuoteProgram? CurrentQuoteProgram() => Origin == QuoteOrigin.MillJob
        ? _jobQuote
        : ProgramSource?.Invoke() is { } p ? new QuoteProgram(QuoteOrigin.CodeProgram, p.Name, p.Time, p.ToolChanges) : null;

    private string NoProgramReason()
    {
        if (Origin == QuoteOrigin.CodeProgram)
        {
            return "Nenhum programa com movimentos de corte no Code. Abra um programa no Code e volte aqui.";
        }

        if (_jobQuoteBusy || _millJob is { Calculating: true })
        {
            return "Calculando o tempo do Trabalho fresa…";
        }

        IReadOnlyList<string> reasons = _millJob?.Reasons ?? [];
        return _jobQuoteError ?? (reasons.Count == 0
            ? "O programa do Trabalho fresa não tem movimentos de corte."
            : "O Trabalho fresa ainda não gera o programa. Resolva no CAM:" + string.Concat(reasons.Select(r => "\n• " + r)));
    }

    /// <summary>Relê o Trabalho fresa e calcula o tempo dele fora da tela (o programa pode ser grande).</summary>
    private async void RefreshMillJobQuote()
    {
        _jobQuoteCancel?.Cancel();
        _jobQuoteCancel = null;
        _millJob = MillJobSource?.Invoke();
        _jobQuoteError = null;
        _jobQuoteBusy = false;
        if (_millJob is not { Program: { } program } job)
        {
            _jobQuote = null;
            ShowQuoteProgram();
            return;
        }

        var cancel = new CancellationTokenSource();
        _jobQuoteCancel = cancel;
        _jobQuoteBusy = true;
        ShowQuoteProgram();
        MachineSettings settings = QuoteMachine?.Invoke() ?? MachineSettings.Default;
        QuoteProgram? quote = null;
        string? error = null;
        try
        {
            quote = await Task.Run(() => QuoteProgram.OfMillJob(program, job.Name, job.Dialect, settings, cancel.Token));
        }
        catch (Exception e)
        {
            error = "Não consegui calcular o tempo do Trabalho fresa: " + e.Message;
        }

        if (_jobQuoteCancel != cancel)
        {
            return; // o Trabalho mudou de novo enquanto calculava
        }

        _jobQuote = quote;
        _jobQuoteError = error;
        _jobQuoteBusy = false;
        ShowQuoteProgram();
    }

    /// <summary>O Trabalho fresa refez o programa: só interessa com o Assist à vista (ao abrir o módulo ele é relido).</summary>
    public void MillJobChanged()
    {
        if (IsVisible)
        {
            Dispatcher.UIThread.Post(RefreshMillJobQuote);
        }
    }

    /// <summary>Guarda o que o plano aplicado deixou fora, para o aviso ao lado do preço.</summary>
    private void RememberLeftOut(PlanResult plan, StepPlanDrawing? step)
    {
        if (MillJobSource?.Invoke() is { } job)
        {
            _appliedLeftOut = (job.JobId, QuoteProgram.PartsLeftOut(plan, step, _release == ReleaseStrategy.OmitContour));
        }
    }

    /// <summary>Mostra a origem, o programa dela (ou o motivo de não haver) e o aviso das partes fora do plano.</summary>
    private void ShowQuoteProgram()
    {
        bool jobReady = _millJob is { Program: not null } or { Calculating: true };
        if (!_originPicked)
        {
            _settingOrigin = true;
            _quoteFromJob.IsChecked = jobReady;
            _quoteFromCode.IsChecked = !jobReady;
            _settingOrigin = false;
        }

        _quoteFromJob.Content = "Trabalho fresa do CAM" + (jobReady ? "" : " (ainda não gera)");
        QuoteProgram? p = CurrentQuoteProgram();
        bool ok = p is not null && p.Time > TimeSpan.Zero;
        _quoteProgram.Text = ok
            ? $"{(Origin == QuoteOrigin.MillJob ? "Trabalho" : "Programa")}: {p!.Name} · tempo simulado {DurationFormat.Format(p.Time, Br)} · {p.ToolChanges} troca(s) de ferramenta"
            : NoProgramReason();
        _quoteCalc.IsEnabled = Origin == QuoteOrigin.CodeProgram || !(_jobQuoteBusy || _millJob is { Calculating: true });
        if (ok && _quoteResult.Text == NotCalculated)
        {
            _quoteResult.Text = "";
        }

        FillPartName(p);

        IReadOnlyList<string> parts = Origin == QuoteOrigin.MillJob && _appliedLeftOut is { } left && left.JobId == _millJob?.JobId ? left.Parts : [];
        _quoteLeftOut.IsVisible = parts.Count > 0;
        _quoteLeftOut.Child = parts.Count == 0 ? null : UiKit.StatusNote(
            "Tempo e preço menores que os da peça completa. O plano do Assist deixou fora:" + string.Concat(parts.Select(x => "\n• " + x))
            + "\nO que você já acrescentou no CAM entra no tempo.");
        UpdateSteps();
        CheckQuoteFresh();
    }

    private string _filledPartName = "";

    /// <summary>Sugere o nome da peça pelo programa, sem trocar o que o usuário digitou. "TRABALHO" é o nome de quem não deu nome.</summary>
    private void FillPartName(QuoteProgram? p)
    {
        if (p is null || (_partName.Text ?? "") != _filledPartName)
        {
            return;
        }

        string name = p.Origin == QuoteOrigin.CodeProgram ? Path.GetFileNameWithoutExtension(p.Name) : p.Name == "TRABALHO" ? "" : p.Name;
        _filledPartName = name;
        _partName.Text = name;
    }
}
