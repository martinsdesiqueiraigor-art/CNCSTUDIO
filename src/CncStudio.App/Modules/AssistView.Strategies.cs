using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using CncStudio.Core.Assist;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;

namespace CncStudio.App.Modules;

/// <summary>
/// ASSIST-ESTRATEGIA-01 (imagens aprovadas pelo Igor em 25/12): na etapa Sugerir, a estratégia de cada parte; na Revisar, o banco da peça
/// tirado do armário geral.
/// </summary>
public sealed partial class AssistView
{
    private static readonly SolidColorBrush PickBorder = new(Color.Parse("#1F6FEB")), PickBack = new(Color.Parse("#1F6FEB"), 0.25);

    /// <summary>Armário geral: as ferramentas de todos os bancos da fresa, com o F que o plano usa.</summary>
    public Func<IReadOnlyList<CabinetTool>>? PlanCabinet { get; set; }

    /// <summary>Todos os bancos, só para o nome do banco da peça não repetir.</summary>
    public Func<IReadOnlyList<ToolBank>>? PlanBanks { get; set; }

    /// <summary>Nome da peça (o do Trabalho fresa): vira o nome do banco.</summary>
    public Func<string>? PlanPartName { get; set; }

    /// <summary>Grava o banco da peça e o deixa ativo na fresa; devolve o motivo se não gravou.</summary>
    public Func<ToolBank, string?>? SavePartBank { get; set; }

    /// <summary>Estratégia escolhida por parte; vale enquanto o desenho for o mesmo.</summary>
    private readonly Dictionary<string, string> _choices = [];
    private string? _choicesDrawing;

    /// <summary>Ferramentas do armário geral que o usuário pôs no banco da peça além das do plano (F).</summary>
    private readonly SortedSet<int> _extraTools = [];
    private bool _allCabinet;

    /// <summary>Quantas ferramentas que servem aparecem além das do plano, com a lista fechada.</summary>
    private const int ShortCabinet = 5;

    private IReadOnlyCollection<int> JobToolNumbers() => [.. (PlanJobOperations?.Invoke() ?? []).Select(o => o.Tool.F).OfType<int>().Distinct()];

