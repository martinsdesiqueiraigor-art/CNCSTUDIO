using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using CncStudio.App.Dialogs;
using CncStudio.App.Modules;
using CncStudio.Core.Geometry;
using CncStudio.Core.Execution;
using CncStudio.Core.Setup;
using CncStudio.Core.Simulation;

namespace CncStudio.App.Setup;

/// <summary>
/// SETUP-DESK-01 S2: passo 01 Bruto do Setup de Usinagem (campos à direita). Mesma regra do antigo <see cref="StockDialog"/>: com
/// comentário (BRUTO ...) no programa, "Do programa" (a simulação segue o comentário) ou "Outro bruto" (troca de propósito, com aviso);
/// sem comentário, "Automático" (pela trajetória) ou "Informado". Campo vazio não salva (nada suposto).
/// </summary>
public sealed class StockStep : StackPanel
{
    private static readonly SetupStockKind[] MillKinds = [SetupStockKind.Prism, SetupStockKind.Round, SetupStockKind.Tube, SetupStockKind.Hexagon];
    private static readonly SetupStockKind[] LatheKinds = [SetupStockKind.Round, SetupStockKind.Tube, SetupStockKind.Prism, SetupStockKind.Hexagon];

    private readonly MachineKind _machine;
    private readonly Bounds3 _cutting;
    private readonly SetupStock? _fromProgram;
    private readonly SetupStock _work;
    private readonly ComboBox _origin = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly UniformGrid _kinds = new() { Rows = 1 };
    private readonly ComboBox _axis = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly Control _axisRow;
    private readonly StackPanel _fields = new() { Spacing = 6 };
    private readonly StackPanel _position = new() { Spacing = 6 };
    private readonly Border _note;
    private readonly TextBlock _noteText = new() { TextWrapping = TextWrapping.Wrap, FontSize = 12.5 };
    private readonly Button _fit = new() { Content = "Ajustar à trajetória", HorizontalAlignment = HorizontalAlignment.Left };
    private readonly Dictionary<string, NumericUpDown> _inputs = [];
    private string _noteKind = "ok";
    private bool _edited;
    private bool _building;

    public StockStep(SetupStock? current, MachineKind machine, Bounds3 cutting, string programText, bool fromCam, string? camNote)
    {
        Spacing = 10;
        _machine = machine;
        _cutting = cutting;
        _fromProgram = ProgramStock.Read(programText, machine, cutting);

        bool followProgram = _fromProgram is not null && current is not { OverridesProgram: true };
        // "Do programa" com o mesmo bruto já no setup (o do CAM, com a posição exata): mostra o do setup
        bool keepCurrent = current is not null && (!followProgram || SetupBinding.SameShape(current, _fromProgram!));
        _work = (keepCurrent ? Dup(current!) : null) ?? (_fromProgram is { } fp ? Dup(fp) : null) ?? SetupBinding.FromStock(FitToPath());
        if (Lathe)
        {
            (_work.X, _work.Y, _work.Axis) = (0, 0, SetupAxis.Z);
        }

        Children.Add(Heading("01 · BRUTO"));
        CamRow(fromCam, camNote);

        _origin.ItemsSource = _fromProgram is not null
            ? new[] { "Do programa", "Outro bruto" }
            : new[] { "Automático (pela trajetória)", "Informado" };
        _origin.SelectedIndex = _fromProgram is not null ? (followProgram ? 0 : 1) : (current is null ? 0 : 1);
        Children.Add(Row("Origem do bruto", _origin, 170));

        _note = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(12), Child = _noteText };
        _note.ActualThemeVariantChanged += (_, _) => ApplyNoteColors(_noteKind);
        Children.Add(_note);

        Children.Add(new TextBlock { Text = "Tipo de bruto", Margin = new Thickness(0, 4, 0, 0) });
        string[] names = Lathe ? ["Redonda", "Tubo", "Quadrada", "Sextavada"] : ["Bloco", "Redondo", "Tubo", "Sextavado"];
        SetupStockKind[] kinds = Kinds;
        for (int i = 0; i < names.Length; i++)
        {
            SetupStockKind kind = kinds[i];
            var b = new ToggleButton { Content = names[i], HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, Padding = new Thickness(4, 6) };
            b.Classes.Add("seg");
            b.Click += (_, _) =>
            {
                if (_building)
                {
                    return;
                }

                _work.Kind = kind;
                if (_work.Kind is SetupStockKind.Prism or SetupStockKind.Hexagon || Lathe)
                {
                    _work.Axis = SetupAxis.Z;
                }

                Changed();
            };
            _kinds.Children.Add(b);
        }

