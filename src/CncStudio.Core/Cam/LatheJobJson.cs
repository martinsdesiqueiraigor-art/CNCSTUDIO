using System.Text.Json;
using System.Text.Json.Nodes;

namespace CncStudio.Core.Cam;

/// <summary>Resultado de abrir um arquivo de Trabalho de torno.</summary>
public sealed record LatheLoadResult(LatheJob? Job, string? Error)
{
    public bool Ok => Job is not null;

    /// <summary>Avisos de um trabalho que abriu (ex.: fixação inválida, que fica "não informada"), como na fresa.</summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];
}

/// <summary>Salvar e abrir o <see cref="LatheJob"/> em JSON com versão (mesmo cuidado do <see cref="CamJobJson"/>: sem reflexão, números com ponto).</summary>
public static class LatheJobJson
{
    internal const string Format = "casillas-job-torno";

    /// <summary>
    /// Texto do arquivo. Grava em cada operação a lista dos campos que o usuário deixou vazios (TORNO-T1), para o trabalho abrir
    /// Incompleto como estava; operação sem campo vazio não ganha a chave (arquivo antigo regrava igual).
    /// </summary>
    public static string ToJson(LatheJob job)
    {
        var root = new JsonObject
        {
            ["format"] = Format,
            ["version"] = LatheJob.CurrentVersion,
            ["name"] = job.Name,
            ["dialect"] = job.Dialect.ToString(),
        };
        // TORNO-T1: Programa nº, G5x e refrigeração vazios não vão para o arquivo (nada suposto); com valor, na ordem de sempre
        if (job.ProgramNumber is { } number)
        {
            root["programNumber"] = number;
        }

        if (job.WorkOffset is { } offset)
        {
            root["workOffset"] = offset;
        }

        if (job.Coolant is { } coolant)
        {
            root["coolant"] = coolant;
        }

        if (job.Stock is { IsEmpty: false } stock)
        {
            var so = new JsonObject();
            if (stock.Diameter is { } sd)
            {
                so["diameter"] = sd;
            }

            if (stock.Length is { } sl)
            {
                so["length"] = sl;
            }

            if (stock.FaceZ is { } sz)
            {
                so["faceZ"] = sz;
            }

            // TORNO-PERFIL-02: só o tubo grava; maciço com Ø interno guardado na memória não grava nada
            if (stock.Tube)
            {
                so["tube"] = true;
                if (stock.InnerDiameter is { } si)
                {
                    so["innerDiameter"] = si;
                }
            }

            root["stock"] = so;
        }

        // TORNO-T5: só quando escolhido (arquivo antigo regrava igual)
        if (job.ZeroFace is { } zf)
        {
            root["zeroFace"] = LatheZero.FileName(zf);
        }

        // TORNO-3D-01: só quando o perfil veio de um modelo 3D (arquivo antigo regrava igual)
        if (job.Model is { } m)
        {
            root["model"] = new JsonObject { ["file"] = m.FileName, ["axis"] = m.Axis.ToString(), ["flipped"] = m.Flipped };
        }

        if (job.Profile is { } p)
        {
            root["profile"] = CamJobJson.SegmentsToJson(p.Segments);
        }

        // TORNO-PERFIL-01: só quando há (arquivo antigo regrava igual)
        if (job.Bore is { } bore)
        {
            root["bore"] = CamJobJson.SegmentsToJson(bore.Segments);
        }

        if (job.FaceProfile is { } face)
        {
            root["faceProfile"] = CamJobJson.SegmentsToJson(face.Segments);
        }

        // campo opcional: arquivo sem ele (antigo ou sem fixação) abre com a fixação "não informada"
        if (job.Fixation is { } fx)
        {
            var o = new JsonObject { ["kind"] = LatheFixation.FileName(fx.Kind) };
            if (fx.GripDiameter is { } d)
            {
                o["gripDiameter"] = d;
            }

            if (fx.GripLength is { } l)
            {
                o["gripLength"] = l;
            }

            if (fx.StickOut is { } s)
            {
                o["stickOut"] = s;
            }

            // TORNO-T4: apoios só quando marcados (arquivo antigo regrava igual)
            if (fx.Tailstock)
            {
                o["tailstock"] = true;
            }

            if (fx.SteadyRest)
            {
                o["steadyRest"] = true;
            }

            // TORNO-PERFIL-02: frente da castanha e folga mínima só quando informadas
            if (fx.ChuckFrontZ is { } front)
            {
                o["chuckFrontZ"] = front;
            }

            if (fx.MinClearance is { } gap)
            {
                o["minClearance"] = gap;
            }

            root["fixation"] = o;
        }

        CamJobJson.WriteGroups(root, job); // CAM-TORNO-PADRAO-01: só quando existem
        var ops = new JsonArray();
        foreach (LatheOperationSpec s in job.Operations)
        {
            ops.Add(OpToJson(s));
        }

        root["operations"] = ops;
        return root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
    }

