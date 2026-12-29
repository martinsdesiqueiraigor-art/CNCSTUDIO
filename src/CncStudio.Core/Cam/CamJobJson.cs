using System.Text.Json;
using System.Text.Json.Nodes;
using CncStudio.Core.Cam3D;

namespace CncStudio.Core.Cam;

/// <summary>Resultado de abrir um arquivo de Job: o Job ou o motivo de não ter aberto.</summary>
public sealed record JobLoadResult(CamJob? Job, string? Error)
{
    public bool Ok => Job is not null;

    /// <summary>Avisos de um Job que abriu (ex.: fixação inválida, que fica "não definida").</summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];
}

/// <summary>
/// Salvar e abrir o <see cref="CamJob"/> em JSON com versão. Montado à mão com <see cref="JsonObject"/> (sem reflexão),
/// para funcionar também no WebAssembly. Números sempre com ponto, independente do idioma do computador.
/// </summary>
public static class CamJobJson
{
    private const string Format = "casillas-job";

    /// <summary>Valor do campo "zero" para "Origem do desenho (como antes)" quando o arquivo precisa da v3 por outro motivo.</summary>
    private const string ZeroAsBefore = "comoAntes";

    internal sealed class FormatException(string message) : Exception(message);

    /// <summary>Lê o campo "zero": objeto com "point" e "z" (cada um opcional) ou "comoAntes". Valor desconhecido não abre (nada suposto).</summary>
    private static JobZero? ZeroFrom(JsonNode? node)
    {
        if (node is JsonValue v && v.TryGetValue(out string? text) && text == ZeroAsBefore)
        {
            return JobZero.Legacy;
        }

        if (node is not JsonObject o)
        {
            throw new FormatException("Zero da peça inválido no arquivo.");
        }

        if (o["center"] is JsonObject center)
        {
            return JobZero.AtCenter(CenterZeroFrom(center));
        }

        ZeroPoint? point = o["point"] is null ? null : Named<ZeroPoint>(Str(o, "point"), "ponto do zero");
        ZeroLevel? level = o["z"] is null ? null : Named<ZeroLevel>(Str(o, "z"), "Z0 do zero");
        return point is null && level is null ? null : new JobZero(point, level);
    }

    private static RegionName? RegionNameFrom(JsonNode? node)
    {
        double? Number(string key) => node is JsonObject o && o[key] is JsonValue v && v.TryGetValue(out double d) && double.IsFinite(d) ? d : null;
        string? Text(string key) => node is JsonObject o && o[key] is JsonValue v && v.TryGetValue(out string? s) && !string.IsNullOrWhiteSpace(s) ? s.Trim() : null;
        return Text("name") is { Length: <= RegionNames.MaxLength } name && Text("kind") is { } kind && !int.TryParse(kind, out _) && System.Enum.TryParse(kind, false, out RegionKind known) && System.Enum.IsDefined(known)
            && Number("x") is { } x && Number("y") is { } y && Number("z") is { } z && Number("diameter") is { } diameter && Number("depth") is { } depth
            ? new RegionName(name, known, new Geometry.Point3(x, y, z), diameter, depth) : null;
    }

    private static void Add(JsonObject o, string name, JsonNode? value)
    {
        if (value is not null)
        {
            o[name] = value;
        }
    }

    private static string AxisName(JsonObject o) => Str(o, "axis") is "A" or "B" ? Str(o, "axis") : throw new FormatException("Eixo do centro do giro inválido no arquivo.");

    private static double? OptionalNum(JsonObject o, string name) => o[name] is null ? null : Num(o, name);

    private static CenterZero CenterZeroFrom(JsonObject o) => new(AxisName(o), Named<ZeroEnd>(Str(o, "end"), "ponta do zero"))
    {
        Chuck = o["chuck"] is null ? null : Named<ZeroEnd>(Str(o, "chuck"), "lado da placa"),
        Horizontal = OptionalNum(o, "h"),
        Z = OptionalNum(o, "z"),
        Confirmed = Bool(o, "confirmed"),
    };

    private static JobRotaryCenter RotaryCenterFrom(JsonNode? node)
    {
        JsonObject o = node as JsonObject ?? throw new FormatException("Centro do giro inválido no arquivo.");
        if (o["from"] is not JsonArray { Count: 3 } from || from.Any(v => v is not JsonValue n || !n.TryGetValue(out double d) || !double.IsFinite(d)))
        {
            throw new FormatException("Centro do giro inválido no arquivo.");
        }

        double? h = OptionalNum(o, "h"), z = OptionalNum(o, "z");
        return new JobRotaryCenter(AxisName(o), h, z, new Geometry.Point3((double)from[0]!, (double)from[1]!, (double)from[2]!), Bool(o, "confirmed") && h is not null && z is not null);
    }

    private static JobSide SideFrom(JsonNode? node)
    {
        JsonObject o = node as JsonObject ?? throw new FormatException("Lado inválido.");
        return new JobSide(AxisName(o), OptionalInt(o, "workOffset", false), OptionalNum(o, "angle"), o["point"] is null ? null : Enum<ZeroPoint>(Str(o, "point"), "zero do lado"));
    }

    public static string ToJson(CamJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        if (job.Fixtures is not { } plan)
        {
            return ToNode(job).ToJsonString(Indented);
        }

        // CAM-FIXACOES-01: o arquivo é o da primeira fixação, com as outras dentro. Qual está aberta não vai para o arquivo, nem a sobra
        // (é refeita ao abrir)
        IReadOnlyList<CamJob> all = CamFixtures.All(job);
        JsonObject root = ToNode(all[0], fixtures: true);
        var list = new JsonArray();
        for (int k = 1; k < all.Count; k++)
        {
            all[k].SetStock(null, null);
            all[k].RegionNames = []; // são da peça: vão uma vez, na primeira
            list.Add((JsonNode)new JsonObject
            {
                ["turns"] = new JsonArray([.. plan.Places[k].Turns.Select(t => (JsonNode)t.ToString())]),
                ["confirmed"] = plan.Places[k].Confirmed,
                ["job"] = ToNode(all[k]),
            });
        }

        root["fixtures"] = new JsonObject { ["split"] = plan.Split, ["list"] = list };
        return root.ToJsonString(Indented);
    }

    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    /// <summary>As fixações além da primeira. Estragada, não abre: gerar sem uma delas faria a peça errada.</summary>
    private static JobFixturePlan FixturesFrom(JsonObject node, CamJob first, List<string> warnings)
    {
        List<CamJob> jobs = [first];
        List<FixturePlace> places = [FixturePlace.First];
        foreach (JsonNode? n in Arr(node, "list"))
        {
            JsonObject o = n as JsonObject ?? throw new FormatException("Fixação inválida no arquivo.");
            var turns = new List<Cam3D.ModelTurn>();
            foreach (JsonNode? t in Arr(o, "turns"))
            {
                turns.Add(t is JsonValue v && v.TryGetValue(out string? name) && !int.TryParse(name, out _) && System.Enum.TryParse(name, false, out Cam3D.ModelTurn turn)
                    && System.Enum.IsDefined(turn) ? turn : throw new FormatException("Giro de fixação inválido no arquivo."));
            }

            JobLoadResult one = FromJson(o["job"]?.ToJsonString() ?? "");
            if (one.Job is not { PartStep: not null, Fixtures: null } job)
            {
                throw new FormatException($"Fixação {jobs.Count + 1} do arquivo: {one.Error ?? "falta a peça."}");
            }

            warnings.AddRange(one.Warnings.Select(w => $"Fixação {jobs.Count + 1}: {w}"));
            jobs.Add(job);
            places.Add(new FixturePlace(turns, Bool(o, "confirmed")));
        }

        return new JobFixturePlan(0, jobs, places, Bool(node, "split"));
    }

