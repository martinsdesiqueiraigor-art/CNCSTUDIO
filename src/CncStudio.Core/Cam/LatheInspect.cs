using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;

namespace CncStudio.Core.Cam;

/// <summary>CAM-GEOM-01: medidas do Inspecionar no torno, tiradas do perfil (as mesmas do programa).</summary>
public static class LatheInspect
{
    public static InspectFacts Of(LatheGeoItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        double length = item.ZFront - item.ZBack;
        var lines = new List<(string, string)>();
        string kind, value;
        if (item.Group == LatheGeoGroup.NotTurned)
        {
            string name = item.Count > 1 ? item.Name[(item.Name.IndexOf('×', StringComparison.Ordinal) + 2)..] : item.Name;
            (kind, value) = (item.Diameter > 0 ? name.Split(" Ø")[0] : name, item.Diameter > 0 ? $"Ø{N(item.Diameter)} mm" : N(length) + " mm");
            if (item.Count > 1)
            {
                lines.Add(("Quantidade", N(item.Count)));
            }

            if (name.IndexOf(" em Ø", StringComparison.Ordinal) is > 0 and var at)
            {
                lines.Add(("Centros em", name[(at + 4)..] + " mm"));
            }
        }
        else
        {
            Segment2 s = item.Line!.Value;
            double big = 2 * Math.Max(s.Start.Y, s.End.Y), small = 2 * Math.Min(s.Start.Y, s.End.Y);
            string both = $"Ø{N(2 * s.Start.Y)} → Ø{N(2 * s.End.Y)}";
            switch (item.Shape)
            {
                case LatheGeoShape.Cylinder:
                    (kind, value) = (item.Group switch { LatheGeoGroup.Bore => "Furo do centro", LatheGeoGroup.Outside => "Diâmetro externo", _ => "Lado do canal de face" }, $"Ø{N(item.Diameter)} mm");
                    break;
                case LatheGeoShape.Face:
                    (kind, value) = (item.Name.Split(" Ø")[0], $"Ø{N(big)}" + (small > 1e-6 ? $" / Ø{N(small)}" : "") + " mm");
                    lines.Add(("Largura no raio", N((big - small) / 2) + " mm"));
                    break;
                case LatheGeoShape.Chamfer:
                    (kind, value) = ("Chanfro", ShortText(item)!);
                    lines.Add(("Diâmetros", both));
                    break;
                case LatheGeoShape.Arc:
                    (kind, value) = ("Raio", ShortText(item)! + " mm");
                    lines.Add(("Diâmetros", both));
                    break;
                default:
                    (kind, value) = ("Cone", ShortText(item)!);
                    lines.Add(("Diâmetros", both));
                    break;
            }
        }

        if (length > 0.005)
        {
            lines.Add((item.Group == LatheGeoGroup.NotTurned ? "Profundidade" : "Comprimento", N(length) + " mm"));
        }

        lines.Add(("Z", item.ZText[2..]));
        return new InspectFacts(kind, value, lines);
    }

    /// <summary>Texto da cota com seta: "2×45°" no chanfro, "R3" no raio, "18,4°" (ângulo com o eixo) no cone; null nos outros.</summary>
    public static string? ShortText(LatheGeoItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.Line is not { } s)
        {
            return null;
        }

        double dz = Math.Abs(s.End.X - s.Start.X), dr = Math.Abs(s.End.Y - s.Start.Y);
        string angle = PartGeometryList.Number(Math.Round(Math.Atan2(dr, dz) * 180 / Math.PI, 1)) + "°";
        return item.Shape switch { LatheGeoShape.Chamfer => $"{N(dz)}×{angle}", LatheGeoShape.Arc => "R" + N(s.Radius), LatheGeoShape.Cone => angle, _ => null };
    }

    /// <summary>Distância entre dois trechos do perfil: duas faces (em Z) ou dois diâmetros (no raio); null quando não são paralelos.</summary>
    public static (double Value, bool AlongZ)? Gap(LatheGeoItem a, LatheGeoItem b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        return a.Line is null || b.Line is null || a.Shape != b.Shape ? null
            : a.Shape == LatheGeoShape.Face ? (Math.Abs(a.ZFront - b.ZFront), true)
            : a.Shape == LatheGeoShape.Cylinder ? (Math.Abs(a.Diameter - b.Diameter) / 2, false) : null;
    }

    /// <summary>A mesma distância com a linha no 3D; com furo fora do centro, a da malha.</summary>
    public static InspectGap? Gap(LatheGeometryList list, LatheGeoPick a, LatheGeoPick b)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        if (Gap(a.Item, b.Item) is { } gap)
        {
            Point3 to = a.At;
            if (gap.AlongZ)
            {
                to = new Point3(b.Item.ZFront, a.At.Y, a.At.Z);
            }
            else if (Math.Sqrt((a.At.Y * a.At.Y) + (a.At.Z * a.At.Z)) is > 1e-9 and var r)
            {
                double k = b.Item.Diameter / 2 / r;
                to = new Point3(a.At.X, a.At.Y * k, a.At.Z * k);
            }

            return new InspectGap(gap.Value, gap.AlongZ ? "Entre as faces, em Z" : "Entre os diâmetros, no raio", a.At, to);
        }

        return a.Item.Group != LatheGeoGroup.NotTurned && b.Item.Group != LatheGeoGroup.NotTurned ? null
            : list.FaceOf(a) is { } fa && list.FaceOf(b) is { } fb && fa.Id != fb.Id ? MeshInspect.Gap(fa, a.At, fb) : null;
    }

    private static string N(double v) => PartGeometryList.Number(v);
}
