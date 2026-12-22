using CncStudio.App.Account;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using CncStudio.App.Dialogs;
using CncStudio.App.Settings;
using CncStudio.Core.Cam;
using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Parsing;

namespace CncStudio.App.Modules;

/// <summary>
/// Tela de trabalho do CAM de torno. UX-04e: a mesma casca do Trabalho fresa (abas Preparação, Operações e Código NC, faixa de
/// ícones, árvore de 240 px, painel de 290 px, divisórias, rodapé e status numa linha). O cálculo é do Core (<c>LatheJob</c>).
/// </summary>
public partial class LatheJobView : UserControl
{
    // TORNO-T1: trabalho novo nasce sem Programa nº, G5x e refrigeração (nada suposto)
    private readonly LatheJob _job = LatheJob.Blank("TORNO");
    private LatheBuild _build = new("", [], [], [], []);
    private bool _busy;
    private readonly UndoStack<LatheOperationSpec> _undo = new();
    private readonly CamPanes _panes;

    /// <summary>Botões da faixa, na ordem de <see cref="CamPalette.LatheVisibleGroups"/>.</summary>
    private readonly List<(CamPaletteItem Item, Button Button)> _paletteButtons = [];

    public LatheJobView()
    {
        InitializeComponent();
        Cube.Pick = view => Scene3D.Fit(view); // cubo de vistas: usa as vistas que a cena já tem
        TabStrip = CamShell.BuildTabs(_tabs, SetTab);
        _paletteButtons.AddRange(CamShell.BuildPalette(Palette, CamPalette.LatheVisibleGroups.Append(ConferirGroup), PaletteClick, minButtonWidth: 58, opsMenu: true));
        BuildBankSelector();
        BuildCenterTabs();
        _panes = new CamPanes(Panes, TreeSplitter, PropsSplitter, () => _tab == 1);
        PointsBox.Text = "0 16\n-2 20\n-25 20\n-25 28\n-35 28\n-45 28";
        OpenDxfButton.Click += async (_, _) => await OpenDxf();
        WireModel();
        UsePointsButton.Click += (_, _) => UsePoints();
        WireChainBox();
        UndoButton.Click += (_, _) => Undo();
        UpButton.Click += (_, _) => MoveSelected(-1);
        DownButton.Click += (_, _) => MoveSelected(1);
        DuplicateButton.Click += (_, _) =>
        {
            if (SelectedOp() is { } i && i < _job.Operations.Count)
            {
                // TORNO-T3: a cópia do sangramento ficaria depois dele
                if (_job.Operations[i].Kind == LatheOpKind.Parting)
                {
                    Errors.Text = "• " + LatheParting.LastOperation;
                    return;
                }

                Snap();
                int at = _job.DuplicateOperation(i);
                Refresh(op: at);
            }
        };
        RemoveButton.Click += (_, _) =>
        {
            if (SelectedOp() is { } i)
            {
                Snap();
                _job.Operations.RemoveAt(i);
                Refresh(op: Math.Min(i, _job.Operations.Count - 1));
            }
        };
        View3DButton.IsCheckedChanged += (_, _) => Update3D();
        NameBox.LostFocus += (_, _) =>
        {
            string name = NameBox.Text?.Trim() ?? "";
            if (name.Length > 0 && name != _job.Name)
            {
                _job.Name = name;
                Refresh(keep: true, props: false);
            }
        };
        DialectCombo.SelectionChanged += (_, _) =>
        {
            if (!_busy)
            {
                _job.Dialect = DialectCombo.SelectedIndex == 1 ? CamDialect.Siemens : CamDialect.Fanuc;
                Refresh(keep: true, props: false);
            }
        };
        Tree.SelectionChanged += (_, _) =>
        {
            ShowTimes();
            if (_busy)
            {
                return;
            }

            // Peça, Bruto, Fixação e Zero: o lugar deles é a Preparação (como o Zero na fresa)
            if ((Tree.SelectedItem as TreeViewItem)?.Tag is TreeTag { Kind: "machine" or "part" or "stock" or "fixation" or "zero" } t)
            {
                SetTab(0);
                Control card = t.Kind switch { "machine" => PrepMachineCard, "part" => PrepProfileCard, "fixation" => PrepFixationCard, "zero" => PrepOriginCard, _ => PrepStockCard };
                card.BringIntoView();
            }

            _validarOpen = false; // escolher algo na árvore fecha o Validar
            BuildProps();
            UpdatePreview();
        };
        // Rodapé: as mesmas ações de antes (abrir no Code; o programa já é gerado a cada mudança)
        Bar.SendButton.Click += (_, _) =>
        {
            if (!LicenseGate.Check("simular"))
            {
                return;
            }

            if (_build.Ok && _build.Program.Length > 0 && !BankBlocked)
            {
                // UX-04h D1: não grava mais na tabela antiga (a ferramenta vem do banco ativo do torno)
                // TORNO-T7: vai com o pacote do CAM (bruto, fixação, ferramentas); Siemens com .mpf, como na fresa
                string name = CamHandoffCode.ProgramFileName(FileBase(), _job.Dialect);
                if (OpenWithPackage is { } open)
                {
                    open(_build.Program, name, CamHandoff.CreateLathe(_job, _build.Program, MachineSource?.Invoke(), ActiveBank));
                }
                else
                {
                    OpenInEditor?.Invoke(_build.Program, name);
                }
            }
        };
        // um zero só no Core: o programa gerado é o da fixação 1
        Bar.GenerateButton.Content = "Gerar G-code da fixação 1";
        Bar.GenerateButton.Click += (_, _) =>
        {
            if (!LicenseGate.Check("gerar o G-code"))
            {
                return;
            }

            Refresh(keep: true, props: false);
            SetTab(2);
            Output.CaretIndex = 0;
            Output.Focus();
        };
        CopyButton.Click += async (_, _) =>
        {
            if (!LicenseGate.Check("copiar o G-code"))
            {
                return;
            }

            if (_build.Ok && _build.Program.Length > 0 && !BankBlocked && CopyText is not null)
            {
                await CopyText(_build.Program);
            }
        };
        // CODE-CAM-01b: salvar o programa com o pacote do CAM ao lado; travado junto com o Copiar
        CopyButton.PropertyChanged += (_, e) =>
        {
            if (e.Property == IsEnabledProperty)
            {
                SaveProgramButton.IsEnabled = CopyButton.IsEnabled;
            }
        };
        SaveProgramButton.Click += async (_, _) =>
        {
            if (!LicenseGate.Check("salvar o programa"))
            {
                return;
            }

            if (_build.Ok && _build.Program.Length > 0 && !BankBlocked && SaveProgram is { } save)
            {
                string program = _build.Program;
                string? saved = await save(CamHandoffCode.ProgramFileName(FileBase(), _job.Dialect), program, CamHandoff.CreateLathe(_job, program, MachineSource?.Invoke(), ActiveBank));
                if (saved is not null)
                {
                    Errors.Text = "• " + JobView.SavedNote(saved);
                }
            }
        };
        UsePoints();
        SetTab(1);
        // CAM-NOVO-01: o trabalho da abertura do app é o ponto de partida (nada a perder ainda)
        _saved.Mark(LatheJobJson.ToJson(_job));
    }

