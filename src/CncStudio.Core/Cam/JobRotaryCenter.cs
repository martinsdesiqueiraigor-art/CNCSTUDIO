using System.Globalization;
using CncStudio.Core.Geometry;

namespace CncStudio.Core.Cam;

/// <summary>Ponta da peça ao longo do eixo de giro: a de menor ou a de maior coordenada. O nome vai para o arquivo; não renomear.</summary>
public enum ZeroEnd { Low, High }

/// <summary>
/// Zero do programa na linha de giro (barra na placa): Y0 e Z0 na linha (eixo A) e X0 numa ponta da peça pronta. <see cref="Chuck"/>: a ponta
/// do lado da placa, escolhida pelo usuário (null = não informado; nada é suposto). <see cref="Horizontal"/> e <see cref="Z"/>: onde a linha
/// passa na peça (Y ou X do desenho e Z do topo da peça pronta), só quando o bruto não é redondo no mesmo eixo.
/// </summary>
public sealed record CenterZero(string Axis, ZeroEnd End = ZeroEnd.Low)
{
    public ZeroEnd? Chuck { get; init; }

    public double? Horizontal { get; init; }

    public double? Z { get; init; }

    public bool Confirmed { get; init; }
}

/// <summary>
/// Centro do giro de um eixo guardado no trabalho, medido a partir do zero do programa (peça pronta): Y e Z no eixo A, X e Z no B.
/// <see cref="From"/>: onde estava esse zero no referencial interno quando o valor foi digitado; se o zero mudar de lugar, a conta é refeita e a
/// confirmação deixa de valer.
/// </summary>
public sealed record JobRotaryCenter(string Axis, double? Horizontal, double? Z, Point3 From, bool Confirmed);

/// <summary>O centro do giro como vale agora. <see cref="FromProfile"/>: trabalho antigo, valor do perfil da máquina.</summary>
public sealed record RotaryCenterState(string Axis, double? Horizontal, double? Z, bool Confirmed, bool FromProfile = false)
{
    public bool Filled => Horizontal is not null && Z is not null;

    /// <summary>O zero mudou depois da confirmação e o valor foi recalculado.</summary>
    public bool Moved { get; init; }
}

/// <summary>Até onde o bruto chega ao girar: raio da quina mais distante e o Z do programa, sem e com a folga.</summary>
public sealed record RotaryReach(double Radius, double Top, double WithGap)
{
    /// <summary>Barra ou tubo com o eixo na linha de giro: Ø do bruto; null = outra forma.</summary>
    public double? BarDiameter { get; init; }
}

/// <summary>
/// Lote B2: centro do giro por trabalho. O perfil da máquina só sugere; quem vale é o valor confirmado no trabalho. Trabalho antigo com giro
/// continua com o centro do perfil e gera igual, marcado "não conferido". O 3+2 fica de fora e segue com os pivôs do perfil.
/// </summary>
public static class CamRotaryCenter
{
    /// <summary>Folga (mm) somada à quina mais distante. Só informação: não muda o G-code.</summary>
    public const double Gap = 10;

    /// <summary>Aviso do trabalho que gera com o centro sem confirmação.</summary>
    public const string NotChecked = "Centro do giro não conferido: veio do perfil da máquina";

    /// <summary>Texto fixo da tela: de onde o centro é medido.</summary>
    public const string MeasuredFrom = "Medido a partir do zero do programa (peça pronta), não da face do bruto.";

    private const string MissingStart = "Falta o centro do giro";
    private const string UnconfirmedStart = "Centro do giro a confirmar";
    private const string OtherAxisStart = "Zero no centro do giro";

    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    // sem "-0"
    private static string N(double v) => (Math.Round(v, 3) + 0.0).ToString("0.###", Br);

    private static string One(double v) => (Math.Round(v, 1) + 0.0).ToString("0.#", Br);

    /// <summary>Letra da medida horizontal do centro: Y no eixo A, X no B.</summary>
    public static string HorizontalName(string axis) => axis == "B" ? "X" : "Y";

    /// <summary>Letra ao longo do eixo: X no A, Y no B.</summary>
    public static string AlongName(string axis) => axis == "B" ? "Y" : "X";

    /// <summary>Nome da ponta: no eixo A, esquerda e direita; no B, frente e fundo.</summary>
    public static string EndName(string axis, ZeroEnd end) => axis == "B" ? (end == ZeroEnd.Low ? "da frente" : "do fundo") : end == ZeroEnd.Low ? "esquerda" : "direita";

