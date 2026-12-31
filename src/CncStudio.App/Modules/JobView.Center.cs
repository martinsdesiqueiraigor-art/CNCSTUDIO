using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using CncStudio.Core.Cam;
using CncStudio.Core.Geometry;

namespace CncStudio.App.Modules;

/// <summary>Cartão "Lado 1" (lote B2): onde se zera e o centro do giro do trabalho. O perfil só sugere; nada é confirmado sozinho.</summary>
public partial class JobView
{
    /// <summary>O trabalho gira a peça num eixo só, ou o zero já está na linha de giro.</summary>
    private bool TurnsPart => !CamRotaryCenter.Tilted(_job) && (_job.SideZeros || _job.Zero?.Center is not null || CamRotaryCenter.Axes(_job).Count > 0);

    /// <summary>Eixo do zero na linha de giro: o das operações; sem elas, o da mesa no perfil.</summary>
    private string? CenterAxis()
    {
        IReadOnlyList<string> used = CamRotaryCenter.Axes(_job);
        return _job.Zero?.Center?.Axis ?? (used.Count == 1 ? used[0]
            : used.Count > 1 ? null : MachineSource?.Invoke()?.Axes.FirstOrDefault(a => a.Letter is "A" or "B" && a.Carrier == RotaryCarrier.Table)?.Letter);
    }

    /// <summary>"Na peça" ou "No centro do giro". Só aparece quando há eixo para girar.</summary>
    private void ZeroPlace()
    {
        CenterZero? center = _job.Zero?.Center;
        string? axis = CenterAxis();
        if (CamRotaryCenter.Tilted(_job) || (axis is null && !TurnsPart))
        {
            return;
        }

        PropsPanel.Children.Add(Caps("ONDE VOCÊ ZERA"));
        PropsPanel.Children.Add(Choices(
            Choice("Na peça", center is null, () =>
            {
                if (center is not null)
                {
                    SetZero(new JobZero(null, null));
                }
            }, "O zero é na peça pronta."),
            Choice("No centro do giro", center is not null, axis is null ? null : () =>
            {
                if (center is null)
                {
                    SetZero(JobZero.AtCenter(new CenterZero(axis)));
                }
            }, axis is null ? "O trabalho gira em A e em B: o zero só pode ficar na linha de um eixo." : $"{CamRotaryCenter.HorizontalName(axis)}0 e Z0 na linha de giro do eixo {axis}.")));
    }

    /// <summary>Zero na linha de giro: ponta do X0, lado da placa e, sem barra, onde a linha passa na peça.</summary>
    private void CenterZeroPicker(CenterZero c)
    {
        string along = CamRotaryCenter.AlongName(c.Axis);
        PropsPanel.Children.Add(Caps($"{along}0 NA PONTA DA PEÇA PRONTA"));
        string Side(ZeroEnd end) => $"Ponta {CamRotaryCenter.EndName(c.Axis, end)}" + (c.Chuck is { } chuck ? chuck == end ? " · lado da placa" : " · lado livre" : "");
        PropsPanel.Children.Add(Choices(
            Choice(Side(ZeroEnd.Low), c.End == ZeroEnd.Low, () => SetZero(JobZero.AtCenter(c with { End = ZeroEnd.Low }))),
            Choice(Side(ZeroEnd.High), c.End == ZeroEnd.High, () => SetZero(JobZero.AtCenter(c with { End = ZeroEnd.High })))));
        PropsPanel.Children.Add(Caps("LADO DA PLACA"));
        string Cap(ZeroEnd end) => char.ToUpperInvariant(CamRotaryCenter.EndName(c.Axis, end)[0]) + CamRotaryCenter.EndName(c.Axis, end)[1..];
        PropsPanel.Children.Add(Choices(
            Choice(Cap(ZeroEnd.Low), c.Chuck == ZeroEnd.Low, () => SetZero(JobZero.AtCenter(c with { Chuck = ZeroEnd.Low }))),
            Choice(Cap(ZeroEnd.High), c.Chuck == ZeroEnd.High, () => SetZero(JobZero.AtCenter(c with { Chuck = ZeroEnd.High })))));
        if (c.Chuck is null)
        {
            PropsPanel.Children.Add(Note("Lado da placa: não informado. Escolha acima; não muda o programa."));
        }

        if (CamRotaryCenter.FromBar(_job, c.Axis))
        {
            PropsPanel.Children.Add(Note($"{CamRotaryCenter.HorizontalName(c.Axis)}0 e Z0 na linha de giro: o eixo do bruto redondo."));
            return;
        }

        string h = CamRotaryCenter.HorizontalName(c.Axis);
        PropsPanel.Children.Add(Caps("ONDE A LINHA DE GIRO PASSA NA PEÇA"));
        PropsPanel.Children.Add(Note($"{h}: do desenho. Z: a partir do topo da peça pronta (para baixo é negativo)."));
        PairFields(h, c.Horizontal, c.Z, c.Confirmed, (a, b, ok) => _job.Zero = JobZero.AtCenter(c with { Horizontal = a, Z = b, Confirmed = ok && a is not null && b is not null }), null);
    }

