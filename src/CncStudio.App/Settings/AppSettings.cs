using System.Text.Json;
using System.Text.Json.Nodes;
using CncStudio.Core.Cam;
using CncStudio.Core.Execution;
using CncStudio.Core.Files;
using System.Text.Json.Serialization;
using CncStudio.Core.Geometry;
using CncStudio.Core.Setup;
using CncStudio.Core.Simulation;

namespace CncStudio.App.Settings;

/// <summary>Uma ferramenta cadastrada.</summary>
public sealed class QuoteDefaults
{
    public int Quantity { get; set; } = 1;
    public double MachineRatePerHour { get; set; }
    public double SetupHours { get; set; }
    public double ToolChangeSeconds { get; set; } = 6;
    public double LoadUnloadSeconds { get; set; } = 30;
    public double SafetyPercent { get; set; } = 10;
    public double MaterialPerPart { get; set; }
    public double ToolWearPerPart { get; set; }
    public double MarginPercent { get; set; } = 20;
    public double TaxPercent { get; set; }

    /// <summary>Nome e contato de quem vende, para o cabeçalho da proposta.</summary>
    public string Company { get; set; } = "";
}

public sealed class ToolEntry
{
    public int Number { get; set; }
    public double Diameter { get; set; } = 10;
    public string Description { get; set; } = "";

    /// <summary>Tipo da ferramenta de torno (nome de <see cref="ToolKind"/>); vazio = padrão (desbaste externo).</summary>
    public string Kind { get; set; } = "";

    /// <summary>Largura do inserto do bedame (mm).</summary>
    public double InsertWidth { get; set; } = SetupTool.DefaultInsertWidth;

    /// <summary>Dados de corte guardados pelo Casillas CAM (0 = não informado): rotação (rpm) e avanços (mm/min).</summary>
    public double SpindleRpm { get; set; }

    public double FeedXY { get; set; }

    public double FeedZ { get; set; }
}

/// <summary>
/// Bruto informado para um programa, no formato antigo (antes do setup). Só é lido para migrar:
/// ao carregar, cada um vira o bruto do setup do programa.
/// </summary>
public sealed class StockEntry
{
    public string Key { get; set; } = "";
    public string Machine { get; set; } = "Mill";
    public double MinX { get; set; }
    public double MaxX { get; set; }
    public double MinY { get; set; }
    public double MaxY { get; set; }
    public double MinZ { get; set; }
    public double MaxZ { get; set; }
}

/// <summary>Setup de um programa (guardado pelo caminho do arquivo), no JSON do modelo do Core.</summary>
public sealed class SetupEntry
{
    public string Key { get; set; } = "";
    public string Json { get; set; } = "";
}

/// <summary>Um zero de peça (G54–G59).</summary>
public sealed class WorkOffsetEntry
{
    public int Code { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public double Z { get; set; }
}

/// <summary>
/// Configurações do programa, salvas em JSON na pasta do usuário
/// (%APPDATA%\CncStudio\config.json no Windows).
/// </summary>
/// <summary>DESK-DNC-01: uma transmissão (enviado, recebido ou parado) para a lista da aba Máquina.</summary>
public sealed class DncLogEntry
{
    public DateTime When { get; set; }
    /// <summary>"enviado", "recebido" ou "parado".</summary>
    public string Kind { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>Ex.: "202 linhas" ou "linha 90 de 202".</summary>
    public string Detail { get; set; } = "";
}

public sealed class AppSettings
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    /// <summary>Diâmetro usado para ferramentas que não estão na tabela.</summary>
    public double DefaultToolDiameter { get; set; } = 10;

    /// <summary>
    /// Tabela antiga de ferramentas (antes do banco, UX-04h). Ninguém mais grava nela: vale o banco (o Trabalho do torno parou de
    /// gravar no D1). Fica no config.json para as migrações únicas e para o Assist ler, até o D2.
    /// </summary>
    public List<ToolEntry> Tools { get; set; } = [];

    /// <summary>A tabela antiga já virou banco: nunca migra de novo, nem se o usuário apagar todos os bancos.</summary>
    public bool ToolBanksMigrated { get; set; }

    /// <summary>O que não entrou na migração, mostrado na tela do banco até o usuário dispensar.</summary>
    public List<string> ToolBankNotes { get; set; } = [];

