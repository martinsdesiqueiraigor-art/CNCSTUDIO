using CncStudio.Core.Geometry;
using System.Text.Json.Serialization;

namespace CncStudio.Core.Setup;

/// <summary>
/// Setup de usinagem de um programa: bruto, fixações e ferramentas.
/// É a fonte única desses dados para a simulação, os relatórios e as interfaces (web e desktop).
///
/// Coordenadas: tudo em mm, nas coordenadas do programa (o zero de peça do programa é a origem).
/// Os zeros de peça da máquina (G54–G59) continuam em <see cref="Execution.MachineSettings.WorkOffsets"/>.
/// </summary>
public sealed class MachiningSetup
{
    /// <summary>Versão do formato salvo por esta versão do Casillas Code.</summary>
    public const int CurrentSchemaVersion = 2;

    public const int MaxFixtures = 40;
    public const int MaxTools = 20;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Programa a que o setup pertence (caminho na biblioteca ou nome do arquivo).</summary>
    public string ProjectKey { get; set; } = "";

    /// <summary>Bruto informado. Null = não informado: vale o comentário (BRUTO ...) ou o automático.</summary>
    public SetupStock? Stock { get; set; }

    public List<SetupFixture> Fixtures { get; set; } = [];

    public List<SetupTool> Tools { get; set; } = [];

    public static MachiningSetup CreateDefault(string projectKey) => new() { ProjectKey = projectKey ?? "" };

    /// <summary>Ferramenta cadastrada com o número T (null se não houver).</summary>
    public SetupTool? ToolOf(int number) => Tools.FirstOrDefault(t => t.Number == number);

    /// <summary>Cópia independente: alterações nela não afetam o original.</summary>
    public MachiningSetup Clone() => SetupJson.Parse(SetupJson.Serialize(this)).Setup!;

    public bool IsValid() => Validate() is null;

    /// <summary>Null quando válido; senão, o primeiro problema encontrado (em português).</summary>
    public string? Validate()
    {
        if (SchemaVersion != CurrentSchemaVersion)
        {
            return "Versão do setup não suportada.";
        }

        if ((ProjectKey ?? "").Length > 512)
        {
            return "Nome do programa longo demais.";
        }

        if (Stock is not null && Stock.Validate() is { } stockError)
        {
            return stockError;
        }

        if (Fixtures is null || Fixtures.Count > MaxFixtures)
        {
            return $"No máximo {MaxFixtures} fixações.";
        }

        foreach (SetupFixture fixture in Fixtures)
        {
            if ((fixture is null ? "Fixação vazia." : fixture.Validate()) is { } fixtureError)
            {
                return fixtureError;
            }
        }

        if (Tools is null || Tools.Count > MaxTools)
        {
            return $"No máximo {MaxTools} ferramentas.";
        }

        foreach (SetupTool tool in Tools)
        {
            if ((tool is null ? "Ferramenta vazia." : tool.Validate()) is { } toolError)
            {
                return toolError;
            }
        }

        if (Tools.Select(t => t.Number).Distinct().Count() != Tools.Count)
        {
            return "Número de ferramenta repetido.";
        }

        return null;
    }
}

public enum SetupStockKind
{
    /// <summary>Bloco retangular.</summary>
    Prism = 0,

    /// <summary>Cilindro maciço.</summary>
    Round = 1,

    /// <summary>Cilindro com furo central.</summary>
    Tube = 2,

    /// <summary>Barra sextavada (WEB-01 S6, torno): Width é a medida entre faces (chave); (X, Y) é o centro.</summary>
    Hexagon = 3,
}

/// <summary>Eixo do cilindro do bruto (redondo e tubo): em pé (Z) ou deitado ao longo de X ou Y.</summary>
public enum SetupAxis
{
    Z = 0,
    X = 1,
    Y = 2,

    /// <summary>Segue o eixo rotativo da mesa do perfil de máquina ativo: A → X, B → Y, centro no pivô (ver <see cref="SetupStock.Resolved"/>).</summary>
    Auto = 3,
}

