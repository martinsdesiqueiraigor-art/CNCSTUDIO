using CncStudio.Core.Generators;

namespace CncStudio.Core.Cam;

/// <summary>Tipo da operação de fresa guardada no Job.</summary>
public enum JobOpKind { Contour, Pocket, Facing, Drilling, WrapText, Chamfer, Rough3D, Finish3D }

/// <summary>
/// Face girada no 4º eixo (mesa): letra do eixo (A ou B), ângulo e distância do centro do eixo até a face virada para cima.
/// 3+2 na mesa dupla: <see cref="Axis"/> é o basculante e <see cref="Axis2"/>/<see cref="Angle2"/> o giratório (null = um eixo só).
/// </summary>
public sealed record RotaryFaceSpec(string Axis, double Angle, double AxisToFace)
{
    /// <summary>3+2: letra do segundo eixo da mesa (o giratório, ex.: C). Null = face de um eixo só (4º eixo).</summary>
    public string? Axis2 { get; init; }

    /// <summary>3+2: ângulo do segundo eixo, em graus.</summary>
    public double Angle2 { get; init; }
}

/// <summary>Furação pelos círculos do desenho: tipo de ciclo, bicada e pausa.</summary>
public sealed record DrillSpec(DrillCycleKind Cycle = DrillCycleKind.Drill, double Peck = 0, double DwellSeconds = 0)
{
    /// <summary>
    /// CAM-FURO-02: furo passante, a ponta da broca passa do fundo digitado (Fusion: "Drill tip through bottom"). Desligado = a ponta
    /// para no fundo (como sempre foi).
    /// </summary>
    public bool TipThrough { get; init; }

    /// <summary>CAM-FURO-02: quanto o Ø cheio passa abaixo do fundo, em mm (digitado; Fusion: "Break-through depth").</summary>
    public double Exit { get; init; }

    /// <summary>CAM-FURO-02: ângulo da ponta da broca, em graus (copiado do banco ou digitado).</summary>
    public double TipAngle { get; init; }

    /// <summary>Altura da ponta cônica de uma broca de diâmetro <paramref name="diameter"/>: Ø/2 ÷ tan(ângulo/2).</summary>
    public double TipLength(double diameter) => diameter / 2 / Math.Tan(TipAngle / 2 * Math.PI / 180);

    /// <summary>Quanto a ponta desce abaixo do fundo digitado: ponta + saída com "ponta passa"; 0 sem.</summary>
    public double BelowBottom(double diameter) => TipThrough ? TipLength(diameter) + Exit : 0;
}

/// <summary>Texto enrolado no cilindro (4º eixo contínuo): texto, altura das letras, eixo (A ou B) e dados do cilindro.</summary>
public sealed record WrapSpec(string Text, double LetterHeight, string Axis, WrapSetup Setup);

/// <summary>Bruto retangular da peça (canto, tamanho; o topo fica em Z 0). Fica guardado no Job; as operações ainda não o usam.</summary>
public sealed record JobStock(double X, double Y, double Width, double Length, double Thickness);

/// <summary>
/// Fixação da peça informada pelo usuário: tipo (<see cref="Kinds"/>) e descrição curta opcional. Só registro: o app não
/// verifica fixação nem colisão, e nada é suposto quando falta.
/// </summary>
public sealed record JobFixture(string Kind, string Description = "")
{
    public const int MaxDescription = 80;

    /// <summary>Tipos aceitos (código guardado no arquivo → nome mostrado).</summary>
    public static readonly IReadOnlyList<(string Code, string Name)> Kinds =
    [
        ("morsa", "Morsa"),
        ("grampos", "Grampos"),
        ("placa", "Placa (castanhas)"),
        ("vacuo", "Vácuo"),
        ("dispositivo", "Dispositivo próprio"),
        ("outro", "Outro"),
    ];

    /// <summary>Nome do tipo, ou null se o código não existe.</summary>
    public static string? NameOf(string code) => Kinds.FirstOrDefault(k => k.Code == code).Name;

    /// <summary>Motivo se a fixação é inválida (tipo desconhecido, descrição longa); null se está boa.</summary>
    public string? Validate()
    {
        if (NameOf(Kind) is null)
        {
            return $"tipo \"{Kind}\" desconhecido (use: {string.Join(", ", Kinds.Select(k => k.Code))})";
        }

        if (Kind == "outro" && string.IsNullOrWhiteSpace(Description))
        {
            return "no tipo \"outro\", descreva a fixação";
        }

        return Description.Length > MaxDescription ? $"descrição com mais de {MaxDescription} letras" : null;
    }
}

/// <summary>
/// Uma operação do Job: os <b>parâmetros</b> (não o percurso). O percurso é gerado de novo, sempre com o mesmo código do CAM,
/// por <see cref="CamJobBuilder"/>. Só os campos do <see cref="Kind"/> escolhido são usados.
/// </summary>
public sealed record CamOperationSpec(JobOpKind Kind, CamTool Tool, CamLevels Levels) : ICamTreeOperation<CamOperationSpec>
{
    public bool Enabled { get; init; } = true;

    /// <summary>CAM-ARVORE-01: grupo da árvore (<see cref="CamOperationGroup.Id"/>); null = solta. Só organiza: não muda o programa.</summary>
    public int? Group { get; init; }

    /// <summary>CAM-ARVORE-01: cor da operação na árvore e no 3D (<see cref="CamOperationGroups.AssignColors"/>); null = ainda sem cor.</summary>
    public int? Color { get; init; }

    /// <summary>
    /// Cor de cada tipo, na ordem do exemplo do Igor (23/12): faceamento, bolsão, contorno, furação, rosca, 3D, chanfro, ranhura,
    /// mandrilamento e gravação.
    /// </summary>
    int ICamTreeOperation<CamOperationSpec>.KindColor => Kind switch
    {
        JobOpKind.Facing => 0,
        JobOpKind.Pocket => 1,
        JobOpKind.Contour => 2,
        JobOpKind.Drilling => Drill?.Cycle == DrillCycleKind.Tap ? 4 : 3,
        JobOpKind.Rough3D or JobOpKind.Finish3D => 5,
        JobOpKind.Chamfer => 6,
        _ => 9,
    };

    CamOperationSpec ICamTreeOperation<CamOperationSpec>.WithTree(bool enabled, int? group, int? color) => this with { Enabled = enabled, Group = group, Color = color };

    /// <summary>Nome mostrado na árvore e no programa; vazio usa o nome padrão da operação.</summary>
    public string Label { get; init; } = "";