    /// <summary>
    /// Banco ativo do Trabalho fresa (UX-04h B2): id do banco que vale para escolher a ferramenta na operação. Fica só no App,
    /// nunca no .casillas-job. Null ou banco que sumiu = o mesmo do simulador (<see cref="ToolBankPick.ActiveMillBank"/>).
    /// </summary>
    public string? ActiveMillBankId { get; set; }

    /// <summary>
    /// Banco ativo do torno (UX-04h D1): vale para a escolha no Trabalho do torno e para o Ø, o desenho e a folha de setup do Code.
    /// Fica só no App. Null ou banco que sumiu = o principal do torno (<see cref="ToolBankPick.ActiveLatheBank"/>), igual a antes.
    /// </summary>
    public string? ActiveLatheBankId { get; set; }

    /// <summary>As ferramentas de torno da tabela antiga já foram ao banco de torno (D1, marca própria): não migra de novo.</summary>
    public bool LatheToolsMigrated { get; set; }

    /// <summary>UI-C2: painel do comando do Code aberto (true) ou recolhido.</summary>
    public bool CodePanelOpen { get; set; } = true;

    /// <summary>CODE-TELA-01: lugar (no gráfico) e tamanho (1 = de fábrica) do painel Posição. Ausente = de fábrica.</summary>
    public double? CodePanelX { get; set; }

    public double? CodePanelY { get; set; }

    public double? CodePanelScale { get; set; }

    /// <summary>DESK-TEMA-01: modo da tela do Code ("Split" = Dividida, "Edit" = Editar, "Sim" = Simular). Ausente = Dividida.</summary>
    public string? CodeLayout { get; set; }

    /// <summary>DESK-FAIXA-01 S3: janela ao fechar (tamanho, posição e maximizada). Ausente = 1280×800 no centro, como antes.</summary>
    public double? WindowWidth { get; set; }

    public double? WindowHeight { get; set; }

    public int? WindowX { get; set; }

    public int? WindowY { get; set; }

    public bool? WindowMaximized { get; set; }

    /// <summary>DESK-FAIXA-01 S3: parte da largura que o editor ocupa (0,15 a 0,85) na Dividida e na Simular. Ausente = 2/5 e 1/4.</summary>
    public double? EditorShareSplit { get; set; }

    public double? EditorShareSim { get; set; }

    /// <summary>DESK-FAIXA-01 S3: gráfico ao fechar: "2D", "2D3D" ou "3D", e a vista "Iso", "Top", "Front" ou "Side". Ausente = como antes.</summary>
    public string? GraphMode { get; set; }

    public string? GraphView { get; set; }

    /// <summary>DESK-FAIXA-01 S3: lista de erros e avisos aberta. Ausente = fechada.</summary>
    public bool? DiagnosticsOpen { get; set; }

    /// <summary>SETUP-DESK-01 S4: porta-ferramenta da última fresa salva no Setup (Ø e comprimento); a fresa nova começa com ele (como no web).</summary>
    public double? LastHolderDiameter { get; set; }

    /// <summary>DESK-SIM-01: velocidade do play em vezes o tempo da máquina (1, 2, 5, 10, 20, 50, 100). Ausente = 10×.</summary>
    public int? SimSpeed { get; set; }

    /// <summary>DESK-CICLOS-01: últimos valores de cada ciclo da gaveta ("G71" → campo → texto). Ausente = nada guardado.</summary>
    public Dictionary<string, Dictionary<string, string>>? CycleValues { get; set; }

    public double? LastHolderLength { get; set; }

    /// <summary>DESK-DNC-01: perfis das máquinas no mesmo JSON do web (DncProfileJson). Ausente = nenhum perfil.</summary>
    public string? DncProfiles { get; set; }

    /// <summary>DESK-DNC-01: perfil escolhido (posição na lista) e a última porta usada (ex.: COM3).</summary>
    public int? DncSelected { get; set; }

    public string? DncPort { get; set; }

    /// <summary>DESK-DNC-01: últimas transmissões (a mais nova primeiro, até 8).</summary>
    public List<DncLogEntry>? DncLog { get; set; }

    /// <summary>Bancos carregados da pasta (fora do config.json). O simulador lê daqui.</summary>
    [JsonIgnore]
    public IReadOnlyList<ToolBank> Banks { get; set; } = [];

