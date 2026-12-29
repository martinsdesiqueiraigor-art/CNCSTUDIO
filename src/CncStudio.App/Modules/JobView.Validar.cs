using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using CncStudio.Core.Cam;
using CncStudio.Core.Geometry;

namespace CncStudio.App.Modules;

/// <summary>
/// Painel Validar trabalho da fresa (FRESA-VALIDAR-01). CAM-AVISOS-01: a mesma lista do console, da árvore e do rodapé, em quatro
/// classes; lembretes e conferidos fechados. CONFERIDOR-01: o grupo "Conferência do percurso" diz o que foi e o que não foi conferido.
/// </summary>
public partial class JobView
{
    private const string ValidarActionId = "validar";

    /// <summary>O painel direito mostra o Validar (botão da faixa) até a árvore mudar de seleção.</summary>
    private bool _validarOpen;

    private static readonly CamPaletteGroup ConferirGroup = new("conferir", "Conferir", true,
        [CamPaletteItem.File(ValidarActionId, "Validar", ValidarActionId, ValidarActionId, "Confere o trabalho: bruto, zero, operações, ferramentas, passe em Z e o percurso inteiro."),
         CamPaletteItem.File(CamSheetFile.ActionId, "Folha de setup", "folha", CamSheetFile.ActionId, CamSheetFile.Hint)]);

    private void OpenValidar()
    {
        _holePanelOpen = false;
        CloseRest();
        _validarOpen = true;
        SetTab(1);
        BuildProps();
    }

    private bool _validarReminders;
    private bool _validarDone;

