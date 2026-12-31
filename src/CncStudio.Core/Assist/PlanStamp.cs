using System.Globalization;
using System.Text;
using CncStudio.Core.Cam;

namespace CncStudio.Core.Assist;

/// <summary>
/// Registro do que o plano sugerido usou: desenho (geometria e ordem dos contornos), espessura, material e ferramentas.
/// Guardado junto do plano, serve para recusar a aplicação quando qualquer um desses dados mudou depois da sugestão:
/// as operações apontam para contornos pela posição na lista, e uma posição pode passar a apontar para outra geometria.
/// <para>
/// <b>Precisão:</b> cada número é quantizado em uma grade de 0,0001 mm (arredondado para 4 casas, meio para o par) e as
/// grades são comparadas. Não é uma tolerância absoluta: dois valores a menos de 0,0001 de distância podem cair em células
/// vizinhas e contar como diferentes (ex.: 0,00004999 e 0,00005001), mas dois valores a 0,0001 ou mais nunca caem na mesma
/// célula. O erro vai sempre para o lado seguro: pode recusar um plano à toa, nunca aceita uma diferença de 0,0001 mm ou mais.
/// Zero negativo vale como zero; NaN e infinitos são diferenciados entre si.
/// </para>
/// </summary>
public sealed record PlanStamp(string Drawing, string Thickness, string Material, string Tools, string Spindle = "", string Choices = "", string Done = "", string Names = "", string Above = "")
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Quantiza em 0,0001 (ver a nota de precisão da classe). O "+ 0.0" troca -0 por 0.</summary>
    internal static string N(double v) =>
        double.IsNaN(v) ? "nan" : double.IsInfinity(v) ? (v > 0 ? "+inf" : "-inf") : (Math.Round(v, 4) + 0.0).ToString("0.####", Inv);

    private static string V(double? v) => v is { } x ? N(x) : "";

    /// <summary>
    /// Impressão digital das operações do plano. Percorre por reflexão todas as propriedades públicas de cada operação e dos
    /// registros aninhados (ferramenta, níveis, parâmetros, furação, texto, face…), em ordem de nome, com cultura invariante,
    /// números com precisão total (sem quantizar), enums pelo nome e nulo explícito. Campo novo entra sozinho. Não depende de
    /// <c>ToString()</c>, que varia com a cultura e não é um contrato.
    /// </summary>
    public static string OfOperations(IEnumerable<CamOperationSpec> operations)
    {
        var sb = new StringBuilder();
        foreach (CamOperationSpec o in operations)
        {
            Describe(sb, o);
            sb.Append('\n');
        }

        return sb.ToString();
    }

    private static void Describe(StringBuilder sb, object? v)
    {
        switch (v)
        {
            case null: sb.Append("null"); break;
            case double d: sb.Append(d.ToString("R", Inv)); break;
            case float f: sb.Append(f.ToString("R", Inv)); break;
            case bool or int or long or Enum: sb.Append(Convert.ToString(v, Inv)); break;
            case string str: sb.Append('"').Append(str.Replace("\"", "\\\"")).Append('"'); break;
            case System.Collections.IEnumerable items:
                sb.Append('[');
                foreach (object? item in items)
                {
                    Describe(sb, item);
                    sb.Append(',');
                }

                sb.Append(']');
                break;
            default:
                sb.Append(v.GetType().Name).Append('{');
                foreach (System.Reflection.PropertyInfo p in v.GetType().GetProperties().Where(p => p.GetIndexParameters().Length == 0).OrderBy(p => p.Name, StringComparer.Ordinal))
                {
                    sb.Append(p.Name).Append('=');
                    Describe(sb, p.GetValue(v));
                    sb.Append(';');
                }

                sb.Append('}');
                break;
        }
    }

    public static PlanStamp Of(PlanInput input)
    {
        var drawing = new StringBuilder();
        foreach (Contour c in input.Contours)
        {
            drawing.Append('[');
            foreach (Segment2 s in c.Segments)
            {
                drawing.Append(s.IsArc ? 'A' : 'L').Append(s.Ccw ? '+' : '-')
                    .Append(N(s.Start.X)).Append(',').Append(N(s.Start.Y)).Append('>').Append(N(s.End.X)).Append(',').Append(N(s.End.Y));
                if (s.IsArc)
                {
                    drawing.Append('@').Append(N(s.Center.X)).Append(',').Append(N(s.Center.Y));
                }

                drawing.Append(';');
            }

            drawing.Append(']');
        }

        // STEP: a profundidade também é do desenho (outra peça pode ter os mesmos contornos em outra altura)
        foreach ((int index, double depth) in (input.Depths ?? new Dictionary<int, double>()).OrderBy(d => d.Key))
        {
            drawing.Append('#').Append(index.ToString(Inv)).Append(':').Append(N(depth));
        }

        foreach (int recess in (input.Recesses ?? new HashSet<int>()).Order())
        {
            drawing.Append("=rebaixo").Append(recess.ToString(Inv));
        }

        foreach (int window in (input.Windows ?? new HashSet<int>()).Order())
        {
            drawing.Append("=janela").Append(window.ToString(Inv));
        }

        if (input.OutlineProblem is not null)
        {
            drawing.Append("=sem contorno");
        }

        // furo passante ou cego depende da espessura da peça no modelo
        if (input.PartThickness is { } part)
        {
            drawing.Append('=').Append(N(part));
        }

        string material = input.Material is { } m
            ? string.Join('|', m.Name, m.Group, N(m.SurfaceSpeed), N(m.FeedPerTooth), N(m.DepthFactor), m.Draft) + (m.DrillSpeed is null && m.DrillFeed is null ? "" : $"|{V(m.DrillSpeed)}|{V(m.DrillFeed)}")
            : "(nenhum)";
        string tools = string.Join(';', input.Tools.Select(t => string.Join('|', t.Number, t.Type, V(t.Diameter), t.Flutes, V(t.CuttingLength), V(t.StickOut), V(t.TipAngle), V(t.CornerRadius), V(t.Rpm), V(t.FeedXY), V(t.FeedZ), t.Active, t.Name)));
        return new PlanStamp(drawing.ToString(), N(input.Thickness), material, tools, input.MaxSpindleRpm is { } max ? N(max) : "(não informado)",
            string.Join(';', (input.Choices ?? new Dictionary<string, string>()).OrderBy(c => c.Key, StringComparer.Ordinal).Select(c => $"{c.Key}={c.Value}")), input.DoneKey,
            string.Join('|', (input.Regions ?? []).Index().Where(r => r.Item.AutoName is not null).Select(r => $"{r.Index}={r.Item.Name}")),
            input.ToFace is { } above ? $"{N(input.Stock!.X)},{N(input.Stock.Y)},{N(input.Stock.Width)},{N(input.Stock.Length)},{N(above)}" : "");
    }

    /// <summary>Nomes (em português) do que mudou de <paramref name="planned"/> para este registro.</summary>
    public IReadOnlyList<string> ChangedSince(PlanStamp planned)
    {
        var changed = new List<string>();
        if (Drawing != planned.Drawing)
        {
            changed.Add("desenho");
        }

        if (Thickness != planned.Thickness)
        {
            changed.Add("espessura");
        }

        if (Material != planned.Material)
        {
            changed.Add("material");
        }

        if (Tools != planned.Tools)
        {
            changed.Add("ferramentas");
        }

        if (Spindle != planned.Spindle)
        {
            changed.Add("limite de rotação da máquina");
        }

        if (Choices != planned.Choices)
        {
            changed.Add("estratégia");
        }

        if (Done != planned.Done)
        {
            changed.Add("o que já foi usinado");
        }

        if (Names != planned.Names)
        {
            changed.Add("nome de região");
        }

        if (Above != planned.Above)
        {
            changed.Add("a sobra do bruto em cima da peça");
        }

        return changed;
    }
}

