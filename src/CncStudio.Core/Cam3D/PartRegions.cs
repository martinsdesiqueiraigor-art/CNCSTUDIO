using System.Globalization;
using CncStudio.Core.Cam;
using CncStudio.Core.Geometry;

namespace CncStudio.Core.Cam3D;

/// <summary>Que parte da peça a região é (PECA-EXATA-01B).</summary>
public enum RegionKind
{
    /// <summary>Aberto por cima e por dois lados vizinhos ou mais.</summary>
    Step,

    /// <summary>Fundo plano com parede em volta, em parte ou no todo (também o canal, aberto nas duas pontas).</summary>
    Pocket,

    /// <summary>Recorte que atravessa a peça e não é redondo.</summary>
    Window,

    /// <summary>Rebaixo redondo: o fundo tem outra coisa dentro (furo, calota, ressalto).</summary>
    Recess,

    /// <summary>Furo ou grupo de furos iguais.</summary>
    Hole,

    /// <summary>Superfície plana que não se encaixa em nada: aparece e fica fora do plano.</summary>
    Unknown,
}

/// <summary>Os seis lados da peça por onde uma ferramenta pode chegar.</summary>
[Flags]
public enum PartSides
{
    None = 0,
    XPlus = 1,
    XMinus = 2,
    YPlus = 4,
    YMinus = 8,

    /// <summary>Por cima.</summary>
    ZPlus = 16,

    /// <summary>Por baixo.</summary>
    ZMinus = 32,
}

/// <summary>
/// Uma parte da peça que se usina junto. <paramref name="Faces"/> são os números das faces em <see cref="MeshFeatures.Faces"/> e
/// <paramref name="Opens"/> os lados por onde ela abre, na posição da malha lida (<see cref="PartRegions.Turn"/> leva para outra).
/// </summary>
public sealed record PartRegion(RegionKind Kind, string Name, IReadOnlyList<int> Faces, PartSides Opens, double Size, double Depth, double Diameter, int Count, Bounds3 Box)
{
    /// <summary>O lado de onde se vê o fundo de frente (bolsão e degrau) ou o eixo (janela, furo e rebaixo).</summary>
    public PartSides Way { get; init; }

    /// <summary>Furo que sai no fundo de outra região: o lado → o número dela na lista ("pelo Bolsão 3").</summary>
    public IReadOnlyDictionary<PartSides, int> Into { get; init; } = new Dictionary<PartSides, int>();

    /// <summary>Onde a região está na peça como veio no arquivo, a partir do meio da caixa dela: não muda ao virar.</summary>
    public Point3 Place { get; init; }

    /// <summary>O nome que o programa deu, quando <see cref="Name"/> é o digitado (<see cref="RegionNames"/>); null = ninguém digitou.</summary>
    public string? AutoName { get; init; }
}

/// <summary>
/// PECA-EXATA-01B: as regiões da peça, com nome fixo. A região é o conjunto de faces ligadas por canto interno (a aresta em que o
/// material sobe): o fundo e as paredes de um bolsão ficam juntos, e a boca, que é aresta para fora, separa um do outro. A regra não
/// olha de que lado a peça está: por isso cada região sai uma vez só e com o mesmo nome em qualquer posição.
/// Só lê o que a malha mostra; não verifica a peça.
/// </summary>
public static class PartRegions
{
    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>Superfície plana que não se encaixa em nada.</summary>
    public const string UnknownName = "Região sem nome, conferir";

    /// <summary>Folga (mm) para duas alturas serem a mesma.</summary>
    private const double Tolerance = 0.05;

    /// <summary>Afastamento (mm) da superfície de onde sai a procura pelo lado aberto.</summary>
    private const double Lift = 0.02;

    /// <summary>Uma face plana está de frente para um lado até 0,5° de erro (na F1 a malha dá 0,003°).</summary>
    public static readonly double CosFacing = Math.Cos(0.5 * Math.PI / 180);

    /// <summary>Dobra (seno) a partir da qual uma aresta é canto interno: menos que isso é a mesma superfície.</summary>
    private const double ConcaveSine = 0.003;

    /// <summary>Parte dos pontos que precisa ver a saída para o lado contar como aberto.</summary>
    private const double OpenShare = 0.05;

    private static readonly (PartSides Side, Point3 Way)[] Ways =
    [
        (PartSides.XPlus, new Point3(1, 0, 0)), (PartSides.XMinus, new Point3(-1, 0, 0)),
        (PartSides.YPlus, new Point3(0, 1, 0)), (PartSides.YMinus, new Point3(0, -1, 0)),
        (PartSides.ZPlus, new Point3(0, 0, 1)), (PartSides.ZMinus, new Point3(0, 0, -1)),
    ];

