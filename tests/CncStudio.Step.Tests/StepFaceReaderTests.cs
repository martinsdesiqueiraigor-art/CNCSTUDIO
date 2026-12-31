using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;
using CncStudio.Step;

namespace CncStudio.Step.Tests;

/// <summary>Teste que precisa da ponte nativa: pulado sem ela, a não ser no workflow da ponte (PONTE_OBRIGATORIA=1).</summary>
public sealed class PonteFactAttribute : FactAttribute
{
    public PonteFactAttribute()
    {
        string name = OperatingSystem.IsWindows() ? "CasillasStep.dll" : "libCasillasStep.so";
        if (!File.Exists(Path.Combine(AppContext.BaseDirectory, name)) && Environment.GetEnvironmentVariable("PONTE_OBRIGATORIA") != "1")
        {
            Skip = "Sem a ponte nativa: compilar src/CncStudio.Step.Native e passar -p:PonteNativa.";
        }
    }
}

public class StepFaceReaderTests
{
    private static readonly byte[] F1 = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "F1.step"));

    [PonteFact]
    public void F1_tem_as_73_faces_do_CAD_nos_tipos_certos()
    {
        StepFacesResult r = StepFaceReader.Read(F1);
        Assert.True(r.Ok, r.Error);
        Assert.Null(r.Notice);
        Assert.Equal(73, r.Faces.Count);
        Assert.Equal((36, 29, 5, 1, 2, 0), (Count(r, StepSurfaceKind.Plane), Count(r, StepSurfaceKind.Cylinder), Count(r, StepSurfaceKind.Cone),
            Count(r, StepSurfaceKind.Sphere), Count(r, StepSurfaceKind.Torus), Count(r, StepSurfaceKind.Free)));
    }

    [PonteFact]
    public void F1_raio_e_posicao_sao_os_escritos_no_arquivo()
    {
        StepFacesResult r = StepFaceReader.Read(F1);
        Assert.True(r.Ok, r.Error);
        var left = Written(Encoding.Latin1.GetString(F1));
        Assert.Equal(37, left.Count);
        foreach (StepFace f in r.Faces.Where(f => f.Kind != StepSurfaceKind.Plane))
        {
            int at = left.FindIndex(w => w.Kind == f.Kind && Near(w.Radius, f.Radius) && Near(w.Minor, f.MinorRadius)
                && Near(w.At.X, f.Origin.X) && Near(w.At.Y, f.Origin.Y) && Near(w.At.Z, f.Origin.Z));
            Assert.True(at >= 0, "Face sem par no arquivo: " + f);
            left.RemoveAt(at);
        }

        Assert.Empty(left);
        Assert.All(r.Faces.Where(f => f.Kind == StepSurfaceKind.Cone), f => Assert.Equal(45, f.HalfAngleDegrees, 4));
    }

    [PonteFact]
    public void F1_furos_batem_com_os_da_malha()
    {
        StepFacesResult r = StepFaceReader.Read(F1);
        Assert.True(r.Ok, r.Error);
        List<MeshFace> holes = [.. MeshFeatures.Analyze(StepMeshReader.Read(F1).Mesh!).Faces.Where(f => f.Kind == FaceKind.Hole)];
        Assert.Equal(10, holes.Count);
        foreach (MeshFace h in holes)
        {
            Assert.Single(r.Faces, f => f.Kind == StepSurfaceKind.Cylinder && f.Reversed && Math.Abs((2 * f.Radius) - h.Diameter) < 0.001 && FromAxis(f, h.Center) < 0.001
                && Math.Abs(f.Area - h.Area) < h.Area * 0.01);
        }
    }

    [PonteFact]
    public void Todo_triangulo_sabe_a_sua_face_e_fica_em_cima_dela()
    {
        StepFacesResult r = StepFaceReader.Read(F1);
        Assert.True(r.Ok, r.Error);
        Assert.Equal(r.Mesh!.TriangleCount, r.FaceOfTriangle.Count);
        Assert.All(r.Faces, f => Assert.True(f.TriangleCount > 0));
        for (int t = 0; t < r.Mesh.TriangleCount; t++)
        {
            StepFace f = r.Faces[r.FaceOfTriangle[t]];
            (Point3 a, Point3 b, Point3 c) = r.Mesh.Triangle(t);
            foreach (Point3 p in new[] { a, b, c })
            {
                Assert.InRange(Distance(f, p), 0, 0.001);
            }
        }

        // a mesma peça da leitura de hoje
        TriangleMesh today = StepMeshReader.Read(F1).Mesh!;
        Assert.Equal(today.Volume, r.Mesh.Volume, 0);
        Assert.Equal(today.Bounds.Max.X, r.Mesh.Bounds.Max.X, 4);
        Assert.Equal(today.Bounds.Min.Z, r.Mesh.Bounds.Min.Z, 4);
    }

    [PonteFact]
    public void Arquivo_ruim_vira_erro_em_portugues_e_nao_derruba()
    {
        byte[] random = new byte[5000];
        new Random(1).NextBytes(random);
        foreach (byte[] bad in new[] { F1[..60000], Encoding.ASCII.GetBytes("isto nao e um STEP\n"), random })
        {
            StepFacesResult r = StepFaceReader.Read(bad);
            Assert.False(r.Ok);
            Assert.Contains("STEP", r.Error);
        }

        Assert.Equal("O arquivo STEP está vazio.", StepFaceReader.Read([]).Error);
        Assert.False(StepFaceReader.Read(F1, 0).Ok);
        Assert.True(StepFaceReader.Read(F1).Ok); // continua lendo depois dos erros
    }

    [PonteFact]
    public void Face_que_nao_deu_para_ler_vira_aviso()
    {
        string text = Encoding.Latin1.GetString(F1);
        string broken = Regex.Replace(text, @"(SPHERICAL_SURFACE\('',#\d+,)16\.25\d*\)", "$1-1.0)");
        Assert.NotEqual(text, broken);
        StepFacesResult r = StepFaceReader.Read(Encoding.Latin1.GetBytes(broken));
        Assert.True(r.Ok, r.Error);
        Assert.Equal(72, r.Faces.Count);
        Assert.Contains("1 face do arquivo não pôde ser lida", r.Notice);
    }

    private static int Count(StepFacesResult r, StepSurfaceKind kind) => r.Faces.Count(f => f.Kind == kind);

    private static bool Near(double a, double b) => Math.Abs(a - b) <= 0.0001;

    /// <summary>Superfícies curvas escritas no texto do STEP (sem passar pelo OpenCASCADE).</summary>
    private static List<(StepSurfaceKind Kind, Point3 At, double Radius, double Minor)> Written(string step)
    {
        var entity = Regex.Matches(step, @"(#\d+)\s*=\s*([^;]*);").ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);
        double[] Numbers(string s) => [.. Regex.Matches(s, @"-?\d+\.\d*(?:E[-+]?\d+)?").Select(m => double.Parse(m.Value, CultureInfo.InvariantCulture))];
        var found = new List<(StepSurfaceKind, Point3, double, double)>();
        foreach (string s in entity.Values)
        {
            Match m = Regex.Match(s, @"^(CYLINDRICAL|CONICAL|SPHERICAL|TOROIDAL)_SURFACE\s*\('',\s*(#\d+),(.*)\)$", RegexOptions.Singleline);
            if (!m.Success)
            {
                continue;
            }

            StepSurfaceKind kind = m.Groups[1].Value switch
            {
                "CYLINDRICAL" => StepSurfaceKind.Cylinder,
                "CONICAL" => StepSurfaceKind.Cone,
                "SPHERICAL" => StepSurfaceKind.Sphere,
                _ => StepSurfaceKind.Torus,
            };
            double[] size = Numbers(m.Groups[3].Value);
            double[] at = Numbers(entity[Regex.Match(entity[m.Groups[2].Value], @"#\d+").Value]);
            found.Add((kind, new Point3(at[0], at[1], at[2]), size[0], kind == StepSurfaceKind.Torus ? size[1] : 0));
        }

        return found;
    }

    private static double Dot(Point3 a, Point3 b) => (a.X * b.X) + (a.Y * b.Y) + (a.Z * b.Z);

    private static double FromAxis(StepFace f, Point3 p) => Split(f, p).Radial;

    private static (double Along, double Radial) Split(StepFace f, Point3 p)
    {
        Point3 d = p - f.Origin;
        double along = Dot(d, f.Axis);
        return (along, Math.Sqrt(Math.Max(0, Dot(d, d) - (along * along))));
    }

    /// <summary>Distância do ponto à superfície exata da face.</summary>
    private static double Distance(StepFace f, Point3 p)
    {
        (double along, double radial) = Split(f, p);
        double half = f.HalfAngleDegrees * Math.PI / 180;
        return Math.Abs(f.Kind switch
        {
            StepSurfaceKind.Plane => along,
            StepSurfaceKind.Cylinder => radial - f.Radius,
            StepSurfaceKind.Cone => (radial - f.Radius - (along * Math.Tan(half))) * Math.Cos(half),
            StepSurfaceKind.Sphere => Math.Sqrt((along * along) + (radial * radial)) - f.Radius,
            StepSurfaceKind.Torus => Math.Sqrt((along * along) + ((radial - f.Radius) * (radial - f.Radius))) - f.MinorRadius,
            _ => 0,
        });
    }
}