    /// <summary>Eixos (A ou B) das operações ligadas que giram a peça com um eixo só, e os dos lados com um G5x por lado.</summary>
    public static IReadOnlyList<string> Axes(CamJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        return [.. job.Operations.Where(o => o.Enabled).Select(AxisOf).OfType<string>().Concat(job.SideZeros ? job.Sides.Select(s => s.Axis) : []).Distinct().Order(StringComparer.Ordinal)];
    }

    /// <summary>Eixo único que gira a peça nesta operação; null = não gira ou é 3+2.</summary>
    public static string? AxisOf(CamOperationSpec s)
    {
        ArgumentNullException.ThrowIfNull(s);
        string? axis = s.Kind == JobOpKind.WrapText ? s.Wrap?.Axis : s.Face is { Axis2: null } f ? f.Axis : null;
        return axis is "A" or "B" ? axis : null; // outra letra: o gerador já recusa
    }

    /// <summary>Há 3+2 ligado: os pivôs continuam os do perfil e o zero, a origem do desenho.</summary>
    public static bool Tilted(CamJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        return job.Operations.Any(o => o.Enabled && o.Kind != JobOpKind.WrapText && o.Face is { Axis2: not null });
    }

    /// <summary>Alguma operação, ligada ou não, gira a peça (diz se um arquivo antigo já trabalhava com o centro do perfil).</summary>
    internal static bool AnyTurn(CamJob job) => job.Operations.Any(o => o.Kind == JobOpKind.WrapText || o.Face is not null);

    /// <summary>Precisa da versão 11 do arquivo: o app antigo ignoraria o centro e o zero na linha de giro.</summary>
    public static bool NeedsVersion11(CamJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        return job.Zero?.Center is not null || job.Centers.Count > 0 || job.SideZeros || job.Sides.Count > 0 || (job.AsksCenter && AnyTurn(job));
    }

    /// <summary>Bruto redondo com o eixo na direção do giro: a linha de giro é o eixo dele.</summary>
    private static StockSolid? Bar(CamJob job, string axis) =>
        CamJobStock.Check(job).Solid is { Kind: StockSolidKind.Cylinder or StockSolidKind.Tube } s && s.Axis == (axis == "B" ? StockAxis.Y : StockAxis.X) ? s : null;

    /// <summary>Zero no centro com barra: a linha de giro sai do bruto e não há nada para digitar.</summary>
    public static bool FromBar(CamJob job, string axis)
    {
        ArgumentNullException.ThrowIfNull(job);
        return Bar(job, axis) is not null;
    }

    /// <summary>Zero no centro do giro, no referencial interno; null = falta a peça, a linha de giro ou o bruto.</summary>
    internal static Point3? ZeroPosition(CamJob job, CenterZero c)
    {
        (double? h, double? z) = Bar(job, c.Axis) is { } bar
            ? (c.Axis == "B" ? (bar.MinX + bar.MaxX) / 2 : (bar.MinY + bar.MaxY) / 2, (bar.MinZ + bar.MaxZ) / 2)
            : (c.Horizontal, c.Z);
        if (h is not { } across || z is not { } height || CamJobInfo.PartBox(job) is not { } b)
        {
            return null;
        }

        return c.Axis == "B" ? new Point3(across, c.End == ZeroEnd.Low ? b.Y : b.Y + b.Length, height)
            : new Point3(c.End == ZeroEnd.Low ? b.X : b.X + b.Width, across, height);
    }

    /// <summary>O centro do eixo como vale agora, em coordenadas do programa.</summary>
    public static RotaryCenterState State(CamJob job, string axis, MachineProfile? machine = null)
    {
        ArgumentNullException.ThrowIfNull(job);
        if (job.Zero?.Center is { } zero && zero.Axis == axis)
        {
            return new RotaryCenterState(axis, 0, 0, CamJobZero.Position(job) is not null && (zero.Confirmed || Bar(job, axis) is not null));
        }

        if (job.Centers.FirstOrDefault(c => c.Axis == axis) is { } saved)
        {
            if (CamJobZero.Position(job) is not { } now)
            {
                return new RotaryCenterState(axis, saved.Horizontal, saved.Z, false);
            }

            double dh = axis == "B" ? saved.From.X - now.X : saved.From.Y - now.Y, dz = saved.From.Z - now.Z;
            bool moved = Math.Abs(dh) > 1e-6 || Math.Abs(dz) > 1e-6;
            return new RotaryCenterState(axis, saved.Horizontal + dh, saved.Z + dz, saved.Confirmed && !moved) { Moved = moved };
        }

        if (job.AsksCenter)
        {
            return new RotaryCenterState(axis, null, null, false);
        }

        RotaryAxisConfig? a = machine?.AxisOf(axis);
        return new RotaryCenterState(axis, a is null ? null : axis == "B" ? a.PivotX : a.PivotY, a?.PivotZ, false, FromProfile: true);
    }

