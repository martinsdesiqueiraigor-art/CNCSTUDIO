using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace CncStudio.Core.Preferences;

/// <summary>
/// DESK-FAIXA-01 S8: configurações do Code desktop que vão de um PC para outro num arquivo .json
/// (Config. › Exportar / Importar). Leva máquina, programa, aparência, editor e simulação; não leva conta,
/// licença, recentes nem bancos de ferramentas. Campo ausente no arquivo = null = fica como está ao importar.
/// </summary>
public sealed record PortableSettings
{
    public const string Format = "casillas-code-config";
    public const int Version = 1;

    /// <summary>"Auto", "Mill" ou "Lathe".</summary>
    public string? Machine { get; init; }
    public bool? TravelLimitsEnabled { get; init; }
    public double? LimitMinX { get; init; }
    public double? LimitMaxX { get; init; }
    public double? LimitMinY { get; init; }
    public double? LimitMaxY { get; init; }
    public double? LimitMinZ { get; init; }
    public double? LimitMaxZ { get; init; }
    public double? RapidRate { get; init; }
    public double? MaxSpindleSpeed { get; init; }
    public bool? FanucIntegersAsThousandths { get; init; }
    /// <summary>"Dark" ou "Light".</summary>
    public string? Theme { get; init; }
    public bool? Cmyk { get; init; }
    public double? EditorFontSize { get; init; }
    public bool? ShowCodeHelp { get; init; }
    public bool? LineMotionTint { get; init; }
    public int? SimSpeed { get; init; }

    private static readonly string[] Limits = ["LimitMinX", "LimitMaxX", "LimitMinY", "LimitMaxY", "LimitMinZ", "LimitMaxZ"];

    /// <summary>Texto do arquivo. Limite vazio (sem limite) é gravado como null de propósito.</summary>
    public string Write()
    {
        var root = new JsonObject
        {
            ["formato"] = Format,
            ["versao"] = Version,
            ["Machine"] = Machine,
            ["TravelLimitsEnabled"] = TravelLimitsEnabled,
            ["LimitMinX"] = LimitMinX,
            ["LimitMaxX"] = LimitMaxX,
            ["LimitMinY"] = LimitMinY,
            ["LimitMaxY"] = LimitMaxY,
            ["LimitMinZ"] = LimitMinZ,
            ["LimitMaxZ"] = LimitMaxZ,
            ["RapidRate"] = RapidRate,
            ["MaxSpindleSpeed"] = MaxSpindleSpeed,
            ["FanucIntegersAsThousandths"] = FanucIntegersAsThousandths,
            ["Theme"] = Theme,
            ["Cmyk"] = Cmyk,
            ["EditorFontSize"] = EditorFontSize,
            ["ShowCodeHelp"] = ShowCodeHelp,
            ["LineMotionTint"] = LineMotionTint,
            ["SimSpeed"] = SimSpeed,
        };
        return root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
    }

    /// <summary>
    /// Lê o arquivo. Erro (texto em português) quando não é um arquivo de configurações do Casillas Code ou é de
    /// versão mais nova. Os limites presentes no arquivo valem mesmo nulos (sem limite); os outros campos nulos ou
    /// ausentes não mudam nada.
    /// </summary>
    public static (PortableSettings? Settings, IReadOnlySet<string> LimitsInFile, string? Error) Read(string text)
    {
        JsonObject? root;
        try
        {
            root = JsonNode.Parse(text) as JsonObject;
        }
        catch (JsonException)
        {
            return (null, new HashSet<string>(), "O arquivo não é um JSON válido.");
        }

        if (root is null || (string?)root["formato"] != Format)
        {
            return (null, new HashSet<string>(), "Este arquivo não é de configurações do Casillas Code.");
        }

        if (root["versao"] is JsonValue v && v.TryGetValue(out int version) && version > Version)
        {
            return (null, new HashSet<string>(), "O arquivo foi feito por uma versão mais nova do Casillas Code.");
        }

        try
        {
            string? machine = Str(root, "Machine");
            string? theme = Str(root, "Theme");
            var settings = new PortableSettings
            {
                Machine = machine is "Auto" or "Mill" or "Lathe" ? machine : null,
                TravelLimitsEnabled = Bool(root, "TravelLimitsEnabled"),
                LimitMinX = Num(root, "LimitMinX"),
                LimitMaxX = Num(root, "LimitMaxX"),
                LimitMinY = Num(root, "LimitMinY"),
                LimitMaxY = Num(root, "LimitMaxY"),
                LimitMinZ = Num(root, "LimitMinZ"),
                LimitMaxZ = Num(root, "LimitMaxZ"),
                RapidRate = Positive(Num(root, "RapidRate")),
                MaxSpindleSpeed = Positive(Num(root, "MaxSpindleSpeed")),
                FanucIntegersAsThousandths = Bool(root, "FanucIntegersAsThousandths"),
                Theme = theme is "Dark" or "Light" ? theme : null,
                Cmyk = Bool(root, "Cmyk"),
                EditorFontSize = Num(root, "EditorFontSize") is { } f && f >= 6 && f <= 60 ? f : null,
                ShowCodeHelp = Bool(root, "ShowCodeHelp"),
                LineMotionTint = Bool(root, "LineMotionTint"),
                SimSpeed = Num(root, "SimSpeed") is { } s && s >= 1 && s == Math.Floor(s) ? (int)s : null,
            };
            var limits = new HashSet<string>(Limits.Where(root.ContainsKey));
            return (settings, limits, null);
        }
        catch (Exception e) when (e is InvalidOperationException or FormatException)
        {
            return (null, new HashSet<string>(), "O arquivo tem um valor que não é do tipo esperado.");
        }
    }

    private static string? Str(JsonObject o, string key) => o[key] is JsonValue v && v.TryGetValue(out string? s) ? s : null;

    private static bool? Bool(JsonObject o, string key) => o[key] is JsonValue v && v.TryGetValue(out bool b) ? b : null;

    private static double? Num(JsonObject o, string key) => o[key] is JsonValue v && v.TryGetValue(out double d) && double.IsFinite(d) ? d : null;

    private static double? Positive(double? v) => v is > 0 ? v : null;

    /// <summary>Número como aparece na lista de mudanças ("—" = vazio).</summary>
    public static string Show(double? v) => v is { } d ? d.ToString("0.###", CultureInfo.GetCultureInfo("pt-BR")) : "—";
}