    /// <summary>Região antes de ganhar nome.</summary>
    private sealed record Found(RegionKind Kind, List<int> Faces, PartSides Opens, double Size, double Depth, double Diameter, double Tilt, Bounds3 Box, PartSides Way, double FromMiddle = 0, Point3 Low = default);

    /// <param name="turns">Os giros da peça até a posição da malha: o lugar da região e o desempate dos nomes são os do arquivo.</param>
    public static IReadOnlyList<PartRegion> Read(MeshFeatures features, IReadOnlyList<ModelTurn>? turns = null)
    {
        turns ??= [];
        TriangleMesh mesh = features.Mesh;
        if (mesh.TriangleCount == 0)
        {
            return [];
        }

        Dictionary<int, HashSet<int>> inner = InnerCorners(features);
        var facing = new Dictionary<int, int>(); // face plana de frente para um lado e fora da caixa da peça → o lado
        var reached = new HashSet<int>(); // destas, as que a ferramenta alcança de frente
        foreach (MeshFace f in features.Faces.Where(f => f.Kind == FaceKind.Plane))
        {
            int way = Array.FindIndex(Ways, w => f.Normal.Dot(w.Way) >= CosFacing);
            if (way < 0 || Height(mesh.Bounds.Max, mesh.Bounds.Min, Ways[way].Way) - f.Center.Dot(Ways[way].Way) <= Tolerance)
            {
                continue;
            }

            facing[f.Id] = way;
            if (Share(mesh, Samples(mesh, f), Ways[way].Way) >= 0.5)
            {
                reached.Add(f.Id);
            }
        }

        var found = new List<Found>();
        var seen = new HashSet<int>();
        foreach (MeshFace seed in features.Faces)
        {
            if (!seen.Add(seed.Id))
            {
                continue;
            }

            var group = new List<int> { seed.Id };
            for (int i = 0; i < group.Count; i++)
            {
                foreach (int next in inner.GetValueOrDefault(group[i]) ?? [])
                {
                    if (seen.Add(next))
                    {
                        group.Add(next);
                    }
                }
            }

            foreach (List<int> part in ByFloor(features, group, inner, facing, reached))
            {
                if (Region(features, part, inner, facing, reached) is { } region)
                {
                    found.Add(region);
                }
            }
        }

        // o desempate não pode depender da posição da peça: a distância até o meio da peça não muda ao virar
        Point3 middle = By(features.Faces.Aggregate(Point3.Origin, (s, f) => s + By(f.Center, f.Area)), 1 / Math.Max(features.Faces.Sum(f => f.Area), 1e-9));
        Point3 center = By(mesh.Bounds.Min + mesh.Bounds.Max, 0.5);
        Point3 InFile(Point3 p) => turns.Reverse().Aggregate(p - center, (v, t) => TriangleMesh.Turn(CamFixtures.Inverse(t), v));
        List<(PartRegion Region, List<Found> Items)> named = Named([.. found.Select(f =>
        {
            Point3 a = InFile(f.Box.Min), b = InFile(f.Box.Max);
            return f with { FromMiddle = middle.DistanceTo(By(f.Box.Min + f.Box.Max, 0.5)), Low = new Point3(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Min(a.Z, b.Z)) };
        })]);
        return [.. named.Select(n => n.Region with { Into = InsideOf(mesh, named, n.Region.Kind, n.Items), Place = InFile(By(n.Region.Box.Min + n.Region.Box.Max, 0.5)) })];
    }

    /// <summary>Para cada ponta do furo que não chega na borda da peça, a região em que ela sai (a mesma em todos os furos do grupo).</summary>
    private static Dictionary<PartSides, int> InsideOf(TriangleMesh mesh, List<(PartRegion Region, List<Found> Items)> named, RegionKind kind, List<Found> items)
    {
        var into = new Dictionary<PartSides, int>();
        if (kind is not (RegionKind.Hole or RegionKind.Recess))
        {
            return into;
        }

        foreach ((PartSides side, Point3 way) in Ways.Where(w => items[0].Opens.HasFlag(w.Side)))
        {
            int[] at = [.. items.Select(item =>
            {
                Point3 middle = By(item.Box.Min + item.Box.Max, 0.5);
                double end = Height(item.Box.Max, item.Box.Min, way);
                if (Height(mesh.Bounds.Max, mesh.Bounds.Min, way) - end <= Tolerance)
                {
                    return -1;
                }

                Point3 mouth = middle + By(way, end - middle.Dot(way));
                return named.Index().Where(n => n.Item.Region.Kind != RegionKind.Hole && n.Item.Items[0] != item && n.Item.Items.Any(i => Holds(i.Box, mouth)))
                    .OrderBy(n => n.Item.Region.Size).Select(n => n.Index).DefaultIfEmpty(-1).First();
            }).Distinct()];
            if (at is [>= 0 and int only])
            {
                into[side] = only;
            }
        }

        return into;
    }

