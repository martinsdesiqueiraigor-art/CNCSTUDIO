using CncStudio.App.Account;
using System.Globalization;
using CncStudio.Core.Dialects;
using Avalonia.Controls;
using Avalonia.Input;
using CncStudio.App.Dialogs;
using CncStudio.App.Settings;
using CncStudio.Core;
using CncStudio.Core.Cam;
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
    private readonly UndoStack<CamOperationSpec> _undo = new();

    public JobView()
    {
        InitializeComponent();
        Cube.Pick = view => Scene3D.Fit(view); // cubo de vistas: usa as vistas que a cena já tem
        // chips do 3D: cada mudança vai para o config do app
        Scene3D.OptionsChanged += (_, o) => SaveViewOptions?.Invoke(o.ToText());
        InitStock();
        // M3D-2: clique numa face da peça STEP no 3D
        Scene3D.SceneClicked += OnPartClicked;
        TabStrip = BuildTabs();
        BuildPalette();
        UndoButton.Click += (_, _) => Undo();
        UpButton.Click += (_, _) => MoveSelected(-1);
        DownButton.Click += (_, _) => MoveSelected(1);
        DuplicateButton.Click += (_, _) =>
        {
            if (SelectedOp() is { } i && i < _job.Operations.Count)
            {
                Snap(moves: true);
                int at = _job.DuplicateOperation(i);
                _pinnedPaths = [.. _pinnedPaths.Select(p => p > i ? p + 1 : p)];
                Refresh(op: at);
            }
        };
        RemoveButton.Click += (_, _) =>
        {
            if (SelectedOp() is { } i)
            {
                Snap(moves: true);
                _job.Operations.RemoveAt(i);
                _pinnedPaths = [.. _pinnedPaths.Where(p => p != i).Select(p => p > i ? p - 1 : p)];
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
                Refresh(keep: true);
            }
        };
        DialectCombo.SelectionChanged += (_, _) =>
        {
            if (_busy)
            {
                return;
            }

            _job.Dialect = DialectCombo.SelectedIndex == 1 ? CamDialect.Siemens : CamDialect.Fanuc;
            // trocar o controle é escolha de agora: G5x fora da lista do novo controle (ex.: G58 no Siemens) fica vazio, para escolher de novo
            if (_job.WorkOffset is { } g && CamJobProgram.WorkOffsetError(g, _job.Dialect) is not null)
            {
                _job.WorkOffset = null;
            }

            Refresh(keep: true);
        };
        ActualThemeVariantChanged += (_, _) => Refresh(keep: true, props: false);
        Tree.SelectionChanged += (_, _) =>
        {
            _holePanelOpen = false;
            if (!_busy)
            {
                _validarOpen = false; // escolher algo na árvore fecha o Validar
            }

            ShowTimes();
            UpdateStockScene();
            if (!_busy)
            {
                ShowSelectedPath();
            }

            // linha de Geometria (só leitura): a seleção volta para a operação dona
            if (!_busy && (Tree.SelectedItem as TreeViewItem)?.Tag is TreeTag { Kind: "geo" } geoTag)
            {
                Tree.SelectedItem = AllItems(Tree).FirstOrDefault(x => x.Tag is TreeTag { Kind: "op" } t && t.Index == geoTag.Index);
                return;
            }

            if (!_busy)
            {
                // Zero da fixação: o lugar dele é o cartão Zero da Preparação
                if ((Tree.SelectedItem as TreeViewItem)?.Tag is TreeTag { Kind: "zero" } && _tab != 0)
                {
                    SetTab(0);
                    PrepOrigin.BringIntoView();
                }

                BuildProps();
                UpdatePreview();
                UpdatePalette();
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
                string name = CamHandoffCode.ProgramFileName(FileBase(), _job.Dialect);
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

            if (!CheckFresh() && _build.Ok && _build.Program.Length > 0 && CopyText is not null)
            {
                await CopyText(_build.Program);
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

            if (!CheckFresh() && _build.Ok && _build.Program.Length > 0 && SaveProgram is { } save)
            {
                string program = _build.Program;
                string? saved = await save(CamHandoffCode.ProgramFileName(FileBase(), _job.Dialect), program, CamHandoff.Create(_job, program, MachineSource?.Invoke(), ActiveBank));
                if (saved is not null)
                {
                    Errors.Text = "• " + SavedNote(saved);
                }
            }
        };
        _panes = new CamPanes(Panes, TreeSplitter, PropsSplitter, () => _tab == 1);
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

    private StackPanel BuildTabs() => CamShell.BuildTabs(_tabs, SetTab);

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

    /// <summary>Contornos para o Assist por desenho, na ordem de <see cref="PlanContourMap"/>.</summary>
    public IReadOnlyList<Contour> PlanContours => [.. PlanContourMap.Select(i => _job.Contours[i])];

    /// <summary>Operações do trabalho, só para ler (o Assist vê quais T do magazine já estão ocupados; ASSIST-BANCO-01).</summary>
    public IReadOnlyList<CamOperationSpec> PlanOperations => _job.Operations;

    /// <summary>Caixa do bruto para o Assist (espessura): bloco absoluto ou bloco por sobra completo; cilindro e tubo, null.</summary>
    public JobStock? Stock => CamJobStock.BlockBox(_job);

    /// <summary>Junta operações sugeridas (pelo Assist) ao fim do Trabalho; dá para desfazer.</summary>
    public void AddOperations(IEnumerable<CamOperationSpec> operations)
    {
        List<CamOperationSpec> list = operations.ToList();
        if (list.Count == 0)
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
        if (PickDxf is null || await PickDxf() is not { } file)
        {
            return;
        }

        DxfImportResult r = DxfImporter.ParseInMillimeters(file.Text);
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
        _job.Name = Path.GetFileNameWithoutExtension(file.Name).ToUpperInvariant();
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
    /// CAM-ACHADOS-03: avisos fixos da peça no console (o canal de mensagens é limpo a cada refazer, então o que tem de ficar vai
    /// aqui): Info da peça achada ao lado do trabalho (até salvar) e Conferir da peça em STL.
    /// </summary>
    private (IReadOnlyList<string> Checks, IReadOnlyList<string> Infos) PartNotes() =>
        (_job.PartStep is { } p && CamJobPart.IsStl(p.Path) ? [CamJobPart.StlUnitNote] : [],
         _partFoundBeside is { } found && _job.PartStep?.Path == found ? [$"Peça achada ao lado do trabalho: {found}. Salve o trabalho para guardar o caminho novo."] : []);

    /// <summary>
    /// CAM-ACHADOS-02: o perfil da máquina mudou (escolhido ou editado): refaz o trabalho aberto na hora (nó Máquina, programa e bruto
    /// por operação), como ao reabrir.
    /// </summary>
    public void MachineChanged() => Refresh(keep: true);

    /// <summary>CAM-NOVO-01: texto do trabalho no último abrir, salvar ou novo.</summary>
    private readonly JobSavedText _saved = new();

    /// <summary>CAM-NOVO-01: o trabalho mudou desde o último abrir, salvar ou novo.</summary>
    public bool HasUnsavedChanges => _saved.IsChanged(CamJobJson.ToJson(_job));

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

    /// <summary>DESK-01: trabalho novo (vazio, como ao abrir o app). CAM-NOVO-01: com alteração não salva, pergunta antes.</summary>
    private async Task NewJob()
    {
        if (!await ConfirmDiscardAsync(opening: false))
        {
            return;
        }

        LoadJob(new CamJob());
        View3DButton.IsChecked = false;
        Errors.Text = "• Trabalho novo. Abra um DXF, escolha o STEP da peça (Preparação) ou desenhe uma forma.";
    }

    /// <summary>Troca o trabalho da tela pelo dado (abrir ou novo).</summary>
    private void LoadJob(CamJob j)
    {
        _jobId++;
        _job.Name = j.Name;
        _job.Dialect = j.Dialect;
        _job.ProgramNumber = j.ProgramNumber;
        _job.WorkOffset = j.WorkOffset;
        _job.Zero = j.Zero;
        _programTypedError = null;
        _job.Coolant = j.Coolant;
        _job.SetStock(j.Stock, j.StockShape);
        // STEP do bruto: só confere se o arquivo ainda está no lugar (nunca lê ao abrir)
        _stepMesh = null;
        CamJobStock.VerifyStepFile(_job, File.Exists);
        _absoluteMode = false;
        ForgetStockMemory();
        _job.PartHeight = j.PartHeight;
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
        _undo.Clear();
        _undoPins.Clear();
        _pinnedPaths = [];
        Refresh();
        _saved.Mark(CamJobJson.ToJson(_job));
        // STEP-OPS: trabalho com peça STEP abre no 3D (lê o arquivo em segundo plano; some o 3D se o arquivo não está no lugar)
        if (_job.PartStep is { FileProblem: null })
        {
            _ = LoadPartMesh(open3D: true);
        }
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

    /// <summary>Bruto resolvido, para o Assist conferir a morsa; null = não definido ou incompleto.</summary>
    public StockSolid? StockSolidInfo => CamJobStock.Check(_job).Solid;

    /// <summary>Salva o trabalho; true = gravou (CAM-NOVO-01: aí o trabalho deixa de contar como alterado).</summary>
    private async Task<bool> SaveJob()
    {
        if (SaveJobFile is null)
        {
            return false;
        }

        if (CamJobInfo.SaveBlockers(_job) is { Count: > 0 } blockers)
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

    private int? SelectedOp() => (Tree.SelectedItem as TreeViewItem)?.Tag is TreeTag { Kind: "op" } t ? t.Index : null;

    private int? SelectedContour() => (Tree.SelectedItem as TreeViewItem)?.Tag is TreeTag { Kind: "contour" } t ? t.Index : null;

    /// <summary>Botões da faixa, na ordem de <see cref="CamPalette.VisibleGroups"/> (para apagar/acender conforme a seleção).</summary>
    private readonly List<(CamPaletteItem Item, Button Button)> _paletteButtons = [];

    /// <summary>
    /// Monta a faixa grande a partir dos grupos do Core (grupo oculto, como o 3D, não entra): ícone de 2 cores, nome e, nos
    /// botões que ainda não existem, o selo "em breve" (apagados). Arquivo abre e salva como os botões antigos da coluna.
    /// </summary>
    private void BuildPalette()
    {
        _paletteButtons.Clear();
        _paletteButtons.AddRange(CamShell.BuildPalette(Palette, CamPalette.VisibleGroups.Append(ConferirGroup), PaletteClick, opsMenu: true));
        BuildBankSelector();
        UpdatePalette();
    }

    /// <summary>Ação de arquivo da faixa ("novo-trabalho", "abrir-dxf", "abrir-trabalho", "salvar-trabalho"), para a tela inicial do CAM (UI-06).</summary>
    public Task RunFileAction(string action) => PaletteClick(CamPaletteItem.File(action, action, "", action, ""));

    private async Task PaletteClick(CamPaletteItem item)
    {
        switch (item.Action)
        {
            case "novo-trabalho":
                await NewJob();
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
            string? why = StepReady && item.Kind is JobOpKind.Pocket or JobOpKind.Drilling or JobOpKind.Facing or JobOpKind.Contour && HasSelection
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
        MarkNewOps(_job.Operations.Count - 1);
        Refresh(op: _job.Operations.Count - 1);
    }

    private void MoveSelected(int delta)
    {
        if (SelectedOp() is { } i && i + delta >= 0 && i + delta < _job.Operations.Count)
        {
            Snap(moves: true);
            _job.MoveOperation(i, i + delta);
            _pinnedPaths = [.. _pinnedPaths.Select(p => p == i ? i + delta : p == i + delta ? i : p)];
            Refresh(op: i + delta);
        }
    }

    private void SetEnabled(int index, bool enabled)
    {
        Snap();
        _job.Operations[index] = _job.Operations[index] with { Enabled = enabled };
        Refresh(op: index);
    }

    /// <summary>Ícone da operação na árvore: o mesmo do botão da faixa que a cria (operação nova só precisa entrar em CamPalette).</summary>
    private static string OpIcon(CamOperationSpec s) => CamPalette.ItemFor(s)?.Icon ?? "operacoes";

    // CAM-VISTA3D-01: operações com o olho aceso (posição na lista). Só tela: não vai para o arquivo nem para o programa.
    private HashSet<int> _pinnedPaths = [];

    // um por Snap: os olhos de antes quando a alteração troca as posições; null quando elas ficam
    private readonly Stack<HashSet<int>?> _undoPins = new();

    /// <summary>Guarda o estado das operações antes de uma alteração (para Desfazer). <paramref name="moves"/>: a alteração troca as posições da lista.</summary>
    private void Snap(bool moves = false)
    {
        _undo.Push(_job.Operations);
        _undoPins.Push(moves ? _pinnedPaths : null);
        UndoButton.IsEnabled = true;
    }

    private void Undo()
    {
        IReadOnlyList<CamOperationSpec>? back = _undo.Pop();
        UndoButton.IsEnabled = _undo.CanUndo;
        if (back is null)
        {
            return;
        }

        if (_undoPins.TryPop(out HashSet<int>? pins) && pins is not null)
        {
            _pinnedPaths = pins;
        }

        _pinnedPaths = [.. _pinnedPaths.Where(p => p < back.Count)];
        int? keep = SelectedOp();
        _job.Operations.Clear();
        _job.Operations.AddRange(back);
        Errors.Text = "";
        Refresh(op: keep is { } k ? Math.Min(k, _job.Operations.Count - 1) : null);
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

    // Avisos do programa e de T em conflito com o banco ativo (UX-04h B2: só avisa; o trabalho usa a cópia dele)
    private void ShowWarnings()
    {
        ToolBank? bank = ActiveBank;
        IEnumerable<string> conflicts = _job.Operations.Where(o => o.Enabled).Select(o => ToolBankPick.Conflict(o, bank)).OfType<string>();
        // CAM-AR-01b: avisos de "começar no material" vão como Conferir
        IEnumerable<string> start = _build.Warnings.Where(IsStartNote);
        string stockCheck = UsesStockStart
            ? "Bruto por operação: simulação é verificação, nunca garantia (resolução da grade). Operações em \"começar no material\" e o desbaste de resto usam este bruto no G-code."
            : StockStepsCheck;
        IEnumerable<string> checks = _stockOn && _job.Operations.Count > 0 ? [.. conflicts, stockCheck, .. CompareChecks()] : conflicts;
        // CAM-ADAPT-01c: passe em Z × comprimento de corte da fresa no banco (erro trava o programa; sem o dado, Conferir)
        List<(string? Error, string? Check)> depth = AdaptiveDepths();
        // CAM-RESTO-01: o resumo do resto só informa
        static bool IsRestInfo(string w) => w.StartsWith("Desbaste de resto: resto em ", StringComparison.Ordinal);
        (IReadOnlyList<string> partChecks, IReadOnlyList<string> partInfos) = PartNotes();
        AvisosBox.SetWarnings(_build.Warnings.Where(w => !IsStartNote(w) && !IsRestInfo(w)),
            [.. partChecks, .. checks, .. start, .. depth.Select(d => d.Check).OfType<string>()],
            [.. partInfos, .. _build.Warnings.Where(IsRestInfo)]);
        // CAM-RAPIDO-01: rápido (G0) no material que as operações anteriores deixaram (Erro, sem travar, como o gouge)
        IReadOnlyList<string> rapids = _stockOn && !_stockBusy && _stockTimeline is { } tl ? tl.RapidNotes : [];
        AvisosBox.SetDerivedErrors([.. CompareErrors(), .. rapids, .. depth.Select(d => d.Error).OfType<string>()]);
    }

    private void Refresh(int? op = null, bool keep = false, bool props = true)
    {
        int? keepOp = keep ? SelectedOp() : op;
        int? keepContour = keep ? SelectedContour() : null;
        _busy = true;
        try
        {
            NameBox.Text = _job.Name;
            DialectCombo.SelectedIndex = _job.Dialect == CamDialect.Siemens ? 1 : 0;
            MachineProfile? machine = MachineSource?.Invoke();
            _build = BuildNow(machine);
            _builtWith = DataStamp.OfMachine(machine);
            // peça, bruto e fixação: o item continua selecionado depois de refazer a árvore (o editor fica aberto)
            string? keepItem = keep && (Tree.SelectedItem as TreeViewItem)?.Tag is TreeTag { Kind: "stock" or "part" or "fixture" or "zero" } kt ? kt.Kind : null;
            BuildTree(keepOp, keepContour);
            if (keepItem is not null)
            {
                Tree.SelectedItem = AllItems(Tree).FirstOrDefault(x => x.Tag is TreeTag t && t.Kind == keepItem);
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

        Errors.Text = ""; // os erros de geração ficam na barra inferior (clicáveis); aqui só os avisos ao abrir arquivo
        ShowBuildOutput();
        StartTimes();
        StartStock();
        UpdateStatus();
        if (props && _tab == 0)
        {
            BuildPrep();
        }

        UpdatePreview();
        Update3D();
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

    private IEnumerable<JobBarItem> CabinetItems() => CabinetErrors().Select(e => new JobBarItem("pending", e.Error, () =>
    {
        SetTab(1);
        GoToTree(t => t.Kind == "op" && t.Index == e.Index);
    }));

    private void ShowBuildOutput()
    {
        ShowWarnings();
        bool deep = DepthBlocked;
        bool blocked = deep || CabinetErrors().Count > 0;
        bool gcode = !_startPending && !blocked && _build.Ok && _build.Program.Length > 0;
        Output.Text = gcode ? _build.Program : _startPending ? "(calculando o material: o programa sai quando o bruto por operação terminar)" : "";
        int ready = _build.Items.Count(x => !x.Skipped && x.Ok);
        CodeTitle.ClearValue(Avalonia.Controls.TextBlock.ForegroundProperty);
        CodeTitle.Text = _startPending ? StartPendingTitle
            : deep ? "Código CNC: não gerado (passe em Z maior que o corte da fresa; veja o console)"
            : blocked ? CabinetBlockedTitle
            : gcode ? $"Código CNC ({(_job.Dialect == CamDialect.Siemens ? "Siemens" : "Fanuc")}) · gerado a partir de {ready} operaç{(ready == 1 ? "ão" : "ões")}" : "Código CNC: não gerado";
        // CAM-ADAPT-01c (achado no .exe): o erro de passe em Z também tira o "Pronto para gerar" da barra
        List<JobBarItem> items = [.. AdaptiveDepths().Select(d => d.Error).OfType<string>().Select(e => new JobBarItem("bad", e, () => { })), .. CabinetItems(), .. PendingItems()];
        Bar.Update(items, ready, gcode && ready > 0, gcode);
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
            StatusIncomplete.Text = (incomplete == 0 && stockNote is null && programProblems == 0 ? "⚠ " : StatusIncomplete.Text + " · ") + "zero da peça incompleto";
        }

        bool clean = incomplete == 0 && stockNote is null && programProblems == 0 && zeroProblems == 0;
        StatusIncomplete.Foreground = clean ? CamColors.MutedBrush : UiKit.Status("pending").Fg;
        // UX-04g: o número e o G5x digitados, ou "falta" (Siemens: só o G5x); nada inventado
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
        return CamJobInfo.MissingFields(s).Count > 0 || CamJobInfo.InvalidFields(s).Count > 0 || (i < _build.Items.Count && !_build.Items[i].Skipped && !_build.Items[i].Ok);
    }

    /// <summary>
    /// Confere se o perfil da máquina mudou depois do último programa (a aba Máquina não avisa o Trabalho). Se mudou, o programa e a
    /// vista ficam como estão, marcados "desatualizado" com o motivo; a barra ganha o item (clique refaz) e Enviar, Gerar e Copiar
    /// desligam. Devolve true se está desatualizado.
    /// </summary>
    public bool CheckFresh()
    {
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

        if (_startPending)
        {
            // CAM-AR-01b: programa ainda sem o material das operações anteriores: não sai
            CopyButton.IsEnabled = false;
            CodeTitle.Text = StartPendingTitle;
            return true;
        }

        if (DataStamp.StaleMessage(_builtWith, DataStamp.OfMachine(MachineSource?.Invoke())) is not { } stale)
        {
            return false;
        }

        bool gcode = _build.Ok && _build.Program.Length > 0;
        int ready = _build.Items.Count(x => !x.Skipped && x.Ok);
        var items = new List<JobBarItem> { new("pending", stale + " Clique aqui para refazer o programa.", () => Refresh(keep: true)) };
        items.AddRange(PendingItems());
        Bar.Update(items, ready, gcode && ready > 0, gcode);
        CopyButton.IsEnabled = false;
        CodeTitle.Text = "Código CNC · " + stale.ToLowerInvariant() + " Não use este código: refaça pela barra.";
        CodeTitle.Foreground = UiKit.Status("pending").Fg;
        return true;
    }

    /// <summary>
    /// Pendências do Core (<see cref="CamJobInfo.Pending"/>, mesmo texto e mesma ordem) com o lugar aonde cada uma leva. Erro de operação
    /// é "inválido" (vermelho); o resto é "pendente" (âmbar).
    /// </summary>
    private List<JobBarItem> PendingItems()
    {
        double? maxRpm = MachineSource?.Invoke()?.MaxSpindleRpm;
        IReadOnlyList<string> texts = CamJobInfo.Pending(_job, _build, maxRpm);
        var targets = new List<(string Kind, Action Go)>();
        if (_job.Contours.Count == 0)
        {
            // leva ao item Peça: lá dá para desenhar uma forma; o "Abrir DXF…" fica logo acima da árvore
            targets.Add(("pending", () =>
            {
                SetTab(1);
                GoToTree(t => t.Kind == "part");
            }));
        }

        if (!CamJobStock.Check(_job).Complete)
        {
            // bruto não definido ou incompleto (os dois travam): leva ao cartão Bruto da Preparação
            targets.Add(("pending", () =>
            {
                GoToTree(t => t.Kind == "part");
                SetTab(0);
                PrepStock.BringIntoView();
            }));
        }

        if (_job.Fixture is null)
        {
            // leva ao item da árvore e ao campo do tipo, nas propriedades
            targets.Add(("pending", () =>
            {
                GoToTree(t => t.Kind == "fixture");
                SetTab(0);
                _prepFixtureKind?.Focus(NavigationMethod.Tab);
            }));
        }

        foreach (string _ in CamJobProgram.Problems(_job))
        {
            // número ou G5x: leva ao cartão Fixação da Preparação, onde ficam os dois campos
            targets.Add(("pending", () =>
            {
                GoToTree(t => t.Kind == "fixture");
                SetTab(0);
                PrepFixture.BringIntoView();
            }));
        }

        foreach (string _ in CamJobZero.Problems(_job))
        {
            // UX-04g PR B: zero da peça leva ao cartão Zero da Preparação
            targets.Add(("pending", () =>
            {
                GoToTree(t => t.Kind == "zero");
                SetTab(0);
                PrepOrigin.BringIntoView();
            }));
        }

        if (_job.Operations.Count == 0)
        {
            targets.Add(("pending", () =>
            {
                SetTab(1);
                _paletteButtons.FirstOrDefault(b => b.Button.IsEnabled && b.Item.Kind is not null).Button?.Focus(NavigationMethod.Tab);
            }));
        }

        for (int i = 0; i < _build.Items.Count; i++)
        {
            int index = i;
            if (!_build.Items[i].Ok)
            {
                targets.Add(("bad", () =>
                {
                    SetTab(1);
                    GoToTree(t => t.Kind == "op" && t.Index == index);
                    FocusMissingField(index);
                }));
            }
        }

        foreach (int index in CamJobInfo.OverSpindle(_job, maxRpm))
        {
            targets.Add(("pending", () =>
            {
                SetTab(1);
                GoToTree(t => t.Kind == "op" && t.Index == index);
                if (_fieldBoxes.TryGetValue("Rotação", out (string Tab, TextBox Box) rpm))
                {
                    FocusField(rpm.Tab, rpm.Box);
                }
            }));
        }

        // Se um dia o Core mudar a lista sem a tela acompanhar, os itens continuam aparecendo (sem atalho).
        // O Core diz o que trava: a fixação não definida só avisa (os botões continuam ligados).
        return texts.Select((text, k) => k < targets.Count && texts.Count == targets.Count
            ? new JobBarItem(targets[k].Kind, text, targets[k].Go, CamJobInfo.Blocks(text))
            : new JobBarItem("pending", text, () => { }, CamJobInfo.Blocks(text))).ToList();
    }

    private static IEnumerable<TreeViewItem> AllItems(ItemsControl parent) => parent.Items.OfType<TreeViewItem>().SelectMany(x => AllItems(x).Prepend(x));

    /// <summary>Seleciona e foca o item da árvore (as propriedades acompanham a seleção).</summary>
    private void GoToTree(Func<TreeTag, bool> match)
    {
        if (AllItems(Tree).FirstOrDefault(x => x.Tag is TreeTag t && match(t)) is { } item)
        {
            Tree.SelectedItem = item;
            item.BringIntoView();
            item.Focus(NavigationMethod.Tab);
        }
    }

    /// <summary>Alterna 2D/3D e, no 3D, simula o programa atual.</summary>
    private void Update3D()
    {
        bool on = View3DButton.IsChecked == true;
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

        Scene3D.SetShown(selected is { } s ? _pinnedPaths.Append(s) : _pinnedPaths);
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
        foreach (TreeViewItem group in Tree.Items.OfType<TreeViewItem>())
        {
            foreach (TreeViewItem item in group.Items.OfType<TreeViewItem>())
            {
                if (item.Tag is TreeTag { Kind: "contour" } t && t.Index == index)
                {
                    Tree.SelectedItem = item;
                    return;
                }
            }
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

    private void BuildTree(int? selectOp, int? selectContour)
    {
        _timeLabels.Clear();
        _pathEyes.Clear();
        _stockChips.Clear();
        _hoverGeometry = null; // as linhas antigas somem: o mouse não está mais sobre nenhuma
        Tree.Items.Clear();
        TreeViewItem? select = null;
        TreeViewItem Node(string text, object? tag = null, string? icon = null) =>
            UiKit.StateItem(TreeRow(text, null, icon is null ? null : UiKit.Icon(icon, CamColors.Muted, 15)), tag);

        TreeViewItem NodeState(string text, (string Kind, string Text) st, string icon, TreeTag? tag = null) =>
            UiKit.StateItem(TreeRow(text, st, UiKit.Icon(icon, CamColors.Muted, 15)), tag);

        MachineProfile? machine = MachineSource?.Invoke();
        Tree.Items.Add(NodeState(CamJobInfo.MillMachineTitle(machine), CamJobInfo.MillMachineState(machine, _job.Dialect), "ferramenta"));
        // material ainda não existe no CAM: aparece apagado, sem valor suposto
        TreeViewItem material = Node("Material: não definido", null, "material");
        material.Opacity = 0.6;
        ToolTip.SetTip(material, "Em breve: o material entra numa próxima etapa.");
        Tree.Items.Add(material);
        // UX-04f: um item só para a peça pronta e o bruto, com selo e motivo; os contornos continuam dentro dele
        (string Kind, string Text) partState = PartStockState();
        TreeViewItem part = UiKit.StateItem(TreeRow("Peça pronta + bruto", partState,
            CamShell.Badge(partState.Kind == "ok" ? "✓" : "!", partState.Kind), null, CamJobStock.Title(_job) + "\n" + partState.Text), new TreeTag("part", 0));
        for (int i = 0; i < _job.Contours.Count; i++)
        {
            TreeViewItem c = Node(CamJobInfo.ContourTitle(_job.Contours[i], i), new TreeTag("contour", i), "contorno");
            part.Items.Add(c);
            if (selectContour == i)
            {
                select = c;
            }
        }

        part.IsExpanded = _job.Contours.Count <= 4;
        Tree.Items.Add(part);
        TreeViewItem tools = Node("Ferramentas", null, "ferramentas");
        foreach (string line in CamJobInfo.ToolLines(_job))
        {
            tools.Items.Add(Node(line));
        }

        tools.IsExpanded = false;
        Tree.Items.Add(tools);

        // Fixação 1: o trabalho tem uma fixação e um zero só (Core); dentro, o zero e as operações
        string fixtureName = _job.Fixture is { } fx ? JobFixture.NameOf(fx.Kind) ?? fx.Kind : "não definida";
        // UX-04g: número ou G5x vazio/inválido deixa o selo da fixação pendente, com o motivo
        // UX-04g PR B: o zero da peça incompleto também deixa a fixação pendente
        IReadOnlyList<string> zeroProblems = CamJobZero.Problems(_job);
        IReadOnlyList<string> programProblems = [.. CamJobProgram.Problems(_job), .. zeroProblems];
        (string Kind, string Text) setupState = programProblems.Count > 0 ? ("pending", string.Join(" · ", programProblems)) : CamJobInfo.FixtureState(_job.Fixture);
        // selo em círculo como o item Peça pronta: "!" quando pendente (falta número, G5x ou a fixação); senão o ícone da fixação
        string setupTitle = $"Fixação 1 · {CamJobInfo.WorkOffsetName(_job)} · {fixtureName}";
        TreeViewItem setup = setupState.Kind == "pending"
            ? UiKit.StateItem(TreeRow(setupTitle, setupState, CamShell.Badge("!", "pending"), null, setupTitle + "\n" + setupState.Text), new TreeTag("fixture", 0))
            : NodeState(setupTitle, setupState, "fixacao", new TreeTag("fixture", 0));
        string zeroTitle = "Zero: " + CamJobInfo.OriginTitle(_job);
        (string Kind, string Text) zeroState = zeroProblems.Count > 0 ? ("pending", string.Join(" · ", zeroProblems)) : CamJobInfo.OriginState();
        setup.Items.Add(zeroProblems.Count > 0
            ? UiKit.StateItem(TreeRow(zeroTitle, zeroState, CamShell.Badge("!", "pending"), null, zeroTitle + "\n" + zeroState.Text), new TreeTag("zero", 0))
            : NodeState(zeroTitle, zeroState, "zero", new TreeTag("zero", 0)));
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
        Library.Update(ToolLibraryRows());
        if (select is not null)
        {
            Tree.SelectedItem = select;
        }
    }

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

    /// <summary>
    /// Linha da operação: caixa (no programa ou fora), selo ✓ (pronta) ou ! (incompleta: campo vazio ou inválido, ou erro ao gerar),
    /// ícone, título e olho (só mostra ou esconde a trajetória, CAM-VISTA3D-01). O motivo fica na dica.
    /// </summary>
    private TreeViewItem OpNode(int i, MachineProfile? machine)
    {
        int index = i;
        CamOperationSpec spec = _job.Operations[i];
        (string Kind, string Text) st = TreeState(CamJobInfo.OpState(i < _build.Items.Count ? _build.Items[i] : null, spec, machine?.MaxSpindleRpm));
        bool incomplete = OpIncomplete(i);
        (string mark, string kind) = !spec.Enabled ? ("–", "neutral") : incomplete ? ("!", "pending") : st.Kind == "ok" ? ("✓", "ok") : ("!", "pending");
        Border badge = CamShell.Badge(mark, kind);
        Button eye = CamShell.PathEye(_pinnedPaths.Contains(i), SelectedOp() == i, () => TogglePath(index));
        _pathEyes[i] = eye;
        var lead = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 6 };
        lead.Children.Add(CamShell.ProgramCheck(spec.Enabled, on =>
        {
            if (!_busy)
            {
                SetEnabled(index, on);
            }
        }));
        lead.Children.Add(badge);
        lead.Children.Add(UiKit.Icon(OpIcon(spec), CamColors.Muted, 15));
        string tip = CamJobInfo.OpTitle(i, spec) + "\n" + (incomplete && st.Kind == "ok" ? "Incompleta: falta preencher campo" : st.Text);
        if (OpOrigin.Describe(spec.Origin) is { } origin)
        {
            tip += "\n" + origin.Text;
        }

        Grid row = TreeRow(CamJobInfo.OpTitle(i, spec), ("neutral", " "), lead, eye, tip);
        KeepTimeLabel(i, row);
        AddStockChip(i, row);
        row.Opacity = spec.Enabled ? 1 : 0.55;
        TreeViewItem opItem = UiKit.StateItem(row, new TreeTag("op", i));
        if (GeometryNode(i, spec) is { } geometry)
        {
            opItem.Items.Add(geometry);
        }

        return opItem;
    }

    /// <summary>Linha da árvore em 240 px (comum com o torno: <see cref="CamShell.TreeRow"/>).</summary>
    private static Grid TreeRow(string title, (string Kind, string Text)? state, Control? lead, Control? right = null, string? tip = null) =>
        CamShell.TreeRow(title, state, lead, right, tip);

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
            items.Add(new CamTimelineItem(i, CamJobInfo.OpTitle(i, _job.Operations[i]), kind, known ? t : null));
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