    /// <summary>Contorno do desenho (índice em <see cref="CamJob.Contours"/>); -1 = nenhum. Furação: -1 usa todos os círculos.</summary>
    public int ContourIndex { get; init; } = -1;

    /// <summary>
    /// Furação com lista de contornos (M3D-2: os furos escolhidos no 3D). Null = como antes (<see cref="ContourIndex"/>). Campo opcional
    /// do arquivo (versão 4).
    /// </summary>
    public IReadOnlyList<int>? ContourIndices { get; init; }

    /// <summary>
    /// STEP-OPS S0: de onde a operação tirou a geometria no 3D (faces, arestas, filtro de laços e contornos que são dela). Null = operação
    /// feita à mão ou do DXF. Campo opcional do arquivo (versão 6).
    /// </summary>
    public GeoSource? Geometry { get; init; }

    public ContourParams? ContourParams { get; init; }

    /// <summary>OPS-A-02: dados do Chanfro (ferramenta em V). Só vale com <see cref="JobOpKind.Chamfer"/>. Campo opcional do arquivo (versão 7).</summary>
    public ChamferParams? Chamfer { get; init; }

    public PocketParams? PocketParams { get; init; }

    /// <summary>Bolsão: contornar como ilhas os contornos do desenho que ficam por inteiro dentro dele.</summary>
    public bool Islands { get; init; }

    /// <summary>Faceamento: passo lateral em % do diâmetro.</summary>
    public double FacingStepOverPercent { get; init; } = 60;

    public DrillSpec? Drill { get; init; }

    /// <summary>CAM-3D-01: desbaste e acabamento 3D (<see cref="JobOpKind.Rough3D"/>, <see cref="JobOpKind.Finish3D"/>).</summary>
    public Surface3DParams? Surface3D { get; init; }

    /// <summary>
    /// CAM-AR-01: topo a partir do material (como o "Stock top" do Fusion, mas com o bruto que sobrou das operações anteriores).
    /// False = topo digitado, como sempre. Só vale para Faceamento, Contorno e Bolsão na grade de alturas (<see cref="CamStockStart"/>).
    /// Campo opcional do arquivo (versão 9).
    /// </summary>
    public bool TopFromStock { get; init; }

    public WrapSpec? Wrap { get; init; }

    /// <summary>Leva a operação para uma face girada (não vale para o texto no cilindro, que já gira sozinho).</summary>
    public RotaryFaceSpec? Face { get; init; }

    /// <summary>De onde vieram os valores (só o Assist marca); null = sem marca. Campo opcional do arquivo.</summary>
    public OpOrigin? Origin { get; init; }

    /// <summary>
    /// Campos numéricos que o usuário deixou vazios ou com valor inválido (nome como aparece na tela). Enquanto houver um que a
    /// operação usa, ela fica Incompleta e não gera (<see cref="CamJobInfo.MissingError"/>): o número antigo guardado não vale.
    /// Não vai para o arquivo; o Salvar fica bloqueado enquanto houver (<see cref="CamJobInfo.SaveBlockers"/>).
    /// </summary>
    public IReadOnlyList<string> MissingFields { get; init; } = [];

    /// <summary>
    /// Campos com valor digitado mas inválido (hoje só o T: texto, decimal ou menor que 1). Mesmo efeito de <see cref="MissingFields"/>
    /// (Incompleta, não gera, não salva), com motivo próprio (<see cref="CamJobInfo.InvalidMessage"/>). Não vai para o arquivo.
    /// </summary>
    public IReadOnlyList<string> InvalidFields { get; init; } = [];
}

/// <summary>
/// Trabalho (Job) de fresa do CAM: desenho, bruto, comando, números do programa e a lista de operações em ordem.
/// É o que se salva e se abre; o programa nasce dele (<see cref="CamJobBuilder"/>). A máquina (perfil) vem de fora.
/// </summary>
public sealed class CamJob : ICamTreeJob<CamOperationSpec>
{
    /// <summary>
    /// Versão mais nova que o app lê. Um arquivo só sai na versão 2 quando usa algo do UX-04f (formato novo do bruto ou altura da
    /// peça) e na versão 3 quando o Programa nº ou o G5x está vazio (UX-04g); sem isso continua na versão 1, com o mesmo texto de antes
    /// (<see cref="CamJobStock.NeedsVersion2"/>, <see cref="CamJobProgram.NeedsVersion3"/>). Versão 4 quando tem peça STEP ou furação
    /// com lista de contornos (M3D, <see cref="CamJobPart.NeedsVersion4"/>).
    /// </summary>
    public const int CurrentVersion = 13;

    public string Name { get; set; } = "TRABALHO";

    public CamDialect Dialect { get; set; } = CamDialect.Fanuc;

    /// <summary>Número do programa (Fanuc O1 a O9999). Null = vazio: nada suposto, o trabalho fica Incompleto (<see cref="CamJobProgram"/>).</summary>
    public int? ProgramNumber { get; set; }

    /// <summary>Zero de peça (54 = G54). Null = vazio: nada suposto, o trabalho fica Incompleto (<see cref="CamJobProgram"/>).</summary>
    public int? WorkOffset { get; set; }

    /// <summary>
    /// Zero da peça (UX-04g PR B). Null = não escolhido: nada suposto, o trabalho fica Incompleto (<see cref="CamJobZero"/>). Arquivo antigo
    /// abre como <see cref="JobZero.Legacy"/> ("Origem do desenho (como antes)") e gera igual.
    /// </summary>
    public JobZero? Zero { get; set; }

    /// <summary>
    /// Lote B2: o centro do giro é o do trabalho e precisa de confirmação (<see cref="CamRotaryCenter"/>). Falso = trabalho antigo com giro:
    /// vale o centro do perfil, gera como antes e fica "não conferido". O trabalho novo da tela nasce com verdadeiro.
    /// </summary>
    public bool AsksCenter { get; set; }

    /// <summary>Lote B2: centro do giro de cada eixo, medido do zero do programa. Vazio = não informado.</summary>
    public IReadOnlyList<JobRotaryCenter> Centers { get; set; } = [];

    /// <summary>CAM-ZEROS-01: um G5x por lado (<see cref="CamJobSides"/>). Falso = um zero só, com os outros lados calculados.</summary>
    public bool SideZeros { get; set; }

    /// <summary>CAM-ZEROS-01: os lados além do Lado 1. Ficam guardados mesmo com um zero só.</summary>
    public IReadOnlyList<JobSide> Sides { get; set; } = [];

    public bool Coolant { get; set; } = true;