    private static bool Holds(Bounds3 b, Point3 p) => p.X >= b.Min.X - Tolerance && p.X <= b.Max.X + Tolerance && p.Y >= b.Min.Y - Tolerance && p.Y <= b.Max.Y + Tolerance
        && p.Z >= b.Min.Z - Tolerance && p.Z <= b.Max.Z + Tolerance;

    /// <summary>"por cima e pelo lado Y+", "por cima, fechado em volta", "pelo Bolsão 3 e por baixo".</summary>
    public static string OpensText(IReadOnlyList<PartRegion> all, PartRegion region)
    {
        if (region.Opens == PartSides.None)
        {
            return "por nenhum lado reto";
        }

        var parts = new List<string>();
        foreach (PartSides side in (PartSides[])[PartSides.ZPlus, PartSides.ZMinus])
        {
            if (region.Opens.HasFlag(side))
            {
                parts.Add(region.Into.TryGetValue(side, out int at) ? By(all[at]) : Text(side));
            }
        }

        PartSides[] sides = [.. Ways.Select(w => w.Side).Where(s => s is not (PartSides.ZPlus or PartSides.ZMinus) && region.Opens.HasFlag(s))];
        if (sides.Length == 1)
        {
            parts.Add(region.Into.TryGetValue(sides[0], out int at) ? By(all[at]) : "pelo lado " + Text(sides[0]));
        }
        else if (sides.Length > 1)
        {
            parts.Add("pelos lados " + And([.. sides.Select(Text)]));
        }

        return And(parts) + (region.Kind == RegionKind.Pocket && region.Opens == PartSides.ZPlus ? ", fechado em volta" : "");
    }

    private static string N(double v) => v.ToString("0.##", Br);

    /// <summary>As medidas, sem o nome: "20 × 15, 8 mm de fundo", "8 mm de altura", "27 mm até o Bolsão 3".</summary>
    public static string MeasuresText(IReadOnlyList<PartRegion> all, PartRegion region)
    {
        // com nome digitado, o Ø que estava no nome vai para as medidas
        string size = region.AutoName is not null && region.Diameter > 0 ? $"Ø{N(region.Diameter)}, " : "", deep = $"{N(region.Depth)} mm";
        bool inName = region.Name.EndsWith(deep, StringComparison.Ordinal); // "Furo Ø8, 30 mm" já diz a profundidade
        return size + region.Kind switch
        {
            RegionKind.Step => deep + " de altura",
            RegionKind.Recess => deep + " de fundo",
            RegionKind.Pocket => $"{Sides(region)}, {deep} de fundo",
            RegionKind.Window => $"{Sides(region)}, {deep}, passante",
            RegionKind.Hole when region.Opens == PartSides.None => deep + ", fora dos eixos",
            RegionKind.Hole when region.Into.Count > 0 && region.Into.Values.First() is var into => (inName ? "" : deep + " ") + $"até {(all[into].Kind == RegionKind.Window ? "a" : "o")} {all[into].Name}",
            RegionKind.Hole when Through(region) => (inName ? "" : deep + ", ") + (region.Count > 1 ? "passantes" : "passante"),
            RegionKind.Hole => deep + " de fundo",
            _ => Sides(region),
        };
    }

    /// <summary>Por onde abre e a profundidade, para a linha da árvore: "por cima e Y+ · 8", "passantes", "no Bolsão 3".</summary>
    public static string ShortText(IReadOnlyList<PartRegion> all, PartRegion region)
    {
        if (region.Kind is RegionKind.Hole or RegionKind.Window)
        {
            if (region.Into.Count > 0)
            {
                PartRegion into = all[region.Into.Values.First()];
                return (into.Kind == RegionKind.Window ? "na " : "no ") + into.Name;
            }

            if (Through(region))
            {
                return region.Count > 1 ? "passantes" : "passante";
            }
        }

        if (region.Opens == PartSides.None)
        {
            return region.Kind == RegionKind.Hole ? "inclinado" : "sem lado reto";
        }

        List<string> parts = [.. ((PartSides[])[PartSides.ZPlus, PartSides.ZMinus]).Where(s => region.Opens.HasFlag(s)).Select(Text)];
        PartSides[] sides = [.. Ways.Select(w => w.Side).Where(s => s is not (PartSides.ZPlus or PartSides.ZMinus) && region.Opens.HasFlag(s))];
        if (sides.Length > 0)
        {
            parts.Add(sides.Length > 1 ? $"{sides.Length} lados" : (parts.Count == 0 ? "lado " : "") + Text(sides[0]));
        }

        return $"{And(parts)} · {N(region.Depth)}";
    }