    public Func<Task<(string Name, string Text)?>>? PickDxf { get; set; }

    public Func<Task<(string Name, string Text)?>>? PickJob { get; set; }

    public Func<string, string, Task<bool>>? SaveJobFile { get; set; }

    public Action<string, string>? OpenInEditor { get; set; }

    /// <summary>TORNO-T7: abre o programa no Code com o pacote do CAM (memória da aba; nada no G-code).</summary>
    public Action<string, string, CamHandoff>? OpenWithPackage { get; set; }

    /// <summary>Bancos carregados (UX-04h D1); o seletor mostra só os de torno.</summary>
    public Func<IReadOnlyList<ToolBank>>? BanksSource { get; set; }

    /// <summary>Id do banco ativo do torno guardado no config.json (null = o principal).</summary>
    public Func<string?>? ActiveBankId { get; set; }

    /// <summary>Guarda a escolha do banco ativo do torno (no App, nunca no trabalho).</summary>
    public Action<string>? SetActiveBank { get; set; }

    /// <summary>Banco ativo do torno agora (null = não há banco de torno).</summary>
    private ToolBank? ActiveBank => ToolBankPick.ActiveLatheBank(BanksSource?.Invoke() ?? [], ActiveBankId?.Invoke());

    /// <summary>TORNO-BANCO-01: alguma operação sem ferramenta completa do banco: o programa não sai.</summary>
    private bool BankBlocked => ToolBankPick.LatheOutsideBank(_job, ActiveBank).Count > 0;

    /// <summary>Perfil da máquina ativa (o mesmo da fresa), para o limite do fuso.</summary>
    public Func<MachineProfile?>? MachineSource { get; set; }

    public Func<string, Task>? CopyText { get; set; }

    /// <summary>CODE-CAM-01b: como no Trabalho fresa (<see cref="JobView.SaveProgram"/>).</summary>
    public Func<string, string, CamHandoff, Task<string?>>? SaveProgram { get; set; }

    /// <summary>Guarda as larguras (árvore, painel) nas preferências do app (as mesmas da fresa).</summary>
    public Action<double, double>? SavePanes
    {
        get => _panes.Save;
        set => _panes.Save = value;
    }

    /// <summary>Larguras guardadas (0 = padrão).</summary>
    public void SetPanes(double tree, double props) => _panes.Set(tree, props);

    private string FileBase()
    {
        string n = string.Concat(_job.Name.Where(c => char.IsLetterOrDigit(c) || c is '-' or '_' or ' ')).Trim().Replace(' ', '_');
        return n.Length > 0 ? n : "TORNO";
    }

    // ---------------------------------------------------------------- abas (mesmas da fresa)

    private readonly Button[] _tabs = new Button[3];
    private int _tab = 1;

    /// <summary>Abas Preparação, Operações e Código NC; o CamView põe esta faixa no topo do módulo.</summary>
    public Control TabStrip { get; }

    /// <summary>Mostra a aba (0 Preparação, 1 Operações, 2 Código NC). A faixa de ícones e o painel direito são só de Operações.</summary>
    private void SetTab(int tab)
    {
        _tab = tab;
        CamShell.StyleTabs(_tabs, tab);
        PrepCenter.IsVisible = tab == 0;
        OpsCenter.IsVisible = tab == 1;
        CodeCenter.IsVisible = tab == 2;
        PaletteBar.IsVisible = tab == 1;
        Timeline.IsVisible = tab == 1;
        RightColumn.IsVisible = tab == 1;
        _panes.Fit();
        if (tab == 0)
        {
            BuildPrep();
        }
    }