    /// <summary>Bloco absoluto (canto e medidas, topo em Z0): o bruto de antes. Arquivo antigo abre assim, sem mudança.</summary>
    public JobStock? Stock { get; set; }

    /// <summary>
    /// Formato novo do bruto (UX-04f): bloco por sobra, cilindro ou tubo. Quando existe, vale no lugar de <see cref="Stock"/>
    /// (só um dos dois fica preenchido; <see cref="SetStock"/>). Não entra no G-code.
    /// </summary>
    public JobStockShape? StockShape { get; set; }

    /// <summary>Altura Z da peça pronta, digitada (um DXF não informa altura). Null = vazia: nada suposto. Não entra no G-code.</summary>
    public double? PartHeight { get; set; }

    /// <summary>
    /// CAM-SOBRA-01: altura de sobra (mm) a partir da qual o Validar avisa, digitada. Null = vazia: o Validar mostra a sobra e pede o
    /// valor. Não entra no G-code.
    /// </summary>
    public double? LeftoverMin { get; set; }

    /// <summary>ASSIST-FRESA-02: nome do material da peça, escolhido no Assist. Null = não definido. Só registro: não entra no G-code.</summary>
    public string? Material { get; set; }

    /// <summary>Troca o bruto: bloco absoluto ou formato novo (o outro fica vazio, para haver uma fonte só).</summary>
    public void SetStock(JobStock? absolute, JobStockShape? shape)
    {
        Stock = shape is null ? absolute : null;
        StockShape = shape;
        Carried = null;
    }

    /// <summary>
    /// CAM-FIXACOES-02: a forma da sobra da fixação anterior, quando não é um bloco simples; as medidas ficam no <see cref="StockShape"/>.
    /// Calculada (<see cref="CamFixtureChain"/>): não vai para o arquivo. Pôr depois do <see cref="SetStock"/>, que a esquece.
    /// </summary>
    public CarriedStock? Carried { get; set; }

    /// <summary>Peça em STEP (M3D-1); null = peça só pelo DXF (como antes). Uma fonte só: com STEP, os contornos nascem das faces.</summary>
    public JobPartStep? PartStep { get; set; }

    /// <summary>
    /// CAM-3D-01: malha da peça já posta no referencial do trabalho, para as operações 3D. Vem da casca (o STEP só abre no desktop);
    /// não vai para o arquivo. Null = sem peça 3D aberta (operação 3D dá erro).
    /// </summary>
    public Cam3D.TriangleMesh? PartMesh { get; set; }

    /// <summary>
    /// STEP-PRECISAO-01: leituras mais finas da mesma peça, para o acabamento 3D. Null = só a <see cref="PartMesh"/> (peça em STL ou sem o
    /// arquivo STEP à mão): o acabamento usa ela, com a tolerância inteira no percurso. Não vai para o arquivo.
    /// </summary>
    public CamFinePart? FinePart { get; set; }

    /// <summary>Fixação informada pelo usuário; null = "não definida" (arquivos antigos abrem assim). Fonte única: o Assist lê daqui.</summary>
    public JobFixture? Fixture { get; set; }

    /// <summary>CAM-OK-01: valores com que a operação nova começa; nascem vazios (nada suposto). Não entram no G-code.</summary>
    public CamNewOpValues NewOpValues { get; set; } = CamNewOpValues.Empty;

    /// <summary>PECA-EXATA-01B: nomes digitados para as regiões da peça, iguais em todas as fixações. Vazio = os do programa. Não entram no G-code.</summary>
    public IReadOnlyList<Cam3D.RegionName> RegionNames { get; set; } = [];

    /// <summary>CAM-FIXACOES-01: as fixações do trabalho e qual delas é esta (<see cref="CamFixtures"/>). Null = uma fixação só, como sempre.</summary>
    public JobFixturePlan? Fixtures { get; set; }

    public List<Contour> Contours { get; } = [];

    public List<CamOperationSpec> Operations { get; } = [];

    /// <summary>CAM-ARVORE-01: grupos da árvore. Vazio = operações soltas, como sempre. O CAM nunca cria grupo sozinho.</summary>
    public List<CamOperationGroup> Groups { get; } = [];

    /// <summary>CAM-OK-01: cópia do trabalho com listas próprias (as operações e os contornos não mudam por dentro).</summary>
    public CamJob Copy()
    {
        var copy = new CamJob
        {
            Name = Name, Dialect = Dialect, ProgramNumber = ProgramNumber, WorkOffset = WorkOffset, Zero = Zero, Coolant = Coolant, Stock = Stock,
            StockShape = StockShape, Carried = Carried, PartHeight = PartHeight, LeftoverMin = LeftoverMin, PartStep = PartStep, PartMesh = PartMesh, FinePart = FinePart, Fixture = Fixture,
            Material = Material, NewOpValues = NewOpValues, AsksCenter = AsksCenter, Centers = Centers, SideZeros = SideZeros, Sides = Sides, RegionNames = RegionNames, Fixtures = Fixtures,
        };
        copy.Contours.AddRange(Contours);
        copy.Operations.AddRange(Operations);
        copy.Groups.AddRange(Groups);
        return copy;
    }

    /// <summary>Move uma operação de lugar (posições da lista). Devolve false se algum índice não existe.</summary>
    public bool MoveOperation(int from, int to)
    {
        if (from < 0 || from >= Operations.Count || to < 0 || to >= Operations.Count)
        {
            return false;
        }

        CamOperationSpec spec = Operations[from];
        Operations.RemoveAt(from);
        Operations.Insert(to, spec);
        return true;
    }

    /// <summary>Copia a operação logo abaixo dela. Devolve a posição da cópia ou -1.</summary>
    /// <summary>
    /// Propaga a geometria da ferramenta (diâmetro e nome) para todas as operações com o mesmo T.
    /// Rotação e avanços ficam em cada operação (condição de corte). Devolve quantas operações mudaram.
    /// </summary>
    public int ApplyToolGeometry(int number, double diameter, string name) =>
        ApplyGeometry(t => t.Number == number, diameter, name);

    /// <summary>
    /// BANCO-T-01: a geometria de <paramref name="tool"/> vale para as operações com a mesma ferramenta: o mesmo F; sem F, o mesmo T
    /// entre as que também não têm F.
    /// </summary>
    public int ApplyToolGeometry(CamTool tool) =>
        ApplyGeometry(t => tool.F is { } f ? t.F == f : t.F is null && t.Number == tool.Number, tool.Diameter, tool.Name);