    /// <summary>
    /// As faces que servem para criar a operação da região: o fundo, visto de frente pelo lado por onde ela abre; no furo e na janela, as
    /// paredes. Com fundo e paredes juntos, o bolsão não teria uma operação só.
    /// </summary>
    public static IReadOnlyList<int> PickFaces(MeshFeatures features, PartRegion region)
    {
        Point3 way = Ways.FirstOrDefault(w => w.Side == region.Way).Way;
        List<int> floor = region.Kind is RegionKind.Hole ? [.. region.Faces.Where(f => features.Faces[f].Kind == FaceKind.Hole)]
            : region.Kind is RegionKind.Window ? [] : [.. region.Faces.Where(f => features.Faces[f].Kind == FaceKind.Plane && features.Faces[f].Normal.Dot(way) >= CosFacing)];
        return floor.Count > 0 ? floor : region.Faces;
    }

    /// <summary>O furo ou a janela sai dos dois lados.</summary>
    private static bool Through(PartRegion region) => System.Numerics.BitOperations.PopCount((uint)region.Opens) > 1;

    /// <summary>Comprimento e largura vistos de frente: os dois eixos que não são o da profundidade.</summary>
    private static string Sides(PartRegion region)
    {
        double x = region.Box.Max.X - region.Box.Min.X, y = region.Box.Max.Y - region.Box.Min.Y, z = region.Box.Max.Z - region.Box.Min.Z;
        return region.Way is PartSides.XPlus or PartSides.XMinus ? $"{N(y)} × {N(z)}" : region.Way is PartSides.YPlus or PartSides.YMinus ? $"{N(x)} × {N(z)}" : $"{N(x)} × {N(y)}";
    }

    private static string By(PartRegion region) => (region.Kind == RegionKind.Window ? "pela " : "pelo ") + region.Name;

    /// <summary>"a", "a e b", "a, b e c".</summary>
    internal static string And(IReadOnlyList<string> parts) => parts.Count < 2 ? string.Concat(parts) : string.Join(", ", parts.Take(parts.Count - 1)) + " e " + parts[^1];

    /// <summary>A mesma região noutra leitura da peça (outra posição, ou o arquivo aberto de novo): mesmo tipo, Ø e lugar; null = não achada.</summary>
    public static int? Find(IReadOnlyList<PartRegion> regions, RegionKind kind, double diameter, double depth, Point3 place) => regions.Index()
        .Where(r => r.Item.Kind == kind && Math.Abs(r.Item.Diameter - diameter) <= SamePlace && r.Item.Place.DistanceTo(place) <= SamePlace)
        .OrderBy(r => Math.Abs(r.Item.Depth - depth)).Select(r => (int?)r.Index).FirstOrDefault();

    /// <summary>Diferença (mm) aceita no lugar e no Ø para ser a mesma região.</summary>
    private const double SamePlace = 0.1;


    /// <summary>Os lados depois de girar a peça como no Trabalho.</summary>
    public static PartSides Turn(PartSides sides, IEnumerable<ModelTurn> turns)
    {
        foreach (ModelTurn turn in turns)
        {
            var next = PartSides.None;
            foreach ((PartSides side, Point3 way) in Ways.Where(w => sides.HasFlag(w.Side)))
            {
                Point3 to = TriangleMesh.Turn(turn, way);
                next |= Ways.First(w => w.Way.Dot(to) > 0.5).Side;
            }

            sides = next;
        }

        return sides;
    }

    /// <summary>Os lados por onde uma ferramenta do Ø do furo entra reto nele, sem peça no caminho. Furo inclinado: nenhum.</summary>
    public static PartSides OpensTo(TriangleMesh mesh, MeshFace hole) => hole.Axis is not { } axis ? PartSides.None
        : Ways.Where(w => Math.Abs(axis.Dot(w.Way)) >= CosFacing && Share(mesh, Mouth(hole, w.Way), w.Way) >= 1 - 1e-9).Aggregate(PartSides.None, (s, w) => s | w.Side);

