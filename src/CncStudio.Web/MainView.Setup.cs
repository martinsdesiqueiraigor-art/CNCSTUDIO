using CncStudio.Core.Execution;
using CncStudio.Core.Geometry;
using CncStudio.Core.Setup;
using CncStudio.Core.Simulation;
using System.Text.Json;

namespace CncStudio.Web;

public partial class MainView
{
    private MachiningSetup _machiningSetup = MachiningSetup.CreateDefault("");
    private bool _editingSetup;

    // SIM-TORNO-01: a lista veio de "minhas ferramentas" (preenchida sozinha, não salva para este programa): o cabeçalho vale por cima
    private bool _toolsFromMine;

    /// <summary>Setup com as ferramentas do cabeçalho do programa por cima das que entraram sozinhas (o salvo continua mandando).</summary>
    private MachiningSetup SetupWithProgramTools => ProgramTools.WithProgram(_machiningSetup, Editor.Text, _toolsFromMine);

    // A chave mantém o prefixo "v1" para não perder setups já salvos neste aparelho;
    // a versão do formato fica dentro do próprio JSON (SchemaVersion) e é migrada na leitura.
    private string SetupKey => "cc.setup.v1." + Uri.EscapeDataString(_libraryPath ?? _fileName);

    // "Minhas ferramentas": lista guardada neste aparelho; programa sem setup salvo começa com ela.
    private const string MyToolsKey = "cc.mytools.v1";

    private void LoadMachiningSetup()
    {
        var key = _libraryPath ?? _fileName;
        (MachiningSetup setup, string? warning, bool fromMine) = SetupJson.LoadOrDefault(Stored(SetupKey), key, Stored(MyToolsKey));
        _machiningSetup = setup;
        _toolsFromMine = fromMine;
        Backplot.SetMachiningSetup(setup);
        if (warning is not null) SetStatus(warning);
        else if (fromMine) SetStatus($"Programa sem setup: usando minhas ferramentas ({setup.Tools.Count}); as do programa valem por cima. Confira no Setup.");
    }

    /// <summary>SIM-TORNO-01: aviso do Setup salvo diferente das ferramentas do programa (some quando são iguais ou sem setup salvo).</summary>
    private void RefreshProgramToolsNote()
    {
        IReadOnlyList<int> different = _toolsFromMine ? [] : ProgramTools.Differences(_machiningSetup, Editor.Text);
        ProgramToolsNote.IsVisible = different.Count > 0;
        ProgramToolsText.Text = different.Count > 0 ? ProgramTools.Notice(different) : "";
    }

    /// <summary>"Usar ferramentas do programa": as do cabeçalho entram no Setup salvo no lugar das diferentes, sem abrir o Setup.</summary>
    private void UseProgramTools()
    {
        _machiningSetup = ProgramTools.WithProgram(_machiningSetup, Editor.Text, autoFilled: true);
        _machiningSetup.ProjectKey = _libraryPath ?? _fileName;
        Store(SetupKey, SetupJson.Serialize(_machiningSetup));
        OnMachiningSetupChanged();
        SetStatus("Setup salvo com as ferramentas do programa.");
    }

