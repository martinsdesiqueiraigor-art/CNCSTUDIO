using System.Globalization;
using System.Text;
using AvaloniaEdit.Document;
using CncStudio.Core.Dialects;
using CncStudio.Core.Editing;
using CncStudio.Core.Execution;

namespace CncStudio.Web;

/// <summary>CODE-CICLOS-01: liga a ajuda de programação (CyclePanel) ao editor.</summary>
public partial class MainView
{
    private bool _cyclesWired;
    private CycleOffer? _cycleRead;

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
            CycleView.NewValues = NewCycleValues;
        }

        // Ciclo na linha do cursor: a lista oferece "Ler do programa"
        string[] lines = ProgramLines();
        int caret = Editor.TextArea.Caret.Line - 1;
        CycleRead? read = LatheCycleReader.Read(lines, caret);
        _cycleRead = read is null ? null : new CycleOffer(read, caret + 1);

        string? note = null;
        if (CurrentDialect != Dialect.Fanuc)
        {
            note = "Estes ciclos são do Fanuc. O comando escolhido é outro: confira antes de usar.";
        }
        else if (_analysis?.ToolPath.Machine == MachineKind.Mill)
        {
            note = "O programa parece de fresa; estes ciclos são de torno.";
        }

        CycleView.Open(note, _cycleRead);
        CycleHost.IsVisible = true;
        SetNativeHidden(true); // o 3D do navegador ficaria por cima da folha
    }

    private void CloseCycles()
    {
        NativeInput.Close();
        CycleHost.IsVisible = false;
        SetNativeHidden(false);
        Editor.TextArea.Focus();
    }

    private string[] ProgramLines() => Editor.Document.Text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');

    /// <summary>
    /// Valores de um ciclo novo: o último uso guardado (cc.cycle.&lt;G&gt;) e, nos ciclos de perfil, o próximo N livre
    /// do programa; no G70, os N do último G71/G72/G73 antes do cursor.
    /// </summary>
    private (IReadOnlyDictionary<string, string> Values, IReadOnlyList<(double X, double Z)> Profile) NewCycleValues(LatheCycle cycle)
    {
        var values = new Dictionary<string, string>();
        var profile = new List<(double X, double Z)>();
        foreach (string line in (Stored("cc.cycle." + cycle.Code) ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            int tab = line.IndexOf('\t', StringComparison.Ordinal);
            if (tab <= 0)
            {
                continue;
            }

            string key = line[..tab];
            string value = line[(tab + 1)..];
            if (key == "profile")
            {
                foreach (string point in value.Split(';', StringSplitOptions.RemoveEmptyEntries))
                {
                    string[] xz = point.Split(',');
                    if (xz.Length == 2
                        && double.TryParse(xz[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double x)
                        && double.TryParse(xz[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double z))
                    {
                        profile.Add((x, z));
                    }
                }
            }
            else
            {
                values[key] = value;
            }
        }

        string[] lines = ProgramLines();
        if (cycle.HasProfile)
        {
            int n = LatheCycleReader.NextFreeN(lines);
            values["ns"] = n.ToString(CultureInfo.InvariantCulture);
            values["nf"] = (n + 10).ToString(CultureInfo.InvariantCulture);
        }
        else if (cycle.Code == "G70")
        {
            for (int i = Math.Min(Editor.TextArea.Caret.Line - 1, lines.Length - 1); i >= 0; i--)
            {
                if (LatheCycleReader.Read(lines, i) is { Code: "G71" or "G72" or "G73" } r)
                {
                    values["ns"] = r.Values.GetValueOrDefault("ns", "");
                    values["nf"] = r.Values.GetValueOrDefault("nf", "");
                    break;
                }
            }
        }

        return (values, profile);
    }

    /// <summary>Guarda os valores usados (texto "chave TAB valor" por linha; o WASM não tem JSON por reflexão).</summary>
    private void SaveCycleValues()
    {
        if (CycleView.Cycle is not { } cycle)
        {
            return;
        }

        var text = new StringBuilder();
        foreach ((string key, string value) in CycleView.Values)
        {
            if (value.Length > 0 && key is not ("ns" or "nf"))
            {
                text.Append(key).Append('\t').Append(value.Replace('\n', ' ').Replace('\t', ' ')).Append('\n');
            }
        }

        if (cycle.HasProfile && CycleView.Profile.Count > 0)
        {
            text.Append("profile\t").Append(string.Join(';', CycleView.Profile.Select(p =>
                p.X.ToString(CultureInfo.InvariantCulture) + "," + p.Z.ToString(CultureInfo.InvariantCulture)))).Append('\n');
        }

        Store("cc.cycle." + cycle.Code, text.ToString());
    }

    /// <summary>Põe o bloco depois da linha do cursor numa só ação (um Desfazer tira tudo) e seleciona as linhas novas.</summary>
    private void InsertCycleLines(IReadOnlyList<string> lines)
    {
        StopSimulation();
        SaveCycleValues();
        TextDocument doc = Editor.Document;
        string newline = doc.Text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        if (CycleView.UpdateMode && _cycleRead is { } read)
        {
            // Atualizar: troca as linhas lidas (do cabeçalho ao recuo) numa só ação
            DocumentLine firstLine = doc.GetLineByNumber(read.Read.FirstLine + 1);
            DocumentLine lastLine = doc.GetLineByNumber(Math.Min(read.Read.LastLine + 1, doc.LineCount));
            string block = string.Join(newline, lines);
            doc.Replace(firstLine.Offset, lastLine.EndOffset - firstLine.Offset, block);
            CloseCycles();
            Editor.Select(firstLine.Offset, block.Length);
            Editor.TextArea.Caret.Offset = firstLine.Offset + block.Length;
            Editor.ScrollToLine(read.Read.FirstLine + 1);
            int old = read.Read.LastLine - read.Read.FirstLine + 1;
            SetStatus($"Ciclo {read.Read.Code} atualizado (linhas {read.Read.FirstLine + 1} a {read.Read.LastLine + 1}: {old} → {lines.Count}). Desfazer volta o anterior.");
            _cycleRead = null;
            return;
        }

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