    /// <summary>"X+", "por cima"…, na ordem fixa dos lados.</summary>
    public static string Text(PartSides sides) => string.Join(", ", Ways.Where(w => sides.HasFlag(w.Side)).Select(w => w.Side switch
    {
        PartSides.XPlus => "X+",
        PartSides.XMinus => "X−",
        PartSides.YPlus => "Y+",
        PartSides.YMinus => "Y−",
        PartSides.ZPlus => "por cima",
        _ => "por baixo",
    }));

    /// <summary>Faces ligadas por canto interno. Aresta dos dois jeitos (raro) conta pelo comprimento maior.</summary>
    private static Dictionary<int, HashSet<int>> InnerCorners(MeshFeatures features)
    {
        TriangleMesh mesh = features.Mesh;
        var edges = new Dictionary<((long, long, long), (long, long, long)), int>();
        var balance = new Dictionary<(int, int), double>();
        for (int t = 0; t < mesh.TriangleCount; t++)
        {
            if (features.FaceOf(t) < 0)
            {
                continue;
            }

            (Point3 a, Point3 b, Point3 c) = mesh.Triangle(t);
            foreach ((Point3 p, Point3 q) in new[] { (a, b), (b, c), (c, a) })
            {
                (long, long, long) kp = MeshFeatures.Key(p), kq = MeshFeatures.Key(q);
                if (edges.Remove((kq, kp), out int other))
                {
                    int f = features.FaceOf(t), g = features.FaceOf(other);
                    if (f != g)
                    {
                        // seno da dobra, medido pela ponta do triângulo vizinho que não é da aresta
                        Point3 n = Normal(mesh, t), m = Normal(mesh, other);
                        double length = p.DistanceTo(q);
                        double sine = Cross(m, n).Dot(By(q - p, 1 / Math.Max(length, 1e-9)));
                        (int, int) pair = (Math.Min(f, g), Math.Max(f, g));
                        balance[pair] = balance.GetValueOrDefault(pair) + (sine > ConcaveSine ? length : sine < -ConcaveSine ? -length : 0);
                    }
                }
                else
                {
                    edges.TryAdd((kp, kq), t);
                }
            }
        }

        var inner = new Dictionary<int, HashSet<int>>();
        foreach (((int f, int g), double sum) in balance.Where(b => b.Value > 0))
        {
            (inner.TryGetValue(f, out HashSet<int>? x) ? x : inner[f] = []).Add(g);
            (inner.TryGetValue(g, out HashSet<int>? y) ? y : inner[g] = []).Add(f);
        }

        return inner;
    }

    /// <summary>
    /// Dois fundos em alturas diferentes encostados na mesma parede são duas regiões: separa pelo lado com mais fundo e dá as outras faces
    /// ao fundo mais perto delas.
    /// </summary>
    private static IEnumerable<List<int>> ByFloor(MeshFeatures features, List<int> group, Dictionary<int, HashSet<int>> inner, Dictionary<int, int> facing, HashSet<int> reached)
    {
        var main = group.Where(reached.Contains).GroupBy(f => facing[f]).OrderByDescending(g => Math.Round(g.Sum(f => features.Faces[f].Area), 2)).FirstOrDefault();
        if (main is null)
        {
            return [group];
        }

        Point3 way = Ways[main.Key].Way;
        List<List<int>> parts = [];
        double last = double.NaN;
        foreach (int f in main.OrderBy(f => features.Faces[f].Center.Dot(way)))
        {
            double z = features.Faces[f].Center.Dot(way);
            if (parts.Count == 0 || z - last > Tolerance)
            {
                parts.Add([]);
            }

            parts[^1].Add(f);
            last = z;
        }

        if (parts.Count == 1)
        {
            return [group];
        }

        var taken = new HashSet<int>(main);
        List<List<int>> front = [.. parts.Select(p => p.ToList())];
        while (front.Any(f => f.Count > 0))
        {
            for (int i = 0; i < parts.Count; i++)
            {
                front[i] = [.. front[i].SelectMany(f => inner.GetValueOrDefault(f) ?? []).Distinct().Where(taken.Add)];
                parts[i].AddRange(front[i]);
            }
        }

        return parts;
    }

