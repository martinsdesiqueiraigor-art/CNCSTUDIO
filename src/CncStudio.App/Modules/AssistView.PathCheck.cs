using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using CncStudio.Core;
using CncStudio.Core.Assist;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;

namespace CncStudio.App.Modules;

/// <summary>Cópia do Trabalho com o plano dentro (da operação <paramref name="First"/> em diante), para conferir fora da tela.</summary>
public sealed record PlanPreview(CamJob Job, int First, MachineProfile? Machine, TriangleMesh? Part);

/// <summary>
/// CONFERIDOR-01, PR 2: o cartão "Conferência do percurso" do Revisar. É o conferidor do CAM numa cópia do Trabalho com o plano; só
/// informa, não trava o Aplicar (quem trava o G-code é o CAM).
/// </summary>
public sealed partial class AssistView
{
    /// <summary>O Trabalho fresa como ficaria com o plano: contornos do STEP (null = desenho), operações, fixação, material e espessura.</summary>
    public Func<IReadOnlyList<Contour>?, IReadOnlyList<CamOperationSpec>, JobFixture?, string?, double, PlanPreview>? PreviewPlan { get; set; }

    private readonly StackPanel _pathRows = new() { Spacing = 4 };
    private readonly Border _pathCard = new() { CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Padding = new Thickness(14, 10), Margin = new Thickness(0, 8, 0, 0) };
    private CancellationTokenSource? _pathCheck;

    /// <summary>De que trabalho, banco, máquina e peça é o resultado na tela.</summary>
    private (string Job, string Bank, DataStamp Machine, TriangleMesh? Part)? _pathDone;

    private async void StartPathCheck()
    {
        if (_step != 2 || PreviewPlan is null)
        {
            return;
        }

        _pathCheck?.Cancel();
        var source = new CancellationTokenSource();
        _pathCheck = source;
        CancellationToken cancel = source.Token;
        if (_plan is not { Ok: true } || !ReviewNow().Ok)
        {
            _pathDone = null;
            ShowPathCard(null, "Começa quando não faltar nada na lista de cima.");
            return;
        }

        try
        {
            await Task.Delay(300, cancel); // digitação seguida: espera parar
            // tudo lido aqui, na tela; o cálculo roda em outra linha de execução
            if (_plan is not { Ok: true } plan || ReviewNow() is not { Operations: { } operations } || BuildPlanInput().Input is not { } input
                || (_useStep && PlanStepDrawing?.Invoke() is null))
            {
                return;
            }

            PlanPreview preview = PreviewPlan(_useStep ? plan.WithStock(PlanStepDrawing!.Invoke()!.Contours) : null, operations, ViseFixture(), input.Material?.Name, input.Thickness);
            ToolBank bank = NewPartBank(plan);
            var now = (CamJobJson.ToJson(preview.Job), string.Join("\n", bank.Tools), DataStamp.OfMachine(preview.Machine), preview.Part);
            if (_pathDone is { } done && done.Job == now.Item1 && done.Bank == now.Item2 && ReferenceEquals(done.Part, now.Part) && DataStamp.StaleMessage(done.Machine, now.Item3) is null)
            {
                return; // nada mudou
            }

            _pathDone = null;
            ShowPathCard(null, "Conferindo…");
            IReadOnlyList<PlanPathRow> rows = await Task.Run(() => PlanPathCheck.Run(preview.Job, preview.First, preview.Machine, bank, preview.Part, cancel), cancel);
            cancel.ThrowIfCancellationRequested();
            _pathDone = now;
            ShowPathCard(rows, null);
        }
        catch (OperationCanceledException)
        {
            // mudou no meio: outra conferência já começou
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            System.Diagnostics.Trace.TraceError($"Conferidor de percurso no Assist: {e}");
            if (!cancel.IsCancellationRequested)
            {
                ShowPathCard(null, "Não foi possível conferir. O CAM confere de novo depois de aplicar.");
            }
        }
    }

    private void ShowPathCard(IReadOnlyList<PlanPathRow>? rows, string? state)
    {
        if (_pathCard.Child is null)
        {
            _pathCard.Bind(Border.BackgroundProperty, _pathCard.GetResourceObservable("PanelBackground"));
            _pathCard.BorderBrush = new SolidColorBrush(Color.FromArgb(70, 128, 140, 160));
            _pathCard.Child = _pathRows;
        }

        _pathRows.Children.Clear();
        _pathRows.Children.Add(new TextBlock
        {
            FontSize = 13, TextWrapping = TextWrapping.Wrap,
            Inlines = [new Run("Conferência do percurso") { FontWeight = FontWeight.SemiBold }, new Run("  ·  a mesma do CAM, feita antes de aplicar") { FontSize = 12, Foreground = CamColors.MutedBrush }],
        });
        if (state is not null)
        {
            _pathRows.Children.Add(new TextBlock { Text = state, FontSize = 12, Foreground = CamColors.MutedBrush, TextWrapping = TextWrapping.Wrap });
        }

        foreach (PlanPathRow r in rows ?? [])
        {
            (string mark, IBrush color) = r.Level switch
            {
                CamWarningLevel.Ok => ("✓", UiKit.Status("ok").Fg),
                CamWarningLevel.Grave => ("✕", UiKit.Status("bad").Fg),
                CamWarningLevel.Check => ("!", UiKit.Status("pending").Fg),
                _ => ("–", CamColors.MutedBrush),
            };
            var line = new TextBlock { FontSize = 13, TextWrapping = TextWrapping.Wrap, Inlines = [new Run(mark + " ") { Foreground = color }] };
            if (r.Level != CamWarningLevel.Ok)
            {
                line.Foreground = color;
            }

            if (r.Operation is { } name)
            {
                line.Inlines!.Add(new Run(name) { FontWeight = FontWeight.SemiBold });
                line.Inlines.Add(new Run(" · "));
            }

            line.Inlines!.Add(new Run(r.Text));
            _pathRows.Children.Add(line);
        }

        if (rows?.Any(r => r.Level == CamWarningLevel.Grave) == true)
        {
            _pathRows.Children.Add(new TextBlock { Text = "Dá para aplicar ao Trabalho; o CAM trava o G-code enquanto o aviso grave estiver lá.", FontSize = 12, Foreground = CamColors.MutedBrush, TextWrapping = TextWrapping.Wrap });
        }
    }
}
