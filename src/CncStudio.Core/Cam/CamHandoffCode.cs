using System.Globalization;
using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Geometry;
using CncStudio.Core.Setup;
using CncStudio.Core.Simulation;

namespace CncStudio.Core.Cam;

/// <summary>Aviso do pacote do CAM no Code: o tipo (para a tela saber onde mostrar) e o texto. Nenhum bloqueia a simulação.</summary>
public sealed record HandoffNotice(HandoffNoticeKind Kind, string Text);

/// <summary>Os 8 avisos do CAM-13 PR 2, na ordem do handoff.</summary>
public enum HandoffNoticeKind { ProgramChanged, StockDiffers, ToolDiameter, WorkOffset, StepStock, NoStock, FutureVersion, Unreadable }

/// <summary>
/// Regras de "quem vale" quando o Code recebe o pacote do CAM (CAM-13 PR 2, decisões do Igor de 08/11). O texto do G-code nunca muda,
/// o setup não sobe de versão e a tabela geral de ferramentas e a de zeros não são alteradas.
/// <list type="bullet">
/// <item>Bruto: o do CAM só preenche o setup vazio; setup já informado e diferente: aviso, nada sobrescrito.</item>
/// <item>Ferramentas: o Ø do CAM vale neste programa (depois do setup do programa, antes da tabela geral); conflito com a tabela: aviso.</item>
/// <item>Tabela de zeros: G5x do programa diferente de zero só gera aviso.</item>
/// </list>
/// </summary>
public static class CamHandoffCode
{
    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>Aviso 1 (fixo): o mesmo texto de <see cref="CamHandoff.MismatchWarning"/>.</summary>
    public const string ProgramChangedText = CamHandoff.MismatchWarning;

    public const string NoStockText = "O CAM não informou o bruto (não definido ou incompleto). O simulador usa o bruto automático.";

    private static string N(double v) => v.ToString("0.###", Br);

    /// <summary>Nome do programa enviado ao Code: Siemens com .mpf (o Code abre como Siemens), Fanuc com .nc.</summary>
    public static string ProgramFileName(string baseName, CamDialect dialect) => baseName + (dialect == CamDialect.Siemens ? ".mpf" : ".nc");

    /// <summary>Dialeto do Code para o controle do pacote.</summary>
    public static Dialect DialectOf(CamHandoff p) => p.Controller == CamDialect.Siemens ? Dialect.Siemens : Dialect.Fanuc;

    /// <summary>
    /// Bruto do pacote como bruto do setup (mesma convenção, campo a campo). STEP ou sem bruto: null (o simulador usa o automático).
    /// Material vazio: o CAM não informa material e nada é suposto (o "Aço" do setup novo não entra).
    /// </summary>
    public static SetupStock? ToSetupStock(HandoffStock? s) => s switch
    {
        null or { Kind: HandoffStockKind.Step } => null,
        { Kind: HandoffStockKind.Prism } => new SetupStock
        {
            Kind = SetupStockKind.Prism, X = s.X, Y = s.Y, Z = s.Z, Width = s.Width, Depth = s.Depth, Height = s.Height, Material = "",
        },
        _ => new SetupStock
        {
            Kind = s.Kind == HandoffStockKind.Tube ? SetupStockKind.Tube : SetupStockKind.Round,
            Axis = s.Axis switch { StockAxis.X => SetupAxis.X, StockAxis.Y => SetupAxis.Y, _ => SetupAxis.Z },
            X = s.X, Y = s.Y, Z = s.Z, Height = s.Height, Diameter = s.Diameter,
            // o campo existe no setup com padrão 40; no redondo não é usado, então fica o do setup novo
            InnerDiameter = s.Kind == HandoffStockKind.Tube ? s.InnerDiameter : new SetupStock().InnerDiameter,
            Material = "",
        },
    };

