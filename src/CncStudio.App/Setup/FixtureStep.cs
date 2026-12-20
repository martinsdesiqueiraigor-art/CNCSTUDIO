using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using CncStudio.Core.Setup;

namespace CncStudio.App.Setup;

/// <summary>
/// SETUP-DESK-01 S3: passo 02 Fixação, com as mesmas regras do Setup do Code web (setup-ui.js). Fresa: sem fixação, morsa, grampo ou
/// placa de 3 castanhas. Torno: sem fixação ou placa, com o comprimento preso (vazio = a simulação estima) e o contraponto. A posição
/// da fixação sai do bruto ao salvar: centrada no bruto em XY e com o topo no fundo do bruto (torno: a placa atrás da barra).
/// </summary>
public sealed class FixtureStep : StackPanel
{
    private readonly bool _lathe;
    private readonly SetupFixture _work;
    private readonly SetupFixtureKind[] _kinds;
    private readonly UniformGrid _kindButtons = new() { Rows = 1 };
    private readonly StackPanel _fields = new() { Spacing = 6 };
    private readonly TextBlock _note = new() { TextWrapping = TextWrapping.Wrap, FontSize = 12, Opacity = 0.85 };
    private readonly Dictionary<string, NumericUpDown> _inputs = [];
    private readonly CheckBox _tailstock = new() { Content = "Contraponto na ponta da barra" };
    private int _kind; // 0 = sem fixação; depois, o índice em _kinds + 1
    private bool _edited;

    public FixtureStep(SetupFixture? current, bool lathe)
    {
        Spacing = 10;
        _lathe = lathe;
        _kinds = lathe ? [SetupFixtureKind.ThreeJawChuck] : [SetupFixtureKind.Vise, SetupFixtureKind.Clamp, SetupFixtureKind.ThreeJawChuck];
        // os valores de partida do web aparecem nos campos (nada escondido): base 150 × 110 × 30, abertura 60, mordente 12
        _work = current is null ? new SetupFixture() : Copy(current);
        _kind = current is null ? 0 : Array.IndexOf(_kinds, current.Kind) + 1;
        if (_kind == 0 && current is not null)
        {
            _kind = 1; // torno com fixação que não é placa: vira placa (como no web)
        }

        Children.Add(StockStep.Heading("02 · FIXAÇÃO"));
        string[] names = lathe ? ["Sem fixação", "Placa 3 castanhas"] : ["Sem", "Morsa", "Grampo", "Placa"];
        for (int i = 0; i < names.Length; i++)
        {
            int index = i;
            var b = new ToggleButton { Content = names[i], HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, Padding = new Thickness(4, 6) };
            b.Classes.Add("seg");
            b.Click += (_, _) =>
            {
                _kind = index;
                _edited = true;
                Build();
                Changed?.Invoke();
            };
            _kindButtons.Children.Add(b);
        }

        Children.Add(Row("Dispositivo", new TextBlock(), 0));
        Children.Add(_kindButtons);
        Children.Add(_fields);
        _tailstock.IsChecked = _work.Tailstock == true;
        _tailstock.IsCheckedChanged += (_, _) =>
        {
            _work.Tailstock = _tailstock.IsChecked == true ? true : null; // desmarcado fica ausente
            _edited = true;
            Changed?.Invoke();
        };
        Children.Add(_tailstock);
        Children.Add(_note);
        Build();
    }

    /// <summary>Algo mudou (desenho e resumo se refazem).</summary>
    public event Action? Changed;

    /// <summary>Fixação em edição; null = sem fixação.</summary>
    public SetupFixture? Work => _kind == 0 ? null : WithKind();

    /// <summary>Campos vazios (o desenho mostra "?"). O comprimento preso vazio não falta: a simulação estima.</summary>
    public IReadOnlySet<string> Missing => _inputs.Where(p => p.Value.Value is null && p.Key != "fix.grip").Select(p => p.Key).ToHashSet();

    public bool Edited => _edited;

    /// <summary>"Morsa · abertura 94", "Placa 3 castanhas · preso 13", "Sem fixação".</summary>
    public string Summary => Describe(Work, _lathe);

    public void FocusField(string key)
    {
        if (_inputs.TryGetValue(key, out NumericUpDown? input))
        {
            input.Focus();
        }
    }

