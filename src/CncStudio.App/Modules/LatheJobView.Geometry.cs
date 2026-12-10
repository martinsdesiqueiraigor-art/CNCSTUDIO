using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using CncStudio.Core.Cam;
using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Parsing;

namespace CncStudio.App.Modules;

/// <summary>
/// TORNO-PERFIL-01: aba Geometria da operação de torneamento (modo, região, trechos e limites de Z), caixa Encadear e desenho com os
/// três contornos, como as telas Torno-Operacao e Torno-Trabalho do quadro.
/// </summary>
public partial class LatheJobView
{
    /// <summary>Marca da operação quando os trechos marcados não formam um pedaço (fica Incompleta; o motivo vai na aba).</summary>
    private const string TrechosField = "Trechos seguidos";

    /// <summary>Caixas marcadas que não viraram região (salteadas ou nenhuma), por operação: só para a tela mostrar o que o usuário marcou.</summary>
    private readonly Dictionary<int, HashSet<int>> _pendingChecks = [];

    private LatheContourKind KindOf(LatheOperationSpec s) => s.IsInternal ? LatheContourKind.Bore : LatheContourKind.Outside;

    /// <summary>Números (de 1 em diante) dos trechos marcados na operação.</summary>
    private HashSet<int> CheckedOf(int i, LatheOperationSpec s, LatheProfile contour)
    {
        if (_pendingChecks.TryGetValue(i, out HashSet<int>? pending) && s.MissingFields.Contains(TrechosField))
        {
            return pending;
        }

        LatheRegion? r = s.Turning?.Region;
        int from = r?.From ?? 1, to = r?.To ?? contour.Segments.Count;
        return [.. Enumerable.Range(from, Math.Max(0, Math.Min(to, contour.Segments.Count) - from + 1))];
    }

    private static bool SelectingTrechos(LatheOperationSpec s) => s.Turning?.Region is { From: not null } or { To: not null } || s.MissingFields.Contains(TrechosField);

    /// <summary>Aplica as caixas marcadas: seguidas viram From/To; salteadas ou nenhuma deixam a operação Incompleta com o motivo.</summary>
    private void ApplyChecks(int i, HashSet<int> marked)
    {
        if (LatheRegions.FromChecked([.. marked], out _) is { } range)
        {
            _pendingChecks.Remove(i);
            Edit(i, x => LatheJobInfo.SetMissing(x with { Turning = x.Turning! with { Region = (x.Turning.Region ?? new LatheRegion()) with { From = range.From, To = range.To } } }, TrechosField, false), rebuild: true);
            return;
        }

        _pendingChecks[i] = marked;
        Edit(i, x => LatheJobInfo.SetMissing(x, TrechosField, true), rebuild: true);
    }