    private int ApplyGeometry(Func<CamTool, bool> same, double diameter, string name)
    {
        int changed = 0;
        for (int i = 0; i < Operations.Count; i++)
        {
            CamTool t = Operations[i].Tool;
            if (same(t) && (t.Diameter != diameter || t.Name != name))
            {
                Operations[i] = Operations[i] with { Tool = t with { Diameter = diameter, Name = name } };
                changed++;
            }
        }

        return changed;
    }

    public int DuplicateOperation(int index)
    {
        if (index < 0 || index >= Operations.Count)
        {
            return -1;
        }

        return CamOperationGroups.Duplicate(this, index); // CAM-ARVORE-01: a cópia fica no mesmo grupo e ganha cor própria
    }

    /// <summary>Confere o que não depende da máquina nem dos números do corte. Lista vazia = estrutura boa.</summary>
    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        for (int i = 0; i < Operations.Count; i++)
        {
            CamOperationSpec s = Operations[i];
            string at = $"Operação {i + 1}: ";
            switch (s.Kind)
            {
                case JobOpKind.Contour when s.ContourParams is null:
                    errors.Add(at + "faltam os dados do contorno.");
                    break;
                case JobOpKind.Chamfer when s.Chamfer is null:
                    errors.Add(at + "faltam os dados do chanfro.");
                    break;
                case JobOpKind.Chamfer when s.Chamfer is { Side: ContourSide.OnLine }:
                    errors.Add(at + "o chanfro é por fora ou por dentro do contorno.");
                    break;
                case JobOpKind.Pocket when s.PocketParams is null:
                    errors.Add(at + "faltam os dados do bolsão.");
                    break;
                case JobOpKind.Pocket when s.PocketParams is { } pp && CamOperations.PocketOptionsError(pp, s.Tool) is { } optionsError && s.MissingFields.Count == 0:
                    errors.Add(at + optionsError);
                    break;
                case JobOpKind.Drilling when s.Drill is null:
                    errors.Add(at + "faltam os dados da furação.");
                    break;
                case JobOpKind.Drilling when s.Drill!.Cycle is DrillCycleKind.Tap or DrillCycleKind.BoreFeed or DrillCycleKind.BoreStop && Dialect != CamDialect.Fanuc:
                    errors.Add(at + "macho e mandrilhar só saem em Fanuc (G84, G85, G86); no Siemens use outro ciclo.");
                    break;
                case JobOpKind.WrapText when s.Wrap is null:
                    errors.Add(at + "faltam os dados do texto no cilindro.");
                    break;
                case JobOpKind.Rough3D or JobOpKind.Finish3D when s.Surface3D is null:
                    errors.Add(at + "faltam os dados da operação 3D.");
                    break;
            }

            bool needsContour = s.Kind is JobOpKind.Contour or JobOpKind.Pocket or JobOpKind.Facing or JobOpKind.Chamfer;
            if (needsContour && (s.ContourIndex < 0 || s.ContourIndex >= Contours.Count))
            {
                errors.Add(at + "escolha um contorno do desenho.");
            }

            if (s.Kind is JobOpKind.Rough3D or JobOpKind.Finish3D && s.ContourIndex >= Contours.Count)
            {
                errors.Add(at + "o contorno do limite não existe no desenho.");
            }

            if (s.Kind == JobOpKind.Drilling && s.ContourIndex >= Contours.Count)
            {
                errors.Add(at + "o contorno escolhido não existe.");
            }

            if (s.ContourIndices is { } list && list.Any(c => c < 0 || c >= Contours.Count))
            {
                errors.Add(at + "um dos furos escolhidos não existe mais no desenho.");
            }

            if (s.Face is { } f && f.Axis is not ("A" or "B"))
            {
                errors.Add(at + "o eixo da face girada deve ser A ou B.");
            }

            if (s.Face is { Axis2: { } a2 } f2 && (a2 is not ("A" or "B" or "C") || a2 == f2.Axis))
            {
                errors.Add(at + "o segundo eixo da face 3+2 deve ser A, B ou C e diferente do primeiro.");
            }

            if (s.Wrap is { } w && w.Axis is not ("A" or "B"))
            {
                errors.Add(at + "o eixo do texto no cilindro deve ser A ou B.");
            }
        }

        return errors;
    }
}

/// <summary>Resultado de gerar uma operação do Job. <see cref="Skipped"/>: operação desligada (não entra no programa).</summary>
public sealed record JobOpResult(int Index, bool Skipped, OperationResult? Result)
{
    public bool Ok => Skipped || Result is { Ok: true };

    public string? Error => Result?.Error;

    /// <summary>CAM-RESTO3D-01: a sobra que este resto 3D recebeu das operações anteriores.</summary>
    internal Cam3D.RestArea3D? RestArea { get; init; }
}

/// <summary>Programa gerado do Job: o texto, as operações geradas, os avisos e os erros (por operação).</summary>
public sealed record JobBuild(string Program, IReadOnlyList<CamOperation> Operations, IReadOnlyList<JobOpResult> Items, IReadOnlyList<string> Errors, IReadOnlyList<string> Warnings)
{
    public bool Ok => Errors.Count == 0;
}

/// <summary>Gera o percurso e o programa de um <see cref="CamJob"/> com o mesmo código que a tela do CAM já usava.</summary>
public static class CamJobBuilder
{
    /// <summary>Percurso de cada operação ligada. <paramref name="machine"/> só é necessário para face girada e texto no cilindro.</summary>
    public static IReadOnlyList<JobOpResult> BuildOperations(CamJob job, MachineProfile? machine)
    {
        var items = new List<JobOpResult>();
        for (int i = 0; i < job.Operations.Count; i++)
        {
            CamOperationSpec s = job.Operations[i];
            items.Add(s.Enabled ? new JobOpResult(i, false, BuildOne(job, s, machine, i)) : new JobOpResult(i, true, null));
        }

        return items;
    }

    /// <summary>
    /// Gera o programa inteiro. Se alguma operação ligada falhar, não gera texto e devolve os erros. <paramref name="bank"/>: banco da
    /// fresa; só é usado quando alguma operação começa no material (CAM-AR-01), para saber a forma das ferramentas no bruto simulado.
    /// </summary>
    public static JobBuild Build(CamJob job, MachineProfile? machine, ToolBank? bank = null)
    {
        IReadOnlyList<string> structure = job.Validate();
        if (structure.Count > 0)
        {
            return new JobBuild("", [], [], structure, []);
        }

        return Assemble(job, machine, Sequence(job, machine, bank), bank);
    }

