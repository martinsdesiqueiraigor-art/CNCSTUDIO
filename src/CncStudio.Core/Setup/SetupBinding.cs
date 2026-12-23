using CncStudio.Core.Execution;
using CncStudio.Core.Geometry;
using CncStudio.Core.Simulation;

namespace CncStudio.Core.Setup;

/// <summary>De onde veio o bruto usado na simulação e nos relatórios.</summary>
public enum StockSource
{
    /// <summary>Bruto informado no setup do programa.</summary>
    Setup,

    /// <summary>Lido do comentário do programa, ex.: "(BRUTO 100 X 80 X 20)".</summary>
    Comment,

    /// <summary>Nenhum informado: a simulação calcula pela trajetória.</summary>
    Automatic,
}

/// <summary>Bruto efetivo e a origem dele (Stock null quando automático).</summary>
public sealed record EffectiveStockResult(Stock? Stock, StockSource Source);

/// <summary>
/// Liga o setup ao resto do Core. É o único lugar que decide de onde vêm o bruto e o diâmetro
/// das ferramentas, para a web e o desktop chegarem sempre ao mesmo resultado.
/// </summary>
public static class SetupBinding
{
    /// <summary>
    /// Bruto do setup no formato da simulação. Fresa: prisma vira bloco; redondo e tubo viram
    /// o bloco que os envolve (a simulação 2,5D trabalha com bloco). Torno: redondo e tubo viram
    /// barra com a face no topo; prisma no torno não tem equivalente (null).
    /// </summary>
    public static Stock? ToStock(this SetupStock stock, MachineKind machine)
    {
        if (stock.Validate() is not null)
        {
            return null;
        }

        if (machine == MachineKind.Lathe)
        {
            // WEB-01 S6: barra quadrada, retangular ou sextavada começa no raio do canto; a seção fica para o desenho
            return stock.Kind switch
            {
                SetupStockKind.Prism => SectionBar(new LatheBarSection(LatheBarShape.Rectangle, stock.Width, stock.Depth), stock),
                SetupStockKind.Hexagon => SectionBar(new LatheBarSection(LatheBarShape.Hexagon, stock.Width, stock.Width), stock),
                // WEB-04: tubo no torno começa com o furo (antes era barra maciça)
                SetupStockKind.Tube => Stock.Bar(stock.Diameter, stock.Height, stock.Top) with { BoreDiameter = stock.InnerDiameter },
                _ => Stock.Bar(stock.Diameter, stock.Height, stock.Top),
            };
        }

        Bounds3 box = stock.Extent;
        return Stock.Block(box.Min.X, box.Max.X, box.Min.Y, box.Max.Y, box.Min.Z, box.Max.Z);
    }

    private static Stock SectionBar(LatheBarSection section, SetupStock stock) =>
        Stock.Bar(section.Circumradius * 2, stock.Height, stock.Top) with { Section = section };

    /// <summary>Bruto da simulação → bruto do setup (fresa: prisma; torno: redondo no eixo).</summary>
    public static SetupStock FromStock(Stock stock, string material = "Aço") => stock.Machine == MachineKind.Lathe
        ? new SetupStock
        {
            Kind = SetupStockKind.Round, X = 0, Y = 0, Z = stock.MinZ, Height = stock.Length, Diameter = stock.Diameter, Material = material,
        }
        : new SetupStock
        {
            Kind = SetupStockKind.Prism, X = stock.MinX, Y = stock.MinY, Z = stock.MinZ,
            Width = stock.MaxX - stock.MinX, Depth = stock.MaxY - stock.MinY, Height = stock.MaxZ - stock.MinZ, Material = material,
        };

    /// <summary>
    /// Bruto que vale para o programa. Precedência: setup salvo → comentário (BRUTO ...) → automático.
    /// Um bruto do setup que não serve para a máquina (prisma no torno) é ignorado.
    /// </summary>
    public static EffectiveStockResult EffectiveStock(MachiningSetup? setup, MachineKind machine, string programText, Bounds3 cutting)
    {
        if (setup?.Stock?.ToStock(machine) is { } fromSetup)
        {
            return new EffectiveStockResult(fromSetup, StockSource.Setup);
        }

        if (FromProgramComments(programText, machine, cutting) is { } fromComment)
        {
            return new EffectiveStockResult(fromComment, StockSource.Comment);
        }

        return new EffectiveStockResult(null, StockSource.Automatic);
    }