/// <summary>
/// Bruto. Posição em coordenadas do programa:
/// <list type="bullet">
/// <item>Prisma: (X, Y) é o canto de menor X e menor Y; tamanho Width × Depth.</item>
/// <item>Redondo e tubo: (X, Y) é o centro; Diameter (e InnerDiameter no tubo).</item>
/// <item>Z é o fundo do bruto; o topo fica em Z + Height (no torno, Height é o comprimento e o topo é a face).</item>
/// <item>Cilindro deitado (<see cref="Axis"/> X ou Y, só na fresa): o campo do eixo é o começo do cilindro e Height o
/// comprimento; os outros dois campos são o centro (ex.: eixo X → começa em X, centro em Y e Z).</item>
/// </list>
/// </summary>
public sealed class SetupStock
{
    public SetupStockKind Kind { get; set; } = SetupStockKind.Prism;
    public double X { get; set; }
    public double Y { get; set; }
    public double Z { get; set; } = -20;
    public double Width { get; set; } = 100;
    public double Depth { get; set; } = 80;
    public double Height { get; set; } = 20;
    public double Diameter { get; set; } = 80;
    public double InnerDiameter { get; set; } = 40;
    public string Material { get; set; } = "Aço";

    /// <summary>
    /// WEB-02: "Outro bruto" escolhido de propósito no Code web: vale este bruto mesmo com comentário (BRUTO ...) no programa.
    /// Ausente (setup antigo ou "Do programa") = o comentário manda na web. Não é gravado quando ausente.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? OverridesProgram { get; set; }

    /// <summary>Eixo do cilindro (redondo e tubo). Prisma e torno ignoram.</summary>
    public SetupAxis Axis { get; set; } = SetupAxis.Z;

    [JsonIgnore]
    public double Top => Z + Height;

    /// <summary>Cilindro deitado ao longo de X ou Y (só tem sentido na fresa).</summary>
    [JsonIgnore]
    public bool IsLying => IsRound && Axis != SetupAxis.Z;

    /// <summary>
    /// Com <see cref="SetupAxis.Auto"/>, o bruto concreto para a máquina: eixo A na mesa → cilindro ao longo de X com o centro
    /// no pivô (Y, Z); só B na mesa → ao longo de Y, centro no pivô (X, Z). O começo ao longo do eixo e o comprimento
    /// ficam como informados. Sem eixo rotativo na máquina vale o X com os campos como estão. Outros eixos voltam iguais.
    /// </summary>
    public SetupStock Resolved(Scene.RotaryPartFrame? frame)
    {
        if (Axis != SetupAxis.Auto)
        {
            return this;
        }

        SetupStock copy = (SetupStock)MemberwiseClone();
        if (frame is { HasA: true })
        {
            copy.Axis = SetupAxis.X;
            copy.Y = frame.AY;
            copy.Z = frame.AZ;
        }
        else if (frame is { HasB: true })
        {
            copy.Axis = SetupAxis.Y;
            copy.X = frame.BX;
            copy.Z = frame.BZ;
            copy.Y = Y;
        }
        else
        {
            copy.Axis = SetupAxis.X;
        }

        return copy;
    }

    /// <summary>Caixa que envolve o bruto em coordenadas do programa (considera o eixo do cilindro).</summary>
    [JsonIgnore]
    public Bounds3 Extent
    {
        get
        {
            double r = Diameter / 2;
            (double, double, double, double, double, double) b = Axis switch
            {
                _ when Kind == SetupStockKind.Hexagon => (X - (Width / Math.Sqrt(3)), X + (Width / Math.Sqrt(3)), Y - (Width / 2), Y + (Width / 2), Z, Top),
                _ when !IsRound => (X, X + Width, Y, Y + Depth, Z, Top),
                SetupAxis.X or SetupAxis.Auto => (X, X + Height, Y - r, Y + r, Z - r, Z + r),
                SetupAxis.Y => (X - r, X + r, Y, Y + Height, Z - r, Z + r),
                _ => (X - r, X + r, Y - r, Y + r, Z, Top),
            };
            return Bounds3.Empty.Include(new Point3(b.Item1, b.Item3, b.Item5)).Include(new Point3(b.Item2, b.Item4, b.Item6));
        }
    }

