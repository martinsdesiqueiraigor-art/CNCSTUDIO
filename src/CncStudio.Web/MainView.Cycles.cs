using AvaloniaEdit.Document;
using CncStudio.Core.Dialects;
using CncStudio.Core.Editing;
using CncStudio.Core.Execution;

namespace CncStudio.Web;

/// <summary>CODE-CICLOS-01: liga a ajuda de programação (CyclePanel) ao editor.</summary>
public partial class MainView
{
    private bool _cyclesWired;

    /// <summary>Botão Ciclo da barra do Editar: abre a folha na lista.</summary>
    private void OpenCycles()
    {
        if (!_cyclesWired)
        {
            _cyclesWired = true;
            CycleView.Closed += (_, _) => CloseCycles();
            CycleView.InsertRequested += InsertCycleLines;
            CycleView.DrawingFactory = cycle => new CycleDrawing(cycle.Code);
            CycleView.FocusChanged = (drawing, key) => (drawing as CycleDrawing)?.Focus(key);
        }

        string? note = null;
        if (CurrentDialect != Dialect.Fanuc)
        {
            note = "Estes ciclos são do Fanuc. O comando escolhido é outro: confira antes de usar.";
        }
        else if (_analysis?.ToolPath.Machine == MachineKind.Mill)
        {
            note = "O programa parece de fresa; estes ciclos são de torno.";
        }

        CycleView.Open(note);
        CycleHost.IsVisible = true;
        SetNativeHidden(true); // o 3D do navegador ficaria por cima da folha
    }

    private void CloseCycles()
    {
        CycleHost.IsVisible = false;
        SetNativeHidden(false);
        Editor.TextArea.Focus();
    }

    /// <summary>Põe o bloco depois da linha do cursor numa só ação (um Desfazer tira tudo) e seleciona as linhas novas.</summary>
    private void InsertCycleLines(IReadOnlyList<string> lines)
    {
        StopSimulation();
        TextDocument doc = Editor.Document;
        string newline = doc.Text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        int after = Editor.TextArea.Caret.Line;
        DocumentLine line = doc.GetLineByNumber(after);
        string text = newline + string.Join(newline, lines);
        int start = line.EndOffset + newline.Length;
        doc.Insert(line.EndOffset, text);
        CloseCycles();
        Editor.Select(start, text.Length - newline.Length);
        Editor.TextArea.Caret.Offset = start + text.Length - newline.Length;
        Editor.ScrollToLine(after + lines.Count);
        SetStatus($"{lines.Count} linha(s) inserida(s) depois da linha {after}. Desfazer tira todas.");
    }
}