    private static JsonObject ToNode(CamJob job, bool fixtures = false)
    {
        // versão 1 enquanto nada do UX-04f nem do UX-04g é usado: o arquivo sai com o mesmo texto de antes
        // BANCO-01 (versão 5): operação com campo vazio é salva com a lista dos vazios (o app antigo não lê e não supõe o valor)
        // CAM-FIXACOES-01 (versão 13): várias fixações; o app anterior abriria só com a primeira, sem avisar
        int version = fixtures ? 13
            : CamJobSides.NeedsVersion12(job) ? 12
            : CamRotaryCenter.NeedsVersion11(job) ? 11
            : JobGeometry.NeedsVersion10(job) ? 10
            : JobGeometry.NeedsVersion9(job) ? 9
            : JobGeometry.NeedsVersion8(job) ? 8
            : CamJobInfo.NeedsVersion7(job) ? 7
            : JobGeometry.NeedsVersion6(job) ? 6
            : job.Operations.Any(o => o.MissingFields.Count > 0) ? 5
            : CamJobPart.NeedsVersion4(job) ? 4
            : CamJobProgram.NeedsVersion3(job) || CamJobZero.NeedsVersion3(job) ? 3 : CamJobStock.NeedsVersion2(job) ? 2 : 1;
        var root = new JsonObject
        {
            ["format"] = Format,
            ["version"] = version,
            ["name"] = job.Name,
            ["dialect"] = job.Dialect.ToString(),
        };
        // UX-04g (versão 3): Programa nº e G5x vazios não vão para o arquivo (nada suposto); preenchidos, ficam no lugar de sempre
        if (job.ProgramNumber is { } number)
        {
            root["programNumber"] = number;
        }

        if (job.WorkOffset is { } offset)
        {
            root["workOffset"] = offset;
        }

        // UX-04g PR B: zero escolhido vai com os campos que têm valor. "Como antes" não grava nada, a não ser que a v3 seja obrigatória por
        // outro motivo (ex.: Programa nº vazio): aí grava "comoAntes", porque a v3 sem o campo é lida como zero vazio (decisão do Igor, 08/11)
        if (job.Zero is { AsBefore: false } zero)
        {
            var z = new JsonObject();
            if (zero.Point is { } point)
            {
                z["point"] = point.ToString();
            }

            if (zero.Level is { } level)
            {
                z["z"] = level.ToString();
            }

            if (zero.Center is { } c)
            {
                var center = new JsonObject { ["axis"] = c.Axis, ["end"] = c.End.ToString(), ["confirmed"] = c.Confirmed };
                Add(center, "chuck", c.Chuck?.ToString());
                Add(center, "h", c.Horizontal);
                Add(center, "z", c.Z);
                z["center"] = center;
            }

            root["zero"] = z;
        }
        else if (job.Zero is { AsBefore: true } && version >= 3)
        {
            root["zero"] = ZeroAsBefore;
        }

        // lote B2 (versão 11): o centro do giro do trabalho; "asks" falso = antigo, com o centro do perfil
        if (version >= 11)
        {
            var axes = new JsonArray();
            foreach (JobRotaryCenter c in job.Centers)
            {
                var o = new JsonObject { ["axis"] = c.Axis, ["from"] = new JsonArray(c.From.X, c.From.Y, c.From.Z), ["confirmed"] = c.Confirmed };
                Add(o, "h", c.Horizontal);
                Add(o, "z", c.Z);
                axes.Add((JsonNode)o);
            }

            root["rotaryCenter"] = new JsonObject { ["asks"] = job.AsksCenter, ["axes"] = axes };
            // CAM-ZEROS-01 (versão 12): um G5x por lado; campo vazio não vai para o arquivo
            if (version >= 12)
            {
                var list = new JsonArray();
                foreach (JobSide s in job.Sides)
                {
                    var o = new JsonObject { ["axis"] = s.Axis };
                    if (s.WorkOffset is { } g)
                    {
                        o["workOffset"] = g;
                    }

                    Add(o, "angle", s.Angle);
                    Add(o, "point", s.Point?.ToString());
                    list.Add((JsonNode)o);
                }

                root["sides"] = new JsonObject { ["on"] = job.SideZeros, ["list"] = list };
            }
        }

        root["coolant"] = job.Coolant;
        if (job.Stock is { } st)
        {
            root["stock"] = new JsonObject { ["x"] = st.X, ["y"] = st.Y, ["width"] = st.Width, ["length"] = st.Length, ["thickness"] = st.Thickness };
        }

        // campo opcional: versões antigas do app ignoram; sem ele, a fixação abre como "não definida"
        if (job.Fixture is { } fx)
        {
            root["fixture"] = new JsonObject { ["kind"] = fx.Kind, ["description"] = fx.Description };
        }

        // UX-04f (versão 2): altura da peça e formato novo do bruto; campo vazio não vai para o arquivo (nada suposto)
        if (job.PartHeight is { } partHeight)
        {
            root["partHeight"] = partHeight;
        }

        // ASSIST-FRESA-02: campo opcional, só registro; sem ele o arquivo sai igual e a versão não muda
        if (job.Material is { Length: > 0 } material)
        {
            root["material"] = material;
        }

        // CAM-SOBRA-01: campo opcional, só da conferência; sem ele o arquivo sai igual e a versão não muda
        if (job.LeftoverMin is { } leftoverMin)
        {
            root["leftoverMin"] = leftoverMin;
        }

        // CAM-OK-01: valores iniciais das operações novas, só os digitados (campo opcional: a versão não muda)
        if (job.NewOpValues.Filled > 0)
        {
            root["newOpValues"] = job.NewOpValues.ToNode();
        }

        // PECA-EXATA-01B: nomes digitados das regiões (campo opcional: sem eles o arquivo sai igual e a versão não muda)
        if (job.RegionNames.Count > 0)
        {
            root["regionNames"] = new JsonArray([.. job.RegionNames.Select(n => (JsonNode)new JsonObject
            {
                ["name"] = n.Name, ["kind"] = n.Kind.ToString(), ["x"] = n.Place.X, ["y"] = n.Place.Y, ["z"] = n.Place.Z, ["diameter"] = n.Diameter, ["depth"] = n.Depth,
            })]);
        }

        if (job.StockShape is { } shape)
        {
            root["stockShape"] = StockShapeToJson(shape);
        }

        // M3D-1 (versão 4): peça STEP = caminho, caixa e volume da peça girada e os giros; nunca a malha
        if (job.PartStep is { } part)
        {
            StepStockSummary b = part.Summary;
            root["partStep"] = new JsonObject
            {
                ["path"] = part.Path,
                ["box"] = new JsonObject { ["minX"] = b.MinX, ["minY"] = b.MinY, ["minZ"] = b.MinZ, ["maxX"] = b.MaxX, ["maxY"] = b.MaxY, ["maxZ"] = b.MaxZ },
                ["volume"] = b.Volume,
                ["turns"] = new JsonArray([.. part.Turns.Select(t => (JsonNode)t.ToString())]),
                ["topAtZero"] = part.TopAtZero,
            };
        }

        var contours = new JsonArray();
        foreach (Contour c in job.Contours)
        {
            JsonArray segs = SegmentsToJson(c.Segments);
            contours.Add(segs);
        }

        root["contours"] = contours;
        // CAM-ARVORE-01: grupos só quando existem (sem versão nova: o app antigo abre com as operações soltas)
        WriteGroups(root, job);

        var ops = new JsonArray();
        foreach (CamOperationSpec s in job.Operations)
        {
            ops.Add(OpToJson(s));
        }

        root["operations"] = ops;
        return root;
    }