    public static string ToolBankFolderPath =>
        Path.Combine(Folder, "ferramentas");

    /// <summary>A tabela antiga no formato da migração do Core (sem mudá-la).</summary>
    public List<LegacyToolRow> LegacyToolRows() =>
        [.. Tools.Select(t => new LegacyToolRow(t.Number, t.Diameter, t.Description ?? "", t.Kind ?? "", t.InsertWidth, t.SpindleRpm, t.FeedXY, t.FeedZ))];

    /// <summary>Biblioteca do Casillas Assist (JSON versionado); vazio = itens iniciais.</summary>
    public string AssistLibraryJson { get; set; } = "";

    /// <summary>Últimos valores usados no orçamento do Assist (só os números do usuário).</summary>
    public QuoteDefaults Quote { get; set; } = new();

    /// <summary>Perfis de máquina 4/5 eixos do Casillas CAM (descritos pelo programador).</summary>
    public List<CncStudio.Core.Cam.MachineProfile> MachineProfiles { get; set; } = [];

    /// <summary>Nome do perfil de máquina em uso (vazio = nenhum).</summary>
    public string ActiveMachineProfile { get; set; } = "";

    public List<WorkOffsetEntry> WorkOffsets { get; set; } =
        Enumerable.Range(54, 6).Select(code => new WorkOffsetEntry { Code = code }).ToList();

    /// <summary>Fanuc: "X10" = 0,010 mm (true) ou 10 mm (false).</summary>
    public bool FanucIntegersAsThousandths { get; set; }

    public double EditorFontSize { get; set; } = 14;

    /// <summary>Largura da árvore do Trabalho fresa arrastada pela divisória (0 = padrão de 240 px). Preferência local, fora do trabalho.</summary>
    public double CamTreeWidth { get; set; }

    /// <summary>Largura do painel de propriedades do Trabalho fresa (0 = padrão de 290 px).</summary>
    public double CamPropsWidth { get; set; }

    /// <summary>CAM-TELA-01: fração da altura da árvore da fresa para a parte de cima, peça e fixação (0 = padrão). Preferência local, fora do trabalho.</summary>
    public double CamTreeTopShare { get; set; }

    /// <summary>CAM-TELA-01: parte de cima da árvore da fresa aberta.</summary>
    public bool CamTreeTopOpen { get; set; } = true;

    /// <summary>Chips do 3D do Trabalho fresa (texto de CamViewOptions; vazio = padrões). Preferência local, fora do trabalho.</summary>
    public string CamView3D { get; set; } = "";

    /// <summary>CAM-TORNO-PADRAO-01: botões do Perfil e do 3D do Trabalho torno (texto de LatheViewOptions; vazio = padrões). Preferência local.</summary>
    public string CamLatheView { get; set; } = "";

    /// <summary>Bruto por operação no Trabalho fresa (CAM-STOCK-02): calcula e mostra o bruto depois de cada operação. Preferência local, fora do trabalho.</summary>
    public bool CamStockSteps { get; set; } = true;

    /// <summary>CODE-CAM-01b: última pasta onde o CAM salvou um programa (null = nenhuma ainda).</summary>
    public string? CamProgramFolder { get; set; }

    /// <summary>CAM-STOCK-03b: comparar o bruto de cada operação com a peça STEP (gouge e sobra); só da tela, nunca do trabalho.</summary>
    public bool CamStockCompare { get; set; } = true;

    /// <summary>CAM-AR-01b: operações novas nascem com "Topo a partir de: Material". Preferência local; nasce desligada.</summary>
    public bool CamNewOpsFromStock { get; set; }

    /// <summary>CAM-OK-01: valores iniciais das operações novas da fresa, para trabalhos novos. Preferência local; nasce vazia.</summary>
    public string CamNewOpValues { get; set; } = "";

    /// <summary>Tema da interface: "Dark" ou "Light".</summary>
    public string Theme { get; set; } = "Dark";

    /// <summary>Tema opcional CMYK (ciano de destaque, fundo azul-petróleo); vale só no tema escuro.</summary>
    public bool Cmyk { get; set; }

    /// <summary>Arquivos abertos recentemente (o mais recente primeiro).</summary>
    public List<string> RecentFiles { get; set; } = [];