    /// <summary>Primeiro comentário do programa que descreve um bruto.</summary>
    public static Stock? FromProgramComments(string programText, MachineKind machine, Bounds3 cutting)
    {
        foreach (string line in (programText ?? "").Split('\n'))
        {
            if (Stock.FromComment(line, machine, cutting) is { } stock)
            {
                return stock;
            }
        }

        return null;
    }

    /// <summary>Bruto que envolve o corte com 2 mm de folga (topo em Z0 na fresa, face no maior Z no torno).</summary>
    public static Stock FitToPath(MachineKind machine, Bounds3 cutting)
    {
        Bounds3 b = cutting.IsEmpty ? Bounds3.Empty.Include(Point3.Origin) : cutting;
        const double margin = 2;
        return machine == MachineKind.Lathe
            ? Stock.Bar(Math.Round((Math.Abs(b.Max.X) + margin) * 2, 1), Math.Round(Math.Max(1, b.Max.Z - b.Min.Z + margin), 1), Math.Max(0, b.Max.Z))
            : Stock.Block(b.Min.X - margin, b.Max.X + margin, b.Min.Y - margin, b.Max.Y + margin, Math.Min(b.Min.Z, 0) - margin, 0);
    }

    /// <summary>
    /// WEB-01 S1: aviso quando o bruto salvo no setup é diferente do bruto do comentário do programa (BRUTO ...). A simulação usa o do
    /// setup; um bruto trocado por engano faz rápidos (G00) "encostarem no material" sem o programa estar errado. Null = sem setup, sem
    /// comentário ou iguais (até 0,01 mm).
    /// </summary>
    public static string? StockMismatch(MachiningSetup? setup, MachineKind machine, string programText, Bounds3 cutting)
    {
        if (setup?.Stock?.ToStock(machine) is not { } fromSetup || FromProgramComments(programText, machine, cutting) is not { } fromComment)
        {
            return null;
        }

        static bool Same(double a, double b) => Math.Abs(a - b) <= 0.01;
        bool same = machine == MachineKind.Lathe
            ? fromSetup.Section == fromComment.Section && Same(fromSetup.Diameter, fromComment.Diameter) && Same(fromSetup.Length, fromComment.Length)
              && Same(fromSetup.MaxZ, fromComment.MaxZ)
            : Same(fromSetup.MinX, fromComment.MinX) && Same(fromSetup.MaxX, fromComment.MaxX) && Same(fromSetup.MinY, fromComment.MinY)
              && Same(fromSetup.MaxY, fromComment.MaxY) && Same(fromSetup.MinZ, fromComment.MinZ) && Same(fromSetup.MaxZ, fromComment.MaxZ);
        return same ? null
            : $"O bruto do setup ({Describe(fromSetup)}) é diferente do comentário do programa ({Describe(fromComment)}). A simulação usa o do setup: confira no Setup.";
    }

    /// <summary>
    /// WEB-02: o setup que a web simula. Com comentário de bruto no programa, o comentário manda (na posição do programa,
    /// <see cref="ProgramStock"/>), a não ser que o setup tenha "Outro bruto" escolhido de propósito
    /// (<see cref="SetupStock.OverridesProgram"/>). Sem comentário, o setup como está. Devolve uma cópia; o original não muda.
    /// </summary>
    public static MachiningSetup ProgramFirst(MachiningSetup? setup, MachineKind machine, string programText, Bounds3 cutting)
    {
        MachiningSetup copy = setup?.Clone() ?? MachiningSetup.CreateDefault("");
        ApplyProgramStock(copy, machine, programText, cutting);
        if (machine == MachineKind.Lathe)
        {
            ApplyProgramInsertCodes(copy, programText);
        }

        return copy;
    }

    private static void ApplyProgramStock(MachiningSetup copy, MachineKind machine, string programText, Bounds3 cutting)
    {
        if (copy.Stock is { OverridesProgram: true } || ProgramStock.Read(programText, machine, cutting) is not { } fromProgram)
        {
            return;
        }

        // DESK-01: o mesmo bruto (forma e medidas) já no setup, como o que veio do CAM com a posição exata, fica como está
        // SIM-TORNO-01: no torno, "EM Z1" no comentário diz a posição da face e vale por cima da que ficou guardada
        if (copy.Stock is { } saved && SameShape(saved, fromProgram) && !(machine == MachineKind.Lathe && ProgramStock.GivesLatheFace(programText)))
        {
            return;
        }

        fromProgram.Material = copy.Stock?.Material ?? fromProgram.Material;
        copy.Stock = fromProgram;
    }