        Children.Add(_kinds);

        _axis.ItemsSource = new[] { "Z (em pé)", "X (deitado)", "Y (deitado)" };
        _axisRow = Row("Eixo do cilindro", _axis, 170);
        Children.Add(_axisRow);
        Children.Add(_fields);

        // S3: a posição vira o passo 03 (o painel mostra PositionView na aba Posição)
        PositionView.Children.Add(Heading("03 · POSIÇÃO NO PROGRAMA"));
        PositionView.Children.Add(new TextBlock
        {
            Text = ZeroText(programText) + (Lathe
                ? " X0 é o centro da barra. Z da face do bruto: zero na face = 0; com sobra para facear, por exemplo 1."
                : " Onde o bruto fica em relação ao zero do programa."),
            TextWrapping = TextWrapping.Wrap, FontSize = 12.5, Opacity = 0.85,
        });
        PositionView.Children.Add(_position);
        PositionView.Children.Add(_fit);

        _origin.SelectionChanged += (_, _) =>
        {
            if (_building)
            {
                return;
            }

            if (_origin.SelectedIndex == 0 && _fromProgram is not null)
            {
                Copy(_fromProgram, _work);
            }

            Changed();
        };
        _axis.SelectionChanged += (_, _) =>
        {
            if (_building)
            {
                return;
            }

            SetupAxis next = _axis.SelectedIndex switch { 1 => SetupAxis.X, 2 => SetupAxis.Y, _ => SetupAxis.Z };
            // em pé ↔ deitado: o Z passa de base a centro (e volta) para o bruto não pular de lugar
            double r = _work.Diameter / 2;
            if (_work.Axis == SetupAxis.Z && next != SetupAxis.Z)
            {
                _work.Z += r;
            }
            else if (_work.Axis != SetupAxis.Z && next == SetupAxis.Z)
            {
                _work.Z -= r;
            }

            _work.Axis = next;
            Changed();
        };
        _fit.Click += (_, _) =>
        {
            Copy(SetupBinding.FromStock(FitToPath()), _work);
            _building = true;
            _origin.SelectedIndex = 1;
            _building = false;
            Changed();
            Hint = "Preenchido com os limites do corte + 2 mm: confira.";
            HintChanged?.Invoke();
        };