    /// <summary>Aba Geometria (só no torneamento).</summary>
    private void GeometryTab(int i, LatheOperationSpec s, TurningParams t)
    {
        Section("Modo");
        Segmented(["Externo", "Interno", "Face"], s.IsInternal ? 1 : 0, k =>
        {
            if (k == 2)
            {
                Errors.Text = "• Face: use a operação Faceamento.";
                return;
            }

            bool internalMode = k == 1;
            if (internalMode != s.IsInternal)
            {
                // trocar o contorno zera os trechos (eles são de outro contorno); os limites de Z ficam
                _pendingChecks.Remove(i);
                Edit(i, x => LatheJobInfo.SetMissing(x with { Turning = x.Turning! with { Internal = internalMode, Region = x.Turning.Region is { } rg ? rg with { From = null, To = null } : null } }, TrechosField, false), rebuild: true);
            }
        }, disabled: 2, tip: "Face: use a operação Faceamento");

        LatheProfile? contour = _job.ContourFor(s);
        if (s.IsInternal && _job.Bore is null)
        {
            PropsPanel.Children.Add(UiKit.StatusNote(_job.Profile is null || t.Region is { IsFull: false } ? LatheRegions.NoBore
                : "Sem furo no trabalho: esta operação usa o perfil da peça, como antes. Para escolher trechos do furo, abra um DXF com o furo.", "pending"));
        }

        if (contour is null)
        {
            if (_job.Profile is null)
            {
                PropsPanel.Children.Add(UiKit.StatusNote("Informe o perfil da peça primeiro (DXF ou pontos, na Preparação).", "pending"));
            }

            LimitsSection(i, t);
            return;
        }

        Section("Região");
        bool trechos = SelectingTrechos(s);
        Segmented(["Perfil completo", "Selecionar trechos"], trechos ? 1 : 0, k =>
        {
            if (k == 0 && trechos)
            {
                _pendingChecks.Remove(i);
                Edit(i, x => LatheJobInfo.SetMissing(x with { Turning = x.Turning! with { Region = x.Turning.Region is { } rg && (rg with { From = null, To = null }) is { IsFull: false } kept ? kept : null } }, TrechosField, false), rebuild: true);
            }
            else if (k == 1 && !trechos)
            {
                ApplyChecks(i, [.. Enumerable.Range(1, contour.Segments.Count)]);
            }
        });

        IReadOnlyList<string> names = LatheContours.SegmentNames(contour, KindOf(s));
        HashSet<int> marked = CheckedOf(i, s, contour);
        for (int k = 0; k < contour.Segments.Count; k++)
        {
            int number = k + 1;
            Segment2 g = contour.Segments[k];
            var box = new CheckBox { IsChecked = trechos && marked.Contains(number), IsEnabled = trechos, FontSize = 12, MinHeight = 22, Padding = new Avalonia.Thickness(4, 0) };
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 6 };
            row.Children.Add(box);
            var name = new TextBlock { Text = $"{number} · {names[k]}", FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Foreground = Avalonia.Media.Brush.Parse(box.IsChecked == true ? "#F5B26B" : "#C3C8CE") };
            Grid.SetColumn(name, 1);
            row.Children.Add(name);
            var range = new TextBlock { Text = ZRange(g), FontSize = 11, Opacity = 0.65, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(range, 2);
            row.Children.Add(range);
            Avalonia.Automation.AutomationProperties.SetName(box, $"Trecho {number}: {names[k]}");
            box.IsCheckedChanged += (_, _) =>
            {
                if (_busy)
                {
                    return;
                }

                HashSet<int> now = [.. marked];
                if (box.IsChecked == true)
                {
                    now.Add(number);
                }
                else
                {
                    now.Remove(number);
                }

                ApplyChecks(i, now);
            };
            PropsPanel.Children.Add(row);
        }

        if (s.MissingFields.Contains(TrechosField))
        {
            PropsPanel.Children.Add(UiKit.StatusNote(marked.Count == 0 ? "Marque pelo menos um trecho." : LatheRegions.NotContiguous, "pending"));
        }

        PropsPanel.Children.Add(new TextBlock { Text = "Marcar na lista ou clicar no desenho: os dois andam juntos.", FontSize = 11, Opacity = 0.65, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
        LimitsSection(i, t);
        RestSection(i, t);
    }

    /// <summary>
    /// TORNO-RESTO-01: seção "Rebaixo e resto" da aba Geometria (imagem de referência aprovada pelo Igor em 10/12): o alcance da
    /// pastilha, o campo Rebaixo, a caixa "Só o resto das operações anteriores" e a nota do resto que fica (ou do que esta corta).
    /// </summary>
    private void RestSection(int i, TurningParams t)
    {
        Section("Rebaixo e resto");
        LatheOpReach? info = LatheRest.ForOperation(_job, i);
        PropsPanel.Children.Add(new TextBlock
        {
            Text = info?.Angle is { } a ? "Alcance desta pastilha: " + a.Describe() : "Alcance desta pastilha: não conferido (falta o código da pastilha ou do suporte).",
            FontSize = 12, Opacity = 0.8, TextWrapping = Avalonia.Media.TextWrapping.Wrap,
        });
        var combo = new ComboBox { ItemsSource = UndercutLabels, SelectedIndex = t.Undercut == LatheUndercut.Reach ? 1 : 0, HorizontalAlignment = HorizontalAlignment.Stretch, FontSize = 12 };
        Avalonia.Automation.AutomationProperties.SetName(combo, "Rebaixo");
        combo.SelectionChanged += (_, _) =>
        {
            LatheUndercut mode = combo.SelectedIndex == 1 ? LatheUndercut.Reach : LatheUndercut.Plunge;
            if (!_busy && mode != _job.Operations[i].Turning?.Undercut)
            {
                Edit(i, x => x with { Turning = x.Turning! with { Undercut = mode } }, rebuild: true);
            }
        };
        PropsPanel.Children.Add(new TextBlock { Text = "Rebaixo", FontSize = 12, Margin = new Avalonia.Thickness(0, 4, 0, 0) });
        PropsPanel.Children.Add(combo);
        Check(i, "Só o resto das operações anteriores", t.RestOnly, (x, b) => x with { Turning = x.Turning! with { RestOnly = b } }, rebuild: true);
        if (info?.Plan is { } plan)
        {
            PropsPanel.Children.Add(plan.Error is { } error ? UiKit.StatusNote(error, "pending")
                : UiKit.StatusNote($"Corta o resto em {LatheReach.Describe(plan.Rest)} (op. {string.Join(", ", plan.From.Select(k => k + 1))}, alcance até {LatheReach.N(plan.Angle)}°). Os trechos e limites acima não valem.", "info"));
        }

        if (info is { Left.Count: > 0 } left)
        {
            string text = t.RestOnly ? $"Esta pastilha ainda deixa resto em {LatheReach.Describe(left.Left)}."
                : t.Undercut == LatheUndercut.Reach ? $"Fica resto em {LatheReach.Describe(left.Left)}. Corte com uma operação \"Só o resto\" e uma pastilha mais fina."
                : $"Rebaixo mais íngreme que a pastilha em {LatheReach.Describe(left.Left)}: a aresta de trás corta a peça. Escolha \"Parar onde a pastilha não alcança\".";
            PropsPanel.Children.Add(UiKit.StatusNote(text, "pending"));
        }
    }

    private static readonly string[] UndercutLabels = ["Mergulhar até o fundo", "Parar onde a pastilha não alcança"];

    private void LimitsSection(int i, TurningParams t)
    {
        Section("Limites (opcionais)");
        OptionalZ(i, "Z da frente", t.Region?.ZFront, (r, v) => r with { ZFront = v });
        OptionalZ(i, "Z de trás", t.Region?.ZBack, (r, v) => r with { ZBack = v });
    }

    /// <summary>Limite de Z opcional: vazio = sem limite (não fica pendente); texto que não é número = campo pendente.</summary>
    private void OptionalZ(int i, string label, double? value, Func<LatheRegion, double?, LatheRegion> apply)
    {
        bool missing = _job.Operations[i].MissingFields.Contains(label);
        var box = new TextBox { Text = missing || value is null ? "" : Fmt(value.Value), MinHeight = 26, Watermark = "sem limite" };
        (Grid field, Action<string?> mark) = CamShell.DashedField(box);
        if (_opTabs is not null)
        {
            _fieldBoxes[label] = (_curTab, box);
        }

        if (missing)
        {
            mark($"Falta {label}: digite um número ou deixe vazio.");
        }

        void Commit()
        {
            string typed = (box.Text ?? "").Trim();
            double v = ParseNum(typed);
            bool bad = typed.Length > 0 && double.IsNaN(v);
            double? now = typed.Length == 0 || bad ? null : v;
            if (bad)
            {
                Errors.Text = $"• \"{typed}\" não é um número. Falta {label} (ou deixe vazio).";
            }

            if (bad == missing && now == value)
            {
                return;
            }

            Edit(i, x =>
            {
                LatheRegion r = apply(x.Turning!.Region ?? new LatheRegion(), now);
                return LatheJobInfo.SetMissing(x with { Turning = x.Turning with { Region = r.IsFull ? null : r } }, label, bad);
            }, rebuild: true);
        }

        box.LostFocus += (_, _) => Commit();
        box.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                Commit();
            }
        };
        PropsPanel.Children.Add(Row(label, field, "mm"));
    }

