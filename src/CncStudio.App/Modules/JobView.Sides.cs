using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using CncStudio.Core.Cam;
using CncStudio.Core.Geometry;

namespace CncStudio.App.Modules;

/// <summary>CAM-ZEROS-01: um G5x por lado no 4º eixo. Escolha do modo, lados na árvore, cartão do lado e a face no 3D.</summary>
public partial class JobView
{
    /// <summary>Valor de cada zero quando o lado ficou pronto. Se a conta mudar depois, a tela avisa para trocar na máquina.</summary>
    private readonly Dictionary<(JobSide Side, int? Main), Point3> _sideNoted = [];

    private void Sides(IReadOnlyList<JobSide> sides, int? open = null)
    {
        _job.Sides = sides;
        Refresh(keep: true);
        if (open is { } index)
        {
            Rows.SelectedItem = Rows.Items.FirstOrDefault(x => x.Tag is TreeTag { Kind: "side" } t && t.Index == index);
        }
    }

    private void AddSide(string axis, double? angle = null)
    {
        if (CamJobSides.CanAdd(_job))
        {
            Sides([.. _job.Sides, new JobSide(axis, Angle: angle)], _job.Sides.Count + 1);
        }
    }

    // ---------------------------------------------------------------- árvore

    private void AddSideNodes(TreeViewItem setup)
    {
        if (!_job.SideZeros)
        {
            return;
        }

        IReadOnlyList<string> problems = CamJobSides.Problems(_job);
        for (int i = 1; i <= _job.Sides.Count; i++)
        {
            string[] own = [.. problems.Where(p => p.StartsWith($"Lado {i + 1}: ", StringComparison.Ordinal))];
            TreeViewItem node = UiKit.StateItem(CamTree.InfoRow("zero", CamJobSides.Title(_job, i), "", own.Length > 0 ? string.Join(" · ", own) : null), new TreeTag("side", i));
            node.Items.Add(UiKit.StateItem(CamTree.InfoRow("zero", "Zero:", CamJobSides.ZeroText(_job.Sides[i - 1])), new TreeTag("side", i)));
            setup.Items.Add(node);
        }

        bool room = CamJobSides.CanAdd(_job);
        string? axis = SideAxis();
        var add = new Button
        {
            Content = "+ Lado", FontSize = 12, MinHeight = 0, Padding = new Thickness(6, 1), Background = Brushes.Transparent, BorderThickness = new Thickness(0),
            Foreground = CamColors.AccentTextBrush, IsEnabled = room && axis is not null,
        };
        ToolTip.SetTip(add, room ? "Novo lado, com o G5x e o giro vazios." : LimitText());
        ToolTip.SetShowOnDisabled(add, true);
        add.Click += (_, _) => AddSide(axis!);
        setup.Items.Add(UiKit.StateItem(add, new TreeTag("addside", 0)));
    }

    /// <summary>Eixo de um lado novo: o do trabalho; sem ele, o da mesa no perfil.</summary>
    private string? SideAxis() => CamRotaryCenter.Axes(_job) is [var first, ..] ? first : CenterAxis();

    private string LimitText()
    {
        IReadOnlyList<int> codes = CamJobProgram.WorkOffsets(_job.Dialect);
        return $"Limite: {codes.Count} lados no {(_job.Dialect == CamDialect.Siemens ? "Siemens" : "Fanuc")} ({CamJobProgram.WorkOffsetRange(_job.Dialect)}).";
    }

    /// <summary>Título do lado acima das operações dele, na ordem do programa. Só mostra.</summary>
    private TreeViewItem SideHeader(int side) => new()
    {
        Header = new TextBlock
        {
            Text = side < 0 ? "SEM LADO" : CamJobSides.Title(_job, side).ToUpper(CultureInfo.CurrentCulture), FontSize = 10.5, Margin = new Thickness(0, 4, 0, 0),
            Foreground = side < 0 ? UiKit.Status("bad").Fg : side == CamJobSides.First ? CamColors.MutedBrush : CamColors.AccentTextBrush,
        },
        Tag = new TreeTag("sidehead", side), IsHitTestVisible = false, Focusable = false,
    };

    // ---------------------------------------------------------------- cartões

