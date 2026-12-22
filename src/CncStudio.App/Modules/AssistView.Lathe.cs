using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using CncStudio.Core.Assist;
using CncStudio.Core.Cam;

namespace CncStudio.App.Modules;

/// <summary>
/// ASSIST-TORNO-01: plano sugerido do torno. Lê o Trabalho torno aberto no CAM (perfil, barra, fixação) e o banco ativo; a conta é do
/// <see cref="LathePlanner"/> e é refeita a cada mudança, então o plano na tela nunca fica velho.
/// </summary>
public sealed partial class AssistView
{
    private readonly RadioButton _millMode = new() { Content = "Fresa", GroupName = "assistMachine", IsChecked = true };
    private readonly RadioButton _latheMode = new() { Content = "Torno", GroupName = "assistMachine" };
    private readonly StackPanel _lathePage = new() { Spacing = 8, Margin = new Thickness(0, 10), IsVisible = false };
    private readonly StackPanel _latheSummary = new() { Spacing = 4 }, _latheTable = new() { Spacing = 8 }, _latheTools = new() { Spacing = 4 }, _latheMissing = new() { Spacing = 3 };
    private readonly StackPanel _latheData = new() { Spacing = 6 };
    private readonly WrapPanel _latheFields = new() { Orientation = Orientation.Horizontal };
    private readonly StackPanel[] _latheSteps = [new() { Spacing = 8 }, new() { Spacing = 8 }, new() { Spacing = 8 }];
    private readonly ComboBox _latheMaterial = new() { MinWidth = 220, PlaceholderText = "Escolha o material…" };
    private readonly Button _latheApply = new() { Content = "Aplicar ao Trabalho (CAM)", Padding = new Thickness(16, 6), IsEnabled = false };
    private readonly TextBlock _latheResult = new() { TextWrapping = TextWrapping.Wrap, FontSize = 13 };

    private LathePlanSetup _latheSetup = new();
    private readonly Dictionary<int, int> _latheChoice = [];
    private readonly Dictionary<int, int> _lathePositions = [];
    private LathePlanResult? _lathePlan;
    private LatheProfile? _latheProfileSeen;
    private string _latheKindsSeen = "";
    private bool _latheBusy;

    /// <summary>Trabalho torno aberto no CAM (só leitura aqui).</summary>
    public Func<LatheJob>? LatheJobSource { get; set; }

    /// <summary>Banco ativo do torno, o mesmo do CAM; null = não há.</summary>
    public Func<ToolBank?>? LatheBank { get; set; }

    /// <summary>Troca as operações do Trabalho torno (pergunta se já houver); false = o usuário cancelou.</summary>
    public Func<IReadOnlyList<LatheOperationSpec>, Task<bool>>? ApplyLathePlan { get; set; }

    private bool IsLathe => _latheMode.IsChecked == true;

    private static readonly (string Label, Func<LathePlanSetup, double?> Get, Func<LathePlanSetup, double?, LathePlanSetup> Set, LathePlanKind[] For)[] LatheFieldList =
    [
        ("Z seguro", s => s.SafeZ, (s, v) => s with { SafeZ = v }, []),
        ("Ø seguro (troca)", s => s.SafeDiameter, (s, v) => s with { SafeDiameter = v }, []),
        ("Folga de aproximação", s => s.Clearance, (s, v) => s with { Clearance = v }, []),
        ("Rotação máxima (rpm)", s => s.MaxRpm, (s, v) => s with { MaxRpm = v }, []),
        ("Recuo", s => s.Retract, (s, v) => s with { Retract = v }, []),
        ("Profundidade do furo de centro", s => s.CenterDepth, (s, v) => s with { CenterDepth = v }, [LathePlanKind.CenterDrill]),
        ("Mergulho por passe do bedame", s => s.GroovePeck, (s, v) => s with { GroovePeck = v }, [LathePlanKind.FaceGroove, LathePlanKind.Parting]),
        ("Bedame de face: Ø mínimo", s => s.FaceToolMin, (s, v) => s with { FaceToolMin = v }, [LathePlanKind.FaceGroove]),
        ("Bedame de face: Ø máximo", s => s.FaceToolMax, (s, v) => s with { FaceToolMax = v }, [LathePlanKind.FaceGroove]),
    ];

    private static TextBlock Heading(string text) => new() { Text = text, FontWeight = FontWeight.SemiBold };