    /// <summary>
    /// Editor de setup em HTML (o mesmo no PC e no celular). Recebe e devolve o JSON do modelo
    /// do Core; a validação final é sempre a do Core.
    /// </summary>
    private async Task EditMachiningSetupAsync()
    {
        if (_editingSetup) return;
        _editingSetup = true;
        try
        {
            MachiningSetup draft = _toolsFromMine ? SetupWithProgramTools : _machiningSetup.Clone();
            draft.Stock ??= SuggestedSetupStock(); // com comentário BRUTO, a tela troca pelo do programa ("Do programa")
            string? edited = await WebInterop.EditMachiningSetupAsync(SetupJson.Serialize(draft), Stored(MyToolsKey) is not null, SetupContextJson());
            if (edited is null) return;
            if (SetupJson.Parse(edited).Setup is not { } parsed)
            {
                SetStatus("Setup inválido: confira os valores.");
                return;
            }

            parsed.ProjectKey = _libraryPath ?? _fileName;
            Store(SetupKey, SetupJson.Serialize(parsed));
            _machiningSetup = parsed;
            _toolsFromMine = false;
            Backplot.SetMachiningSetup(parsed);
            OnMachiningSetupChanged();
            // SETUP-PROGRAMA-01: "Escrever bruto e ferramentas no programa" (uma ação só no Desfazer)
            if (Flag(edited, "InsertHeader"))
            {
                MachineKind machine = _analysis?.ToolPath.Machine ?? MachineKind.Mill;
                string before = Editor.Text;
                string after = ProgramSetupHeader.Write(before, parsed, machine, CurrentDialect == Core.Dialects.Dialect.Siemens);
                if (after != before)
                {
                    int line = Editor.TextArea.Caret.Line;
                    Editor.Document.Replace(0, Editor.Document.TextLength, after);
                    GoToLine(Math.Min(line, Editor.Document.LineCount));
                }
            }

            if (SaveAsMyTools(edited))
            {
                Store(MyToolsKey, SetupJson.SerializeMyTools(parsed));
                SetStatus($"Setup salvo para {parsed.ProjectKey}; {parsed.Tools.Count} ferramenta(s) guardada(s) como minhas ferramentas.");
            }
            else
            {
                SetStatus("Setup salvo neste aparelho para " + parsed.ProjectKey);
            }

            // WEB-02: "Outro bruto" com comentário BRUTO no programa: aviso já ao salvar
            if (StockOverrideNote() is { } note)
            {
                SetStatus("⚠ " + note);
            }
        }
        finally
        {
            _editingSetup = false;
        }
    }

    /// <summary>O editor marca "SaveAsMyTools" quando a caixa "Guardar como minhas ferramentas" está ligada.</summary>
    private static bool SaveAsMyTools(string json) => Flag(json, "SaveAsMyTools");

    private static bool Flag(string json, string name)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            return doc.RootElement.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.True;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    /// <summary>
    /// Bruto proposto quando o setup ainda não tem um (o usuário confere antes de salvar):
    /// do comentário (BRUTO ...), se houver; senão, o que envolve a trajetória.
    /// </summary>
    private SetupStock SuggestedSetupStock()
    {
        MachineKind machine = _analysis?.ToolPath.Machine ?? MachineKind.Mill;
        Bounds3 cutting = _analysis?.ToolPath.CuttingBounds ?? Bounds3.Empty;
        return SetupBinding.FromStock(SetupBinding.SuggestStock(machine, Editor.Text, cutting));
    }

    /// <summary>WEB-02: "Outro bruto" escolhido com comentário BRUTO no programa (null = a simulação segue o programa).</summary>
    private string? StockOverrideNote() => _analysis is { } a
        ? SetupBinding.OverrideNote(_machiningSetup, a.ToolPath.Machine, Editor.Text, a.ToolPath.CuttingBounds)
        : null;

    /// <summary>
    /// WEB-02: o setup que a simulação, o desenho e a folha usam: o bruto do comentário BRUTO, na posição do programa, manda
    /// (a não ser "Outro bruto"). O setup salvo não muda.
    /// </summary>
    private MachiningSetup SimSetup => _analysis is { } a
        ? ProgramTools.ForSimulation(_machiningSetup, a.ToolPath.Machine, Editor.Text, a.ToolPath.CuttingBounds, _toolsFromMine)
        : _machiningSetup;