    // ---------------------------------------------------------------- faixa

    /// <summary>Ação de arquivo da faixa ("novo-trabalho", "abrir-dxf", "abrir-trabalho", "salvar-trabalho"), para a tela inicial do CAM (UI-06).</summary>
    public Task RunFileAction(string action) => PaletteClick(CamPaletteItem.File(action, action, "", action, ""));

    private async Task PaletteClick(CamPaletteItem item)
    {
        switch (item.Action)
        {
            case "abrir-dxf":
                await OpenDxf();
                return;
            case "novo-trabalho":
                await NewJob();
                return;
            case "abrir-trabalho":
                await OpenJob();
                return;
            case "salvar-trabalho":
                await SaveJob();
                return;
            case "validar":
                OpenValidar();
                return;
            case CamSheetFile.ActionId:
                await OpenSetupSheet();
                return;
        }

        if (CamPalette.LatheUnavailable(item, _job) is { } why)
        {
            Errors.Text = "• " + why;
            return;
        }

        LatheTool? tool = _job.Operations.Count > 0 ? _job.Operations[^1].Tool : null;
        if (CamPalette.NewLatheOperation(item, tool, _job.Stock) is not { } spec)
        {
            return;
        }

        Errors.Text = "";
        Snap();
        _job.Operations.Add(spec);
        Refresh(op: _job.Operations.Count - 1);
    }

    /// <summary>Apaga o botão que não serve agora (torneamento sem perfil); a dica diz o porquê.</summary>
    private void UpdatePalette()
    {
        foreach ((CamPaletteItem item, Button button) in _paletteButtons)
        {
            CamShell.SetPaletteState(item, button, CamPalette.LatheUnavailable(item, _job));
        }
    }

    // ---------------------------------------------------------------- perfil e arquivos

    private async Task OpenDxf()
    {
        if (PickDxf is null || await PickDxf() is not { } file)
        {
            return;
        }

        // TORNO-PERFIL-01: contorno de fora, furo e face (por camada ou pela meia seção)
        LatheContourSet? set = LatheContours.FromDxf(file.Text, DiameterCheck.IsChecked == true, out string? error);
        if (set is null)
        {
            Errors.Text = "• " + error;
            return;
        }

        _job.Name = Path.GetFileNameWithoutExtension(file.Name).ToUpperInvariant();
        ForgetModel();
        _job.Profile = set.Outside;
        _job.Bore = set.Bore;
        _job.FaceProfile = set.Face;
        Refresh(keep: true);
        if (set.Warnings.Count > 0)
        {
            Errors.Text = string.Join("\n", set.Warnings.Select(w => "• " + w));
        }
    }

    private void UsePoints()
    {
        var points = new List<Point2>();
        foreach (string raw in (PointsBox.Text ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] parts = raw.Replace(';', ' ').Replace(',', '.').Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (parts.Length != 2
                || !double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double z)
                || !double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
            {
                Errors.Text = $"• Linha inválida nos pontos: \"{raw.Trim()}\". Use \"Z Ø\" (ex.: -25 28).";
                return;
            }

            points.Add(new Point2(z, d / 2));
        }

        if (points.Count < 2)
        {
            Errors.Text = "• Informe pelo menos dois pontos.";
            return;
        }

        SetProfile(Enumerable.Range(1, points.Count - 1).Select(i => Segment2.Line(points[i - 1], points[i])).ToList(), PointsTarget.SelectedIndex == 1);
    }

    private void SetProfile(List<Segment2> chain, bool bore = false)
    {
        LatheProfile? profile = LatheProfile.From(chain, out string? error);
        if (profile is null)
        {
            Errors.Text = "• " + error;
            return;
        }

        ForgetModel();
        if (bore)
        {
            _job.Bore = profile;
        }
        else
        {
            _job.Profile = profile;
        }

        Refresh(keep: true);
    }

    private async Task OpenJob()
    {
        if (PickJob is null || !await ConfirmDiscardAsync(opening: true) || await PickJob() is not { } file)
        {
            return;
        }

        OpenText(file.Text);
    }

    /// <summary>
    /// Abre um trabalho a partir do texto do arquivo (usado pelo Abrir da faixa e pela tela inicial do CAM, UI-06). Devolve o erro
    /// do arquivo (null = abriu); os avisos do arquivo vão para a lista de erros da árvore, como antes.
    /// </summary>
    public string? OpenText(string text)
    {
        LatheLoadResult loaded = LatheJobJson.FromJson(text);
        if (!loaded.Ok)
        {
            Errors.Text = "• " + loaded.Error;
            return loaded.Error;
        }

        LoadJob(loaded.Job!);
        // avisos do arquivo (ex.: fixação inválida, que abre como "não informada")
        Errors.Text = string.Join("\n", loaded.Warnings.Select(w => "• " + w));
        return null;
    }

    /// <summary>CAM-NOVO-01: texto do trabalho no último abrir, salvar ou novo.</summary>
    private readonly JobSavedText _saved = new();