    /// <summary>Centro que o perfil sugere; null sem o eixo ou com tudo em 0 (pode ser só um perfil não preenchido).</summary>
    public static (double Horizontal, double Z)? Suggestion(MachineProfile? machine, string axis)
    {
        if (machine?.AxisOf(axis) is not { Carrier: RotaryCarrier.Table } a)
        {
            return null;
        }

        double h = axis == "B" ? a.PivotX : a.PivotY;
        return h == 0 && a.PivotZ == 0 ? null : (h, a.PivotZ);
    }

    /// <summary>Guarda o centro digitado, medido do zero de agora. Sem zero completo não há de onde medir: devolve false e nada muda.</summary>
    public static bool Set(CamJob job, string axis, double? horizontal, double? z, bool confirmed)
    {
        ArgumentNullException.ThrowIfNull(job);
        if (CamJobZero.Position(job) is not { } from)
        {
            return false;
        }

        job.AsksCenter = true;
        job.Centers = [.. job.Centers.Where(c => c.Axis != axis), new JobRotaryCenter(axis, horizontal, z, from, confirmed && horizontal is not null && z is not null)];
        return true;
    }

    /// <summary>
    /// Trabalho antigo passa a guardar o próprio centro: o do perfil, medido do zero que ele tinha, ainda sem confirmação. Chamar antes de trocar
    /// o zero, para a conta sair do lugar certo.
    /// </summary>
    public static void Adopt(CamJob job, MachineProfile? machine)
    {
        ArgumentNullException.ThrowIfNull(job);
        if (job.AsksCenter)
        {
            return;
        }

        foreach (string axis in Tilted(job) ? [] : Axes(job))
        {
            if (State(job, axis, machine) is { Filled: true } s)
            {
                Set(job, axis, s.Horizontal, s.Z, confirmed: false);
            }
        }

        job.AsksCenter = true;
    }

    /// <summary>O que falta no centro do giro (vazio = pronto). Trava o Gerar; trabalho antigo nunca trava, só avisa.</summary>
    public static IReadOnlyList<string> Problems(CamJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        if (Tilted(job) || (!job.AsksCenter && job.Zero?.Center is null))
        {
            return [];
        }

        var list = new List<string>();
        foreach (string axis in Axes(job))
        {
            if (Problem(job, axis) is { } p)
            {
                list.Add(p);
            }
        }

        return list;
    }

    private static string? Problem(CamJob job, string axis)
    {
        if (job.Zero?.Center is { } c && c.Axis != axis)
        {
            return $"{OtherAxisStart} do eixo {c.Axis}, mas há operação que gira no {axis}";
        }

        RotaryCenterState s = State(job, axis);
        return s.Confirmed ? null : s.Filled ? $"{UnconfirmedStart} (eixo {axis})" : $"{MissingStart} (eixo {axis})";
    }

    /// <summary>Por que esta operação não gera; null = o centro dela está pronto, ou ela não gira.</summary>
    internal static string? Blocks(CamJob job, CamOperationSpec s) =>
        AxisOf(s) is { } axis && !Tilted(job) && (job.AsksCenter || job.Zero?.Center is not null) ? Problem(job, axis) : null;

    /// <summary>A pendência é do centro do giro (a barra leva ao cartão Zero)?</summary>
    public static bool IsProblem(string pending)
    {
        ArgumentNullException.ThrowIfNull(pending);
        return pending.StartsWith(MissingStart, StringComparison.Ordinal) || pending.StartsWith(UnconfirmedStart, StringComparison.Ordinal) || pending.StartsWith(OtherAxisStart, StringComparison.Ordinal);
    }

    /// <summary>O trabalho gera com o centro do perfil, sem ninguém ter confirmado.</summary>
    public static bool Unchecked(CamJob job) => !Tilted(job) && Axes(job).Any(a => State(job, a) is { FromProfile: true });