    /// <summary>"Um zero só" ou "Um G5x por lado", a tabela dos zeros e o que falta. No alto do cartão Lado 1.</summary>
    private void SideMode()
    {
        if (!TurnsPart)
        {
            return;
        }

        PropsPanel.Children.Add(Caps("ZEROS"));
        PropsPanel.Children.Add(Choices(
            Choice("Um zero só", !_job.SideZeros, () =>
            {
                _job.SideZeros = false;
                Refresh(keep: true);
            }, "Os outros lados saem calculados. Os lados criados ficam guardados."),
            Choice("Um G5x por lado", _job.SideZeros, () =>
            {
                CamJobSides.Enable(_job, MachineSource?.Invoke());
                Refresh(keep: true);
            }, "Cada lado tem o seu zero, com Z0 na face.")));
        if (_job.Zero?.Center is not null)
        {
            PropsPanel.Children.Add(Note("Com o zero no centro do giro, um zero só serve para qualquer ângulo."));
        }

        if (!_job.SideZeros)
        {
            return;
        }

        foreach ((string axis, double angle) in CamJobSides.Missing(_job))
        {
            PropsPanel.Children.Add(UiKit.StatusNote($"Trava: operação em {axis}{Fmt(angle)} sem lado com esse giro.", "bad"));
            PropsPanel.Children.Add(Choices(Choice("Criar lado", false, CamJobSides.CanAdd(_job) ? () => AddSide(axis, angle) : null, CamJobSides.CanAdd(_job) ? null : LimitText())));
        }

        ChangedNotes();
        if (_job.Sides.Count > 0)
        {
            var live = new StackPanel();
            void Draw()
            {
                live.Children.Clear();
                live.Children.Add(SideTable());
            }

            Draw();
            PropsPanel.Children.Add(live);
            _centerViews.Add((live, Draw)); // o centro digitado refaz a tabela sem refazer o cartão
            PropsPanel.Children.Add(Note($"Valores para somar ao {CamJobInfo.WorkOffsetName(_job)}. O valor do eixo rotativo é o mesmo em todos. O programa não grava zeros na máquina: quem digita é o operador."));
        }
    }

    /// <summary>Centro digitado ou recalculado que a pessoa ainda não confirmou: o valor dos lados não vale.</summary>
    private bool CenterPending(string axis) => CamRotaryCenter.State(_job, axis, MachineSource?.Invoke()) is { Filled: true, Confirmed: false, FromProfile: false };

    private Grid SideTable()
    {
        var table = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*,*,*"), Margin = new Thickness(0, 4, 0, 0) };
        void Row(int row, IBrush brush, params string[] cells)
        {
            table.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            for (int c = 0; c < cells.Length; c++)
            {
                var text = new TextBlock { Text = cells[c], FontSize = 12, Foreground = brush, Margin = new Thickness(0, 2, 14, 2), HorizontalAlignment = c > 1 ? HorizontalAlignment.Right : HorizontalAlignment.Left };
                Grid.SetRow(text, row);
                Grid.SetColumn(text, c);
                table.Children.Add(text);
            }
        }

        static string Plus(double v) => v > 0 ? "+" + Fmt(v) : Fmt(v);
        Row(0, CamColors.MutedBrush, "Zero", "Lado", "X", "Y", "Z");
        Row(1, CamColors.TextBrush, CamJobInfo.WorkOffsetName(_job), _job.Sides[0].Axis + "0", "0", "0", "0");
        for (int i = 1; i <= _job.Sides.Count; i++)
        {
            JobSide s = _job.Sides[i - 1];
            string code = s.WorkOffset is { } g ? "G" + g.ToString(CultureInfo.InvariantCulture) : "falta", turn = s.Angle is { } a ? s.Axis + Fmt(a) : "falta";
            Point3? d = CenterPending(s.Axis) ? null : CamJobSides.Shift(_job, i);
            Row(i + 1, CamColors.TextBrush, code, turn, d is { } x ? Plus(x.X) : "–", d is { } y ? Plus(y.Y) : "–", d is { } z ? Plus(z.Z) : "–");
        }

        return table;
    }

    /// <summary>Um zero que já estava pronto mudou de valor: avisa o de antes e o de agora até a pessoa dizer que trocou.</summary>
    private void ChangedNotes()
    {
        if (CamJobZero.Problems(_job).Count > 0)
        {
            return; // com algo por confirmar a conta ainda não vale
        }

        for (int i = 1; i <= _job.Sides.Count; i++)
        {
            if (CamJobSides.Shift(_job, i) is not { } now)
            {
                continue;
            }

            (JobSide, int?) key = (_job.Sides[i - 1], _job.WorkOffset);
            if (!_sideNoted.TryGetValue(key, out Point3 before))
            {
                _sideNoted[key] = now;
            }
            else if (before != now)
            {
                string from = "", to = "";
                foreach ((string letter, double a, double b) in new[] { ("X", before.X, now.X), ("Y", before.Y, now.Y), ("Z", before.Z, now.Z) })
                {
                    if (a != b)
                    {
                        (from, to) = ($"{from} {letter}{Fmt(a)}", $"{to} {letter}{Fmt(b)}");
                    }
                }

                PropsPanel.Children.Add(UiKit.StatusNote($"O zero ou o centro do giro mudou: o G{_job.Sides[i - 1].WorkOffset} passou de{from} para{to}. Troque na máquina.", "pending"));
                PropsPanel.Children.Add(Choices(Choice("Entendi, vou trocar", false, () =>
                {
                    _sideNoted[key] = now;
                    BuildProps();
                })));
            }
        }
    }