    /// <summary>CAM-NOVO-01: o trabalho mudou desde o último abrir, salvar ou novo.</summary>
    public bool HasUnsavedChanges => _saved.IsChanged(LatheJobJson.ToJson(_job));

    /// <summary>Nome do trabalho (para a pergunta ao sair do app).</summary>
    public string JobName => _job.Name;

    /// <summary>
    /// CAM-NOVO-01: antes de trocar o trabalho (Novo ou Abrir). Sem alteração, segue direto. Com alteração, pergunta Salvar, Não
    /// salvar ou Cancelar; Salvar só segue se o arquivo foi gravado. False = fica com o trabalho atual.
    /// </summary>
    public async Task<bool> ConfirmDiscardAsync(bool opening)
    {
        if (!HasUnsavedChanges || TopLevel.GetTopLevel(this) is not Window owner)
        {
            return true;
        }

        var dialog = new ConfirmDialog(JobSavedText.Question(_job.Name, opening), ["Salvar", "Não salvar", "Cancelar"], defaultButton: 0, cancelButton: 2);
        int? answer = await dialog.ShowDialog<int?>(owner);
        return answer switch
        {
            0 => await SaveJob(),
            1 => true,
            _ => false,
        };
    }

    /// <summary>DESK-01: trabalho de torno novo. CAM-NOVO-01: com alteração não salva, pergunta antes.</summary>
    private async Task NewJob()
    {
        if (!await ConfirmDiscardAsync(opening: false))
        {
            return;
        }

        LoadJob(LatheJob.Blank("TORNO"));
        Errors.Text = "• Trabalho de torno novo. Abra o DXF do perfil ou digite os pontos na Preparação.";
    }

    /// <summary>Troca o trabalho da tela pelo dado (abrir ou novo).</summary>
    private void LoadJob(LatheJob j)
    {
        _job.Name = j.Name;
        _job.Dialect = j.Dialect;
        _job.ProgramNumber = j.ProgramNumber;
        _job.WorkOffset = j.WorkOffset;
        _job.Coolant = j.Coolant;
        _job.Stock = j.Stock;
        _programTypedError = null;
        _job.Profile = j.Profile;
        _job.Bore = j.Bore;
        _job.FaceProfile = j.FaceProfile;
        LoadModel(j.Model);
        _pendingChecks.Clear();
        // DESK-01: a face do zero também vem do arquivo (antes ficava a do trabalho anterior)
        _job.ZeroFace = j.ZeroFace;
        _job.Fixation = j.Fixation;
        _job.Operations.Clear();
        _job.Operations.AddRange(j.Operations);
        _undo.Clear();
        UndoButton.IsEnabled = false;
        Refresh();
        _saved.Mark(LatheJobJson.ToJson(_job));
    }

    /// <summary>
    /// Salva o trabalho. Nunca trava por campo vazio (TORNO-T1): o arquivo guarda quais campos estão vazios, sem valor antigo.
    /// True = gravou (CAM-NOVO-01: aí o trabalho deixa de contar como alterado).
    /// </summary>
    private async Task<bool> SaveJob()
    {
        if (SaveJobFile is null)
        {
            return false;
        }

        string text = LatheJobJson.ToJson(_job);
        if (!await SaveJobFile(FileBase() + ".casillas-job", text))
        {
            return false;
        }

        _saved.Mark(text);
        return true;
    }

    // ---------------------------------------------------------------- operações

    private sealed record TreeTag(string Kind, int Index);

    private int? SelectedOp() => (Tree.SelectedItem as TreeViewItem)?.Tag is TreeTag { Kind: "op" } t ? t.Index : null;

    private void MoveSelected(int delta)
    {
        if (SelectedOp() is { } i && i + delta >= 0 && i + delta < _job.Operations.Count)
        {
            // TORNO-T3: nada desce para depois do sangramento, e ele não sobe
            List<LatheOperationSpec> after = [.. _job.Operations];
            (after[i], after[i + delta]) = (after[i + delta], after[i]);
            if (LatheParting.FirstAfterParting(after) is not null && LatheParting.FirstAfterParting(_job.Operations) is null)
            {
                Errors.Text = "• " + LatheParting.LastOperation;
                return;
            }

            Snap();
            _job.MoveOperation(i, i + delta);
            Refresh(op: i + delta);
        }
    }

    private void SetEnabled(int index, bool enabled)
    {
        Snap();
        _job.Operations[index] = _job.Operations[index] with { Enabled = enabled };
        Refresh(op: index, props: false);
    }

    private static string OpIcon(LatheOperationSpec s) => s.Kind switch
    {
        LatheOpKind.Turning => "torneamento",
        LatheOpKind.Facing => "faceamento",
        LatheOpKind.Drilling => "furo",
        LatheOpKind.Threading => "rosca",
        _ => "canal",   // canal radial, canal de face e sangramento
    };

    /// <summary>Guarda o estado das operações antes de uma alteração (para Desfazer).</summary>
    private void Snap()
    {
        _undo.Push(_job.Operations);
        UndoButton.IsEnabled = true;
    }

    /// <summary>Trabalho aberto (o Assist só lê).</summary>
    public LatheJob Job => _job;

