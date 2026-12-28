using System.Runtime.InteropServices;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;
using OcctNet.Wrapper;

namespace CncStudio.Step;

/// <summary>Tipo da superfície de uma face do CAD.</summary>
public enum StepSurfaceKind
{
    Plane,
    Cylinder,
    Cone,
    Sphere,
    Torus,

    /// <summary>Superfície livre (NURBS, extrusão, revolução…): sem raio nem eixo.</summary>
    Free,
}

/// <summary>
/// Uma face do CAD com as medidas exatas do arquivo (mm e graus), e não medidas nos triângulos.
/// <paramref name="Origin"/> e <paramref name="Axis"/>: um ponto e a direção do eixo (no plano, a direção é a da superfície).
/// <paramref name="Radius"/>: cilindro, esfera, cone (no ponto do eixo) e toro (raio maior); <paramref name="MinorRadius"/>: toro.
/// <paramref name="Reversed"/>: a face olha para o lado contrário da superfície (parede de furo, filete interno).
/// </summary>
public sealed record StepFace(
    StepSurfaceKind Kind,
    Point3 Origin,
    Point3 Axis,
    double Radius,
    double MinorRadius,
    double HalfAngleDegrees,
    double Area,
    bool Reversed,
    int TriangleCount);

/// <summary>
/// Faces do STEP ou o erro em português. <paramref name="FaceOfTriangle"/>: a face de cada triângulo de <paramref name="Mesh"/>.
/// <paramref name="Notice"/>: aviso para a tela (superfícies ignoradas, faces que não deu para ler).
/// </summary>
public sealed record StepFacesResult(IReadOnlyList<StepFace> Faces, TriangleMesh? Mesh, IReadOnlyList<int> FaceOfTriangle, string? Error, string? Notice = null)
{
    public bool Ok => Error is null;

    internal static StepFacesResult Failed(string error) => new([], null, [], error);
}

/// <summary>
/// STEP-PONTE-01 (teste): lê as faces exatas do STEP pela ponte nativa <c>CasillasStep</c> (src/CncStudio.Step.Native). Nenhuma tela
/// ou operação usa isto ainda, e a DLL não vai no Casillas: sem ela, a leitura devolve erro e nada mais muda.
/// </summary>
public static class StepFaceReader
{
    private const string Library = "CasillasStep";

    static StepFaceReader() => NativeLibrary.SetDllImportResolver(typeof(StepFaceReader).Assembly, (name, assembly, search) =>
    {
        if (name != Library)
        {
            return 0;
        }

        // a ponte usa as bibliotecas do OpenCASCADE do pacote: carregar a dele antes deixa todas à mão, em qualquer pasta
        NativeLibrary.TryLoad("OcctNetNative", typeof(OcctShape).Assembly, null, out _);
        return NativeLibrary.TryLoad(name, assembly, search, out nint handle) ? handle : 0;
    });

    /// <summary>Lê as faces do STEP dado em bytes, com a malha na precisão pedida (mm e rad, como em <see cref="StepMeshReader"/>).</summary>
    public static StepFacesResult Read(byte[] data, double linearDeflection = 0.05, double angularDeflection = 0.2)
    {
        if (data.Length == 0)
        {
            return StepFacesResult.Failed("O arquivo STEP está vazio.");
        }

        if (!(linearDeflection > 0) || !(angularDeflection > 0))
        {
            return StepFacesResult.Failed("O desvio da malha precisa ser maior que zero.");
        }

        nint reading = 0;
        try
        {
            byte[] step = StepMeshReader.PrepareGeometry(data, out string? notice);
            int code = casillas_step_ler(step, step.Length, linearDeflection, angularDeflection, out reading);
            if (code != 0)
            {
                return StepFacesResult.Failed(code == 2
                    ? "O STEP não tem nenhum sólido ou superfície que o Casillas consiga ler."
                    : "Não consegui ler este STEP: o arquivo está corrompido ou não é um STEP válido.");
            }

            int count = casillas_step_faces(reading);
            var faces = new List<StepFace>(count);
            var triangles = new List<(Point3, Point3, Point3)>();
            var faceOfTriangle = new List<int>();
            for (int i = 0; i < count; i++)
            {
                if (casillas_step_face(reading, i, out NativeFace f) != 0)
                {
                    return StepFacesResult.Failed($"O STEP foi aberto, mas não consegui medir a face {i + 1} de {count}.");
                }

                double[] p = new double[f.Triangles * 9];
                if (f.Triangles > 0 && casillas_step_triangulos(reading, i, p, f.Triangles) != 0)
                {
                    return StepFacesResult.Failed($"O STEP foi aberto, mas não consegui ler os triângulos da face {i + 1} de {count}.");
                }

                for (int k = 0; k < p.Length; k += 9)
                {
                    triangles.Add((new Point3(p[k], p[k + 1], p[k + 2]), new Point3(p[k + 3], p[k + 4], p[k + 5]), new Point3(p[k + 6], p[k + 7], p[k + 8])));
                    faceOfTriangle.Add(i);
                }

                StepSurfaceKind kind = f.Kind is >= 0 and <= 4 ? (StepSurfaceKind)f.Kind : StepSurfaceKind.Free;
                faces.Add(new StepFace(kind, new Point3(f.X, f.Y, f.Z), new Point3(f.AxisX, f.AxisY, f.AxisZ), f.Radius, f.MinorRadius,
                    f.HalfAngle * 180 / Math.PI, f.Area, f.Reversed != 0, f.Triangles));
            }

            int lost = casillas_step_perdidas(reading), bare = faces.Count(f => f.TriangleCount == 0);
            string[] notices = [.. new[]
            {
                notice,
                lost == 0 ? null : lost == 1 ? "1 face do arquivo não pôde ser lida e ficou de fora." : $"{lost} faces do arquivo não puderam ser lidas e ficaram de fora.",
                bare == 0 ? null : bare == 1 ? "1 face ficou sem triângulos." : $"{bare} faces ficaram sem triângulos.",
            }.OfType<string>()];
            return new StepFacesResult(faces, new TriangleMesh(triangles), faceOfTriangle, null, notices.Length == 0 ? null : string.Join(" ", notices));
        }
        catch (Exception e) when (e is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException)
        {
            return StepFacesResult.Failed("A ponte de leitura das faces do STEP não está neste computador.");
        }
        finally
        {
            if (reading != 0)
            {
                casillas_step_fechar(reading);
            }
        }
    }

    // Espelho de PonteFace (ponte.cpp): mesma ordem e mesmos tamanhos
    [StructLayout(LayoutKind.Sequential)]
    private struct NativeFace
    {
        public int Kind;
        public int Reversed;
        public int Triangles;
        public int Reserved;
        public double X, Y, Z;
        public double AxisX, AxisY, AxisZ;
        public double Radius;
        public double MinorRadius;
        public double HalfAngle;
        public double Area;
    }

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    private static extern int casillas_step_ler(byte[] data, int size, double linear, double angular, out nint reading);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    private static extern int casillas_step_faces(nint reading);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    private static extern int casillas_step_perdidas(nint reading);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    private static extern int casillas_step_face(nint reading, int index, out NativeFace face);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    private static extern int casillas_step_triangulos(nint reading, int index, [Out] double[] points, int capacity);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    private static extern void casillas_step_fechar(nint reading);
}