    private static readonly (string Key, string Field)[] ShapeKeys =
    [
        ("xMinus", JobStockShape.XMinusField), ("xPlus", JobStockShape.XPlusField), ("yMinus", JobStockShape.YMinusField),
        ("yPlus", JobStockShape.YPlusField), ("zTop", JobStockShape.ZTopField), ("zBottom", JobStockShape.ZBottomField),
        ("diameter", JobStockShape.DiameterField), ("innerDiameter", JobStockShape.InnerField), ("length", JobStockShape.LengthField),
        ("offsetX", JobStockShape.OffsetXField), ("offsetY", JobStockShape.OffsetYField), ("offsetZ", JobStockShape.OffsetZField),
    ];

    private static double? ShapeValue(JobStockShape s, string key) => key switch
    {
        "xMinus" => s.XMinus, "xPlus" => s.XPlus, "yMinus" => s.YMinus, "yPlus" => s.YPlus, "zTop" => s.ZTop, "zBottom" => s.ZBottom,
        "diameter" => s.Diameter, "innerDiameter" => s.InnerDiameter, "length" => s.Length,
        "offsetX" => s.OffsetX, "offsetY" => s.OffsetY, _ => s.OffsetZ,
    };

    /// <summary>Formato novo do bruto: só os campos que o formato usa e que têm valor (vazio não vai para o arquivo).</summary>
    internal static JsonObject StockShapeToJson(JobStockShape s)
    {
        var o = new JsonObject { ["kind"] = s.Kind.ToString() };
        if (s.Kind == StockShapeKind.Step)
        {
            // STEP: caminho e resumo (nunca a malha); o deslocamento só no modo digitado
            if (!string.IsNullOrWhiteSpace(s.StepPath))
            {
                o["path"] = s.StepPath;
            }

            o["placement"] = s.Placement.ToString();
            if (s.StepSummary is { } b)
            {
                o["box"] = new JsonObject { ["minX"] = b.MinX, ["minY"] = b.MinY, ["minZ"] = b.MinZ, ["maxX"] = b.MaxX, ["maxY"] = b.MaxY, ["maxZ"] = b.MaxZ };
                o["volume"] = b.Volume;
            }
        }
        else if (s.Kind != StockShapeKind.Margins)
        {
            o["axis"] = s.Axis.ToString();
        }

        var used = s.Fields().Select(f => f.Name).ToHashSet();
        foreach ((string key, string field) in ShapeKeys)
        {
            // "diameter" guarda o Ø do cilindro e o Ø externo do tubo
            bool uses = used.Contains(field) || (key == "diameter" && used.Contains(JobStockShape.OuterField));
            if (uses && ShapeValue(s, key) is { } v)
            {
                o[key] = v;
            }
        }

        return o;
    }

    /// <summary>Lê o formato novo; null se o tipo ou o eixo não existem ou se um número é inválido. Campo ausente = vazio.</summary>
    internal static JobStockShape? StockShapeFrom(JsonNode? node)
    {
        if (node is not JsonObject o || o["kind"] is not JsonValue kv || !kv.TryGetValue(out string? kindText)
            || !System.Enum.TryParse(kindText, false, out StockShapeKind kind) || !System.Enum.IsDefined(kind))
        {
            return null;
        }

        var shape = new JobStockShape(kind) { OffsetX = null, OffsetY = null, OffsetZ = null };
        if (kind == StockShapeKind.Step)
        {
            if (StepFrom(o) is not { } step)
            {
                return null;
            }

            shape = step;
        }
        else if (kind != StockShapeKind.Margins)
        {
            if (o["axis"] is not JsonValue av || !av.TryGetValue(out string? axisText) || !System.Enum.TryParse(axisText, false, out StockAxis axis) || !System.Enum.IsDefined(axis))
            {
                return null;
            }

            shape = shape with { Axis = axis };
        }

        foreach ((string key, string field) in ShapeKeys)
        {
            if (o[key] is null)
            {
                continue;
            }

            if (o[key] is not JsonValue nv || !nv.TryGetValue(out double v) || !double.IsFinite(v))
            {
                return null;
            }

            shape = shape.With(field, v);
        }

        return shape;
    }

    /// <summary>Parte STEP do bruto: caminho, posição e resumo. Ausente = vazio (incompleto); presente e estragado = null.</summary>
    private static JobStockShape? StepFrom(JsonObject o)
    {
        var shape = new JobStockShape(StockShapeKind.Step) { OffsetX = null, OffsetY = null, OffsetZ = null };
        if (o["path"] is not null)
        {
            if (o["path"] is not JsonValue pv || !pv.TryGetValue(out string? path))
            {
                return null;
            }

            shape = shape with { StepPath = path };
        }

        if (o["placement"] is not null)
        {
            if (o["placement"] is not JsonValue lv || !lv.TryGetValue(out string? text) || !System.Enum.TryParse(text, false, out StepPlacement placement)
                || !System.Enum.IsDefined(placement))
            {
                return null;
            }

            shape = shape with { Placement = placement };
        }

        if (o["box"] is null && o["volume"] is null)
        {
            return shape;
        }

        if (o["box"] is not JsonObject b)
        {
            return null;
        }

        double? N(JsonNode? n) => n is JsonValue v && v.TryGetValue(out double d) && double.IsFinite(d) ? d : null;
        if (N(b["minX"]) is not { } x0 || N(b["minY"]) is not { } y0 || N(b["minZ"]) is not { } z0 || N(b["maxX"]) is not { } x1
            || N(b["maxY"]) is not { } y1 || N(b["maxZ"]) is not { } z1 || N(o["volume"]) is not { } volume)
        {
            return null;
        }

        var summary = new StepStockSummary(x0, y0, z0, x1, y1, z1, volume);
        return summary.Valid ? shape with { StepSummary = summary } : null;
    }

    internal static JsonArray SegmentsToJson(IReadOnlyList<Segment2> segments)
    {
        var segs = new JsonArray();
        foreach (Segment2 s in segments)
        {
            var a = new JsonArray(s.Start.X, s.Start.Y, s.End.X, s.End.Y);
            if (s.IsArc)
            {
                a.Add(JsonValue.Create(s.Center.X));
                a.Add(JsonValue.Create(s.Center.Y));
                a.Add(JsonValue.Create(s.Ccw ? 1 : 0));
            }

            segs.Add(a);
        }

        return segs;
    }

