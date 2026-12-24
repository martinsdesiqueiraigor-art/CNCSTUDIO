using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;

namespace CncStudio.App.Modules;

/// <summary>
/// CAM-RESTO3D-01: "Usinar resto" de uma operação 3D: o painel com as fresas do armário e quanto sobraria com cada uma, e o que a operação
/// criada mostra nas propriedades. O Core (<see cref="CamRest3D"/>) calcula fora da tela; nenhuma ferramenta é criada nem escolhida aqui.
/// </summary>
public partial class JobView
{
    internal const string RestButton = "Usinar resto";

    /// <summary>O que o painel sabe: refeito quando o bruto por operação muda.</summary>
    private sealed class RestWork(CamStockTimeline timeline)
    {
        public CamStockTimeline Timeline { get; } = timeline;

        public CancellationTokenSource Cancel { get; } = new();

        public CamRest3D? Rest { get; set; }

        public string? Problem { get; set; }

        /// <summary>Previsão por ferramenta (posição na lista do armário).</summary>
        public Dictionary<int, RestForecast> Forecasts { get; } = [];

        /// <summary>Todas as previsões prontas; <see cref="LargestFlat"/> só é procurada quando nenhuma limpa.</summary>
        public bool Done { get; set; }

        public double? LargestFlat { get; set; }
    }

    private int? _restSource;
    private RestWork? _restWork;
    private readonly HashSet<int> _restChecked = []; // número F
    private string _restMin = "";
    private Action? _restFill;

    private static string RestVolume(double mm3) => mm3 < 1 ? "menos de 1 mm³" : Volume(mm3);

    private void OpenRest(int source)
    {
        if (AskFirst(() => OpenRest(source)))
        {
            return;
        }

        _validarOpen = false;
        _holePanelOpen = false;
        SetTab(1);
        GoToTree(t => t.Kind == "op" && t.Index == source);
        CloseRest();
        _restSource = source;
        _restChecked.Clear();
        _restMin = "";
        BuildProps();
    }

    /// <summary>Fecha o painel e para o cálculo; quem chama refaz as propriedades.</summary>
    private void CloseRest()
    {
        _restWork?.Cancel.Cancel();
        _restWork = null;
        _restSource = null;
        _restFill = null;
    }

    /// <summary>Menu da operação 3D na árvore (botão direito).</summary>
    private void AttachRestMenu(Control row, int index)
    {
        if (!CamRest3D.Applies(_job.Operations[index]))
        {
            return;
        }

        var item = new MenuItem { Header = RestButton + "…" };
        item.Click += (_, _) => OpenRest(index);
        row.ContextFlyout = new MenuFlyout { Items = { item } };
    }

    /// <summary>Começa (ou recomeça) o cálculo quando há bruto por operação pronto.</summary>
    private async void StartRest(int source)
    {
        if (_leftover is not { } leftover || FreshTimeline is not { } timeline || ReferenceEquals(_restWork?.Timeline, timeline))
        {
            return;
        }

        _restWork?.Cancel.Cancel();
        var work = new RestWork(timeline);
        _restWork = work;
        CancellationToken cancel = work.Cancel.Token;
        CamJob copy = _job.Copy();
        copy.PartMesh = _job.PartMesh;
        ToolBank? bank = ActiveBank;
        try
        {
            (work.Rest, work.Problem) = await Task.Run(() =>
            {
                lock (timeline)
                {
                    CamRest3D? rest = CamRest3D.Open(copy, timeline, leftover.Source, source, bank, out string? problem);
                    return (rest, problem);
                }
            }, cancel);
            Fill();
            if (work.Rest is not { } open)
            {
                return;
            }

            IReadOnlyList<BankTool> tools = CamRest3D.Tools(bank);
            for (int i = 0; i < tools.Count; i++)
            {
                BankTool tool = tools[i];
                work.Forecasts[i] = await Task.Run(() => open.Predict(tool, cancel), cancel);
                Fill();
            }

            if (!work.Forecasts.Values.Any(open.Clears))
            {
                work.LargestFlat = await Task.Run(() => open.LargestFlat(cancel), cancel);
            }

            work.Done = true;
            Fill();
        }
        catch (OperationCanceledException)
        {
            // o painel fechou ou o trabalho mudou
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            work.Rest = null;
            work.Problem = "Previsão não calculada: " + e.Message;
            Fill();
        }

        void Fill()
        {
            if (ReferenceEquals(_restWork, work))
            {
                _restFill?.Invoke();
            }
        }
    }

