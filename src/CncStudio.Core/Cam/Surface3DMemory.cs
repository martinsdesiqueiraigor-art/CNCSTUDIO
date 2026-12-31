using System.Runtime.CompilerServices;
using CncStudio.Core.Cam3D;

namespace CncStudio.Core.Cam;

/// <summary>
/// CAM-DESEMPENHO-01: percursos 3D já calculados de cada malha. A mesma operação é pedida várias vezes (a tela, o bruto por operação, o
/// programa) e a cada mudança em outra operação; sem mudança no que ela usa, o percurso é o mesmo. Só devolve o guardado quando tudo o
/// que entra na conta é exatamente igual, sem tolerância: malha, ferramenta, alturas, parâmetros, limite, faces e, no resto, o material.
/// </summary>
internal static class Surface3DMemory
{
    /// <summary>Percursos guardados por malha; o usado há mais tempo sai.</summary>
    internal const int Limit = 32;

    private static readonly ConditionalWeakTable<TriangleMesh, List<Entry>> Known = [];

    /// <summary>Tudo o que o gerador usa, menos a malha. As listas são comparadas valor a valor.</summary>
    internal sealed record Inputs(JobOpKind Kind, CamTool Tool, CamLevels Levels, Surface3DParams Params, (double, double, double, double)? Area)
    {
        public IReadOnlyList<Point2>? Region { get; init; }

        public IReadOnlyList<bool>? Faces { get; init; }

        public RestArea3D? Rest { get; init; }

        public double MinRest { get; init; }

        /// <summary>O bruto do trabalho, no desbaste em voltas.</summary>
        public StockSolid? Stock { get; init; }

        public bool Equals(Inputs? other) => other is not null && Kind == other.Kind && Tool == other.Tool && Levels == other.Levels && Params == other.Params
            && Nullable.Equals(Area, other.Area) && MinRest.Equals(other.MinRest) && Stock == other.Stock && SameList(Region, other.Region) && SameList(Faces, other.Faces)
            && (Rest is null ? other.Rest is null : other.Rest is not null && Rest.SameAs(other.Rest));

        public override int GetHashCode() => HashCode.Combine(Kind, Tool, Levels, Params);

        private static bool SameList<T>(IReadOnlyList<T>? a, IReadOnlyList<T>? b) => a is null || b is null ? ReferenceEquals(a, b) : a.SequenceEqual(b);
    }

    private sealed record Entry(Inputs Inputs, OperationResult Result);

    // número da origem, o próprio resto e o limite de descida a prumo (só do aviso) não entram na conta (a sobra já vem em Inputs.Rest)
    private static Inputs KeyOf(Inputs inputs) => inputs with { Params = inputs.Params with { Rest = null, RestKey = null, PlungeLimit = 0 } };

    /// <summary>O percurso destas entradas já está guardado.</summary>
    public static bool Has(TriangleMesh mesh, Inputs inputs)
    {
        Inputs key = KeyOf(inputs);
        if (!Known.TryGetValue(mesh, out List<Entry>? entries))
        {
            return false;
        }

        lock (entries)
        {
            return entries.Exists(e => e.Inputs.Equals(key));
        }
    }

    /// <summary>O percurso guardado destas entradas, ou o de <paramref name="make"/>, que passa a ficar guardado. Vale em qualquer thread.</summary>
    public static OperationResult Get(TriangleMesh mesh, Inputs inputs, Func<OperationResult> make)
    {
        Inputs key = KeyOf(inputs);
        List<Entry> entries = Known.GetValue(mesh, _ => []);
        lock (entries)
        {
            int at = entries.FindIndex(e => e.Inputs.Equals(key));
            if (at >= 0)
            {
                Entry found = entries[at];
                entries.RemoveAt(at);
                entries.Add(found);
                return found.Result;
            }
        }

        OperationResult result = make(); // cancelado no meio lança e nada fica guardado
        lock (entries)
        {
            if (!entries.Exists(e => e.Inputs.Equals(key)))
            {
                entries.Add(new Entry(key, result));
                if (entries.Count > Limit)
                {
                    entries.RemoveAt(0);
                }
            }
        }

        return result;
    }
}