        Build();
        _edited = false;
    }

    /// <summary>Passo 03 Posição: zero lido do programa e os campos de posição do bruto (travados como as medidas).</summary>
    public StackPanel PositionView { get; } = new() { Spacing = 10 };

    /// <summary>Resumo da aba Posição: "X0 no eixo · face do bruto Z1", "canto X−62 Y−47 · topo Z2".</summary>
    public string PositionSummary
    {
        get
        {
            SetupStock s = _work;
            string N(double v) => SetupDrawing.Num(v);
            if (Locked && _fromProgram is null)
            {
                return "pela trajetória · topo em Z0";
            }

            return Lathe ? $"X0 no eixo · face do bruto Z{N(s.Top)}"
                : s.Kind == SetupStockKind.Prism ? $"canto X{N(s.X)} Y{N(s.Y)} · topo Z{N(s.Top)}"
                : s.IsLying ? $"X{N(s.X)} Y{N(s.Y)} · eixo em Z{N(s.Z)}"
                : $"centro X{N(s.X)} Y{N(s.Y)} · topo Z{N(s.Top)}";
        }
    }

    /// <summary>"Zero do programa: G54 (linha 5)." pelos G54–G59 do texto, fora dos comentários; sem nenhum, diz que vale o zero da máquina ativo.</summary>
    internal static string ZeroText(string programText)
    {
        var found = new List<(string Code, int Line)>();
        string[] lines = programText.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string code = System.Text.RegularExpressions.Regex.Replace(lines[i], @"\([^)]*\)|;.*$", "");
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(code, @"(?<![A-Z0-9.])G0*(5(?:[4-9]|0[5-9]|[1-9][0-9]))(?![0-9.])", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            {
                string g = "G" + m.Groups[1].Value;
                if (!found.Any(f => f.Code == g))
                {
                    found.Add((g, i + 1));
                }
            }
        }

        if (found.Count == 0)
        {
            return "O programa não chama zero de peça (G54–G59 ou, no Siemens, G505–G599): vale o zero ativo na máquina.";
        }

        return "Zero do programa: " + string.Join(", ", found.Select(f => $"{f.Code} (linha {f.Line})")) + ".";
    }

    /// <summary>Algo mudou (o desenho e o resumo do passo se refazem).</summary>
    public event Action? StockChanged;

    /// <summary>A dica do rodapé mudou.</summary>
    public event Action? HintChanged;

    /// <summary>Bruto em edição (o desenho lê daqui).</summary>
    public SetupStock Work => _work;

    public bool Lathe => _machine == MachineKind.Lathe;

    /// <summary>Medidas travadas: "Do programa" ou "Automático" (cadeado no desenho).</summary>
    public bool Locked => _origin.SelectedIndex == 0;

    public bool HasProgramStock => _fromProgram is not null;

    /// <summary>Campos vazios (o desenho mostra "?").</summary>
    public IReadOnlySet<string> Missing => _inputs.Where(p => p.Value.Value is null).Select(p => p.Key).ToHashSet();

    /// <summary>Dica do rodapé (o que a escolha faz).</summary>
    public string Hint { get; private set; } = "";

    /// <summary>Resumo da aba do passo: "Do programa · barra Ø50 × 90".</summary>
    public string Summary
    {
        get
        {
            string origin = _fromProgram is not null ? (Locked ? "Do programa" : "Outro bruto") : (Locked ? "Automático" : "Informado");
            if (Locked && _fromProgram is null)
            {
                return origin + " · pela trajetória";
            }

            return origin + " · " + Describe(_work, Lathe);
        }
    }

    /// <summary>Leva o foco ao campo da cota clicada no desenho. Cota travada: explica onde trocar.</summary>
    public void FocusField(string key)
    {
        if (Locked)
        {
            Hint = _fromProgram is not null
                ? "Esta medida vem do comentário BRUTO do programa. Para trocar, escolha \"Outro bruto\" em Origem do bruto."
                : "Medida calculada pela trajetória. Para dar as medidas, escolha \"Informado\" em Origem do bruto.";
            HintChanged?.Invoke();
            _origin.Focus();
            return;
        }

        if (_inputs.TryGetValue(key, out NumericUpDown? input))
        {
            input.Focus();
        }
    }

    /// <summary>Resultado para salvar; null com <paramref name="error"/> quando falta algo. <see cref="StockChoice.Unchanged"/> se nada mudou.</summary>
    public StockChoice? Result(out string? error)
    {
        error = null;
        if (Locked)
        {
            return new StockChoice(null) { Unchanged = !_edited };
        }

        if (_inputs.Values.Any(i => i.Value is null))
        {
            error = "Preencha todos os campos do bruto (nada é suposto).";
            return null;
        }

        SetupStock stock = Dup(_work);
        stock.OverridesProgram = _fromProgram is not null ? true : null;
        if (stock.Validate() is { } invalid)
        {
            error = invalid;
            return null;
        }

        return new StockChoice(stock) { Unchanged = !_edited };
    }

    private SetupStockKind[] Kinds => Lathe ? LatheKinds : MillKinds;

    private Stock FitToPath() => SetupBinding.FitToPath(_machine, _cutting);

    private void Changed()
    {
        _edited = true;
        Build();
        StockChanged?.Invoke();
    }

    /// <summary>Campos da forma escolhida, ligados ao bruto em edição (desligados em "Do programa" e "Automático").</summary>
    private void Build()
    {
        _building = true;
        int kindIndex = Math.Max(0, Array.IndexOf(Kinds, _work.Kind));
        for (int i = 0; i < _kinds.Children.Count; i++)
        {
            ((ToggleButton)_kinds.Children[i]).IsChecked = i == kindIndex;
        }

        _axis.SelectedIndex = _work.Axis switch { SetupAxis.X or SetupAxis.Auto => 1, SetupAxis.Y => 2, _ => 0 };
        _building = false;

        bool editable = !Locked;
        _kinds.IsEnabled = editable;
        _axis.IsEnabled = editable;
        _fit.IsVisible = !Lathe;
        _axisRow.IsVisible = !Lathe && _work.IsRound;

        _fields.Children.Clear();
        _position.Children.Clear();
        _inputs.Clear();
        SetupStock s = _work;
        bool lying = !Lathe && s.IsLying;
        switch (s.Kind)
        {
            case SetupStockKind.Prism:
                Field(_fields, "width", Lathe ? "Largura da barra" : "Comprimento X", () => s.Width, v => s.Width = v, editable);
                Field(_fields, "depth", Lathe ? "Altura da barra" : "Largura Y", () => s.Depth, v => s.Depth = v, editable);
                break;
            case SetupStockKind.Hexagon:
                Field(_fields, "width", "Medida entre faces (chave)", () => s.Width, v => s.Width = v, editable);
                break;
            default:
                Field(_fields, "diameter", "Diâmetro", () => s.Diameter, v => s.Diameter = v, editable);
                if (s.Kind == SetupStockKind.Tube)
                {
                    Field(_fields, "inner", "Diâmetro interno", () => s.InnerDiameter, v => s.InnerDiameter = v, editable);
                }

                break;
        }

        string heightLabel = Lathe ? "Comprimento" : s.Kind == SetupStockKind.Prism ? "Espessura Z" : lying ? "Comprimento" : "Altura";
        Field(_fields, "height", heightLabel, () => s.Height, v =>
        {
            double top = s.Top;
            s.Height = v;
            if (Lathe)
            {
                s.Z = top - v; // a face fica no lugar
            }
        }, editable);

        if (Lathe)
        {
            Field(_position, "top", "Z da face do bruto", () => s.Top, v => s.Z = v - s.Height, editable);
        }
        else if (s.Kind == SetupStockKind.Prism)
        {
            Field(_position, "x", "Canto X mínimo", () => s.X, v => s.X = v, editable);
            Field(_position, "y", "Canto Y mínimo", () => s.Y, v => s.Y = v, editable);
            Field(_position, "top", "Topo Z", () => s.Top, v => s.Z = v - s.Height, editable);
        }
        else if (lying)
        {
            bool alongX = s.Axis is SetupAxis.X or SetupAxis.Auto;
            Field(_position, "x", alongX ? "Início em X" : "Centro X", () => s.X, v => s.X = v, editable);
            Field(_position, "y", alongX ? "Centro Y" : "Início em Y", () => s.Y, v => s.Y = v, editable);
            Field(_position, "top", "Centro Z (eixo)", () => s.Z, v => s.Z = v, editable);
        }
        else
        {
            Field(_position, "x", "Centro X", () => s.X, v => s.X = v, editable);
            Field(_position, "y", "Centro Y", () => s.Y, v => s.Y = v, editable);
            Field(_position, "top", "Topo Z", () => s.Top, v => s.Z = v - s.Height, editable);
        }

        if (!editable)
        {
            _noteText.Text = _fromProgram is not null
                ? $"A simulação usa o bruto do programa (BRUTO {Describe(_fromProgram, Lathe)}), na posição do zero do programa. Para trocar, escolha \"Outro bruto\"."
                : "A simulação calcula o bruto pela trajetória (topo em Z0). Para dar as medidas, escolha \"Informado\".";
            Hint = _fromProgram is not null
                ? "O comentário BRUTO do programa define o bruto; \"Outro bruto\" não muda o programa."
                : "Sem comentário BRUTO no programa: o bruto sai da trajetória.";
        }
        else if (_fromProgram is not null)
        {
            _noteText.Text = $"Outro bruto: a simulação não segue o comentário (BRUTO {Describe(_fromProgram, Lathe)}) e mostra um aviso fixo.";
            Hint = "Outro bruto fica salvo junto do programa; o texto do programa não muda.";
        }
        else
        {
            _noteText.Text = "Medidas informadas: a simulação usa este bruto.";
            Hint = "Clique numa cota laranja do desenho para ir ao campo dela.";
        }

        _noteKind = editable && _fromProgram is not null ? "pending" : "ok";
        ApplyNoteColors(_noteKind);
        HintChanged?.Invoke();
    }

    private void ApplyNoteColors(string kind)
    {
        (IBrush fg, IBrush bg) = UiKit.Status(kind);
        _note.Background = bg;
        _noteText.Foreground = fg;
        if (fg is ISolidColorBrush s)
        {
            _note.BorderBrush = new SolidColorBrush(s.Color, 0.55);
        }
    }

    private void Field(StackPanel host, string key, string label, Func<double> get, Action<double> set, bool editable)
    {
        var input = new NumericUpDown
        {
            Value = (decimal)Math.Round(get(), 3), FormatString = "0.###", Increment = 1, Width = 150, ShowButtonSpinner = false,
            HorizontalAlignment = HorizontalAlignment.Right, IsEnabled = editable,
            InnerRightContent = new TextBlock { Text = "mm", Opacity = 0.6, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) },
        };
        input.ValueChanged += (_, e) =>
        {
            if (e.NewValue is { } v)
            {
                set((double)v);
            }

            _edited = true;
            StockChanged?.Invoke();
        };
        _inputs[key] = input;
        host.Children.Add(Row(label, input, 150));
    }

    private void CamRow(bool fromCam, string? camNote)
    {
        if (fromCam)
        {
            Border tag = UiKit.StateTag(("pending", "do CAM"));
            tag.HorizontalAlignment = HorizontalAlignment.Left;
            ToolTip.SetTip(tag, "Bruto que veio do CAM, no referencial do programa. Continua editável: editar tira a etiqueta.");
            Children.Add(tag);
        }

        if (camNote is not null)
        {
            Children.Add(UiKit.StatusNote(camNote, "pending"));
        }
    }

    internal static TextBlock Heading(string text, double top = 0) => new()
    {
        Text = text, FontWeight = FontWeight.SemiBold, FontSize = 13, LetterSpacing = 0.6, Margin = new Thickness(0, top, 0, 2),
        [!TextBlock.ForegroundProperty] = new Avalonia.Markup.Xaml.MarkupExtensions.DynamicResourceExtension("ActionText"),
    };

    private static Control Row(string label, Control input, double inputWidth)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions($"*,{inputWidth}") };
        g.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
        Grid.SetColumn(input, 1);
        input.HorizontalAlignment = HorizontalAlignment.Stretch;
        g.Children.Add(input);
        return g;
    }

    private static SetupStock Dup(SetupStock s)
    {
        var d = new SetupStock { Material = s.Material };
        Copy(s, d);
        return d;
    }

    private static void Copy(SetupStock from, SetupStock to)
    {
        (to.Kind, to.X, to.Y, to.Z, to.Width, to.Depth, to.Height, to.Diameter, to.InnerDiameter, to.Axis) =
            (from.Kind, from.X, from.Y, from.Z, from.Width, from.Depth, from.Height, from.Diameter, from.InnerDiameter, from.Axis);
    }

    /// <summary>"bloco 100 × 80 × 20", "barra Ø50 × 90", "tubo Ø50 / Ø30 × 30", "sextavado 60 × 100".</summary>
    internal static string Describe(SetupStock s, bool lathe)
    {
        static string N(double v) => SetupDrawing.Num(v);
        return s.Kind switch
        {
            SetupStockKind.Round => $"{(lathe ? "barra" : "redondo")} Ø{N(s.Diameter)} × {N(s.Height)}",
            SetupStockKind.Tube => $"tubo Ø{N(s.Diameter)} / Ø{N(s.InnerDiameter)} × {N(s.Height)}",
            SetupStockKind.Hexagon => $"sextavado {N(s.Width)} × {N(s.Height)}",
            _ => lathe ? $"barra {N(s.Width)} × {N(s.Depth)} × {N(s.Height)}" : $"bloco {N(s.Width)} × {N(s.Depth)} × {N(s.Height)}",
        };
    }
}