    /// <summary>
    /// CAM-AR-01: o programa a partir de um bruto por operação já calculado fora da tela (o mesmo trabalho, sem mudança depois do
    /// cálculo), sem simular de novo. <paramref name="timeline"/> null ou sem bruto: gera pelo topo digitado e avisa nas operações
    /// que começam no material. Sem nenhuma, é igual ao <see cref="Build"/>.
    /// </summary>
    public static JobBuild BuildFrom(CamJob job, MachineProfile? machine, CamStockTimeline? timeline, ToolBank? bank = null)
    {
        IReadOnlyList<string> structure = job.Validate();
        if (structure.Count > 0)
        {
            return new JobBuild("", [], [], structure, []);
        }

        return !InOrder(job) ? Assemble(job, machine, (BuildOperations(job, machine), []), bank)
            : Assemble(job, machine, FromTimeline(job, machine, timeline), bank);
    }

    /// <summary>
    /// CAM-AR-01 e CAM-RESTO-01: alguma operação ligada depende do bruto das anteriores ("começar no material" ou desbaste de resto);
    /// o programa sai das operações geradas e simuladas em ordem.
    /// </summary>
    public static bool InOrder(CamJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        return job.Operations.Any(o => o.Enabled && (o.TopFromStock || o.PocketParams is { Rest: true } || o.Surface3D is { Rest: not null }));
    }

    /// <summary>BANCO-T-01: duas ferramentas diferentes do armário na mesma posição T não cabem no magazine.</summary>
    private static IEnumerable<string> SharedPosition(CamJob job) => SharedPosition(job.Operations);

    internal static IEnumerable<string> SharedPosition(IEnumerable<CamOperationSpec> operations) =>
        operations.Where(o => o.Enabled && o.Tool.F is not null && !CamJobInfo.Unknown(o, CamJobInfo.ToolNumberField))
            .GroupBy(o => o.Tool.Number).OrderBy(g => g.Key)
            .Select(g => (g.Key, Fs: g.Select(o => o.Tool.F!.Value).Distinct().Order().ToArray()))
            .Where(x => x.Fs.Length > 1)
            .Select(x => $"T{x.Key}: {string.Join(" e ", x.Fs.Select(f => "F" + f))} na mesma posição do magazine. Troque o T de uma delas.");

    private static JobBuild Assemble(CamJob job, MachineProfile? machine, (IReadOnlyList<JobOpResult> Items, IReadOnlyList<string> Notes) built, ToolBank? bank)
    {
        (IReadOnlyList<JobOpResult> items, IReadOnlyList<string> startNotes) = built;
        var errors = items.Where(x => !x.Ok).Select(x => $"Operação {x.Index + 1}: {x.Error}").ToList();
        errors.AddRange(SharedPosition(job));
        List<CamOperation> ops = items.Where(x => !x.Skipped && x.Ok).Select(x => x.Result!.Operation!).ToList();
        if (errors.Count == 0 && ops.Count == 0)
        {
            errors.Add("Não há operação ligada para gerar.");
        }

        if (errors.Count > 0)
        {
            return new JobBuild("", ops, items, errors, []);
        }

        // Programa nº e G5x: só o digitado (UX-04g). Faltando, as operações continuam geradas (a árvore mostra o estado), mas não há programa
        IReadOnlyList<string> program0 = [.. CamJobProgram.Problems(job), .. CamJobZero.Problems(job), .. CamFixtures.OwnProblems(job)];
        if (program0.Count > 0)
        {
            return new JobBuild("", ops, items, program0, []);
        }

        if (CamJobZero.Position(job) is null)
        {
            return new JobBuild("", ops, items, ["Zero da peça: falta o desenho para achar o ponto"], []);
        }

        // CAM-RAPIDO-02: operação sem giro depois de face girada precisa do eixo em 0°; sem poder voltar, ela cortaria com a mesa girada
        string[] stuck = [.. CamPost.UnwindsBefore(ops).Where(u => !CamPost.CanReturnToZero(machine, u.Letter))
            .Select(u => $"{ops[u.Operation].Name}: vem depois de uma face girada e o eixo {u.Letter} não pode voltar a 0° ({(machine?.AxisOf(u.Letter) is null ? "o perfil da máquina não informa este eixo" : "0° está fora do curso do eixo no perfil")}). Leve a operação para antes da face girada ou ajuste o perfil.")];
        if (stuck.Length > 0)
        {
            return new JobBuild("", ops, items, stuck, []);
        }

        var warnings = new List<string>(CamPost.Check(ops, machine));
        warnings.AddRange(items.Where(x => !x.Skipped && x.Ok).SelectMany(x => x.Result!.Operation!.Warnings.Select(w =>
            w.StartsWith(PocketLeftover.Prefix, StringComparison.Ordinal) ? $"Op. {x.Index + 1}: {char.ToLowerInvariant(w[0])}{w[1..]}" : w)));
        warnings.AddRange(startNotes);
        // número de arquivo antigo fora da faixa: gera como antes, só avisa
        warnings.AddRange(CamJobProgram.Warnings(job));
        // Siemens não escreve o número (sai só o nome): o valor passado não aparece no programa
        int number = job.ProgramNumber ?? 0;
        // zero da peça (UX-04g PR B): translação das operações já geradas; o Z digitado segue medido do topo da peça pronta
        IReadOnlyList<CamOperation> placed = CamJobZero.Translate(ops, CamJobZero.Position(job)!.Value);
        placed = CamJobSides.Place(job, placed, [.. items.Where(x => !x.Skipped && x.Ok).Select(x => job.Operations[x.Index])]);
        var options = new PostOptions(job.Dialect, job.Name, number, job.WorkOffset!.Value, job.Coolant, machine) {
            ZeroNote = CamJobZero.HeaderNote(job),
            SideNotes = [.. CamJobSides.Used(job).Select(Execution.WorkOffsetHeader.Note)],
            // CODE-CAM-01: o bruto leva a posição e cada ferramenta o tipo e as medidas (do banco, quando o T está nele sem conflito)
            StockNote = CamHandoffProgram.StockNote(HandoffStock.InProgram(job)),
            ToolNotes = [.. CamHandoff.Create(job, "", machine, bank).Tools.Select(CamHandoffProgram.ToolNote)],
        };
        string program = CamPost.Generate(placed, options);
        // SIM-UNICA-01: o centro de cada eixo que gira a peça vai no programa, para o Code simular sem depender do perfil ativo
        foreach (string note in Scene.RotaryProgramHeader.Notes(placed, CamRotaryCenter.InProgram(job, machine), CamRotaryCenter.ConfirmedAxes(job)).Reverse())
        {
            program = Scene.RotaryProgramHeader.Insert(program, note, job.Dialect == CamDialect.Fanuc);
        }

        return new JobBuild(program, ops, items, errors, warnings);
    }

