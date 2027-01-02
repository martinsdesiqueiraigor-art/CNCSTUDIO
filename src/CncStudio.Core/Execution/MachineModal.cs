using CncStudio.Core.Geometry;

namespace CncStudio.Core.Execution;

/// <summary>
/// Estado modal da máquina no momento de um movimento (o que um painel de controle mostra):
/// plano, absoluto/incremental, unidade, zero de peça, compensação, modo de avanço,
/// velocidade constante, rotação, ciclo ativo e o deslocamento (zero de peça + TRANS) já somado.
/// Guardado uma vez por mudança, não por movimento: o <c>Move.ModalId</c> aponta para a lista.
/// </summary>
public sealed record MachineModal(
    WorkPlane Plane,
    bool Incremental,
    bool Inches,
    int WorkOffsetCode,
    sbyte Compensation,
    bool FeedPerRevolution,
    bool ConstantSurfaceSpeed,
    double Spindle,
    DrillCycle Cycle,
    Point3 Offset,
    RotaryAngles Rotary = default)
{
    /// <summary>CAM-ZEROS-01: quanto o zero ativo está longe do zero do Lado 1, já somado em <see cref="Offset"/>.</summary>
    public Point3 SideShift { get; init; }

    /// <summary>CODE-FIXACOES-01: quantos M00 já passaram (fresa).</summary>
    public int Stage { get; init; }

    /// <summary>TORNO-PAINEL-01 (torno): avanço programado em mm por rotação neste movimento; 0 = avanço por minuto ou rápido.</summary>
    public double FeedPerTurn { get; init; }

    /// <summary>TORNO-PAINEL-01 (torno): limite de rotação que vale (G50 S, LIMS= ou, só no G96, o da máquina); 0 = sem limite.</summary>
    public double MaxSpindle { get; init; }

    /// <summary>
    /// Rotação do fuso (rpm) com a ferramenta nesta distância do centro (raio, mm). No G96, S é a velocidade de corte e a rotação
    /// sai do diâmetro, até o limite; no G97, é o próprio S.
    /// </summary>
    public double RpmAt(double radius)
    {
        if (Spindle <= 0)
        {
            return 0;
        }

        double limit = MaxSpindle > 0 ? MaxSpindle : double.MaxValue;
        if (!ConstantSurfaceSpeed)
        {
            return Math.Min(Spindle, limit);
        }

        double diameter = 2 * Math.Abs(radius);
        return diameter < 1e-6 ? MaxSpindle : Math.Min(limit, Spindle * 1000 / (Math.PI * diameter));
    }

    /// <summary>O zero de onde se mede o centro do giro: o do Lado 1, com qualquer G5x ativo.</summary>
    public Point3 TurnOffset => Offset - SideShift;
}

/// <summary>Ângulos (graus) dos eixos rotativos A, B e C lidos do programa (fresa).</summary>
public readonly record struct RotaryAngles(double A, double B, double C)
{
    /// <summary>Ângulos intermediários entre a e b (t de 0 a 1).</summary>
    public static RotaryAngles Lerp(RotaryAngles a, RotaryAngles b, double t) =>
        new(a.A + ((b.A - a.A) * t), a.B + ((b.B - a.B) * t), a.C + ((b.C - a.C) * t));

    /// <summary>Algum eixo rotativo fora de zero: a peça (ou ferramenta) está girada em relação à posição de programação.</summary>
    public bool IsRotated => Math.Abs(A) > 1e-9 || Math.Abs(B) > 1e-9 || Math.Abs(C) > 1e-9;
}