    /// <summary>Botões lado a lado, o escolhido em laranja (como a compensação da TNR-01).</summary>
    private void Segmented(string[] labels, int selected, Action<int> click, int disabled = -1, string? tip = null)
    {
        var seg = new Grid { ColumnDefinitions = new ColumnDefinitions(string.Join(",", labels.Select(_ => "*"))), Margin = new Avalonia.Thickness(0, 2, 0, 0) };
        for (int k = 0; k < labels.Length; k++)
        {
            int index = k;
            bool on = k == selected;
            var b = new Button
            {
                Content = labels[k], FontSize = 11, Padding = new Avalonia.Thickness(1, 5), MinWidth = 0,
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center,
                Background = Avalonia.Media.Brush.Parse(on ? "#3A2A18" : "#23262C"),
                BorderBrush = Avalonia.Media.Brush.Parse(on ? "#F08A24" : "#3A3F47"), BorderThickness = new Avalonia.Thickness(1),
                Foreground = Avalonia.Media.Brush.Parse(on ? "#FFFFFF" : "#C3C8CE"),
                CornerRadius = new Avalonia.CornerRadius(k == 0 ? 4 : 0, k == labels.Length - 1 ? 4 : 0, k == labels.Length - 1 ? 4 : 0, k == 0 ? 4 : 0),
                Opacity = k == disabled ? 0.45 : 1,
            };
            if (k == disabled && tip is not null)
            {
                ToolTip.SetTip(b, tip);
            }

            b.Click += (_, _) => click(index);
            Grid.SetColumn(b, k);
            seg.Children.Add(b);
        }

        PropsPanel.Children.Add(seg);
    }