    /// <summary>
    /// ASSIST-TORNO-01: troca as operações pelas do plano sugerido. Com operações no trabalho, pergunta antes; Desfazer volta as de antes.
    /// False = o usuário cancelou.
    /// </summary>
    public async Task<bool> ReplaceOperationsAsync(IReadOnlyList<LatheOperationSpec> operations)
    {
        if (_job.Operations.Count > 0 && TopLevel.GetTopLevel(this) is Window owner)
        {
            var dialog = new ConfirmDialog($"O Trabalho torno já tem {_job.Operations.Count} operações. Trocar pelas {operations.Count} do plano sugerido?", ["Trocar", "Cancelar"], defaultButton: 1, cancelButton: 1);
            if (await dialog.ShowDialog<int?>(owner) != 0)
            {
                return false;
            }
        }

        Snap();
        _job.Operations.Clear();
        _job.Operations.AddRange(operations);
        Errors.Text = "";
        Refresh();
        return true;
    }

    private void Undo()
    {
        IReadOnlyList<LatheOperationSpec>? back = _undo.Pop();
        UndoButton.IsEnabled = _undo.CanUndo;
        if (back is null)
        {
            return;
        }

        int? keep = SelectedOp();
        _job.Operations.Clear();
        _job.Operations.AddRange(back);
        Errors.Text = "";
        Refresh(op: keep is { } k ? Math.Min(k, _job.Operations.Count - 1) : null);
    }

    // ---------------------------------------------------------------- tela

    private void Refresh(int? op = null, bool keep = false, bool props = true)
    {
        int? keepOp = keep ? SelectedOp() : op;
        string? keepTag = keep && (Tree.SelectedItem as TreeViewItem)?.Tag is TreeTag { Kind: not "op" } t ? t.Kind : null;
        _busy = true;
        try
        {
            NameBox.Text = _job.Name;
            DialectCombo.SelectedIndex = _job.Dialect == CamDialect.Siemens ? 1 : 0;
            _build = LatheJobBuilder.Build(_job, MachineSource?.Invoke()?.MaxSpindleRpm, ActiveBank);
            BuildTree(keepOp, keepTag);
        }
        finally
        {
            _busy = false;
        }

        if (props)
        {
            BuildProps();
        }

        Errors.Text = ""; // os erros de geração ficam no rodapé (clicáveis); aqui só os avisos ao abrir arquivo
        ShowWarnings();
        bool blocked = BankBlocked;
        Output.Text = _build.Ok && !blocked ? _build.Program : "";
        StartTimes();
        bool gcode = _build.Ok && _build.Program.Length > 0 && !blocked;
        int ready = _build.Items.Count(x => !x.Skipped && x.Ok);
        CodeTitle.Text = gcode ? $"Código CNC ({(_job.Dialect == CamDialect.Siemens ? "Siemens" : "Fanuc")}) · gerado a partir de {ready} operaç{(ready == 1 ? "ão" : "ões")}" : blocked ? "Código CNC: não gerado (operação sem ferramenta completa do banco; veja a barra)" : "Código CNC: não gerado";
        List<JobBarItem> items = [.. ToolBankPick.LatheOutsideBank(_job, ActiveBank).Select(e => new JobBarItem("pending", e.Error, () => GoToOp(e.Index))), .. PendingItems()];
        Bar.Update(items, ready, gcode && ready > 0, gcode);
        CopyButton.IsEnabled = gcode;
        UpdateStatus();
        UpdatePalette();
        if (props && _tab == 0)
        {
            BuildPrep();
        }

        UpdatePreview();
        Update3D();
        BuildSequence();
    }

    /// <summary>Linha de status: operações incompletas e o número do programa que está no trabalho (nada inventado).</summary>
    private void UpdateStatus()
    {
        int incomplete = _job.Operations.Where((o, i) => o.Enabled && OpIncomplete(i)).Count();
        StatusIncomplete.Text = incomplete == 0
            ? (_job.Operations.Count == 0 ? "Nenhuma operação" : "Nenhuma operação incompleta")
            : $"⚠ {incomplete} {(incomplete == 1 ? "operação incompleta" : "operações incompletas")}";
        StatusIncomplete.Foreground = incomplete == 0 ? CamColors.MutedBrush : UiKit.Status("pending").Fg;
        StatusProgram.Text = LatheJobProgram.StatusText(_job.Dialect, _job.ProgramNumber, _job.WorkOffset);
    }

    /// <summary>Operação incompleta: campo vazio ou erro ao gerar.</summary>
    private bool OpIncomplete(int i) =>
        _job.Operations[i].MissingFields.Count > 0 || (i < _build.Items.Count && !_build.Items[i].Skipped && !_build.Items[i].Ok);

