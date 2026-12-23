using CncStudio.Core.Geometry;
using CncStudio.Core.Simulation;
using CncStudio.Core.Trajectory;

namespace CncStudio.Core.Cam;

/// <summary>O porta-ferramenta numa operação: encosta no material, ou por que não deu para conferir.</summary>
public enum CamHolderState
{
    /// <summary>Não encosta no material.</summary>
    Clear,

    /// <summary>Encosta no material.</summary>
    Hit,

    /// <summary>Falta o Ø do porta ou o balanço no banco (<see cref="CamHolderResult.Missing"/>).</summary>
    NoData,

    /// <summary>Sem material simulado nesta operação (voxels, operação sem estado).</summary>
    NoState,
}

/// <summary>Resultado por operação ligada. <see cref="Missing"/>: "F6: balanço" quando <see cref="State"/> é <see cref="CamHolderState.NoData"/>.</summary>
public sealed record CamHolderResult(int Index, CamHolderState State, string? Missing = null)
{
    /// <summary>FLANGE-AVISOS-01: parede mais alta que o comprimento de corte (<see cref="CamStockState.Wall"/>); null = não passa.</summary>
    public double? Wall { get; init; }
}

public sealed partial class CamStockTimeline
{
    /// <summary>Passo máximo (mm) entre uma conferência e outra ao longo do percurso.</summary>
    private const double HolderStep = 1;

    /// <summary>
    /// CAM-SUPORTE-01: o porta (cilindro com o Ø do banco, a partir do balanço acima da ponta) contra o material, operação por
    /// operação e junto com o corte. Só a grade de alturas; o material mostrado volta ao que estava. Indicativo, como o bruto simulado.
    /// </summary>
    public IReadOnlyList<CamHolderResult> CheckHolder(CamJob job, ToolBank? bank, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        var results = new List<CamHolderResult>();
        HeightMap.Snapshot? shown = Map?.TakeSnapshot();
        HeightMap.Snapshot? before = _initialMap;
        for (int i = 0; i < job.Operations.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            CamOperationSpec spec = job.Operations[i];
            CamStockState? state = i < States.Count ? States[i] : null;
            if (!spec.Enabled)
            {
                continue;
            }

            if (Map is null || before is null || state is not { Status: CamStockStatus.Ready, Path: { } path })
            {
                results.Add(new CamHolderResult(i, CamHolderState.NoState));
            }
            else
            {
                BankTool? tool = spec.Tool.F is null ? null : ToolBankPick.Find(spec.Tool, bank);
                if (tool is not { HolderDiameter: { } diameter, StickOut: { } stickOut })
                {
                    string what = string.Join(" e ", new[] { tool?.HolderDiameter is null ? "Ø do porta" : null, tool?.StickOut is null ? "balanço" : null }.OfType<string>());
                    results.Add(new CamHolderResult(i, CamHolderState.NoData, spec.Tool.F is { } f ? $"F{f}: {what}" : $"T{spec.Tool.Number}: {what}") { Wall = state.Wall });
                }
                else
                {
                    Map.Restore(before);
                    bool hit = HolderHits(Map, path, ToolProfile.Flat(spec.Tool.Diameter), diameter / 2, stickOut, cancellationToken);
                    results.Add(new CamHolderResult(i, hit ? CamHolderState.Hit : CamHolderState.Clear) { Wall = state.Wall });
                }
            }

            before = state?.MapSnapshot ?? before;
        }

        if (shown is not null)
        {
            Map!.Restore(shown);
        }

        return results;
    }

    private static bool HolderHits(HeightMap map, ToolPath path, ToolProfile profile, double radius, double stickOut, CancellationToken cancellationToken)
    {
        // o porta só pode tocar quando a face dele desce abaixo do topo do bruto
        double top = map.TopZ;
        var deep = path.Moves.Where(m => Math.Min(m.Start.Z, m.End.Z) + stickOut < top - 1e-6).ToList();
        if (deep.Count == 0)
        {
            return false;
        }

        var points = new List<Point3>();
        foreach (Move move in deep)
        {
            cancellationToken.ThrowIfCancellationRequested();
            points.Clear();
            points.Add(move.Start);
            move.AppendPolyline(points, 0.05);
            for (int p = 0; p + 1 < points.Count; p++)
            {
                Point3 a = points[p], b = points[p + 1];
                int steps = Math.Max(1, (int)Math.Ceiling(a.DistanceTo(b) / HolderStep));
                for (int k = 0; k <= steps; k++)
                {
                    Point3 at = Point3.Lerp(a, b, (double)k / steps);
                    // a fresa corta primeiro o que está embaixo dela; o que sobrar em volta, alto demais, é do porta
                    map.CutProfile(at.X, at.Y, profile, at.Z);
                    if (at.Z + stickOut < top - 1e-6 && TouchesDisc(map, at.X, at.Y, radius, at.Z + stickOut))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private static bool TouchesDisc(HeightMap map, double x, double y, double radius, double z)
    {
        int c0 = Math.Max(0, (int)Math.Floor((x - radius - map.OriginX) / map.CellSize));
        int c1 = Math.Min(map.Columns - 1, (int)Math.Floor((x + radius - map.OriginX) / map.CellSize));
        int r0 = Math.Max(0, (int)Math.Floor((y - radius - map.OriginY) / map.CellSize));
        int r1 = Math.Min(map.Rows - 1, (int)Math.Floor((y + radius - map.OriginY) / map.CellSize));
        for (int r = r0; r <= r1; r++)
        {
            double dy = map.CellCenterY(r) - y;
            for (int c = c0; c <= c1; c++)
            {
                double dx = map.CellCenterX(c) - x;
                if ((dx * dx) + (dy * dy) <= radius * radius && !map.IsEmptyCell(c, r) && map[c, r] > z + 1e-3)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