/// <summary>
/// Ferramenta do armário usada pelo plano: <see cref="F"/> é o número dela no armário, <see cref="T"/> a posição sugerida no magazine e
/// <see cref="UsedIn"/> o nome das operações que a usam (um por operação).
/// </summary>
public sealed record PlannedTool(int F, int T, string Name, double Diameter, IReadOnlyList<string> UsedIn);

/// <summary>Confere se um plano sugerido ainda pode ser aplicado ao Trabalho.</summary>
public static class PlanValidity
{
    /// <summary>Ferramentas do plano, uma por F, na ordem de uso.</summary>
    public static IReadOnlyList<PlannedTool> ToolsOf(PlanResult plan) =>
        plan.Operations.Where(o => o.Tool.F is not null).GroupBy(o => o.Tool.F!.Value)
            .Select(g => new PlannedTool(g.Key, g.First().Tool.Number, g.First().Tool.Name, g.First().Tool.Diameter, g.Select(o => o.Label).ToList()))
            .ToList();

    /// <summary>
    /// Mensagem do motivo para recusar a aplicação, ou null se o plano ainda vale. Compara o registro do plano com os
    /// dados de agora, confere se cada operação aponta para um contorno que existe (0 ≤ índice &lt; quantidade, vale para furo,
    /// bolsão e contorno) e se as operações continuam as mesmas da sugestão.
    /// </summary>
    public static string? CheckApply(PlanResult plan, PlanInput current)
    {
        if (plan.Stamp is not { } planned)
        {
            return "Este plano não tem registro dos dados de origem. Sugira o plano de novo.";
        }

        IReadOnlyList<string> changed = PlanStamp.Of(current).ChangedSince(planned);
        if (changed.Count > 0)
        {
            return "O plano está desatualizado: mudou " + string.Join(", ", changed) + " desde a sugestão. Sugira o plano de novo.";
        }

        // O Assist sempre aponta cada operação (furo, bolsão ou contorno) para um contorno do desenho: não existe "todos os círculos" (-1)
        foreach (CamOperationSpec op in plan.Operations)
        {
            if (op.ContourIndex < 0 || op.ContourIndex >= current.Contours.Count + (op.Kind == JobOpKind.Facing && plan.StockOutline is not null ? 1 : 0))
            {
                return "Uma operação do plano aponta para um contorno que não existe mais no desenho. Sugira o plano de novo.";
            }
        }

        if (plan.OperationsStamp != PlanStamp.OfOperations(plan.Operations))
        {
            return "As operações do plano foram alteradas depois da sugestão. Sugira o plano de novo.";
        }

        return null;
    }
}