    private static string ZText(double v) => (Math.Abs(v) < 5e-4 ? 0 : v).ToString("0.##", Br).Replace("-", "−", StringComparison.Ordinal);

    private static string ZRange(Segment2 g) => Math.Abs(g.Start.X - g.End.X) < 1e-6 ? $"Z{ZText(g.Start.X)}" : $"Z{ZText(g.Start.X)} → {ZText(g.End.X)}";

    /// <summary>Linha Info: o pedaço e a compensação ("desbaste dos trechos 2 a 5 (Z−1 a Z−45), compensação no computador R0,8").</summary>
    private static string InfoText(LatheJob job, LatheOperationSpec s, TurningParams t)
    {
        string verb = t.Rough && t.Finish ? "desbaste e acabamento" : t.Rough ? "desbaste" : "acabamento";
        if (s.MissingFields.Contains(TrechosField))
        {
            return "os trechos marcados não estão seguidos: a operação não gera";
        }

        string piece = job.ContourFor(s) is { } c ? LatheRegions.Describe(c, t.Region, s.IsInternal) : "perfil completo";
        string of = piece.StartsWith("trechos", StringComparison.Ordinal) ? "dos" : "do";
        return $"{verb} {of} {piece}, {NoseCompensations.Info(t.Compensation, s.Tool, s.IsInternal)}";
    }

    // ---------------------------------------------------------------- caixa Encadear e desenho

    private void WireChainBox()
    {
        ChainOutsideButton.Click += (_, _) => Chain(false);
        ChainBoreButton.Click += (_, _) => Chain(true);
        ChainFaceButton.Click += (_, _) => Errors.Text = "• Face: use a operação Faceamento.";
        ChainClearButton.Click += (_, _) =>
        {
            if (TurningSelected() is { } i)
            {
                ApplyChecks(i, []);
            }
        };
        Preview.SegmentClicked += (_, hit) =>
        {
            if (TurningSelected() is not { } i)
            {
                return;
            }

            LatheOperationSpec s = _job.Operations[i];
            if (hit.Kind != KindOf(s) || _job.ContourFor(s) is not { } contour)
            {
                Errors.Text = hit.Kind == LatheContourKind.Bore ? "• Esse trecho é do furo: mude o modo para Interno." : "• Esse trecho é do contorno de fora: mude o modo para Externo.";
                return;
            }

            HashSet<int> marked = SelectingTrechos(s) ? CheckedOf(i, s, contour) : [];
            if (!marked.Add(hit.Number))
            {
                marked.Remove(hit.Number);
            }

            ApplyChecks(i, marked);
        };
    }

    /// <summary>Encadear Externo/Interno: o contorno inteiro marcado, no modo dele.</summary>
    private void Chain(bool internalMode)
    {
        if (TurningSelected() is not { } i)
        {
            return;
        }

        LatheProfile? contour = internalMode ? _job.Bore : _job.Profile;
        if (contour is null)
        {
            Errors.Text = internalMode ? "• " + LatheRegions.NoBore : "• Informe o perfil da peça primeiro.";
            return;
        }

        _pendingChecks.Remove(i);
        int n = contour.Segments.Count;
        Edit(i, x => LatheJobInfo.SetMissing(x with { Turning = x.Turning! with { Internal = internalMode, Region = (x.Turning.Region ?? new LatheRegion()) with { From = 1, To = n } } }, TrechosField, false), rebuild: true);
    }

    private int? TurningSelected() => SelectedOp() is { } i && i < _job.Operations.Count && _job.Operations[i] is { Kind: LatheOpKind.Turning, Turning: not null } ? i : null;