    private void ValidarProps()
    {
        PropsPanel.Children.Add(new TextBlock { Text = "Validar trabalho", FontSize = 18, FontWeight = FontWeight.Bold });
        int missing = CamWarnings.Count(_warnings, CamWarningLevel.Missing), grave = CamWarnings.Count(_warnings, CamWarningLevel.Grave);
        string summary = CamWarnings.Summary(_warnings);
        PropsPanel.Children.Add(Calculating && summary.Length == 0 ? UiKit.StatusNote("Calculando o material…", "neutral")
            : UiKit.StatusNote((summary.Length > 0 ? summary : "Nada para conferir") + (Calculating ? " · calculando o material…" : ""),
                missing + grave > 0 ? "bad" : summary.Length > 0 ? "pending" : "ok"));

        TextBox min = LeftoverMinBox(out Control minRow);
        AddCheckRows("FALTA PARA GERAR", CamWarningLevel.Missing, min);
        AddCheckRows("GRAVE", CamWarningLevel.Grave, min);
        AddPathRows();
        AddCheckTitle("CONFERIR", "pending");
        PropsPanel.Children.Add(minRow);
        AddCheckRows(null, CamWarningLevel.Check, min);

        var folded = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 6, 0, 0) };
        int reminders = CamWarnings.Count(_warnings, CamWarningLevel.Reminder), done = _warnings.Count(w => w.Level == CamWarningLevel.Ok && w.Question is null);
        if (reminders > 0)
        {
            folded.Children.Add(FoldButton(CamWarnings.ReminderCount(reminders), _validarReminders, CamColors.MutedBrush, () => _validarReminders = !_validarReminders));
        }

        if (done > 0)
        {
            Button ok = FoldButton(done == 1 ? "1 outro conferido ✓" : $"{done} outros conferidos ✓", _validarDone, UiKit.Status("ok").Fg, () => _validarDone = !_validarDone);
            Grid.SetColumn(ok, 1);
            folded.Children.Add(ok);
        }

        PropsPanel.Children.Add(folded);
        if (_validarReminders)
        {
            AddCheckRows("LEMBRETES", CamWarningLevel.Reminder, min);
        }

        if (_validarDone)
        {
            AddCheckRows("OUTROS CONFERIDOS", CamWarningLevel.Ok, min);
        }

        var close = new Button { Content = "Fechar", HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 6, 0, 0) };
        close.Click += (_, _) =>
        {
            _validarOpen = false;
            BuildProps();
        };
        PropsPanel.Children.Add(close);
    }

    private Button FoldButton(string text, bool open, IBrush color, Action toggle)
    {
        var button = new Button
        {
            Content = new TextBlock { Text = (open ? "▾ " : "▸ ") + text, FontSize = 12, Foreground = color }, Padding = new Thickness(0, 2), MinHeight = 0,
            Background = Brushes.Transparent, BorderThickness = new Thickness(0), HorizontalAlignment = HorizontalAlignment.Left,
        };
        button.Click += (_, _) =>
        {
            toggle();
            BuildProps();
        };
        return button;
    }

    private void AddCheckTitle(string text, string kind) => PropsPanel.Children.Add(new TextBlock
    {
        Text = text, FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = kind == "neutral" ? CamColors.MutedBrush : UiKit.Status(kind).Fg, Margin = new Thickness(0, 6, 0, 0),
    });

    /// <summary>As linhas de uma classe; sem nenhuma, nem o título aparece.</summary>
    private void AddCheckRows(string? title, CamWarningLevel level, TextBox min)
    {
        CamWarning[] rows = [.. _warnings.Where(w => w.Level == level && !(level == CamWarningLevel.Ok && w.Question is not null))];
        (string mark, string kind) = level switch
        {
            CamWarningLevel.Missing or CamWarningLevel.Grave => ("✕", "bad"),
            CamWarningLevel.Check => ("!", "pending"),
            CamWarningLevel.Ok => ("✓", "ok"),
            _ => ("i", "neutral"),
        };
        if (title is not null && rows.Length > 0)
        {
            AddCheckTitle(title, kind);
        }

        foreach (CamWarning w in rows)
        {
            var text = new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap };
            if (w.Operations.Count > 0 || w.Place != "Trabalho")
            {
                text.Inlines!.Add(new Run(w.Tag) { FontWeight = FontWeight.Bold });
                text.Inlines.Add(new Run(" · " + w.Text));
            }
            else
            {
                text.Text = w.Text;
            }

            ToolTip.SetTip(text, w.Detail);
            var body = new StackPanel { Spacing = 2, Children = { text } };
            (string Text, Action Go)? link = level is CamWarningLevel.Ok ? null
                : LeftoverOf(w) is { } region ? ("Ver no 3D", () => ShowLeftover(region, end: true))
                : level == CamWarningLevel.Reminder ? null
                : w.Target == CamJobValidation.LeftoverMinTarget ? ("Ir ao campo", () => min.Focus(NavigationMethod.Tab))
                : Go(w) is { } go ? (w.Target == "op" && level != CamWarningLevel.Missing ? "Ir à operação" : "Ir ao campo", go) : null;
            if (link is { } l)
            {
                var button = new Button { Content = l.Text, FontSize = 11, Padding = new Thickness(6, 1), HorizontalAlignment = HorizontalAlignment.Left };
                button.Click += (_, _) => l.Go();
                Control links = button;
                if (w.Point is { } point)
                {
                    var show = new Button { Content = "Ver no 3D", FontSize = 11, Padding = new Thickness(6, 1) };
                    show.Click += (_, _) => ShowPoint(point);
                    links = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { button, show } };
                }

                body.Children.Add(links);
            }

            // CAM-RESTO3D-01: a sobra de uma operação 3D leva ao painel das fresas
            if (LeftoverOf(w) is { } left && CamRest3D.Applies(_job.Operations[left.Operation]))
            {
                var rest = new Button { Content = RestButton, FontSize = 11, Padding = new Thickness(6, 1) };
                rest.Click += (_, _) => OpenRest(left.Operation);
                var both = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
                Control[] links = [.. body.Children.OfType<Button>()];
                body.Children.RemoveAll(links);
                both.Children.AddRange([.. links, rest]);
                body.Children.Add(both);
            }

            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("22,*"), Margin = new Thickness(0, 3, 0, 0) };
            row.Children.Add(new TextBlock { Text = mark, FontWeight = FontWeight.Bold, FontSize = 13, Foreground = UiKit.Status(kind).Fg, VerticalAlignment = VerticalAlignment.Top });
            Grid.SetColumn(body, 1);
            row.Children.Add(body);
            PropsPanel.Children.Add(row);
        }
    }

    /// <summary>CONFERIDOR-01: uma linha por pergunta, com ✓, o que tem problema ou o motivo de não ter conferido. O detalhe fica nas outras classes.</summary>
    private void AddPathRows()
    {
        IReadOnlyList<PathRow> rows = PathRows.Of(_warnings);
        if (rows.Count == 0)
        {
            return;
        }

        PropsPanel.Children.Add(new TextBlock { Text = "CONFERÊNCIA DO PERCURSO", FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = CamColors.SelectBrush, Margin = new Thickness(0, 6, 0, 0) });
        foreach (PathRow r in rows)
        {
            (string mark, IBrush color) = r.Level switch
            {
                CamWarningLevel.Ok => ("✓", UiKit.Status("ok").Fg),
                CamWarningLevel.Grave => ("✕", UiKit.Status("bad").Fg),
                CamWarningLevel.Check => ("!", UiKit.Status("pending").Fg),
                _ => ("–", CamColors.MutedBrush),
            };
            bool blind = r.Level == CamWarningLevel.NotChecked;
            var body = new StackPanel { Spacing = 1, Children = { new TextBlock { Text = r.Text, FontSize = 12, TextWrapping = TextWrapping.Wrap, Foreground = blind ? CamColors.MutedBrush : CamColors.TextBrush } } };
            if (r.Note is { } note)
            {
                body.Children.Add(new TextBlock { Text = note, FontSize = 11, TextWrapping = TextWrapping.Wrap, Foreground = CamColors.MutedBrush });
            }

            if (r.Target == CamWarnings.CabinetTarget && OpenBank is { } open)
            {
                var button = new Button { Content = "Ir ao armário", FontSize = 11, Padding = new Thickness(6, 1), HorizontalAlignment = HorizontalAlignment.Left };
                button.Click += (_, _) => open();
                body.Children.Add(button);
            }

            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("22,*"), Margin = new Thickness(0, 2, 0, 0) };
            row.Children.Add(new TextBlock { Text = mark, FontWeight = FontWeight.Bold, FontSize = 13, Foreground = color, VerticalAlignment = VerticalAlignment.Top });
            Grid.SetColumn(body, 1);
            row.Children.Add(body);
            PropsPanel.Children.Add(row);
        }
    }

    /// <summary>Abre o armário (aba Ferramentas do CAM).</summary>
    public Action? OpenBank { get; set; }

    /// <summary>Leva a câmera do 3D ao ponto achado pelo conferidor (coordenadas do programa).</summary>
    private void ShowPoint(Point3 point)
    {
        View3DButton.IsChecked = true;
        Point3 zero = CamJobZero.Position(_job) ?? default;
        const double half = 12; // dá para ver onde fica na peça
        double x = point.X + zero.X, y = point.Y + zero.Y, z = point.Z + zero.Z;
        Scene3D.LookAt(new Bounds3(new Point3(x - half, y - half, z - (half / 2)), new Point3(x + half, y + half, z + (half / 2))));
    }

    /// <summary>CAM-FOLHA-01: só com o programa gerável; os tempos saem do mesmo programa da tela.</summary>
    private async Task OpenSetupSheet()
    {
        if (!_build.Ok || _build.Program.Length == 0)
        {
            Errors.Text = "• Folha de setup: complete o trabalho primeiro (ela só sai quando o programa pode ser gerado).";
            return;
        }

        string program = _build.Program;
        var ops = _build.Items.Where(x => !x.Skipped && x.Result?.Operation is not null).Select(x => (x.Index, x.Result!.Operation!.Name)).ToList();
        bool siemens = _job.Dialect == CamDialect.Siemens;
        Errors.Text = "• Montando a folha de setup…";
        Dictionary<int, TimeSpan?> times = await Task.Run(() => CamOpTimes.Estimate(program, ops, siemens, false));
        await _checksTask; // a folha não sai com a conferência pela metade
        // CAM-AVISOS-01: a mesma lista da tela, sem os lembretes (só explicam o programa)
        List<LatheCheckItem> lines = [.. CamJobValidation.Lines(_warnings.Where(w => w.Level != CamWarningLevel.Reminder))];
        if (Released())
        {
            lines.Insert(0, new LatheCheckItem(LatheCheckState.Error, _release!.SheetNote + ". Quem liberou marcou que conferiu.")); // CONFERIDOR-01
        }

        Errors.Text = "• " + CamSheetFile.Open(CamSetupSheet.Mill(SheetJob(), ActiveBank, MachineSource?.Invoke(), times, lines, DateTime.Now), _job.Name);
    }

    /// <summary>
    /// Aonde a linha leva: um lugar só para o Validar, a árvore e a barra de baixo. Fecha o Validar e monta de novo as propriedades, senão
    /// com a operação já escolhida na árvore nada acontecia.
    /// </summary>
    private Action? Go(CamWarning item)
    {
        if (GoNow(item) is not { } go)
        {
            return null;
        }

        return () =>
        {
            // o campo da própria operação que está no painel não precisa de pergunta
            bool here = item.Operation is { } op && op == PendingOp;
            if (here || !AskFirst(go))
            {
                go();
            }
        };
    }

    private Action? GoNow(CamWarning item) => item.Target switch
    {
        "part" => () => ShowInTree(t => t.Kind == "part"), // lá dá para desenhar uma forma; o "Abrir DXF…" fica logo acima da árvore
        "stock" => () => GoToCard("part", PrepStock),
        "zero" => () => GoToCard("zero", PrepOrigin),
        "program" => () => GoToCard("fixture", PrepFixture),
        "fixation" => () =>
        {
            GoToCard("fixture", PrepFixture);
            _prepFixtureKind?.Focus(NavigationMethod.Tab);
        },
        "newOp" => () =>
        {
            _validarOpen = false;
            SetTab(1);
            BuildProps();
            _paletteButtons.FirstOrDefault(b => b.Button.IsEnabled && b.Item.Kind is not null).Button?.Focus(NavigationMethod.Tab);
        },
        "place" => () => ShowInTree(t => t.Kind == "fixture"),
        { } other when other.StartsWith(OpenTarget, StringComparison.Ordinal) => () => OpenFixture(int.Parse(other[OpenTarget.Length..], System.Globalization.CultureInfo.InvariantCulture)),
        { } target when item.Operation is { } op && op < _job.Operations.Count => () =>
        {
            ShowInTree(t => t.Kind == "op" && t.Index == op);
            switch (target)
            {
                case CamWarnings.ToolTarget: FocusTool(); break;
                case CamWarnings.StepTarget: FocusNamed("Passe em Z", "Passe em profundidade"); break;
                case CamWarnings.SpindleTarget: FocusNamed("Rotação"); break;
                default: FocusMissingField(op); break;
            }
        },
        _ => null,
    };

    /// <summary>Põe o cursor no primeiro destes campos que a operação tem.</summary>
    private void FocusNamed(params string[] fields)
    {
        if (fields.FirstOrDefault(FieldControls.ContainsKey) is { } name)
        {
            FocusField(FieldControls[name].Tab, FieldControls[name].Box);
        }
    }

    private void ShowInTree(Func<TreeTag, bool> match)
    {
        CloseRest();
        _validarOpen = false;
        _holePanelOpen = false;
        SetTab(1);
        GoToTree(match);
        BuildProps();
    }

    private void GoToCard(string treeKind, Control card)
    {
        CloseRest();
        _validarOpen = false;
        _holePanelOpen = false;
        GoToTree(t => t.Kind == treeKind);
        BuildProps();
        SetTab(0);
        card.BringIntoView();
    }
}
