using CncStudio.Core.Geometry;

namespace CncStudio.Core.Cam3D;

/// <summary>Nome digitado para uma região, preso ao tipo, ao Ø e ao lugar dela na peça (<see cref="PartRegion.Place"/>), não ao nome automático.</summary>
public sealed record RegionName(string Name, RegionKind Kind, Point3 Place, double Diameter, double Depth);

/// <summary>PECA-EXATA-01B: os nomes que a pessoa deu às regiões. Valem no CAM e no Assist, em todas as fixações.</summary>
public static class RegionNames
{
    public const int MaxLength = 40;

    /// <summary>As regiões com os nomes digitados, e os nomes que não acharam a região deles nesta peça.</summary>
    public static (IReadOnlyList<PartRegion> Regions, IReadOnlyList<RegionName> Lost) Apply(IReadOnlyList<PartRegion> regions, IReadOnlyList<RegionName> names)
    {
        if (names.Count == 0)
        {
            return (regions, []);
        }

        List<PartRegion> named = [.. regions];
        var lost = new List<RegionName>();
        foreach (RegionName n in names)
        {
            if (PartRegions.Find(regions, n.Kind, n.Diameter, n.Depth, n.Place) is { } at && named[at].AutoName is null)
            {
                named[at] = named[at] with { Name = n.Name, AutoName = named[at].Name };
            }
            else
            {
                lost.Add(n);
            }
        }

        return (named, lost);
    }

    /// <summary>Por que o nome digitado não serve; null = serve. Vazio serve: volta ao nome do programa.</summary>
    public static string? Problem(IReadOnlyList<PartRegion> regions, int region, string typed)
    {
        string name = typed.Trim();
        return name.Length == 0 ? null
            : name.Length > MaxLength ? $"O nome pode ter até {MaxLength} letras."
            : name.Any(c => char.IsControl(c) || c is ':' or ';' or '|') ? "O nome não pode ter dois-pontos, ponto e vírgula nem barra em pé."
            : name.StartsWith("Contorno da peça", StringComparison.OrdinalIgnoreCase) || name.StartsWith("Região sem nome", StringComparison.OrdinalIgnoreCase) ? "Este nome é do programa. Digite outro."
            : regions.Index().Any(r => r.Index != region && (Same(r.Item.Name, name) || Same(r.Item.AutoName, name))) ? $"Já há outra região com o nome \"{name}\"."
            : null;
    }

    private static bool Same(string? a, string b) => string.Equals(a, b, StringComparison.CurrentCultureIgnoreCase);

    /// <summary>A lista com o nome novo de <paramref name="region"/>; vazio ou igual ao do programa tira o digitado.</summary>
    public static IReadOnlyList<RegionName> Rename(IReadOnlyList<RegionName> names, IReadOnlyList<PartRegion> regions, int region, string typed)
    {
        PartRegion r = regions[region];
        string name = typed.Trim();
        // o lugar procurado na mesma leitura: tira só o nome desta região
        IEnumerable<RegionName> others = names.Where(n => PartRegions.Find(regions, n.Kind, n.Diameter, n.Depth, n.Place) != region);
        return name.Length == 0 || name == (r.AutoName ?? r.Name) ? [.. others] : [.. others, new RegionName(name, r.Kind, Rounded(r.Place), Math.Round(r.Diameter, 3), Math.Round(r.Depth, 3))];
    }

    private static Point3 Rounded(Point3 p) => new(Math.Round(p.X, 3), Math.Round(p.Y, 3), Math.Round(p.Z, 3));
}