    private StackPanel MachineRow()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        row.Children.Add(new TextBlock { Text = "Máquina", VerticalAlignment = VerticalAlignment.Center, FontSize = 12 });
        row.Children.Add(_millMode);
        row.Children.Add(_latheMode);
        _latheMode.IsCheckedChanged += (_, _) => ShowStep(Math.Clamp(_step, 0, 1));
        return row;
    }

    private void BuildLathePage()
    {
        StackPanel prepare = _latheSteps[0], suggest = _latheSteps[1], review = _latheSteps[2];
        prepare.Children.Add(Heading("1 · Preparar: peça do Trabalho torno e material"));
        prepare.Children.Add(_latheSummary);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        row.Children.Add(new TextBlock { Text = "Material", VerticalAlignment = VerticalAlignment.Center, FontSize = 12 });
        row.Children.Add(_latheMaterial);
        prepare.Children.Add(row);
        prepare.Children.Add(_latheData);
        prepare.Children.Add(StepButton("Continuar: Sugerir", 1));
        _latheMaterial.SelectionChanged += (_, _) =>
        {
            if (!_latheBusy)
            {
                RefreshLathe();
            }
        };

        suggest.Children.Add(Heading("2 · Sugerir: operações na ordem de máquina"));
        suggest.Children.Add(_latheTable);
        suggest.Children.Add(StepButton("Continuar: Revisar", 2));

        review.Children.Add(Heading("3 · Revisar: distâncias, torre e o que falta"));
        review.Children.Add(Muted("Em mm, digitados por você. Nada vem preenchido."));
        review.Children.Add(_latheFields);
        review.Children.Add(_latheTools);
        review.Children.Add(_latheMissing);
        review.Children.Add(_latheApply);
        _latheApply.Click += async (_, _) => await ApplyLathe();
        foreach (StackPanel p in _latheSteps)
        {
            _lathePage.Children.Add(p);
        }

        _lathePage.Children.Add(_latheResult);
    }

    private Button StepButton(string text, int step)
    {
        var b = new Button { Content = text, Padding = new Thickness(16, 6), HorizontalAlignment = HorizontalAlignment.Left };
        b.Click += (_, _) => ShowStep(step);
        return b;
    }

    private LathePlanResult? PlanLatheNow()
    {
        if (LatheJobSource?.Invoke() is not { } job)
        {
            return null;
        }

        MaterialEntry? material = _latheMaterial.SelectedIndex >= 0 && _latheMaterial.SelectedIndex < _lib.Materials.Count ? _lib.Materials[_latheMaterial.SelectedIndex] : null;
        return LathePlanner.Plan(new LathePlanInput(job, material, LatheBank?.Invoke(), _latheSetup)
        {
            MaxSpindleRpm = PlanMaxRpm?.Invoke(), ToolChoice = _latheChoice, Positions = _lathePositions,
        });
    }

    /// <summary>Relê o trabalho e refaz o plano. Perfil novo: o que foi digitado para a peça anterior não vale mais.</summary>
    private void RefreshLathe(bool fields = true)
    {
        if (LatheJobSource?.Invoke() is not { } job)
        {
            return;
        }

        if (!ReferenceEquals(job.Profile, _latheProfileSeen))
        {
            _latheProfileSeen = job.Profile;
            _latheSetup = new LathePlanSetup();
            _latheChoice.Clear();
            _lathePositions.Clear();
        }

        LathePlanResult plan = PlanLatheNow()!;
        string kinds = string.Join(",", plan.Operations.Select(o => o.Step.Kind));
        if (kinds != _latheKindsSeen)
        {
            _latheKindsSeen = kinds;
            if (_latheChoice.Count > 0)
            {
                _latheChoice.Clear(); // a troca é por etapa: etapas novas, escolha de novo
                plan = PlanLatheNow()!;
            }
        }

        _lathePlan = plan;
        ShowLatheMaterials();
        ShowLatheSummary(job);
        ShowLatheTable(plan);
        if (fields)
        {
            ShowLatheFields(plan);
            ShowLatheTools(plan);
        }

        ShowLatheMissing(plan);
        UpdateSteps();
    }

    private void ShowLatheMaterials()
    {
        // só refaz a lista quando ela mudou: isto também roda dentro da escolha do material
        List<string> names = [.. _lib.Materials.Select(m => m.Name + (m.Draft ? "  · rascunho" : ""))];
        if (!names.SequenceEqual(_latheMaterial.Items.OfType<string>()))
        {
            _latheBusy = true;
            string? keep = _latheMaterial.SelectedItem as string;
            _latheMaterial.Items.Clear();
            names.ForEach(n => _latheMaterial.Items.Add(n));
            _latheMaterial.SelectedIndex = keep is null ? -1 : names.IndexOf(keep);
            _latheBusy = false;
        }

        _latheData.Children.Clear();
        if (_latheMaterial.SelectedIndex < 0)
        {
            return;
        }

        TurningData t = _lib.Materials[_latheMaterial.SelectedIndex].Turning;
        _latheData.Children.Add(Table("1.6*,1*,1*,1.3*", ["Dados de torno do material", "Desbaste", "Acabamento", "Canal e sangramento"],
        [
            [Cell("Velocidade de corte (m/min)"), Value(t.RoughSpeed), Value(t.FinishSpeed), Value(t.GrooveSpeed)],
            [Cell("Avanço (mm/volta)"), Value(t.RoughFeed), Value(t.FinishFeed), Value(t.GrooveFeed)],
            [Cell("Passe no raio · sobremetal no raio e em Z (mm)"), Value(t.DepthOfCut), Pair(t.AllowanceR, t.AllowanceZ), Cell("")],
        ]));
        var edit = new Button { Content = "Preencher em Bibliotecas", Padding = new Thickness(12, 4) };
        int index = _latheMaterial.SelectedIndex;
        edit.Click += (_, _) =>
        {
            ShowStep(4);
            _tabs.SelectedIndex = 0;
            _sections[0].List.SelectedIndex = index;
        };
        _latheData.Children.Add(edit);
    }

    private static string Num(double v) => v.ToString("0.###", Br);

    private static TextBlock Falta()
    {
        TextBlock b = Cell("Falta");
        b.Foreground = UiKit.Status("pending").Fg;
        return b;
    }

    private static TextBlock Value(double? v) => v is { } x ? Cell(Num(x)) : Falta();

    private static TextBlock Pair(double? a, double? b) => a is { } x && b is { } y ? Cell($"{Num(x)} e {Num(y)}") : Falta();

    private void ShowLatheSummary(LatheJob job)
    {
        _latheSummary.Children.Clear();
        string piece = job.Profile is null
            ? "sem perfil. Abra o DXF ou o 3D em CAM › Trabalho torno › Preparação."
            : $"{job.Name} · {LatheJobInfo.ProfileTitle(job.Profile)}{(job.Bore is null ? "" : " · com furo")}{(job.FaceProfile is null ? "" : " · com face")}";
        foreach ((string name, string text) in new[]
        {
            ("Peça", piece),
            ("Barra", LatheJobInfo.JobStockTitle(job.Stock)?.Replace("Bruto do trabalho: ", "", StringComparison.Ordinal) ?? "não informada. Informe em CAM › Trabalho torno › Preparação."),
            ("Fixação", job.Fixation is null ? "não informada" : LatheFixation.Title(job.Fixation).Replace("Fixação: ", "", StringComparison.Ordinal)),
            ("Banco ativo", (LatheBank?.Invoke()?.Name ?? "nenhum") + " · o mesmo do CAM"),
        })
        {
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("110,*") };
            TextBlock value = Cell(text);
            Grid.SetColumn(value, 1);
            row.Children.Add(Muted(name));
            row.Children.Add(value);
            _latheSummary.Children.Add(row);
        }
    }

    private void ShowLatheTable(LathePlanResult plan)
    {
        _latheTable.Children.Clear();
        if (plan.Operations.Count == 0)
        {
            _latheTable.Children.Add(UiKit.StatusNote("Sem plano:" + string.Concat(plan.Missing.Select(m => "\n• " + m))));
            return;
        }

        var rows = new List<Control[]>();
        for (int i = 0; i < plan.Operations.Count; i++)
        {
            LathePlanOp op = plan.Operations[i];
            rows.Add([
                Cell($"{i + 1} · {LathePlanner.Name(op.Step.Kind)}"),
                Cell(Measure(op)),
                ToolPick(i, op),
                op.Spec is null ? Falta() : CutCell(op),
                Muted(string.Join(" · ", op.Notes)),
            ]);
        }

        Grid table = Table("1.1*,1.2*,1.65*,1.7*,1.05*", ["Operação", "Do perfil", "Ferramenta do banco", "Corte", "Conferir"], rows);
        foreach (Control c in table.Children.Where(c => c is not Border))
        {
            c.Margin = new Thickness(8, 4); // oito linhas cabem em 720 de altura
        }

        _latheTable.Children.Add(table);
        _latheTable.Children.Add(UiKit.StatusNote("Fora do plano:" + string.Concat(plan.LeftOut.Select(n => "\n• " + n))));
    }

    private static string Measure(LathePlanOp op)
    {
        LathePlanStep s = op.Step;
        string z = $"Z{Num(s.TopZ)} a Z{Num(s.BottomZ)}";
        return s.Kind switch
        {
            LathePlanKind.FaceGroove => $"Ø{Num(s.Diameter)} a Ø{Num(s.InnerDiameter)}, {z}",
            LathePlanKind.Parting => $"Ø{Num(s.Diameter)} a 0 em Z{Num(s.BottomZ)}",
            LathePlanKind.CenterDrill => op.Spec?.Drill is { BottomZ: var b } && b < s.TopZ ? $"Z{Num(s.TopZ)} a Z{Num(b)}" : "profundidade em Revisar",
            LathePlanKind.Drill => $"Ø{Num(s.Diameter)}, Z{Num(s.TopZ)} a Z{Num(op.Spec?.Drill?.BottomZ ?? s.BottomZ)}",
            LathePlanKind.Inside => $"trechos 1 a {s.Region?.To} do furo, até Z{Num(s.BottomZ)}",
            LathePlanKind.Facing => z,
            _ => $"barra Ø{Num(s.Diameter)}, {z}",
        };
    }

    private Control ToolPick(int index, LathePlanOp op)
    {
        if (op.Tool is not { } tool)
        {
            TextBlock none = Falta();
            none.Text = "Falta: nenhuma serve";
            return none;
        }

        if (op.Candidates.Count < 2)
        {
            return CabinetCell(tool.Number, ToolName(tool, ""));
        }

        var combo = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, MinHeight = 26, Padding = new Thickness(8, 2), FontSize = 13 };
        foreach (BankTool t in op.Candidates)
        {
            combo.Items.Add(new ComboBoxItem { Content = $"F{t.Number} · {ToolName(t, "")}", Tag = t.Number });
        }

        combo.SelectedIndex = op.Candidates.ToList().FindIndex(t => t.Number == tool.Number);
        combo.SelectionChanged += (_, _) =>
        {
            if (combo.SelectedItem is ComboBoxItem { Tag: int f })
            {
                _latheChoice[index] = f;
                RefreshLathe();
            }
        };
        return combo;
    }

    private static TextBlock CutCell(LathePlanOp op)
    {
        LatheOperationSpec s = op.Spec!;
        double feed = s.Kind switch
        {
            LatheOpKind.Facing => s.Facing!.Feed,
            LatheOpKind.Drilling => s.Drill!.Feed,
            LatheOpKind.FaceGrooving => s.FaceGroove!.Feed,
            LatheOpKind.Parting => s.Parting!.Feed,
            _ => s.Turning!.Rough ? s.Turning.RoughFeed : s.Turning.FinishFeed,
        };
        double speed = s.Kind == LatheOpKind.Drilling ? s.Tool.Rpm : s.Tool.SurfaceSpeed;
        if (speed <= 0 || feed <= 0)
        {
            return Falta();
        }

        string text = $"{Num(speed)} {(s.Kind == LatheOpKind.Drilling ? "rpm" : "m/min")} · {Num(feed)} mm/volta";
        double depth = s.Facing?.DepthOfCut ?? (s.Turning is { Rough: true } t ? t.DepthOfCut : 0);
        return Cell(depth > 0 ? $"{text} · passe {Num(depth)}" : text);
    }

    private static double? ReadNumber(string? text) =>
        double.TryParse((text ?? "").Trim().Replace('.', ','), NumberStyles.Float, Br, out double v) && double.IsFinite(v) ? v : null;

    private void ShowLatheFields(LathePlanResult plan)
    {
        _latheFields.Children.Clear();
        foreach (var f in LatheFieldList.Where(f => f.For.Length == 0 || plan.Operations.Any(o => f.For.Contains(o.Step.Kind))))
        {
            var box = new TextBox { Width = 80, Text = f.Get(_latheSetup) is { } v ? Num(v) : "" };
            box.TextChanged += (_, _) =>
            {
                double? typed = ReadNumber(box.Text);
                if (typed is null && !string.IsNullOrWhiteSpace(box.Text))
                {
                    box.BorderBrush = UiKit.Status("bad").Fg;
                }
                else
                {
                    box.ClearValue(Avalonia.Controls.Primitives.TemplatedControl.BorderBrushProperty);
                }

                _latheSetup = f.Set(_latheSetup, typed);
                RefreshLathe(fields: false);
            };
            var cell = new Grid { ColumnDefinitions = new ColumnDefinitions("200,90"), Margin = new Thickness(0, 0, 24, 6) };
            cell.Children.Add(new TextBlock { Text = f.Label, FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
            Grid.SetColumn(box, 1);
            cell.Children.Add(box);
            _latheFields.Children.Add(cell);
        }
    }

    private void ShowLatheTools(LathePlanResult plan)
    {
        _latheTools.Children.Clear();
        if (plan.Positions.Count == 0)
        {
            return;
        }

        _latheTools.Children.Add(Muted("Posição na torre (T) nesta peça: o Assist sugere, você troca pela posição real."));
        var wrap = new WrapPanel();
        foreach ((int f, int t) in plan.Positions)
        {
            BankTool? tool = plan.Operations.Select(o => o.Tool).FirstOrDefault(x => x?.Number == f);
            var box = new TextBox { Width = 52, Text = t.ToString(CultureInfo.InvariantCulture) };
            box.TextChanged += (_, _) =>
            {
                // texto que não é posição vira 0: bloqueia com o motivo, nunca volta calado ao sugerido
                _lathePositions[f] = int.TryParse((box.Text ?? "").Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : 0;
                RefreshLathe(fields: false);
            };
            var cell = new Grid { ColumnDefinitions = new ColumnDefinitions("200,20,70"), Margin = new Thickness(0, 0, 24, 6) };
            TextBlock name = CabinetCell(f, ToolName(tool, ""));
            name.VerticalAlignment = VerticalAlignment.Center;
            var letter = new TextBlock { Text = "T", FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(letter, 1);
            Grid.SetColumn(box, 2);
            cell.Children.Add(name);
            cell.Children.Add(letter);
            cell.Children.Add(box);
            wrap.Children.Add(cell);
        }

        _latheTools.Children.Add(wrap);
    }

    private void ShowLatheMissing(LathePlanResult plan)
    {
        _latheApply.IsEnabled = plan.CanApply;
        _latheMissing.Children.Clear();
        _latheMissing.Children.Add(new TextBlock
        {
            Text = plan.CanApply ? "✓ Nada falta: pode aplicar ao Trabalho" : "O que falta para aplicar",
            FontWeight = FontWeight.SemiBold, Foreground = UiKit.Status(plan.CanApply ? "ok" : "pending").Fg,
        });
        // o que se resolve no mesmo lugar vai numa linha só
        const string typed = ": digite o valor.", library = " de torno (Bibliotecas › Materiais).";
        List<string> fields = [.. plan.Missing.Where(m => m.EndsWith(typed, StringComparison.Ordinal)).Select(m => m[..^typed.Length])];
        List<string> data = [.. plan.Missing.Where(m => m.EndsWith(library, StringComparison.Ordinal)).Select(m => m[..^library.Length])];
        var lines = new List<string>();
        if (fields.Count > 0)
        {
            lines.Add("Digite acima: " + string.Join(", ", fields) + ".");
        }

        if (data.Count > 0)
        {
            int colon = data[0].IndexOf(": ", StringComparison.Ordinal) + 2;
            lines.Add($"{data[0][..colon]}preencha em Bibliotecas › Materiais: {string.Join(", ", data.Select(m => m[colon..]))}.");
        }

        lines.AddRange(plan.Missing.Where(m => !m.EndsWith(typed, StringComparison.Ordinal) && !m.EndsWith(library, StringComparison.Ordinal)));
        foreach (string m in lines)
        {
            _latheMissing.Children.Add(new TextBlock { Text = "• " + m, FontSize = 12, TextWrapping = TextWrapping.Wrap });
        }
    }

    private async Task ApplyLathe()
    {
        // refaz na hora de aplicar: o trabalho, o banco ou o material podem ter mudado
        if (ApplyLathePlan is null || PlanLatheNow() is not { CanApply: true } plan)
        {
            RefreshLathe();
            return;
        }

        if (await ApplyLathePlan([.. plan.Operations.Select(o => o.Spec!)]))
        {
            _latheResult.Text = $"✓ {plan.Operations.Count} operações no Trabalho torno. Desfazer no CAM volta as de antes.\n• {LathePlanShapes.ThreadNote}";
        }
    }
}