    /// <summary>Grava os grupos da árvore, só quando existem (fresa e torno).</summary>
    internal static void WriteGroups<TOp>(JsonObject root, ICamTreeJob<TOp> job)
        where TOp : class, ICamTreeOperation<TOp>
    {
        if (job.Groups.Count > 0)
        {
            root["grupos"] = new JsonArray([.. job.Groups.Select(g => GroupToJson(job, g))]);
        }
    }

    /// <summary>
    /// Lê os grupos, depois das operações. Grupo estragado não impede de abrir: as operações dele ficam soltas. Devolve o aviso, ou null.
    /// </summary>
    internal static string? ReadGroups<TOp>(JsonObject root, ICamTreeJob<TOp> job)
        where TOp : class, ICamTreeOperation<TOp>
    {
        JsonArray groups = root["grupos"] as JsonArray ?? [];
        foreach (JsonNode? gn in groups)
        {
            if (GroupFrom(gn) is { } group && job.Groups.All(g => g.Id != group.Id))
            {
                job.Groups.Add(group);
            }
        }

        int loose = CamOperationGroups.Repair(job);
        return loose > 0 || job.Groups.Count < groups.Count
            ? "Grupos do arquivo com dado inválido: as operações sem grupo certo ficaram soltas (a ordem do programa é a mesma)." : null;
    }

    /// <summary>Grava grupo e cor da operação, só quando tem.</summary>
    internal static void WriteTree<TOp>(JsonObject o, TOp s)
        where TOp : class, ICamTreeOperation<TOp>
    {
        if (s.Group is { } group)
        {
            o["grupo"] = group;
        }

        if (s.Color is { } color)
        {
            o["cor"] = color;
        }
    }

    private static JsonObject GroupToJson<TOp>(ICamTreeJob<TOp> job, CamOperationGroup g)
        where TOp : class, ICamTreeOperation<TOp>
    {
        var o = new JsonObject { ["id"] = g.Id, ["nome"] = g.Name };
        if (job.Operations.All(s => s.Group != g.Id))
        {
            o["antes"] = g.At; // grupo vazio: quantas operações vêm antes dele
        }

        return o;
    }

    /// <summary>Grupo do arquivo; null = estragado (sem número ou sem nome).</summary>
    private static CamOperationGroup? GroupFrom(JsonNode? n) =>
        n is JsonObject o && o["id"] is JsonValue i && i.TryGetValue(out int id) && o["nome"] is JsonValue t && t.TryGetValue(out string? name) && !string.IsNullOrWhiteSpace(name)
            ? new CamOperationGroup(id, name, o["antes"] is JsonValue a && a.TryGetValue(out int at) ? at : 0)
            : null;

    /// <summary>Número inteiro opcional da árvore (grupo ou cor); estragado = sem ele.</summary>
    internal static int? TreeInt(JsonObject o, string key) => o[key] is JsonValue v && v.TryGetValue(out int n) ? n : null;