    /// <summary>Fixações para salvar, posicionadas pelo bruto (mesma conta do web). Null com <paramref name="error"/> quando algo não fecha.</summary>
    public List<SetupFixture>? Result(SetupStock? stock, out string? error)
    {
        error = null;
        if (_kind == 0)
        {
            return [];
        }

        if (Missing.Count > 0)
        {
            error = "Preencha as medidas da fixação (nada é suposto).";
            return null;
        }

        SetupFixture f = WithKind();
        if (!(f.Width > 0 && f.Height > 0 && f.JawThickness > 0 && (f.Kind == SetupFixtureKind.ThreeJawChuck || f.Depth > 0)
              && (f.Kind == SetupFixtureKind.Clamp || f.JawOpening > 0)))
        {
            error = "Confira as medidas da fixação: precisam ser positivas.";
            return null;
        }

        if (_lathe && f.GripLength is { } grip && stock is not null && !(grip > 0 && grip < stock.Height))
        {
            error = "O comprimento preso na placa deve ser maior que zero e menor que o comprimento da barra.";
            return null;
        }

        if (!_lathe || f.Kind != SetupFixtureKind.ThreeJawChuck)
        {
            f.GripLength = null;
            f.Tailstock = null;
        }

        if (f.Kind == SetupFixtureKind.ThreeJawChuck)
        {
            f.Depth = f.Width;
        }

        if (_lathe)
        {
            f.Rotation = 0;
        }

        if (stock is not null)
        {
            (double cx, double cy, double bottom) = Anchor(stock);
            f.X = cx - f.Width / 2;
            f.Y = cy - f.Depth / 2;
            f.Z = bottom - f.Height;
        }

        if (f.Validate() is { } invalid)
        {
            error = invalid;
            return null;
        }

        return [f];
    }

    /// <summary>Centro do bruto em XY e o fundo dele (torno: a ponta da barra do lado da placa).</summary>
    public static (double X, double Y, double Bottom) Anchor(SetupStock s)
    {
        if (s.Kind == SetupStockKind.Prism)
        {
            return (s.X + s.Width / 2, s.Y + s.Depth / 2, s.Z);
        }

        if (s.IsLying)
        {
            bool alongX = s.Axis is SetupAxis.X or SetupAxis.Auto;
            return (alongX ? s.X + s.Height / 2 : s.X, alongX ? s.Y : s.Y + s.Height / 2, s.Z - s.Diameter / 2);
        }

        return (s.X, s.Y, s.Z);
    }

    internal static string Describe(SetupFixture? f, bool lathe)
    {
        if (f is null)
        {
            return "Sem fixação";
        }

        string N(double v) => SetupDrawing.Num(v);
        return f.Kind switch
        {
            SetupFixtureKind.ThreeJawChuck when lathe => $"Placa 3 castanhas Ø{N(f.Width)}" + (f.GripLength is { } g ? $" · preso {N(g)}" : " · preso estimado")
                + (f.Tailstock == true ? " · contraponto" : ""),
            SetupFixtureKind.ThreeJawChuck => $"Placa 3 castanhas Ø{N(f.Width)}",
            SetupFixtureKind.Clamp => $"Grampo · apoio {N(f.Width)} × {N(f.Depth)}",
            _ => $"Morsa · abertura {N(f.JawOpening)}",
        };
    }

    private SetupFixture WithKind()
    {
        SetupFixture f = Copy(_work);
        f.Kind = _kinds[Math.Clamp(_kind - 1, 0, _kinds.Length - 1)];
        return f;
    }

