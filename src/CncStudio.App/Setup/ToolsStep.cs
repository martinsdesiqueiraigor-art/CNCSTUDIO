using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using CncStudio.Core.Cam;
using CncStudio.Core.Scene;
using CncStudio.Core.Setup;

namespace CncStudio.App.Setup;

/// <summary>
/// SETUP-DESK-01 S4: passo 04 Ferramentas, com as regras do cadastro do Code web (tools-ui.js). A lista junta as ferramentas do setup
/// e os T que o programa chama (marcados "do programa"; tipo e medidas só do cabeçalho FERRAMENTA). Campo vazio fica vazio: o desenho
/// mostra "?" e o Salvar pede a medida (nada suposto). Torno: forma, tamanho, raio e ângulo do suporte em listas, código completo
/// opcional; rosca com pastilha e suporte da lista; bedame com largura e raio. O desenho (<see cref="ToolSketch"/>) muda ao vivo.
/// </summary>
public sealed class ToolsStep
{
    public const int MaxTools = 20;

    private static readonly (ToolKind Kind, string Name)[] MillKinds =
    [
        (ToolKind.FlatEndMill, "Fresa de topo"), (ToolKind.BallEndMill, "Fresa esférica"), (ToolKind.BullNoseEndMill, "Fresa toroidal"),
        (ToolKind.Drill, "Broca"), (ToolKind.Tap, "Macho"), (ToolKind.FaceMill, "Fresa de facear"),
    ];

    private static readonly (ToolKind Kind, string Name)[] LatheKinds =
    [
        (ToolKind.TurnExternal, "Desbaste externo"), (ToolKind.TurnInternal, "Barra interna"), (ToolKind.PartExternal, "Bedame externo"),
        (ToolKind.PartInternal, "Bedame interno"), (ToolKind.ThreadExternal, "Rosca externa"), (ToolKind.ThreadInternal, "Rosca interna"),
        (ToolKind.PartFace, "Bedame de face"), (ToolKind.Drill, "Broca"), (ToolKind.Tap, "Macho"),
    ];

    // WEB-FERR-ISO-02: listas do cadastro
    private static readonly string[] Shapes = ["C", "D", "V", "T", "W", "S", "R", "K"];
    private static readonly Dictionary<string, string[]> Sizes = new()
    {
        ["C"] = ["09", "12", "16", "19"], ["D"] = ["07", "11", "15"], ["K"] = ["16"], ["R"] = ["10", "12", "16", "20"],
        ["S"] = ["09", "12", "15", "19"], ["T"] = ["11", "16", "22"], ["V"] = ["11", "16"], ["W"] = ["06", "08"],
    };

    private static readonly double[] Radii = [0.2, 0.4, 0.8, 1.2, 1.6];
    private static readonly (double Kappa, string Style)[] Kappas = [(45, "S"), (63, "N"), (72.5, "V"), (75, "B/K"), (90, "A/G"), (93, "J"), (95, "L"), (107.5, "Q/H")];

    private readonly bool _lathe;
    private readonly List<ToolEntry> _tools = [];
    private readonly Dictionary<int, HandoffTool> _header;
    private readonly IReadOnlyList<BankTool> _cabinet;
    private readonly double _defaultDiameter;
    private readonly (double D, double L) _holder;
    private readonly StackPanel _list = new() { Spacing = 1 };
    private readonly TextBlock _count = new() { FontSize = 12, TextWrapping = TextWrapping.Wrap, Opacity = 0.8 };
    private readonly TextBlock _listTitle = new() { FontSize = 14.5, FontWeight = FontWeight.SemiBold };
    private readonly Button _add = new() { Content = "+ Nova" };
    private readonly Button _remove = new() { Content = "Excluir" };
    private readonly StackPanel _fields = new() { Spacing = 8 };
    private readonly TextBlock _fieldsTitle;
    private int _selected;
    private bool _edited;

    public ToolsStep(MachiningSetup setup, bool lathe, string programText, IEnumerable<(int Number, int Line)> used, (double D, double L) holder,
        IReadOnlyList<BankTool>? cabinet = null, double defaultDiameter = 10)
    {
        _cabinet = lathe ? [] : cabinet ?? [];
        _defaultDiameter = defaultDiameter;
        _lathe = lathe;
        _holder = holder;
        _header = CamHandoffProgram.Read(programText)?.Tools.GroupBy(t => t.Number).ToDictionary(g => g.Key, g => g.First()) ?? [];
        foreach (SetupTool t in setup.Tools.Take(MaxTools))
        {
            _tools.Add(ToolEntry.From(t));
        }

        // SETUP-PROGRAMA-01: T que o programa chama e o setup não tem entram marcados "do programa"; tipo e medidas só do cabeçalho
        foreach (ProgramSetupHeader.ProgramTool p in ProgramSetupHeader.Detect(programText, used))
        {
            if (_tools.Count >= MaxTools || _tools.Any(t => t.Number == p.Number))
            {
                continue;
            }

            ToolEntry e = ToolEntry.Blank(p.Number, holder);
            if (p.Tool is { } typed && _header.TryGetValue(p.Number, out HandoffTool? h))
            {
                e.Kind = typed.Kind;
                e.IsoCode = typed.IsoCode;
                e.HolderCode = typed.HolderCode;
                foreach (string field in ProgramSetupHeader.KnownFields(h))
                {
                    e.Take(field, typed);
                }
            }
            else if (_header.TryGetValue(p.Number, out HandoffTool? partial))
            {
                // TORNO-BANCO-01: sem tipo que o Setup conheça (chanfrador, alargador...), o Ø e o corte escritos ainda valem
                e.Diameter = partial.Diameter > 0 ? partial.Diameter : e.Diameter;
                e.CuttingLength = partial.CutLength is > 0 ? partial.CutLength : e.CuttingLength;
            }

            e.FromProgram = true;
            e.Comment = p.Comment;
            _tools.Add(e);
        }

        _fieldsTitle = StockStep.Heading("04 · FERRAMENTA");
        Fields = new StackPanel { Spacing = 10 };
        Fields.Children.Add(_fieldsTitle);
        Fields.Children.Add(_fields);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(10, 6) };
        buttons.Children.Add(_add);
        buttons.Children.Add(_remove);
        var list = new DockPanel();
        var title = new Border { Child = _listTitle, Padding = new Thickness(12, 10) };
        DockPanel.SetDock(title, Dock.Top);
        list.Children.Add(title);
        var bottom = new StackPanel { Spacing = 2 };
        bottom.Children.Add(buttons);
        _count.Margin = new Thickness(12, 0, 12, 10);
        bottom.Children.Add(_count);
        DockPanel.SetDock(bottom, Dock.Bottom);
        list.Children.Add(bottom);
        list.Children.Add(new ScrollViewer { Content = _list, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled });
        ListView = list;