    private static JsonObject OpToJson(CamOperationSpec s)
    {
        var o = new JsonObject
        {
            ["kind"] = s.Kind.ToString(),
            ["enabled"] = s.Enabled,
            ["label"] = s.Label,
            ["contour"] = s.ContourIndex,
            ["tool"] = new JsonObject
            {
                ["number"] = s.Tool.Number,
                ["diameter"] = s.Tool.Diameter,
                ["rpm"] = s.Tool.SpindleRpm,
                ["feedXY"] = s.Tool.FeedXY,
                ["feedZ"] = s.Tool.FeedZ,
                ["name"] = s.Tool.Name,
            },
            ["levels"] = new JsonObject
            {
                ["safe"] = s.Levels.SafeZ,
                ["clearance"] = s.Levels.ClearanceZ,
                ["top"] = s.Levels.TopZ,
                ["bottom"] = s.Levels.BottomZ,
                ["stepDown"] = s.Levels.StepDown,
            },
        };
        WriteTree(o, s); // CAM-ARVORE-01

        if (s.Tool.F is { } armario)
        {
            o["tool"]!["f"] = armario; // BANCO-T-01: só quando há; sem F o arquivo sai como antes
        }

        if (s.ContourParams is { } c)
        {
            o["contourParams"] = new JsonObject { ["side"] = c.Side.ToString(), ["climb"] = c.Climb, ["comp"] = c.ControllerComp, ["allowance"] = c.Allowance, ["lead"] = c.LeadRadius };
            if (c.RampAngle > 0)
            {
                // CAM-RAMPA-CONT-01: só sai com rampa (sem versão nova)
                o["contourParams"]!["rampa"] = c.RampAngle;
            }
        }

        if (s.Chamfer is { } ch)
        {
            // OPS-A-02 (versão 7): só existe em operação de Chanfro
            o["chamfer"] = new JsonObject { ["side"] = ch.Side.ToString(), ["tipAngle"] = ch.TipAngle, ["width"] = ch.Width, ["depth"] = ch.Depth, ["lead"] = ch.LeadRadius };
        }

        if (s.PocketParams is { } p)
        {
            var pocketNode = new JsonObject { ["stepOver"] = p.StepOverPercent, ["finish"] = p.FinishAllowance, ["lead"] = p.LeadRadius };
            // OPS-A-01 (versão 7): entrada e estratégia só quando o usuário escolheu (sem elas o texto é o de antes)
            if (p.UsesOptions)
            {
                pocketNode["entry"] = p.Entry.ToString();
                pocketNode["strategy"] = p.Strategy.ToString();
                pocketNode["rampAngle"] = p.RampAngle;
                pocketNode["helixDiameter"] = p.HelixDiameter;
                pocketNode["helixPitch"] = p.HelixPitch;
            }

            // CAM-ADAPT-01 (versão 10): só no desbaste adaptativo
            if (p.Strategy == PocketStrategy.Adaptive)
            {
                pocketNode["optimalLoad"] = p.OptimalLoad;
                pocketNode["minRadius"] = p.MinRadius;
                pocketNode["bothWays"] = p.BothWays;
                pocketNode["floorAllowance"] = p.FloorAllowance;
                // CAM-RESTO-01: só no desbaste de resto (sem versão nova: regra de 28/11)
                if (p.Rest)
                {
                    pocketNode["rest"] = true;
                    pocketNode["restThin"] = p.RestThin;
                }
            }

            o["pocketParams"] = pocketNode;
            if (s.Islands)
            {
                o["islands"] = true;
            }
        }

        // CAM-AR-01 (versão 9): só sai quando ligado; desligado, o texto do arquivo fica como antes
        if (s.TopFromStock)
        {
            o["topFromStock"] = true;
        }

        if (s.Kind == JobOpKind.Facing)
        {
            o["facingStepOver"] = s.FacingStepOverPercent;
        }

        // M3D-2 (versão 4): furos escolhidos no 3D
        if (s.ContourIndices is { Count: > 0 } chosen)
        {
            o["contours"] = new JsonArray([.. chosen.Select(c => (JsonNode)c)]);
        }

        // STEP-OPS S0 (versão 6): de onde a operação tirou a geometria no 3D
        if (s.Geometry is { } geo)
        {
            o["geometry"] = GeometryToJson(geo);
        }

        if (s.Drill is { } d)
        {
            o["drill"] = new JsonObject { ["cycle"] = d.Cycle.ToString(), ["peck"] = d.Peck, ["dwell"] = d.DwellSeconds };
            if (d.TipThrough)
            {
                // CAM-FURO-02: furo passante (ponta passa do fundo)
                o["drill"]!["through"] = true;
                o["drill"]!["exit"] = d.Exit;
            }

            if (d.TipThrough || d.TipAngle > 0)
            {
                o["drill"]!["tipAngle"] = d.TipAngle; // CAM-DESCIDAS-01: o pré-furo confere o cone que a ponta deixa
            }
        }

        // CAM-3D-01: desbaste e acabamento 3D (sem versão nova: regra de 28/11)
        if (s.Surface3D is { } sf)
        {
            var node = new JsonObject { ["stepOver"] = sf.StepOver, ["tolerance"] = sf.Tolerance, ["wallStock"] = sf.WallStock, ["floorStock"] = sf.FloorStock };
            if (sf.ToolType is { } type)
            {
                node["toolType"] = type;
                node["cornerRadius"] = sf.CornerRadius;
            }

            // CAM-LIMITE3D-01: só sai o que difere do padrão (arquivo sem limite fica igual ao de antes)
            if (sf.Containment != BoundaryContainment.Inside)
            {
                node["contencao"] = "centro";
            }

            if (sf.BoundaryOffset != 0)
            {
                node["folgaLimite"] = sf.BoundaryOffset;
            }

            // CAM-SUPERF-01: só com a passada ligada
            if (sf.FollowSurface)
            {
                node["acompanharSuperficie"] = true;
                node["passoSuperficie"] = sf.FollowStepOver;
            }

            // CAM-DESBASTE-VOLTAS-01: só com as voltas escolhidas
            if (sf.ContourLoops)
            {
                node["voltasNoContorno"] = true;
            }

            // CAM-DESBASTE-ENTRADAS-01: a entrada do desbaste; o Ø e o ângulo digitados saem também quando a entrada de agora não os usa
            if (sf.Entry is { } entry)
            {
                var into = new JsonObject { ["tipo"] = EntryCodes[(int)entry] };
                if (sf.HelixDiameter > 0)
                {
                    into["diametroHelice"] = sf.HelixDiameter;
                }

                if (sf.LoopRampAngle > 0)
                {
                    into["anguloRampa"] = sf.LoopRampAngle;
                }

                node["entrada"] = into;
            }

            if (sf.PlungeLimit > 0)
            {
                node["limitePrumo"] = sf.PlungeLimit;
            }

            // CAM-NIVELZ-01: só com o nível Z escolhido
            if (sf.ZLevels)
            {
                node["nivelZ"] = new JsonObject { ["passoZ"] = sf.ZLevelStep, ["passoLateralMaximo"] = sf.ZLevelStepOver };
            }

            // CAM-RESTO3D-01: o número que liga o resto à operação de origem, nas duas; o resto leva também o mínimo
            if (sf.RestKey is { } key)
            {
                node["chaveResto"] = key;
            }

            if (sf.Rest is { } rest)
            {
                node["resto"] = new JsonObject { ["origem"] = rest.Source, ["minimo"] = rest.MinRest };
            }

            o["surface3d"] = node;
        }

        if (s.Wrap is { } w)
        {
            o["wrap"] = new JsonObject
            {
                ["text"] = w.Text,
                ["letterHeight"] = w.LetterHeight,
                ["axis"] = w.Axis,
                ["diameter"] = w.Setup.Diameter,
                ["startAxial"] = w.Setup.StartAxial,
                ["startAngle"] = w.Setup.StartAngle,
                ["depth"] = w.Setup.Depth,
                ["passDepth"] = w.Setup.PassDepth,
                ["clearance"] = w.Setup.Clearance,
                ["surfaceFeed"] = w.Setup.SurfaceFeed,
                ["plungeFeed"] = w.Setup.PlungeFeed,
            };
        }

        if (s.Face is { } f)
        {
            var face = new JsonObject { ["axis"] = f.Axis, ["angle"] = f.Angle, ["axisToFace"] = f.AxisToFace };
            if (f.Axis2 is { } axis2)
            {
                // 3+2: campos opcionais (arquivos sem eles continuam abrindo como face de um eixo)
                face["axis2"] = axis2;
                face["angle2"] = f.Angle2;
            }

            o["face"] = face;
        }

        // campo opcional (missão 11): versões antigas do app ignoram; sem ele, a operação abre sem marca
        if (s.Origin is { } origin)
        {
            var org = new JsonObject { ["source"] = origin.Source, ["typed"] = new JsonArray([.. origin.Typed.Select(t => (JsonNode)t)]) };
            if (origin.CutData is { } cut)
            {
                org["cutData"] = cut;
            }

            o["origin"] = org;
        }

        if (s.MissingFields.Count > 0)
        {
            // BANCO-01: campos vazios da operação (o número guardado ao lado não vale)
            o["empty"] = new JsonArray([.. s.MissingFields.Select(f => (JsonNode?)JsonValue.Create(f))]);
        }

        return o;
    }

