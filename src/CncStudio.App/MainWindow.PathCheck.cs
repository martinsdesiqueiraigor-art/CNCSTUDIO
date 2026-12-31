using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.Threading;
using CncStudio.App.Account;
using CncStudio.Core;
using CncStudio.Core.Cam;
using CncStudio.Core.Parsing;
using CncStudio.Core.Setup;
using CncStudio.Core.Simulation;

namespace CncStudio.App;

/// <summary>
/// CONFERIDOR-01, PR 2: ao abrir ou mudar o programa, o conferidor de percurso roda até o fim fora da tela, sem esperar o play. O que ele
/// acha entra na mesma lista, nos contadores, na margem do editor e na barra de baixo.
/// </summary>
public partial class MainWindow
{
    private CancellationTokenSource? _pathCheck;
    private PathReport? _pathReport;
    private bool _pathChecking;

    /// <summary>Lote A (N2): sem licença confirmada a conferência não rodou. A tela diz isso, em vez de parecer que não há erro.</summary>
    private bool _pathLocked;

    /// <summary>Lote A (N2): programa aberto direto pelo arquivo é lido antes de a licença ser confirmada; quando ela chega, confere.</summary>
    private void CheckPathWhenUnlocked()
    {
        if (_pathLocked && LicenseGate.FullAccess && CurrentAnalysis is { } analysis)
        {
            StartPathCheck(analysis);
            RefreshDiagnostics();
            RefreshAnalysisStatus(analysis);
        }
    }

    /// <summary>Problemas da análise com os do percurso.</summary>
    private IReadOnlyList<ParseDiagnostic> AllProblems() => PathProblems.Merge(CurrentAnalysis?.Diagnostics ?? [], _pathReport);

    private void StartPathCheck(ProgramAnalysis analysis)
    {
        _pathCheck?.Cancel();
        _pathCheck = null;
        _pathReport = null; // as linhas do resultado antigo podem não valer mais
        _pathChecking = false;
        _pathLocked = !LicenseGate.FullAccess && analysis.ToolPath.Moves.Count > 0;
        if (_pathLocked || analysis.ToolPath.Moves.Count == 0)
        {
            return;
        }

        string text = _active.Text.Text;
        Func<MaterialSimulationParts>? simulation = Graphics.SimulationForCheck();
        Func<int, SetupTool?> tools = PathCheck.ToolsOf(Graphics.Setup, text);
        bool stockGiven = PathCheck.StockGiven(_active.Setup, analysis.ToolPath.Machine, text);
        var source = new CancellationTokenSource();
        _pathCheck = source;
        _pathChecking = true;
        _ = RunPathCheck(analysis, simulation, tools, stockGiven, source);
    }

    private async Task RunPathCheck(ProgramAnalysis analysis, Func<MaterialSimulationParts>? simulation, Func<int, SetupTool?> tools, bool stockGiven, CancellationTokenSource source)
    {
        PathReport? report = null;
        try
        {
            CancellationToken cancel = source.Token;
            report = await Task.Run(() => PathCheck.Program(analysis.ToolPath, simulation?.Invoke(), tools, stockGiven, analysis.Rotary, cancel), cancel);
        }
        catch (OperationCanceledException)
        {
            return; // o programa mudou no meio: outra conferência já começou
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or OutOfMemoryException)
        {
            System.Diagnostics.Trace.TraceError($"Conferidor de percurso: {ex}"); // fica "não conferido", nunca "certo"
        }

        if (_pathCheck != source)
        {
            return;
        }

        _pathChecking = false;
        _pathReport = report ?? PathCheck.Program(analysis.ToolPath, null, tools, stockGiven, analysis.Rotary);
        RefreshDiagnostics();
        RefreshAnalysisStatus(analysis);
    }

    /// <summary>Linha "PERCURSO" embaixo da lista aberta: o que tem problema, o que está certo e o que não foi conferido.</summary>
    private void ShowPathBrief()
    {
        InlineCollection inlines = PathBriefText.Inlines ??= [];
        inlines.Clear();
        PathBriefText.IsVisible = DiagnosticsList.IsVisible && (_pathChecking || _pathLocked || _pathReport is not null);
        if (!PathBriefText.IsVisible)
        {
            return;
        }

        inlines.Add(new Run("PERCURSO   ") { FontWeight = FontWeight.SemiBold });
        if (_pathReport is null)
        {
            ToolTip.SetTip(PathBriefText, null);
            inlines.Add(new Run(_pathLocked ? "não conferido: falta confirmar a licença" : "conferindo…"));
            return;
        }

        // o porquê de cada pergunta sem resposta
        ToolTip.SetTip(PathBriefText, string.Join("\n", _pathReport.Answers.Select(a => a.Unchecked).OfType<string>()));
        string gap = "";
        foreach (PathBrief brief in PathProblems.Brief(_pathReport))
        {
            (string mark, IBrush? color) = brief.Level switch
            {
                CamWarningLevel.Grave => ("✕", Brushes.IndianRed),
                CamWarningLevel.Check => ("!", Brushes.Goldenrod),
                CamWarningLevel.Ok => ("✓", Brushes.MediumSeaGreen),
                _ => ("–", (IBrush?)null),
            };
            var sign = new Run($"{gap}{mark} ");
            if (color is not null)
            {
                sign.Foreground = color;
            }

            inlines.Add(sign);
            inlines.Add(new Run(brief.Text));
            gap = "  ·  ";
        }
    }
}
