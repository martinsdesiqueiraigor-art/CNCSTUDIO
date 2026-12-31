using CncStudio.Core.Geometry;
using CncStudio.Core.Scene;
using CncStudio.Core.Execution;
using CncStudio.Core.Setup;
using CncStudio.Core.Trajectory;

namespace CncStudio.Core.Simulation;

/// <summary>
/// Monta a simulação de remoção de material do mesmo jeito no desktop e na web: bruto efetivo
/// (setup → comentário → automático), perfil de cada ferramenta (setup → diâmetro efetivo da
/// análise) e resolução da grade conforme o aparelho. Uma regra só para as duas cascas.
/// </summary>
public static class SimulationFactory
{
    /// <summary>Células no lado maior da grade da fresa no PC.</summary>
    public const int DesktopCells = 400;

    /// <summary>No celular: grade menor para manter a tela fluida (um quarto das células).</summary>
    public const int PhoneCells = 200;

    /// <summary>WEB-GRAFICO-01: celular com a definição alta ligada (entre o celular e o PC, para caber na memória do navegador).</summary>
    public const int PhoneHighCells = 320;

    /// <summary>Área de desenho com o lado menor abaixo disto (em unidades da tela) conta como celular.</summary>
    public const double PhoneMaxSide = 600;

    /// <summary>Resolução da grade para uma área de desenho de largura × altura (unidades da tela).</summary>
    public static int CellsFor(double width, double height) => CellsFor(width, height, highDetail: false);

    /// <summary>Igual ao de cima; com "highDetail" o celular usa <see cref="PhoneHighCells"/> (o PC não muda).</summary>
    public static int CellsFor(double width, double height, bool highDetail) =>
        Math.Min(width, height) >= PhoneMaxSide ? DesktopCells : highDetail ? PhoneHighCells : PhoneCells;

    /// <summary>
    /// Perfil de corte de cada ferramenta: o do setup; senão, o que veio no pacote do CAM (<paramref name="fromPackage"/>, UX-04h C2:
    /// tipo, raio de canto e ângulo da ponta, com o diâmetro dado); senão, topo reto com o diâmetro dado. Sem pacote: igual a antes.
    /// </summary>
    public static Func<int, ToolProfile> MillProfiles(MachiningSetup? setup, Func<int, double> diameterOf,
        Func<int, double, ToolProfile?>? fromPackage = null) =>
        tool =>
        {
            double d = diameterOf(tool);
            bool inSetup = setup?.ToolOf(tool) is { } t && t.Validate() is null;
            return !inSetup && fromPackage?.Invoke(tool, d) is { } package ? package : SetupBinding.ProfileOf(setup, tool, d);
        };

    /// <summary>Material da fresa: o bruto dado (bloco) ou um que envolve o corte com folga da maior ferramenta.</summary>
    public static HeightMap MillStock(Stock? stock, ToolPath path, Func<int, ToolProfile> profileOf, int maxCellsPerSide = DesktopCells)
    {
        if (stock is { Machine: MachineKind.Mill })
        {
            return HeightMap.CreateForStock(stock, maxCellsPerSide);
        }

        double largest = path.Tools.Count == 0 ? profileOf(0).Diameter : path.Tools.Max(tool => profileOf(tool).Diameter);
        return HeightMap.CreateForToolPath(path, largest, maxCellsPerSide: maxCellsPerSide);
    }

    /// <summary>
    /// CAM-CIL-01: bruto do setup com forma na fresa (redondo, tubo ou sextavado em pé e válido), para <see cref="ApplyRoundShape"/>;
    /// null para prisma, bruto deitado (voxels) ou inválido.
    /// </summary>
    public static SetupStock? MillShapeOf(MachiningSetup? setup) =>
        setup?.Stock is { } s && (s.IsRound || s.Kind == SetupStockKind.Hexagon) && !s.IsLying && s.ToStock(MachineKind.Mill) is not null ? s : null;