    private static Found? Region(MeshFeatures features, List<int> group, Dictionary<int, HashSet<int>> inner, Dictionary<int, int> facing, HashSet<int> reached)
    {
        TriangleMesh mesh = features.Mesh;
        List<MeshFace> faces = [.. group.Select(i => features.Faces[i])];
        Bounds3 box = faces.Aggregate(Bounds3.Empty, (b, f) => b.Include(f.Box.Min).Include(f.Box.Max));
        if (faces.Where(f => f.Kind == FaceKind.Hole).MaxBy(f => f.Diameter) is { } hole && Fits(faces, hole))
        {
            Point3 axis = hole.Axis!.Value;
            int way = Array.FindIndex(Ways, w => Math.Abs(axis.Dot(w.Way)) >= CosFacing);
            double tilt = way >= 0 ? 0 : Math.Acos(Math.Min(1, Ways.Max(w => axis.Dot(w.Way)))) * 180 / Math.PI;
            PartSides round = OpensTo(mesh, hole);

            // só a parede e o fundo de broca (ou plano, sem nada dentro) é furo; com mais alguma coisa é rebaixo
            List<MeshFace> rest = [.. faces.Where(f => f.Id != hole.Id)];
            bool plain = rest.Count == 0 || (rest.Count == 1 && OneRing(features, rest[0]));
            return new Found(plain ? RegionKind.Hole : RegionKind.Recess, group, round, Math.PI * hole.Diameter * hole.Diameter / 4, hole.Depth, hole.Diameter, tilt, box, way >= 0 ? Ways[way].Side : PartSides.None);
        }

        List<int> floors = [.. group.Where(reached.Contains)];
        List<int> walls = [.. group.Where(facing.ContainsKey)];
        if (walls.Count == 0)
        {
            return null; // chanfro, raio ou parede de fora: não é região
        }

        List<Point3> from = [.. (floors.Count > 0 ? floors : walls).SelectMany(f => Samples(mesh, features.Faces[f]))];
        PartSides opens = Ways.Where(w => Share(mesh, from, w.Way) >= OpenShare).Aggregate(PartSides.None, (s, w) => s | w.Side);
        if (floors.Count == 0)
        {
            int axis = Array.FindIndex((PartSides[])[PartSides.XPlus | PartSides.XMinus, PartSides.YPlus | PartSides.YMinus, PartSides.ZPlus | PartSides.ZMinus], p => opens == p);
            if (axis < 0)
            {
                return group.Count > 1 ? new Found(RegionKind.Unknown, group, opens, 0, 0, 0, 0, box, PartSides.None) : null;
            }

            Point3 s = box.Max - box.Min;
            (double foot, double through) = axis switch { 0 => (s.Y * s.Z, s.X), 1 => (s.X * s.Z, s.Y), _ => (s.X * s.Y, s.Z) };
            return new Found(RegionKind.Window, group, opens, foot, through, 0, 0, box, axis switch { 0 => PartSides.XPlus, 1 => PartSides.YPlus, _ => PartSides.ZPlus });
        }

        var main = floors.GroupBy(f => facing[f]).Select(g => (Way: g.Key, Area: g.Sum(f => features.Faces[f].Area))).OrderByDescending(g => Math.Round(g.Area, 2)).First();
        double depth = Height(box.Max, box.Min, Ways[main.Way].Way) - features.Faces[floors.First(f => facing[f] == main.Way)].Center.Dot(Ways[main.Way].Way);
        RegionKind kind = group.Count == 1 ? RegionKind.Unknown : Corner(opens) ? RegionKind.Step : RegionKind.Pocket;
        return new Found(kind, group, opens, main.Area, depth, 0, 0, box, Ways[main.Way].Side);
    }

    /// <summary>Aberto em três eixos: dois lados vizinhos além da saída. Fechado, aberto de um lado e canal ficam em um ou dois eixos.</summary>
    private static bool Corner(PartSides s) =>
        (s & (PartSides.XPlus | PartSides.XMinus)) != 0 && (s & (PartSides.YPlus | PartSides.YMinus)) != 0 && (s & (PartSides.ZPlus | PartSides.ZMinus)) != 0;

    /// <summary>As outras faces do grupo ficam dentro do furo (o fundo, a calota); senão é um bolsão que tem um trecho redondo.</summary>
    private static bool Fits(List<MeshFace> faces, MeshFace hole)
    {
        // na direção do furo pode sobrar o cone do fundo; para os lados, nada
        Point3 a = hole.Axis!.Value;
        double Slack(double along) => Math.Abs(along) > 0.5 ? hole.Diameter : Math.Max(Tolerance, hole.Diameter * 0.02);
        (double x, double y, double z) = (Slack(a.X), Slack(a.Y), Slack(a.Z));
        return faces.All(f => f.Box.Min.X >= hole.Box.Min.X - x && f.Box.Max.X <= hole.Box.Max.X + x
            && f.Box.Min.Y >= hole.Box.Min.Y - y && f.Box.Max.Y <= hole.Box.Max.Y + y
            && f.Box.Min.Z >= hole.Box.Min.Z - z && f.Box.Max.Z <= hole.Box.Max.Z + z);
    }