    /// <summary>
    /// Pendências do Core (<see cref="LatheJobInfo.Pending"/>, mesmo texto e mesma ordem) com o lugar aonde cada uma leva. Erro de
    /// operação é "inválido" (vermelho); o resto é "pendente" (âmbar).
    /// </summary>
    private List<JobBarItem> PendingItems()
    {
        double? maxRpm = MachineSource?.Invoke()?.MaxSpindleRpm;
        IReadOnlyList<string> texts = LatheJobInfo.Pending(_job, _build, maxRpm);
        var targets = new List<(string Kind, Action Go)>();
        if (_job.Profile is null)
        {
            targets.Add(("pending", () =>
            {
                SetTab(0);
                PrepProfileCard.BringIntoView();
                PointsBox.Focus(NavigationMethod.Tab);
            }));
        }

        if (_job.Operations.Count == 0)
        {
            targets.Add(("pending", () =>
            {
                SetTab(1);
                _paletteButtons.FirstOrDefault(b => b.Button.IsEnabled && b.Item.LatheKind is not null).Button?.Focus(NavigationMethod.Tab);
            }));
        }

        // Bruto incompleto (DESK-01) e zero (TORNO-T5): o Core lista esses dois antes das operações; sem alvo aqui a lista
        // de atalhos ficava mais curta que a de textos e nenhum item da barra levava a lugar nenhum (UI-PRO-P1b)
        if (LatheJobInfo.StockProblem(_job.Stock) is not null)
        {
            targets.Add(("pending", () =>
            {
                SetTab(0);
                PrepStock.BringIntoView();
            }));
        }

        // Programa nº, G5x e refrigeração vazios (TORNO-T1): levam ao cartão da Fixação, na Preparação
        foreach (string _ in LatheJobProgram.Problems(_job))
        {
            targets.Add(("pending", () =>
            {
                SetTab(0);
                PrepFixationCard.BringIntoView();
            }));
        }

        foreach (string _ in LatheZero.Problems(_job))
        {
            targets.Add(("pending", () =>
            {
                SetTab(0);
                PrepOrigin.BringIntoView();
            }));
        }

        for (int i = 0; i < _build.Items.Count; i++)
        {
            int index = i;
            if (!_build.Items[i].Ok)
            {
                targets.Add(("bad", () =>
                {
                    GoToOp(index);
                    FocusMissingField(index);
                }));
            }
        }

        foreach (int index in LatheJobInfo.OverSpindle(_job, maxRpm))
        {
            targets.Add(("pending", () =>
            {
                GoToOp(index);
                if (_fieldBoxes.TryGetValue("Rotação máxima", out (string Tab, TextBox Box) rpm))
                {
                    FocusField(rpm.Tab, rpm.Box);
                }
            }));
        }

        // Se um dia o Core mudar a lista sem a tela acompanhar, os itens continuam aparecendo (sem atalho)
        return texts.Select((text, k) => k < targets.Count && texts.Count == targets.Count
            ? new JobBarItem(targets[k].Kind, text, targets[k].Go)
            : new JobBarItem("pending", text, () => { })).ToList();
    }

    /// <summary>Seleciona e foca a operação na árvore, na aba Operações (as propriedades acompanham a seleção).</summary>
    private void GoToOp(int index)
    {
        SetTab(1);
        IEnumerable<TreeViewItem> All(ItemsControl parent) => parent.Items.OfType<TreeViewItem>().SelectMany(x => All(x).Prepend(x));
        if (All(Tree).FirstOrDefault(x => x.Tag is TreeTag { Kind: "op" } t && t.Index == index) is { } item)
        {
            Tree.SelectedItem = item;
            item.BringIntoView();
            item.Focus(NavigationMethod.Tab);
        }
    }

    /// <summary>Mensagens de andamento e de erro: vão para o console de avisos (UI-PRO-P2), com a escrita de antes.</summary>
    private AvisosConsole.MessageChannel Errors => AvisosBox.Messages;

    /// <summary>Avisos do programa e de T fora do banco ativo (TORNO-T0: só avisa; o trabalho usa a cópia dele, como na fresa).</summary>
    private void ShowWarnings()
    {
        ToolBank? bank = ActiveBank;
        IEnumerable<string> conflicts = _job.Operations.Where(o => o.Enabled).Select(o => ToolBankPick.LatheConflict(o, bank)).OfType<string>()
            .Concat(_job.Operations.Where(o => o.Enabled).Select(ToolBankPick.FaceGrooveToolNote).OfType<string>()); // TORNO-BEDAME-FACE-01
        AvisosBox.SetWarnings(_build.Warnings, conflicts);
    }

    /// <summary>Alterna 2D/3D e, no 3D, simula o programa atual (o 3D de antes, sem chips).</summary>
    private void Update3D()
    {
        bool on = View3DButton.IsChecked == true;
        Scene3D.IsVisible = on;
        Cube.IsVisible = on;
        Preview.IsVisible = !on;
        if (on)
        {
            PreviewHint.IsVisible = false;
            Scene3D.Render(_build.Ok ? _build.Program : "", _job.Dialect == CamDialect.Siemens ? Dialect.Siemens : Dialect.Fanuc);
        }
        else
        {
            UpdatePreview();
        }
    }

    /// <summary>Estado da operação na árvore como Pronta/Incompleta (o mesmo da fresa); a cor e o motivo vêm do Core.</summary>
    private static (string Kind, string Text) TreeState((string Kind, string Text) st) => st.Kind switch
    {
        "ok" => ("ok", "Pronta"),
        "bad" => ("bad", "Incompleta: " + (st.Text.StartsWith("erro: ", StringComparison.Ordinal) ? st.Text[6..] : st.Text)),
        _ => st,
    };

