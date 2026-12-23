using CncStudio.Core.Geometry;
using CncStudio.Core.Simulation;
using CncStudio.Core.Trajectory;

namespace CncStudio.Core.Cam;

public sealed partial class CamStockTimeline
{
    /// <summary>
    /// FLANGE-AVISOS-01: operações em que a lateral da ferramenta trabalha contra a parede. O chanfro usa só a aresta, e macho e barra de
    /// mandrilhar entram além do corte de propósito.
    /// </summary>
    internal static bool ChecksWall(CamOperationSpec s) => s.Kind switch
    {
        JobOpKind.Chamfer or JobOpKind.WrapText => false,
        JobOpKind.Drilling => s.Drill?.Cycle is not (DrillCycleKind.Tap or DrillCycleKind.BoreFeed or DrillCycleKind.BoreStop),
        _ => true,
    };

    /// <summary>Comprimento de corte do armário; null quando a operação não entra na conta ou falta o dado.</summary>
    internal static double? CuttingLengthOf(CamOperationSpec s, ToolBank? bank) =>
        ChecksWall(s) && s.Tool.F is not null && ToolBankPick.Find(s.Tool, bank) is { CuttingLength: > 0 and var length } ? length : null;

    /// <summary>
    /// Maior altura de material encostado na lateral da ferramenta, da ponta para cima, ao longo dos cortes; null quando não passa do
    /// comprimento de corte. A conta é pelo material que há em volta, não por Z0: parede que uma operação anterior já baixou não conta.
    /// <paramref name="map"/> entra com o material de antes da operação e sai cortado.
    /// </summary>
    private static double? WallAboveCut(HeightMap map, ToolPath path, ToolProfile profile, double cuttingLength, CancellationToken cancellationToken)
    {
        double top = map.TopZ, radius = profile.Radius, reach = radius + (1.5 * map.CellSize), wall = 0;
        if (!path.Moves.Any(m => !m.IsRapid && Math.Min(m.Start.Z, m.End.Z) + cuttingLength < top - 0.01))
        {
            return null;
        }

        double step = Math.Min(HolderStep, Math.Max(map.CellSize * 0.5, Math.Sqrt(0.16 * radius))); // crista de 0,02 mm entre posições
        var points = new List<Point3>();
        foreach (Move move in path.Moves.Where(m => !m.IsRapid))
        {
            cancellationToken.ThrowIfCancellationRequested();
            points.Clear();
            points.Add(move.Start);
            move.AppendPolyline(points, 0.05);
            for (int p = 0; p + 1 < points.Count; p++)
            {
                int steps = Math.Max(1, (int)Math.Ceiling(points[p].DistanceTo(points[p + 1]) / step));
                for (int k = 0; k <= steps; k++)
                {
                    Point3 at = Point3.Lerp(points[p], points[p + 1], (double)k / steps);
                    map.CutProfile(at.X, at.Y, profile, at.Z);
                    // parede sem fundo (furo passante): conta só o material que existe, do fundo do bruto para cima
                    if (at.Z + Math.Max(cuttingLength, wall) < top - 0.01)
                    {
                        wall = Math.Max(wall, map.HighestIn(at.X, at.Y, radius, reach) - at.Z);
                    }
                }
            }
        }

        return wall > cuttingLength + 0.01 ? wall : null;
    }
}