    /// <summary>
    /// CAM-AR-01: sem operação que comece no material, o caminho de sempre. Com alguma, as operações são geradas e simuladas em ordem
    /// (<see cref="CamStockTimeline"/>), cada uma sobre o bruto da anterior já ajustada. Sem bruto por operação, gera pelo topo digitado e avisa.
    /// </summary>
    private static (IReadOnlyList<JobOpResult> Items, IReadOnlyList<string> Notes) Sequence(CamJob job, MachineProfile? machine, ToolBank? bank)
    {
        if (!InOrder(job))
        {
            return (BuildOperations(job, machine), []);
        }

        return FromTimeline(job, machine, CamStockTimeline.Compute(job, machine, bank));
    }

    private static (IReadOnlyList<JobOpResult> Items, IReadOnlyList<string> Notes) FromTimeline(CamJob job, MachineProfile? machine, CamStockTimeline? timeline)
    {
        if (timeline is { Problem: null } && timeline.Items.Count == job.Operations.Count)
        {
            return (timeline.Items, timeline.StartNotes);
        }

        string why = (timeline?.Problem ?? "sem bruto por operação").TrimEnd('.');
        List<string> notes = [.. job.Operations.Select((o, i) => (o, i)).Where(x => x.o.Enabled && x.o.TopFromStock && x.o.PocketParams is not { Rest: true }).Select(x => CamStockStart.KeptNote(x.i, why))];
        // CAM-RESTO-01: sem bruto por operação o resto não gera (o erro diz o motivo)
        List<JobOpResult> items = [.. BuildOperations(job, machine).Select(x => x.Ok || !WaitsRest(x) ? x
            : new JobOpResult(x.Index, false, new OperationResult(null, $"{x.Error} Motivo: {why}.")))];
        return (items, notes);
    }

    /// <summary>Operação de resto (2D ou 3D) sem trajetória só porque o bruto das anteriores ainda não veio.</summary>
    public static bool WaitsRest(JobOpResult item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return item.Error is { } e && (e.StartsWith(CamOperations.RestUnavailable, StringComparison.Ordinal) || e.StartsWith(CamSurface3D.RestUnavailable, StringComparison.Ordinal));
    }

    /// <summary>STEP-PRECISAO-01: acabamento 3D sem trajetória só porque a peça ainda está sendo lida ou calculada na precisão pedida.</summary>
    public static bool WaitsFine(JobOpResult item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return item.Error == CamSurface3D.WaitsFine;
    }

    /// <param name="index">Posição da operação no trabalho: <paramref name="s"/> pode ser uma cópia ajustada. Null = a posição dela na lista.</param>
    internal static OperationResult BuildOne(CamJob job, CamOperationSpec s, MachineProfile? machine, int? index = null)
    {
        if (CamJobInfo.MissingError(s) is { } missing)
        {
            // campo vazio ou inválido: não gera com o número antigo (regra "nada suposto")
            return new OperationResult(null, missing);
        }

        if (s.Tool.Validate() is { } toolError)
        {
            return new OperationResult(null, toolError);
        }

        // CAM-RESTO-01: o resto usa o motor do adaptativo
        if (s.PocketParams is { Rest: true, Strategy: not PocketStrategy.Adaptive })
        {
            return new OperationResult(null, "O desbaste de resto usa a estratégia Adaptativo.");
        }

        if (CamRotaryCenter.Blocks(job, s) is { } noCenter)
        {
            return new OperationResult(null, noCenter);
        }

        // Lote B2: o giro é em torno do centro do trabalho; as operações saem no referencial interno e vão para o zero depois
        machine = CamRotaryCenter.InDrawing(job, machine);
        OperationResult result;
        if (s.Kind == JobOpKind.WrapText)
        {
            result = Wrap(s, machine, CamJobZero.Position(job)?.Z ?? 0);
        }
        else
        {
            if (s.Levels.Validate() is { } levelError)
            {
                return new OperationResult(null, levelError);
            }

            result = Plain(job, s, index is { } known ? known : job.Operations.FindIndex(o => ReferenceEquals(o, s)) is >= 0 and var found ? found : job.Operations.Count);
        }

        if (!result.Ok)
        {
            return result;
        }

        if (result.Operation is { Leftover: not null } pocket)
        {
            // a posição do aviso sai como no programa; em face girada ela não vale
            result = new OperationResult(PocketLeftover.Placed(pocket, s.Face is null && CamJobZero.Position(job) is { } zero ? new Point2(zero.X, zero.Y) : null), null);
        }

        if (s.Kind != JobOpKind.WrapText && result.Operation is { } plain)
        {
            result = new OperationResult(plain with { Moves = CamRapids.Straighten(plain.Moves) }, null);
        }

        if (s.Face is { } face && s.Kind != JobOpKind.WrapText)
        {
            if (machine is null)
            {
                return new OperationResult(null, "Face girada: escolha o perfil da máquina (aba Máquina).");
            }

            result = face.Axis2 is { } axis2 ? PlaceTilted(result.Operation!, machine, face, axis2)
                : RotaryIndexing.Place(result.Operation!, machine, face.Axis, new IndexedFace(face.Angle, face.AxisToFace));
            if (!result.Ok)
            {
                return result;
            }
        }

        return s.Label.Length > 0 ? new OperationResult(result.Operation! with { Name = s.Label }, null) : result;
    }

    // 3+2: os eixos guardados na operação têm de ser os do perfil, na mesma ordem (basculante e depois giratório)
    private static OperationResult PlaceTilted(CamOperation op, MachineProfile machine, RotaryFaceSpec face, string axis2)
    {
        if (machine.Axes.Count != 2 || machine.Axes[0].Letter != face.Axis || machine.Axes[1].Letter != axis2)
        {
            string profile = machine.Axes.Count == 0 ? "sem eixo rotativo" : string.Join(" + ", machine.Axes.Select(a => a.Letter));
            return new OperationResult(null, $"Face 3+2 usa {face.Axis} + {axis2}, mas o perfil da máquina tem {profile}.");
        }

        return RotaryIndexing.PlaceTilted(op, machine, new TiltedFace(face.Angle, face.Angle2, face.AxisToFace));
    }