    private static JsonObject OpToJson(LatheOperationSpec s)
    {
        var o = new JsonObject
        {
            ["kind"] = s.Kind.ToString(),
            ["enabled"] = s.Enabled,
            ["label"] = s.Label,
            ["safeZ"] = s.SafeZ,
            ["safeDiameter"] = s.SafeDiameter,
            ["clearance"] = s.Clearance,
            ["tool"] = new JsonObject
            {
                ["number"] = s.Tool.Number,
                ["name"] = s.Tool.Name,
                ["surfaceSpeed"] = s.Tool.SurfaceSpeed,
                ["maxRpm"] = s.Tool.MaxRpm,
                ["rpm"] = s.Tool.Rpm,
            },
        };
        CamJobJson.WriteTree(o, s); // CAM-TORNO-PADRAO-01
        // TORNO-VINCULOS-01: só grava a ordem escolhida (trabalho antigo grava igual)
        if (s.ApproachOrder != LatheRapidOrder.Together)
        {
            o["approachOrder"] = s.ApproachOrder.ToString();
        }

        if (s.ExitOrder != LatheRapidOrder.Together)
        {
            o["exitOrder"] = s.ExitOrder.ToString();
        }

        // TORNO-FERR-01: a cópia da ferramenta do banco; cada chave só grava quando informada (trabalho antigo grava igual)
        LatheToolJson.Write(o["tool"]!.AsObject(), s.Tool);
        // TORNO-T1: campos que o usuário deixou vazios (nome da tela); o número guardado deles é 0 e nunca é usado
        if (s.MissingFields.Count > 0)
        {
            o["missing"] = new JsonArray([.. s.MissingFields.Select(f => (JsonNode)f)]);
        }

        if (s.Turning is { } t)
        {
            o["turning"] = new JsonObject
            {
                ["stockDiameter"] = t.StockDiameter,
                ["internal"] = t.Internal,
                ["rough"] = t.Rough,
                ["finish"] = t.Finish,
                ["depthOfCut"] = t.DepthOfCut,
                ["retract"] = t.Retract,
                ["allowanceR"] = t.AllowanceR,
                ["allowanceZ"] = t.AllowanceZ,
                ["roughFeed"] = t.RoughFeed,
                ["finishFeed"] = t.FinishFeed,
            };
            // TORNO-VINCULOS-01: só grava o prolongamento informado
            if (t.LeadIn != 0)
            {
                o["turning"]!["leadIn"] = t.LeadIn;
            }

            if (t.LeadOut != 0)
            {
                o["turning"]!["leadOut"] = t.LeadOut;
            }

            // TORNO-TNR-01: só grava quando há compensação (ausente = nenhuma, o arquivo antigo grava igual)
            if (t.Compensation != NoseCompensation.None)
            {
                o["turning"]!["compensation"] = NoseCompensations.Code(t.Compensation);
            }

            // TORNO-RESTO-01: só grava o que difere de antes (mergulhar, não só o resto): o arquivo antigo grava igual
            if (t.Undercut == LatheUndercut.Reach)
            {
                o["turning"]!["undercut"] = "alcance";
            }

            if (t.RestOnly)
            {
                o["turning"]!["restOnly"] = true;
            }

            // TORNO-PERFIL-01: só grava quando há trechos ou limites (perfil completo = arquivo igual ao de antes)
            if (t.Region is { IsFull: false } rg)
            {
                var region = new JsonObject();
                if (rg.From is { } from)
                {
                    region["from"] = from;
                }

                if (rg.To is { } to)
                {
                    region["to"] = to;
                }

                if (rg.ZFront is { } zf)
                {
                    region["zFront"] = zf;
                }

                if (rg.ZBack is { } zb)
                {
                    region["zBack"] = zb;
                }

                o["turning"]!["region"] = region;
            }

        }

        if (s.Facing is { } f)
        {
            o["facing"] = new JsonObject
            {
                ["stockDiameter"] = f.StockDiameter,
                ["innerDiameter"] = f.InnerDiameter,
                ["stockFaceZ"] = f.StockFaceZ,
                ["finalFaceZ"] = f.FinalFaceZ,
                ["depthOfCut"] = f.DepthOfCut,
                ["feed"] = f.Feed,
            };
        }

        if (s.Drill is { } d)
        {
            o["drill"] = new JsonObject { ["topZ"] = d.TopZ, ["bottomZ"] = d.BottomZ, ["peck"] = d.Peck, ["feed"] = d.Feed };
        }

        if (s.Thread is { } th)
        {
            o["thread"] = new JsonObject
            {
                ["internal"] = th.Internal,
                ["majorDiameter"] = th.MajorDiameter,
                ["pitch"] = th.Pitch,
                ["startZ"] = th.StartZ,
                ["endZ"] = th.EndZ,
                ["rpm"] = th.Rpm,
                ["height"] = th.Height,
                ["firstDepth"] = th.FirstDepth,
                ["minDepth"] = th.MinDepth,
                ["finishPasses"] = th.FinishPasses,
                ["allowance"] = th.Allowance,
                ["approach"] = th.Approach,
                ["overrun"] = th.Overrun,
            };
        }

        if (s.Groove is { } g)
        {
            o["groove"] = new JsonObject
            {
                ["internal"] = g.Internal,
                ["surfaceDiameter"] = g.SurfaceDiameter,
                ["bottomDiameter"] = g.BottomDiameter,
                ["zStart"] = g.ZStart,
                ["width"] = g.Width,
                ["toolWidth"] = g.ToolWidth,
                ["peck"] = g.Peck,
                ["feed"] = g.Feed,
                ["retract"] = g.Retract,
                ["allowance"] = g.Allowance,
                ["finish"] = g.Finish,
            };
        }

        if (s.FaceGroove is { } fg)
        {
            o["faceGroove"] = new JsonObject
            {
                ["outerDiameter"] = fg.OuterDiameter,
                ["innerDiameter"] = fg.InnerDiameter,
                ["faceZ"] = fg.FaceZ,
                ["bottomZ"] = fg.BottomZ,
                ["toolWidth"] = fg.ToolWidth,
                ["peck"] = fg.Peck,
                ["retract"] = fg.Retract,
                ["feed"] = fg.Feed,
                ["reducedFeed"] = fg.ReducedFeed,
                ["reducedFromDiameter"] = fg.ReducedFromDiameter,
                ["allowance"] = fg.Allowance,
                ["toolMinDiameter"] = fg.ToolMinDiameter,
                ["toolMaxDiameter"] = fg.ToolMaxDiameter,
            };
        }

        if (s.Parting is { } pt)
        {
            o["parting"] = new JsonObject
            {
                ["cutZ"] = pt.CutZ,
                ["startDiameter"] = pt.StartDiameter,
                ["finalDiameter"] = pt.FinalDiameter,
                ["toolWidth"] = pt.ToolWidth,
                ["feed"] = pt.Feed,
                ["reducedFeed"] = pt.ReducedFeed,
                ["reducedFromDiameter"] = pt.ReducedFromDiameter,
                ["peck"] = pt.Peck,
                ["retract"] = pt.Retract,
            };
        }

        return o;
    }