    public static JobLoadResult FromJson(string text)
    {
        try
        {
            if (JsonNode.Parse(text) is not JsonObject root)
            {
                return new JobLoadResult(null, "O arquivo não é um Job do Casillas CAM.");
            }

            if (Str(root, "format") == LatheJobJson.Format)
            {
                return new JobLoadResult(null, "Este trabalho é de torno. Abra-o no botão Torno da aba Trabalho.");
            }

            if (Str(root, "format") != Format)
            {
                return new JobLoadResult(null, "O arquivo não é um Job do Casillas CAM.");
            }

            int version = (int)Num(root, "version");
            if (version > CamJob.CurrentVersion)
            {
                return new JobLoadResult(null, $"Este Job é de uma versão mais nova ({version}). Atualize o Casillas Code para abrir.");
            }

            if (version < 1)
            {
                return new JobLoadResult(null, "Versão do Job inválida.");
            }

            var job = new CamJob
            {
                Name = Str(root, "name"),
                Dialect = Enum<CamDialect>(Str(root, "dialect"), "comando"),
                // até a versão 2 os dois são obrigatórios no arquivo; na 3 podem faltar (vazios)
                ProgramNumber = OptionalInt(root, "programNumber", version < 3),
                WorkOffset = OptionalInt(root, "workOffset", version < 3),
                Coolant = Bool(root, "coolant"),
            };
            // UX-04g PR B: versão menor que 3 sem o campo = "como antes" (gera igual); v3 sem o campo = zero vazio (Incompleto)
            job.Zero = root["zero"] is null ? (version < 3 ? JobZero.Legacy : null) : ZeroFrom(root["zero"]);
            if (root["stock"] is JsonObject st)
            {
                job.Stock = new JobStock(Num(st, "x"), Num(st, "y"), Num(st, "width"), Num(st, "length"), Num(st, "thickness"));
            }

            foreach (JsonNode? cn in Arr(root, "contours"))
            {
                job.Contours.Add(ContourFrom(cn));
            }

            var warnings = new List<string>();
            foreach (JsonNode? on in Arr(root, "operations"))
            {
                JsonObject oo = on as JsonObject ?? throw new FormatException("Operação inválida.");
                CamOperationSpec spec = OpFrom(oo);
                if (oo["origin"] is not null)
                {
                    // marca estragada não impede de abrir: a operação fica sem marca, com aviso
                    if (OriginFrom(oo["origin"]) is { } origin && origin.Validate() is null)
                    {
                        spec = spec with { Origin = origin };
                    }
                    else
                    {
                        warnings.Add($"Operação {job.Operations.Count + 1}: marca de origem do arquivo ignorada (formato inválido); ficou sem marca.");
                    }
                }

                job.Operations.Add(spec);
            }

            // lote B2: arquivo antigo que já gira a peça fica com o centro do perfil ("não conferido"); os outros pedem o centro
            if (version >= 11 && root["rotaryCenter"] is JsonObject rc)
            {
                job.AsksCenter = Bool(rc, "asks");
                job.Centers = [.. Arr(rc, "axes").Select(RotaryCenterFrom)];
                if (root["sides"] is JsonObject sides)
                {
                    job.SideZeros = Bool(sides, "on");
                    job.Sides = [.. Arr(sides, "list").Select(SideFrom)];
                }
            }
            else
            {
                job.AsksCenter = version >= 11 || !CamRotaryCenter.AnyTurn(job);
            }

            // CAM-ARVORE-01: grupo estragado não impede de abrir: as operações dele ficam soltas, com aviso
            if (ReadGroups(root, job) is { } groupNote)
            {
                warnings.Add(groupNote);
            }

            if (root["partHeight"] is JsonValue ph && ph.TryGetValue(out double partHeight) && double.IsFinite(partHeight))
            {
                job.PartHeight = partHeight;
            }
            else if (root["partHeight"] is not null)
            {
                warnings.Add("Altura da peça do arquivo ignorada (formato inválido): ficou vazia.");
            }

            if (root["material"] is JsonValue mt && mt.TryGetValue(out string? material) && !string.IsNullOrWhiteSpace(material))
            {
                job.Material = material.Trim();
            }

            if (root["leftoverMin"] is JsonValue lm && lm.TryGetValue(out double leftoverMin) && double.IsFinite(leftoverMin) && leftoverMin > 0)
            {
                job.LeftoverMin = leftoverMin;
            }
            else if (root["leftoverMin"] is not null)
            {
                warnings.Add("Mínimo de sobra do arquivo ignorado (valor inválido): ficou vazio.");
            }

            if (root["regionNames"] is { } regionNames)
            {
                List<RegionName?> read = regionNames is JsonArray some ? [.. some.Select(RegionNameFrom)] : [null];
                job.RegionNames = [.. read.OfType<RegionName>()];
                if (read.Contains(null))
                {
                    warnings.Add("Nome de região do arquivo ignorado (formato inválido): vale o nome do programa.");
                }
            }

            job.NewOpValues = CamNewOpValues.FromNode(root["newOpValues"], out IReadOnlyList<string> ignoredValues);
            if (ignoredValues.Count > 0)
            {
                warnings.Add($"Valores iniciais do arquivo ignorados (número inválido): {string.Join(", ", ignoredValues)}. Ficaram vazios.");
            }

            if (root["stockShape"] is not null)
            {
                // formato novo estragado não impede de abrir: o bruto fica não definido, com aviso (nada suposto)
                if (StockShapeFrom(root["stockShape"]) is { } shape)
                {
                    job.SetStock(null, shape);
                }
                else
                {
                    warnings.Add("Bruto do arquivo ignorado (formato inválido): ficou como não definido.");
                    job.SetStock(null, null);
                }
            }

            if (root["partStep"] is not null)
            {
                // peça STEP estragada não impede de abrir: fica sem peça STEP, com aviso (os contornos já salvos continuam)
                if (PartStepFrom(root["partStep"]) is { } part)
                {
                    job.PartStep = part;
                }
                else
                {
                    warnings.Add("Peça STEP do arquivo ignorada (formato inválido): o trabalho abriu sem ela.");
                }
            }

            if (root["fixture"] is JsonObject fx)
            {
                string Text(string key) => fx[key] is JsonValue v && v.TryGetValue(out string? s) ? s ?? "" : "";
                var fixture = new JobFixture(Text("kind"), Text("description").Trim());
                if (fixture.Validate() is { } bad)
                {
                    // arquivo com fixação estragada abre mesmo assim, sem inventar: fica "não definida"
                    warnings.Add($"Fixação do arquivo ignorada ({bad}): ficou como não definida.");
                }
                else
                {
                    job.Fixture = fixture;
                }
            }
            else if (root["fixture"] is not null)
            {
                warnings.Add("Fixação do arquivo ignorada (formato inválido): ficou como não definida.");
            }

            if (root["fixtures"] is JsonObject fixtures && Arr(fixtures, "list").Count > 0)
            {
                job.Fixtures = FixturesFrom(fixtures, job.PartStep is null ? throw new FormatException("Várias fixações sem a peça 3D no arquivo.") : CamFixtures.Alone(job), warnings);
            }

            IReadOnlyList<string> problems = job.Validate();
            return problems.Count > 0 ? new JobLoadResult(null, problems[0]) : new JobLoadResult(job, null) { Warnings = warnings };
        }
        catch (JsonException)
        {
            return new JobLoadResult(null, "O arquivo está corrompido (não é um JSON válido).");
        }
        catch (FormatException ex)
        {
            return new JobLoadResult(null, ex.Message);
        }
    }

    private static Contour ContourFrom(JsonNode? node) => new(SegmentsFrom(node, "Contorno inválido no arquivo."));

    internal static List<Segment2> SegmentsFrom(JsonNode? node, string emptyMessage)
    {
        if (node is not JsonArray segs || segs.Count == 0)
        {
            throw new FormatException(emptyMessage);
        }

        var list = new List<Segment2>();
        foreach (JsonNode? sn in segs)
        {
            if (sn is not JsonArray a || (a.Count != 4 && a.Count != 7))
            {
                throw new FormatException("Trecho inválido no arquivo.");
            }

            double[] v = a.Select(n => n is JsonValue jv && jv.TryGetValue(out double d) && double.IsFinite(d) ? d : throw new FormatException("Número inválido no desenho.")).ToArray();
            list.Add(a.Count == 4
                ? Segment2.Line(new Point2(v[0], v[1]), new Point2(v[2], v[3]))
                : Segment2.Arc(new Point2(v[0], v[1]), new Point2(v[2], v[3]), new Point2(v[4], v[5]), v[6] != 0));
        }

        return list;
    }