    /// <summary>Folga além do bruto na borda aberta (mm), somada ao raio da ferramenta: a fresa passa toda para fora do material.</summary>
    public const double OpenBorderClearance = 1;


    public const string OpenBorderStockError = "Borda aberta precisa de bruto bloco, cilindro ou tubo.";

    /// <summary>
    /// Bolsão do filtro automático (CAM-ILHAS-01): ilhas = os contornos da operação depois do de fora (só os que sobem; outros
    /// contornos do trabalho não entram). Borda aberta: o limite vira o corte do bruto na altura do fundo, aumentado do raio + folga.
    /// </summary>
    private static OperationResult AutoPocket(CamJob job, CamOperationSpec s, Contour part, GeoSource geo, int index)
    {
        List<Contour> islands = [.. geo.Owned.Skip(1).Where(i => i >= 0 && i < job.Contours.Count).Select(i => job.Contours[i])];
        Contour boundary = part;
        if (geo.Border == PocketBorder.Mixed)
        {
            // CAM-ABERTO-01: os trechos sem parede vão até o bruto + raio + folga; os com parede continuam limite
            if (job.PartMesh is not { } mesh)
            {
                return new OperationResult(null, PocketOpenSides.NeedsMesh);
            }

            if (StockSection(job, s.Levels.BottomZ, (s.Tool.Diameter / 2) + OpenBorderClearance) is not { } grown)
            {
                return new OperationResult(null, OpenBorderStockError);
            }

            (Contour? extended, string? why) = PocketOpenSides.Extend(part, mesh, s.Levels.BottomZ, grown);
            if (extended is null)
            {
                return new OperationResult(null, why);
            }

            boundary = extended;
        }
        else if (geo.Border == PocketBorder.Open)
        {
            if (StockSection(job, s.Levels.BottomZ, (s.Tool.Diameter / 2) + OpenBorderClearance) is not { } section)
            {
                return new OperationResult(null, OpenBorderStockError);
            }

            boundary = section;
            if (s.PocketParams!.Strategy == PocketStrategy.Adaptive && StockSection(job, s.Levels.BottomZ, 0) is { } stock
                && StockSection(job, s.Levels.BottomZ, (2 * s.Tool.Diameter) + OpenBorderClearance) is { } room)
            {
                // CAM-ADAPT-01b: o adaptativo entra por fora; precisa de espaço livre em volta do bruto
                boundary = room;
                s = s with { PocketParams = s.PocketParams with { AdaptiveStock = stock } };
            }
        }

        return FromPreDrill(job, s, index, boundary, pocket => islands.Count > 0
            ? CamOperations.PocketWithIslands(boundary, islands, s.Tool, s.Levels, pocket)
            : CamOperations.Pocket(boundary, s.Tool, s.Levels, pocket));
    }

    /// <summary>
    /// Corte do bruto na altura <paramref name="z"/>, aumentado de <paramref name="grow"/>: bloco = retângulo; cilindro ou tubo em pé = círculo
    /// externo; deitado = retângulo da corda. Null sem bruto completo, com bruto STEP ou com a altura fora do bruto.
    /// </summary>
    public static Contour? StockSection(CamJob job, double z, double grow)
    {
        if (CamJobStock.Check(job).Solid is not { } b || b.Kind == StockSolidKind.Step || z < b.MinZ - 1e-6 || z > b.MaxZ + 1e-6)
        {
            return null;
        }

        if (b.Kind == StockSolidKind.Box)
        {
            return Contour.Rectangle(b.MinX - grow, b.MinY - grow, b.SizeX + (2 * grow), b.SizeY + (2 * grow));
        }

        double r = b.Diameter / 2;
        double cx = (b.MinX + b.MaxX) / 2, cy = (b.MinY + b.MaxY) / 2, cz = (b.MinZ + b.MaxZ) / 2;
        if (b.Axis == StockAxis.Z)
        {
            return Contour.Circle(new Point2(cx, cy), r + grow);
        }

        double half = Math.Sqrt(Math.Max(0, (r * r) - ((z - cz) * (z - cz))));
        return b.Axis == StockAxis.X
            ? Contour.Rectangle(b.MinX - grow, cy - half - grow, b.SizeX + (2 * grow), (2 * half) + (2 * grow))
            : Contour.Rectangle(cx - half - grow, b.MinY - grow, (2 * half) + (2 * grow), b.SizeY + (2 * grow));
    }

    private static OperationResult Plain(CamJob job, CamOperationSpec s, int index)
    {
        Contour? part = s.ContourIndex >= 0 && s.ContourIndex < job.Contours.Count ? job.Contours[s.ContourIndex] : null;
        switch (s.Kind)
        {
            case JobOpKind.Contour:
                return CamOperations.Contour(part!, s.Tool, s.Levels, s.ContourParams!);
            case JobOpKind.Pocket:
                if (s.Geometry is { Loops: LoopFilter.Auto } auto)
                {
                    return AutoPocket(job, s, part!, auto, index);
                }

                return FromPreDrill(job, s, index, part!, pocket => s.Islands
                    ? CamOperations.PocketWithIslands(part!, CamOperations.FindIslands(part!, job.Contours), s.Tool, s.Levels, pocket)
                    : CamOperations.Pocket(part!, s.Tool, s.Levels, pocket));
            case JobOpKind.Chamfer:
                return CamOperations.Chamfer(part!, s.Tool, s.Levels, s.Chamfer!);
            case JobOpKind.Facing:
                (double x0, double y0, double x1, double y1) = part!.BoundsXY();
                return CamOperations.Facing(s.Tool, s.Levels, x0, y0, x1 - x0, y1 - y0, s.FacingStepOverPercent);
            case JobOpKind.Drilling:
                // M3D-2: furos escolhidos no 3D (lista de contornos); senão, como antes
                IEnumerable<Contour> source = s.ContourIndices is { Count: > 0 } chosen ? chosen.Select(c => job.Contours[c])
                    : part is null ? job.Contours : [part];
                IReadOnlyList<DrillHole> holes = CamOperations.HolesFromCircles(source);
                if (holes.Count == 0)
                {
                    return new OperationResult(null, "Nenhum círculo no desenho para furar.");
                }

                DrillSpec d = s.Drill!;
                if (d.TipThrough)
                {
                    // CAM-FURO-02: furo passante: a ponta desce ponta + saída abaixo do fundo, para o Ø cheio vazar a peça
                    if (d.Cycle is DrillCycleKind.Tap or DrillCycleKind.BoreFeed or DrillCycleKind.BoreStop)
                    {
                        return new OperationResult(null, "\"Ponta passa\" vale só para furar (G81, G82, G83, G73): macho e mandrilhar não têm ponta de broca.");
                    }

                    if (!(d.TipAngle > 0 && d.TipAngle < 180))
                    {
                        return new OperationResult(null, $"{CamJobInfo.TipAngleField} da broca precisa ficar entre 0° e 180°.");
                    }

                    if (d.Exit < 0)
                    {
                        return new OperationResult(null, $"{CamJobInfo.DrillExitField} não pode ser negativa.");
                    }
                }

                double below = d.BelowBottom(s.Tool.Diameter);
                OperationResult drilled = CamOperations.Drilling(s.Tool, s.Levels.SafeZ, holes.Select(h => h.Center), d.Cycle, s.Levels.TopZ, s.Levels.BottomZ - below, s.Levels.ClearanceZ, d.Peck, d.DwellSeconds);
                return d.TipThrough && drilled.Operation is { } op
                    ? new OperationResult(op with { Warnings = [.. op.Warnings, CamJobInfo.DrillThroughNote(d, s.Tool.Diameter)] }, null)
                    : drilled;
            case JobOpKind.Rough3D or JobOpKind.Finish3D:
                return CamSurface3D.Build(job, s);
            default:
                return new OperationResult(null, "Tipo de operação sem gerador: " + s.Kind + ".");
        }
    }