    /// <summary>Distância do ponto ao eixo do cilindro (só redondo e tubo).</summary>
    public double RadialDistance(double x, double y, double z) => Axis switch
    {
        SetupAxis.X or SetupAxis.Auto => Math.Sqrt(((y - Y) * (y - Y)) + ((z - Z) * (z - Z))),
        SetupAxis.Y => Math.Sqrt(((x - X) * (x - X)) + ((z - Z) * (z - Z))),
        _ => Math.Sqrt(((x - X) * (x - X)) + ((y - Y) * (y - Y))),
    };

    /// <summary>O ponto tem material no bruto? (cilindro maciço ou tubo; o prisma é a própria caixa)</summary>
    public bool Contains(double x, double y, double z)
    {
        if (!IsRound)
        {
            return true;
        }

        double d = RadialDistance(x, y, z);
        return d <= Diameter / 2 && (Kind != SetupStockKind.Tube || d >= InnerDiameter / 2);
    }

    [JsonIgnore]
    public bool IsRound => Kind is SetupStockKind.Round or SetupStockKind.Tube;

    /// <summary>Retângulo ocupado no plano XY (menor X, menor Y, maior X, maior Y).</summary>
    [JsonIgnore]
    public (double MinX, double MinY, double MaxX, double MaxY) Footprint => Kind == SetupStockKind.Hexagon
        ? (X - (Width / Math.Sqrt(3)), Y - (Width / 2), X + (Width / Math.Sqrt(3)), Y + (Width / 2))
        : IsRound
        ? (X - Diameter / 2, Y - Diameter / 2, X + Diameter / 2, Y + Diameter / 2)
        : (X, Y, X + Width, Y + Depth);

    public string? Validate()
    {
        if (!Enum.IsDefined(Kind) || !Enum.IsDefined(Axis))
        {
            return "Tipo ou eixo de bruto desconhecido.";
        }

        if (!SetupNumbers.Finite(X, Y, Z) || !SetupNumbers.Positive(Height))
        {
            return "Posição ou altura do bruto inválida.";
        }

        if (Kind == SetupStockKind.Prism && !(SetupNumbers.Positive(Width) && SetupNumbers.Positive(Depth)))
        {
            return "Largura e profundidade do bruto precisam ser positivas.";
        }

        if (Kind == SetupStockKind.Hexagon && !SetupNumbers.Positive(Width))
        {
            return "A medida entre faces do sextavado precisa ser positiva.";
        }

        if (IsRound && !SetupNumbers.Positive(Diameter))
        {
            return "O diâmetro do bruto precisa ser positivo.";
        }

        if (Kind == SetupStockKind.Tube && !(SetupNumbers.Positive(InnerDiameter) && InnerDiameter < Diameter))
        {
            return "O diâmetro interno do tubo precisa ser positivo e menor que o externo.";
        }

        if ((Material ?? "").Length > 100)
        {
            return "Nome do material longo demais.";
        }

        return null;
    }
}

public enum SetupFixtureKind
{
    Vise = 0,
    Clamp = 1,
    ThreeJawChuck = 2,
}

/// <summary>
/// Fixação (representação simplificada). (X, Y, Z) é o canto de menor X, Y e Z da base;
/// Width × Depth × Height é a base. Na placa de 3 castanhas, Width é o diâmetro do corpo.
/// </summary>
public sealed class SetupFixture
{
    public SetupFixtureKind Kind { get; set; } = SetupFixtureKind.Vise;
    public string Name { get; set; } = "";
    public double X { get; set; }
    public double Y { get; set; }
    public double Z { get; set; } = -30;
    public double Width { get; set; } = 150;
    public double Depth { get; set; } = 110;
    public double Height { get; set; } = 30;
    public double JawOpening { get; set; } = 60;
    public double JawThickness { get; set; } = 12;

    /// <summary>Rotação em torno de Z, em graus.</summary>
    public double Rotation { get; set; }

    /// <summary>DESK-01, torno: comprimento da barra preso nas castanhas, mm (ausente = o desenho estima). Não é gravado quando ausente.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? GripLength { get; set; }

    /// <summary>DESK-01, torno: contraponto na ponta da barra (entre pontas). Não é gravado quando ausente.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Tailstock { get; set; }

