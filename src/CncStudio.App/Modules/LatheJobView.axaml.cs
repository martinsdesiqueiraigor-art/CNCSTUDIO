using CncStudio.App.Account;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using CncStudio.App.Dialogs;
using CncStudio.App.Settings;
using CncStudio.Core.Cam;

namespace CncStudio.App.Modules;

/// <summary>
/// Tela de trabalho do CAM de torno. UX-04e: a mesma casca do Trabalho fresa (abas Preparação, Operações e Código NC, faixa de
/// ícones, árvore de 340 px, painel de 290 px, divisórias, rodapé e status numa linha). O cálculo é do Core (<c>LatheJob</c>).
/// </summary>
public partial class LatheJobView : UserControl
{
    // TORNO-T1: trabalho novo nasce sem Programa nº, G5x e refrigeração (nada suposto)
    private readonly LatheJob _job = LatheJob.Blank("TORNO");
    private LatheBuild _build = new("", [], [], [], []);
    private bool _busy;
    private readonly CamJobUndo<LatheOperationSpec, HashSet<int>> _undo = new();
    private readonly CamPanes _panes;

    /// <summary>Botões da faixa, na ordem de <see cref="CamPalette.LatheVisibleGroups"/>.</summary>
    private readonly List<(CamPaletteItem Item, Button Button)> _paletteButtons = [];

