using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using CncStudio.Core.Assist;
using CncStudio.Core.Cam;

namespace CncStudio.App.Modules;

/// <summary>ASSIST-BANCO-01: as ferramentas do armário nas etapas Sugerir (tabela das operações) e Revisar (T no magazine).</summary>
public sealed partial class AssistView
{
    private static TextBlock Muted(string text)
    {
        var block = new TextBlock { Text = text, FontSize = 12, TextWrapping = TextWrapping.Wrap };
        block.Bind(TextBlock.ForegroundProperty, block.GetResourceObservable("TextMuted"));
        return block;
    }

    private static TextBlock Cell(string text) => new() { Text = text, FontSize = 13, TextWrapping = TextWrapping.Wrap };

    /// <summary>"F2 · Topo D6 · 3 dentes", com o F na cor de destaque. Sem <paramref name="name"/>, só o F.</summary>
    private static TextBlock CabinetCell(int f, string? name)
    {
        var block = new TextBlock { FontSize = 13, TextWrapping = TextWrapping.Wrap };
        var number = new Run("F" + f.ToString(CultureInfo.InvariantCulture)) { FontWeight = FontWeight.SemiBold };
        number.Bind(TextElement.ForegroundProperty, block.GetResourceObservable("ActionBrush"));
        block.Inlines!.Add(number);
        if (name is not null)
        {
            block.Inlines.Add(new Run(" · " + name));
        }

        return block;
    }

    /// <summary>Nome da ferramenta no armário; na fresa, com o número de dentes usado no avanço.</summary>
    private static string ToolName(BankTool? tool, string fallback)
    {
        string name = !string.IsNullOrWhiteSpace(tool?.Name) ? tool.Name : ToolBankPick.TypeName(tool?.Type) ?? fallback;
        return tool is { Type: BankToolType.EndMill, Flutes: { } n } ? $"{name} · {n} dentes" : name;
    }