    /// <summary>
    /// WEB-FERR-ISO-01: código ISO da pastilha e código do suporte do cabeçalho do programa do CAM ("FERRAMENTA T1 DESBASTE-EXTERNO
    /// DCMT11T308 ... SUP SDJCR2525M11"), só para o desenho. O setup manda: a ferramenta de torneamento do setup sem código recebe o
    /// do programa. AVISOS-01: T de torno que o setup não tem entra com o tipo e as medidas da linha FERRAMENTA (bedame, rosca,
    /// barra interna, raio da ponta), para o .exe e a web simularem igual; broca fica como está.
    /// </summary>
    private static void ApplyProgramInsertCodes(MachiningSetup copy, string programText)
    {
        if (Cam.CamHandoffProgram.Read(programText) is not { } handoff)
        {
            return;
        }

        foreach (Cam.HandoffTool t in handoff.Tools)
        {
            SetupTool? own = copy.Tools.FirstOrDefault(s => s.Number == t.Number);
            if (own is null)
            {
                // AVISOS-01: T que o setup não tem entra pelo cabeçalho com o tipo dele (bedame com a largura L, rosca, barra
                // interna), para a simulação cortar igual no .exe e na web. Broca fica fora: o corte dela já vem do diâmetro da análise.
                if (t.Number is >= 1 and <= 9999 && ProgramSetupHeader.FromHeader(t) is { IsLathe: true } fromHeader)
                {
                    copy.Tools.Add(fromHeader);
                }

                continue;
            }

            ToolKind? kind = t.Type is { } type && Cam.BankToolTypes.FromCode(type) is { } bankType ? Cam.BankToolTypes.ToToolKind(bankType) : null;
            if (t.IsoCode is not null && kind is ToolKind.TurnExternal or ToolKind.TurnInternal
                && own.Kind is ToolKind.TurnExternal or ToolKind.TurnInternal && own.IsoCode is null)
            {
                own.IsoCode = t.IsoCode;
                own.HolderCode ??= t.Holder;
            }

            // CODE-ROSCA-01: a rosca do setup sem suporte recebe o suporte e a pastilha do cabeçalho (só desenho)
            if (kind is ToolKind.ThreadExternal or ToolKind.ThreadInternal && own.Kind == kind && own.HolderCode is null && t.Holder is not null)
            {
                own.HolderCode = t.Holder;
                own.IsoCode ??= Scene.ThreadHolder.InsertSizeOf(t.IsoCode) is not null ? t.IsoCode : null;
            }
        }
    }

    /// <summary>DESK-01: mesma forma e medidas (a posição não conta), com folga de 0,001 mm.</summary>
    public static bool SameShape(SetupStock a, SetupStock b)
    {
        static bool Eq(double x, double y) => Math.Abs(x - y) < 1e-3;
        bool axisA = a.IsRound && a.Axis != SetupAxis.Z, axisB = b.IsRound && b.Axis != SetupAxis.Z;
        return a.Kind == b.Kind && axisA == axisB && Eq(a.Height, b.Height) && a.Kind switch
        {
            SetupStockKind.Prism => Eq(a.Width, b.Width) && Eq(a.Depth, b.Depth),
            SetupStockKind.Hexagon => Eq(a.Width, b.Width),
            SetupStockKind.Tube => Eq(a.Diameter, b.Diameter) && Eq(a.InnerDiameter, b.InnerDiameter),
            _ => Eq(a.Diameter, b.Diameter),
        };
    }

    /// <summary>
    /// WEB-02: aviso fixo quando a web simula "Outro bruto" e o programa tem comentário de bruto (null = segue o programa ou não há
    /// comentário).
    /// </summary>
    public static string? OverrideNote(MachiningSetup? setup, MachineKind machine, string programText, Bounds3 cutting)
    {
        if (setup?.Stock is not { OverridesProgram: true } informed || informed.ToStock(machine) is not { } fromSetup
            || ProgramStock.Read(programText, machine, cutting)?.ToStock(machine) is not { } fromComment)
        {
            return null;
        }

        return $"Simulando com outro bruto ({Describe(fromSetup)}), não com o do programa ({Describe(fromComment)}). Para seguir o programa: Setup → Bruto → Do programa.";
    }

