using System.Diagnostics;
using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Geometry;
using CncStudio.Core.Parsing;
using CncStudio.Core.Setup;
using CncStudio.Core.Statistics;
using CncStudio.Core.Trajectory;

namespace CncStudio.Core;

/// <summary>Resultado da análise completa de um programa (o que a interface precisa).</summary>
/// <param name="Dialect">Dialeto usado.</param>
/// <param name="ToolPath">Trajetória da ferramenta.</param>
/// <param name="Diagnostics">Avisos e erros do parser e da trajetória, em ordem de linha.</param>
/// <param name="BlockCount">Quantidade de blocos executáveis.</param>
/// <param name="Elapsed">Tempo gasto na análise.</param>
/// <param name="Statistics">Tempo estimado, distâncias e números por ferramenta.</param>
public sealed record ProgramAnalysis(
    Dialect Dialect,
    ToolPath ToolPath,
    IReadOnlyList<ParseDiagnostic> Diagnostics,
    int BlockCount,
    TimeSpan Elapsed,
    ProgramStatistics Statistics)
{
    /// <summary>Diâmetro usado quando nada informa o da ferramenta (nem setup, nem tabela, nem comentário).</summary>
    public const double DefaultToolDiameter = 10;

    /// <summary>
    /// Diâmetro efetivo de cada ferramenta (T → mm), com a mesma regra da compensação G41/G42:
    /// setup → tabela → comentário da troca ("FRESA D10") → padrão da máquina → 10 mm.
    /// A simulação usa este valor para as ferramentas que não estão no setup.
    /// </summary>
    public Func<int, double> ToolDiameterOf { get; init; } = _ => DefaultToolDiameter;

    /// <summary>
    /// BANCO-T-01: T chamados pelo programa da fresa sem Ø informado (setup, CAM, tabela nem comentário): neles vale o Ø padrão, e a
    /// tela avisa para não parecer medida real.
    /// </summary>
    public IReadOnlyList<int> ToolsWithoutDiameter { get; init; } = [];

    /// <summary>SIM-UNICA-01: o centro do 4º eixo usado e o que há de dúvida nele (<see cref="ProgramAnalyzer.AnalyzeTurned"/>).</summary>
    public Scene.RotaryCenter Rotary { get; init; } = new(Scene.RotaryCenterSource.NotTurned, null);

    public int ErrorCount => Diagnostics.Count(d => d.Severity == DiagnosticSeverity.Error);
    public int WarningCount => Diagnostics.Count(d => d.Severity == DiagnosticSeverity.Warning);

    /// <summary>AVISOS-01: linhas que só informam (G28/G30 não desenhados); fora da contagem de avisos.</summary>
    public int InfoCount => Diagnostics.Count(d => d.Severity == DiagnosticSeverity.Info);
}

/// <summary>
/// Faz parse + trajetória de uma vez. Pensado para rodar fora da thread de UI.
/// Os blocos do parser são descartados no fim: só a trajetória fica na memória.
/// </summary>
public static class ProgramAnalyzer
{
    public static ProgramAnalysis Analyze(string text, Dialect dialect, CancellationToken cancellationToken = default) =>
        Analyze(text, dialect, MachineSettings.Default, cancellationToken);

    /// <summary>
    /// SIM-UNICA-01: como <see cref="Analyze(string, Dialect, MachineSettings, CancellationToken)"/>, com o centro do 4º eixo escolhido por
    /// <see cref="Scene.RotaryCenter.Resolve"/> (linha do programa, <paramref name="profile"/> ativo ou suposto) e o aviso dele na lista.
    /// </summary>
    public static ProgramAnalysis AnalyzeTurned(string text, Dialect dialect, MachineSettings settings, Cam.MachineProfile? profile, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        Scene.RotaryPartFrame? first = Scene.RotaryProgramHeader.Read(text) ?? Scene.RotaryPartFrame.From(profile);
        ProgramAnalysis analysis = Analyze(text, dialect, settings with { PartFrame = first }, cancellationToken);
        Scene.RotaryCenter center = Scene.RotaryCenter.Resolve(text, profile, analysis.ToolPath);
        if (center.Frame != first)
        {
            analysis = Analyze(text, dialect, settings with { PartFrame = center.Frame }, cancellationToken);
        }

        IReadOnlyList<ParseDiagnostic> diagnostics = center.Warning is { } warning
            ? [.. analysis.Diagnostics.Append(Scene.RotaryProgramHeader.Warning(analysis.ToolPath, warning)).OrderBy(d => d.LineNumber)] : analysis.Diagnostics;
        return analysis with { Rotary = center, Diagnostics = diagnostics };
    }

