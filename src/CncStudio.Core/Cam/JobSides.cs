using System.Globalization;
using CncStudio.Core.Execution;
using CncStudio.Core.Geometry;
using CncStudio.Core.Scene;

namespace CncStudio.Core.Cam;

/// <summary>
/// Um lado da peça no 4º eixo, além do Lado 1 (que é o G5x e o zero do trabalho, em 0°). Campo null = ainda não informado.
/// <see cref="Point"/>: um dos 9 pontos da face vista de frente, já virada para cima; o Z0 é sempre na face.
/// </summary>
public sealed record JobSide(string Axis, int? WorkOffset = null, double? Angle = null, ZeroPoint? Point = null);

/// <summary>
/// A face de um lado virada para cima: limites e altura medidos do zero do Lado 1, as 8 quinas da peça já girada e a volta de um ponto da
/// máquina para o desenho (<paramref name="ToDrawing"/>).
/// </summary>
public sealed record SideFace(double MinX, double MinY, double MaxX, double MaxY, double Top, IReadOnlyList<Point3> Corners, Func<Point3, Point3> ToDrawing);

/// <summary>
/// CAM-ZEROS-01: um G5x por lado no mesmo programa. As operações continuam geradas em torno do centro do giro, como com um zero só; no fim
/// cada uma é escrita no zero do lado dela. A distância de cada zero até o G5x do Lado 1 sai calculada (<see cref="Shift"/>): o operador digita
/// na máquina ou zera na própria face. O programa não grava zeros no controle.
/// </summary>
public static class CamJobSides
{
    /// <summary>Lado 1 = 0; os outros seguem a lista do trabalho.</summary>
    public const int First = 0;

    public const string TiltedBlocked = "Um G5x por lado: não vale com 3+2";

    private const string Start = "Lado ";

    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    private static string N(double v) => (Math.Round(v, 3) + 0.0).ToString("0.###", Br);

    private static double Turn(double angle) => Math.Round(((angle % 360) + 360) % 360, 3) % 360;

    /// <summary>O mesmo giro da peça (−90° e 270° são a mesma face).</summary>
    public static bool SameAngle(double a, double b) => Turn(a) == Turn(b);

    /// <summary>Passa para "um G5x por lado". Trabalho antigo guarda antes o próprio centro (<see cref="CamRotaryCenter.Adopt"/>).</summary>
    public static void Enable(CamJob job, MachineProfile? machine)
    {
        ArgumentNullException.ThrowIfNull(job);
        CamRotaryCenter.Adopt(job, machine);
        job.SideZeros = true;
    }

    /// <summary>Primeiro G5x da lista do controle ainda sem uso; null = acabaram.</summary>
    public static int? NextFree(CamJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        int[] used = [.. job.Sides.Select(s => s.WorkOffset).Append(job.WorkOffset).OfType<int>()];
        return CamJobProgram.WorkOffsets(job.Dialect).Where(g => !used.Contains(g)).Select(g => (int?)g).FirstOrDefault();
    }

    /// <summary>Cabe mais um lado? O limite são os G5x do controle.</summary>
    public static bool CanAdd(CamJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        return job.Sides.Count + 1 < CamJobProgram.WorkOffsets(job.Dialect).Count;
    }

    /// <summary>
    /// Lado da operação: 0 = Lado 1 (sem giro, em 0° ou texto no cilindro); 1 em diante = <see cref="CamJob.Sides"/>. Null = nenhum lado tem o giro dela.
    /// </summary>
    public static int? SideOf(CamJob job, CamOperationSpec s)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(s);
        if (s.Kind == JobOpKind.WrapText || s.Face is not { } face || SameAngle(face.Angle, 0))
        {
            return First;
        }