    /// <summary>Mesmo bruto (forma, eixo, posição e medidas que a forma usa; o material não conta).</summary>
    public static bool SameStock(SetupStock a, SetupStock b)
    {
        static bool Eq(double x, double y) => Math.Abs(x - y) < 1e-6;
        if (a.Kind != b.Kind || !Eq(a.X, b.X) || !Eq(a.Y, b.Y) || !Eq(a.Z, b.Z) || !Eq(a.Height, b.Height))
        {
            return false;
        }

        return a.Kind == SetupStockKind.Prism
            ? Eq(a.Width, b.Width) && Eq(a.Depth, b.Depth)
            : a.Axis == b.Axis && Eq(a.Diameter, b.Diameter) && (a.Kind != SetupStockKind.Tube || Eq(a.InnerDiameter, b.InnerDiameter));
    }

    /// <summary>Descrição curta do bruto para o aviso: "prisma 90 × 70 × 26 mm, canto X −45 Y −35 Z −5".</summary>
    public static string Describe(SetupStock s)
    {
        string where = $"X {N(s.X)} Y {N(s.Y)} Z {N(s.Z)}";
        string axis = s.Axis == SetupAxis.Z ? "" : $", eixo {s.Axis}";
        return s.Kind switch
        {
            SetupStockKind.Prism => $"prisma {N(s.Width)} × {N(s.Depth)} × {N(s.Height)} mm, canto {where}",
            SetupStockKind.Tube => $"tubo Ø{N(s.Diameter)}/Ø{N(s.InnerDiameter)} × {N(s.Height)} mm{axis}, em {where}",
            _ => $"redondo Ø{N(s.Diameter)} × {N(s.Height)} mm{axis}, em {where}",
        };
    }

    /// <summary>
    /// Preenche o bruto do setup com o do CAM só quando não há bruto informado: nem setup salvo com bruto, nem comentário (BRUTO ...) no
    /// texto diferente do CAM (decisão do Igor de 08/11: setup → comentário → CAM → automático). DESK-01: o CAM escreve o próprio
    /// comentário; comentário com as mesmas medidas do CAM deixa entrar o bruto do CAM (que tem a posição exata). Nunca sobrescreve.
    /// </summary>
    public static bool FillStock(MachiningSetup setup, CamHandoff? p, string programText)
    {
        if (setup.Stock is not null || ToSetupStock(p?.Stock) is not { } cam
            || (CommentStock(programText) is { } comment && !SameAsComment(cam, comment, programText)))
        {
            return false;
        }

        setup.Stock = cam;
        return true;
    }

    /// <summary>
    /// DESK-01: placa do torno no setup a partir da fixação do CAM, só quando o setup não tem fixação: castanhas abertas no Ø preso, o
    /// comprimento preso e o contraponto. Devolve se preencheu. Nunca sobrescreve.
    /// </summary>
    public static bool FillLatheFixture(MachiningSetup setup, CamHandoff? p)
    {
        if (setup.Fixtures.Count > 0 || p is not { Machine: CamHandoff.Lathe, LatheGrip: { } g })
        {
            return false;
        }

        double? bar = p.Stock is { Kind: HandoffStockKind.Round or HandoffStockKind.Tube } s ? s.Diameter : null;
        var chuck = new SetupFixture
        {
            Kind = SetupFixtureKind.ThreeJawChuck, Name = "Placa (do CAM)",
            JawOpening = g.GripDiameter ?? bar ?? 0, GripLength = g.GripLength, Tailstock = g.Tailstock ? true : null,
        };
        chuck.Width = Math.Max(160, chuck.JawOpening * 2.2);
        chuck.Height = Math.Max(40, chuck.Width * 0.3);
        setup.Fixtures.Add(chuck);
        return true;
    }

    /// <summary>
    /// DESK-01: setup para um envio novo do CAM: sem o bruto salvo (o do CAM entra pelo <see cref="FillStock"/>) quando o CAM mandou
    /// bruto, e sem a fixação salva no torno quando o CAM mandou a fixação do torno (entra pelo <see cref="FillLatheFixture"/>).
    /// Ferramentas, material e o resto ficam. Devolve uma cópia.
    /// </summary>
    public static MachiningSetup FreshFromCam(MachiningSetup setup, CamHandoff p)
    {
        MachiningSetup copy = setup.Clone();
        if (ToSetupStock(p.Stock) is not null)
        {
            copy.Stock = null;
        }

        if (p is { Machine: CamHandoff.Lathe, LatheGrip: not null })
        {
            copy.Fixtures.Clear();
        }

        return copy;
    }