    /// <summary>O bruto por operação voltou: o painel aberto recalcula com ele.</summary>
    private void RestStockReady()
    {
        if (_restSource is { } source)
        {
            StartRest(source);
            _restFill?.Invoke();
        }
    }

    private void RestPanel(int source)
    {
        CamOperationSpec s = _job.Operations[source];
        IReadOnlyList<BankTool> tools = CamRest3D.Tools(ActiveBank);
        PropsPanel.Children.Add(new TextBlock { Text = RestButton, FontSize = 18, FontWeight = FontWeight.Bold });
        PropsPanel.Children.Add(new TextBlock { Text = $"{(s.Label.Length > 0 ? s.Label : CamJobInfo.KindName(s))}, da op. {source + 1}", FontSize = 12, Opacity = 0.75, TextWrapping = TextWrapping.Wrap });
        var now = new StackPanel();
        PropsPanel.Children.Add(now);
        PropsPanel.Children.Add(Caps("FERRAMENTAS DO ARMÁRIO"));
        PropsPanel.Children.Add(Note(tools.Count == 0 ? "O armário não tem fresa de topo, toroidal ou esférica ativa com Ø."
            : "Marque uma ou mais. Ao lado, quanto sobraria usando só ela."));

        var values = new List<TextBlock>();
        foreach (BankTool tool in tools)
        {
            int f = tool.Number;
            var name = new TextBlock { Text = tool.Name is { Length: > 0 } named ? named : $"Ferramenta F{f}", FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis };
            var box = new CheckBox
            {
                IsChecked = _restChecked.Contains(f), MinHeight = 0,
                Content = new StackPanel
                {
                    Children = { name, new TextBlock { Text = $"F{f} · Ø{tool.Diameter:0.###}" + (tool.ToCheck ? " · a conferir" : ""), FontSize = 11, Foreground = CamColors.MutedBrush } },
                },
            };
            name.FontWeight = box.IsChecked == true ? FontWeight.Bold : FontWeight.Normal;
            box.IsCheckedChanged += (_, _) =>
            {
                bool on = box.IsChecked == true;
                name.FontWeight = on ? FontWeight.Bold : FontWeight.Normal;
                if (on ? _restChecked.Add(f) : _restChecked.Remove(f))
                {
                    _restFill?.Invoke();
                }
            };
            var value = new TextBlock { FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
            values.Add(value);
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 2) };
            row.Children.Add(box);
            Grid.SetColumn(value, 1);
            row.Children.Add(value);
            PropsPanel.Children.Add(row);
        }

        var none = new StackPanel();
        PropsPanel.Children.Add(none);