    /// <summary>Bruto redondo, tubo ou sextavado (WEB-04) na fresa: só a seção (menos o furo do tubo) tem material.</summary>
    public static void ApplyRoundShape(HeightMap map, SetupStock stock)
    {
        if (stock.Kind == SetupStockKind.Hexagon)
        {
            // WEB-04: sextavado em pé, cantos no eixo X e faces paralelas a X (como o Extent do setup)
            double a = stock.Width;
            map.SetMaterialShape((x, y) => Math.Abs(y - stock.Y) <= a / 2 && (Math.Sqrt(3) * Math.Abs(x - stock.X)) + Math.Abs(y - stock.Y) <= a);
            return;
        }

        double outer = stock.Diameter / 2, inner = stock.Kind == SetupStockKind.Tube ? stock.InnerDiameter / 2 : 0;
        map.SetMaterialShape((x, y) =>
        {
            double d = Math.Sqrt((x - stock.X) * (x - stock.X) + (y - stock.Y) * (y - stock.Y));
            return d <= outer && d >= inner;
        });
    }

    /// <summary>Fresa com eixo rotativo: movimentos com a peça girada (A/B ≠ 0) não cortam o mapa de alturas (3 eixos).</summary>
    public static Func<Move, bool> RotatedMoveSkipper(ToolPath path) =>
        move => move.ModalId >= 0 && move.ModalId < path.Modals.Count && path.Modals[move.ModalId].Rotary.IsRotated;

    /// <summary>O programa gira a peça (A/B ≠ 0 em algum ponto) ou ela muda de posição num M00: o material é em voxels.</summary>
    public static bool NeedsVoxels(ToolPath path) => path.HasPoses || TurnsPart(path);

    /// <summary>O eixo rotativo gira a peça em algum ponto do programa?</summary>
    public static bool TurnsPart(ToolPath path) =>
        path.Machine == MachineKind.Mill && path.PartFrame is not null && path.Modals.Any(m => m.Rotary.IsRotated);

    /// <summary>Material em voxels: programa que gira a peça, ou bruto cilíndrico deitado do setup (a grade de alturas só vê de cima).</summary>
    public static bool UsesVoxels(ToolPath path, MachiningSetup? setup) =>
        path.Machine == MachineKind.Mill && (NeedsVoxels(path) || (setup?.Stock is { IsLying: true } lying && lying.Validate() is null));

    /// <summary>Bruto redondo do setup já resolvido para a máquina do programa (eixo automático → eixo do perfil).</summary>
    public static SetupStock? ResolvedStock(MachiningSetup? setup, ToolPath path) => setup?.Stock?.Resolved(path.PartFrame);

    /// <summary>Voxels no lado maior e no total: PC e celular (mesma regra de <see cref="CellsFor"/>).</summary>
    public static (int PerSide, long Total) VoxelLimits(int maxCellsPerSide) =>
        maxCellsPerSide >= DesktopCells ? (320, 16_000_000) : maxCellsPerSide >= PhoneHighCells ? (240, 6_000_000) : (160, 2_500_000);

    /// <summary>
    /// Bruto em voxels, na peça parada: o do setup (bloco, ou cilindro/tubo no eixo escolhido), o bruto dado ou uma
    /// caixa que envolve os cortes com folga da maior ferramenta. O voxel sai de <see cref="VoxelStock.ChooseVoxelSize"/>.
    /// </summary>
    public static VoxelStock VoxelStockFor(Stock? stock, ToolPath path, Func<int, ToolProfile> profileOf,
        MachiningSetup? setup = null, int maxCellsPerSide = DesktopCells)
    {
        Bounds3 box;
        Func<double, double, double, bool>? shape = null;
        if (ResolvedStock(setup, path) is { IsRound: true } round && round.Validate() is null)
        {
            box = round.Extent;
            shape = round.Contains;
        }
        else if (stock is { Machine: MachineKind.Mill, IsValid: true })
        {
            box = stock.Bounds;
        }
        else
        {
            double largest = path.Tools.Count == 0 ? profileOf(0).Diameter : path.Tools.Max(tool => profileOf(tool).Diameter);
            Bounds3 cut = path.CuttingBounds.IsEmpty ? path.Bounds : path.CuttingBounds;
            double margin = (largest / 2) + 1;
            box = cut.IsEmpty
                ? Bounds3.Empty.Include(new Point3(-10, -10, -10)).Include(new Point3(10, 10, 0))
                : Bounds3.Empty.Include(cut.Min - new Point3(margin, margin, margin)).Include(cut.Max + new Point3(margin, margin, margin));
        }

        (int perSide, long total) = VoxelLimits(maxCellsPerSide);
        return new VoxelStock(box, VoxelStock.ChooseVoxelSize(box, perSide, total), shape);
    }