    /// <summary>Pontos na boca do furo daquele lado, perto da parede e a meio raio: a saída está livre só se todos saem.</summary>
    private static List<Point3> Mouth(MeshFace hole, Point3 way)
    {
        Point3 axis = hole.Axis!.Value, center = hole.Center + By(way, (hole.Depth / 2) - Lift);
        Point3 side = Math.Abs(axis.Z) < 0.9 ? new Point3(0, 0, 1) : new Point3(1, 0, 0);
        Point3 u = Cross(axis, side), v = Cross(axis, u);
        u = By(u, 1 / Math.Sqrt(u.Dot(u)));
        v = By(v, 1 / Math.Sqrt(v.Dot(v)));
        var points = new List<Point3>();
        foreach (double r in (double[])[0.45, 0.9])
        {
            for (int i = 0; i < 12; i++)
            {
                double a = (i + 0.37) * Math.PI / 6;
                points.Add(center + By(u, Math.Cos(a) * r * hole.Diameter / 2) + By(v, Math.Sin(a) * r * hole.Diameter / 2));
            }
        }

        return points;
    }

    /// <summary>Pontos espalhados pela face, um pouco para fora dela: mais nos triângulos grandes, no máximo uns 60.</summary>
    private static List<Point3> Samples(TriangleMesh mesh, MeshFace face)
    {
        var points = new List<Point3>();
        foreach (int t in face.Triangles.OrderByDescending(t => Area(mesh, t)).Take(20))
        {
            (Point3 a, Point3 b, Point3 c) = mesh.Triangle(t);
            int n = Area(mesh, t) > face.Area / 20 ? 3 : 1;
            for (int i = 0; i < n; i++)
            {
                (double x, double y, double z) = n == 1 ? (1.0 / 3, 1.0 / 3, 1.0 / 3) : (i == 0 ? 0.7 : 0.15, i == 1 ? 0.7 : 0.15, i == 2 ? 0.7 : 0.15);
                points.Add(By(a, x) + By(b, y) + By(c, z) + By(face.Normal, Lift));
            }
        }

        return points;
    }

    /// <summary>Parte dos pontos que sai da peça naquela direção sem bater em nada.</summary>
    private static double Share(TriangleMesh mesh, List<Point3> points, Point3 way)
    {
        if (points.Count == 0)
        {
            return 0;
        }

        // uma passada pela malha, com a caixa do triângulo antes da conta do raio
        var hit = new bool[points.Count];
        for (int t = 0; t < mesh.TriangleCount; t++)
        {
            (Point3 a, Point3 b, Point3 c) = mesh.Triangle(t);
            var min = new Point3(Math.Min(a.X, Math.Min(b.X, c.X)), Math.Min(a.Y, Math.Min(b.Y, c.Y)), Math.Min(a.Z, Math.Min(b.Z, c.Z)));
            var max = new Point3(Math.Max(a.X, Math.Max(b.X, c.X)), Math.Max(a.Y, Math.Max(b.Y, c.Y)), Math.Max(a.Z, Math.Max(b.Z, c.Z)));
            for (int i = 0; i < hit.Length; i++)
            {
                Point3 p = points[i];
                if (hit[i] || Misses(p.X, way.X, min.X, max.X) || Misses(p.Y, way.Y, min.Y, max.Y) || Misses(p.Z, way.Z, min.Z, max.Z))
                {
                    continue;
                }

                hit[i] = MeshFeatures.RayTriangle(p, way, a, b, c) > 0;
            }
        }

        return (double)hit.Count(h => !h) / points.Count;
    }

    private static bool Misses(double at, double way, double min, double max) => way > 0.5 ? max < at : way < -0.5 ? min > at : at < min || at > max;

    /// <summary>A borda da face é um laço só: nada dentro dela.</summary>
    private static bool OneRing(MeshFeatures features, MeshFace face) => features.RingCount(face) <= 1;

    private static double Height(Point3 max, Point3 min, Point3 way) => Math.Max(max.Dot(way), min.Dot(way));

    private static Point3 Cross(Point3 a, Point3 b) => Rendering.ViewCamera.Cross(a, b);

    private static Point3 By(Point3 p, double k) => new(p.X * k, p.Y * k, p.Z * k);

    private static Point3 Raw(TriangleMesh mesh, int t)
    {
        (Point3 a, Point3 b, Point3 c) = mesh.Triangle(t);
        return Cross(b - a, c - a);
    }