    /// <summary>Recusa do bolsão com entrada em pré-furo e nenhum furo dentro (Igor, 27/12).</summary>
    public const string NoPreDrill = "Pré-furo: nenhuma Furação ligada antes desta operação cai dentro do bolsão, e a fresa desceria no material cheio. Crie o furo antes do bolsão ou escolha a entrada em hélice ou rampa.";

    private const string PreDrillPath = "Pré-furo: o caminho reto do furo até o primeiro passe sai do bolsão, e a fresa desceria no material cheio. Mude o furo de lugar ou escolha a entrada em hélice ou rampa.";

    /// <summary>
    /// Gera o bolsão com a entrada escolhida. CAM-DESCIDAS-01: no pré-furo, furo que não abre espaço para a fresa até o fundo é recusado com
    /// o motivo. O adaptativo só é recusado se precisar mesmo do furo (ele pode entrar por fora, pelo que já está limpo ou em hélice).
    /// </summary>
    private static OperationResult FromPreDrill(CamJob job, CamOperationSpec s, int index, Contour boundary, Func<PocketParams, OperationResult> build)
    {
        PocketParams p = s.PocketParams!;
        if (p.Entry != PocketEntry.PreDrill)
        {
            return build(p);
        }

        (Point2? point, string? problem) = FirstPreDrill(job, s, index, boundary);
        if (p.Strategy != PocketStrategy.Adaptive)
        {
            if (point is null)
            {
                return new OperationResult(null, problem ?? NoPreDrill);
            }

            // o gerador avisa quando não consegue usar o furo e desceria reto no começo do anel, no material cheio
            OperationResult rings = build(p with { PreDrillPoint = point });
            return rings.Operation?.Warnings.Any(w => w.StartsWith("Pré-furo", StringComparison.Ordinal)) == true ? new OperationResult(null, PreDrillPath) : rings;
        }

        if (point is not null || problem is null)
        {
            return build(p with { PreDrillPoint = point });
        }

        OperationResult r = build(p with { PreDrillPoint = null });
        if (r.Error?.StartsWith("Pré-furo", StringComparison.Ordinal) == true)
        {
            return new OperationResult(null, problem);
        }

        return r.Operation is { } op && !p.Rest && p.AdaptiveStock is null
            ? new OperationResult(op with { Warnings = [.. op.Warnings, problem + " A entrada saiu em hélice, com o Ø e o passo desta operação."] }, null)
            : r;
    }

    /// <summary>
    /// Pré-furo: o primeiro furo (centro) de uma Furação ligada que vem antes do bolsão, cai dentro dele e serve para esta fresa
    /// (<see cref="PreDrillHole"/>). Sem nenhum que sirva, o motivo do primeiro que caiu dentro. Os dois null = nenhum furo ali.
    /// </summary>
    private static (Point2? Point, string? Problem) FirstPreDrill(CamJob job, CamOperationSpec pocket, int index, Contour boundary)
    {
        List<Point2> area = boundary.Sample();
        double bottom = pocket.Levels.BottomZ + (pocket.PocketParams!.Strategy == PocketStrategy.Adaptive ? pocket.PocketParams.FloorAllowance : 0);
        string? firstProblem = null;
        for (int k = 0; k < index; k++)
        {
            CamOperationSpec s = job.Operations[k];
            if (!PreDrillHole.Opens(s) || !s.Enabled)
            {
                continue;
            }

            Contour? one = s.ContourIndex >= 0 && s.ContourIndex < job.Contours.Count ? job.Contours[s.ContourIndex] : null;
            IEnumerable<Contour> source = s.ContourIndices is { Count: > 0 } chosen ? chosen.Where(c => c >= 0 && c < job.Contours.Count).Select(c => job.Contours[c])
                : one is null ? job.Contours : [one];
            foreach (DrillHole h in CamOperations.HolesFromCircles(source))
            {
                if (!CamOperations.PointInside(area, h.Center))
                {
                    continue;
                }

                if (PreDrillHole.Problem(s, k + 1, pocket.Tool, bottom) is not { } problem)
                {
                    return (h.Center, null);
                }

                firstProblem ??= problem;
                break; // os outros furos desta operação são iguais
            }
        }

        return (null, firstProblem);
    }

    private static OperationResult Wrap(CamOperationSpec s, MachineProfile? machine, double zeroZ)
    {
        if (machine is null)
        {
            return new OperationResult(null, "Texto no cilindro: escolha e salve o perfil da máquina (aba Máquina) com o eixo A ou B na mesa.");
        }

        WrapSpec w = s.Wrap!;
        string text = StrokeFont.Normalize(w.Text).Trim();
        if (text.Length == 0 || text.Any(c => !StrokeFont.TryGet(c, out _)))
        {
            return new OperationResult(null, "Texto vazio ou com caractere que a fonte não desenha. Aceito: " + StrokeFont.Supported + ".");
        }

        if (w.LetterHeight <= 0)
        {
            return new OperationResult(null, "A altura das letras precisa ser maior que zero.");
        }

        return RotaryWrap.Engrave("Texto no cilindro", s.Tool, machine, w.Axis, RotaryWrap.TextStrokes(text, w.LetterHeight), w.Setup, zeroZ);
    }
}