    /// <summary>Barra do torno: a do bruto dado ou uma automática pela trajetória.</summary>
    public static TurningStock LatheStock(Stock? stock, ToolPath path) =>
        stock is { Machine: MachineKind.Lathe } bar ? TurningStock.CreateForStock(bar) : TurningStock.CreateForToolPath(path);

    /// <summary>
    /// Simulação completa para o programa analisado. "Map", "Voxels" ou "Bar" vem preenchido conforme a máquina e a peça;
    /// a simulação começa no bruto inteiro. <paramref name="fromPackage"/>: forma das ferramentas que vieram do CAM (<see cref="MillProfiles"/>).
    /// </summary>
    public static MaterialSimulationParts Create(ProgramAnalysis analysis, MachiningSetup? setup, string programText, int maxCellsPerSide = DesktopCells,
        Func<int, double, ToolProfile?>? fromPackage = null)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        return Create(analysis.ToolPath, setup, programText, maxCellsPerSide, MillProfiles(setup, analysis.ToolDiameterOf, fromPackage), analysis.ToolDiameterOf);
    }

    /// <summary>
    /// SIM-UNICA-01: a montagem única (Code, conferência do percurso, CAM e web), com o Ø e a forma das ferramentas já escolhidos.
    /// Na fresa, sem bruto que sirva no setup vale o do comentário, com a posição e a forma escritas nele.
    /// </summary>
    public static MaterialSimulationParts Create(ToolPath path, MachiningSetup? setup, string programText, int maxCellsPerSide,
        Func<int, ToolProfile> profiles, Func<int, double> diameterOf)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (path.Machine == MachineKind.Mill && setup?.Stock?.ToStock(MachineKind.Mill) is null
            && ProgramStock.Read(programText, MachineKind.Mill, path.CuttingBounds) is { } read && read.ToStock(MachineKind.Mill) is not null)
        {
            setup = setup?.Clone() ?? MachiningSetup.CreateDefault("");
            setup.Stock = read;
        }

        Stock? stock = SetupBinding.EffectiveStock(setup, path.Machine, programText, path.CuttingBounds).Stock;
        if (path.Machine == MachineKind.Lathe)
        {
            TurningStock bar = LatheStock(stock, path);
            return new MaterialSimulationParts(new TurningSimulator(bar, path.Moves, diameterOf, tool => LatheToolShape.CutOf(setup?.ToolOf(tool)),
                tool => LatheToolShape.CuttingInsert(setup?.ToolOf(tool))), null, bar, stock);
        }

        if (UsesVoxels(path, setup))
        {
            VoxelStock voxels = VoxelStockFor(stock, path, profiles, setup, maxCellsPerSide);
            return new MaterialSimulationParts(new VoxelSimulator(voxels, path, profiles), null, null, stock) { Profiles = profiles, Voxels = voxels };
        }

        HeightMap map = MillStock(stock, path, profiles, maxCellsPerSide);
        if (stock is not null && MillShapeOf(setup) is { } shape)
        {
            ApplyRoundShape(map, shape);
        }

        return new MaterialSimulationParts(new MaterialSimulator(map, path.Moves, profiles, RotatedMoveSkipper(path)), map, null, stock) { Profiles = profiles };
    }
}

/// <summary>O que <see cref="SimulationFactory.Create"/> monta.</summary>
/// <param name="Simulation">Simulação (fresa ou torno).</param>
/// <param name="Map">Material da fresa (null no torno).</param>
/// <param name="Bar">Barra do torno (null na fresa).</param>
/// <param name="Stock">Bruto efetivo usado (null = automático pela trajetória).</param>
public sealed record MaterialSimulationParts(IMaterialSimulation Simulation, HeightMap? Map, TurningStock? Bar, Stock? Stock)
{
    /// <summary>Perfil de cada ferramenta da fresa (para desenhar a ferramenta igual ao que corta).</summary>
    /// <summary>Material em voxels (fresa com peça girada ou bruto cilíndrico deitado); quando preenchido, <c>Map</c> é null.</summary>
    public VoxelStock? Voxels { get; init; }

    public Func<int, ToolProfile> Profiles { get; init; } = tool => ToolProfile.Flat(ProgramAnalysis.DefaultToolDiameter);
}