    public LatheJobView()
    {
        InitializeComponent();
        Cube.Pick = view => Scene3D.Fit(view); // cubo de vistas: usa as vistas que a cena já tem
        TabStrip = CamShell.BuildTabs(_tabs, SetTab);
        _paletteButtons.AddRange(CamShell.BuildPaletteLine(Palette, CamPalette.LatheVisibleGroups.Append(ConferirGroup), PaletteClick));
        Rows = new CamTreePair(SetupTree, Tree);
        _split = new CamTreeSplit(TreeParts, PartsSplitter);
        BuildBankSelector();
        BuildCenterTabs();
        InitView();
        _panes = new CamPanes(Panes, TreeSplitter, PropsSplitter, () => _tab == 1, treeDefault: 340);
        OpenDxfButton.Click += async (_, _) => await OpenDxf();
        WireModel();
        UsePointsButton.Click += (_, _) => UsePoints();
        WireChainBox();
        InitGeometry();
        UndoButton.Click += (_, _) => Undo();
        UpButton.Click += (_, _) => MoveSelected(-1);
        DownButton.Click += (_, _) => MoveSelected(1);
        DuplicateButton.Click += (_, _) => DuplicateSelected();
        RemoveButton.Click += (_, _) => RemoveSelected();
        InitTree();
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
                if (_job.WorkOffset is { } g && CamJobProgram.WorkOffsetError(g, _job.Dialect) is not null)
                {
                    _job.WorkOffset = null; // zero que o controle novo não tem (G58 no Siemens, G505 no Fanuc): escolher de novo
                }

                Refresh(keep: true);
            }
        };
        Rows.Changed += () =>
        {
            ShowTimes();
            OpenSelectedOp();
            if (_busy)
            {
                return;
            }

            // Peça, Bruto, Fixação e Zero: o lugar deles é a Preparação (como o Zero na fresa)
            if (Rows.SelectedItem?.Tag is TreeTag { Kind: "machine" or "part" or "stock" or "fixation" or "zero" } t)
            {
                SetTab(0);
                Control card = t.Kind switch { "machine" => PrepMachineCard, "part" => PrepProfileCard, "fixation" => PrepFixationCard, "zero" => PrepOriginCard, _ => PrepStockCard };
                card.BringIntoView();
            }

            _validarOpen = false; // escolher algo na árvore fecha o Validar
            if (Rows.SelectedItem is { Tag: TreeTag { Kind: "pick" } } picked)
            {
                // a seta do teclado levou a uma geometria: ela vira a escolha
                _chosen.Clear();
                _chosen.AddRange(_geoRows.Where(r => ReferenceEquals(r.Value.Item, picked)).Select(r => r.Key));
            }
            else
            {
                _chosen.Clear();
            }

            BuildProps();
            UpdatePreview();
        };
        Timeline.Pick = GoToOp;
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
        Refresh(); // CAM-GEOM-01: começa vazio (antes vinha um perfil de exemplo)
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

    /// <summary>Guarda a divisão da árvore (a mesma da fresa).</summary>
    public Action<double, bool>? SaveTreeParts
    {
        get => _split.Save;
        set => _split.Save = value;
    }

    /// <summary>Divisão guardada da árvore.</summary>
    public void SetTreeParts(double share, bool open)
    {
        _split.Set(share, open);
        ShowHeaders();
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

    /// <summary>Ação de arquivo do topo do CAM (<see cref="CamShell.BuildFileBar"/>).</summary>
    public Task RunFileAction(string action) => PaletteClick(CamPaletteItem.File(action, action, "", action, ""));

    private async Task PaletteClick(CamPaletteItem item)
    {
        switch (item.Action)
        {
            case CamShell.OpenPartAction:
                await OpenPart();
                return;
            case "abrir-dxf":
                await OpenDxf();
                return;
            case "novo-trabalho":
                await StartNewAsync();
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
        if (PickDxf is not null && await PickDxf() is { } file)
        {
            OpenDxfText(file.Name, file.Text);
        }
    }

    /// <summary>"Abrir peça" (STEP, STL ou DXF); null = cancelou.</summary>
    public Func<Task<CamPartFile?>>? PickPart { get; set; }

    /// <summary>CAM-GEOM-01: "Abrir peça": o perfil vem do STEP, do STL ou do DXF.</summary>
    private async Task OpenPart()
    {
        if (PickPart is null || await PickPart() is not { } file)
        {
            return;
        }

        if (file.IsDxf)
        {
            OpenDxfText(file.Name, file.Text);
        }
        else
        {
            await OpenModelFile(file.Name, file.Data);
        }
    }

    private void OpenDxfText(string fileName, string text)
    {
        // TORNO-PERFIL-01: contorno de fora, furo e face (por camada ou pela meia seção)
        LatheContourSet? set = LatheContours.FromDxf(text, DiameterCheck.IsChecked == true, out string? error);
        if (set is null)
        {
            Errors.Text = "• " + error;
            return;
        }

        NameFromPart(fileName);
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
        int? answer = await dialog.AskAsync(owner);
        return answer switch
        {
            0 => await SaveJob(),
            1 => true,
            _ => false,
        };
    }

    /// <summary>DESK-01: trabalho de torno novo. CAM-NOVO-01: com alteração não salva, pergunta antes.</summary>
    public async Task<bool> StartNewAsync()
    {
        if (!await ConfirmDiscardAsync(opening: false))
        {
            return false;
        }

        _validarOpen = false;
        View3DButton.IsChecked = false;
        LoadJob(LatheJob.Blank("TORNO"));
        SetTab(1);
        Errors.Text = "• Trabalho de torno novo. Abra a peça (STEP, STL ou DXF) ou digite os pontos na Preparação.";
        return true;
    }

    /// <summary>CAM-GEOM-01: o trabalho tem perfil ou operação, ou mudou: aparece no "Abertos agora" do Início.</summary>
    public bool HasContent => _job.Profile is not null || _job.Operations.Count > 0 || HasUnsavedChanges;

    /// <summary>Troca o trabalho da tela pelo dado (abrir ou novo).</summary>
    private void LoadJob(LatheJob j)
    {
        _job.Name = j.Name;
        _nameFromPart = null;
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
        _job.Groups.Clear();
        _job.Groups.AddRange(j.Groups);
        _pinnedPaths = [];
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

    private int? SelectedOp() => Rows.SelectedItem?.Tag is TreeTag { Kind: "op" or "geo" } t ? t.Index : null;

    private void SetEnabled(int index, bool enabled)
    {
        Snap();
        _job.Operations[index] = _job.Operations[index] with { Enabled = enabled };
        Refresh(op: index); // a árvore passa para esta operação: Propriedades também
    }

    private static string OpIcon(LatheOperationSpec s) => s.Kind switch
    {
        LatheOpKind.Turning => "torneamento",
        LatheOpKind.Facing => "faceamento",
        LatheOpKind.Drilling => "furo",
        LatheOpKind.Threading => "rosca",
        _ => "canal",   // canal radial, canal de face e sangramento
    };

    /// <summary>Guarda o estado das operações e dos grupos antes de uma alteração (para Desfazer).</summary>
    private void Snap()
    {
        _undo.Push(_job, [.. _pinnedPaths]);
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
            if (await dialog.AskAsync(owner) != 0)
            {
                return false;
            }
        }

        Snap();
        _job.Operations.Clear();
        _job.Groups.Clear();
        _pinnedPaths = [];
        _job.Operations.AddRange(operations);
        Errors.Text = "";
        Refresh();
        return true;
    }

    private void Undo()
    {
        int? keep = SelectedOp();
        if (!_undo.Undo(_job, out HashSet<int>? pins))
        {
            return;
        }

        UndoButton.IsEnabled = _undo.CanUndo;
        _pinnedPaths = [.. pins!.Where(p => p < _job.Operations.Count)];
        Errors.Text = "";
        Refresh(op: keep is { } k ? Math.Min(k, _job.Operations.Count - 1) : null);
    }

    // ---------------------------------------------------------------- tela

    private void Refresh(int? op = null, bool keep = false, bool props = true, int? group = null)
    {
        int? keepGroup = keep ? SelectedGroup() : group;
        int? keepOp = keep ? SelectedOp() : op;
        string? keepTag = keep && Rows.SelectedItem?.Tag is TreeTag { Kind: not ("op" or "geo" or "group") } t ? t.Kind : null;
        _busy = true;
        CamOperationGroups.AssignColors(_job); // CAM-TORNO-PADRAO-01: a cor fica na operação
        try
        {
            NameBox.Text = _job.Name;
            DialectCombo.SelectedIndex = _job.Dialect == CamDialect.Siemens ? 1 : 0;
            _build = LatheJobBuilder.Build(_job, MachineSource?.Invoke()?.MaxSpindleRpm, ActiveBank);
            BuildTree(keepOp, keepTag, keepGroup);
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
        ShowOpNotes();
        bool blocked = BankBlocked;
        Output.Text = _build.Ok && !blocked ? _build.Program : "";
        StartTimes();
        StartTimeline();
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

        Update3D();
        BuildSequence();
        if (props)
        {
            CamFrame.Show(this); // o clique dado durante o cálculo acha o campo novo
        }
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
        if (LatheJobInfo.StockProblem(_job) is not null)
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
        if (Rows.Items.FirstOrDefault(x => x.Tag is TreeTag { Kind: "op" } t && t.Index == index) is { } item)
        {
            for (Avalonia.StyledElement? up = item.Parent; up is TreeViewItem node; up = node.Parent)
            {
                node.IsExpanded = true; // dentro de um grupo fechado
            }

            Rows.SelectedItem = item;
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
        AvisosBox.SetDerivedErrors(LatheJobInfo.StockTooSmall(_job) is { } small ? [small] : []);
    }

    /// <summary>Alterna o Perfil (2D) e o 3D; os dois mostram a operação escolhida (CAM-TORNO-PADRAO-01).</summary>
    private void Update3D()
    {
        bool on = View3DButton.IsChecked == true;
        Scene3D.IsVisible = on;
        Cube.IsVisible = on;
        Preview.IsVisible = !on;
        ViewBar.Show3D = on;
        UpdatePreview();
    }

    /// <summary>Estado da operação na árvore como Pronta/Incompleta (o mesmo da fresa); a cor e o motivo vêm do Core.</summary>
    private static (string Kind, string Text) TreeState((string Kind, string Text) st) => st.Kind switch
    {
        "ok" => ("ok", "Pronta"),
        "bad" => ("bad", "Incompleta: " + (st.Text.StartsWith("erro: ", StringComparison.Ordinal) ? st.Text[6..] : st.Text)),
        _ => st,
    };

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

    private void UpdatePreview()
    {
        // TORNO-PERFIL-01: os três contornos, o bruto e a operação escolhida em destaque
        UpdateProfileView();
        PreviewHint.IsVisible = _job.Profile is null && View3DButton.IsChecked != true;
        ShowPickHint();
        StyleGeometryRows();
    }

    // ---------------------------------------------------------------- linha do tempo (UI-05)

    private Dictionary<int, TimeSpan?> _opTimes = [];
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
}