    public static LatheLoadResult FromJson(string text)
    {
        try
        {
            if (JsonNode.Parse(text) is not JsonObject root)
            {
                return new LatheLoadResult(null, "O arquivo não é um Trabalho de torno do Casillas CAM.");
            }

            string format = CamJobJson.Str(root, "format");
            if (format == "casillas-job")
            {
                return new LatheLoadResult(null, "Este trabalho é de fresa. Abra-o no botão Fresa da aba Trabalho.");
            }

            if (format != Format)
            {
                return new LatheLoadResult(null, "O arquivo não é um Trabalho de torno do Casillas CAM.");
            }

            int version = (int)CamJobJson.Num(root, "version");
            if (version > LatheJob.CurrentVersion)
            {
                return new LatheLoadResult(null, $"Este trabalho é de uma versão mais nova ({version}). Atualize o Casillas Code para abrir.");
            }

            if (version < 1)
            {
                return new LatheLoadResult(null, "Versão do trabalho inválida.");
            }

            var job = new LatheJob
            {
                Name = CamJobJson.Str(root, "name"),
                Dialect = CamJobJson.Enum<CamDialect>(CamJobJson.Str(root, "dialect"), "comando"),
                // chave ausente = vazio (TORNO-T1); arquivo antigo sempre traz as três
                ProgramNumber = root["programNumber"] is null ? null : (int)CamJobJson.Num(root, "programNumber"),
                WorkOffset = root["workOffset"] is null ? null : (int)CamJobJson.Num(root, "workOffset"),
                Coolant = root["coolant"] is null ? null : CamJobJson.Bool(root, "coolant"),
            };
            if (root["stock"] is JsonObject so)
            {
                double? Opt(string key) => so[key] is null ? null : CamJobJson.Num(so, key);
                bool tube = so["tube"] is not null && CamJobJson.Bool(so, "tube");
                var stock = new LatheJobStock(Opt("diameter"), Opt("length"), Opt("faceZ")) { Tube = tube, InnerDiameter = tube ? Opt("innerDiameter") : null };
                if (stock.Validate() is { } stockError)
                {
                    throw new CamJobJson.FormatException(stockError);
                }

                job.Stock = stock.IsEmpty ? null : stock;
            }

            if (root["zeroFace"] is not null)
            {
                string zf = CamJobJson.Str(root, "zeroFace");
                job.ZeroFace = LatheZero.FromFileName(zf) ?? throw new CamJobJson.FormatException($"Valor desconhecido de Z0: \"{zf}\".");
            }

            if (root["model"] is not null)
            {
                JsonObject mo = root["model"] as JsonObject ?? throw new CamJobJson.FormatException("Modelo 3D inválido no arquivo.");
                string axisName = CamJobJson.Str(mo, "axis");
                if (!Enum.TryParse(axisName, out RevolutionAxis axis) || !Enum.IsDefined(axis) || axisName.Length != 1)
                {
                    throw new CamJobJson.FormatException($"Eixo desconhecido do modelo 3D: \"{axisName}\".");
                }

                job.Model = new LatheModelSource(CamJobJson.Str(mo, "file"), axis, mo["flipped"] is not null && CamJobJson.Bool(mo, "flipped"));
            }

            if (root["profile"] is not null)
            {
                job.Profile = LatheProfile.From(CamJobJson.SegmentsFrom(root["profile"], "Perfil inválido no arquivo."), out string? error)
                    ?? throw new CamJobJson.FormatException(error ?? "Perfil inválido no arquivo.");
            }

            if (root["bore"] is not null)
            {
                job.Bore = LatheProfile.From(CamJobJson.SegmentsFrom(root["bore"], "Furo inválido no arquivo."), out string? error)
                    ?? throw new CamJobJson.FormatException(error ?? "Furo inválido no arquivo.");
            }

            if (root["faceProfile"] is not null)
            {
                // a face tem Z igual nas pontas: guarda como está (do contorno de fora para o furo)
                IReadOnlyList<Segment2> fs = CamJobJson.SegmentsFrom(root["faceProfile"], "Face inválida no arquivo.");
                job.FaceProfile = fs.Count > 0 ? new LatheProfile(fs) : throw new CamJobJson.FormatException("Face inválida no arquivo.");
            }

            // fixação estragada não impede de abrir (igual à fresa): fica "não informada" e vira aviso
            var warnings = new List<string>();
            if (root["fixation"] is not null)
            {
                try
                {
                    job.Fixation = FixationFrom(root["fixation"] as JsonObject ?? throw new CamJobJson.FormatException("formato inválido"));
                }
                catch (CamJobJson.FormatException ex)
                {
                    warnings.Add($"Fixação do arquivo ignorada ({ex.Message.TrimEnd('.')}): ficou como não informada.");
                }
            }

            foreach (JsonNode? on in CamJobJson.Arr(root, "operations"))
            {
                job.Operations.Add(OpFrom(on as JsonObject ?? throw new CamJobJson.FormatException("Operação inválida.")));
            }

            if (CamJobJson.ReadGroups(root, job) is { } groupNote)
            {
                warnings.Add(groupNote);
            }

            IReadOnlyList<string> problems = job.Validate();
            return problems.Count > 0 ? new LatheLoadResult(null, problems[0]) : new LatheLoadResult(job, null) { Warnings = warnings };
        }
        catch (JsonException)
        {
            return new LatheLoadResult(null, "O arquivo está corrompido (não é um JSON válido).");
        }
        catch (CamJobJson.FormatException ex)
        {
            return new LatheLoadResult(null, ex.Message);
        }
    }