    public static ProgramAnalysis Analyze(string text, Dialect dialect, MachineSettings settings, CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();

        ParseResult parse = GCodeParser.Parse(text, dialect);
        cancellationToken.ThrowIfCancellationRequested();

        // Sem diâmetro na tabela, usa o do comentário da troca de ferramenta ("FRESA D10")
        Dictionary<int, double> commented = Reports.ToolCommentDiameters.Read(text, parse, dialect);
        if (commented.Count > 0)
        {
            Func<int, double>? table = settings.ToolDiameterOf;
            settings = settings with
            {
                ToolDiameterOf = tool => table?.Invoke(tool) is > 0 and var d ? d : commented.GetValueOrDefault(tool),
            };
        }

        // CAM-ZEROS-01: um G5x por lado: o programa diz onde cada zero fica
        settings = settings with { SideOffsets = WorkOffsetHeader.Read(text), FixtureNotes = FixtureHeader.Read(text) };
        ToolPath toolPath = MachineExecutor.Execute(parse, settings);
        cancellationToken.ThrowIfCancellationRequested();

        List<ParseDiagnostic> limits = settings.TravelLimits?.Check(toolPath) ?? [];

        Func<int, double>? diameterOf = settings.ToolDiameterOf;
        double fallback = settings.FallbackToolDiameter > 0 ? settings.FallbackToolDiameter : ProgramAnalysis.DefaultToolDiameter;
        // sem aviso de G00 abaixo de Z0 no programa (o normal), nada a conferir
        HashSet<int> lowRapids = [.. toolPath.Diagnostics.Where(d => d.Message == MachineExecutor.RapidBelowZeroMessage).Select(d => d.LineNumber)];
        HashSet<int> clearRapids = lowRapids.Count == 0 ? []
            : RapidsClearOfStock(text, toolPath, tool => diameterOf?.Invoke(tool) is > 0 and var d ? d : fallback, lowRapids, settings, cancellationToken);

        List<ParseDiagnostic> diagnostics = parse.Diagnostics
            .Concat(toolPath.Diagnostics.Where(d => !(d.Message == MachineExecutor.RapidBelowZeroMessage && clearRapids.Contains(d.LineNumber))))
            .Concat(limits)
            .Concat(toolPath.Fixtures.Where(f => f.Doubt is not null && f.DoubtLine == f.StopLine).Select(StopWarning))
            .Select(d => dialect == Dialect.Mcs ? d with { Column = 0, Length = 0 } : d) // MCS-01: colunas são da tradução; marca a linha toda
            .OrderBy(d => d.LineNumber)
            .ThenBy(d => d.Column)
            .ToList();

        ProgramStatistics statistics = ProgramStatistics.Compute(toolPath, settings.RapidRate > 0 ? settings.RapidRate : MachineSettings.Default.RapidRate);
        return new ProgramAnalysis(dialect, toolPath, diagnostics, parse.Blocks.Count, stopwatch.Elapsed, statistics)
        {
            ToolDiameterOf = tool => diameterOf?.Invoke(tool) is > 0 and var d ? d : fallback,
            ToolsWithoutDiameter = toolPath.Machine == MachineKind.Lathe ? []
                : [.. toolPath.ToolChanges.Select(c => c.Tool).Where(t => t > 0 && !(diameterOf?.Invoke(t) > 0)).Distinct().Order()],
        };
    }

    /// <summary>CODE-FIXACOES-01: M00 em que não se sabe como a peça ficou.</summary>
    private static ParseDiagnostic StopWarning(ProgramFixture f) =>
        new(f.StopLine, 0, 0, DiagnosticSeverity.Warning, $"M00: {f.Doubt}. Se ela mudou de posição, a simulação depois dele não vale.");