    public string? Validate()
    {
        if (!Enum.IsDefined(Kind))
        {
            return "Tipo de fixação desconhecido.";
        }

        if ((Name ?? "").Length > 100)
        {
            return "Nome da fixação longo demais.";
        }

        if (!SetupNumbers.Finite(X, Y, Z, Rotation))
        {
            return "Posição da fixação inválida.";
        }

        if (!(SetupNumbers.Positive(Width) && SetupNumbers.Positive(Depth) && SetupNumbers.Positive(Height)
              && SetupNumbers.Positive(JawOpening) && SetupNumbers.Positive(JawThickness)))
        {
            return "As medidas da fixação precisam ser positivas.";
        }

        return null;
    }
}

/// <summary>Tipo de ferramenta. O nome no JSON é estável e não depende do idioma da interface.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ToolKind>))]
public enum ToolKind
{
    [JsonStringEnumMemberName("fresa")]
    FlatEndMill,

    [JsonStringEnumMemberName("fresa-esferica")]
    BallEndMill,

    [JsonStringEnumMemberName("fresa-toroidal")]
    BullNoseEndMill,

    [JsonStringEnumMemberName("broca")]
    Drill,

    [JsonStringEnumMemberName("macho")]
    Tap,

    [JsonStringEnumMemberName("fresa-facear")]
    FaceMill,

    // ── Torno ──

    /// <summary>Ferramenta de torneamento externo (inserto rômbico).</summary>
    [JsonStringEnumMemberName("torno-externa")]
    TurnExternal,

    /// <summary>Barra de mandrilar (torneamento interno).</summary>
    [JsonStringEnumMemberName("torno-interna")]
    TurnInternal,

    /// <summary>Bedame externo (canal e corte).</summary>
    [JsonStringEnumMemberName("bedame")]
    PartExternal,

    /// <summary>Bedame interno (canal dentro do furo).</summary>
    [JsonStringEnumMemberName("bedame-interno")]
    PartInternal,

    /// <summary>Ferramenta de rosca externa.</summary>
    [JsonStringEnumMemberName("rosca-externa")]
    ThreadExternal,

    /// <summary>Ferramenta de rosca interna.</summary>
    [JsonStringEnumMemberName("rosca-interna")]
    ThreadInternal,

    /// <summary>TORNO-BEDAME-FACE-01: bedame de face (lâmina paralela a Z; corta o anel de X/2 − L a X/2 na face).</summary>
    [JsonStringEnumMemberName("bedame-face")]
    PartFace,
}

/// <summary>Ferramenta com geometria: corte e suporte (porta-ferramenta).</summary>
public sealed class SetupTool
{
    public const double DefaultDrillTipAngle = 118;
    public const double DefaultInsertWidth = 3;

    /// <summary>Ferramenta própria do torno (a broca serve aos dois).</summary>
    [JsonIgnore]
    public bool IsLathe => Kind is ToolKind.TurnExternal or ToolKind.TurnInternal or ToolKind.PartExternal
        or ToolKind.PartInternal or ToolKind.ThreadExternal or ToolKind.ThreadInternal or ToolKind.PartFace;

    public ToolKind Kind { get; set; } = ToolKind.FlatEndMill;

    /// <summary>Número T (1 a 9999).</summary>
    public int Number { get; set; } = 1;

    public double Diameter { get; set; } = 10;

    /// <summary>Raio de canto da fresa toroidal (0 nas demais). No máximo metade do diâmetro.</summary>
    public double CornerRadius { get; set; }

    /// <summary>Ângulo da ponta da broca, em graus (118 é o padrão de mercado).</summary>
    public double TipAngle { get; set; } = DefaultDrillTipAngle;

    /// <summary>Largura do inserto do bedame (mm). Só vale para os bedames.</summary>
    public double InsertWidth { get; set; } = DefaultInsertWidth;

    /// <summary>WEB-FERR-ISO-01: código ISO da pastilha de torneamento (ex.: "DCMT11T308"); só desenho. Ausente = não gravado.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? IsoCode { get; set; }

    /// <summary>WEB-FERR-ISO-01: código do suporte (ex.: "SDJCR2525M11"); a 3ª letra dá o ângulo de posição. Ausente = não gravado.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? HolderCode { get; set; }