    /// <summary>Eixos com o centro confirmado no trabalho (vão marcados no cabeçalho do programa).</summary>
    internal static IReadOnlyList<string> ConfirmedAxes(CamJob job) => Tilted(job) ? [] : [.. Axes(job).Where(a => State(job, a).Confirmed)];

    /// <summary>O perfil com os centros do trabalho em coordenadas do programa: cabeçalho e simulação.</summary>
    public static MachineProfile? InProgram(CamJob job, MachineProfile? machine) => With(job, machine, Point3.Origin);

    /// <summary>
    /// O perfil com os centros do trabalho no referencial interno, onde as operações são geradas antes de irem para o zero escolhido
    /// (<see cref="CamJobZero.Translate"/>). Aplicar duas vezes dá o mesmo resultado: os pivôs saem do trabalho, não do perfil recebido.
    /// </summary>
    internal static MachineProfile? InDrawing(CamJob job, MachineProfile? machine) => With(job, machine, CamJobZero.Position(job) ?? Point3.Origin);

    private static MachineProfile? With(CamJob job, MachineProfile? machine, Point3 shift)
    {
        if (machine is null || Tilted(job))
        {
            return machine;
        }

        MachineProfile? copy = null;
        foreach (string axis in Axes(job))
        {
            if (State(job, axis) is not { Filled: true, FromProfile: false } s || machine.AxisOf(axis) is null)
            {
                continue;
            }

            copy ??= machine.Clone();
            RotaryAxisConfig a = copy.AxisOf(axis)!;
            if (axis == "B")
            {
                a.PivotX = s.Horizontal!.Value + shift.X;
            }
            else
            {
                a.PivotY = s.Horizontal!.Value + shift.Y;
            }

            a.PivotZ = s.Z!.Value + shift.Z;
        }

        return copy ?? machine;
    }

    /// <summary>Até onde o bruto chega ao girar em torno do centro de agora. Null = falta o bruto, o zero ou o centro ("não calculado").</summary>
    public static RotaryReach? Reach(CamJob job, string axis, MachineProfile? machine = null)
    {
        ArgumentNullException.ThrowIfNull(job);
        if (State(job, axis, machine) is not { Horizontal: { } h, Z: { } z } || CamJobZero.Position(job) is not { } zero || CamJobStock.Check(job).Solid is not { } s)
        {
            return null;
        }

        bool b = axis == "B";
        double ch = h + (b ? zero.X : zero.Y), cz = z + zero.Z;
        double lo = b ? s.MinX : s.MinY, hi = b ? s.MaxX : s.MaxY;
        double radius;
        double? bar = null;
        if (Bar(job, axis) is not null)
        {
            double off = Math.Sqrt(Math.Pow(((lo + hi) / 2) - ch, 2) + Math.Pow(((s.MinZ + s.MaxZ) / 2) - cz, 2));
            radius = off + (s.Diameter / 2);
            bar = off < 1e-6 ? s.Diameter : null;
        }
        else
        {
            double dh = Math.Max(Math.Abs(lo - ch), Math.Abs(hi - ch)), dz = Math.Max(Math.Abs(s.MinZ - cz), Math.Abs(s.MaxZ - cz));
            radius = Math.Sqrt((dh * dh) + (dz * dz));
        }

        return new RotaryReach(radius, z + radius, z + radius + Gap) { BarDiameter = bar };
    }

    /// <summary>A conta da quina em palavras.</summary>
    public static string ReachText(CamJob job, string axis, MachineProfile? machine = null)
    {
        if (Reach(job, axis, machine) is not { } r)
        {
            return "Quina mais distante do bruto: não calculado (falta o bruto, o zero ou o centro).";
        }

        string box = CamJobStock.Check(job).Solid is { Kind: StockSolidKind.Step } ? " Conta feita pela caixa do STEP do bruto." : "";
        return (r.BarDiameter is { } d
            ? $"Bruto Ø{N(d)} no centro do giro: a superfície fica em Z{One(r.Top)}; com {N(Gap)} mm de folga, Z{One(r.WithGap)}."
            : $"Quina mais distante do bruto: {One(r.Radius)} mm do centro. Girando, o bruto chega a Z{One(r.Top)}; com {N(Gap)} mm de folga, Z{One(r.WithGap)}.") + box;
    }