    /// <summary>Formato antigo dos brutos por programa: lido só para migrar (nunca mais gravado).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<StockEntry>? Stocks { get; set; }

    /// <summary>Setups por programa (os mais recentes no fim). Fonte única do bruto de cada programa.</summary>
    public List<SetupEntry> Setups { get; set; } = [];

    /// <summary>
    /// Cópia do setup com as ferramentas de torno do banco (tipo escolhido lá). Quem já está cadastrado no próprio setup do
    /// programa vale mais que o banco.
    /// </summary>
    /// <param name="setup">Setup do programa.</param>
    /// <param name="programText">SIM-TORNO-01: T que o cabeçalho deste programa descreve não é preenchido pelo banco (o T não identifica a ferramenta).</param>
    public MachiningSetup WithToolKinds(MachiningSetup setup, string programText = "")
    {
        MachiningSetup copy = setup.Clone();
        IReadOnlySet<int> declared = ProgramTools.Declared(programText);
        foreach (SetupTool tool in ToolBankLookup.LatheSetupTools(Banks, ActiveLatheBankId))
        {
            if (!declared.Contains(tool.Number) && copy.ToolOf(tool.Number) is null && copy.Tools.Count < MachiningSetup.MaxTools)
            {
                copy.Tools.Add(tool);
            }
        }

        return copy;
    }

    /// <summary>Setup do programa (o padrão, sem bruto informado, se não houver um salvo).</summary>
    public MachiningSetup SetupFor(string key)
    {
        SetupEntry? e = Setups.LastOrDefault(s => string.Equals(s.Key, key, StringComparison.OrdinalIgnoreCase));
        return SetupJson.LoadOrDefault(e?.Json, key).Setup;
    }

    /// <summary>Guarda o setup do programa (um setup vazio apaga o registro). Mantém os 100 mais recentes.</summary>
    public void SetSetup(string key, MachiningSetup setup)
    {
        Setups.RemoveAll(s => string.Equals(s.Key, key, StringComparison.OrdinalIgnoreCase));
        bool empty = setup.Stock is null && setup.Fixtures.Count == 0 && setup.Tools.Count == 0;
        if (!empty)
        {
            setup.ProjectKey = key;
            Setups.Add(new SetupEntry { Key = key, Json = SetupJson.Serialize(setup) });
        }

        if (Setups.Count > 100)
        {
            Setups.RemoveRange(0, Setups.Count - 100);
        }
    }

    /// <summary>Converte os brutos do formato antigo em setups (só os que ainda não têm setup).</summary>
    private void MigrateLegacyStocks()
    {
        if (Stocks is not { Count: > 0 } legacy)
        {
            Stocks = null;
            return;
        }

        foreach (StockEntry e in legacy)
        {
            var stock = new Stock(e.Machine == "Lathe" ? MachineKind.Lathe : MachineKind.Mill, e.MinX, e.MaxX, e.MinY, e.MaxY, e.MinZ, e.MaxZ);
            bool hasSetup = Setups.Exists(s => string.Equals(s.Key, e.Key, StringComparison.OrdinalIgnoreCase));
            if (stock.IsValid && !hasSetup)
            {
                var setup = MachiningSetup.CreateDefault(e.Key);
                setup.Stock = SetupBinding.FromStock(stock);
                SetSetup(e.Key, setup);
            }
        }

        Stocks = null;
    }

    /// <summary>Mostrar a explicação do código ao parar o mouse no editor.</summary>
    public bool ShowCodeHelp { get; set; } = true;

    /// <summary>DESK-3D-01: 3D com as cores fortes do modo técnico (como o web).</summary>
    public bool StrongColors3D { get; set; }

    /// <summary>DESK-3D-01: 3D em alta definição (torno mais redondo; DESK-CODE-01: grade mais fina na fresa).</summary>
    public bool HighDetail3D { get; set; }

    /// <summary>SIM-FLUIDA-01: trajetória da simulação só até a ferramenta (desligado: completa).</summary>
    public bool PathFollowsTool { get; set; }

    /// <summary>Fundo colorido nas linhas de movimento do editor (G00 vermelho, G01 verde...). Desligado: só a faixa.</summary>
    public bool LineMotionTint { get; set; }