    /// <summary>Centro do giro de cada eixo do trabalho: campos, estado, sugestão do perfil, vista pela ponta e a conta da quina.</summary>
    private void CenterSection()
    {
        MachineProfile? machine = MachineSource?.Invoke();
        IReadOnlyList<string> axes = _job.Zero?.Center is { } z ? [z.Axis] : CamRotaryCenter.Axes(_job);
        foreach (string axis in axes)
        {
            RotaryCenterState s = CamRotaryCenter.State(_job, axis, machine);
            string h = CamRotaryCenter.HorizontalName(axis);
            PropsPanel.Children.Add(Caps($"CENTRO DO GIRO · EIXO {axis}"));
            PropsPanel.Children.Add(Note(CamRotaryCenter.MeasuredFrom));
            if (_job.Zero?.Center is null)
            {
                if (CamJobZero.Position(_job) is null)
                {
                    PropsPanel.Children.Add(UiKit.StatusNote("Escolha o zero primeiro: o centro é medido a partir dele.", "pending"));
                    continue;
                }

                if (s.FromProfile)
                {
                    PropsPanel.Children.Add(UiKit.StatusNote("Trabalho antigo, com o centro do perfil da máquina. Gera como antes, mas o centro está não conferido.", "pending"));
                }
                else if (s.Moved && s.Filled)
                {
                    PropsPanel.Children.Add(UiKit.StatusNote($"O zero mudou. Conta com o novo zero: {CamRotaryCenter.Text(s)}. Confirme de novo; até lá as operações com giro não geram.", "pending"));
                }

                PairFields(h, s.Horizontal, s.Z, s.Confirmed, (a, b, ok) => CamRotaryCenter.Set(_job, axis, a, b, ok), s.FromProfile ? "É isso mesmo, confirmar" : null);
                if (!s.Filled)
                {
                    if (CamRotaryCenter.Suggestion(machine, axis) is { } hint)
                    {
                        PropsPanel.Children.Add(Note($"O perfil sugere {h}{Fmt(hint.Horizontal)} Z{Fmt(hint.Z)}. Só vale se você zera no mesmo lugar."));
                        PropsPanel.Children.Add(Choices(Choice("Usar e confirmar", false, () =>
                        {
                            CamRotaryCenter.Set(_job, axis, hint.Horizontal, hint.Z, confirmed: true);
                            Refresh(keep: true);
                        })));
                    }

                    PropsPanel.Children.Add(UiKit.StatusNote("Sem o centro, as operações com giro não geram. Salvar continua livre.", "pending"));
                    PropsPanel.Children.Add(Note($"{h}: do zero até a linha de giro, de lado. Z: do zero até a linha de giro, na altura."));
                }
            }

            var live = new StackPanel { Spacing = 4 };
            void Draw()
            {
                live.Children.Clear();
                live.Children.Add(Note(RotaryEndView.Caption(axis, machine?.AxisOf(axis)?.Reversed)));
                live.Children.Add(new Border
                {
                    BorderBrush = CamColors.BorderStrongBrush, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Background = Brush.Parse(CamColors.Input),
                    Child = new RotaryEndView(_job, axis, machine),
                });
                live.Children.Add(Boxed(CamRotaryCenter.ReachText(_job, axis, machine)));
            }

            Draw();
            PropsPanel.Children.Add(live);
            _centerViews.RemoveAll(v => TopLevel.GetTopLevel(v.Panel) is null); // cartões já trocados
            _centerViews.Add((live, Draw));
        }

        PropsPanel.Children.Add(Note("Antes de cada giro o Z vai ao limite da máquina. Placa, castanhas e contraponto: não conferidos."));
    }

    /// <summary>Vistas pela ponta na tela: o campo digitado refaz a vista e a conta sem refazer o cartão (não perde o foco).</summary>
    private readonly List<(StackPanel Panel, Action Draw)> _centerViews = [];

    private static Border Boxed(string text) => new()
    {
        BorderBrush = CamColors.BorderStrongBrush, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(10, 6),
        Child = new TextBlock { Text = text, FontSize = 12, TextWrapping = TextWrapping.Wrap },
    };