    private static LatheFixation FixationFrom(JsonObject o)
    {
        string name = CamJobJson.Str(o, "kind");
        LatheFixationKind kind = LatheFixation.FromFileName(name) ?? throw new CamJobJson.FormatException($"Valor desconhecido de fixação: \"{name}\".");
        double? Opt(string key) => o[key] is null ? null : CamJobJson.Num(o, key);
        var f = new LatheFixation(kind, Opt("gripDiameter"), Opt("gripLength"), Opt("stickOut"))
        {
            Tailstock = o["tailstock"] is not null && CamJobJson.Bool(o, "tailstock"),
            SteadyRest = o["steadyRest"] is not null && CamJobJson.Bool(o, "steadyRest"),
            ChuckFrontZ = Opt("chuckFrontZ"),
            MinClearance = Opt("minClearance"),
        };
        return f.Validate() is { } error ? throw new CamJobJson.FormatException(error) : f;
    }

    private static LatheOperationSpec OpFrom(JsonObject o)
    {
        JsonObject t = CamJobJson.Obj(o, "tool");
        var spec = new LatheOperationSpec(
            CamJobJson.Enum<LatheOpKind>(CamJobJson.Str(o, "kind"), "operação"),
            LatheToolJson.Read(t, new LatheTool((int)CamJobJson.Num(t, "number"), CamJobJson.Str(t, "name"), CamJobJson.Num(t, "surfaceSpeed"), CamJobJson.Num(t, "maxRpm"), CamJobJson.Num(t, "rpm"))))
        {
            Enabled = CamJobJson.Bool(o, "enabled"),
            Label = CamJobJson.Str(o, "label"),
            SafeZ = CamJobJson.Num(o, "safeZ"),
            SafeDiameter = CamJobJson.Num(o, "safeDiameter"),
            Clearance = CamJobJson.Num(o, "clearance"),
            Group = CamJobJson.TreeInt(o, "grupo"),
            Color = CamJobJson.TreeInt(o, "cor"),
        };
        if (o["approachOrder"] is not null)
        {
            spec = spec with { ApproachOrder = CamJobJson.Enum<LatheRapidOrder>(CamJobJson.Str(o, "approachOrder"), "ordem da aproximação") };
        }

        if (o["exitOrder"] is not null)
        {
            spec = spec with { ExitOrder = CamJobJson.Enum<LatheRapidOrder>(CamJobJson.Str(o, "exitOrder"), "ordem da saída") };
        }

        if (o["missing"] is JsonArray missing)
        {
            spec = spec with { MissingFields = [.. missing.Select(m => m is JsonValue v && v.TryGetValue(out string? name) ? name : throw new CamJobJson.FormatException("Campo vazio inválido na operação."))] };
            // CAM-ROSCA-ROTACAO-01: rosca salva antes, com campo que não vale mais para ela
            spec = spec with { MissingFields = [.. spec.MissingFields.Where(f => !LatheJobInfo.IsUnusedField(spec.Kind, f))] };
        }

        if (o["turning"] is JsonObject tu)
        {
            spec = spec with
            {
                Turning = new TurningParams(
                    CamJobJson.Num(tu, "stockDiameter"), CamJobJson.Bool(tu, "internal"), CamJobJson.Bool(tu, "rough"), CamJobJson.Bool(tu, "finish"), spec.Clearance,
                    CamJobJson.Num(tu, "depthOfCut"), CamJobJson.Num(tu, "retract"), CamJobJson.Num(tu, "allowanceR"), CamJobJson.Num(tu, "allowanceZ"),
                    CamJobJson.Num(tu, "roughFeed"), CamJobJson.Num(tu, "finishFeed"))
                {
                    Compensation = tu["compensation"] is null ? NoseCompensation.None
                        : NoseCompensations.From(CamJobJson.Str(tu, "compensation")) ?? throw new CamJobJson.FormatException("Compensação do raio da ponta desconhecida."),
                    Region = tu["region"] is null ? null : RegionFrom(tu["region"] as JsonObject ?? throw new CamJobJson.FormatException("Trechos da operação inválidos no arquivo.")),
                    Undercut = tu["undercut"] is null ? LatheUndercut.Plunge
                        : CamJobJson.Str(tu, "undercut") switch
                        {
                            "alcance" => LatheUndercut.Reach,
                            "mergulhar" => LatheUndercut.Plunge,
                            _ => throw new CamJobJson.FormatException("Modo do rebaixo desconhecido."),
                        },
                    RestOnly = tu["restOnly"] is not null && CamJobJson.Bool(tu, "restOnly"),
                    LeadIn = tu["leadIn"] is null ? 0 : CamJobJson.Num(tu, "leadIn"),
                    LeadOut = tu["leadOut"] is null ? 0 : CamJobJson.Num(tu, "leadOut"),
                },
            };
        }

        if (o["facing"] is JsonObject f)
        {
            spec = spec with
            {
                Facing = new FacingSpec(CamJobJson.Num(f, "stockDiameter"), CamJobJson.Num(f, "innerDiameter"), CamJobJson.Num(f, "stockFaceZ"), CamJobJson.Num(f, "finalFaceZ"), CamJobJson.Num(f, "depthOfCut"), CamJobJson.Num(f, "feed")),
            };
        }

        if (o["drill"] is JsonObject d)
        {
            spec = spec with { Drill = new LatheDrillSpec(CamJobJson.Num(d, "topZ"), CamJobJson.Num(d, "bottomZ"), CamJobJson.Num(d, "peck"), CamJobJson.Num(d, "feed")) };
        }

        if (o["thread"] is JsonObject th)
        {
            spec = spec with
            {
                Thread = new ThreadingParams(
                    CamJobJson.Bool(th, "internal"), CamJobJson.Num(th, "majorDiameter"), CamJobJson.Num(th, "pitch"), CamJobJson.Num(th, "startZ"), CamJobJson.Num(th, "endZ"), CamJobJson.Num(th, "rpm"),
                    CamJobJson.Num(th, "height"), CamJobJson.Num(th, "firstDepth"), CamJobJson.Num(th, "minDepth"), (int)CamJobJson.Num(th, "finishPasses"), CamJobJson.Num(th, "allowance"),
                    CamJobJson.Num(th, "approach"), CamJobJson.Num(th, "overrun"), spec.Clearance),
            };
        }

        if (o["groove"] is JsonObject g)
        {
            spec = spec with
            {
                Groove = new GroovingParams(
                    CamJobJson.Bool(g, "internal"), CamJobJson.Num(g, "surfaceDiameter"), CamJobJson.Num(g, "bottomDiameter"), CamJobJson.Num(g, "zStart"), CamJobJson.Num(g, "width"), CamJobJson.Num(g, "toolWidth"),
                    CamJobJson.Num(g, "peck"), CamJobJson.Num(g, "feed"), CamJobJson.Num(g, "retract"), CamJobJson.Num(g, "allowance"), CamJobJson.Bool(g, "finish"), spec.Clearance),
            };
        }

        if (o["faceGroove"] is JsonObject fg)
        {
            spec = spec with
            {
                FaceGroove = new FaceGroovingParams(
                    CamJobJson.Num(fg, "outerDiameter"), CamJobJson.Num(fg, "innerDiameter"), CamJobJson.Num(fg, "faceZ"), CamJobJson.Num(fg, "bottomZ"),
                    CamJobJson.Num(fg, "toolWidth"), CamJobJson.Num(fg, "peck"), CamJobJson.Num(fg, "retract"), CamJobJson.Num(fg, "feed"),
                    CamJobJson.Num(fg, "reducedFeed"), CamJobJson.Num(fg, "reducedFromDiameter"), CamJobJson.Num(fg, "allowance"),
                    CamJobJson.Num(fg, "toolMinDiameter"), CamJobJson.Num(fg, "toolMaxDiameter"), spec.Clearance),
            };
        }

        if (o["parting"] is JsonObject pt)
        {
            spec = spec with
            {
                Parting = new PartingParams(
                    CamJobJson.Num(pt, "cutZ"), CamJobJson.Num(pt, "startDiameter"), CamJobJson.Num(pt, "finalDiameter"), CamJobJson.Num(pt, "toolWidth"),
                    CamJobJson.Num(pt, "feed"), CamJobJson.Num(pt, "reducedFeed"), CamJobJson.Num(pt, "reducedFromDiameter"),
                    CamJobJson.Num(pt, "peck"), CamJobJson.Num(pt, "retract"), spec.Clearance),
            };
        }

        return spec;
    }

    private static LatheRegion RegionFrom(JsonObject r)
    {
        static int? I(JsonObject o, string k) => o[k] is null ? null : (int)CamJobJson.Num(o, k);
        static double? D(JsonObject o, string k) => o[k] is null ? null : CamJobJson.Num(o, k);
        return new LatheRegion(I(r, "from"), I(r, "to"), D(r, "zFront"), D(r, "zBack"));
    }
}