    /// <summary>
    /// BANCO-01: "Atualizar o banco": as ferramentas do banco com o F das ferramentas do pacote e outro Ø passam a ter o Ø que o CAM
    /// usou, marcadas "a conferir" (o resto do cadastro fica). Ferramenta sem F ou F fora do banco não entra. Null = nada a mudar.
    /// </summary>
    public static ToolBank? BankWithCamDiameters(ToolBank? bank, CamHandoff? p)
    {
        if (bank is null || p?.Machine == CamHandoff.Lathe)
        {
            return null;
        }

        ToolBank result = bank;
        foreach (HandoffTool t in (p?.Tools ?? []).Where(t => t.Diameter > 0 && t.F is not null))
        {
            double d = t.Diameter;
            if (result.Tools.FirstOrDefault(x => x.Number == t.F) is { } b && (b.Diameter is not { } old || Math.Abs(old - d) > 1e-6))
            {
                result = result.With(b with { Diameter = d, ToCheck = true });
            }
        }

        return ReferenceEquals(result, bank) ? null : result;
    }

    /// <summary>Bruto do comentário (BRUTO ...) do texto, como o simulador da fresa o lê; null se não há.</summary>
    private static Stock? CommentStock(string programText) => SetupBinding.FromProgramComments(programText, MachineKind.Mill, Bounds3.Empty);

    /// <summary>
    /// O comentário descreve o mesmo bruto do CAM? O comentário só diz forma e medidas (a posição é a do programa), então compara a
    /// forma e as medidas (DESK-01: prisma, redondo, tubo e sextavado, pela leitura de <see cref="ProgramStock"/>).
    /// </summary>
    private static bool SameAsComment(SetupStock cam, Stock comment, string programText)
    {
        static bool Eq(double x, double y) => Math.Abs(x - y) < 1e-3;
        if (ProgramStock.Read(programText, MachineKind.Mill, Bounds3.Empty) is not { } read)
        {
            return cam.Kind == SetupStockKind.Prism
                && Eq(cam.Width, comment.MaxX - comment.MinX) && Eq(cam.Depth, comment.MaxY - comment.MinY) && Eq(cam.Height, comment.MaxZ - comment.MinZ);
        }

        bool lying = cam.Kind is SetupStockKind.Round or SetupStockKind.Tube && cam.Axis != SetupAxis.Z;
        return !lying && cam.Kind == read.Kind && Eq(cam.Height, read.Height) && cam.Kind switch
        {
            SetupStockKind.Prism => Eq(cam.Width, read.Width) && Eq(cam.Depth, read.Depth),
            SetupStockKind.Tube => Eq(cam.Diameter, read.Diameter) && Eq(cam.InnerDiameter, read.InnerDiameter),
            SetupStockKind.Hexagon => Eq(cam.Width, read.Width),
            _ => Eq(cam.Diameter, read.Diameter),
        };
    }

    /// <summary>O bruto do setup é o do CAM (etiqueta "do CAM")? Editar o bruto tira a etiqueta.</summary>
    public static bool StockFromCam(MachiningSetup setup, CamHandoff? p) =>
        setup.Stock is { } s && ToSetupStock(p?.Stock) is { } cam && SameStock(s, cam);

    /// <summary>Ø do CAM por T, para este programa (a tabela geral não muda).</summary>
    public static IReadOnlyDictionary<int, double> Diameters(CamHandoff? p) =>
        (p?.Tools ?? []).Where(t => t.Diameter > 0).GroupBy(t => t.Number).ToDictionary(g => g.Key, g => g.First().Diameter);

    /// <summary>
    /// Ø do CAM antes da tabela geral. Chamar antes de <see cref="SetupBinding.ApplyTo"/>: a ordem fica setup do programa → CAM → tabela
    /// → comentário → padrão.
    /// </summary>
    public static MachineSettings ApplyDiameters(MachineSettings settings, CamHandoff? p)
    {
        IReadOnlyDictionary<int, double> cam = Diameters(p);
        if (cam.Count == 0)
        {
            return settings;
        }

        Func<int, double>? table = settings.ToolDiameterOf;
        return settings with { ToolDiameterOf = tool => cam.TryGetValue(tool, out double d) ? d : table?.Invoke(tool) ?? 0 };
    }