    /// <summary>
    /// O giro positivo aparece no sentido anti-horário? Vista da ponta direita no eixo A (Y para a direita) e da frente no B (X para a
    /// direita), as mesmas da tela. O perfil invertido troca o sentido.
    /// </summary>
    public static bool Counterclockwise(string axis, bool reversed) => (axis != "B") != reversed;

    /// <summary>Seta do giro positivo em volta da linha: arco e ponta, pelo mesmo giro que a simulação usa.</summary>
    public static IReadOnlyList<IReadOnlyList<Point3>> TurnArrow(string axis, bool reversed, Point3 center, double radius)
    {
        bool b = axis == "B";
        double sign = reversed ? -1 : 1;
        // o ponto de cima da linha, girado de um ângulo positivo; r = distância à linha
        Point3 On(double degrees, double r)
        {
            double a = degrees * Math.PI / 180 * sign, side = r * Math.Sin(a), up = r * Math.Cos(a);
            return b ? new Point3(center.X + side, center.Y, center.Z + up) : new Point3(center.X, center.Y - side, center.Z + up);
        }

        var arc = new List<Point3>();
        for (int d = -60; d <= 180; d += 10)
        {
            arc.Add(On(d, radius));
        }

        return [arc, [On(160, radius * 1.22), arc[^1], On(160, radius * 0.78)]];
    }

    /// <summary>"Y0 Z-25" (ou "falta").</summary>
    public static string Text(RotaryCenterState s)
    {
        ArgumentNullException.ThrowIfNull(s);
        return s.Filled ? $"{HorizontalName(s.Axis)}{N(s.Horizontal!.Value)} Z{N(s.Z!.Value)}" : "falta";
    }

    /// <summary>Estado em uma palavra, com a cor: confirmado, a confirmar, não conferido ou falta.</summary>
    public static (string Kind, string Text) StateText(RotaryCenterState s)
    {
        ArgumentNullException.ThrowIfNull(s);
        return s.Confirmed ? ("ok", "confirmado") : s.FromProfile ? ("pending", "não conferido") : s.Filled ? ("pending", "a confirmar") : ("pending", "falta");
    }

    /// <summary>
    /// Desconto do sobremetal para quem encosta no bruto: onde cada face do bruto fica no programa. Usa as medidas do bruto e da peça de cada
    /// lado; sem uma delas diz "não calculado". Só informação.
    /// </summary>
    public static string StockTouch(CamJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        const string start = "Para zerar pelo bruto: ";
        if (CamJobInfo.PartBox(job) is null)
        {
            return start + "não calculado (falta a peça).";
        }

        if (CamJobStock.Check(job).Solid is not { } s)
        {
            return start + "não calculado (falta o bruto).";
        }

        if (CamJobZero.Position(job) is not { } zero || job.Zero is not { } chosen)
        {
            return start + "não calculado (falta o zero).";
        }

        string box = s.Kind == StockSolidKind.Step ? " Medido pela caixa do STEP do bruto." : "";
        double x0 = s.MinX - zero.X, x1 = s.MaxX - zero.X, y0 = s.MinY - zero.Y, y1 = s.MaxY - zero.Y;
        if (chosen.Center is { } c)
        {
            double end = c.Axis == "B" ? (c.End == ZeroEnd.Low ? y0 : y1) : c.End == ZeroEnd.Low ? x0 : x1;
            return $"{start}a ponta {EndName(c.Axis, c.End)} do bruto fica em {AlongName(c.Axis)}{N(end)}.{box}";
        }

        (int column, int row) = chosen.Point is { } p and not ZeroPoint.Drawing ? CamJobZero.Cell(p) : (1, 1);
        string x = column switch { 0 => $"a face esquerda do bruto fica em X{N(x0)}", 2 => $"a face direita do bruto fica em X{N(x1)}", _ => $"a face esquerda do bruto fica em X{N(x0)}, a direita em X{N(x1)}" };
        string y = row switch { 0 => $"a da frente em Y{N(y0)}", 2 => $"a do fundo em Y{N(y1)}", _ => $"a da frente em Y{N(y0)}, a do fundo em Y{N(y1)}" };
        string z = chosen.Level == ZeroLevel.Bottom ? $"a base em Z{N(s.MinZ - zero.Z)}" : $"o topo em Z{N(s.MaxZ - zero.Z)}";
        return $"{start}{x}, {y} e {z}.{box}";
    }
}
