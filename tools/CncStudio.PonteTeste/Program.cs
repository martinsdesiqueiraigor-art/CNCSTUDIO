using System.Diagnostics;
using System.Globalization;
using System.Text;
using CncStudio.Core.Cam3D;
using CncStudio.Step;

// STEP-PONTE-01: lista as faces exatas de um STEP pela ponte nativa. Sem argumento, confere a F1 embutida.
// Para outra peça, arrastar o arquivo .step para cima do .exe. "--sem-pausa" é para o workflow.
Console.OutputEncoding = Encoding.UTF8;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
string? path = args.FirstOrDefault(a => !a.StartsWith("--", StringComparison.Ordinal));
int result;
try
{
    result = path is null ? CheckF1() : List(File.ReadAllBytes(path), Path.GetFileName(path)).Ok ? 0 : 1;
}
catch (Exception e) when (e is IOException or UnauthorizedAccessException)
{
    Console.WriteLine("Não consegui abrir o arquivo: " + e.Message);
    result = 1;
}

if (!args.Contains("--sem-pausa"))
{
    Console.WriteLine();
    Console.WriteLine("Tecle Enter para fechar.");
    Console.ReadLine();
}

return result;

static StepFacesResult List(byte[] step, string name)
{
    var clock = Stopwatch.StartNew();
    StepFacesResult r = StepFaceReader.Read(step);
    Console.WriteLine($"{name}: {clock.ElapsedMilliseconds} ms");
    if (!r.Ok)
    {
        Console.WriteLine("ERRO: " + r.Error);
        return r;
    }

    int n = 0;
    foreach (StepFace f in r.Faces)
    {
        n++;
        string size = f.Kind switch
        {
            StepSurfaceKind.Cylinder or StepSurfaceKind.Sphere => $"R {f.Radius:0.####}",
            StepSurfaceKind.Cone => $"R {f.Radius:0.####}, {f.HalfAngleDegrees:0.###} graus por lado",
            StepSurfaceKind.Torus => $"R {f.Radius:0.####}, filete R {f.MinorRadius:0.####}",
            _ => "",
        };
        string at = f.Kind == StepSurfaceKind.Free ? "" : $"em X{f.Origin.X:0.###} Y{f.Origin.Y:0.###} Z{f.Origin.Z:0.###}, eixo {f.Axis.X:0.###} {f.Axis.Y:0.###} {f.Axis.Z:0.###}";
        Console.WriteLine($"{n,4}  {Name(f.Kind),-9} {size,-32} area {f.Area,10:0.0} mm2  {at}");
    }

    Console.WriteLine();
    Console.WriteLine($"{r.Faces.Count} faces: " + string.Join(", ", r.Faces.GroupBy(f => f.Kind).OrderBy(g => g.Key).Select(g => $"{g.Count()} {Name(g.Key)}")));
    if (r.Notice is { } notice)
    {
        Console.WriteLine("AVISO: " + notice);
    }

    return r;
}

static int CheckF1()
{
    using Stream s = typeof(Program).Assembly.GetManifestResourceStream("F1.step")!;
    using var copy = new MemoryStream();
    s.CopyTo(copy);
    byte[] step = copy.ToArray();
    StepFacesResult r = List(step, "F1 embutida");
    bool all = Check("73 faces: 36 planos, 29 cilindros, 5 cones, 1 esfera e 2 toros", r.Ok
        && new[] { 36, 29, 5, 1, 2, 0 }.SequenceEqual(Enum.GetValues<StepSurfaceKind>().Select(k => r.Faces.Count(f => f.Kind == k))));
    all &= Check("esfera da calota com R 16,25", r.Faces.Any(f => f.Kind == StepSurfaceKind.Sphere && Math.Abs(f.Radius - 16.25) < 0.0001));
    all &= Check("todo triangulo sabe a sua face", r.Mesh is { } mesh && mesh.TriangleCount == r.FaceOfTriangle.Count && r.Faces.All(f => f.TriangleCount > 0));

    StepResult today = StepMeshReader.Read(step);
    int holes = 0, found = 0;
    foreach (MeshFace h in today.Ok ? MeshFeatures.Analyze(today.Mesh!).Faces.Where(f => f.Kind == FaceKind.Hole) : [])
    {
        holes++;
        found += r.Faces.Any(f => f.Kind == StepSurfaceKind.Cylinder && f.Reversed && Math.Abs((2 * f.Radius) - h.Diameter) < 0.001) ? 1 : 0;
    }

    all &= Check("os 10 furos que o CAM acha hoje tem o mesmo diametro", holes == 10 && found == 10);
    all &= Check("STEP cortado vira erro, sem fechar o programa", !StepFaceReader.Read(step[..60000]).Ok);
    var clock = Stopwatch.StartNew();
    StepFaceReader.Read(step);
    all &= Check($"leitura em ate 500 ms ({clock.ElapsedMilliseconds} ms)", clock.ElapsedMilliseconds <= 500);
    Console.WriteLine(all ? "TUDO CERTO" : "FALHOU");
    return all ? 0 : 1;
}

static bool Check(string what, bool ok)
{
    Console.WriteLine($"[{(ok ? "ok" : "FALHOU")}] {what}");
    return ok;
}

static string Name(StepSurfaceKind kind) => kind switch
{
    StepSurfaceKind.Plane => "plano",
    StepSurfaceKind.Cylinder => "cilindro",
    StepSurfaceKind.Cone => "cone",
    StepSurfaceKind.Sphere => "esfera",
    StepSurfaceKind.Torus => "toro",
    _ => "livre",
};