    /// <summary>Tabela simples: títulos em cinza e uma linha fina embaixo de cada linha.</summary>
    private static Grid Table(string columns, IReadOnlyList<string> titles, IEnumerable<Control[]> rows)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions(columns) };
        void Row(Control[] cells)
        {
            int r = grid.RowDefinitions.Count;
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var line = new Border { BorderThickness = new Thickness(0, 0, 0, 1) };
            line.Bind(Border.BorderBrushProperty, line.GetResourceObservable("SubtleBorder"));
            Grid.SetRow(line, r);
            Grid.SetColumnSpan(line, titles.Count);
            grid.Children.Add(line);
            for (int c = 0; c < cells.Length; c++)
            {
                cells[c].Margin = new Thickness(8, 7);
                cells[c].VerticalAlignment = VerticalAlignment.Center;
                Grid.SetRow(cells[c], r);
                Grid.SetColumn(cells[c], c);
                grid.Children.Add(cells[c]);
            }
        }

        Row([.. titles.Select(Muted)]);
        foreach (Control[] row in rows)
        {
            Row(row);
        }

        return grid;
    }

    /// <summary>Etapa Sugerir: armário ativo, uma linha por grupo de operações iguais, o que ficou fora e as notas.</summary>
    private void ShowSuggestion(PlanResult plan, PlanInput input)
    {
        _planSuggested.Children.Clear();
        var cabinet = new TextBlock { FontSize = 13 };
        cabinet.Inlines!.Add(new Run("Armário ativo: "));
        cabinet.Inlines.Add(new Run(PlanCabinet?.Invoke()?.Name ?? "nenhum") { FontWeight = FontWeight.SemiBold });
        cabinet.Inlines.Add(new Run(" · o mesmo do CAM"));
        _planSuggested.Children.Add(cabinet);

        if (plan.Ok)
        {
            var rows = new List<Control[]>();
            for (int i = 0; i < plan.Operations.Count;)
            {
                CamOperationSpec op = plan.Operations[i];
                int last = i;
                while (last + 1 < plan.Operations.Count && plan.Operations[last + 1] is var next && next.Kind == op.Kind && next.Label == op.Label && next.Tool == op.Tool)
                {
                    last++;
                }

                BankTool? tool = input.Tools.FirstOrDefault(t => t.Number == op.Tool.F);
                double? feed = tool?.FeedXY ?? tool?.FeedZ;
                string registered = string.Join(" · ", new[] { tool?.Rpm is { } r ? $"{r:0} rpm" : null, feed is { } v ? $"F{v:0}" : null }.OfType<string>());
                rows.Add([
                    Cell((last > i ? $"{i + 1} a {last + 1}" : $"{i + 1}") + " · " + op.Label + PocketPart(plan, i)),
                    CabinetCell(op.Tool.F ?? 0, ToolName(tool, op.Tool.Name)),
                    Cell($"{op.Tool.SpindleRpm:0} rpm · F{op.Tool.FeedXY:0}" + (AssistPlanner.CutFromCabinet(op, input.Tools) ? " · do cadastro" : "")),
                    Muted(registered.Length > 0 ? registered : "vazio"),
                ]);
                i = last + 1;
            }

            string material = input.Material!.Name + (input.Material.Draft ? ", rascunho" : "");
            _planSuggested.Children.Add(Table("1.25*,1.35*,1.6*,1*", ["Operação", "Ferramenta do armário", $"Corte calculado ({material})", "No cadastro"], rows));
        }

        if (plan.LeftOut.Count > 0)
        {
            _planSuggested.Children.Add(UiKit.StatusNote(plan.LeftOut.Count == 1
                ? "Ficou fora do plano: " + plan.LeftOut[0]
                : "Ficou fora do plano:" + string.Concat(plan.LeftOut.Select(n => "\n• " + n))));
        }

        if (plan.Ok)
        {
            _planSuggested.Children.Add(Muted(string.Join("\n", plan.Notes.Select(n => "• " + n))));
        }
        else
        {
            _planSuggested.Children.Add(UiKit.StatusNote(string.Join("\n", plan.Notes)));
        }
    }

    /// <summary>Bolsão feito com duas fresas: diz qual linha é o desbaste e qual é o resto.</summary>
    private static string PocketPart(PlanResult plan, int i)
    {
        CamOperationSpec op = plan.Operations[i];
        return op.PocketParams is { Rest: true } ? " · resto"
            : plan.Operations.Any(o => o.PocketParams is { Rest: true } && o.ContourIndex == op.ContourIndex) ? " · desbaste" : "";
    }

    /// <summary>Etapa Revisar: uma linha por ferramenta do armário, com o T sugerido para trocar pela posição real no magazine.</summary>
    private void ShowPlanTools(PlanResult plan, PlanInput input)
    {
        IReadOnlyList<PlannedTool> tools = PlanValidity.ToolsOf(plan);
        if (tools.Count == 0)
        {
            return;
        }

        _planToolsPanel.Children.Add(new TextBlock { Text = "Ferramentas do plano", FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 8, 0, 0) });
        _planToolsPanel.Children.Add(Muted("O F é a ferramenta do armário. O T é a posição no magazine nesta peça: o Assist sugere, você troca pela posição real."));
        var rows = new List<Control[]>();
        foreach (PlannedTool t in tools)
        {
            int f = t.F;
            var box = new TextBox { Width = 64, Text = t.T.ToString(CultureInfo.InvariantCulture) };
            var status = new TextBlock { FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
            _positionFields[f] = (box, status);
            int suggested = t.T;
            box.TextChanged += (_, _) =>
            {
                // texto que não é posição válida vira 0: bloqueia com o motivo, nunca volta calado ao sugerido
                int typed = int.TryParse((box.Text ?? "").Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : 0;
                if (typed == suggested)
                {
                    _positions.Remove(f);
                }
                else
                {
                    _positions[f] = typed;
                }

                RefreshPlanApply();
            };
            var position = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { box, status } };
            rows.Add([
                CabinetCell(f, null),
                Cell(ToolName(input.Tools.FirstOrDefault(b => b.Number == f), t.Name)),
                Cell(t.Diameter.ToString("0.###", Br) + " mm"),
                Cell(string.Join(", ", t.UsedIn.GroupBy(n => n).Select(g => g.Key + (g.Count() > 1 ? $" ({g.Count()})" : "")))),
                position,
            ]);
        }

        _planToolsPanel.Children.Add(Table("70,1.4*,90,2*,250", ["Armário", "Ferramenta", "Ø", "Usada em", "T no magazine"], rows));
    }

    /// <summary>Situação de cada T: sugerido, digitado ou o motivo do erro.</summary>
    private void RefreshPositionStatus(PlanResult plan, PlanInput input)
    {
        IReadOnlyDictionary<int, PlanTError> errors = PlanMagazine.Check(plan, input, _positions);
        foreach ((int f, (TextBox box, TextBlock status)) in _positionFields)
        {
            if (errors.TryGetValue(f, out PlanTError? e))
            {
                Mark(status, e.SharedWith.Count > 0 ? "✕ mesma posição da " + string.Join(" e ", e.SharedWith.Select(o => "F" + o)) : "✕ inválido", "bad");
                box.BorderBrush = UiKit.Status("bad").Fg;
            }
            else
            {
                bool typed = _positions.ContainsKey(f);
                Mark(status, typed ? "digitado" : "sugerido", typed ? "ok" : "neutral");
                box.ClearValue(Avalonia.Controls.Primitives.TemplatedControl.BorderBrushProperty);
            }
        }
    }
}