    /// <summary>Verificar limites de curso (coordenadas do programa; no torno, X em diâmetro).</summary>
    public bool TravelLimitsEnabled { get; set; }
    public double? LimitMinX { get; set; }
    public double? LimitMaxX { get; set; }
    public double? LimitMinY { get; set; }
    public double? LimitMaxY { get; set; }
    public double? LimitMinZ { get; set; }
    public double? LimitMaxZ { get; set; }

    /// <summary>Tipo de máquina: "Auto" (pelo programa), "Mill" ou "Lathe".</summary>
    public string Machine { get; set; } = "Auto";

    /// <summary>Rotação máxima do fuso (rpm) no G96 quando o programa não limita.</summary>
    public double MaxSpindleSpeed { get; set; } = 4000;

    /// <summary>Velocidade de rápido (G00) em mm/min, usada na estimativa de tempo.</summary>
    public double RapidRate { get; set; } = 10_000;

    /// <summary>Pasta das configurações e dos bancos. Só os testes trocam, para nunca tocar nos arquivos do usuário.</summary>
    public static string Folder { get; set; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CncStudio");

    public static string FilePath => Path.Combine(Folder, "config.json");

    /// <summary>
    /// Carrega do disco. Sem arquivo, usa os padrões. Arquivo ilegível (lote A, D2): fica guardado ao lado, vale a cópia da última
    /// abertura boa, e <see cref="LoadProblem"/> traz o aviso para a tela.
    /// </summary>
    public static AppSettings Load()
    {
        AppSettings? settings = null;
        GuardedRead read = GuardedTextFile.Read(FilePath, text =>
        {
            AppSettings? found = JsonSerializer.Deserialize<AppSettings>(text, JsonOptions);
            JsonObject? asRead = found?.ToNode(); // antes de acertar: o que o programa acerta ao abrir também é mudança a gravar
            found?.Normalize();
            settings = found;
            if (found is not null)
            {
                found._known = asRead!;
            }

            return found is not null;
        });
        settings ??= new AppSettings();
        settings._known ??= settings.ToNode();
        settings.LoadProblem = ProblemText(read);
        settings._keepFile = !read.SafeToWrite;
        return settings;
    }

    /// <summary>Aviso para mostrar uma vez ao abrir (null = configuração lida sem problema).</summary>
    [JsonIgnore]
    public string? LoadProblem { get; private set; }

    /// <summary>O arquivo ilegível não pôde ser copiado: nada é gravado por cima dele nesta abertura.</summary>
    private bool _keepFile;

    private static string? ProblemText(GuardedRead read)
    {
        if (read.State is GuardedReadState.Ok or GuardedReadState.Missing)
        {
            return null;
        }

        string now = read.State == GuardedReadState.Recovered
            ? "O Casillas usou a cópia da última vez que ele abriu certo. O que mudou depois disso não está nela: confira os zeros (G54 a G59), os setups, a máquina e a biblioteca do Assist."
            : "Não havia cópia boa, e o Casillas abriu com a configuração de fábrica. Zeros (G54 a G59), setups, máquinas e biblioteca do Assist precisam ser refeitos ou importados.";
        string kept = read.KeptAs is { } file
            ? $"O arquivo com problema foi guardado em:\n{file}"
            : $"Não foi possível guardar uma cópia do arquivo com problema. Para não apagá-lo, nada será gravado na configuração até você fechar o Casillas, copiar o arquivo e abrir de novo:\n{FilePath}";
        return $"O arquivo de configuração não pôde ser lido.\n\n{now}\n\n{kept}";
    }

    /// <summary>O que esta janela leu ou gravou por último: a diferença para agora é o que ela mudou (<see cref="SharedSettings"/>).</summary>
    private JsonObject? _known;

    // Listas e mapas em que cada janela pode mudar um item sem desfazer o da outra
    private static readonly Dictionary<string, string> ListKeys = new()
    {
        [nameof(Setups)] = nameof(SetupEntry.Key),
        [nameof(WorkOffsets)] = nameof(WorkOffsetEntry.Code),
        [nameof(MachineProfiles)] = nameof(MachineProfile.Name),
    };

    private static readonly HashSet<string> Maps = [nameof(CycleValues)];

    private JsonObject ToNode() => JsonSerializer.SerializeToNode(this, JsonOptions)!.AsObject();

    private static JsonObject? OnDisk()
    {
        try
        {
            return File.Exists(FilePath) ? JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), JsonOptions)?.ToNode() : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            return null; // ilegível agora: vale o que esta janela tem, como sempre
        }
    }