    private void BuildTree(int? selectOp, string? selectTag = null)
    {
        _timeLabels.Clear();
        Tree.Items.Clear();
        TreeViewItem? select = null;
        TreeViewItem Node(string text, object? tag = null, string? icon = null) =>
            UiKit.StateItem(CamShell.TreeRow(text, null, icon is null ? null : UiKit.Icon(icon, CamColors.Muted, 15)), tag);

        TreeViewItem NodeState(string text, (string Kind, string Text) st, string icon, TreeTag? tag = null)
        {
            TreeViewItem item = UiKit.StateItem(CamShell.TreeRow(text, st, UiKit.Icon(icon, CamColors.Muted, 15)), tag);
            if (tag is not null && tag.Kind == selectTag)
            {
                select = item;
            }

            return item;
        }

        TreeViewItem Soon(string text, string icon, string tip)
        {
            TreeViewItem item = Node(text, null, icon);
            item.Opacity = 0.6;
            ToolTip.SetTip(item, tip);
            return item;
        }

        MachineProfile? machine = MachineSource?.Invoke();
        Tree.Items.Add(NodeState(CamJobInfo.MachineTitle(machine), CamJobInfo.MachineState(machine), "ferramenta", new TreeTag("machine", 0)));
        // material ainda não existe no CAM: aparece apagado, sem valor suposto
        Tree.Items.Add(Soon("Material: não definido", "material", "Em breve: o material entra numa próxima etapa."));
        // perfil ausente é pendência (âmbar, como no rodapé)
        TreeViewItem part = NodeState("Peça · " + LatheJobInfo.ProfileTitle(_job.Profile), _job.Profile is null ? ("pending", "falta definir") : ("ok", "OK"), "perfil", new TreeTag("part", 0));
        // TORNO-PERFIL-01: os contornos da peça, com a cor do desenho
        foreach ((LatheContourKind kind, LatheProfile? p, string color) in new[] { (LatheContourKind.Outside, _job.Profile, "#4C9BE8"), (LatheContourKind.Bore, _job.Bore, "#6CC28A"), (LatheContourKind.Face, _job.FaceProfile, "#C792EA") })
        {
            if (p is not null)
            {
                part.Items.Add(UiKit.StateItem(CamShell.TreeRow(LatheContours.TitleOf(kind, p), ("ok", "OK"), Square(color)), new TreeTag("part", 0)));
            }
        }

        part.IsExpanded = true;
        Tree.Items.Add(part);
        // bruto do trabalho (TORNO-T1), digitado na Preparação; sem ele, a linha mostra o Ø digitado nas operações
        Tree.Items.Add(LatheJobInfo.JobStockTitle(_job.Stock) is { } stockTitle
            ? NodeState(stockTitle, ("neutral", "digitado"), "bruto", new TreeTag("stock", 0))
            : NodeState(LatheJobInfo.StockTitle(_job), ("neutral", "das operações"), "bruto", new TreeTag("stock", 0)));
        Tree.Items.Add(Soon("Banco de ferramentas", "ferramentas", "Em breve. Hoje a ferramenta vem da tabela do Code, nas propriedades de cada operação."));

        // Fixação 1: o trabalho tem uma fixação e um zero só (Core); dentro, o zero e as operações
        string fixationName = LatheFixation.Title(_job.Fixation)["Fixação: ".Length..];
        TreeViewItem setup = NodeState($"Fixação 1 · {LatheJobInfo.WorkOffsetName(_job.WorkOffset)} · {fixationName}", LatheFixation.State(_job.Fixation), "fixacao", new TreeTag("fixation", 0));
        setup.IsExpanded = true;
        setup.Items.Add(NodeState("Zero: " + LatheJobInfo.OriginTitle(_job), CamJobInfo.OriginState(), "zero", new TreeTag("zero", 0)));
        for (int i = 0; i < _job.Operations.Count; i++)
        {
            TreeViewItem item = OpNode(i, machine);
            setup.Items.Add(item);
            if (selectOp == i)
            {
                select = item;
            }
        }

        Tree.Items.Add(setup);
        Tree.Items.Add(Soon("Fixação 2 · em breve", "fixacao", "Em breve: segunda fixação (ex.: virar a peça) com zero próprio."));
        Library.Update(ToolLibraryRows());
        if (select is not null)
        {
            Tree.SelectedItem = select;
        }
    }

    /// <summary>Ferramentas de torno que as operações usam, uma vez cada T; o torno não tem Ø de ferramenta no trabalho ("—").</summary>
    private IReadOnlyList<ToolLibraryRow> ToolLibraryRows() =>
        [.. _job.Operations
            .Select(o => (
                Unknown: o.MissingFields.Contains(LatheJobInfo.ToolNumberField),
                Number: o.Tool.Number,
                Name: o.Tool.Name ?? ""))
            .GroupBy(x => x.Unknown ? -1 : x.Number)
            .Select(g => g.First())
            .OrderBy(x => x.Unknown ? int.MaxValue : x.Number)
            .Select(x => new ToolLibraryRow(x.Unknown ? "T?" : "T" + x.Number.ToString(System.Globalization.CultureInfo.InvariantCulture), "—", x.Name))];

