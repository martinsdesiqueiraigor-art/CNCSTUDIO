using AvaloniaEdit.Document;
using CncStudio.App.Cycles;
using CncStudio.Core.Dialects;
using CncStudio.Core.Editing;
using CncStudio.Core.Execution;

namespace CncStudio.App;

/// <summary>
/// DESK-CICLOS-01: liga a gaveta de ciclos (só o ciclo, torno Fanuc) ao editor. Cursor num ciclo = valores dele e
/// "Atualizar no programa" (troca só as linhas do ciclo); fora = último uso e "Inserir ciclo no código" depois do cursor.
/// </summary>
public partial class MainWindow
{
    private CycleDrawer? _cycleDrawer;

    /// <summary>Gaveta aberta agora (null = fechada). Para as fotos sem tela.</summary>
    internal CycleDrawer? OpenCycles => CycleHost.IsVisible ? _cycleDrawer : null;

    internal void OpenCycleDrawer()
    {
        if (_setupPanel is not null)
        {
            AnalysisStatus.Text = "Feche o Setup para abrir os ciclos.";
            return;
        }

        if (_cycleDrawer is null)
        {
            _cycleDrawer = new CycleDrawer();
            _cycleDrawer.Closed += (_, _) => CloseCycleDrawer();
            _cycleDrawer.InsertRequested += InsertCycleLines;
            CycleHost.Content = _cycleDrawer;
        }

        bool lathe = CurrentAnalysis?.ToolPath.Machine == MachineKind.Lathe;
        if (CurrentDialect != Dialect.Fanuc || !lathe)
        {
            _cycleDrawer.ShowUnsupported("A ajuda de ciclos existe por enquanto para torno Fanuc.");
        }
        else
        {
            string[] lines = ProgramLines();
            int caret = Editor.TextArea.Caret.Line - 1;
            _cycleDrawer.Open(LatheCycleReader.Read(lines, caret), cycle => NewCycleValues(cycle, lines, caret));
        }

        CycleHost.IsVisible = true;
    }

    internal void CloseCycleDrawer()
    {
        CycleHost.IsVisible = false;
        Editor.TextArea.Focus();
    }

    private string[] ProgramLines() => Editor.Document.Text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');

    /// <summary>Último uso guardado do ciclo; no G70, P e Q do último G71/G72/G73 antes do cursor.</summary>
    private Dictionary<string, string> NewCycleValues(LatheCycle cycle, string[] lines, int caret)
    {
        var values = _settings.CycleValues?.GetValueOrDefault(cycle.Code) is { } saved
            ? new Dictionary<string, string>(saved)
            : [];
        if (cycle.Code == "G70")
        {
            for (int i = Math.Min(caret, lines.Length - 1); i >= 0; i--)
            {
                if (LatheCycleReader.Read(lines, i) is { Code: "G71" or "G72" or "G73" } read)
                {
                    values["ns"] = read.Values.GetValueOrDefault("ns", "");
                    values["nf"] = read.Values.GetValueOrDefault("nf", "");
                    break;
                }
            }
        }

        return values;
    }

    private void InsertCycleLines(IReadOnlyList<string> lines)
    {
        if (_cycleDrawer?.Cycle is { } cycle)
        {
            _settings.CycleValues ??= [];
            _settings.CycleValues[cycle.Code] = new Dictionary<string, string>(_cycleDrawer.Values);
            _settings.Save();
        }

        TextDocument doc = Editor.Document;
        string newline = doc.Text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        string block = string.Join(newline, lines);
        if (_cycleDrawer?.Read is { } read && read.CycleLastLine < doc.LineCount)
        {
            DocumentLine first = doc.GetLineByNumber(read.CycleFirstLine + 1);
            DocumentLine last = doc.GetLineByNumber(read.CycleLastLine + 1);
            doc.Replace(first.Offset, last.EndOffset - first.Offset, block);
            CloseCycleDrawer();
            Editor.TextArea.Caret.Line = read.CycleFirstLine + 1;
            Editor.ScrollToLine(read.CycleFirstLine + 1);
            AnalysisStatus.Text = $"Ciclo {read.Code} atualizado (linhas {read.CycleFirstLine + 1} a {read.CycleLastLine + 1}). Ctrl+Z volta o anterior.";
            return;
        }

        DocumentLine line = doc.GetLineByNumber(Editor.TextArea.Caret.Line);
        doc.Insert(line.EndOffset, newline + block);
        int at = line.LineNumber + 1;
        CloseCycleDrawer();
        Editor.TextArea.Caret.Line = at;
        Editor.ScrollToLine(at);
        AnalysisStatus.Text = $"Ciclo inserido nas linhas {at} a {at + lines.Count - 1}. Ctrl+Z desfaz.";
    }
}