    /// <summary>
    /// Os dois campos do centro, o estado e o botão de confirmar. Digitar guarda o valor sem confirmar; só o botão confirma. Vazio ou
    /// inválido fica tracejado e não confirma.
    /// </summary>
    private void PairFields(string name, double? first, double? second, bool confirmed, Action<double?, double?, bool> set, string? confirmText)
    {
        TextBox Box(double? v) => new() { Text = v is { } d ? Fmt(d) : "", Width = 62, MinHeight = 26, Padding = new Thickness(6, 3), Watermark = "digite", FontSize = 12 };
        TextBox a = Box(first), b = Box(second);
        (Grid fa, Action<string?> ma) = CamShell.DashedField(a);
        (Grid fb, Action<string?> mb) = CamShell.DashedField(b);
        TextBlock Label(string t) => new() { Text = t, FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
        var state = new TextBlock { FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { Label(name), fa, Label("Z"), fb, state } };
        Button confirm = Choice("", false, () =>
        {
            if (CamJobStock.ParseTyped(a.Text) is { } x && CamJobStock.ParseTyped(b.Text) is { } y)
            {
                set(x, y, true);
                Refresh(keep: true);
            }
        });
        confirm.Background = Accent;
        confirm.Foreground = Brushes.Black;
        (double? X, double? Y, bool Ok) saved = (first, second, confirmed);
        void Mark()
        {
            double? x = CamJobStock.ParseTyped(a.Text), y = CamJobStock.ParseTyped(b.Text);
            ma(x is null ? $"Falta {name}: digite um número." : null);
            mb(y is null ? "Falta Z: digite um número." : null);
            bool ok = saved.Ok && x == saved.X && y == saved.Y, full = x is not null && y is not null;
            state.Text = ok ? "✓ confirmado" : full ? confirmText is not null && x == first && y == second ? "não conferido" : "a confirmar" : "falta";
            state.Foreground = UiKit.Status(ok ? "ok" : "pending").Fg;
            confirm.IsVisible = full && !ok;
            confirm.Content = full && confirmText is not null && x == first && y == second ? confirmText : full ? $"Confirmar {name}{Fmt(x!.Value)} Z{Fmt(y!.Value)}" : "";
        }

        void Commit()
        {
            double? x = CamJobStock.ParseTyped(a.Text), y = CamJobStock.ParseTyped(b.Text);
            if (x != saved.X || y != saved.Y)
            {
                saved = (x, y, false);
                set(x, y, false);
                AfterPrepEdit();
            }
        }

        foreach (TextBox box in new[] { a, b })
        {
            box.TextChanged += (_, _) => Mark();
            box.LostFocus += (_, _) => Commit();
            box.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    Commit();
                }
            };
        }

        Mark();
        PropsPanel.Children.Add(row);
        PropsPanel.Children.Add(Choices(confirm));
        if (confirmText is not null)
        {
            PropsPanel.Children.Add(Note("Para corrigir, digite outro valor. Zero confirmado é um valor válido."));
        }
    }

    /// <summary>Linha de giro, seta do sentido positivo e rótulo no 3D, no referencial do desenho. A seta sai do mesmo giro da simulação.</summary>
    private void ShowRotaryAxis()
    {
        var lines = new List<IReadOnlyList<Point3>>();
        var labels = new List<(Point3 At, string Text)>();
        if (TurnsPart && CamJobZero.Position(_job) is { } zero)
        {
            MachineProfile? machine = MachineSource?.Invoke();
            StockSolid? stock = CamJobStock.Check(_job).Solid;
            (double X, double Y, double Width, double Length)? part = CamJobInfo.PartBox(_job);
            foreach (string axis in _job.Zero?.Center is { } c ? [c.Axis] : CamRotaryCenter.Axes(_job))
            {
                RotaryCenterState s = CamRotaryCenter.State(_job, axis, machine);
                bool onB = axis == "B";
                (double from, double to)? span = stock is not null ? (onB ? (stock.MinY, stock.MaxY) : (stock.MinX, stock.MaxX))
                    : part is { } p ? (onB ? (p.Y, p.Y + p.Length) : (p.X, p.X + p.Width)) : null;
                if (!s.Filled || span is not { } range)
                {
                    continue;
                }

                double h = s.Horizontal!.Value + (onB ? zero.X : zero.Y), z = s.Z!.Value + zero.Z, size = Math.Max(10, range.to - range.from), extra = size * 0.35;
                Point3 On(double t) => onB ? new Point3(h, t, z) : new Point3(t, h, z);
                double at = range.from - extra, end = range.to + extra, dash = (end - at) / 24;
                for (int i = 0; i < 24; i++)
                {
                    lines.Add([On(at + (i * dash)), On(at + ((i + (i % 2 == 0 ? 0.75 : 0.15)) * dash))]); // traço e ponto
                }

                labels.Add((On(end), $"Eixo {axis} · centro {CamRotaryCenter.Text(s)}"));
                if (machine?.AxisOf(axis) is { Carrier: RotaryCarrier.Table } config)
                {
                    lines.AddRange(CamRotaryCenter.TurnArrow(axis, config.Reversed, On(range.from - (extra * 0.6)), size * 0.16));
                }
            }
        }

        FixtureLabels(labels);
        Scene3D.SetRotaryAxis(lines, labels, SideLines(labels));
    }
}