    /// <summary>Linha da operação: selo ✓ (pronta) ou ! (incompleta), ícone, título e olho (o mesmo Enabled de antes).</summary>
    private TreeViewItem OpNode(int i, MachineProfile? machine)
    {
        int index = i;
        LatheOperationSpec spec = _job.Operations[i];
        (string Kind, string Text) st = TreeState(LatheJobInfo.OpState(i < _build.Items.Count ? _build.Items[i] : null, spec, machine?.MaxSpindleRpm));
        bool incomplete = OpIncomplete(i);
        (string mark, string kind) = !spec.Enabled ? ("–", "neutral") : incomplete ? ("!", "pending") : st.Kind == "ok" ? ("✓", "ok") : ("!", "pending");
        Button eye = CamShell.Eye(spec.Enabled, () =>
        {
            if (!_busy)
            {
                SetEnabled(index, !spec.Enabled);
            }
        });
        var lead = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 6 };
        lead.Children.Add(CamShell.Badge(mark, kind));
        lead.Children.Add(Square(OpColor(spec)));
        lead.Children.Add(UiKit.Icon(OpIcon(spec), CamColors.Muted, 15));
        string tip = LatheJobInfo.OpTitle(i, spec) + "\n" + st.Text;
        // o T da ferramenta já vem no título ("2 · DESBASTE EXTERNO — T1 ..."); a linha de baixo é a do tempo estimado
        Grid row = CamShell.TreeRow(LatheJobInfo.OpTitle(i, spec), ("neutral", " "), lead, eye, tip);
        KeepTimeLabel(i, row);
        row.Opacity = spec.Enabled ? 1 : 0.55;
        return UiKit.StateItem(row, new TreeTag("op", i));
    }

    /// <summary>Quadradinho da cor (tipo da operação ou contorno), como a árvore do quadro.</summary>
    private static Avalonia.Controls.Border Square(string color) => new()
    {
        Width = 8, Height = 8, CornerRadius = new Avalonia.CornerRadius(2), Background = Avalonia.Media.Brush.Parse(color),
        VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
    };

    /// <summary>Cor do tipo da operação (paleta das telas do torno no quadro).</summary>
    private static string OpColor(LatheOperationSpec s) => s.Kind switch
    {
        LatheOpKind.Facing => "#3BC97C",
        LatheOpKind.Turning when s.IsInternal => "#FF7B72",
        LatheOpKind.Turning when s.Turning is { Rough: false } => "#36A7FF",
        LatheOpKind.Turning => "#F28A22",
        LatheOpKind.Grooving => "#F5B749",
        LatheOpKind.Threading => "#E066FF",
        LatheOpKind.Drilling => "#56D4DD",
        LatheOpKind.FaceGrooving => "#C792EA",
        _ => "#9AA3AE",
    };

    private void UpdatePreview()
    {
        // TORNO-PERFIL-01: os três contornos, o bruto e a operação escolhida em destaque
        UpdateProfileView();
        PreviewHint.IsVisible = _job.Profile is null && View3DButton.IsChecked != true;
    }

    // ---------------------------------------------------------------- linha do tempo (UI-05)

    private Dictionary<int, TimeSpan?> _opTimes = [];
    private readonly Dictionary<int, TextBlock> _timeLabels = [];
    private int _timesVersion;

    /// <summary>Calcula, fora da tela, o tempo estimado de cada operação pelo G-code gerado e depois mostra na árvore e na linha do tempo.</summary>
    private async void StartTimes()
    {
        int version = ++_timesVersion;
        string program = _build.Ok ? _build.Program : "";
        var ops = _build.Items.Where(x => !x.Skipped && x.Result?.Operation is not null).Select(x => (x.Index, x.Result!.Operation!.Name)).ToList();
        bool siemens = _job.Dialect == CamDialect.Siemens;
        _opTimes = [];
        ShowTimes();
        try
        {
            Dictionary<int, TimeSpan?> times = await Task.Run(() => CamOpTimes.Estimate(program, ops, siemens, true));
            if (version == _timesVersion)
            {
                _opTimes = times;
                ShowTimes();
            }
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            // sem estimativa: a linha do tempo fica "sem tempo"; o programa e a tela continuam iguais
            if (version == _timesVersion)
            {
                _opTimes = [];
                ShowTimes();
            }
        }
    }

    /// <summary>Tempo na segunda linha de cada operação da árvore e as faixas da linha do tempo (operações ligadas).</summary>
    private void ShowTimes()
    {
        var items = new List<CamTimelineItem>();
        for (int i = 0; i < _job.Operations.Count; i++)
        {
            bool known = _opTimes.TryGetValue(i, out TimeSpan? t);
            if (_timeLabels.TryGetValue(i, out TextBlock? label))
            {
                label.Text = !_job.Operations[i].Enabled ? "desligada" : known ? CamOpTimes.Text(t) + (t is null ? "" : " estimado") : "";
            }

            if (!_job.Operations[i].Enabled)
            {
                continue;
            }

            string? error = i < _build.Items.Count ? _build.Items[i].Error : null;
            string kind = error is not null ? "bad" : OpIncomplete(i) || i >= _build.Items.Count || !_build.Items[i].Ok ? "pending" : "ok";
            items.Add(new CamTimelineItem(i, LatheJobInfo.OpTitle(i, _job.Operations[i]), kind, known ? t : null));
        }

        Timeline.Show(items, SelectedOp());
    }

    /// <summary>Segunda linha (pequena) da operação na árvore, onde vai o tempo estimado.</summary>
    private void KeepTimeLabel(int index, Grid row)
    {
        if (row.Children.OfType<TextBlock>().FirstOrDefault(t => Grid.GetRow(t) == 1) is { } label)
        {
            label.Foreground = CamColors.MutedBrush;
            _timeLabels[index] = label;
        }
    }
}