    private void Build()
    {
        for (int i = 0; i < _kindButtons.Children.Count; i++)
        {
            ((ToggleButton)_kindButtons.Children[i]).IsChecked = i == _kind;
        }

        _fields.Children.Clear();
        _inputs.Clear();
        SetupFixture f = _work;
        SetupFixtureKind? kind = _kind == 0 ? null : _kinds[_kind - 1];
        _tailstock.IsVisible = _lathe && kind is not null;
        switch (kind)
        {
            case SetupFixtureKind.ThreeJawChuck when _lathe:
                Field("fix.width", "Diâmetro da placa", () => f.Width, v => f.Width = v);
                Field("fix.height", "Espessura da placa", () => f.Height, v => f.Height = v);
                Field("fix.opening", "Abertura das castanhas", () => f.JawOpening, v => f.JawOpening = v);
                Field("fix.jaw", "Largura da castanha", () => f.JawThickness, v => f.JawThickness = v);
                Field("fix.grip", "Comprimento preso", () => f.GripLength, v => f.GripLength = v, optional: true);
                _note.Text = "Comprimento preso vazio: a simulação estima (o resto da barra é o balanço).";
                break;
            case SetupFixtureKind.ThreeJawChuck:
                Field("fix.width", "Diâmetro do corpo", () => f.Width, v => f.Width = v);
                Field("fix.height", "Altura do corpo", () => f.Height, v => f.Height = v);
                Field("fix.opening", "Abertura das castanhas", () => f.JawOpening, v => f.JawOpening = v);
                Field("fix.jaw", "Largura da castanha", () => f.JawThickness, v => f.JawThickness = v);
                Field("fix.rotation", "Rotação das castanhas", () => f.Rotation, v => f.Rotation = v, unit: "graus");
                _note.Text = "A placa fica centrada no bruto, com o topo no fundo do bruto.";
                break;
            case SetupFixtureKind.Vise:
                Field("fix.opening", "Abertura entre mordentes", () => f.JawOpening, v => f.JawOpening = v);
                Field("fix.jaw", "Espessura dos mordentes", () => f.JawThickness, v => f.JawThickness = v);
                Field("fix.width", "Comprimento da base", () => f.Width, v => f.Width = v);
                Field("fix.depth", "Largura da base", () => f.Depth, v => f.Depth = v);
                Field("fix.height", "Altura da base", () => f.Height, v => f.Height = v);
                Field("fix.rotation", "Rotação Z", () => f.Rotation, v => f.Rotation = v, unit: "graus");
                _note.Text = "A morsa fica centrada no bruto, com o topo da base no fundo do bruto.";
                break;
            case SetupFixtureKind.Clamp:
                Field("fix.width", "Comprimento do apoio", () => f.Width, v => f.Width = v);
                Field("fix.depth", "Largura do apoio", () => f.Depth, v => f.Depth = v);
                Field("fix.height", "Altura do apoio", () => f.Height, v => f.Height = v);
                Field("fix.jaw", "Espessura do grampo", () => f.JawThickness, v => f.JawThickness = v);
                Field("fix.rotation", "Rotação Z", () => f.Rotation, v => f.Rotation = v, unit: "graus");
                _note.Text = "O apoio fica centrado no bruto, com o topo no fundo do bruto.";
                break;
            default:
                _note.Text = _lathe ? "Sem placa: a simulação não desenha a placa." : "Sem fixação: a simulação mostra só o bruto.";
                break;
        }
    }

    private void Field(string key, string label, Func<double?> get, Action<double?> set, bool optional = false, string unit = "mm")
    {
        var input = new NumericUpDown
        {
            Value = get() is { } v ? (decimal)Math.Round(v, 3) : null, FormatString = "0.###", Increment = 1, ShowButtonSpinner = false,
            Watermark = optional ? "vazio = estimado" : null,
            InnerRightContent = new TextBlock { Text = unit, Opacity = 0.6, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) },
        };
        input.ValueChanged += (_, e) =>
        {
            set(e.NewValue is { } n ? (double)n : optional ? null : get());
            _edited = true;
            Changed?.Invoke();
        };
        _inputs[key] = input;
        _fields.Children.Add(Row(label, input, 150));
    }

    private void Field(string key, string label, Func<double> get, Action<double> set, string unit = "mm") =>
        Field(key, label, () => (double?)get(), v =>
        {
            if (v is { } d)
            {
                set(d);
            }
        }, optional: false, unit: unit);

    private static Control Row(string label, Control input, double inputWidth)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions(inputWidth > 0 ? $"*,{inputWidth}" : "*") };
        g.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
        if (inputWidth > 0)
        {
            Grid.SetColumn(input, 1);
            g.Children.Add(input);
        }

        return g;
    }

    private static SetupFixture Copy(SetupFixture s) => new()
    {
        Kind = s.Kind, Name = s.Name, X = s.X, Y = s.Y, Z = s.Z, Width = s.Width, Depth = s.Depth, Height = s.Height,
        JawOpening = s.JawOpening, JawThickness = s.JawThickness, Rotation = s.Rotation, GripLength = s.GripLength, Tailstock = s.Tailstock,
    };
}