    /// <summary>Peça STEP do arquivo (M3D-1); null se faltar o caminho, a caixa ou o volume, ou se um giro for desconhecido.</summary>
    private static JobPartStep? PartStepFrom(JsonNode? node)
    {
        if (node is not JsonObject o || o["path"] is not JsonValue pv || !pv.TryGetValue(out string? path) || string.IsNullOrWhiteSpace(path)
            || o["box"] is not JsonObject b)
        {
            return null;
        }

        double? N(JsonNode? n) => n is JsonValue v && v.TryGetValue(out double d) && double.IsFinite(d) ? d : null;
        if (N(b["minX"]) is not { } x0 || N(b["minY"]) is not { } y0 || N(b["minZ"]) is not { } z0 || N(b["maxX"]) is not { } x1
            || N(b["maxY"]) is not { } y1 || N(b["maxZ"]) is not { } z1 || N(o["volume"]) is not { } volume)
        {
            return null;
        }

        var summary = new StepStockSummary(x0, y0, z0, x1, y1, z1, volume);
        var turns = new List<Cam3D.ModelTurn>();
        if (o["turns"] is JsonArray ta)
        {
            foreach (JsonNode? t in ta)
            {
                if (t is not JsonValue tv || !tv.TryGetValue(out string? name) || !System.Enum.TryParse(name, false, out Cam3D.ModelTurn turn)
                    || !System.Enum.IsDefined(turn) || int.TryParse(name, out _))
                {
                    return null;
                }

                turns.Add(turn);
            }
        }

        bool top = o["topAtZero"] is not JsonValue tz || !tz.TryGetValue(out bool flag) || flag;
        return summary.Valid ? new JobPartStep(path, summary) { Turns = turns, TopAtZero = top } : null;
    }

    private static JsonObject GeometryToJson(GeoSource g)
    {
        static JsonArray P(Geometry.Point3 p) => new(p.X, p.Y, p.Z);
        var o = new JsonObject
        {
            ["loops"] = g.Loops.ToString(),
            ["owned"] = new JsonArray([.. g.Owned.Select(i => (JsonNode)i)]),
            ["refs"] = new JsonArray([.. g.Refs.Select(r => (JsonNode)new JsonObject
            {
                ["kind"] = r.Kind.ToString(),
                ["shape"] = r.Shape,
                ["center"] = P(r.Center),
                ["dir"] = P(r.Direction),
                ["size"] = r.Size,
            })]),
        };
        if (g.Loops == LoopFilter.Auto)
        {
            o["border"] = g.Border.ToString(); // versão 8
        }

        return o;
    }

    private static GeoSource GeometryFrom(JsonObject g)
    {
        static Geometry.Point3 P(JsonObject o, string key) =>
            o[key] is JsonArray a && a.Count == 3 && a[0] is JsonValue x && a[1] is JsonValue y && a[2] is JsonValue z
                && x.TryGetValue(out double dx) && y.TryGetValue(out double dy) && z.TryGetValue(out double dz)
                ? new Geometry.Point3(dx, dy, dz)
                : throw new FormatException("Geometria da operação inválida no arquivo.");
        var refs = new List<GeoRef>();
        foreach (JsonNode? n in Arr(g, "refs"))
        {
            if (n is not JsonObject r)
            {
                throw new FormatException("Geometria da operação inválida no arquivo.");
            }

            refs.Add(new GeoRef(Enum<GeoKind>(Str(r, "kind"), "tipo da geometria"), Str(r, "shape"), P(r, "center"), P(r, "dir"), Num(r, "size")));
        }

        var owned = new List<int>();
        foreach (JsonNode? n in Arr(g, "owned"))
        {
            owned.Add(n is JsonValue v && v.TryGetValue(out int i) ? i : throw new FormatException("Geometria da operação inválida no arquivo."));
        }

        PocketBorder border = g["border"] is JsonValue b ? Enum<PocketBorder>(b.GetValue<string>(), "borda do bolsão") : PocketBorder.Closed;
        return new GeoSource(refs, Enum<LoopFilter>(Str(g, "loops"), "filtro de laços"), owned) { Border = border };
    }

    private static readonly string[] EntryCodes = ["prumo", "rampa", "helice"];

    private static RoughEntryKind EntryFrom(string code) =>
        Array.IndexOf(EntryCodes, code) is >= 0 and var at ? (RoughEntryKind)at : throw new FormatException("Entrada do desbaste 3D inválida no arquivo.");