    /// <summary>Bruto em texto curto: "Ø50 × 70, face em Z 0" no torno; "100 × 80 × 20" na fresa.</summary>
    public static string Describe(Stock stock)
    {
        // a web roda sem tabelas de cultura (InvariantGlobalization): vírgula à mão
        static string N(double v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');
        return stock.Machine == MachineKind.Lathe
            ? (stock.Section is { } sec ? sec.Describe() : $"Ø{N(stock.Diameter)}") + $" × {N(stock.Length)}, face em Z {N(stock.MaxZ)}"
            : $"{N(stock.MaxX - stock.MinX)} × {N(stock.MaxY - stock.MinY)} × {N(stock.MaxZ - stock.MinZ)}";
    }

    /// <summary>Sugestão de bruto para quem vai informar um: do comentário, se houver; senão, pela trajetória.</summary>
    public static Stock SuggestStock(MachineKind machine, string programText, Bounds3 cutting) =>
        FromProgramComments(programText, machine, cutting) ?? FitToPath(machine, cutting);

    /// <summary>Perfil de corte da ferramenta do setup, para a remoção de material.</summary>
    public static ToolProfile ToProfile(this SetupTool tool) => tool.Kind switch
    {
        ToolKind.BallEndMill => new ToolProfile(ToolTipShape.Ball, tool.Radius),
        ToolKind.BullNoseEndMill => new ToolProfile(ToolTipShape.BullNose, tool.Radius, tool.CornerRadius),
        ToolKind.Drill => new ToolProfile(ToolTipShape.Cone, tool.Radius, TipAngle: tool.TipAngle),
        _ => new ToolProfile(ToolTipShape.Flat, tool.Radius),
    };

    /// <summary>
    /// FLANGE-AVISOS-01: perfil só quando a forma do corte é certa (topo, esférica, toroidal e broca). Fresa de facear, macho e fresa em V
    /// são simulados como topo reto, que tira mais material que o real: aqui voltam null.
    /// </summary>
    internal static ToolProfile? KnownProfile(SetupTool tool) =>
        tool.Kind is ToolKind.FlatEndMill or ToolKind.BallEndMill or ToolKind.BullNoseEndMill or ToolKind.Drill && tool.Validate() is null ? tool.ToProfile() : null;

    /// <summary>
    /// Perfil da ferramenta T: o do setup, se ela estiver cadastrada nele; senão, topo reto com o
    /// diâmetro de <paramref name="fallbackDiameter"/> (tabela ou padrão da máquina).
    /// </summary>
    public static ToolProfile ProfileOf(MachiningSetup? setup, int tool, double fallbackDiameter) =>
        setup?.ToolOf(tool) is { } t && t.Validate() is null ? t.ToProfile() : ToolProfile.Flat(fallbackDiameter);

    /// <summary>
    /// Configuração do executor com as ferramentas do setup. Precedência do diâmetro (para G41/G42 e
    /// simulação): setup → tabela já presente em <paramref name="settings"/> → comentário da troca
    /// (este último aplicado pelo <see cref="ProgramAnalyzer"/>).
    /// </summary>
    public static MachineSettings ApplyTo(this MachiningSetup? setup, MachineSettings settings)
    {
        if (setup is null || setup.Tools.Count == 0)
        {
            return settings;
        }

        // Cópia: a análise roda em outra thread e não deve ver edições do setup no meio
        // WEB-01 S3: ferramenta de torno não tem Ø (o campo fica escondido na tela); não vira diâmetro de compensação nem de furo
        Dictionary<int, double> diameters = setup.Tools
            .Where(t => t.Diameter > 0 && !t.IsLathe)
            .GroupBy(t => t.Number)
            .ToDictionary(g => g.Key, g => g.Last().Diameter);
        Dictionary<int, ToolProfile?> profiles = setup.Tools
            .Where(t => !t.IsLathe)
            .GroupBy(t => t.Number)
            .ToDictionary(g => g.Key, g => KnownProfile(g.Last()));
        Func<int, double>? table = settings.ToolDiameterOf;
        return settings with
        {
            SetupToolProfiles = profiles,
            ToolDiameterOf = tool => diameters.TryGetValue(tool, out double d) ? d : table?.Invoke(tool) ?? 0,
        };
    }
}
