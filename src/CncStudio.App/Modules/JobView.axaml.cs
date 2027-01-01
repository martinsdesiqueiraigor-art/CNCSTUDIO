using CncStudio.App.Account;
using System.Globalization;
using CncStudio.Core.Dialects;
using Avalonia.Controls;
using Avalonia.Input;
using CncStudio.App.Dialogs;
using CncStudio.App.Settings;
using CncStudio.Core;
using CncStudio.Core.Assist;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Setup;

namespace CncStudio.App.Modules;

/// <summary>
/// Tela de trabalho do CAM (fresa): árvore do Job (máquina, material, peça, bruto, ferramentas, fixação 1 com zero e operações),
/// vista 2D/3D e programa. UX-04c: abas Preparação, Operações e Código NC (<see cref="TabStrip"/>, posta no topo pelo CamView),
/// faixa grande de ícones e painel de parâmetros à direita. Só layout: os dados e o arquivo .casillas-job são os de antes.
/// </summary>
public partial class JobView : UserControl
{
    private readonly CamJob _job = new() { Name = "TRABALHO" };

    /// <summary>Cadeias abertas do último DXF (ficam fora da Peça); só para a dica dos botões apagados.</summary>
    private int _openChains;
    private JobBuild _build = new("", [], [], [], []);

    /// <summary>Perfil da máquina com que <see cref="_build"/> foi feito (o Trabalho refaz a cada mudança dele mesmo, não do perfil).</summary>
    private DataStamp? _builtWith;
    private bool _busy;
    /// <summary>Desfazer: operações, grupos (CAM-ARVORE-01) e os olhos acesos de antes.</summary>
    private readonly CamJobUndo<HashSet<int>> _undo = new();