    private static CamOperationSpec OpFrom(JsonObject o)
    {
        JsonObject t = Obj(o, "tool"), l = Obj(o, "levels");
        var spec = new CamOperationSpec(
            Enum<JobOpKind>(Str(o, "kind"), "operação"),
            new CamTool((int)Num(t, "number"), Num(t, "diameter"), Num(t, "rpm"), Num(t, "feedXY"), Num(t, "feedZ"), Str(t, "name")) { F = t["f"] is null ? null : (int)Num(t, "f") },
            new CamLevels(Num(l, "safe"), Num(l, "clearance"), Num(l, "top"), Num(l, "bottom"), Num(l, "stepDown")))
        {
            Enabled = Bool(o, "enabled"),
            Label = Str(o, "label"),
            ContourIndex = (int)Num(o, "contour"),
            Group = TreeInt(o, "grupo"),
            Color = TreeInt(o, "cor"),
            MissingFields = o["empty"] is JsonArray empty ? [.. empty.Select(e => e?.GetValue<string>() ?? "").Where(e => e.Length > 0)] : [],
        };
        if (o["contourParams"] is JsonObject c)
        {
            spec = spec with
            {
                ContourParams = new ContourParams(Enum<ContourSide>(Str(c, "side"), "lado do contorno"), Bool(c, "climb"), Bool(c, "comp"), Num(c, "allowance"), Num(c, "lead"))
                {
                    RampAngle = c["rampa"] is not null ? Num(c, "rampa") : 0,
                },
            };
        }

        if (o["chamfer"] is JsonObject chamfer)
        {
            spec = spec with { Chamfer = new ChamferParams(Enum<ContourSide>(Str(chamfer, "side"), "lado do chanfro"), Num(chamfer, "tipAngle"), Num(chamfer, "width"), Num(chamfer, "depth"), Num(chamfer, "lead")) };
        }

        if (o["pocketParams"] is JsonObject p)
        {
            var pocket = new PocketParams(Num(p, "stepOver"), Num(p, "finish"), Num(p, "lead"));
            if (p["entry"] is not null || p["strategy"] is not null)
            {
                pocket = pocket with
                {
                    Entry = Enum<PocketEntry>(Str(p, "entry"), "entrada do bolsão"),
                    Strategy = Enum<PocketStrategy>(Str(p, "strategy"), "estratégia do bolsão"),
                    RampAngle = Num(p, "rampAngle"),
                    HelixDiameter = Num(p, "helixDiameter"),
                    HelixPitch = Num(p, "helixPitch"),
                };
            }

            if (p["optimalLoad"] is not null)
            {
                pocket = pocket with
                {
                    OptimalLoad = Num(p, "optimalLoad"),
                    MinRadius = Num(p, "minRadius"),
                    BothWays = Bool(p, "bothWays"),
                    FloorAllowance = Num(p, "floorAllowance"),
                };
            }

            if (p["rest"] is not null)
            {
                pocket = pocket with { Rest = Bool(p, "rest"), RestThin = Num(p, "restThin") };
            }

            spec = spec with { PocketParams = pocket, Islands = o["islands"] is not null && Bool(o, "islands") };
        }

        if (o["topFromStock"] is not null)
        {
            spec = spec with { TopFromStock = Bool(o, "topFromStock") };
        }

        if (o["facingStepOver"] is not null)
        {
            spec = spec with { FacingStepOverPercent = Num(o, "facingStepOver") };
        }

        if (o["contours"] is JsonArray chosen)
        {
            spec = spec with { ContourIndices = [.. chosen.Select(c => c is JsonValue cv && cv.TryGetValue(out int i) ? i : throw new FormatException("Lista de furos inválida."))] };
        }

        if (o["geometry"] is JsonObject geoNode)
        {
            spec = spec with { Geometry = GeometryFrom(geoNode) };
        }

        if (o["drill"] is JsonObject d)
        {
            spec = spec with { Drill = new DrillSpec(Enum<DrillCycleKind>(Str(d, "cycle"), "ciclo de furação"), Num(d, "peck"), Num(d, "dwell")) };
            if (d["through"] is not null && Bool(d, "through"))
            {
                spec = spec with { Drill = spec.Drill with { TipThrough = true, Exit = Num(d, "exit") } };
            }

            if (spec.Drill!.TipThrough || d["tipAngle"] is not null)
            {
                spec = spec with { Drill = spec.Drill with { TipAngle = Num(d, "tipAngle") } };
            }
        }

        if (o["surface3d"] is JsonObject sf)
        {
            spec = spec with
            {
                Surface3D = new Surface3DParams(Num(sf, "stepOver"), Num(sf, "tolerance"), Num(sf, "wallStock"), Num(sf, "floorStock"))
                {
                    ToolType = sf["toolType"] is not null ? Str(sf, "toolType") : null,
                    CornerRadius = sf["cornerRadius"] is not null ? Num(sf, "cornerRadius") : 0,
                    Containment = sf["contencao"] is not null && Str(sf, "contencao") == "centro" ? BoundaryContainment.Center : BoundaryContainment.Inside,
                    BoundaryOffset = sf["folgaLimite"] is not null ? Num(sf, "folgaLimite") : 0,
                    FollowSurface = sf["acompanharSuperficie"] is not null && Bool(sf, "acompanharSuperficie"),
                    FollowStepOver = sf["passoSuperficie"] is not null ? Num(sf, "passoSuperficie") : 0,
                    ContourLoops = sf["voltasNoContorno"] is not null,
                    Entry = sf["entrada"] is JsonObject kind ? EntryFrom(Str(kind, "tipo")) : null,
                    HelixDiameter = sf["entrada"]?["diametroHelice"] is not null && sf["entrada"] is JsonObject helix ? Num(helix, "diametroHelice") : 0,
                    LoopRampAngle = sf["entrada"]?["anguloRampa"] is not null && sf["entrada"] is JsonObject ramp ? Num(ramp, "anguloRampa") : 0,
                    PlungeLimit = sf["limitePrumo"] is not null ? Num(sf, "limitePrumo") : 0,
                    ZLevels = sf["nivelZ"] is JsonObject,
                    ZLevelStep = sf["nivelZ"] is JsonObject step ? Num(step, "passoZ") : 0,
                    ZLevelStepOver = sf["nivelZ"] is JsonObject over ? Num(over, "passoLateralMaximo") : 0,
                    RestKey = OptionalInt(sf, "chaveResto", required: false),
                    Rest = sf["resto"] is JsonObject rest ? new Rest3DParams((int)Num(rest, "origem"), Num(rest, "minimo")) : null,
                },
            };

            // CAM-DESBASTE-ENTRADAS-01: trabalho salvo antes da entrada abre Incompleto, pedindo a escolha
            if (spec is { Kind: JobOpKind.Rough3D, Surface3D: { Rest: null, Entry: null } })
            {
                spec = CamJobInfo.SetMissing(spec, CamJobInfo.RoughEntryField, true);
            }
        }

        if (o["wrap"] is JsonObject w)
        {
            var setup = new WrapSetup(Num(w, "diameter"), Num(w, "startAxial"), Num(w, "startAngle"), Num(w, "depth"), Num(w, "passDepth"), Num(w, "clearance"), Num(w, "surfaceFeed"), Num(w, "plungeFeed"));
            spec = spec with { Wrap = new WrapSpec(Str(w, "text"), Num(w, "letterHeight"), Str(w, "axis"), setup) };
        }

        if (o["face"] is JsonObject f)
        {
            var face = new RotaryFaceSpec(Str(f, "axis"), Num(f, "angle"), Num(f, "axisToFace"));
            spec = spec with { Face = f["axis2"] is null ? face : face with { Axis2 = Str(f, "axis2"), Angle2 = Num(f, "angle2") } };
        }

        return spec;
    }

    private static OpOrigin? OriginFrom(JsonNode? node)
    {
        if (node is not JsonObject g || g["source"] is not JsonValue sv || !sv.TryGetValue(out string? source) || source is null
            || g["typed"] is not JsonArray ta)
        {
            return null;
        }

        string? cut = null;
        if (g["cutData"] is { } cn && (cn is not JsonValue cv || !cv.TryGetValue(out cut)))
        {
            return null;
        }

        var typed = new List<string>();
        foreach (JsonNode? t in ta)
        {
            if (t is not JsonValue tv || !tv.TryGetValue(out string? s) || s is null)
            {
                return null;
            }

            typed.Add(s);
        }

        return new OpOrigin(source, cut, typed);
    }

    internal static JsonObject Obj(JsonObject o, string key) => o[key] as JsonObject ?? throw new FormatException($"Falta o bloco \"{key}\" no arquivo.");

    internal static JsonArray Arr(JsonObject o, string key) => o[key] as JsonArray ?? throw new FormatException($"Falta a lista \"{key}\" no arquivo.");

    internal static string Str(JsonObject o, string key) =>
        o[key] is JsonValue v && v.TryGetValue(out string? s) && s is not null ? s : throw new FormatException($"Falta o texto \"{key}\" no arquivo.");

    internal static double Num(JsonObject o, string key) =>
        o[key] is JsonValue v && v.TryGetValue(out double d) && double.IsFinite(d) ? d : throw new FormatException($"Falta o número \"{key}\" no arquivo.");

    /// <summary>Número do arquivo, lido como antes (parte inteira); ausente = null só quando <paramref name="required"/> é false.</summary>
    private static int? OptionalInt(JsonObject o, string key, bool required)
    {
        if (o[key] is null && !required)
        {
            return null;
        }

        return (int)Num(o, key);
    }

    internal static bool Bool(JsonObject o, string key) =>
        o[key] is JsonValue v && v.TryGetValue(out bool b) ? b : throw new FormatException($"Falta o valor sim/não \"{key}\" no arquivo.");

    /// <summary>Como <see cref="Enum{T}"/>, mas só aceita o nome escrito (número não vale).</summary>
    private static T Named<T>(string name, string what)
        where T : struct, Enum =>
        System.Enum.GetNames<T>().Contains(name) ? System.Enum.Parse<T>(name) : throw new FormatException($"Valor desconhecido de {what}: \"{name}\".");

    internal static T Enum<T>(string name, string what)
        where T : struct, Enum =>
        System.Enum.TryParse(name, false, out T value) && System.Enum.IsDefined(value) ? value : throw new FormatException($"Valor desconhecido de {what}: \"{name}\".");
}