    private static double Area(TriangleMesh mesh, int t)
    {
        Point3 n = Raw(mesh, t);
        return Math.Sqrt(n.Dot(n)) / 2;
    }

    private static Point3 Normal(TriangleMesh mesh, int t)
    {
        Point3 n = Raw(mesh, t);
        return By(n, 1 / Math.Max(Math.Sqrt(n.Dot(n)), 1e-12));
    }

    /// <summary>
    /// Os nomes: furo e rebaixo pelo Ø; bolsão, degrau e janela numerados do menor para o maior (fundo, depois profundidade, depois
    /// distância do meio da peça). Degrau e janela únicos ficam sem número.
    /// </summary>
    private static List<(PartRegion Region, List<Found> Items)> Named(List<Found> found)
    {
        var list = new List<(PartRegion, List<Found>)>();
        foreach (RegionKind kind in (RegionKind[])[RegionKind.Step, RegionKind.Pocket, RegionKind.Window])
        {
            List<Found> same = [.. InOrder(found.Where(f => f.Kind == kind))];
            string word = kind switch { RegionKind.Step => "Degrau", RegionKind.Pocket => "Bolsão", _ => "Janela" };
            for (int i = 0; i < same.Count; i++)
            {
                list.Add((Of(same[i], same.Count == 1 && kind != RegionKind.Pocket ? word : $"{word} {i + 1}"), [same[i]]));
            }
        }

        // iguais no Ø, na profundidade e no lado por onde abrem: um grupo só
        var round = new List<((RegionKind, double, double) Same, string Name, string Depth, List<Found> Items)>();
        foreach (IGrouping<(RegionKind, double, double, double, PartSides), Found> g in found.Where(f => f.Kind is RegionKind.Recess or RegionKind.Hole)
            .GroupBy(f => (f.Kind, Math.Round(f.Diameter, 1), Math.Round(f.Depth, 1), Math.Round(f.Tilt), f.Opens))
            .OrderBy(g => g.Key.Item1).ThenBy(g => g.Key.Item2).ThenBy(g => g.Key.Item4).ThenBy(g => g.Key.Item3).ThenBy(g => Math.Round(g.Min(f => f.FromMiddle), 1)))
        {
            List<Found> items = [.. InOrder(g)];
            string word = g.Key.Item1 == RegionKind.Recess ? items.Count > 1 ? "Rebaixos" : "Rebaixo" : items.Count > 1 ? "Furos" : "Furo";
            string name = $"{word} Ø{g.Key.Item2.ToString("0.#", Br)}" + (g.Key.Item4 > 0 ? $" inclinado{(items.Count > 1 ? "s" : "")} a {g.Key.Item4.ToString("0", Br)}°" : "")
                + (items.Count > 1 ? $" ({items.Count})" : "");
            round.Add(((g.Key.Item1, g.Key.Item2, g.Key.Item4), name, $", {g.Key.Item3.ToString("0.#", Br)} mm", items));
        }

        foreach (((RegionKind, double, double) same, string name, string depth, List<Found> items) in round)
        {
            // mesmo tipo e Ø: a profundidade separa; se ela também for igual, o número
            string full = round.Count(r => r.Same == same) > 1 ? name + depth : name;
            List<List<Found>> twins = [.. round.Where(r => r.Same == same && r.Depth == depth).Select(r => r.Items)];
            if (twins.Count > 1)
            {
                full = (round.All(r => r.Same != same || r.Depth == depth) ? name : full) + $" nº {twins.IndexOf(items) + 1}";
            }

            list.Add((Of(items[0], full) with
            {
                Faces = [.. items.SelectMany(i => i.Faces)], Count = items.Count,
                Box = items.Aggregate(Bounds3.Empty, (b, i) => b.Include(i.Box.Min).Include(i.Box.Max)),
            }, items));
        }

        list.AddRange(InOrder(found.Where(f => f.Kind == RegionKind.Unknown)).Select(f => (Of(f, UnknownName), new List<Found> { f })));
        return list;
    }

    private static PartRegion Of(Found f, string name) => new(f.Kind, name, f.Faces, f.Opens, f.Size, f.Depth, f.Diameter, 1, f.Box) { Way = f.Way };

    private static IEnumerable<Found> InOrder(IEnumerable<Found> found) => found.OrderBy(f => Math.Round(f.Size, 1)).ThenBy(f => Math.Round(f.Depth, 2)).ThenBy(f => Math.Round(f.FromMiddle, 1))
        .ThenBy(f => Math.Round(f.Low.X, 2)).ThenBy(f => Math.Round(f.Low.Y, 2)).ThenBy(f => Math.Round(f.Low.Z, 2));
}