    public JobView()
    {
        InitializeComponent();
        Cube.Pick = view => Scene3D.Fit(view); // cubo de vistas: usa as vistas que a cena já tem
        // chips do 3D: cada mudança vai para o config do app
        Scene3D.OptionsChanged += (_, o) =>
        {
            if (!Scene3D.LeftoverMode)
            {
                SaveViewOptions?.Invoke(o.ToText());
            }

            UpdateStockScene(); // Pintar: Superfície ou Volume, a escolhida ou todas
        };
        Rows = new CamTreePair(SetupTree, Tree);
        _split = new CamTreeSplit(TreeParts, PartsSplitter);
        InitStock();
        InitAssist();
        // M3D-2: clique numa face da peça STEP no 3D
        Scene3D.SceneClicked += OnPartClicked;
        InitTree();
        InitPartTree();
        InitDraft();
        InitNewOps();
        Timeline.Pick = index => GoToTree(t => t.Kind == "op" && t.Index == index);
        TabStrip = BuildTabs();
        BuildPalette();
        UndoButton.Click += (_, _) => Undo();
        UpButton.Click += (_, _) => MoveSelected(-1);
        DownButton.Click += (_, _) => MoveSelected(1);
        DuplicateButton.Click += (_, _) => DuplicateSelected();
        RemoveButton.Click += (_, _) => RemoveSelected();
        View3DButton.IsCheckedChanged += (_, _) => Update3D();
        NameBox.LostFocus += (_, _) =>
        {
            string name = NameBox.Text?.Trim() ?? "";
            if (name.Length > 0 && name != _job.Name)
            {
                _job.Name = name;
                Refresh(keep: true);
            }
        };
        DialectCombo.SelectionChanged += (_, _) =>
        {
            if (_busy)
            {
                return;
            }

            // trocar o controle é escolha de agora: G5x que o novo controle não tem fica vazio em todas as fixações, para escolher de novo
            CamJobProgram.SetDialect(_job, DialectCombo.SelectedIndex == 1 ? CamDialect.Siemens : CamDialect.Fanuc);
            Refresh(keep: true);
        };
        ActualThemeVariantChanged += (_, _) => Refresh(keep: true, props: false);
        Rows.Changed += () =>
        {
            if (!_busy && HoldSelection())
            {
                return;
            }

            if (!_busy && FixtureRowClicked())
            {
                return;
            }

            _holePanelOpen = false;
            if (!_busy)
            {
                CloseRest();
                _validarOpen = false; // escolher algo na árvore fecha o Validar
                ForgetLeftoverJump();
                AvisosBox.Select(SelectedOp());
                ChooseSelectedRow();
            }

            ShowTimes();
            OpenSelectedOp();
            UpdateStockScene();
            if (!_busy)
            {
                ShowSelectedPath();
            }

            if (!_busy)
            {
                // Zero da fixação: o lugar dele é o cartão Zero da Preparação; com giro (lote B2), o painel ao lado do 3D, que mostra o eixo
                if (Rows.SelectedItem?.Tag is TreeTag { Kind: "zero" } && _tab != 0 && !TurnsPart)
                {
                    SetTab(0);
                    PrepOrigin.BringIntoView();
                }

                // Bruto da fixação: o lugar dele é o cartão Bruto da Preparação
                if (Rows.SelectedItem?.Tag is TreeTag { Kind: "stock" } && _tab != 0)
                {
                    SetTab(0);
                    PrepStock.BringIntoView();
                }

                BuildProps();
                UpdatePreview();
                UpdatePalette();
                if ((_job.SideZeros || ManyFixtures) && View3DButton.IsChecked == true)
                {
                    ShowRotaryAxis(); // a face do lado escolhido
                }
            }
        };
        Preview.ContourPicked += (_, index) =>
        {
            if (index >= 0 && index < _job.Contours.Count)
            {
                SelectContourInTree(index);
            }
        };
        // Barra inferior: as mesmas ações de antes (abrir no Code; o programa já é gerado a cada mudança)
        Bar.SendButton.Click += (_, _) =>
        {
            if (!LicenseGate.Check("simular"))
            {
                return;
            }

            if (!CheckFresh() && _build.Ok && _build.Program.Length > 0)
            {
                // CAM-13: Siemens vai com .mpf (o Code abre como Siemens) e o pacote fica na memória da aba (nada no G-code)
                string name = CamHandoffCode.ProgramFileName(AloneBase, _job.Dialect);
                if (OpenWithPackage is { } open)
                {
                    // UX-04h C: o banco ativo acrescenta tipo, raio, ângulo, corte e suporte do T achado sem conflito (nada mais muda)
                    open(_build.Program, name, CamHandoff.Create(_job, _build.Program, MachineSource?.Invoke(), ActiveBank));
                }
                else
                {
                    OpenInEditor?.Invoke(_build.Program, name);
                }

                if (_job.StockShape?.Kind == StockShapeKind.Step)
                {
                    // o bruto não entra no G-code: o programa vai igual, mas o simulador do Code não mostra este bruto
                    Errors.Text = "• Programa enviado ao Code. O simulador do Code não desenha bruto STEP: a simulação não mostra este bruto.";
                }
            }
        };
        Bar.GenerateText = GenerateLabel;
        Bar.GenerateButton.Click += async (_, _) =>
        {
            if (!LicenseGate.Check("gerar o G-code"))
            {
                return;
            }

            await GenerateAsync();
        };
        CopyButton.Click += async (_, _) =>
        {
            if (!LicenseGate.Check("copiar o G-code"))
            {
                return;
            }

            if (!CheckFresh() && Out.Ok && Out.Program.Length > 0 && CopyText is not null)
            {
                await CopyText(Out.Program);
            }
        };
        // CODE-CAM-01b: salvar o programa com o pacote do CAM ao lado (o mesmo do "Enviar ao Code"); travado junto com o Copiar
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

            if (!CheckFresh() && Out.Ok && Out.Program.Length > 0 && SaveProgram is { } save)
            {
                string program = Out.Program;
                string? saved = await save(CamHandoffCode.ProgramFileName(OneProgram ? FileBase() : AloneBase, _job.Dialect), program, HandoffOut(program));
                if (saved is not null)
                {
                    Errors.Text = "• " + SavedNote(saved);
                }
            }
        };
        _panes = new CamPanes(Panes, TreeSplitter, PropsSplitter, () => _tab == 1, treeDefault: 340);
        NameBox.Text = _job.Name;
        Refresh();
        SetTab(1);
        // CAM-NOVO-01: o trabalho vazio da abertura do app é o ponto de partida (nada a perder ainda)
        _saved.Mark(CamJobJson.ToJson(_job));
    }

    // ---------------------------------------------------------------- divisórias (UX-04c)

    /// <summary>Divisórias (componente comum com o torno, <see cref="CamPanes"/>).</summary>
    private readonly CamPanes _panes;

    /// <summary>Guarda as larguras (árvore, painel) nas preferências do app.</summary>
    public Action<double, double>? SavePanes
    {
        get => _panes.Save;
        set => _panes.Save = value;
    }

    /// <summary>Guarda a divisão da árvore (fração da parte de cima, 0 = padrão; aberta) nas preferências do app.</summary>
    public Action<double, bool>? SaveTreeParts
    {
        get => _split.Save;
        set => _split.Save = value;
    }

    /// <summary>Divisão guardada da árvore (CAM-TELA-01).</summary>
    public void SetTreeParts(double share, bool open)
    {
        _split.Set(share, open);
        ShowHeaders();
    }

    /// <summary>Escolhas dos chips do 3D (texto do config do app; inválido = padrão). Não vão para o .casillas-job.</summary>
    public string ViewOptions
    {
        set => Scene3D.Options = CamViewOptions.Parse(value);
    }

    /// <summary>Guarda as escolhas dos chips do 3D nas preferências do app.</summary>
    public Action<string>? SaveViewOptions { get; set; }

    /// <summary>Larguras guardadas (0 = padrão); fora dos limites, volta ao limite.</summary>
    public void SetPanes(double tree, double props) => _panes.Set(tree, props);

    // ---------------------------------------------------------------- abas (UX-04c)

    private readonly Button[] _tabs = new Button[3];
    private int _tab = 1;

    /// <summary>Abas Preparação, Operações e Código NC; o CamView põe esta faixa no topo do módulo.</summary>
    public Control TabStrip { get; }

    private StackPanel BuildTabs() => CamShell.BuildTabs(_tabs, tab =>
    {
        if (tab == _tab || !AskFirst(() => SetTab(tab)))
        {
            SetTab(tab);
        }
    });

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

    /// <summary>Onde os editores escrevem: o painel direito, ou um cartão da Preparação enquanto ele é montado.</summary>
    private StackPanel? _propsTarget;

    private StackPanel PropsPanel => _propsTarget ?? OpPanel;

    /// <summary>Campo do tipo de fixação no cartão da Preparação (a barra leva o foco até ele nessa aba).</summary>
    private ComboBox? _prepFixtureKind;

    /// <summary>Cartões da Preparação: Máquina (leitura), Peça pronta, Bruto, Zero (leitura), Fixação (o mesmo editor do painel direito).</summary>
    private void BuildPrep()
    {
        ComboBox? keep = _fixtureKind;
        try
        {
            // UX-04f: Máquina (leitura), Peça pronta e Bruto têm cartões próprios
            MachineCard(PrepMachine);
            PartCard(PrepPart);
            StockCard(PrepStock);
            _propsTarget = PrepFixture;
            PrepFixture.Children.Clear();
            FixtureProps();
            _prepFixtureKind = _fixtureKind;
        }
        finally
        {
            _propsTarget = null;
            _fixtureKind = keep;
        }

        PrepOrigin.Children.Clear();
        _propsTarget = PrepOrigin;
        try
        {
            ZeroProps();
        }
        finally
        {
            _propsTarget = null;
        }
    }

    /// <summary>Contornos e bruto do Trabalho aberto (o Assist lê para sugerir um plano).</summary>
    public IReadOnlyList<Contour> Contours => _job.Contours;

    /// <summary>
    /// Índices (no trabalho) dos contornos que são desenho de verdade: sem os que as operações criadas pelo 3D guardam como seus
    /// (STEP-CONT-01). O Assist por desenho lê só estes, para não planejar de novo o que o 3D já fez.
    /// </summary>
    public IReadOnlyList<int> PlanContourMap
    {
        get
        {
            HashSet<int> owned = [.. _job.Operations.SelectMany(o => o.Geometry?.Owned ?? [])];
            return [.. Enumerable.Range(0, _job.Contours.Count).Where(i => !owned.Contains(i))];
        }
    }

    /// <summary>O plano numerou só os contornos de desenho: volta para o índice deles no trabalho.</summary>
    public IEnumerable<CamOperationSpec> FromPlan(IEnumerable<CamOperationSpec> operations)
    {
        IReadOnlyList<int> map = PlanContourMap;
        return operations.Select(o => o with
        {
            ContourIndex = o.ContourIndex >= 0 && o.ContourIndex < map.Count ? map[o.ContourIndex] : o.ContourIndex,
            ContourIndices = o.ContourIndices?.Select(c => c >= 0 && c < map.Count ? map[c] : c).ToList(),
        });
    }

    /// <summary>
    /// CONFERIDOR-01: cópia do trabalho como ele ficaria com o plano do Assist, para conferir antes de aplicar. O trabalho não muda.
    /// <paramref name="contours"/>: os lidos do STEP; null = plano pelo desenho.
    /// </summary>
    public PlanPreview PreviewPlan(IReadOnlyList<Contour>? contours, IReadOnlyList<CamOperationSpec> operations, JobFixture? fixture, string? material, double thickness)
    {
        CamJob copy = CopyJob();
        copy.Fixture ??= fixture;
        CamJobStock.FillFromPlan(copy, material, thickness);
        int first = copy.Operations.Count;
        if (contours is null)
        {
            copy.Operations.AddRange(FromPlan(operations));
        }
        else
        {
            AddStepPlan(copy, contours, operations);
        }

        return new PlanPreview(copy, first, MachineSource?.Invoke(), PlacedPart);
    }

    /// <summary>Contornos para o Assist por desenho, na ordem de <see cref="PlanContourMap"/>.</summary>
    public IReadOnlyList<Contour> PlanContours => [.. PlanContourMap.Select(i => _job.Contours[i])];

    /// <summary>
    /// Operações do trabalho, só para ler (o Assist vê quais T do magazine já estão ocupados; ASSIST-BANCO-01). De todas as fixações: elas
    /// saem no mesmo programa, e o banco da peça precisa das ferramentas de todas (ASSIST-REPETE-01).
    /// </summary>
    public IReadOnlyList<CamOperationSpec> PlanOperations => [.. CamFixtures.All(_job).SelectMany(j => j.Operations)];

    /// <summary>ASSIST-REPETE-01: muda quando muda o que já foi usinado até a fixação aberta.</summary>
    public string PlanDoneKey => PlanDone.KeyOf(_job);

    /// <summary>ASSIST-REPETE-01: quais partes da peça lida já estão prontas, simulando fora da tela numa cópia do trabalho.</summary>
    public Task<PlanDone> ReadPlanDone(StepPlanDrawing drawing, CancellationToken cancel)
    {
        CamJob copy = _job.Copy();
        MachineProfile? machine = MachineSource?.Invoke()?.Clone();
        ToolBank? bank = ActiveBank;
        TriangleMesh? raw = _partMesh is { } m && _job.PartStep?.Path == m.Path ? m.Raw : null;
        byte[]? file = _partStepFile;
        CamFixtureChain? before = _chain;
        return Task.Run(() => PlanDone.Read(copy, drawing, machine, bank, raw, one => ReadFineFor(one, file, raw), before, cancel), cancel);
    }

    /// <summary>Caixa do bruto para o Assist (espessura): bloco absoluto ou bloco por sobra completo; cilindro e tubo, null.</summary>
    public JobStock? Stock => CamJobStock.BlockBox(_job);

    /// <summary>Junta operações sugeridas (pelo Assist) ao fim do Trabalho; dá para desfazer.</summary>
    public void AddOperations(IEnumerable<CamOperationSpec> operations)
    {
        List<CamOperationSpec> list = operations.ToList();
        if (list.Count == 0 || AskFirst(() => AddOperations(list)))
        {
            return;
        }

        Snap();
        _job.Operations.AddRange(list);
        Refresh(op: _job.Operations.Count - list.Count);
    }

    public Func<Task<(string Name, string Text)?>>? PickDxf { get; set; }

    /// <summary>Abre o seletor de trabalho salvo (.casillas-job); devolve nome e texto.</summary>
    public Func<Task<(string Name, string Text)?>>? PickJob { get; set; }

    /// <summary>Salva o texto do trabalho num arquivo escolhido pelo usuário (nome sugerido, texto).</summary>
    public Func<string, string, Task<bool>>? SaveJobFile { get; set; }

    public Action<string, string>? OpenInEditor { get; set; }

    /// <summary>CAM-13: abre o programa no Code com o pacote do CAM na memória da aba (texto, nome, pacote).</summary>
    public Action<string, string, CamHandoff>? OpenWithPackage { get; set; }

    public Func<string, Task>? CopyText { get; set; }

    /// <summary>
    /// CODE-CAM-01b: salva o programa (nome sugerido, texto, pacote) e devolve o caminho gravado; null = cancelado ou falhou (a casca
    /// já avisou).
    /// </summary>
    public Func<string, string, CamHandoff, Task<string?>>? SaveProgram { get; set; }

    /// <summary>Linha do console depois de salvar o programa com o pacote ao lado.</summary>
    internal static string SavedNote(string path) =>
        $"Programa salvo: {path} e, ao lado, {System.IO.Path.GetFileName(CamHandoff.FileNameFor(path))} (bruto, zero, fixação e ferramentas para o Code).";

    /// <summary>Bancos de ferramentas carregados (UX-04h B2). O Trabalho fresa lê o banco ativo daqui.</summary>
    public Func<IReadOnlyList<ToolBank>>? BanksSource { get; set; }

    /// <summary>Id do banco ativo guardado no App (null = o mesmo do simulador).</summary>
    public Func<string?>? ActiveBankId { get; set; }

    /// <summary>Guarda o banco ativo escolhido na faixa (config.json, nunca no .casillas-job).</summary>
    public Action<string>? SetActiveBank { get; set; }

    /// <summary>Grava um banco mudado por "Adicionar ao banco". Null = gravou; senão, o motivo.</summary>
    public Func<ToolBank, string?>? SaveBank { get; set; }

    /// <summary>Banco ativo da fresa agora (null = não há banco de fresa).</summary>
    private ToolBank? ActiveBank => ToolBankPick.ActiveMillBank(BanksSource?.Invoke() ?? [], ActiveBankId?.Invoke());

    /// <summary>Perfil de máquina escolhido na aba Máquina (null = nenhum).</summary>
    public Func<MachineProfile?>? MachineSource { get; set; }

    private string FileBase()
    {
        string n = string.Concat(_job.Name.Where(c => char.IsLetterOrDigit(c) || c is '-' or '_' or ' ')).Trim().Replace(' ', '_');
        return n.Length > 0 ? n : "TRABALHO";
    }

    // ---------------------------------------------------------------- arquivos

    private async Task OpenDxf()
    {
        if (PickDxf is not null && await PickDxf() is { } file)
        {
            OpenDxfText(file.Name, file.Text);
        }
    }

    /// <summary>CAM-GEOM-01: "Abrir peça": STEP ou STL viram a peça 3D; DXF, o desenho.</summary>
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
        else if (file.Path is { } path)
        {
            await ImportPartStep(path);
        }
        else
        {
            Errors.Text = "• O trabalho guarda o caminho da peça: escolha um arquivo que esteja no computador.";
        }
    }

    private void OpenDxfText(string fileName, string text)
    {
        DxfImportResult r = DxfImporter.ParseInMillimeters(text);
        if (CamJobPart.CannotSwitch(_job, toStep: false) is { } why)
        {
            Errors.Text = "• " + why;
            return;
        }

        if (_job.Operations.Count > 0 && _job.Contours.Count > 0)
        {
            Errors.Text = "• O desenho já tem operações. Abra o DXF num trabalho novo (Abrir trabalho… ou reabra o programa) para não misturar contornos.";
            return;
        }

        StockSolid? before = CamJobStock.Check(_job).Solid;
        // uma fonte só (M3D): o DXF substitui a peça STEP
        _job.PartStep = null;
        ForgetPartMesh();
        _job.Contours.Clear();
        _job.Contours.AddRange(r.Contours);
        _openChains = r.OpenChains.Count;
        _job.Name = Path.GetFileNameWithoutExtension(fileName).ToUpperInvariant();
        Refresh();
        // bloco por sobra: o bruto segue o desenho novo com as mesmas sobras, e a tela avisa
        List<string> notes = [.. r.Warnings];
        if (CamJobStock.RecalculatedNotice(_job, before) is { } recalculated)
        {
            notes.Add(recalculated);
        }

        if (notes.Count > 0)
        {
            Errors.Text = string.Join("\n", notes.Select(w => "• " + w));
        }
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
        JobLoadResult loaded = CamJobJson.FromJson(text);
        if (!loaded.Ok)
        {
            Errors.Text = "• " + loaded.Error;
            return loaded.Error;
        }

        LoadJob(loaded.Job!);
        // avisos do arquivo (ex.: fixação inválida, que abre como "não definida")
        Errors.Text = string.Join("\n", loaded.Warnings.Select(w => "• " + w));
        return null;
    }

    /// <summary>
    /// CAM-ACHADOS-02: caminho do arquivo do trabalho aberto ou salvo (a casca preenche); serve para achar a peça ao lado dele quando
    /// o caminho guardado sumiu.
    /// </summary>
    public string? JobPath { get; set; }

    private string? _partFoundBeside;

    /// <summary>
    /// CAM-ACHADOS-02: o perfil da máquina mudou (escolhido ou editado): refaz o trabalho aberto na hora (nó Máquina, programa e bruto
    /// por operação), como ao reabrir.
    /// </summary>
    public void MachineChanged() => Refresh(keep: true);

    /// <summary>CAM-NOVO-01: texto do trabalho no último abrir, salvar ou novo.</summary>
    private readonly JobSavedText _saved = new();

    /// <summary>CAM-NOVO-01: o trabalho mudou desde o último abrir, salvar ou novo.</summary>
    public bool HasUnsavedChanges => Pending || _saved.IsChanged(CamJobJson.ToJson(_job));

    /// <summary>Nome do trabalho (para a pergunta ao sair do app).</summary>
    public string JobName => _job.Name;

    /// <summary>
    /// CAM-NOVO-01: antes de trocar o trabalho (Novo ou Abrir). Sem alteração, segue direto. Com alteração, pergunta Salvar, Não
    /// salvar ou Cancelar; Salvar só segue se o arquivo foi gravado. False = fica com o trabalho atual.
    /// </summary>
    public async Task<bool> ConfirmDiscardAsync(bool opening)
    {
        if (!await LeaveDraftAsync())
        {
            return false;
        }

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

    /// <summary>DESK-01: trabalho novo (vazio, como ao abrir o app). CAM-NOVO-01: com alteração não salva, pergunta antes.</summary>
    public async Task<bool> StartNewAsync()
    {
        if (!await ConfirmDiscardAsync(opening: false))
        {
            return false;
        }

        LoadBlank();
        return true;
    }

    /// <summary>CAM-GEOM-01: "Abrir desenho" do Início: o DXF num trabalho novo. False = cancelou; o trabalho aberto fica como estava.</summary>
    public async Task<bool> StartFromDrawingAsync()
    {
        if (PickDxf is null || await PickDxf() is not { } file || !await ConfirmDiscardAsync(opening: false))
        {
            return false;
        }

        LoadBlank();
        OpenDxfText(file.Name, file.Text);
        return true;
    }

    /// <summary>CAM-GEOM-01: o trabalho tem peça, desenho ou operação, ou mudou: aparece no "Abertos agora" do Início.</summary>
    public bool HasContent => _job.Contours.Count > 0 || _job.PartStep is not null || _job.Operations.Count > 0 || HasUnsavedChanges;

    /// <summary>"Abrir peça" (STEP, STL ou DXF); null = cancelou.</summary>
    public Func<Task<CamPartFile?>>? PickPart { get; set; }

    private void LoadBlank()
    {
        _validarOpen = false;
        LoadJob(new CamJob { NewOpValues = _newOpsOfPc, AsksCenter = true });
        JobPath = null;
        View3DButton.IsChecked = false;
        SetTab(1);
        Errors.Text = "• Trabalho novo. Abra a peça (STEP, STL ou DXF) ou desenhe uma forma.";
    }

    /// <summary>Troca o trabalho da tela pelo dado (abrir ou novo).</summary>
    private void LoadJob(CamJob j)
    {
        _jobId++;
        Fill(j);
        Refresh();
        _saved.Mark(CamJobJson.ToJson(_job));
        // STEP-OPS: trabalho com peça STEP abre no 3D (lê o arquivo em segundo plano; some o 3D se o arquivo não está no lugar)
        if (_job.PartStep is { FileProblem: null })
        {
            _ = LoadPartMesh(open3D: true);
        }
    }

    /// <summary>Passa tudo do trabalho dado para o da tela.</summary>
    private void Fill(CamJob j)
    {
        _job.Fixtures = j.Fixtures;
        _job.Name = j.Name;
        _job.Dialect = j.Dialect;
        _job.ProgramNumber = j.ProgramNumber;
        _job.WorkOffset = j.WorkOffset;
        _job.Zero = j.Zero;
        _job.AsksCenter = j.AsksCenter;
        _job.Centers = j.Centers;
        _job.SideZeros = j.SideZeros;
        _job.Sides = j.Sides;
        _sideNoted.Clear();
        _programTypedError = null;
        _job.Coolant = j.Coolant;
        _job.SetStock(j.Stock, j.StockShape);
        _job.Carried = j.Carried;
        // STEP do bruto: só confere se o arquivo ainda está no lugar (nunca lê ao abrir)
        _stepMesh = null;
        CamJobStock.VerifyStepFile(_job, File.Exists);
        _absoluteMode = false;
        ForgetStockMemory();
        SetLeftoverView(false);
        _job.PartHeight = j.PartHeight;
        _job.LeftoverMin = j.LeftoverMin;
        _job.RegionNames = j.RegionNames;
        _job.Material = j.Material;
        _job.NewOpValues = j.NewOpValues;
        // M3D-1: peça STEP confere se o arquivo está no lugar; a leitura vem logo depois do Refresh (STEP-OPS, em segundo plano)
        _job.PartStep = j.PartStep;
        ForgetPartMesh();
        // CAM-ACHADOS-02: se o arquivo sumiu do caminho guardado, procura um de mesmo nome ao lado do trabalho
        _partFoundBeside = CamJobPart.VerifyFile(_job, File.Exists, JobPath is { } jobPath ? Path.GetDirectoryName(jobPath) : null);
        _job.Fixture = j.Fixture;
        _job.Contours.Clear();
        _job.Contours.AddRange(j.Contours);
        _openChains = 0;
        _job.Operations.Clear();
        _job.Operations.AddRange(j.Operations);
        _job.Groups.Clear();
        _job.Groups.AddRange(j.Groups);
        ForgetDraft();
        _undo.Clear();
        ShowUndo();
        _pinnedPaths = [];
    }

    /// <summary>Fixação do Trabalho aberto: o Assist lê daqui (fonte única).</summary>
    public JobFixture? Fixture => _job.Fixture;

    /// <summary>ASSIST-FIXAR-01: a morsa escolhida no Assist entra na fixação vazia; a que o usuário já definiu fica como está.</summary>
    public void SetFixtureIfEmpty(JobFixture fixture)
    {
        if (_job.Fixture is null)
        {
            _job.Fixture = fixture;
            Refresh(keep: true);
        }
    }

    /// <summary>ASSIST-FRESA-02: material e espessura informados no Assist entram no Trabalho; o bruto já definido fica como está.</summary>
    public void FillFromPlan(string? material, double thickness)
    {
        CamJobStock.FillFromPlan(_job, material, thickness);
        Refresh(keep: true);
    }

    /// <summary>Bruto resolvido, para o Assist conferir a morsa; null = não definido ou incompleto.</summary>
    public StockSolid? StockSolidInfo => CamJobStock.Check(_job).Solid;

    /// <summary>Salva o trabalho; true = gravou (CAM-NOVO-01: aí o trabalho deixa de contar como alterado).</summary>
    private async Task<bool> SaveJob()
    {
        if (SaveJobFile is null)
        {
            return false;
        }

        if (CamFixtures.All(_job).SelectMany(CamJobInfo.SaveBlockers).ToList() is { Count: > 0 } blockers)
        {
            // o arquivo guardaria o número antigo que não aparece na tela (CAM-12): só salva com todos os campos preenchidos
            Errors.Text = "• Não foi salvo. Preencha antes:\n" + string.Join("\n", blockers.Select(b => "• " + b));
            return false;
        }

        string text = CamJobJson.ToJson(_job);
        if (!await SaveJobFile(FileBase() + ".casillas-job", text))
        {
            return false;
        }

        _saved.Mark(text);
        return true;
    }

    // ---------------------------------------------------------------- operações

    private sealed record TreeTag(string Kind, int Index);

    /// <summary>Operação escolhida na árvore; a linha de geometria (só leitura) vale pela operação dona.</summary>
    private int? SelectedOp() => Rows.SelectedItem?.Tag is TreeTag { Kind: "op" or "geo" } t ? t.Index : null;

    private int? SelectedContour() => Rows.SelectedItem?.Tag is TreeTag { Kind: "contour" } t ? t.Index : null;

    /// <summary>Botões da faixa, na ordem de <see cref="CamPalette.VisibleGroups"/> (para apagar/acender conforme a seleção).</summary>
    private readonly List<(CamPaletteItem Item, Button Button)> _paletteButtons = [];

    /// <summary>
    /// Monta a faixa a partir dos grupos do Core (grupo oculto, como o 3D, não entra): ícone de 2 cores, nome e, nos
    /// botões que ainda não existem, o selo "em breve" (apagados). Arquivo abre e salva como os botões antigos da coluna.
    /// </summary>
    private void BuildPalette()
    {
        _paletteButtons.Clear();
        _paletteButtons.AddRange(CamShell.BuildPaletteLine(Palette, CamPalette.VisibleGroups.Append(ConferirGroup).Append(AssistPaletteGroup), PaletteClick));
        BuildBankSelector();
        UpdatePalette();
    }

    /// <summary>Ação de arquivo do topo do CAM (<see cref="CamShell.BuildFileBar"/>).</summary>
    public Task RunFileAction(string action) => PaletteClick(CamPaletteItem.File(action, action, "", action, ""));

    private async Task PaletteClick(CamPaletteItem item)
    {
        if (!await LeaveDraftAsync())
        {
            return;
        }

        switch (item.Action)
        {
            case "novo-trabalho":
                await StartNewAsync();
                return;
            case CamShell.OpenPartAction:
                await OpenPart();
                return;
            case "abrir-dxf":
                await OpenDxf();
                return;
            case "abrir-trabalho":
                await OpenJob();
                return;
            case "salvar-trabalho":
                await SaveJob();
                return;
            case HolesActionId:
                _validarOpen = false;
                OpenHolePanel();
                return;
            case ValidarActionId:
                OpenValidar();
                return;
            case AssistActionId:
                OpenAssistTab(runNow: true);
                return;
            case CamSheetFile.ActionId:
                await OpenSetupSheet();
                return;
        }

        AddOperation(item);
    }

    private int PaletteTarget() =>
        CamPalette.TargetContour(_job, SelectedContour(), SelectedOp() is { } o && o < _job.Operations.Count ? _job.Operations[o].ContourIndex : null);

    /// <summary>Apaga o botão que não serve à seleção atual; a dica diz o porquê.</summary>
    private void UpdatePalette()
    {
        int target = PaletteTarget();
        foreach ((CamPaletteItem item, Button button) in _paletteButtons)
        {
            string? why = item.Id == AssistActionId ? AssistWhy() : StepReady && item.Kind is JobOpKind.Pocket or JobOpKind.Drilling or JobOpKind.Facing or JobOpKind.Contour && HasSelection
                ? StepPaletteWhy(item)
                : CamPalette.Unavailable(item, _job, target, _openChains);
            CamShell.SetPaletteState(item, button, item.Id == HolesActionId ? HolesWhy() : why);
        }
    }

    private void AddOperation(CamPaletteItem item)
    {
        Errors.Text = "";
        if (AddFromSelection(item))
        {
            return;
        }

        int contour = PaletteTarget();
        if (CamPalette.Unavailable(item, _job, contour, _openChains) is { } why)
        {
            Errors.Text = "• " + why;
            return;
        }

        // UX-04h B2: operação nova nasce com T, Ø, rotação e avanços vazios (nada copiado da anterior, nada sugerido)
        if (CamPalette.NewOperation(item, contour) is not { } spec)
        {
            return;
        }

        Snap();
        _job.Operations.Add(ToolBankPick.EmptyTool(spec));
        StartNewOps(_job.Operations.Count - 1);
        Refresh(op: _job.Operations.Count - 1);
    }

    private void SetEnabled(int index, bool enabled)
    {
        Snap();
        _job.Operations[index] = _job.Operations[index] with { Enabled = enabled };
        if (Pending)
        {
            Refresh(keep: true); // a caixa vale na hora; o painel com mudança continua aberto
            return;
        }

        Refresh(op: index);
    }

    /// <summary>Ícone da operação na árvore: o mesmo do botão da faixa que a cria (operação nova só precisa entrar em CamPalette).</summary>
    private static string OpIcon(CamOperationSpec s) => CamPalette.ItemFor(s)?.Icon ?? "operacoes";

    // CAM-VISTA3D-01: operações com o olho aceso (posição na lista). Só tela: não vai para o arquivo nem para o programa.
    private HashSet<int> _pinnedPaths = [];

    /// <summary>Guarda o estado das operações e dos grupos antes de uma alteração (para Desfazer).</summary>
    private void Snap()
    {
        _undo.Push(_job, [.. _pinnedPaths]);
        ShowUndo();
    }

    private void Undo()
    {
        if (Pending)
        {
            return;
        }

        int? keep = SelectedOp();
        List<CamOperationSpec> before = [.. _job.Operations];
        if (!_undo.Undo(_job, out HashSet<int>? pins))
        {
            return;
        }

        ShowUndo();
        _pinnedPaths = [.. pins!.Where(p => p < _job.Operations.Count)];
        Errors.Text = "";
        int? at = keep is { } k ? Math.Min(k, _job.Operations.Count - 1) : null;
        if (SameProgram(before))
        {
            RefreshGroups(at, null);
        }
        else
        {
            Refresh(op: at);
        }
    }

    // ---------------------------------------------------------------- tela

    /// <summary>Refaz a árvore, o programa e a vista. <paramref name="op"/>: operação a deixar selecionada; <paramref name="keep"/>: manter a seleção atual.</summary>
    /// <summary>Ao abrir o módulo ou mudar um banco: refaz o seletor do banco ativo, os avisos, a barra e o painel.</summary>
    public void RefreshBank()
    {
        FillBankSelector();
        ShowBuildOutput();
        CheckFresh();
        if (_validarOpen || SelectedOp() is not null)
        {
            BuildProps();
        }
    }

    /// <summary>Mensagens de andamento e de erro: vão para o console de avisos (UI-PRO-P2), com a escrita de antes.</summary>
    private AvisosConsole.MessageChannel Errors => AvisosBox.Messages;

    private void Refresh(int? op = null, bool keep = false, bool props = true, int? group = null)
    {
        int? keepGroup = keep ? SelectedGroup() : group;
        int? keepOp = keep ? SelectedOp() : op;
        int? keepContour = keep ? SelectedContour() : null;
        _busy = true;
        CamOperationGroups.AssignColors(_job); // CAM-ARVORE-01: a cor fica na operação
        try
        {
            NameBox.Text = _job.Name;
            DialectCombo.SelectedIndex = _job.Dialect == CamDialect.Siemens ? 1 : 0;
            MachineProfile? machine = MachineSource?.Invoke();
            StartChain(); // antes do programa: a sobra da fixação anterior é o bruto desta
            _build = BuildNow(machine);
            _builtWith = DataStamp.OfMachine(machine);
            // peça, bruto e fixação: o item continua selecionado depois de refazer a árvore (o editor fica aberto)
            string? keepItem = keep && Rows.SelectedItem?.Tag is TreeTag { Kind: "stock" or "part" or "fixture" or "zero" or "side" or NewOpsKind } kt ? kt.Kind : null;
            int keepSide = Rows.SelectedItem?.Tag is TreeTag { Kind: "side" } st ? st.Index : 0;
            bool keepChoice = keep && ShowsChoice;
            BuildTree(keepOp, keepContour, keepGroup);
            if (keepChoice && FirstChosen() is { } chosen)
            {
                Rows.SelectedItem = Reveal(chosen);
            }

            if (keepItem is not null)
            {
                Rows.SelectedItem = Rows.Items.FirstOrDefault(x => x.Tag is TreeTag t && t.Kind == keepItem && (t.Kind != "side" || t.Index == keepSide));
            }
        }
        finally
        {
            _busy = false;
        }

        UpdatePalette();
        if (props)
        {
            BuildProps();
        }

        _stockBusy = (_stockOn || UsesStockStart) && _job.Operations.Count > 0; // o bruto de antes não vale para o trabalho mudado (StartStock refaz)
        Errors.Text = ""; // os erros de geração ficam na barra inferior (clicáveis); aqui só os avisos ao abrir arquivo
        ShowBuildOutput();
        StartTimes();
        StartStock();
        ReadFinePart();
        ReadRegionMarks();
        RefreshAssistPanel();
        UpdateStatus();
        if (props && _tab == 0)
        {
            BuildPrep();
        }

        UpdatePreview();
        Update3D();
        if (props)
        {
            CamFrame.Show(this); // o clique dado durante o cálculo acha o campo novo
        }
    }

    /// <summary>
    /// Programa na aba Código NC, avisos, barra e Copiar. CAM-AR-01b: enquanto o bruto por operação não volta, o programa digitado
    /// não aparece nem sai (Enviar e Copiar travados).
    /// </summary>
    private List<(string? Error, string? Check)> AdaptiveDepths() =>
        [.. _job.Operations.Select((o, k) => CamJobInfo.AdaptiveDepth(k, o, ActiveBank))];

    /// <summary>CAM-ADAPT-01c: algum desbaste adaptativo com passe em Z maior que o corte da fresa: o programa não sai.</summary>
    private bool DepthBlocked => AdaptiveDepths().Any(d => d.Error is not null);

    /// <summary>BANCO-T-01: operações com ferramenta que não vem do armário: o programa não sai.</summary>
    private IReadOnlyList<(int Index, string Error)> CabinetErrors() => ToolBankPick.OutsideCabinet(_job, ActiveBank);

    private const string CabinetBlockedTitle = "Código CNC: não gerado (operação sem ferramenta do armário; veja a barra)";

    /// <summary>Título da aba Código NC sem o que a conferência acrescenta.</summary>
    private string _codeTitle = "";

    private void ShowBuildOutput()
    {
        ShowWarnings();
        if (Pending)
        {
            // programa e 3D são os de antes: nada sai até o OK ou o Cancelar
            Output.Text = "";
            ShowPendingBar();
            ProgramChanged?.Invoke();
            return;
        }

        bool deep = DepthBlocked;
        bool blocked = deep || CabinetErrors().Count > 0;
        bool gcode = !ProgramPending && !blocked && Out.Ok && Out.Program.Length > 0;
        Output.Text = gcode ? Out.Program : _chainPending ? "(calculando as fixações: o programa sai em seguida)" : FinePending ? "(lendo a peça na precisão do acabamento 3D: o programa sai em seguida)" : _startPending ? "(calculando o material: o programa sai quando o bruto por operação terminar)" : "";
        int ready = ReadyCount;
        CodeTitle.ClearValue(Avalonia.Controls.TextBlock.ForegroundProperty);
        CodeTitle.Text = _codeTitle = ProgramPending ? PendingTitle
            : deep ? "Código CNC: não gerado (passe em Z maior que o corte da fresa; veja o console)"
            : blocked ? CabinetBlockedTitle
            : gcode ? $"Código CNC ({(_job.Dialect == CamDialect.Siemens ? "Siemens" : "Fanuc")}) · gerado a partir de {ready} operaç{(ready == 1 ? "ão" : "ões")}" : "Código CNC: não gerado";
        ShowBar();
        CopyButton.IsEnabled = gcode;
        ProgramChanged?.Invoke();
    }

    /// <summary>
    /// Linha de status: operações incompletas (campo vazio, inválido ou erro ao gerar), bruto, e o Programa nº e o G5x digitados
    /// ("falta" quando vazios; nada é inventado aqui).
    /// </summary>
    private void UpdateStatus()
    {
        int incomplete = _job.Operations.Where((o, i) => o.Enabled && OpIncomplete(i)).Count();
        StatusIncomplete.Text = incomplete == 0
            ? (_job.Operations.Count == 0 ? "Nenhuma operação" : "Nenhuma operação incompleta")
            : $"⚠ {incomplete} {(incomplete == 1 ? "operação incompleta" : "operações incompletas")}";
        // UX-04f: o rodapé resume também o bruto (não definido ou incompleto: os dois travam Gerar e Enviar)
        StockCheck stock = CamJobStock.Check(_job);
        string? stockNote = stock.NotDefined ? "bruto não definido" : stock.Complete ? null : "bruto incompleto";
        if (stockNote is not null)
        {
            StatusIncomplete.Text = (incomplete == 0 ? "⚠ " : StatusIncomplete.Text + " · ") + stockNote;
        }

        // UX-04g: número e G5x vazios ou inválidos entram no resumo (travam Gerar e Enviar)
        int programProblems = CamJobProgram.Problems(_job).Count;
        if (programProblems > 0)
        {
            StatusIncomplete.Text = (incomplete == 0 && stockNote is null ? "⚠ " : StatusIncomplete.Text + " · ")
                + (programProblems == 1 ? "falta 1 dado do programa" : $"faltam {programProblems} dados do programa");
        }

        // UX-04g PR B: zero da peça vazio ou incompleto (trava Gerar e Enviar)
        int zeroProblems = CamJobZero.Problems(_job).Count;
        if (zeroProblems > 0)
        {
            StatusIncomplete.Text = (incomplete == 0 && stockNote is null && programProblems == 0 ? "⚠ " : StatusIncomplete.Text + " · ") + (CamJobZero.Problems(_job).All(CamRotaryCenter.IsProblem) ? "centro do giro pendente" : "zero da peça incompleto");
        }

        bool clean = incomplete == 0 && stockNote is null && programProblems == 0 && zeroProblems == 0;
        StatusIncomplete.Foreground = clean ? CamColors.MutedBrush : UiKit.Status("pending").Fg;
        // UX-04g: o número e o G5x digitados, ou "falta" (Siemens: só o G5x); nada inventado
        StatusFixture.Text = $"Fixação {CamFixtures.Index(_job) + 1} de {CamFixtures.Count(_job)}";
        StatusProgram.Text = CamJobProgram.StatusText(_job);
        // UX-04f PR 2: selo da Máquina (✓, ✓ com fuso não verificado, aviso de controle diferente ou sem perfil)
        MachineProfile? machine = MachineSource?.Invoke();
        (string kind, string text) = CamJobInfo.MillMachineState(machine, _job.Dialect);
        StatusMachine.Text = machine is null ? "Máquina: sem perfil (3 eixos)" : $"Máquina: {machine.Name} " + (kind != "ok" ? "⚠ " + text : text == "OK" ? "✓" : "✓ " + CamJobInfo.SpindleNotChecked);
        StatusMachine.Foreground = kind == "ok" ? CamColors.MutedBrush : UiKit.Status("pending").Fg;
        ToolTip.SetTip(StatusMachine, CamJobInfo.MachineControlWarning(machine, _job.Dialect));
    }

    /// <summary>Operação incompleta: campo vazio ou inválido que ela usa (CAM-12) ou erro ao gerar.</summary>
    private bool OpIncomplete(int i)
    {
        CamOperationSpec s = _job.Operations[i];
        return CamJobInfo.MissingFields(s).Count > 0 || CamJobInfo.InvalidFields(s).Count > 0 || (!WaitsStock(i) && i < _build.Items.Count && !_build.Items[i].Skipped && !_build.Items[i].Ok);
    }

    /// <summary>
    /// Confere se o perfil da máquina mudou depois do último programa (a aba Máquina não avisa o Trabalho). Se mudou, o programa e a
    /// vista ficam como estão, marcados "desatualizado" com o motivo; a barra ganha o item (clique refaz) e Enviar, Gerar e Copiar
    /// desligam. Devolve true se está desatualizado.
    /// </summary>
    public bool CheckFresh()
    {
        if (Pending)
        {
            ShowPendingBar();
            return true;
        }

        if (DepthBlocked)
        {
            CopyButton.IsEnabled = false;
            CodeTitle.Text = "Código CNC: não gerado (passe em Z maior que o corte da fresa; veja o console)";
            return true;
        }

        if (CabinetErrors().Count > 0)
        {
            CopyButton.IsEnabled = false;
            CodeTitle.Text = CabinetBlockedTitle;
            return true;
        }

        if (ProgramPending)
        {
            // CAM-AR-01b: programa ainda sem o material das operações anteriores: não sai
            CopyButton.IsEnabled = false;
            CodeTitle.Text = PendingTitle;
            return true;
        }

        if (DataStamp.StaleMessage(_builtWith, DataStamp.OfMachine(MachineSource?.Invoke())) is not { } stale)
        {
            return false;
        }

        bool gcode = Out.Ok && Out.Program.Length > 0;
        int ready = ReadyCount;
        var items = new List<JobBarItem> { new("pending", stale + " Clique aqui para refazer o programa.", () => Refresh(keep: true)) };
        items.AddRange(BarItems());
        Bar.Update(items, ready, gcode && ready > 0, gcode);
        CopyButton.IsEnabled = false;
        CodeTitle.Text = "Código CNC · " + stale.ToLowerInvariant() + " Não use este código: refaça pela barra.";
        CodeTitle.Foreground = UiKit.Status("pending").Fg;
        return true;
    }

    /// <summary>
    /// O que a barra mostra, tirado da lista única (CAM-AVISOS-01), uma linha por falta de verdade, com o mesmo destino do Validar. Trava
    /// só o que já travava: o que falta para gerar e o passe em Z do desbaste adaptativo maior que o corte (CAM-ADAPT-01c). A fixação não
    /// definida só avisa. CONFERIDOR-01: os outros graves aparecem, mas não impedem de enviar ao Code: simular ajuda a entender o aviso.
    /// </summary>
    private List<JobBarItem> BarItems()
    {
        var items = new List<JobBarItem>();
        List<(string? Error, string? Check)> depths = AdaptiveDepths();
        bool Deep(CamWarning w) => w is { Level: CamWarningLevel.Grave, Target: CamWarnings.StepTarget, Operation: { } op } && op < depths.Count && depths[op].Error is not null;
        foreach (CamWarning w in _warnings.Where(w => w.Level == CamWarningLevel.Missing || Deep(w)))
        {
            string text = w.Operations.Count > 0 ? $"{w.Tag} · {CamWarning.LowerFirst(w.Text)}" : w.Text;
            items.Add(new JobBarItem(w.Operations.Count > 0 ? "bad" : "pending", text, Go(w) ?? (() => { })) { Plain = true });
        }

        foreach (CamWarning w in _warnings.Where(w => w.Level == CamWarningLevel.Grave && !Deep(w)))
        {
            items.Add(new JobBarItem("bad", w.Operations.Count > 0 ? $"{w.Tag} · {CamWarning.LowerFirst(w.Text)}" : w.Text, Go(w) ?? OpenValidar, Blocking: false) { Plain = true });
        }

        if (_warnings.FirstOrDefault(w => w.Target == "fixation") is { } fixture)
        {
            items.Add(new JobBarItem("pending", fixture.Text, Go(fixture)!, Blocking: false) { Plain = true });
        }

        return items;
    }

    /// <summary>Seleciona e foca o item da árvore (as propriedades acompanham a seleção).</summary>
    private void GoToTree(Func<TreeTag, bool> match)
    {
        if (Pending && !match(PendingTag) && AskFirst(() => GoToTree(match)))
        {
            return;
        }

        if (Rows.Items.FirstOrDefault(x => x.Tag is TreeTag t && match(t)) is { } item)
        {
            for (Avalonia.StyledElement? up = item.Parent; up is TreeViewItem parent; up = up.Parent)
            {
                parent.IsExpanded = true; // dentro de grupo recolhido
            }

            if (CamTreePair.All(SetupTree).Contains(item) && !_split.IsOpen)
            {
                _split.SetOpen(true);
                ShowHeaders();
                TreeParts.UpdateLayout();
            }

            Rows.SelectedItem = item;
            item.BringIntoView();
            item.Focus(NavigationMethod.Tab);
        }
    }

    /// <summary>Alterna 2D/3D e, no 3D, simula o programa atual.</summary>
    private void Update3D()
    {
        bool on = View3DButton.IsChecked == true;
        if (!on)
        {
            CancelLimitPick();
        }

        Scene3D.IsVisible = on;
        Cube.IsVisible = on;
        Preview.IsVisible = !on;
        if (on)
        {
            PreviewHint.IsVisible = false;
        }
        else
        {
            UpdatePreview();
        }

        if (on)
        {
            Scene3D.Render(_build.Ok ? _build.Program : "", _job.Dialect == CamDialect.Siemens ? Dialect.Siemens : Dialect.Fanuc, StockForScene(), [.. _job.Contours],
                [.. _build.Items.Where(x => !x.Skipped && x.Result?.Operation is not null).Select(x => (x.Index, x.Result!.Operation!.Name))],
                _job.Operations.Select((o, k) => (o, k)).Where(x => x.o.Kind is JobOpKind.Rough3D or JobOpKind.Finish3D or JobOpKind.WrapText).Select(x => x.k).ToHashSet(),
                CamJobZero.Position(_job) ?? default);
            ShowRotaryAxis();
            ShowSelectedPath();
        }

        UpdateStockScene();
    }

    /// <summary>CAM-VISTA3D-01: no 3D, a trajetória da operação escolhida e das de olho aceso, e a face da escolhida; acerta os olhos da árvore.</summary>
    private void ShowSelectedPath()
    {
        int? selected = SelectedOp();
        foreach ((int index, Button eye) in _pathEyes)
        {
            CamShell.StylePathEye(eye, _pinnedPaths.Contains(index), selected == index);
        }

        Scene3D.SetShown(_limitPick is not null ? [] : selected is { } s ? _pinnedPaths.Append(s) : _pinnedPaths);
        if (View3DButton.IsChecked == true)
        {
            ShowPartInScene();
        }
    }

    private void TogglePath(int index)
    {
        if (!_pinnedPaths.Remove(index))
        {
            _pinnedPaths.Add(index);
        }

        ShowSelectedPath();
        UpdatePreview();
    }

    private readonly Dictionary<int, Button> _pathEyes = [];

    /// <summary>Seleciona o contorno na árvore (o clique na vista 2D); a vista e as propriedades acompanham.</summary>
    private void SelectContourInTree(int index)
    {
        if (ContourItem(index) is { } item)
        {
            Rows.SelectedItem = item;
        }
    }

    /// <summary>
    /// Estado do item "Peça pronta + bruto": sem desenho, bruto não definido ou incompleto ficam "!" com o motivo; completo, ✓ com o
    /// resumo do bruto. A altura da peça só conta quando o bruto depende dela (formato novo; o bloco absoluto não).
    /// </summary>
    private (string Kind, string Text) PartStockState()
    {
        if (!CamJobInfo.HasPart(_job))
        {
            return ("pending", "falta a peça (DXF, STEP ou forma)");
        }

        (string kind, string text) = CamJobStock.State(_job);
        return kind == "ok" ? ("ok", CamJobStock.Title(_job)) : ("pending", text);
    }

    /// <summary>Estado da operação na árvore como Pronta/Incompleta (UX-03a); a cor e o motivo vêm do Core.</summary>
    private static (string Kind, string Text) TreeState((string Kind, string Text) st) => st.Kind switch
    {
        "ok" => ("ok", "Pronta"),
        "bad" => ("bad", "Incompleta: " + (st.Text.StartsWith("erro: ", StringComparison.Ordinal) ? st.Text[6..] : st.Text)),
        _ => st,
    };

    /// <summary>Ferramentas que as operações usam (a mesma T com o mesmo Ø aparece uma vez); "?" onde o campo está vazio ou inválido.</summary>
    private IReadOnlyList<ToolLibraryRow> ToolLibraryRows() =>
        [.. _job.Operations
            .Select(o => (
                Order: CamJobInfo.Unknown(o, CamJobInfo.ToolNumberField) ? int.MaxValue : o.Tool.Number,
                T: CamJobInfo.Unknown(o, CamJobInfo.ToolNumberField) ? "T?" : "T" + o.Tool.Number.ToString(System.Globalization.CultureInfo.InvariantCulture),
                D: CamJobInfo.Unknown(o, CamJobInfo.DiameterField) ? "Ø?" : "Ø" + o.Tool.Diameter.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture),
                Name: (o.Tool.F is { } f ? $"F{f} " : "") + (o.Tool.Name ?? "")))
            .GroupBy(x => (x.T, x.D))
            .Select(g => g.First())
            .OrderBy(x => x.Order)
            .Select(x => new ToolLibraryRow(x.T, x.D, x.Name))];

    private void UpdatePreview()
    {
        List<List<Point2>> path = [];
        if (SelectedOp() is { } i && i < _build.Items.Count && _build.Items[i].Result is { Operation: { } built })
        {
            path = ToolpathView.CuttingPolylines(built);
            foreach (int p in _pinnedPaths.Where(p => p != i && p < _build.Items.Count))
            {
                if (_build.Items[p] is { Skipped: false, Result.Operation: { } pinned })
                {
                    path.AddRange(ToolpathView.CuttingPolylines(pinned));
                }
            }
        }
        else if (SelectedOp() is null)
        {
            // Nada selecionado (ou grupo "Operações"): mostra o percurso de todas as operações ligadas
            foreach (JobOpResult item in _build.Items)
            {
                if (!item.Skipped && item.Result is { Operation: { } op })
                {
                    path.AddRange(ToolpathView.CuttingPolylines(op));
                }
            }
        }

        int selected = SelectedContour() ?? (SelectedOp() is { } o && o < _job.Operations.Count ? _job.Operations[o].ContourIndex : -1);
        Preview.Set(_job.Contours, selected, path);
        PreviewHint.IsVisible = !CamJobInfo.HasPart(_job);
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
            Dictionary<int, TimeSpan?> times = await Task.Run(() => CamOpTimes.Estimate(program, ops, siemens, false));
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