        int found = job.Sides.ToList().FindIndex(x => x.Axis == face.Axis && x.Angle is { } a && SameAngle(a, face.Angle));
        return found < 0 ? null : found + 1;
    }

    /// <summary>"Lado 2 · G55 · A-90" (com "falta" no que estiver vazio).</summary>
    public static string Title(CamJob job, int side)
    {
        ArgumentNullException.ThrowIfNull(job);
        if (side == First)
        {
            return $"Lado 1 · {CamJobInfo.WorkOffsetName(job)}" + (job.SideZeros && job.Sides.Count > 0 ? $" · {job.Sides[0].Axis}0" : "");
        }

        JobSide s = job.Sides[side - 1];
        return $"Lado {side + 1} · {(s.WorkOffset is { } g ? "G" + g.ToString(CultureInfo.InvariantCulture) : "G5x: falta")} · {(s.Angle is { } a ? s.Axis + N(a) : "giro: falta")}";
    }

    /// <summary>Lado em ângulo que não é múltiplo de 90°: o Z0 sai da distância digitada nas operações, não da caixa da peça.</summary>
    public static bool Oblique(JobSide side)
    {
        ArgumentNullException.ThrowIfNull(side);
        return side.Angle is { } a && Turn(a) % 90 != 0;
    }

    private static double[] FaceDistances(CamJob job, int side) =>
        [.. job.Operations.Where(o => o.Enabled && o.Face is not null && SideOf(job, o) == side).Select(o => o.Face!.AxisToFace).Distinct()];

    /// <summary>
    /// Do zero do Lado 1 até o zero deste lado, em X, Y e Z da máquina, com a peça já virada (3 casas, como sai no programa).
    /// Null = falta o zero, o centro do giro, a peça, a altura ou um campo do lado.
    /// </summary>
    public static Point3? Shift(CamJob job, int side)
    {
        ArgumentNullException.ThrowIfNull(job);
        if (side == First)
        {
            return Point3.Origin;
        }

        if (job.Sides[side - 1].Point is not { } point || point == ZeroPoint.Drawing || Face(job, side) is not { } f)
        {
            return null;
        }

        (int ix, int iy) = CamJobZero.Cell(point);
        return new Point3(Math.Round(f.MinX + ((f.MaxX - f.MinX) * ix / 2), 3) + 0.0, Math.Round(f.MinY + ((f.MaxY - f.MinY) * iy / 2), 3) + 0.0, Math.Round(f.Top, 3) + 0.0);
    }

    /// <summary>A face deste lado virada para cima, medida do zero do Lado 1. Null = falta o zero, o centro, o giro, a peça ou a altura.</summary>
    public static SideFace? Face(CamJob job, int side)
    {
        ArgumentNullException.ThrowIfNull(job);
        JobSide s = job.Sides[side - 1];
        if (s.Angle is not { } angle || CamJobZero.Position(job) is not { } zero || CamRotaryCenter.State(job, s.Axis) is not { Horizontal: { } h, Z: { } z }
            || CamJobInfo.PartBox(job) is not { } box || job.PartHeight is not { } height)
        {
            return null;
        }

        var frame = new RotaryPartFrame(h, z, false, h, z, false);
        RotaryAngles angles = s.Axis == "B" ? new RotaryAngles(0, angle, 0) : new RotaryAngles(angle, 0, 0);
        double[] turn = frame.ToMachineMatrix(Point3.Origin, angles);
        var corners = new List<Point3>();
        foreach (double x in new[] { box.X - zero.X, box.X + box.Width - zero.X })
        {
            foreach (double y in new[] { box.Y - zero.Y, box.Y + box.Length - zero.Y })
            {
                foreach (double w in new[] { -zero.Z, -height - zero.Z })
                {
                    corners.Add(new Point3((turn[0] * x) + (turn[4] * y) + (turn[8] * w) + turn[12], (turn[1] * x) + (turn[5] * y) + (turn[9] * w) + turn[13],
                        (turn[2] * x) + (turn[6] * y) + (turn[10] * w) + turn[14]));
                }
            }
        }

        double top = corners.Max(p => p.Z);
        if (Oblique(s))
        {
            // face inclinada: o ponto mais alto da caixa é uma quina, não a face
            if (FaceDistances(job, side) is not [var distance])
            {
                return null;
            }

            top = z + distance;
        }

        return new SideFace(corners.Min(p => p.X), corners.Min(p => p.Y), corners.Max(p => p.X), corners.Max(p => p.Y), top, corners, p =>
        {
            Point3 part = frame.ToPart(p, Point3.Origin, angles);
            return new Point3(part.X + zero.X, part.Y + zero.Y, part.Z + zero.Z);
        });
    }

    /// <summary>Que face da peça fica virada para cima: "da frente", "do fundo"…; null = inclinada ou sem giro.</summary>
    public static string? FaceName(JobSide side)
    {
        ArgumentNullException.ThrowIfNull(side);
        return side.Angle is not { } a ? null : Turn(a) switch
        {
            0 => "de cima",
            90 => side.Axis == "B" ? "da esquerda" : "do fundo",
            180 => "de baixo",
            270 => side.Axis == "B" ? "da direita" : "da frente",
            _ => null,
        };
    }

    /// <summary>"centro da face da frente".</summary>
    public static string ZeroText(JobSide side)
    {
        ArgumentNullException.ThrowIfNull(side);
        return side.Point is not { } p || p == ZeroPoint.Drawing ? "falta" : CamJobZero.PointName(p) + " da face" + (FaceName(side) is { } n ? " " + n : "");
    }

    /// <summary>Giros de operações ligadas que não têm lado (a tela oferece criar).</summary>
    public static IReadOnlyList<(string Axis, double Angle)> Missing(CamJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        return !job.SideZeros || CamRotaryCenter.Tilted(job) ? []
            : [.. job.Operations.Where(o => o.Enabled && SideOf(job, o) is null).Select(o => (o.Face!.Axis, o.Face.Angle)).DistinctBy(x => (x.Axis, Turn(x.Angle)))];
    }

    /// <summary>"1 programa, G54 e G55"; null = um zero só, ou só o Lado 1 em uso.</summary>
    public static string? ProgramText(CamJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        string[] codes = [.. Used(job).Select(u => "G" + u.Code.ToString(CultureInfo.InvariantCulture))];
        return codes.Length == 0 ? null : $"1 programa, {string.Join(", ", codes[..^1].Prepend(CamJobInfo.WorkOffsetName(job)))} e {codes[^1]}";
    }

    /// <summary>O que falta ou não vale nos lados (vazio = pronto). Trava Gerar e Enviar, nunca Salvar. Com um zero só, nada.</summary>
    public static IReadOnlyList<string> Problems(CamJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        if (!job.SideZeros)
        {
            return [];
        }

        if (CamRotaryCenter.Tilted(job))
        {
            return [TiltedBlocked];
        }

        var list = new List<string>();
        for (int i = 1; i <= job.Sides.Count; i++)
        {
            JobSide s = job.Sides[i - 1];
            string name = $"{Start}{i + 1}: ";
            if (s.WorkOffset is not { } g)
            {
                list.Add(name + "falta o G5x");
            }
            else if (CamJobProgram.WorkOffsetError(g, job.Dialect) is { } bad)
            {
                list.Add(name + bad);
            }
            else if (g == job.WorkOffset || job.Sides.Take(i - 1).Any(x => x.WorkOffset == g))
            {
                list.Add($"{name}G{g} já é de outro lado");
            }

            if (s.Angle is not { } angle)
            {
                list.Add($"{name}falta o giro do eixo {s.Axis}");
            }
            else if (SameAngle(angle, 0))
            {
                list.Add($"{name}o giro 0° é o do Lado 1");
            }
            else if (job.Sides.Take(i - 1).Any(x => x.Axis == s.Axis && x.Angle is { } a && SameAngle(a, angle)))
            {
                list.Add($"{name}o giro {s.Axis}{N(angle)} já é de outro lado");
            }

            if (s.Point is null or ZeroPoint.Drawing)
            {
                list.Add(name + "falta o ponto do zero");
            }

            if (job.PartHeight is null)
            {
                list.Add(name + "falta a altura da peça");
            }

            if (Oblique(s) && FaceDistances(job, i).Length > 1)
            {
                list.Add(name + "face inclinada, com distâncias diferentes nas operações");
            }
        }

        list.AddRange(Missing(job).Select(m => $"Operação em {m.Axis}{N(m.Angle)} sem lado com esse giro"));
        return list;
    }

    /// <summary>A pendência é dos lados?</summary>
    public static bool IsProblem(string pending)
    {
        ArgumentNullException.ThrowIfNull(pending);
        return pending == TiltedBlocked || (pending.StartsWith(Start, StringComparison.Ordinal) && pending.Contains(": ", StringComparison.Ordinal)) || pending.EndsWith("sem lado com esse giro", StringComparison.Ordinal);
    }

    /// <summary>Lados que o programa usa, com a distância de cada um até o Lado 1. Vazio com um zero só.</summary>
    internal static IReadOnlyList<WorkOffsetShift> Used(CamJob job)
    {
        if (!job.SideZeros)
        {
            return [];
        }

        var list = new List<WorkOffsetShift>();
        foreach (int side in job.Operations.Where(o => o.Enabled).Select(o => SideOf(job, o)).OfType<int>().Where(x => x != First).Distinct().Order())
        {
            if (job.Sides[side - 1].WorkOffset is { } g && job.WorkOffset is { } main && Shift(job, side) is { } shift)
            {
                list.Add(new WorkOffsetShift(g, main, shift));
            }
        }

        return list;
    }

    /// <summary>Escreve cada operação no zero do lado dela. <paramref name="placed"/> já está no zero do Lado 1; <paramref name="specs"/> na mesma ordem.</summary>
    internal static IReadOnlyList<CamOperation> Place(CamJob job, IReadOnlyList<CamOperation> placed, IReadOnlyList<CamOperationSpec> specs) =>
        !job.SideZeros ? placed : [.. placed.Select((op, i) => SideOf(job, specs[i]) is { } side and not First && Shift(job, side) is { } shift
            ? CamJobZero.Translate([op], shift)[0] with { WorkOffset = job.Sides[side - 1].WorkOffset } : op)];

    /// <summary>"G54 + X0 Y0 Z15": o valor do zero do lado na máquina; null = não calculado.</summary>
    public static string? ValueText(CamJob job, int side) =>
        Shift(job, side) is { } d ? $"{CamJobInfo.WorkOffsetName(job)} + X{N(d.X)} Y{N(d.Y)} Z{N(d.Z)}" : null;

    /// <summary>Precisa da versão 12 do arquivo: o app do lote B2 ignoraria os lados e geraria com um zero só.</summary>
    public static bool NeedsVersion12(CamJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        return job.SideZeros || job.Sides.Count > 0;
    }

    /// <summary>Aviso de conferência: os zeros que o operador precisa ter na máquina. Null = um zero só, ou nada usado.</summary>
    public static string? Reminder(CamJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        IReadOnlyList<WorkOffsetShift> used = Used(job);
        return used.Count == 0 || Problems(job).Count > 0 ? null
            : "Zeros dos lados na máquina: " + string.Join("; ", used.Select(u => $"G{u.Code} = G{u.Base} + X{N(u.Shift.X)} Y{N(u.Shift.Y)} Z{N(u.Shift.Z)}")) + ". O valor do eixo rotativo é o mesmo em todos.";
    }
}