    private static Border Card(Control child)
    {
        var card = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 12), Child = child }.Themed();
        card.Bind(Border.BorderBrushProperty, card.GetResourceObservable("SubtleBorder"));
        return card;
    }

    private static TextBlock State(string text, string kind) => new() { Text = text, FontSize = 12, TextWrapping = TextWrapping.Wrap, Foreground = UiKit.Status(kind).Fg };

    private static DockPanel CardHeader(Control title, Control right)
    {
        DockPanel.SetDock(right, Dock.Right);
        return new DockPanel { Children = { right, title } };
    }

    /// <summary>Um cartão por parte da peça, com as estratégias lado a lado; clicar escolhe e refaz o plano.</summary>
    private void ShowStrategies(PlanResult plan)
    {
        if (_useStep && PlanRegionNames?.Invoke().Lost is { Count: > 0 } lost)
        {
            DockPanel? row = null;
            _planSuggested.Children.Add(row = CardHeader(State(RegionNameLine.LostText(lost) + ". O arquivo da peça mudou: dê o nome de novo na região certa.", "pending"), RegionNameLine.Link("Descartar", () =>
            {
                DropLostNames?.Invoke();
                _planSuggested.Children.Remove(row!);
            })));
        }

        for (int i = 0; i < plan.Strategies.Count; i++)
        {
            PlanChoice part = plan.Strategies[i];
            var options = new Grid { ColumnDefinitions = new ColumnDefinitions("*,12,*,12,*"), RowSpacing = 12 };
            for (int k = 0; k < part.Options.Count; k++)
            {
                Control option = OptionButton(part, part.Options[k]);
                if (k % 3 == 0)
                {
                    options.RowDefinitions.Add(new RowDefinition(GridLength.Auto)); // três por linha; com "Não fazer de novo" pode haver quatro
                }

                Grid.SetColumn(option, k % 3 * 2);
                Grid.SetRow(option, k / 3);
                options.Children.Add(option);
            }

            var title = new TextBlock { FontSize = 14, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 12, 0) };
            if (part.Name is { } name)
            {
                title.Inlines = [new Run($"{i + 1}. "), new Run(name) { FontWeight = FontWeight.SemiBold }, new Run(" · " + part.Measures)];
            }
            else
            {
                (title.Text, title.FontWeight) = ($"{i + 1}. {part.Title}", FontWeight.SemiBold);
            }

            var card = new StackPanel { Spacing = 10, Children = { CardHeader(title, PartState(part)) } };
            if (part is { Opens: { } opens, Region: { } region })
            {
                card.Children.Add(RegionNameLine.Create(opens, part.Name!, PlanRegionNames?.Invoke().Regions.ElementAtOrDefault(region)?.AutoName, RenameRegion is null ? null : typed => RenameFromCard(region, typed)));
            }

            if (part is { Check: { } check, Skipped: false })
            {
                card.Children.Add(State(check, "pending"));
            }

            card.Children.Add(options);
            if (part.Why is { } why)
            {
                card.Children.Add(new TextBlock { FontSize = 13, TextWrapping = TextWrapping.Wrap, Inlines = [new Run("Por quê: ") { FontWeight = FontWeight.SemiBold }, new Run(why)] });
            }

            _planSuggested.Children.Add(Card(card));
        }
    }

    /// <summary>O nome vai para o trabalho e o plano é refeito com ele, com as mesmas escolhas.</summary>
    private string? RenameFromCard(int region, string typed)
    {
        string? before = PlanRegionNames?.Invoke().Regions.ElementAtOrDefault(region)?.Name;
        if (RenameRegion!(region, typed) is { } problem)
        {
            return problem;
        }

        if (PlanRegionNames?.Invoke().Regions.ElementAtOrDefault(region)?.Name != before)
        {
            _ = SuggestAgain();
        }

        return null;
    }

    private async Task SuggestAgain()
    {
        _planSuggested.IsEnabled = false;
        try
        {
            await SuggestPlan();
        }
        finally
        {
            _planSuggested.IsEnabled = true;
        }
    }

    /// <summary>PECA-EXATA-01B (imagem 2, aprovada em 29/12): o que não abre por cima, com o nome, por onde abre agora e se já foi feito.</summary>
    private void ShowOtherRegions(PlanResult plan)
    {
        if (plan.OtherRegions is not { Count: > 0 } others)
        {
            return;
        }

        List<Control[]> rows = [.. others.Select(r => new Control[]
        {
            new TextBlock { Text = r.Name, FontSize = 13, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap }, Cell(r.Opens), State(r.Text, r.State == PlanRegionState.Done ? "ok" : "pending"),
        })];
        var title = new TextBlock { Text = PlanRegions.Title(others), FontSize = 14, FontWeight = FontWeight.SemiBold };
        _planSuggested.Children.Add(Card(new StackPanel { Spacing = 6, Children = { title, Table("1*,1.2*,2.2*", ["Região", "Por onde abre agora", "Situação"], rows) } }));
    }

    /// <summary>ASSIST-REPETE-01: à direita do título, se a parte entra no plano ou se já foi usinada, e onde.</summary>
    private static TextBlock PartState(PlanChoice part) => part switch
    {
        { Chosen: null } => State("fora do plano", "pending"),
        { Skipped: true, DoneBy: null } => State("✓ conferido por você, fora do plano", "ok"),
        { Skipped: true, DoneBy: { } by } => State("✓ já usinado " + (by.Contains(';', StringComparison.Ordinal) ? "antes" : by.StartsWith("fixação", StringComparison.Ordinal) ? "na " + by.Split(',')[0] : "nesta fixação"), "ok"),
        { DoneBy: not null } => State("repete o que já foi feito", "pending"),
        _ => State("✓ escolhida", "ok"),
    };

    private Button OptionButton(PlanChoice part, PlanOption option)
    {
        bool chosen = option.Id == part.Chosen;
        var text = new StackPanel { Spacing = 4 };
        text.Children.Add(new TextBlock { Text = option.Title + (option.Recommended ? " · recomendada" : ""), FontSize = 13, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
        text.Children.Add(new TextBlock { Text = option.Detail, FontSize = 13, TextWrapping = TextWrapping.Wrap });
        text.Children.Add(option.Missing is { } missing ? State(missing, "pending") : Muted(option.Trade));
        var button = new Button
        {
            Content = text, Padding = new Thickness(12, 10), CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(chosen ? 2 : 1), Cursor = new Cursor(StandardCursorType.Hand),
            HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left, VerticalContentAlignment = VerticalAlignment.Top,
            IsHitTestVisible = option.Available, Focusable = option.Available, Opacity = option.Available ? 1 : 0.6,
        };
        if (chosen)
        {
            button.BorderBrush = PickBorder;
            button.Background = PickBack;
        }
        else
        {
            button.Bind(BorderBrushProperty, button.GetResourceObservable("SubtleBorder"));
            button.Background = Brushes.Transparent;
        }

        button.Click += async (_, _) =>
        {
            if (chosen)
            {
                return;
            }

            _choices[part.Key] = option.Id;
            await SuggestAgain();
        };
        return button;
    }

    /// <summary>As escolhas valem para o desenho e o usinado em que foram feitas: outra peça, ou operação nova no Trabalho, começa pelas recomendadas.</summary>
    private void ForgetChoicesOfOtherDrawing(PlanInput input)
    {
        string drawing = PlanStamp.Of(input).Drawing + "|" + input.DoneKey;
        if (_choicesDrawing is not null && _choicesDrawing != drawing)
        {
            _choices.Clear();
        }

        _choicesDrawing = drawing;
    }

    /// <summary>Etapa Revisar: o banco que será criado para a peça (com o T de cada ferramenta) e, embaixo, o armário geral.</summary>
    private void ShowPartBank(PlanResult plan)
    {
        _planToolsPanel.Children.Clear();
        _positionFields.Clear();
        IReadOnlyList<PlannedTool> tools = PlanValidity.ToolsOf(plan);
        if (tools.Count == 0)
        {
            return;
        }

        IReadOnlyList<CabinetTool> cabinet = PlanCabinet?.Invoke() ?? [];
        _planToolsPanel.Spacing = 12;
        var rows = new List<Control[]>();
        foreach (PlannedTool t in tools)
        {
            CabinetTool? from = cabinet.FirstOrDefault(c => c.Tool.Number == t.F);
            rows.Add([PositionBox(t), Cell(ToolName(from?.Tool, t.Name) + $" · Ø{t.Diameter.ToString("0.###", Br)}"),
                Cell(string.Join(", ", t.UsedIn.GroupBy(n => n).Select(g => g.Key + (g.Count() > 1 ? $" ({g.Count()})" : "")))),
                FromCabinet(from, t.F), from is { Tool.ToCheck: true } ? State("a conferir no armário", "pending") : State("pronta", "ok")]);
        }

        IReadOnlyCollection<int> inJob = JobToolNumbers();
        HashSet<int> planned = [.. tools.Select(t => t.F)];
        foreach (CabinetTool c in cabinet.Where(c => !planned.Contains(c.Tool.Number) && (inJob.Contains(c.Tool.Number) || _extraTools.Contains(c.Tool.Number))))
        {
            bool used = inJob.Contains(c.Tool.Number);
            rows.Add([Cell("—"), Cell(ToolName(c.Tool, "")), Muted(used ? "já usada no Trabalho" : "posta por você"), FromCabinet(c, c.Tool.Number), used ? State("pronta", "ok") : ToggleLink(c, "Tirar")]);
        }

        // o que ficou fora por falta de ferramenta: aparece aqui para cadastrar ou trocar a estratégia
        foreach (string left in plan.LeftOut)
        {
            int cut = new[] { left.IndexOf(": ", StringComparison.Ordinal), left.IndexOf(", sem ferramenta", StringComparison.Ordinal) }.Where(i => i > 0).DefaultIfEmpty(-1).Min();
            rows.Add([Cell("—"), Cell("—"), Cell(cut > 0 ? left[..cut] : left), Cell("—"), State(cut > 0 ? left[(cut + 2)..] : "fora do plano", "pending")]);
        }

        var title = new TextBlock { Text = "Banco desta peça: " + PartBank.NewName(PlanPartName?.Invoke() ?? "", PlanBanks?.Invoke() ?? []), FontSize = 14, FontWeight = FontWeight.SemiBold };
        _planToolsPanel.Children.Add(Card(new StackPanel
        {
            Spacing = 6, Children =
            {
                CardHeader(title, Muted("criado ao aplicar · o armário geral não muda")),
                Table("165,1.5*,1.5*,1.1*,1.4*", ["T no magazine", "Ferramenta", "Usada em", "Vem do armário", "Situação"], rows),
                Muted("O T é sugerido: troque pela posição real no magazine. O F é o número da ferramenta no armário."),
            },
        }));
        _planToolsPanel.Children.Add(CabinetCard(plan, cabinet, planned, inJob));
    }

    private Control CabinetCard(PlanResult plan, IReadOnlyList<CabinetTool> cabinet, HashSet<int> planned, IReadOnlyCollection<int> inJob)
    {
        var all = cabinet.Select(c => (Item: c, Serves: PartBank.ServesFor(plan, c.Tool))).OrderByDescending(x => planned.Contains(x.Item.Tool.Number)).ThenByDescending(x => x.Serves.Fits)
            .ThenByDescending(x => plan.Serves.GetValueOrDefault(x.Item.Tool.Number)?.Count ?? 0).ToList();
        int shown = _allCabinet ? all.Count : Math.Min(planned.Count + ShortCabinet, all.Count(x => x.Serves.Fits));
        List<Control[]> rows = [.. all.Take(shown).Select(x =>
        {
            int f = x.Item.Tool.Number;
            return new Control[]
            {
                CabinetCell(f, null), Cell(ToolName(x.Item.Tool, "")), Cell(x.Item.Tool.CuttingLength is { } cut ? cut.ToString("0.##", Br) + " mm" : "—"),
                x.Serves.Fits ? Cell(x.Serves.Text) : Muted(x.Serves.Text),
                planned.Contains(f) || inJob.Contains(f) || _extraTools.Contains(f) ? State("no banco da peça", "ok") : x.Serves.Fits ? ToggleLink(x.Item, "Pôr no banco da peça") : Muted("não sugerida"),
            };
        })];
        var title = new TextBlock { FontSize = 14 };
        title.Inlines!.Add(new Avalonia.Controls.Documents.Run("Armário geral") { FontWeight = FontWeight.SemiBold });
        title.Inlines.Add(new Avalonia.Controls.Documents.Run($" · {cabinet.Count} ferramentas de fresa · as que servem aparecem primeiro"));
        var panel = new StackPanel { Spacing = 6, Children = { title, Table("80,1.8*,90,2*,170", ["F", "Ferramenta", "Corte", "Serve para", ""], rows) } };
        if (_allCabinet || shown < all.Count)
        {
            panel.Children.Add(Link(_allCabinet ? "Mostrar menos" : $"Mostrar todas as {all.Count}", () => _allCabinet = !_allCabinet));
        }

        return Card(panel);
    }

    private StackPanel FromCabinet(CabinetTool? from, int f)
    {
        var text = new StackPanel { Children = { CabinetCell(from?.OriginalF ?? f, null) } };
        if (from is not null)
        {
            // F repetido em outro banco: no banco da peça ela entra com outro número
            text.Children.Add(Muted(from.BankName + (from.OriginalF != f ? $" · aqui F{f}" : "")));
        }

        return text;
    }

    private Button ToggleLink(CabinetTool tool, string text) => Link(text, () =>
    {
        if (!_extraTools.Remove(tool.Tool.Number))
        {
            _extraTools.Add(tool.Tool.Number);
        }
    });

    /// <summary>Link que muda o quadro do banco da peça e o mostra de novo (o T já digitado continua).</summary>
    private Button Link(string text, Action change)
    {
        var link = new Button
        {
            Content = new TextBlock { Text = text, TextDecorations = TextDecorations.Underline, FontSize = 13 }, Padding = new Thickness(0), Background = Brushes.Transparent, BorderThickness = new Thickness(0),
            Cursor = new Cursor(StandardCursorType.Hand),
        };
        link.Click += (_, _) =>
        {
            change();
            if (_plan is { Ok: true } plan)
            {
                ShowPartBank(plan);
                RefreshPlanApply();
            }
        };
        return link;
    }

    /// <summary>Cria o banco da peça e o deixa ativo. Null = gravou (ou não há onde gravar, nos testes); senão, o motivo.</summary>
    private string? CreatePartBank(PlanResult plan, out ToolBank bank)
    {
        bank = NewPartBank(plan);
        return SavePartBank?.Invoke(bank);
    }

    /// <summary>O banco da peça como ele será gravado, ainda só na memória.</summary>
    private ToolBank NewPartBank(PlanResult plan) =>
        PartBank.Create(PlanPartName?.Invoke() ?? "", plan, PlanCabinet?.Invoke() ?? [], JobToolNumbers(), _extraTools, PlanBanks?.Invoke() ?? []);

    private StackPanel PositionBox(PlannedTool t)
    {
        int f = t.F, suggested = t.T;
        var box = new TextBox { Width = 56, Text = (_positions.TryGetValue(f, out int now) ? now : suggested).ToString(CultureInfo.InvariantCulture) };
        var status = new TextBlock { FontSize = 12, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, MaxWidth = 85 };
        _positionFields[f] = (box, status);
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
        return new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { box, status } };
    }
}