    /// <summary>Desenho: os três contornos, o bruto, os percursos (a operação escolhida em destaque) e o pedaço dela.</summary>
    private void UpdateProfileView()
    {
        var faded = new List<List<Point2>>();
        var active = new List<List<Point2>>();
        int? selected = SelectedOp();
        if (_build.Ok && _build.Program.Length > 0)
        {
            try
            {
                faded.AddRange(Paths(_build.Program));
                if (selected is { } si && si < _job.Operations.Count && _job.Operations[si].Enabled)
                {
                    // só a operação escolhida: o mesmo trabalho com as outras desligadas
                    LatheJob only = LatheJobJson.FromJson(LatheJobJson.ToJson(_job)).Job!;
                    for (int k = 0; k < only.Operations.Count; k++)
                    {
                        only.Operations[k] = only.Operations[k] with { Enabled = k == si };
                    }

                    // TORNO-RESTO-01: "Só o resto" sozinha não tem as anteriores: vai com a faixa e o Ø calculados no trabalho inteiro
                    if (LatheRest.ForOperation(_job, si)?.Plan is { Error: null, Region: { } restRegion } restPlan)
                    {
                        only.Operations[si] = only.Operations[si] with { Turning = only.Operations[si].Turning! with { RestOnly = false, Region = restRegion, StockDiameter = restPlan.StockDiameter } };
                    }

                    LatheBuild b = LatheJobBuilder.Build(only, MachineSource?.Invoke()?.MaxSpindleRpm, ActiveBank);
                    if (b.Ok && b.Program.Length > 0)
                    {
                        active.AddRange(Paths(b.Program));
                    }
                }
            }
            catch (Exception e)
            {
                Errors.Text = "• Prévia do percurso indisponível: " + e.Message;
            }
        }

        LatheProfileSelection? sel = null;
        bool turning = TurningSelected() is not null;
        ChainBox.IsVisible = turning;
        if (TurningSelected() is { } i && _job.Operations[i] is { Turning: { } t } s && _job.ContourFor(s) is { } contour)
        {
            HashSet<int> marked = SelectingTrechos(s) ? CheckedOf(i, s, contour) : [.. Enumerable.Range(1, contour.Segments.Count)];
            ChainCount.Text = $"{marked.Count} de {contour.Segments.Count} trechos";
            LatheContourKind kind = KindOf(s);
            if (LatheRegions.Cut(contour, t.Region ?? new LatheRegion(), s.IsInternal, out _) is { } piece && !s.MissingFields.Contains(TrechosField))
            {
                double stockR = t.StockDiameter / 2;
                LatheProfile p = piece.Piece;
                var area = new List<Point2> { new(t.Region?.ZFront ?? p.Start.X, stockR), new(t.Region?.ZFront ?? p.Start.X, p.Start.Y) };
                area.AddRange(p.Segments.SelectMany(g => g.Sample(0.05)));
                area.Add(new Point2(p.End.X, stockR));
                sel = new LatheProfileSelection(kind, t.Region?.From ?? 1, t.Region?.To ?? contour.Segments.Count, t.Region?.ZFront, t.Region?.ZBack, stockR > 0 ? area : null);
            }
        }

        Preview.Set(_job.Profile, _job.Bore, _job.FaceProfile, _job.Stock, faded, active, sel);
        // TORNO-RESTO-01: resto que a operação escolhida deixa (na "Só o resto", a faixa que ela corta) e a reta do alcance
        IReadOnlyList<LatheRestArea> restAreas = TurningSelected() is { } ri && LatheRest.ForOperation(_job, ri) is { } reachInfo
            ? (reachInfo.Plan is { Error: null } p2 ? p2.Rest : reachInfo.Left) : [];
        Preview.SetRest(restAreas);
        // TORNO-PERFIL-02 F3: castanha, folga, faixa do sangramento e cotas de comprimento
        (double, double)? parting = _job.Operations.Where(o => o.Enabled && o.Kind == LatheOpKind.Parting && o.Parting is not null)
            .Select(o => ((double, double)?)(o.Parting!.CutZ, o.Parting.CutZ - o.Parting.ToolWidth)).LastOrDefault();
        Preview.SetSetup(_job.Fixation, LatheSetupDims.Of(_job), parting);
    }

    private IEnumerable<List<Point2>> Paths(string program)
    {
        var path = MachineExecutor.Execute(GCodeParser.Parse(program, _job.Dialect == CamDialect.Fanuc ? Dialect.Fanuc : Dialect.Siemens), new MachineSettings { Machine = MachineKind.Lathe });
        foreach (var m in path.Moves.Where(m => !m.IsRapid))
        {
            var pts = new List<Core.Geometry.Point3> { m.Start };
            m.AppendPolyline(pts, 0.02);
            pts.Add(m.End);
            yield return [.. pts.Select(p => new Point2(p.Z, p.X))];
        }
    }
}