    /// <summary>Cartão de um lado: G5x, giro, ponto do zero na face, valor na máquina e a vista pela ponta.</summary>
    private void SideProps(int index)
    {
        JobSide side = _job.Sides[index - 1];
        void Set(JobSide changed) => Sides([.. _job.Sides.Select((s, k) => k == index - 1 ? changed : s)]);

        int count = _job.Operations.Count(o => o.Enabled && CamJobSides.SideOf(_job, o) == index);
        var head = new DockPanel();
        var ops = new TextBlock { Text = count == 1 ? "1 operação" : $"{count} operações", FontSize = 11, Foreground = CamColors.MutedBrush, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(ops, Dock.Right);
        head.Children.Add(ops);
        head.Children.Add(new TextBlock { Text = $"Lado {index + 1}", FontSize = 18, FontWeight = FontWeight.Bold });
        PropsPanel.Children.Add(head);

        string name = $"Lado {index + 1}: ";
        string[] problems = [.. CamJobSides.Problems(_job).Where(p => p.StartsWith(name, StringComparison.Ordinal)).Select(p => p[name.Length..])];
        ChangedNotes();

        // G5x e giro, lado a lado
        IReadOnlyList<int> codes = CamJobProgram.WorkOffsets(_job.Dialect);
        var offset = new ComboBox { Width = 110, PlaceholderText = "escolha", FontSize = 12 };
        foreach (int code in codes)
        {
            offset.Items.Add(new ComboBoxItem { Content = "G" + code.ToString(CultureInfo.InvariantCulture) });
        }

        offset.SelectedIndex = side.WorkOffset is { } g ? codes.ToList().IndexOf(g) : -1;
        offset.SelectionChanged += (_, _) =>
        {
            if (offset.SelectedIndex >= 0 && codes[offset.SelectedIndex] != side.WorkOffset)
            {
                int picked = codes[offset.SelectedIndex];
                Avalonia.Threading.Dispatcher.UIThread.Post(() => Set(side with { WorkOffset = picked })); // não troca o cartão dentro do próprio evento
            }
        };
        (Grid offsetField, Action<string?> offsetMark) = CamShell.DashedField(offset);
        offsetMark(problems.FirstOrDefault(p => p.Contains("G5", StringComparison.Ordinal)));
        var turn = new TextBox { Text = side.Angle is { } a ? Fmt(a) : "", Watermark = "digite", Width = 90, MinHeight = 26, Padding = new Thickness(6, 3), FontSize = 12 };
        (Grid turnField, Action<string?> turnMark) = CamShell.DashedField(turn);
        turnMark(problems.FirstOrDefault(p => p.Contains("giro", StringComparison.Ordinal)));
        void Commit()
        {
            double? typed = CamJobStock.ParseTyped(turn.Text);
            if (typed != side.Angle)
            {
                Set(side with { Angle = typed });
            }
        }

        turn.LostFocus += (_, _) => Commit();
        turn.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                Commit();
            }
        };
        PropsPanel.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 18,
            Children = { new StackPanel { Children = { Caps("G5X"), offsetField } }, new StackPanel { Children = { Caps($"GIRO DO EIXO {side.Axis} (GRAUS)"), turnField } } },
        });
        if (side.WorkOffset is null && CamJobSides.NextFree(_job) is { } free)
        {
            PropsPanel.Children.Add(Choices(Choice($"Usar G{free}, o próximo livre", false, () => Set(side with { WorkOffset = free }))));
        }

        PropsPanel.Children.Add(Caps("ZERO DESTE LADO (VENDO A FACE DE FRENTE)"));
        (Grid pointField, Action<string?> pointMark) = CamShell.DashedField(PointGrid(side.Point, " da face", p => Set(side with { Point = p })));
        pointMark(side.Point is null ? "Falta o ponto do zero." : null);
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,12,*") };
        row.Children.Add(pointField);
        var right = new StackPanel { Children = { Choices(Choice("Z0 na face", true, null)), Note("Face da peça pronta, já virada para cima.") } };
        Grid.SetColumn(right, 2);
        row.Children.Add(right);
        PropsPanel.Children.Add(row);

        if (problems.Length > 0)
        {
            PropsPanel.Children.Add(UiKit.StatusNote($"Lado incompleto: {string.Join(" · ", problems)}. As operações dele não geram. Salvar continua livre.", "pending"));
        }

        string own = side.WorkOffset is { } w ? "G" + w.ToString(CultureInfo.InvariantCulture) : "G5x";
        PropsPanel.Children.Add(Caps($"VALOR DO {own.ToUpperInvariant()} NA MÁQUINA"));
        PropsPanel.Children.Add(Boxed(CenterPending(side.Axis) ? "Não calculado: falta confirmar o centro do giro, no Lado 1." : CamJobSides.ValueText(_job, index) is { } value
            ? $"Calculado: {value}, com o {side.Axis} igual ao do {CamJobInfo.WorkOffsetName(_job)}.\nDigite no controle, ou zere na própria face. O programa é o mesmo."
            : "Não calculado: falta " + (CamJobZero.Position(_job) is null ? "o zero do Lado 1." : !CamRotaryCenter.State(_job, side.Axis).Filled ? "o centro do giro, no Lado 1." : _job.PartHeight is null ? "a altura da peça."
                : side.Angle is null ? "o giro." : side.Point is null ? "o ponto do zero." : "uma operação com a distância da face inclinada.")));
        if (CamJobSides.Face(_job, index) is not null)
        {
            PropsPanel.Children.Add(new Border
            {
                BorderBrush = CamColors.BorderStrongBrush, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Background = Brush.Parse(CamColors.Input),
                Child = new SideEndView(_job, index),
            });
            PropsPanel.Children.Add(Note((side.Axis == "B" ? "Vista pela ponta da frente (Y−)." : "Vista pela ponta direita (X+).") + $" Tracejado: a peça em {side.Axis}0."));
        }

        PropsPanel.Children.Add(Note("Antes do giro o Z vai ao limite da máquina. Placa, castanhas e contraponto: não conferidos."));
        PropsPanel.Children.Add(Choices(Choice("Remover lado", false, () => Sides([.. _job.Sides.Where((_, k) => k != index - 1)]), "Tira só o lado. As operações ficam.")));
    }

    // ---------------------------------------------------------------- 3D

    /// <summary>A face do lado escolhido com as setas do zero dele, e o ponto do Lado 1, no referencial do desenho.</summary>
    private List<(IReadOnlyList<IReadOnlyList<Point3>>, uint)> SideLines(List<(Point3 At, string Text)> labels)
    {
        var list = new List<(IReadOnlyList<IReadOnlyList<Point3>>, uint)>();
        if (!_job.SideZeros || !TurnsPart || Rows.SelectedItem?.Tag is not TreeTag { Kind: "side" } tag || tag.Index > _job.Sides.Count || CamJobSides.Face(_job, tag.Index) is not { } f)
        {
            return list;
        }

        Point3 On(double x, double y, double z) => f.ToDrawing(new Point3(x, y, z));
        double lift = 0.05; // acima da face, para a linha não sumir na peça
        double top = f.Top + lift;
        list.Add(([[On(f.MinX, f.MinY, top), On(f.MaxX, f.MinY, top), On(f.MaxX, f.MaxY, top), On(f.MinX, f.MaxY, top), On(f.MinX, f.MinY, top)]], 0xF08A24));
        if (CamJobSides.Shift(_job, tag.Index) is { } o)
        {
            double size = Math.Max(6, Math.Min(f.MaxX - f.MinX, f.MaxY - f.MinY) * 0.35);
            Point3 from = On(o.X, o.Y, top);
            list.Add(([[from, On(o.X + size, o.Y, top)]], 0xFF4D4D));
            list.Add(([[from, On(o.X, o.Y + size, top)]], 0x3CC36B));
            list.Add(([[from, On(o.X, o.Y, top + size)]], 0x4D9BFF));
            labels.Add((On(o.X, o.Y, top + size), $"G{_job.Sides[tag.Index - 1].WorkOffset?.ToString(CultureInfo.InvariantCulture) ?? "5x"} · Lado {tag.Index + 1}"));
        }

        if (CamJobZero.Position(_job) is { } zero)
        {
            labels.Add((zero, $"{CamJobInfo.WorkOffsetName(_job)} · Lado 1"));
        }

        return list;
    }
}