        var min = new TextBox { Text = _restMin, Width = 80, MinHeight = 26, Padding = new Thickness(6, 3), Watermark = "digite", FontSize = 12 };
        ToolTip.SetTip(min, "Resto mais fino que isto fica. Nenhum valor é sugerido; sem ele a operação não é criada.");
        var line = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), ColumnSpacing = 6, Margin = new Thickness(0, 6, 0, 0) };
        line.Children.Add(new TextBlock { Text = CamJobInfo.RestThinField, FontSize = 12, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
        Grid.SetColumn(min, 1);
        line.Children.Add(min);
        var unit = new TextBlock { Text = "mm", FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(unit, 2);
        line.Children.Add(unit);
        PropsPanel.Children.Add(line);

        var sum = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
        PropsPanel.Children.Add(sum);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 6, 0, 0), HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = new Button { Content = "Cancelar", Padding = new Thickness(12, 5) };
        cancel.Click += (_, _) =>
        {
            CloseRest();
            BuildProps();
        };
        var create = new Button { Padding = new Thickness(12, 5) };
        create.Classes.Add("accent");
        create.Click += (_, _) => CreateRest(source, [.. tools.Where(t => _restChecked.Contains(t.Number))]);
        ToolTip.SetShowOnDisabled(create, true);
        buttons.Children.Add(cancel);
        buttons.Children.Add(create);
        PropsPanel.Children.Add(buttons);

        min.TextChanged += (_, _) =>
        {
            _restMin = min.Text ?? "";
            Fill();
        };
        _restFill = Fill;
        StartRest(source);
        Fill();

        void Fill()
        {
            // o cálculo guardado só vale para o bruto de agora
            RestWork? work = _restWork is { } w && ReferenceEquals(w.Timeline, FreshTimeline) ? w : null;
            CamRest3D? rest = work?.Rest;
            string? problem = work?.Problem ?? (work is null ? RestWhy() : null);
            now.Children.Clear();
            now.Children.Add(problem is not null ? UiKit.StatusNote(problem, "pending")
                : rest is null ? UiKit.StatusNote("Calculando a sobra…", "neutral")
                : UiKit.StatusNote($"Sobra hoje: {RestVolume(rest.Now.Volume)}, até {rest.Now.Height.ToString("0.0", Br)} mm de altura", "pending"));

            for (int i = 0; i < values.Count; i++)
            {
                bool ready = work?.Forecasts.ContainsKey(i) == true;
                values[i].Text = ready ? RestVolume(work!.Forecasts[i].Volume) : problem is not null ? "–" : "…";
                values[i].Foreground = ready && rest!.Clears(work!.Forecasts[i]) ? UiKit.Status("ok").Fg : CamColors.MutedBrush;
            }

            none.Children.Clear();
            if (work is { Done: true } && rest is not null && !work.Forecasts.Values.Any(rest.Clears))
            {
                none.Children.Add(UiKit.StatusNote("Nenhuma fresa do armário limpa este canto sozinha. " + (work.LargestFlat is { } d
                    ? $"Uma fresa de topo de até Ø{d.ToString("0.#", Br)} limparia." : "Nem uma fresa de topo Ø1 limparia."), "pending"));
            }

            int[] picked = [.. Enumerable.Range(0, tools.Count).Where(i => _restChecked.Contains(tools[i].Number))];
            sum.Children.Clear();
            if (rest is not null && picked.Length > 0 && picked.All(work!.Forecasts.ContainsKey))
            {
                RestForecast together = rest.Together(picked.Select(i => work.Forecasts[i]));
                sum.Children.Add(UiKit.StatusNote($"{(picked.Length == 1 ? "Com a marcada" : "Com as marcadas")}: {RestVolume(together.Volume)} de sobra (previsão)", rest.Clears(together) ? "ok" : "pending"));
            }

            bool typed = RestMinimum() is not null;
            create.Content = picked.Length == 1 ? "Criar 1 operação" : $"Criar {picked.Length} operações";
            create.IsEnabled = rest is not null && picked.Length > 0 && typed;
            ToolTip.SetTip(create, create.IsEnabled ? "Uma operação por fresa, da maior para a menor."
                : rest is null ? "A sobra ainda não foi calculada." : picked.Length == 0 ? "Marque ao menos uma ferramenta." : $"Digite \"{CamJobInfo.RestThinField}\", maior que zero.");
        }
    }

    private double? RestMinimum() => CamJobStock.ParseTyped(_restMin.Trim()) is > 0 and var v ? v : null;

    /// <summary>Por que ainda não há sobra para mostrar; null = calculando.</summary>
    private string? RestWhy() => _stockBusy || _startPending ? null
        : !_stockOn && FreshTimeline is null ? "Ligue o Bruto por operação: a sobra vem dele."
        : _stockProblem is { } problem ? "Bruto por operação não calculado: " + problem
        : _leftover is null ? _compareProblem ?? "Sem a peça 3D para comparar: mostre a peça no 3D." : null;

    private void CreateRest(int source, IReadOnlyList<BankTool> tools)
    {
        if (_restWork?.Rest is not { } rest || !ReferenceEquals(_restWork.Timeline, FreshTimeline) || tools.Count == 0 || RestMinimum() is not { } min)
        {
            return;
        }

        CloseRest();
        Snap();
        IReadOnlyList<int> made = CamRest3D.Add(_job, source, rest.Last, tools, min);
        Reposition(p => p >= made[0] ? p + made.Count : p);
        _opTab = "estrategia"; // os campos que faltam estão lá
        Refresh(op: made[0]);
        Errors.Text = (made.Count == 1 ? "• Operação criada na árvore" : $"• {made.Count} operações de resto criadas na árvore") + ". Digite o passo lateral e o passe em Z e confira a rotação e os avanços.";
    }

    // ---------------------------------------------------------------- propriedades da operação de resto

    private StackPanel? _restResult;

    /// <summary>Aba Estratégia do resto 3D: onde corta, os três campos e a sobra depois dele.</summary>
    private void RestProps(int i, CamOperationSpec s, Surface3DParams sf)
    {
        Section("Onde cortar");
        int source = CamRest3D.SourceOf(_job, i);
        CamOperationSpec? from = source >= 0 ? _job.Operations[source] : null;
        string where = from is null ? "A operação de origem não existe mais."
            : $"Sobra da op. {source + 1}" + (from.ContourIndex < 0 ? "" : $", dentro do {JobGeometry.LimitName(_job, from) ?? $"contorno {from.ContourIndex + 1}"}");
        PropsPanel.Children.Add(new TextBlock { Text = where, FontSize = 12, TextWrapping = TextWrapping.Wrap });
        PropsPanel.Children.Add(Note("Recalcula quando uma operação de cima muda."));

        Section("Resto");
        Num(i, CamJobInfo.Surface3DStepOverField, "mm", sf.StepOver, (x, v) => x with { Surface3D = x.Surface3D! with { StepOver = v } },
            check: v => v <= 0 ? "O passo lateral precisa ser maior que zero." : s.Tool.Diameter > 0 && v > s.Tool.Diameter ? "O passo lateral vai até o Ø da ferramenta." : null, caption: "Passo lateral");
        Num(i, CamNewOpValues.StepField, "mm", s.Levels.StepDown, (x, v) => x with { Levels = x.Levels with { StepDown = v } });
        Num(i, CamJobInfo.RestThinField, "mm", sf.Rest!.MinRest, (x, v) => x with { Surface3D = x.Surface3D! with { Rest = x.Surface3D.Rest! with { MinRest = v } } },
            check: v => v <= 0 ? "Precisa ser maior que zero." : null);

        Section("Resultado");
        _restResult = new StackPanel { Spacing = 3, Tag = i };
        PropsPanel.Children.Add(_restResult);
        FillRestResult();
    }

    private void FillRestResult()
    {
        if (_restResult is not { Tag: int index } panel)
        {
            return;
        }

        panel.Children.Clear();
        if (_shownPending)
        {
            panel.Children.Add(Note("Os números daqui saem depois do OK."));
        }
        else if (_startPending || _stockBusy)
        {
            panel.Children.Add(Note("Calculando o material das operações anteriores…"));
        }
        else if (_stockTimeline is { } timeline && timeline.States.Count == _job.Operations.Count && CamRest3D.Result(_job, timeline, index) is { } r)
        {
            panel.Children.Add(UiKit.StatusNote($"Sobra depois desta operação: {RestVolume(r.After.Volume)} (antes, {RestVolume(r.Before.Volume)})", SurfaceRest.Clears(r.Before, r.After) ? "ok" : "pending"));
            panel.Children.Add(Note(CamStockCompare.Disclaimer));
        }
        else
        {
            panel.Children.Add(Note(index < _build.Items.Count && _build.Items[index].Error is { } error ? error : "Sem bruto calculado para esta operação."));
        }
    }
}