    /// <summary>
    /// WEB-01 S1/S2: contexto para a tela do setup: máquina do programa e o bruto do comentário (para sugerir e comparar).
    /// </summary>
    private string SetupContextJson()
    {
        MachineKind machine = _analysis?.ToolPath.Machine ?? MachineKind.Mill;
        Bounds3 cutting = _analysis?.ToolPath.CuttingBounds ?? Bounds3.Empty;
        SetupStock? program = ProgramStock.Read(Editor.Text, machine, cutting);
        var o = new System.Text.Json.Nodes.JsonObject
        {
            ["machine"] = machine == MachineKind.Lathe ? "torno" : "fresa",
            ["fromProgram"] = _machiningSetup.Stock is not { OverridesProgram: true },
        };
        if (program is not null)
        {
            o["programStock"] = System.Text.Json.Nodes.JsonNode.Parse(SetupJson.Serialize(new MachiningSetup { Stock = program }))!["Stock"]!.DeepClone();
            o["programStockText"] = DescribeProgramStock(program, machine);
        }

        // WEB-FERR-ISO-01: códigos da pastilha e do suporte do cabeçalho do programa (o cadastro mostra como "do programa")
        if (machine == MachineKind.Lathe && Core.Cam.CamHandoffProgram.Read(Editor.Text) is { } handoff)
        {
            var inserts = new System.Text.Json.Nodes.JsonObject();
            // CODE-ROSCA-01: a rosca entra também só com o suporte (SUP SER2525M16), para o desenho do cadastro
            foreach (Core.Cam.HandoffTool t in handoff.Tools.Where(t => t.IsoCode is not null || (t.Holder is not null && Core.Cam.BankToolTypes.FromCode(t.Type ?? "") is Core.Cam.BankToolType.ThreadExternal or Core.Cam.BankToolType.ThreadInternal)))
            {
                var item = new System.Text.Json.Nodes.JsonObject();
                if (t.IsoCode is { } iso)
                {
                    item["iso"] = iso;
                }

                if (t.Holder is { } holder)
                {
                    item["holder"] = holder;
                }

                inserts[t.Number.ToString(System.Globalization.CultureInfo.InvariantCulture)] = item;
            }

            o["programInserts"] = inserts;
        }

        // SETUP-PROGRAMA-01: T que o programa chama; tipo e medidas só do cabeçalho (FERRAMENTA). Números escritos à mão (WASM).
        if (_analysis is { } a)
        {
            var used = a.ToolPath.ToolChanges.Select(c => (c.Tool, c.LineNumber));
            IReadOnlyList<ProgramSetupHeader.ProgramTool> found = ProgramSetupHeader.Detect(Editor.Text, used);
            var typed = new MachiningSetup { Tools = [.. found.Where(f => f.Tool is not null).Select(f => f.Tool!)] };
            o["programTools"] = System.Text.Json.Nodes.JsonNode.Parse(SetupJson.Serialize(typed))!["Tools"]!.DeepClone();
            Dictionary<int, Core.Cam.HandoffTool> header = Core.Cam.CamHandoffProgram.Read(Editor.Text)?.Tools.ToDictionary(t => t.Number) ?? [];
            var info = new System.Text.Json.Nodes.JsonObject();
            foreach (ProgramSetupHeader.ProgramTool f in found)
            {
                var item = new System.Text.Json.Nodes.JsonObject
                {
                    ["typed"] = f.Tool is not null,
                    ["known"] = header.TryGetValue(f.Number, out Core.Cam.HandoffTool? h) ? string.Join(',', ProgramSetupHeader.KnownFields(h)) : "",
                };
                if (f.Comment is { } comment)
                {
                    item["comment"] = comment;
                }

                info[f.Number.ToString(System.Globalization.CultureInfo.InvariantCulture)] = item;
            }

            o["programToolInfo"] = info;
        }

        return o.ToJsonString();
    }

    // "100 × 80 × 20", "Ø50 × 30", "Ø50 / Ø30 × 30", "sextavado 60 × 100"; no torno, com a face em Z
    private static string DescribeProgramStock(SetupStock s, MachineKind machine)
    {
        static string N(double v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');
        string shape = s.Kind switch
        {
            SetupStockKind.Round => $"Ø{N(s.Diameter)} × {N(s.Height)}",
            SetupStockKind.Tube => $"Ø{N(s.Diameter)} / Ø{N(s.InnerDiameter)} × {N(s.Height)}",
            SetupStockKind.Hexagon => $"sextavado {N(s.Width)} × {N(s.Height)}",
            _ => $"{N(s.Width)} × {N(s.Depth)} × {N(s.Height)}",
        };
        return machine == MachineKind.Lathe ? $"{shape}, face em Z {N(s.Top)}" : shape;
    }

    /// <summary>Ferramentas e bruto mudaram: refaz a trajetória (compensação G41/G42) mantendo a vista.</summary>
    private void OnMachiningSetupChanged() => Analyze(keepView: true, keepStep: true);
}