    /// <summary>
    /// AVISOS-01: linhas com G00 abaixo de Z0 que passam fora do bruto do comentário (BRUTO ...), com o raio da ferramenta:
    /// ali o aviso "possível colisão" é falso. Sem bruto no comentário, ou com a peça girada (eixo rotativo), nenhuma linha.
    /// A conta é pela caixa de cada G00 (conservadora: um G00 na diagonal que só passa perto do canto ainda avisa).
    /// FLANGE-AVISOS-01: as linhas de <paramref name="low"/> que sobram e passam só por onde os cortes anteriores já limparam também saem.
    /// </summary>
    private static HashSet<int> RapidsClearOfStock(string text, ToolPath path, Func<int, double> diameterOf, HashSet<int> low, MachineSettings settings,
        CancellationToken cancellationToken)
    {
        HashSet<int> clear = [];
        if (path.Machine != MachineKind.Mill || Simulation.SimulationFactory.TurnsPart(path)
            || Setup.ProgramStock.Read(text, MachineKind.Mill, path.CuttingBounds) is not { } shape || shape.ToStock(MachineKind.Mill) is not { IsValid: true } stock)
        {
            return clear;
        }

        HashSet<int> hits = [];
        for (int k = 0; k < path.Moves.Count; k++)
        {
            Move m = path.Moves[k];
            if (!m.IsRapid)
            {
                continue;
            }

            Bounds3 box = path.PoseAt(k) is { } pose ? pose.FromFirst(stock.Bounds) : stock.Bounds;

            double r = diameterOf(m.Tool) / 2;
            bool touches = Math.Min(m.Start.Z, m.End.Z) < box.Max.Z
                && Math.Max(m.Start.X, m.End.X) + r > box.Min.X && Math.Min(m.Start.X, m.End.X) - r < box.Max.X
                && Math.Max(m.Start.Y, m.End.Y) + r > box.Min.Y && Math.Min(m.Start.Y, m.End.Y) - r < box.Max.Y;
            if (touches)
            {
                hits.Add(m.LineNumber);
            }
            else
            {
                clear.Add(m.LineNumber);
            }
        }

        clear.ExceptWith(hits);
        HashSet<int> doubtful = [.. low.Where(hits.Contains)];
        if (doubtful.Count > 0 && !path.HasPoses && !shape.IsLying && !path.Modals.Any(m => m.Rotary.IsRotated))
        {
            clear.UnionWith(Simulation.RapidClearance.ClearLines(path, shape, doubtful, KnownProfiles(text, settings), cancellationToken));
        }

        return clear;
    }

    // Nada suposto: broca sem ângulo da ponta e toroidal sem raio de canto no cabeçalho não têm a forma certa
    private static Simulation.ToolProfile? HeaderProfile(Cam.HandoffTool h) =>
        h.Diameter > 0 && ProgramSetupHeader.FromHeader(h) is { } tool
        && !(tool.Kind == ToolKind.Drill && h.TipAngle is not > 0) && !(tool.Kind == ToolKind.BullNoseEndMill && h.CornerRadius is not > 0)
            ? SetupBinding.KnownProfile(tool) : null;

    /// <summary>Forma da ferramenta: a do setup; T que o setup não tem, a do cabeçalho do programa (FERRAMENTA T2 TOPO D16). Null = desconhecida.</summary>
    private static Func<int, Simulation.ToolProfile?> KnownProfiles(string text, MachineSettings settings)
    {
        Dictionary<int, Simulation.ToolProfile?> header = (Cam.CamHandoffProgram.Read(text)?.Tools ?? [])
            .GroupBy(t => t.Number)
            .ToDictionary(g => g.Key, g => HeaderProfile(g.Last()));
        return tool =>
        {
            Simulation.ToolProfile? known = settings.SetupToolProfiles is { } setup && setup.TryGetValue(tool, out Simulation.ToolProfile? own)
                ? own : header.GetValueOrDefault(tool);
            return known is not null && settings.ToolDiameterOf?.Invoke(tool) is > 0 and var d && Math.Abs(d - known.Diameter) > 0.001 ? null : known;
        };
    }
}