    /// <summary>
    /// Salva no disco só o que esta janela mudou, sem desfazer o que outra janela aberta gravou. Inteiro ou nada. Falhas são ignoradas (ex.: pasta sem permissão): as configurações valem só nesta sessão.</summary>
    public void Save()
    {
        if (!_keepFile)
        {
            SharedSettings.Exclusive(FilePath, () =>
            {
                JsonObject mine = ToNode();
                JsonObject text = _known is { } known && OnDisk() is { } disk ? SharedSettings.Merge(known, mine, disk, ListKeys, Maps) : mine;
                if (GuardedTextFile.TryWrite(FilePath, text.ToJsonString(JsonOptions)))
                {
                    _known = mine;
                }
            });
        }
    }

    /// <summary>
    /// BANCO-T-01: o número do armário não é o T, então o banco não dá Ø por T na fresa: o Ø vem do setup, do CAM e do programa; sem
    /// nada disso, o padrão.
    /// </summary>
    public double DiameterOf(int tool) => DefaultToolDiameter;

    /// <summary>
    /// Configuração usada pelo executor do Core. "programFolder" é a pasta do programa aberto,
    /// onde os subprogramas externos (O1234.nc, L10.SPF, FURO.SPF...) são procurados.
    /// </summary>
    public MachineSettings ToMachineSettings(string? programFolder)
    {
        double defaultDiameter = DefaultToolDiameter;

        return new MachineSettings
        {
            WorkOffsets = WorkOffsets.ToDictionary(o => o.Code, o => new Point3(o.X, o.Y, o.Z)),
            RapidRate = RapidRate,
            TravelLimits = TravelLimitsEnabled
                ? new TravelLimits(LimitMinX, LimitMaxX, LimitMinY, LimitMaxY, LimitMinZ, LimitMaxZ)
                : null,
            MaxSpindleSpeed = MaxSpindleSpeed,
            Machine = Machine switch
            {
                "Mill" => MachineKind.Mill,
                "Lathe" => MachineKind.Lathe,
                _ => null,
            },
            FanucIntegers = FanucIntegersAsThousandths ? FanucIntegerMode.Thousandths : FanucIntegerMode.Millimeters,
            FallbackToolDiameter = defaultDiameter, // vale depois da tabela e do comentário (FRESA D10)
            LoadSubprogram = programFolder is null ? null : name => SubprogramFiles.Load(programFolder, name),
        };
    }

    /// <summary>Cópia independente (para o diálogo editar sem mexer no original até confirmar).</summary>
    public AppSettings Clone()
    {
        AppSettings copy = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(this, JsonOptions), JsonOptions)!;
        copy.Banks = Banks; // os bancos são imutáveis e ficam fora do JSON
        copy._keepFile = _keepFile;
        copy._known = _known;
        return copy;
    }

    /// <summary>Garante G54–G59 presentes e valores válidos.</summary>
    private void Normalize()
    {
        Tools ??= [];
        ToolBankNotes ??= [];
        MachineProfiles ??= [];
        MachineProfiles.RemoveAll(p => p is null || p.Validate().Count > 0);
        ActiveMachineProfile ??= "";
        Setups ??= [];
        Setups.RemoveAll(s => s is null);
        MigrateLegacyStocks();
        RecentFiles ??= [];
        Theme = Theme == "Light" ? "Light" : "Dark";
        WorkOffsets ??= [];
        for (int code = 54; code <= 59; code++)
        {
            if (!WorkOffsets.Exists(o => o.Code == code))
            {
                WorkOffsets.Add(new WorkOffsetEntry { Code = code });
            }
        }

        WorkOffsets.Sort((a, b) => a.Code.CompareTo(b.Code));
        if (DefaultToolDiameter <= 0)
        {
            DefaultToolDiameter = 10;
        }

        if (MaxSpindleSpeed <= 0)
        {
            MaxSpindleSpeed = 4000;
        }

        Machine ??= "Auto";

        if (RapidRate <= 0)
        {
            RapidRate = 10_000;
        }

        if (EditorFontSize < 6 || EditorFontSize > 60)
        {
            EditorFontSize = 14;
        }
    }
}