    /// <summary>CODE-ROSCA-01: cabo do suporte de rosca externa (mm); vazio = o da lista pelo <see cref="HolderCode"/>.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? ThreadShank { get; set; }

    /// <summary>CODE-ROSCA-01: B do suporte externo (da ponta da pastilha até o lado de trás do cabo), mm.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? ThreadB { get; set; }

    /// <summary>CODE-ROSCA-01: Ød da barra de rosca interna, mm.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? ThreadBarDiameter { get; set; }

    /// <summary>CODE-ROSCA-01: f da barra (do eixo da barra até a ponta do dente), mm.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? ThreadF { get; set; }

    /// <summary>CODE-ROSCA-01: comprimento L do suporte ou da barra, mm.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? ThreadL { get; set; }

    /// <summary>CODE-ROSCA-01: comprimento L1 da cabeça, mm.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? ThreadL1 { get; set; }

    /// <summary>CODE-ROSCA-01: furo mínimo (Dmin) da barra, mm (os avisos são da CODE-ROSCA-02).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? ThreadDmin { get; set; }

    public double CuttingLength { get; set; } = 25;
    public double HolderDiameter { get; set; } = 35;
    public double HolderLength { get; set; } = 45;

    [JsonIgnore]
    public double Radius => Diameter / 2;

    public string? Validate()
    {
        if (!Enum.IsDefined(Kind))
        {
            return "Tipo de ferramenta desconhecido.";
        }

        if (Number is < 1 or > 9999)
        {
            return "O número da ferramenta vai de 1 a 9999.";
        }

        if (!(SetupNumbers.Positive(Diameter) && SetupNumbers.Positive(CuttingLength)
              && SetupNumbers.Positive(HolderDiameter) && SetupNumbers.Positive(HolderLength)))
        {
            return $"T{Number}: as medidas da ferramenta precisam ser positivas.";
        }

        bool parting = Kind is ToolKind.PartExternal or ToolKind.PartInternal or ToolKind.PartFace;
        if (!double.IsFinite(CornerRadius) || CornerRadius < 0 || (!parting && CornerRadius > Diameter / 2)) // no bedame o limite é a largura (abaixo)
        {
            return $"T{Number}: o raio de canto vai de 0 até metade do diâmetro.";
        }

        if (!double.IsFinite(TipAngle) || TipAngle <= 0 || TipAngle >= 180)
        {
            return $"T{Number}: o ângulo da ponta precisa estar entre 0° e 180°.";
        }

        if (!SetupNumbers.Positive(InsertWidth) || InsertWidth > 50)
        {
            return $"T{Number}: a largura do inserto vai de 0 até 50 mm.";
        }

        // CODE-BEDAME-RAIO-01: no bedame o raio é o dos cantos da frente (bedame esférico: metade da largura)
        if (parting && CornerRadius > InsertWidth / 2 + 1e-9)
        {
            return $"T{Number}: o raio do canto do bedame vai de 0 até metade da largura do inserto.";
        }

        if ((IsoCode?.Length ?? 0) > 40 || (HolderCode?.Length ?? 0) > 40)
        {
            return $"T{Number}: os códigos da pastilha e do suporte têm no máximo 40 caracteres.";
        }

        // CODE-ROSCA-01: medidas do suporte de rosca, quando digitadas
        foreach (double? v in new[] { ThreadShank, ThreadB, ThreadBarDiameter, ThreadF, ThreadL, ThreadL1, ThreadDmin })
        {
            if (v is { } m && !(double.IsFinite(m) && m > 0 && m <= 1000))
            {
                return $"T{Number}: as medidas do suporte de rosca vão de 0 até 1000 mm.";
            }
        }

        return null;
    }
}

internal static class SetupNumbers
{
    /// <summary>Maior medida aceita (mm): protege contra valores absurdos digitados.</summary>
    public const double MaxMeasure = 100_000;

    public static bool Finite(params double[] values) => values.All(v => double.IsFinite(v) && Math.Abs(v) <= MaxMeasure);

    public static bool Positive(double value) => double.IsFinite(value) && value > 0 && value <= MaxMeasure;
}