    /// <summary>
    /// Perfil de corte de uma ferramenta do pacote (UX-04h C2, opção (a) do Igor, sem <see cref="SetupTool"/>): esférica → ponta
    /// esférica; toroidal ou facear com raio de canto → toroidal (UX-04h D5); broca ou broca de centro com ângulo da ponta → cone
    /// (UX-04h D5). Tipo ausente, outro tipo (macho, alargador, mandrilhadora, topo), campo que falta ou valor fora da faixa: null (o chamador segue no topo reto
    /// genérico). <paramref name="diameter"/> é o Ø efetivo do programa; nenhum valor é deduzido.
    /// </summary>
    public static ToolProfile? ProfileOf(HandoffTool tool, double diameter)
    {
        if (diameter > 0 && tool.Type == CamHandoff.VCutterType)
        {
            // OPS-A-02: fresa em V do Chanfro (ponta afiada, ângulo digitado na operação)
            return tool.TipAngle is { } v && v > 0 && v < 180 ? new ToolProfile(ToolTipShape.Cone, diameter / 2, TipAngle: v) : null;
        }

        if (!(diameter > 0) || tool.Type is not { } code || BankToolTypes.FromCode(code) is not { } type)
        {
            return null;
        }

        double r = diameter / 2;
        return type switch
        {
            BankToolType.BallEndMill => new ToolProfile(ToolTipShape.Ball, r),
            BankToolType.BullNoseEndMill or BankToolType.FaceMill when tool.CornerRadius is { } rc && rc >= 0 && rc <= r =>
                new ToolProfile(ToolTipShape.BullNose, r, rc),
            BankToolType.Drill or BankToolType.CenterDrill when tool.TipAngle is { } a && a > 0 && a < 180 => new ToolProfile(ToolTipShape.Cone, r, TipAngle: a),
            _ => null,
        };
    }

    /// <summary>
    /// Perfil por T (e Ø efetivo) vindo do pacote, para <see cref="SimulationFactory.MillProfiles"/>; a ferramenta de cada T é a mesma
    /// que dá o Ø (<see cref="Diameters"/>: a primeira com Ø). Null = sem pacote (nada muda).
    /// </summary>
    public static Func<int, double, ToolProfile?>? PackageProfiles(CamHandoff? p)
    {
        if (p is null)
        {
            return null;
        }

        Dictionary<int, HandoffTool> tools = p.Tools.Where(t => t.Diameter > 0).GroupBy(t => t.Number).ToDictionary(g => g.Key, g => g.First());
        return (tool, diameter) => tools.TryGetValue(tool, out HandoffTool? t) ? ProfileOf(t, diameter) : null;
    }

    /// <summary>
    /// Ø do banco ativo da fresa para cada T do programa, para o aviso 3: o T do pacote leva ao F e o F à ferramenta do banco
    /// (BANCO-T-01: o número do armário não é o T). 0 = ferramenta sem F, F fora do banco, sem Ø ou sem banco (nada a avisar). Inativa conta.
    /// </summary>
    public static Func<int, double> BankDiameterOf(ToolBank? activeMillBank, CamHandoff? p)
    {
        var d = new Dictionary<int, double>();
        // TORNO-BANCO-01: o F do torno é do banco do torno, não do armário da fresa: nada a comparar
        foreach (HandoffTool t in p is { Machine: not CamHandoff.Lathe } ? p.Tools : [])
        {
            if (t.F is { } f && activeMillBank?.Tools.FirstOrDefault(x => x.Number == f)?.Diameter is { } diameter)
            {
                d.TryAdd(t.Number, diameter);
            }
        }

        return t => d.TryGetValue(t, out double v) ? v : 0;
    }

