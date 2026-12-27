namespace CncStudio.Core.Cam;

/// <summary>
/// CAM-CRITICOS-01: confere o arco como ele sai no programa, já arredondado. Arco com início igual ao fim é volta inteira para o comando;
/// um arco menor que a casa do programa chega a isso sem ser.
/// </summary>
internal static class PostedArc
{
    internal enum Shape
    {
        /// <summary>O arco arredondado gira o mesmo que o calculado.</summary>
        Same,

        /// <summary>Arco minúsculo que, arredondado, viraria uma volta: sai como reta (ou não sai).</summary>
        Tiny,

        /// <summary>Volta inteira (ou quase) que, arredondada, perderia a volta: o fim sai igual ao início.</summary>
        Full,
    }

    /// <summary>Pontas mais perto que isto são o mesmo ponto: volta inteira de verdade.</summary>
    private const double SamePoint = 1e-9;

    /// <param name="exact">Arco calculado.</param>
    /// <param name="posted">O mesmo arco com início, fim e centro como o comando os lê.</param>
    internal static Shape Check(Segment2 exact, Segment2 posted)
    {
        double real = exact.Start.DistanceTo(exact.End) < SamePoint ? 2 * Math.PI : Math.Abs(exact.Sweep);
        double read = Math.Abs(posted.Sweep);
        return read > real + Math.PI ? Shape.Tiny : read < real - Math.PI ? Shape.Full : Shape.Same;
    }
}