        _add.Click += (_, _) =>
        {
            if (_tools.Count >= MaxTools)
            {
                return;
            }

            int n = 1;
            while (_tools.Any(t => t.Number == n))
            {
                n++;
            }

            _tools.Add(ToolEntry.Blank(n, holder));
            _selected = _tools.Count - 1;
            _edited = true;
            Render();
        };
        _remove.Click += (_, _) =>
        {
            if (_tools.Count == 0)
            {
                return;
            }

            _tools.RemoveAt(_selected);
            _selected = Math.Clamp(_selected, 0, Math.Max(0, _tools.Count - 1));
            _edited = true;
            Render();
        };
        Render();
    }

    /// <summary>Algo mudou (desenho, lista e resumo se refazem).</summary>
    public event Action? Changed;

    /// <summary>Coluna da lista (fica ao lado do desenho).</summary>
    public Control ListView { get; }

    /// <summary>Campos da ferramenta escolhida (coluna da direita).</summary>
    public StackPanel Fields { get; }

    public bool Edited => _edited;

    public int Count => _tools.Count;

    /// <summary>Ferramenta escolhida como o desenho a vê (código do programa quando o cadastro não tem); null = nenhuma ou sem tipo.</summary>
    public SetupTool? Shown => _tools.Count == 0 || _tools[_selected].Kind is null ? null : Drawn(_tools[_selected]);

    /// <summary>Rótulo da ferramenta escolhida ("T1 · Desbaste externo D11").</summary>
    public string ShownLabel => _tools.Count == 0 ? "Nenhuma ferramenta" : Label(_tools[_selected]);

    /// <summary>Problema da ferramenta escolhida (mesma regra do Salvar); null = geometria OK.</summary>
    public string? ShownProblem => _tools.Count == 0 ? null : Problem(_tools[_selected], _tools);

    /// <summary>"9 do programa · 9 OK".</summary>
    public string Summary
    {
        get
        {
            if (_tools.Count == 0)
            {
                return "nenhuma · vale a tabela";
            }

            int fromProgram = _tools.Count(t => t.FromProgram);
            int ok = _tools.Count(t => Problem(t, _tools) is null);
            return (fromProgram > 0 ? $"{_tools.Count} · {fromProgram} do programa" : $"{_tools.Count} no setup") + $" · {ok} OK";
        }
    }

    /// <summary>Pula para a ferramenta T (cota ou linha do programa).</summary>
    public void Select(int number)
    {
        int i = _tools.FindIndex(t => t.Number == number);
        if (i >= 0)
        {
            _selected = i;
            Render();
        }
    }

    /// <summary>Ferramentas para salvar; null com <paramref name="error"/> quando algo não fecha (e a ferramenta fica escolhida).</summary>
    public List<SetupTool>? Result(out string? error)
    {
        error = null;
        if (!_edited)
        {
            return []; // nada mexido: o painel não troca as ferramentas do setup (e as do programa não travam o Salvar do bruto)
        }

        return Collect(forHeader: false, out error);
    }

    /// <summary>
    /// S5: todas as ferramentas da lista para gravar o cabeçalho no programa (mexidas ou não). A do programa sem tipo trava: a linha
    /// FERRAMENTA dela seria trocada por nada.
    /// </summary>
    public List<SetupTool>? ForHeader(out string? error) => Collect(forHeader: true, out error);

    /// <summary>S5, faixa Conferência: quantas estão com a geometria OK e o problema da primeira que não está ("T5: …").</summary>
    public (int Ok, int Total, string? FirstProblem) Review()
    {
        int ok = 0;
        string? first = null;
        foreach (ToolEntry t in _tools)
        {
            if (Problem(t, _tools) is { } problem)
            {
                first ??= problem;
            }
            else
            {
                ok++;
            }
        }

        return (ok, _tools.Count, first);
    }

    private List<SetupTool>? Collect(bool forHeader, out string? error)
    {
        error = null;
        var result = new List<SetupTool>();
        for (int i = 0; i < _tools.Count; i++)
        {
            ToolEntry t = _tools[i];
            if (t.FromProgram && t.Kind is null && !forHeader)
            {
                continue; // do programa sem tipo: não é salva (como no web)
            }

            if (Problem(t, _tools) is { } problem)
            {
                _selected = i;
                Render();
                error = problem;
                return null;
            }

            result.Add(t.ToSetupTool(forDrawing: false));
        }

        return result;
    }

    /// <summary>Porta-ferramenta da última fresa da lista (o próximo cadastro começa com ele, como no web).</summary>
    public (double D, double L)? LastHolder() =>
        _tools.LastOrDefault(t => t.Kind is { } k && !IsLathe(k) && t.HolderDiameter > 0 && t.HolderLength > 0) is { } last
            ? (last.HolderDiameter!.Value, last.HolderLength!.Value)
            : null;

    private static bool IsLathe(ToolKind k) => new SetupTool { Kind = k }.IsLathe;

    private static bool IsParting(ToolKind? k) => k is ToolKind.PartExternal or ToolKind.PartInternal or ToolKind.PartFace;

    private static bool IsIso(ToolKind? k) => k is ToolKind.TurnExternal or ToolKind.TurnInternal;

    private static bool IsThread(ToolKind? k) => k is ToolKind.ThreadExternal or ToolKind.ThreadInternal;

    private string KindName(ToolKind? k) =>
        (_lathe ? LatheKinds : MillKinds).Concat(MillKinds).Concat(LatheKinds).FirstOrDefault(x => x.Kind == k).Name ?? "escolha o tipo";

    /// <summary>O que o desenho usa: o código do cadastro; sem ele, o do cabeçalho do programa (regra do SetupBinding.ProgramFirst).</summary>
    private SetupTool Drawn(ToolEntry t)
    {
        SetupTool tool = t.ToSetupTool(forDrawing: true);
        if ((IsIso(t.Kind) || IsThread(t.Kind)) && _header.TryGetValue(t.Number ?? 0, out HandoffTool? h))
        {
            if (IsThread(t.Kind) && tool.HolderCode is null)
            {
                tool.HolderCode = h.Holder;
                tool.IsoCode ??= h.IsoCode;
            }
            else if (IsIso(t.Kind) && tool.IsoCode is null && h.IsoCode is not null)
            {
                tool.IsoCode = h.IsoCode;
                tool.HolderCode ??= h.Holder;
            }
        }

        return tool;
    }

    /// <summary>DESK-CODE-01: descrição de uma ferramenta de torno para as Estatísticas (o mesmo nome do passo Ferramentas).</summary>
    internal static string Describe(SetupTool t, bool showDiameter)
    {
        string N(double d) => d.ToString("0.###", CultureInfo.GetCultureInfo("pt-BR"));
        string name = LatheKinds.FirstOrDefault(x => x.Kind == t.Kind).Name ?? "Ferramenta";
        if (t.Kind is ToolKind.Drill or ToolKind.Tap)
        {
            return showDiameter && t.Diameter > 0 ? $"{name} Ø{N(t.Diameter)}" : name;
        }

        if (IsThread(t.Kind))
        {
            return t.IsoCode is { } iso ? $"{name} {iso}" : name;
        }

        string size = IsParting(t.Kind) ? $" L{N(t.InsertWidth)}" : t.IsoCode is { } code ? " " + code : "";
        return name + size + (t.CornerRadius > 0 ? $" R{N(t.CornerRadius)}" : "");
    }

    private string Label(ToolEntry t)
    {
        string N(double? v) => v is { } d && double.IsFinite(d) ? d.ToString("0.###", CultureInfo.GetCultureInfo("pt-BR")) : "?";
        string name = KindName(t.Kind);
        string mark = t.FromProgram ? " · do programa" : "";
        string number = t.Number is { } n ? $"T{n}" : "T?";
        if (IsThread(t.Kind))
        {
            return $"{number} · {name}{(t.IsoCode is { } iso ? " " + iso : "")}{mark}";
        }

        if (t.Kind is { } k && IsLathe(k))
        {
            string extra = IsParting(k) ? $" L{N(t.InsertWidth)}" + (t.CornerRadius > 0 ? $" R{N(t.CornerRadius)}" : "")
                : (t.IsoCode is { } c ? " " + c : "") + (t.CornerRadius > 0 ? $" R{N(t.CornerRadius)}" : "");
            return $"{number} · {name}{extra}{mark}";
        }

        return $"{number} · {name}{(t.Diameter is { } d ? " Ø" + N(d) : "")}{mark}";
    }

    /// <summary>Regras do Salvar do web (tools-ui.js validate), para uma ferramenta; null = OK.</summary>
    private static string? Problem(ToolEntry t, List<ToolEntry> all)
    {
        string id = t.Number is { } n ? $"T{n}" : "T?";
        if (t.Kind is not { } kind)
        {
            return t.FromProgram ? $"{id}: escolha o tipo (sem tipo, não é salva)." : $"{id}: escolha o tipo da ferramenta.";
        }

        if (t.Number is not (>= 1 and <= 9999))
        {
            return "O número T vai de 1 a 9999.";
        }

        if (all.Count(o => o.Number == t.Number) > 1)
        {
            return $"O número {id} já está em outra ferramenta.";
        }

        bool Ok(double? v) => v is { } d && double.IsFinite(d) && d > 0;
        if (!IsLathe(kind) && !(Ok(t.Diameter) && Ok(t.CuttingLength) && Ok(t.HolderDiameter) && Ok(t.HolderLength)))
        {
            return $"{id}: preencha Ø de corte, comprimento de corte e o porta-ferramenta.";
        }

        if (kind == ToolKind.BullNoseEndMill && !Ok(t.CornerRadius))
        {
            return $"{id}: informe o raio de canto.";
        }

        if (kind == ToolKind.Drill && !Ok(t.TipAngle))
        {
            return $"{id}: informe o ângulo da ponta.";
        }

        if (IsParting(kind) && !Ok(t.InsertWidth))
        {
            return $"{id}: informe a largura do inserto.";
        }

        return t.ToSetupTool(forDrawing: false).Validate();
    }

    // ───────────────────────── Tela ─────────────────────────

    private void Render()
    {
        _list.Children.Clear();
        for (int i = 0; i < _tools.Count; i++)
        {
            _list.Children.Add(ListRow(_tools[i], i));
        }
        _listTitle.Text = $"Ferramentas ({_tools.Count})";
        _add.IsEnabled = _tools.Count < MaxTools;
        _remove.IsEnabled = _tools.Count > 0;
        int pending = _tools.Count(t => t.FromProgram && t.Kind is null);
        _count.Text = _tools.Count == 0
            ? "Nenhuma ferramenta: valem a tabela e os comentários do programa."
            : $"{_tools.Count} de {MaxTools}" + (_tools.Any(t => t.FromProgram) ? $" · {_tools.Count(t => t.FromProgram)} do programa" : "")
              + (pending > 0 ? $" · {pending} sem tipo (escolha, senão não são salvas)" : "");
        BuildFields();
        Changed?.Invoke();
    }

    /// <summary>Linha da lista: T, tipo e ✓ (geometria OK) ou !; a escolhida fica com fundo e traço laranja à esquerda.</summary>
    private Control ListRow(ToolEntry t, int index)
    {
        var row = new DockPanel();
        bool ok = Problem(t, _tools) is null;
        var mark = new TextBlock { Text = ok ? "✓" : "!", FontWeight = FontWeight.SemiBold, Foreground = UiKitStatus(ok ? "ok" : "pending"), Margin = new Thickness(6, 0, 0, 0) };
        DockPanel.SetDock(mark, Dock.Right);
        row.Children.Add(mark);
        var number = new TextBlock { Text = t.Number is { } n ? $"T{n}" : "T?", Width = 38, FontWeight = FontWeight.SemiBold };
        number.Bind(TextBlock.ForegroundProperty, number.GetResourceObservable("ActionText"));
        DockPanel.SetDock(number, Dock.Left);
        row.Children.Add(number);
        row.Children.Add(new TextBlock
        {
            Text = KindName(t.Kind) + (t.FromProgram ? " · prog." : ""), TextTrimming = TextTrimming.CharacterEllipsis,
        });
        var cell = new Border
        {
            Child = row, Padding = new Thickness(10, 8), BorderThickness = new Thickness(3, 0, 0, 0), Background = Brushes.Transparent,
            Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
        };
        if (index == _selected)
        {
            cell.Bind(Border.BackgroundProperty, cell.GetResourceObservable("TabActive"));
            cell.Bind(Border.BorderBrushProperty, cell.GetResourceObservable("ActionBrush"));
        }

        cell.PointerPressed += (_, e) =>
        {
            _selected = index;
            Render();
            e.Handled = true;
        };
        ToolTip.SetTip(cell, Label(t) + (t.Comment is { } c ? $" ({c})" : ""));
        return cell;
    }

    private static IBrush UiKitStatus(string kind) => CncStudio.App.Modules.UiKit.Status(kind).Fg;

    private void BuildFields()
    {
        _fields.Children.Clear();
        if (_tools.Count == 0)
        {
            _fieldsTitle.Text = "04 · FERRAMENTAS";
            _fields.Children.Add(new TextBlock { Text = "Nenhuma ferramenta. \"+ Nova\" cadastra uma; sem cadastro, valem a tabela da máquina e os comentários do programa.", TextWrapping = TextWrapping.Wrap, Opacity = 0.85 });
            return;
        }

        ToolEntry t = _tools[_selected];
        _fieldsTitle.Text = "04 · FERRAMENTA " + (t.Number is { } n ? $"T{n}" : "T?");
        (ToolKind Kind, string Name)[] kinds = _lathe ? LatheKinds : MillKinds;
        var kind = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, PlaceholderText = "Escolha o tipo" };
        kind.ItemsSource = kinds.Select(k => k.Name).ToArray();
        kind.SelectedIndex = Array.FindIndex(kinds, k => k.Kind == t.Kind);
        kind.SelectionChanged += (_, _) =>
        {
            if (kind.SelectedIndex < 0)
            {
                return;
            }

            t.Kind = kinds[kind.SelectedIndex].Kind;
            _edited = true;
            Render();
        };
        _fields.Children.Add(Row("Tipo de ferramenta", kind));
        CabinetPicker(t);
        Number("Número T", () => t.Number, v => t.Number = v is { } d ? (int)Math.Round(d) : null, integer: true);

        if (t.Kind is not { } k)
        {
            Note(t.FromProgram ? $"Chamada pelo programa{(t.Comment is { } c ? $" ({c})" : "")}, sem tipo no cabeçalho: escolha o tipo." : "Escolha o tipo da ferramenta.");
            return;
        }

        if (IsParting(k))
        {
            Number("Largura do inserto", () => t.InsertWidth, v => t.InsertWidth = v);
            Number("Raio do canto", () => t.CornerRadius, v => t.CornerRadius = v, hint: "vazio = canto vivo");
        }

        if (IsIso(k))
        {
            InsertLists(t);
        }

        if (IsThread(k))
        {
            ThreadLists(t);
        }

        if (!IsLathe(k))
        {
            Number("Diâmetro de corte", () => t.Diameter, v => t.Diameter = v);
            if (k == ToolKind.BullNoseEndMill)
            {
                Number("Raio de canto", () => t.CornerRadius, v => t.CornerRadius = v);
            }

            if (k == ToolKind.Drill)
            {
                Number("Ângulo da ponta", () => t.TipAngle, v => t.TipAngle = v, unit: "°");
            }

            Number("Comprimento de corte", () => t.CuttingLength, v => t.CuttingLength = v);
            Number("Ø do porta-ferramenta", () => t.HolderDiameter, v => t.HolderDiameter = v);
            Number("Comprimento do porta", () => t.HolderLength, v => t.HolderLength = v);
        }

        if (t.FromProgram)
        {
            string origin = t.FromCabinet ? "Chamada pelo programa; dados do armário" : "Vem do cabeçalho do programa";
            Note($"{origin}{(t.Comment is { } c ? $" ({c})" : "")}. Mudar aqui vale para a simulação; o texto do programa não muda.");
        }
    }

    /// <summary>WEB-FERR-ISO-02: forma, tamanho, raio da ponta e ângulo do suporte em listas; código completo opcional.</summary>
    private void InsertLists(ToolEntry t)
    {
        _header.TryGetValue(t.Number ?? 0, out HandoffTool? h);
        InsertIso? progIso = t.IsoCode is null ? InsertIso.Parse(h?.IsoCode) : null;
        InsertIso? iso = InsertIso.Parse(t.IsoCode);
        string I(double v) => v.ToString("0.###", CultureInfo.GetCultureInfo("pt-BR"));

        var shapeItems = new List<(string? Value, string Text)> { (null, progIso is { } p ? $"do programa: {p.Shape} {I(p.Size)} mm" : "não informada") };
        shapeItems.AddRange(Shapes.Select(s => ((string?)s, $"{s} · {InsertIso.Parse(s + Sizes[s][0])!.ShapeName}")));
        Pick("Forma da pastilha", shapeItems, iso?.Shape.ToString(), v =>
        {
            if (v is null)
            {
                t.IsoCode = null;
            }
            else
            {
                string[] sizes = Sizes[v];
                string cur = iso is null ? "" : ((int)iso.Size).ToString("00", CultureInfo.InvariantCulture);
                t.IsoCode = v + (sizes.Contains(cur) ? cur : sizes[(sizes.Length - 1) / 2]);
            }
        });

        string? size = iso is null ? null : ((int)iso.Size).ToString("00", CultureInfo.InvariantCulture);
        var sizeItems = iso is null
            ? new List<(string? Value, string Text)> { (null, progIso is { } pp ? $"do programa: {I(pp.Size)} mm" : "escolha a forma") }
            : Sizes[iso.Shape.ToString()].Append(size!).Distinct().Order().Select(s => ((string?)s, $"{int.Parse(s, CultureInfo.InvariantCulture)} mm")).ToList();
        Pick("Tamanho (aresta)", sizeItems, size, v =>
        {
            if (v is not null && iso is not null)
            {
                t.IsoCode = iso.Shape + v;
            }
        }, enabled: iso is not null);

        double? nose = iso?.NoseRadius ?? progIso?.NoseRadius;
        var radii = Radii.Concat(t.CornerRadius is > 0 and { } r && !Radii.Contains(r) ? [r] : []).Order();
        var radiusItems = new List<(string? Value, string Text)> { (null, "vazio = 0,4 na simulação" + (nose is { } nr ? $" (código: {I(nr)})" : "")) };
        radiusItems.AddRange(radii.Select(v => ((string?)v.ToString(CultureInfo.InvariantCulture), I(v))));
        Pick("Raio da ponta", radiusItems, t.CornerRadius is > 0 and { } cr ? cr.ToString(CultureInfo.InvariantCulture) : null,
            v => t.CornerRadius = v is null ? null : double.Parse(v, CultureInfo.InvariantCulture));

        double? kappa = InsertIso.HolderApproach(t.HolderCode);
        double? progKappa = InsertIso.HolderApproach(h?.Holder);
        var kappaItems = new List<(string? Value, string Text)> { (null, progKappa is { } pk && t.HolderCode is null && t.IsoCode is null ? $"do programa: {I(pk)}° ({h!.Holder})" : "não informado") };
        kappaItems.AddRange(Kappas.Select(q => ((string?)q.Kappa.ToString(CultureInfo.InvariantCulture), $"{I(q.Kappa)}°" + (kappa == q.Kappa && t.HolderCode is { } hc && !double.TryParse(hc, CultureInfo.InvariantCulture, out _) ? $" ({hc})" : $" (estilo {q.Style})"))));
        if (kappa is { } kk && !Kappas.Any(q => q.Kappa == kk))
        {
            kappaItems.Add((kk.ToString(CultureInfo.InvariantCulture), $"{I(kk)}° ({t.HolderCode})"));
        }

        Pick("Ângulo do suporte", kappaItems, kappa?.ToString(CultureInfo.InvariantCulture), v =>
        {
            // a lista grava só o ângulo (ex.: "93"); um código completo com o mesmo ângulo fica
            if (v is null)
            {
                t.HolderCode = null;
            }
            else if (InsertIso.HolderApproach(t.HolderCode)?.ToString(CultureInfo.InvariantCulture) != v)
            {
                t.HolderCode = v;
            }
        });

        var advanced = new StackPanel { Spacing = 8 };
        Text(advanced, "Código ISO da pastilha", t.IsoCode, h?.IsoCode is { } pi ? "do programa: " + pi : "ex.: DCMT11T308", v => t.IsoCode = v);
        Text(advanced, "Código do suporte", t.HolderCode, h?.Holder is { } ph ? "do programa: " + ph : "ex.: SDJCR2525M11", v => t.HolderCode = v);
        static bool Full(string? c) => c is { Length: > 0 } && !System.Text.RegularExpressions.Regex.IsMatch(c, @"^[A-Z]\d{2}$") && !char.IsDigit(c[0]);
        _fields.Children.Add(new Expander
        {
            Header = "Código completo (avançado)", Content = advanced, HorizontalAlignment = HorizontalAlignment.Stretch,
            IsExpanded = Full(t.IsoCode) || Full(t.HolderCode),
        });
        if (t.IsoCode is { } code && InsertIso.Parse(code) is null)
        {
            Note("Código da pastilha não reconhecido: o desenho usa a pastilha padrão (80°).");
        }
    }

    /// <summary>CODE-ROSCA-01: pastilha (16ER; 11NR/16NR) e suporte ou barra da lista; medidas da lista, mudáveis (vazio = a da lista).</summary>
    private void ThreadLists(ToolEntry t)
    {
        bool inside = t.Kind == ToolKind.ThreadInternal;
        string er = inside ? "NR" : "ER";
        _header.TryGetValue(t.Number ?? 0, out HandoffTool? h);
        ThreadHolder shown = LatheToolShape.ThreadHolderOf(Drawn(t), inside);
        string? cur = t.IsoCode?.ToUpperInvariant();
        var inserts = new List<(string? Value, string Text)>
        {
            (null, "não informada" + (h?.IsoCode is { } pi && t.IsoCode is null ? $" (do programa: {pi})" : $" (desenho: {shown.InsertSize}{er})")),
        };
        foreach (string z in inside ? new[] { "11", "16" } : ["16", "11"])
        {
            inserts.Add((z + er, $"{z}{er} (aresta {(z == "16" ? "16,5" : "11")})"));
        }

        if (cur is not null && !inserts.Any(i => i.Value == cur))
        {
            inserts.Add((cur, cur));
        }

        Pick("Pastilha", inserts, cur, v => t.IsoCode = v);

        ThreadHolder? known = ThreadHolder.Find(t.HolderCode);
        var holders = new List<(string? Value, string Text)>
        {
            (null, "não informado" + (h?.Holder is { } ph && t.HolderCode is null ? $" (do programa: {ph})" : " (desenho padrão)")),
        };
        holders.AddRange(ThreadHolder.Catalog.Where(x => x.Internal == inside).Select(x => ((string?)x.Code, x.Code + (inside ? $" · Ø{x.D}" : $" · {x.Shank}×{x.Shank}"))));
        holders.Add(("_outro", "Outro: digitar as medidas" + (t.HolderCode is { } oc && known is null && oc != "OUTRO" ? $" ({oc})" : "")));
        string? selected = t.HolderCode is null ? null : known is { } kh && kh.Internal == inside ? kh.Code : "_outro";
        Pick(inside ? "Barra" : "Suporte", holders, selected, v =>
        {
            if (v == "_outro")
            {
                t.HolderCode = t.HolderCode is { } c && ThreadHolder.Find(c) is null ? c : "OUTRO";
            }
            else
            {
                t.HolderCode = v;
                if (ThreadHolder.Find(v) is { } found && t.IsoCode is null)
                {
                    t.IsoCode = found.InsertSize + er;
                }
            }

            (t.ThreadShank, t.ThreadB, t.ThreadBarDiameter, t.ThreadF, t.ThreadL, t.ThreadL1, t.ThreadDmin) = (null, null, null, null, null, null, null);
        });

        (string Label, Func<double?> Get, Action<double?> Set, double List)[] fields = inside
            ?
            [
                ("Ød da barra", () => t.ThreadBarDiameter, v => t.ThreadBarDiameter = v, shown.D), ("f (eixo à ponta)", () => t.ThreadF, v => t.ThreadF = v, shown.F),
                ("L", () => t.ThreadL, v => t.ThreadL = v, shown.L), ("L1", () => t.ThreadL1, v => t.ThreadL1 = v, shown.L1),
                ("Dmin (furo mínimo)", () => t.ThreadDmin, v => t.ThreadDmin = v, shown.Dmin),
            ]
            :
            [
                ("Cabo", () => t.ThreadShank, v => t.ThreadShank = v, shown.Shank), ("L", () => t.ThreadL, v => t.ThreadL = v, shown.L),
                ("L1", () => t.ThreadL1, v => t.ThreadL1 = v, shown.L1), ("B", () => t.ThreadB, v => t.ThreadB = v, shown.B),
            ];
        foreach ((string label, Func<double?> get, Action<double?> set, double list) in fields)
        {
            // vazio = a medida da lista (aparece como dica); igual à da lista também fica vazio
            Number(label, get, v => set(v is { } d && Math.Abs(d - list) < 1e-9 ? null : v), hint: "lista: " + list.ToString("0.###", CultureInfo.GetCultureInfo("pt-BR")));
        }

        Note(ThreadHolder.Find(t.HolderCode) is null && t.HolderCode is null
            ? $"Sem suporte: o desenho usa o {shown.Code} como ilustração."
            : "Medidas da lista (valores típicos de catálogo): confira com o seu fornecedor. Medida digitada vale sobre a da lista.");
    }

    private void Pick(string label, List<(string? Value, string Text)> items, string? value, Action<string?> set, bool enabled = true)
    {
        var combo = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, IsEnabled = enabled };
        combo.ItemsSource = items.Select(i => i.Text).ToArray();
        combo.SelectedIndex = Math.Max(0, items.FindIndex(i => i.Value == value));
        combo.SelectionChanged += (_, _) =>
        {
            if (combo.SelectedIndex < 0)
            {
                return;
            }

            set(items[combo.SelectedIndex].Value);
            _edited = true;
            Render();
        };
        _fields.Children.Add(Row(label, combo));
    }

    private void Number(string label, Func<double?> get, Action<double?> set, bool integer = false, string? hint = null, string unit = "mm")
    {
        var input = new NumericUpDown
        {
            Value = get() is { } v && double.IsFinite(v) && (hint is null || v > 0) ? (decimal)Math.Round(v, 3) : null,
            FormatString = integer ? "0" : "0.###", Increment = 1, ShowButtonSpinner = false, Watermark = hint,
            InnerRightContent = integer ? null : new TextBlock { Text = unit, Opacity = 0.6, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) },
        };
        input.ValueChanged += (_, e) =>
        {
            set(e.NewValue is { } d ? (double)d : null);
            _edited = true;
            RefreshLight();
        };
        input.LostFocus += (_, _) => Render();
        _fields.Children.Add(Row(label, input));
    }

    private void Text(StackPanel host, string label, string? value, string hint, Action<string?> set)
    {
        var box = new TextBox { Text = value ?? "", Watermark = hint, MaxLength = 40 };
        box.TextChanged += (_, _) =>
        {
            string v = (box.Text ?? "").Trim().ToUpperInvariant();
            set(v.Length == 0 ? null : v);
            _edited = true;
            RefreshLight();
        };
        box.LostFocus += (_, _) => Render();
        host.Children.Add(Row(label, box));
    }

    /// <summary>Durante a digitação: só o desenho e o resumo (refazer os campos tiraria o foco do campo).</summary>
    private void RefreshLight() => Changed?.Invoke();

    private void Note(string text) =>
        _fields.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 12, Opacity = 0.8 });

    /// <summary>
    /// BANCO-T-01: T sem Ø escolhe a ferramenta no armário (copia tipo e medidas cadastradas; o T continua o do programa).
    /// </summary>
    private void CabinetPicker(ToolEntry t)
    {
        if (_cabinet.Count == 0 || (t.Diameter is not null && !t.FromCabinet))
        {
            return;
        }

        var combo = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, PlaceholderText = "Do armário…" };
        Avalonia.Automation.AutomationProperties.SetName(combo, "Escolher a ferramenta do armário");
        combo.ItemsSource = _cabinet.Select(ToolBankPick.Label).ToArray();
        combo.SelectionChanged += (_, _) =>
        {
            if (combo.SelectedIndex < 0)
            {
                return;
            }

            t.Take(_cabinet[combo.SelectedIndex]);
            _edited = true;
            Render();
        };
        _fields.Children.Add(combo);
        if (t.Diameter is null)
        {
            _fields.Children.Add(new TextBlock
            {
                Text = $"{(t.Number is { } n ? $"T{n}" : "Este T")} sem dados no programa. A simulação usa o Ø padrão de {_defaultDiameter.ToString("0.###", CultureInfo.GetCultureInfo("pt-BR"))} mm.",
                FontSize = 11, TextWrapping = TextWrapping.Wrap, Foreground = UiKitStatus("pending"),
            });
        }
    }

    private static Control Row(string label, Control input)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,180") };
        g.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
        Grid.SetColumn(input, 1);
        input.HorizontalAlignment = HorizontalAlignment.Stretch;
        g.Children.Add(input);
        return g;
    }

    /// <summary>Ferramenta em edição: cada medida pode estar vazia (nada suposto).</summary>
    private sealed class ToolEntry
    {
        public ToolKind? Kind { get; set; }
        public int? Number { get; set; }
        public double? Diameter { get; set; }
        public double? CornerRadius { get; set; }
        public double? TipAngle { get; set; }
        public double? CuttingLength { get; set; }
        public double? HolderDiameter { get; set; }
        public double? HolderLength { get; set; }
        public double? InsertWidth { get; set; }
        public string? IsoCode { get; set; }
        public string? HolderCode { get; set; }
        public double? ThreadShank { get; set; }
        public double? ThreadB { get; set; }
        public double? ThreadBarDiameter { get; set; }
        public double? ThreadF { get; set; }
        public double? ThreadL { get; set; }
        public double? ThreadL1 { get; set; }
        public double? ThreadDmin { get; set; }
        public bool FromProgram { get; set; }

        /// <summary>BANCO-T-01: os dados vieram do armário nesta edição (a escolha continua à mão para trocar).</summary>
        public bool FromCabinet { get; set; }
        public string? Comment { get; set; }

        /// <summary>Ferramenta nova: só o número e o porta-ferramenta (últimas medidas salvas, como no web; aparece no campo).</summary>
        public static ToolEntry Blank(int number, (double D, double L) holder) =>
            new() { Number = number, HolderDiameter = holder.D, HolderLength = holder.L };

        public static ToolEntry From(SetupTool t)
        {
            bool lathe = t.IsLathe;
            bool parting = IsParting(t.Kind);
            return new ToolEntry
            {
                Kind = t.Kind, Number = t.Number, IsoCode = t.IsoCode, HolderCode = t.HolderCode,
                Diameter = lathe ? null : t.Diameter,
                CornerRadius = t.CornerRadius > 0 ? t.CornerRadius : null,
                TipAngle = t.Kind == ToolKind.Drill ? t.TipAngle : null,
                CuttingLength = lathe ? null : t.CuttingLength,
                HolderDiameter = lathe ? null : t.HolderDiameter,
                HolderLength = lathe ? null : t.HolderLength,
                InsertWidth = parting ? t.InsertWidth : null,
                ThreadShank = t.ThreadShank, ThreadB = t.ThreadB, ThreadBarDiameter = t.ThreadBarDiameter, ThreadF = t.ThreadF,
                ThreadL = t.ThreadL, ThreadL1 = t.ThreadL1, ThreadDmin = t.ThreadDmin,
            };
        }

        /// <summary>BANCO-T-01: tipo e medidas da ferramenta do armário; o que o armário não tem fica como está.</summary>
        public void Take(BankTool from)
        {
            if (from.Type is { } type && BankToolTypes.ToToolKind(type) is { } kind && MillKinds.Any(k => k.Kind == kind))
            {
                Kind = kind;
            }

            Diameter = from.Diameter ?? Diameter;
            CornerRadius = from.CornerRadius ?? CornerRadius;
            TipAngle = from.TipAngle ?? TipAngle;
            CuttingLength = from.CuttingLength ?? CuttingLength;
            HolderDiameter = from.HolderDiameter ?? HolderDiameter;
            HolderLength = from.HolderLength ?? HolderLength;
            FromCabinet = true;
        }

        /// <summary>Campo que o cabeçalho FERRAMENTA trouxe (nome do <see cref="ProgramSetupHeader.KnownFields"/>).</summary>
        public void Take(string field, SetupTool from)
        {
            switch (field)
            {
                case nameof(SetupTool.Diameter): Diameter = from.Diameter; break;
                case nameof(SetupTool.CornerRadius): CornerRadius = from.CornerRadius; break;
                case nameof(SetupTool.TipAngle): TipAngle = from.TipAngle; break;
                case nameof(SetupTool.CuttingLength): CuttingLength = from.CuttingLength; break;
                case nameof(SetupTool.InsertWidth): InsertWidth = from.InsertWidth; break;
            }
        }

        /// <summary>
        /// Para o desenho: medida vazia vira NaN (o desenho mostra "?"). Para salvar: os campos que a tela não mostra para o tipo levam
        /// o valor do modelo (não são usados, como no web); os mostrados já foram conferidos.
        /// </summary>
        public SetupTool ToSetupTool(bool forDrawing)
        {
            ToolKind kind = Kind ?? ToolKind.FlatEndMill;
            bool lathe = IsLathe(kind);
            double Shown(double? v, double model) => v ?? (forDrawing ? double.NaN : model);
            var t = new SetupTool
            {
                Kind = kind, Number = Number ?? 0, IsoCode = IsoCode, HolderCode = HolderCode == "OUTRO" ? null : HolderCode,
                Diameter = lathe ? 10 : Shown(Diameter, 10),
                CuttingLength = lathe ? 25 : Shown(CuttingLength, 25),
                HolderDiameter = lathe ? 35 : Shown(HolderDiameter, 35),
                HolderLength = lathe ? 45 : Shown(HolderLength, 45),
                InsertWidth = IsParting(kind) ? Shown(InsertWidth, SetupTool.DefaultInsertWidth) : SetupTool.DefaultInsertWidth,
                // S5: o ângulo da rosca do cabeçalho (A60) segue junto, para gravar no programa sem perder
                TipAngle = kind == ToolKind.Drill ? Shown(TipAngle, SetupTool.DefaultDrillTipAngle)
                    : IsThread(kind) && TipAngle is > 0 and { } thread ? thread : SetupTool.DefaultDrillTipAngle,
                CornerRadius = lathe || kind == ToolKind.BullNoseEndMill ? CornerRadius ?? 0 : kind == ToolKind.BallEndMill && Diameter is { } d ? d / 2 : 0,
                ThreadShank = ThreadShank, ThreadB = ThreadB, ThreadBarDiameter = ThreadBarDiameter, ThreadF = ThreadF,
                ThreadL = ThreadL, ThreadL1 = ThreadL1, ThreadDmin = ThreadDmin,
            };
            if (!IsIso(kind) && !IsThread(kind))
            {
                // S5: o suporte do bedame vindo do cabeçalho (SUP MGEHR2525-3) fica; a tela não tem campo para ele
                (t.IsoCode, t.HolderCode) = (null, IsParting(kind) ? t.HolderCode : null);
            }

            if (!IsThread(kind))
            {
                (t.ThreadShank, t.ThreadB, t.ThreadBarDiameter, t.ThreadF, t.ThreadL, t.ThreadL1, t.ThreadDmin) = (null, null, null, null, null, null, null);
            }

            return t;
        }
    }
}