    /// <summary>
    /// Avisos que valem agora (recalcular a cada mudança do texto, do setup ou do banco). <paramref name="readWarning"/> é o aviso da
    /// leitura do arquivo ao lado (versão nova ou ilegível); <paramref name="tableDiameterOf"/> é o Ø do banco ativo da fresa
    /// (<see cref="BankDiameterOf"/>) e devolve 0 para T fora dele.
    /// </summary>
    public static IReadOnlyList<HandoffNotice> Notices(CamHandoff? p, string? readWarning, MachiningSetup? setup, string programText,
        Func<int, double> tableDiameterOf, IReadOnlyDictionary<int, Point3> workOffsets)
    {
        var list = new List<HandoffNotice>();
        if (readWarning is not null)
        {
            HandoffNoticeKind kind = readWarning == CamHandoffJson.FutureWarning ? HandoffNoticeKind.FutureVersion : HandoffNoticeKind.Unreadable;
            list.Add(new HandoffNotice(kind, readWarning));
        }

        if (p is null)
        {
            return list;
        }

        if (!p.Matches(programText))
        {
            list.Add(new HandoffNotice(HandoffNoticeKind.ProgramChanged, ProgramChangedText));
        }

        if (p.Stock is { Kind: HandoffStockKind.Step } step)
        {
            list.Add(new HandoffNotice(HandoffNoticeKind.StepStock, StepText(step)));
        }
        else if (ToSetupStock(p.Stock) is not { } cam)
        {
            list.Add(new HandoffNotice(HandoffNoticeKind.NoStock, NoStockText));
        }
        else if (setup?.Stock is { } informed ? !SameStock(informed, cam) : CommentStock(programText) is { } comment && !SameAsComment(cam, comment, programText))
        {
            list.Add(new HandoffNotice(HandoffNoticeKind.StockDiffers,
                $"Este programa já tem um bruto informado no Code. O bruto do CAM ({Describe(cam)}) é diferente e não foi aplicado."));
        }

        foreach ((int t, double d) in Diameters(p).OrderBy(kv => kv.Key))
        {
            double table = tableDiameterOf(t);
            if (table > 0 && Math.Abs(table - d) > 1e-6)
            {
                list.Add(new HandoffNotice(HandoffNoticeKind.ToolDiameter,
                    $"T{t}: o CAM usou Ø {N(d)} mm e o banco tem Ø {N(table)} mm. Neste programa vale o do CAM; o banco não foi alterado."));
            }
        }

        if (p.WorkOffset is { } g && workOffsets.TryGetValue(g, out Point3 o) && (o.X != 0 || o.Y != 0 || o.Z != 0))
        {
            list.Add(new HandoffNotice(HandoffNoticeKind.WorkOffset,
                $"A tabela de zeros da máquina tem G{g} diferente de zero ({N(o.X)}, {N(o.Y)}, {N(o.Z)}). A trajetória fica deslocada em relação ao bruto."));
        }

        return list;
    }

    private static string StepText(HandoffStock s)
    {
        string name = s.StepPath is { } path ? CamJobStock.FileNameOf(path) : "sem nome";
        string size = s.StepSummary is { } b
            ? $"{N(b.SizeX)} × {N(b.SizeY)} × {N(b.SizeZ)} mm, {(b.Volume / 1000).ToString("0.##", Br)} cm³"
            : "sem resumo";
        return $"O bruto do CAM é um STEP ({name}, {size}). O simulador não desenha bruto em STEP.";
    }
}

/// <summary>
/// O pacote no disco, ao lado do programa: <c>PECA.nc.casillas-cam</c> (o nome inteiro do programa mais a extensão). Só nasce quando o
/// programa é salvo no Code; "Enviar ao Code" mantém o pacote na memória da aba. Um Code antigo ignora o arquivo.
/// </summary>
public static class CamHandoffFile
{
    public static string PathFor(string programPath) => CamHandoff.FileNameFor(programPath);

    /// <summary>Lê o pacote ao lado do programa. Sem arquivo: (null, null), o programa abre como hoje. Nunca lança exceção.</summary>
    public static HandoffReadResult Read(string programPath)
    {
        string path = PathFor(programPath);
        try
        {
            return File.Exists(path) ? CamHandoffJson.Parse(File.ReadAllText(path)) : new HandoffReadResult(null, null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new HandoffReadResult(null, CamHandoffJson.InvalidWarning);
        }
    }

    /// <summary>Grava o pacote ao lado do programa (o hash continua o do programa que o CAM gerou).</summary>
    public static void Write(string programPath, CamHandoff p) => File.WriteAllText(PathFor(programPath), CamHandoffJson.ToJson(p));
}
