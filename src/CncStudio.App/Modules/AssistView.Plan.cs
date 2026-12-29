using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using CncStudio.Core.Assist;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;

namespace CncStudio.App.Modules;

/// <summary>Aba Plano 2D do Assist: sugere furos, bolsões e contorno a partir do desenho do Trabalho de fresa.</summary>
public sealed partial class AssistView
{
    private readonly ComboBox _planMaterial = new() { MinWidth = 220, PlaceholderText = "Escolha o material…" };
    private readonly TextBox _planThickness = new() { Width = 80 }; // vazia até o trabalho informar ou o usuário digitar
    private readonly TextBlock _planDrawing = new() { TextWrapping = TextWrapping.Wrap, FontSize = 12 };
    /// <summary>O que o Assist sugeriu: armário, tabela das operações, o que ficou fora e as notas.</summary>
    private readonly StackPanel _planSuggested = new() { Spacing = 8, Margin = new Thickness(0, 4, 0, 0) };

    /// <summary>T digitado por ferramenta do armário (F → T); fora daqui, vale o sugerido.</summary>
    private readonly Dictionary<int, int> _positions = [];
    private readonly Dictionary<int, (TextBox Box, TextBlock Status)> _positionFields = [];
    private readonly TextBlock _planResult = new() { TextWrapping = TextWrapping.Wrap, FontSize = 13 };
    private readonly Button _planApply = new() { Content = "Criar banco da peça e aplicar ao Trabalho", Padding = new Thickness(16, 6), IsEnabled = false, Classes = { "accent" } };
    private PlanResult? _plan;
    private readonly StackPanel _planToolsPanel = new() { Spacing = 4 };
    private readonly StackPanel _planDepthsPanel = new() { Spacing = 4 };
    private readonly Dictionary<int, double> _reviewedDepths = [];
    /// <summary>Profundidades que vieram do modelo STEP e continuam com o valor lido (não contam como digitadas).</summary>
    private readonly HashSet<int> _modelDepthKeys = [];
    private ReleaseStrategy _release = ReleaseStrategy.NotReviewed;
    private double? _drillExit; // saída dos furos passantes (ASSIST-FURO-01)
    private readonly StackPanel _drillExitPanel = new() { Spacing = 4 };
    private readonly double?[] _zValues = new double?[3]; // seguro, aproximação, topo da peça
    private readonly Dictionary<int, double> _rpmAdjust = [];

    /// <summary>Contornos do desenho do Trabalho de fresa e a espessura do bruto, se já definida.</summary>
    public Func<(IReadOnlyList<Contour> Contours, double? Thickness)>? PlanDrawing { get; set; }

    /// <summary>STEP-OPS S4: a peça STEP do Trabalho fresa lida como desenho (contornos, profundidades reais, avisos); null = sem peça STEP lida.</summary>
    public Func<StepPlanDrawing?>? PlanStepDrawing { get; set; }

    /// <summary>PECA-EXATA-01B: as regiões da peça com os nomes digitados no trabalho, e os nomes que não acharam região.</summary>
    public Func<(IReadOnlyList<PartRegion> Regions, IReadOnlyList<RegionName> Lost)>? PlanRegionNames { get; set; }

    /// <summary>Grava o nome digitado de uma região no trabalho; devolve por que não serve.</summary>
    public Func<int, string, string?>? RenameRegion { get; set; }

    /// <summary>Tira do trabalho os nomes que não acharam região.</summary>
    public Action? DropLostNames { get; set; }

    /// <summary>Põe no Trabalho fresa os contornos lidos do STEP e as operações sugeridas (os índices dos contornos acompanham).</summary>
    public Action<IReadOnlyList<Contour>, IReadOnlyList<CamOperationSpec>>? ApplyStepPlan { get; set; }

    /// <summary>Fonte do plano: false = desenho (DXF) do Trabalho; true = peça STEP do Trabalho.</summary>
    private bool _useStep;

    private readonly RadioButton _srcDrawing = new() { Content = "Desenho (DXF)", GroupName = "planSource", IsChecked = true };
    private readonly RadioButton _srcStep = new() { Content = "Peça STEP do Trabalho", GroupName = "planSource" };

    /// <summary>Operações que o Trabalho fresa já tem (T ocupados no magazine).</summary>
    public Func<IReadOnlyList<CamOperationSpec>>? PlanJobOperations { get; set; }

    /// <summary>ASSIST-REPETE-01: muda quando muda o que o Trabalho fresa já usinou até a fixação aberta; "" = nada.</summary>
    public Func<string>? PlanDoneKey { get; set; }

    /// <summary>Confere, fora da tela, quais partes da peça já estão prontas.</summary>
    public Func<StepPlanDrawing, CancellationToken, Task<PlanDone>>? ReadPlanDone { get; set; }

    /// <summary>A última conferência: trocar de estratégia não simula tudo de novo.</summary>
    private (string Key, StepPlanDrawing Drawing, PlanDone Done)? _planDone;
    private CancellationTokenSource? _planDoneStop;

    /// <summary>Rotação máxima do fuso do perfil de máquina ativo (rpm); null = não informada.</summary>
    public Func<double?>? PlanMaxRpm { get; set; }

    /// <summary>Põe as operações sugeridas no Trabalho de fresa.</summary>
    public Action<IReadOnlyList<CamOperationSpec>>? ApplyPlan { get; set; }

    /// <summary>Fixação do Trabalho fresa (fonte única): o Assist só lê e mostra; não guarda cópia nem muda a regra do Aplicar.</summary>
    public Func<JobFixture?>? PlanFixture { get; set; }

    private readonly ContentControl _planFixture = new();

    /// <summary>Relê a fixação do Trabalho e mostra na revisão (âmbar com texto quando falta; nunca prova que a peça está segura).</summary>
    private void RefreshFixtureText()
    {
        JobFixture? fx = PlanFixture?.Invoke();
        _planFixture.Content = UiKit.StatusNote(
            fx is null
                ? "Fixação do Trabalho fresa: não definida. Defina no item \"Fixação\" da árvore do Trabalho fresa."
                : CamJobInfo.FixtureTitle(fx) + " (do Trabalho fresa; informada por você, não verificada).",
            fx is null ? "pending" : "neutral");
    }

    private void AddPlanTab()
    {
        var form = new StackPanel { Spacing = 8, MaxWidth = 1000 };
        form.Children.Add(new TextBlock
        {
            Text = "Sugere furos, bolsões e o contorno da peça a partir do desenho aberto em CAM › Trabalho fresa.",
            TextWrapping = TextWrapping.Wrap, FontSize = 12, Opacity = 0.8,
        });
        _secPrepare.Children.Add(new TextBlock { Text = "1 · Preparar: desenho, material e espessura", FontWeight = FontWeight.SemiBold });
        var source = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        source.Children.Add(new TextBlock { Text = "Fonte", VerticalAlignment = VerticalAlignment.Center, FontSize = 12 });
        source.Children.Add(_srcDrawing);
        source.Children.Add(_srcStep);
        _srcDrawing.IsCheckedChanged += (_, _) => OnSourceChanged();
        _srcStep.IsCheckedChanged += (_, _) => OnSourceChanged();
        _secPrepare.Children.Add(source);
        _secPrepare.Children.Add(_planDrawing);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        row.Children.Add(new TextBlock { Text = "Material", VerticalAlignment = VerticalAlignment.Center, FontSize = 12 });
        row.Children.Add(_planMaterial);
        row.Children.Add(new TextBlock { Text = "Espessura do bruto", VerticalAlignment = VerticalAlignment.Center, FontSize = 12 });
        row.Children.Add(_planThickness);
        row.Children.Add(new TextBlock { Text = "mm", VerticalAlignment = VerticalAlignment.Center, Opacity = 0.65, FontSize = 11 });
        _secPrepare.Children.Add(row);
        Button toSuggest = new() { Content = "Continuar: Sugerir", Padding = new Thickness(16, 6), HorizontalAlignment = HorizontalAlignment.Left };
        toSuggest.Click += (_, _) => ShowStep(1);
        _secPrepare.Children.Add(toSuggest);
        _planMaterial.SelectionChanged += (_, _) => OnPlanInputChanged();
        _planThickness.TextChanged += (_, _) =>
        {
            // digitado à mão (texto diferente do que veio do trabalho): nunca é apagado pelo trabalho
            if (_thicknessFromJob && (_planThickness.Text ?? "") != _thicknessJobText)
            {
                _thicknessFromJob = false;
            }

            OnPlanInputChanged();
        };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        Button suggest = new() { Content = "Sugerir plano", Padding = new Thickness(16, 6) };
        suggest.Click += async (_, _) =>
        {
            suggest.IsEnabled = false;
            try
            {
                await SuggestPlan();
            }
            finally
            {
                suggest.IsEnabled = true;
            }
        };
        _planApply.Click += (_, _) =>
        {
            if (_plan is { Ok: true } plan && (_useStep ? ApplyStepPlan is not null : ApplyPlan is not null))
            {
                // Confere de novo na hora de aplicar: o desenho, a espessura, o material ou as ferramentas podem ter mudado
                if (CheckPlanStillValid() is { } stale)
                {
                    InvalidatePlan(stale);
                    return;
                }

                // E as profundidades só entram revisadas, uma a uma
                PlanReviewResult review = ReviewNow();
                if (!review.Ok)
                {
                    RefreshPlanApply();
                    _planResult.Text = "⚠ " + review.Error;
                    return;
                }

                // o banco da peça primeiro: sem ele gravado, nada muda no Trabalho
                if (CreatePartBank(plan, out ToolBank bank) is { } notSaved)
                {
                    _planResult.Text = "⚠ O banco da peça não foi gravado e nada foi aplicado: " + notSaved;
                    return;
                }

                List<string> notes = [$"Banco \"{bank.Name}\" criado com {bank.Tools.Count} ferramentas e ativo na fresa. O armário geral não mudou.", .. review.Notes, .. ViseNotes()];
                if (ViseFixture() is { } fixture)
                {
                    SetPlanFixture?.Invoke(fixture);
                }

                // ASSIST-FRESA-02: o material e a espessura já digitados aqui passam para o Trabalho
                if (BuildPlanInput().Input is { } known)
                {
                    SetPlanStock?.Invoke(known.Material?.Name, known.Thickness);
                }

                if (_useStep && PlanStepDrawing?.Invoke() is { } stepDrawing)
                {
                    ApplyStepPlan!(plan.WithStock(stepDrawing.Contours), review.Operations!);
                }
                else
                {
                    ApplyPlan!(review.Operations!);
                }

                RememberLeftOut(plan, _useStep ? PlanStepDrawing?.Invoke() : null);
                string applied = $"✓ {review.Operations!.Count} operações adicionadas ao Trabalho fresa." + string.Concat(notes.Select(n => "\n• " + n));
                _planApply.IsEnabled = false;
                _plan = null;
                ClearPlanTools();
                RefreshPlanApply();
                _planResult.Text = applied;
            }
        };
        Button toReview = new() { Content = "Continuar: Revisar", Padding = new Thickness(16, 6), Classes = { "accent" } };
        toReview.Click += (_, _) =>
        {
            if (_plan is { Ok: true })
            {
                ShowStep(2);
            }
            else
            {
                _planResult.Text = _plan is { AlreadyDone.Count: > 0 } ? "Não há operação para revisar. Para repetir uma parte já usinada, escolha a estratégia no cartão dela." : "Sugira um plano primeiro.";
            }
        };
        _secSuggest.Children.Add(new TextBlock { Text = "2 · Sugerir: o Assist propõe as operações", FontWeight = FontWeight.SemiBold });
        buttons.Children.Add(suggest);
        _secSuggest.Children.Add(buttons);
        _secSuggest.Children.Add(_planSuggested);
        _secSuggest.Children.Add(WithBack(0, toReview));
        _secReview.Children.Add(new TextBlock { Text = "3 · Revisar: ferramentas, profundidades, alturas Z e fixação", FontWeight = FontWeight.SemiBold });
        _secReview.Children.Add(_planMissing);
        _secReview.Children.Add(_planToolsPanel);
        _secReview.Children.Add(_planDepthsPanel);
        _secReview.Children.Add(_pathCard);
        _secReview.Children.Add(WithBack(1, _planApply));
        form.Children.Add(_secPrepare);
        form.Children.Add(_secSuggest);
        form.Children.Add(_secReview);
        form.Children.Add(_planResult);
        _planPage = new Border { Padding = new Thickness(0, 10), Child = form };
    }

    private StackPanel WithBack(int step, Button next)
    {
        Button back = new() { Content = "Voltar", Padding = new Thickness(16, 6) };
        back.Click += (_, _) => ShowStep(step);
        return new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { back, next } };
    }

    private readonly StackPanel _secPrepare = new() { Spacing = 8 };
    private readonly StackPanel _secSuggest = new() { Spacing = 8 };
    private readonly StackPanel _secReview = new() { Spacing = 8 };
    private Border _planPage = new();

    private bool _loadingPlan;

    /// <summary>A espessura no campo veio do Trabalho fresa (não foi digitada nem é o valor inicial).</summary>
    private bool _thicknessFromJob;

    /// <summary>Texto que o Assist escreveu a partir do trabalho (outro texto no campo = digitado). O evento de texto pode chegar depois.</summary>
    private string _thicknessJobText = "";

    /// <summary>
    /// Acompanha a espessura do Trabalho fresa (<see cref="PlanThickness.Sync"/>). <paramref name="fill"/> false: só mexe num valor
    /// que veio do trabalho (ao abrir o módulo; o valor inicial e o digitado ficam).
    /// </summary>
    private void SyncThickness(bool fill)
    {
        double? job = PlanDrawing?.Invoke().Thickness;
        (string text, bool fromJob) = PlanThickness.Sync(_planThickness.Text ?? "", _thicknessFromJob, job, fill);
        _thicknessFromJob = fromJob;
        _thicknessJobText = text;
        if (text != (_planThickness.Text ?? ""))
        {
            _planThickness.Text = text;
        }
    }

    /// <summary>Espessura ou material mudaram: o plano já sugerido deixa de valer.</summary>
    private void OnPlanInputChanged()
    {
        if (!_loadingPlan && CheckPlanStillValid() is { } stale)
        {
            InvalidatePlan(stale);
        }
    }

    /// <summary>Descarta o plano sugerido e explica por quê (o botão Aplicar fica desligado até sugerir de novo).</summary>
    private void InvalidatePlan(string reason)
    {
        _plan = null;
        _planApply.IsEnabled = false;
        ClearPlanTools();
        _planResult.Text = "⚠ " + reason;
        RefreshPlanApply();
        if (_step == 2)
        {
            ShowStep(1);
        }
    }

    private void ClearPlanTools()
    {
        _planToolsPanel.Children.Clear();
        _planSuggested.Children.Clear();
        _positions.Clear();
        _positionFields.Clear();
        _extraTools.Clear();
        _allCabinet = false;
        _planResult.Text = "";
        _reviewedDepths.Clear();
        _modelDepthKeys.Clear();
        _release = ReleaseStrategy.NotReviewed;
        Array.Clear(_zValues);
        _drillExit = null;
        _rpmAdjust.Clear();
        _planDepthsPanel.Children.Clear();
        ClearVise(); // como as alturas: plano novo, dados digitados de novo
    }

    private PlanReviewResult ReviewNow()
    {
        if (_plan is not { } plan)
        {
            return new PlanReviewResult(null, "Não há plano sugerido.");
        }

        (PlanInput? input, string? error) = BuildPlanInput();
        return input is null ? new PlanReviewResult(null, error) : PlanReview.Review(plan, input, _positions, _reviewedDepths, _release,
            _zValues is [{ } safe, { } clearance, { } top] ? new PlanHeights(safe, clearance, top) : null, _rpmAdjust, PlanFixture?.Invoke() ?? ViseFixture(), _modelDepthKeys, _drillExit);
    }

    private readonly StackPanel _planMissing = new() { Spacing = 3 };

    private void RefreshPlanApply()
    {
        RefreshFixtureText();
        RefreshVise();
        _planApply.IsEnabled = _plan is { Ok: true } && ReviewNow().Ok;
        _planMissing.Children.Clear();
        if (_plan is { Ok: true } plan && BuildPlanInput().Input is { } input)
        {
            IReadOnlyList<string> missing = PlanReview.Missing(plan, input, _positions, _reviewedDepths, _release,
                _zValues is [{ } safe, { } clearance, { } top] ? new PlanHeights(safe, clearance, top) : null, _rpmAdjust, _drillExit);
            _drillExitPanel.IsVisible = PlanReview.NeedsExit(plan, input, _reviewedDepths);
            // T repetido ou inválido em destaque; o resto na lista, com as profundidades numa linha só
            IReadOnlyList<string> badT = PlanMagazine.Messages(plan, input, _positions);
            foreach (string m in badT)
            {
                _planMissing.Children.Add(UiKit.StatusNote(m, "bad"));
            }

            List<string> rest = missing.Except(badT).ToList();
            IReadOnlyList<string> leftOut = QuoteProgram.PartsLeftOut(plan, _useStep ? PlanStepDrawing?.Invoke() : null, contourOmitted: false);
            if (missing.Count == 0 || rest.Count > 0)
            {
                _planMissing.Children.Add(new TextBlock
                {
                    Text = missing.Count == 0 ? leftOut.Count == 0 ? "✓ Nada falta: pode aplicar ao Trabalho" : "Pode aplicar, mas há parte da peça sem usinagem no plano" : $"O que falta para aplicar ({rest.Count})",
                    FontWeight = FontWeight.SemiBold, Foreground = UiKit.Status(missing.Count == 0 && leftOut.Count == 0 ? "ok" : "pending").Fg,
                });
            }

            // ASSIST-FRESA-02: o que o plano não usina aparece aqui também, não só na sugestão
            foreach (string part in leftOut)
            {
                _planMissing.Children.Add(UiKit.StatusNote("Fora do plano: " + part, "pending"));
            }

            // ASSIST-REPETE-01: já usinado não é falta, é só informação
            if (plan.AlreadyDone.Count > 0)
            {
                _planMissing.Children.Add(Muted("Já usinado, não entra no plano: " + string.Join(" · ", plan.AlreadyDone)));
            }

            const string depth = "Profundidade: ";
            List<string> depths = rest.Where(m => m.StartsWith(depth, StringComparison.Ordinal)).Select(m => m[depth.Length..]).ToList();
            foreach (string m in rest.Where(m => !m.StartsWith(depth, StringComparison.Ordinal)).Concat(depths.Count > 0 ? [depth + string.Join(" · ", depths)] : []))
            {
                _planMissing.Children.Add(new TextBlock { Text = "• " + m, FontSize = 12, TextWrapping = TextWrapping.Wrap });
            }

            RefreshPositionStatus(plan, input);
        }
        else
        {
            _planMissing.Children.Add(new TextBlock { Text = "Ainda não há plano sugerido.", FontSize = 12, Opacity = 0.7 });
        }

        StartPathCheck();

        UpdateSteps();
    }

    /// <summary>
    /// Estado de um valor da revisão (UX-01 PR5), sempre com texto: "digitado" (informado por você, ok), pendente (âmbar) ou
    /// inválido (vermelho). Só mostra; quem decide o Aplicar continua sendo o <see cref="PlanReview"/>.
    /// </summary>
    private static void Mark(TextBlock status, string text, string kind)
    {
        status.Text = text;
        status.Foreground = UiKit.Status(kind).Fg;
        status.Opacity = 1;
    }

    /// <summary>Rotação: sem limite no perfil, avisa "não verificada"; acima do limite, exige uma rotação digitada dentro dele.</summary>
    private void AddRpmFields(PlanResult plan, PlanInput input)
    {
        if (input.MaxSpindleRpm is not { } limit)
        {
            _planDepthsPanel.Children.Add(new TextBlock
            {
                Text = "Rotação NÃO VERIFICADA: o perfil de máquina ativo não tem a rotação máxima do fuso. Informe em CAM › Máquina para o Assist conferir. Nenhum limite é suposto.",
                TextWrapping = TextWrapping.Wrap, FontSize = 12, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 8, 0, 0),
            });
            return;
        }

        IReadOnlyList<PlanRpmIssue> issues = PlanReview.RpmIssues(plan, input);
        if (issues.Count == 0)
        {
            return;
        }

        _planDepthsPanel.Children.Add(new TextBlock
        {
            Text = $"Rotação acima do limite do fuso do perfil da máquina ({limit:0} rpm). Digite uma rotação de no máximo {limit:0} para cada ferramenta; o avanço é reduzido na mesma proporção.",
            TextWrapping = TextWrapping.Wrap, FontSize = 12, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 8, 0, 0),
        });
        foreach (PlanRpmIssue issue in issues)
        {
            var status = new TextBlock { VerticalAlignment = VerticalAlignment.Center, FontSize = 12 };
            Mark(status, "pendente: acima do limite, digite o valor", "pending");
            var box = new TextBox { Width = 90, Watermark = issue.Calculated.ToString("0", Br) };
            int number = issue.F;
            box.TextChanged += (_, _) =>
            {
                if (double.TryParse((box.Text ?? "").Trim().Replace('.', ','), NumberStyles.Float, Br, out double v) && double.IsFinite(v) && v > 0 && v <= issue.Max + 1e-9)
                {
                    _rpmAdjust[number] = v;
                    Mark(status, "digitado", "ok");
                }
                else
                {
                    _rpmAdjust.Remove(number);
                    if (string.IsNullOrWhiteSpace(box.Text))
                    {
                        Mark(status, "pendente: acima do limite, digite o valor", "pending");
                    }
                    else
                    {
                        Mark(status, $"✕ inválido (máx. {issue.Max:0})", "bad");
                    }
                }

                RefreshPlanApply();
            };
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            row.Children.Add(new TextBlock { Text = $"F{issue.F} · Ø{issue.Diameter.ToString("0.##", Br)} · rotação {issue.Calculated:0} rpm", Width = 260, VerticalAlignment = VerticalAlignment.Center, FontSize = 12 });
            row.Children.Add(box);
            row.Children.Add(status);
            _planDepthsPanel.Children.Add(row);
        }
    }

    /// <summary>Alturas Z obrigatórias (sem valor padrão): Z seguro, aproximação e topo da peça, na coordenada do Trabalho.</summary>
    private void AddHeightsFields(PlanResult plan)
    {
        _planDepthsPanel.Children.Add(new TextBlock { Text = "Alturas Z (mm)", FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 8, 0, 0) });
        _planDepthsPanel.Children.Add(Muted("Topo da peça, aproximação e Z seguro, na coordenada do seu zero-peça. Estas alturas não são conferidas contra morsa, grampos nem castanhas."));
        // o topo do faceamento é o do bruto; aqui é o da peça, o fundo dele
        CamLevels sample = plan.Operations.FirstOrDefault(o => o.Kind != JobOpKind.Facing)?.Levels ?? new CamLevels(50, 2, plan.Operations[0].Levels.BottomZ, plan.Operations[0].Levels.BottomZ - 1, 1);
        (string Name, double Presumed)[] fields = [("Z seguro", sample.SafeZ), ("Aproximação", sample.ClearanceZ), ("Topo da peça", sample.TopZ)];
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var status = new TextBlock { VerticalAlignment = VerticalAlignment.Center, FontSize = 12 };
        Mark(status, "pendente", "pending");
        var boxes = new List<TextBox>();
        for (int i = 0; i < fields.Length; i++)
        {
            int index = i;
            row.Children.Add(new TextBlock { Text = fields[i].Name, VerticalAlignment = VerticalAlignment.Center, FontSize = 12 });
            var box = new TextBox { Width = 80, Watermark = fields[i].Presumed.ToString("0.##", Br) };
            boxes.Add(box);
            box.TextChanged += (_, _) =>
            {
                _zValues[index] = double.TryParse((box.Text ?? "").Trim().Replace('.', ','), NumberStyles.Float, Br, out double v) && double.IsFinite(v) ? v : null;
                bool invalid = boxes.Where((b, k) => _zValues[k] is null && !string.IsNullOrWhiteSpace(b.Text)).Any();
                (string text, string kind) = invalid ? ("✕ inválido", "bad") : _zValues.All(z => z is not null) ? ("digitado", "ok") : ("pendente", "pending");
                Mark(status, text, kind);
                RefreshPlanApply();
            };
            row.Children.Add(box);
        }

        row.Children.Add(status);
        _planDepthsPanel.Children.Add(row);
    }

    /// <summary>ASSIST-FURO-01: saída obrigatória (sem valor padrão), uma só para todos os furos passantes; some quando não há nenhum.</summary>
    private void AddDrillExitField(PlanResult plan, PlanInput input)
    {
        _drillExitPanel.Children.Clear();
        _drillExitPanel.Children.Add(new TextBlock { Text = PlanReview.ExitField, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 8, 0, 0) });
        _drillExitPanel.Children.Add(Muted("Quanto o Ø cheio passa do fundo da peça. A ponta da broca é somada pelo ângulo do armário. Vale para todos os furos passantes; confira a mesa e o calço por baixo."));
        var status = new TextBlock { VerticalAlignment = VerticalAlignment.Center, FontSize = 12 };
        Mark(status, "pendente", "pending");
        var box = new TextBox { Width = 80 };
        box.TextChanged += (_, _) =>
        {
            _drillExit = double.TryParse((box.Text ?? "").Trim().Replace('.', ','), NumberStyles.Float, Br, out double v) && double.IsFinite(v) && v >= 0 ? v : null;
            (string text, string kind) = _drillExit is not null ? ("digitado", "ok") : string.IsNullOrWhiteSpace(box.Text) ? ("pendente", "pending") : ("✕ inválido", "bad");
            Mark(status, text, kind);
            RefreshPlanApply();
        };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        row.Children.Add(new TextBlock { Text = "Saída (mm)", VerticalAlignment = VerticalAlignment.Center, FontSize = 12 });
        row.Children.Add(box);
        row.Children.Add(status);
        _drillExitPanel.Children.Add(row);
        _drillExitPanel.IsVisible = PlanReview.NeedsExit(plan, input, _reviewedDepths);
        _planDepthsPanel.Children.Add(_drillExitPanel);
    }

    /// <summary>Escolha obrigatória (sem valor padrão) de como a peça fica presa quando o contorno externo a libera.</summary>
    private void AddReleaseChoice()
    {
        _planDepthsPanel.Children.Add(new TextBlock
        {
            Text = "Fixação: o contorno da peça é cortado por inteiro, por último e sem pontes (o CAM ainda não gera pontes), então a peça pode soltar. O Assist não verifica fixação nem colisão. Escolha uma opção para poder aplicar.",
            TextWrapping = TextWrapping.Wrap, FontSize = 12, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 8, 0, 0),
        });
        (string Text, ReleaseStrategy Value)[] options =
        [
            ("Presa por outro meio depois do corte (grampos, vácuo, mesa de sacrifício, calço…): eu confiro", ReleaseStrategy.HeldBySetup),
            ("Tirar o contorno deste plano (faço depois, fora do Assist)", ReleaseStrategy.OmitContour),
            ("Aceito que a peça solte no fim; vou retirar com a máquina parada", ReleaseStrategy.AcceptRelease),
        ];
        var combo = new ComboBox { MinWidth = 520, PlaceholderText = "Escolha a estratégia de fixação…" };
        foreach ((string text, _) in options)
        {
            combo.Items.Add(text);
        }

        combo.SelectionChanged += (_, _) =>
        {
            _release = combo.SelectedIndex >= 0 ? options[combo.SelectedIndex].Value : ReleaseStrategy.NotReviewed;
            RefreshPlanApply();
        };
        _planDepthsPanel.Children.Add(combo);
    }

    /// <summary>Uma caixa de número por profundidade presumida: o Aplicar só liga quando todas tiverem um valor digitado.</summary>
    private void ShowPlanDepths(PlanResult plan, PlanInput input)
    {
        IReadOnlyList<PlanDepth> depths = PlanReview.DepthsOf(plan);
        if (plan.Operations.Count == 0)
        {
            return;
        }

        AddHeightsFields(plan);
        AddDrillExitField(plan, input);
        _planDepthsPanel.Children.Add(_planFixture);
        _planDepthsPanel.Children.Add(VisePanel());
        if (PlanReview.ReleaseOperationIndex(plan) >= 0)
        {
            AddReleaseChoice();
        }

        AddRpmFields(plan, input);
        if (plan.Operations.FirstOrDefault(o => o.Kind == JobOpKind.Facing) is { } face)
        {
            _planDepthsPanel.Children.Add(Muted($"{face.Label}: tira os {(face.Levels.TopZ - face.Levels.BottomZ).ToString("0.##", Br)} mm do bruto que estão acima da peça. A medida é a do bruto no Trabalho; para mudar, mude o bruto."));
        }

        if (depths.Count == 0)
        {
            return;
        }

        _planDepthsPanel.Children.Add(new TextBlock
        {
            Text = _useStep
                ? "Profundidades lidas do modelo STEP (faces da peça): já preenchidas, confira e mude se precisar (mm, positivo)."
                : "Profundidades presumidas: o desenho 2D não diz a profundidade. Digite o valor de cada operação (mm, positivo) para poder aplicar. O número cinza dentro do campo é só a suposição do plano.",
            TextWrapping = TextWrapping.Wrap, FontSize = 12, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 8, 0, 0),
        });
        foreach (PlanDepth d in depths)
        {
            var status = new TextBlock { VerticalAlignment = VerticalAlignment.Center, FontSize = 12 };
            Mark(status, "pendente: presumida, digite o valor", "pending");
            var box = new TextBox { Width = 90, Watermark = d.Presumed.ToString("0.##", Br) };
            int key = d.Key;
            bool fromModel = _useStep && !AssistPlanner.IsCenter(plan.Operations[key]); // a profundidade do centro não está no modelo
            if (fromModel)
            {
                _reviewedDepths[key] = d.Presumed;
                _modelDepthKeys.Add(key);
                box.Text = d.Presumed.ToString("0.##", Br);
                Mark(status, "do modelo STEP", "ok");
            }

            box.TextChanged += (_, _) =>
            {
                if (double.TryParse((box.Text ?? "").Trim().Replace('.', ','), NumberStyles.Float, Br, out double v) && double.IsFinite(v) && v > 0)
                {
                    _reviewedDepths[key] = v;
                    // o evento de texto também chega depois de preencher o valor do STEP: valor igual ao lido continua "do modelo STEP"
                    if (fromModel && Math.Abs(v - d.Presumed) < 0.0005)
                    {
                        _modelDepthKeys.Add(key);
                        Mark(status, "do modelo STEP", "ok");
                    }
                    else
                    {
                        _modelDepthKeys.Remove(key);
                        Mark(status, "digitado", "ok");
                    }
                }
                else
                {
                    _reviewedDepths.Remove(key);
                    _modelDepthKeys.Remove(key);
                    if (string.IsNullOrWhiteSpace(box.Text))
                    {
                        Mark(status, "pendente: presumida, digite o valor", "pending");
                    }
                    else
                    {
                        Mark(status, "✕ inválido", "bad");
                    }
                }

                RefreshPlanApply();
            };
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            row.Children.Add(new TextBlock { Text = $"{d.Label} · profundidade (mm)", Width = 260, VerticalAlignment = VerticalAlignment.Center, FontSize = 12 });
            row.Children.Add(box);
            row.Children.Add(status);
            _planDepthsPanel.Children.Add(row);
        }
    }

    /// <summary>Mensagem do motivo se o plano guardado não vale mais; null se vale (ou se não há plano).</summary>
    private string? CheckPlanStillValid()
    {
        if (_plan is not { } plan)
        {
            return null;
        }

        (PlanInput? input, string? error) = BuildPlanInput();
        return input is null ? error : PlanValidity.CheckApply(plan, input);
    }

    /// <summary>Monta os dados do plano com o que está na tela agora (desenho do Trabalho, espessura, material e ferramentas).</summary>
    private (PlanInput? Input, string? Error) BuildPlanInput()
    {
        StepPlanDrawing? step = _useStep ? PlanStepDrawing?.Invoke() : null;
        if (_useStep && step is not { Ok: true })
        {
            return (null, "A peça STEP do Trabalho fresa não está lida. Abra o STEP no Trabalho fresa (o 3D abre) e sugira de novo.");
        }

        (IReadOnlyList<Contour> contours, double? thickness)? d = step is not null ? (step.Contours, step.Thickness) : PlanDrawing?.Invoke();
        if (d is not { } drawing || drawing.contours.Count == 0)
        {
            return (null, "O desenho do Trabalho fresa não está mais aberto. Abra um DXF em CAM › Trabalho fresa e sugira de novo.");
        }

        if (!double.TryParse((_planThickness.Text ?? "").Trim().Replace('.', ','), NumberStyles.Float, Br, out double thick) || !(thick > 0))
        {
            return (null, string.IsNullOrWhiteSpace(_planThickness.Text) ? "Digite a espessura do bruto na etapa 1 Preparar." : "Confira a espessura do bruto.");
        }

        MaterialEntry? material = _planMaterial.SelectedIndex >= 0 && _planMaterial.SelectedIndex < _lib.Materials.Count ? _lib.Materials[_planMaterial.SelectedIndex] : null;
        return (new PlanInput(drawing.contours, thick, material, [.. (PlanCabinet?.Invoke() ?? []).Select(c => c.Tool)], MaxSpindleRpm: PlanMaxRpm?.Invoke()) { Depths = step?.Depths, PartThickness = step?.Thickness, Pockets = step?.Pockets, Recesses = step?.Recesses, Steps = step?.Steps, Windows = step?.Windows, Regions = step is null ? null : PlanRegionNames?.Invoke().Regions is { Count: > 0 } named ? named : step.Regions, RegionOf = step?.RegionOf, PartMesh = step?.Mesh, OutlineProblem = step?.OutlineProblem, Choices = new Dictionary<string, string>(_choices), Stock = PlanStockBox, StockAbove = PlanStock?.Invoke()?.MaxZ, JobOperations = [.. PlanJobOperations?.Invoke() ?? []], DoneKey = step is not null ? PlanDoneKey?.Invoke() ?? "" : "" }, null);
    }

    private void LoadPlan()
    {
        _loadingPlan = true;
        try
        {
            LoadPlanFields();
        }
        finally
        {
            _loadingPlan = false;
        }

        // Voltou para a aba: o desenho, o material ou as ferramentas podem ter mudado fora daqui
        if (CheckPlanStillValid() is { } stale)
        {
            InvalidatePlan(stale);
        }
    }

    private void LoadPlanFields()
    {
        FillPlanMaterials();
        RefreshDrawingText();
        SyncThickness(fill: true);
    }

    /// <summary>Sem material pré-escolhido: o usinador escolhe (o plano não sugere sem material).</summary>
    private void FillPlanMaterials()
    {
        bool loading = _loadingPlan;
        _loadingPlan = true; // o plano é conferido depois, com a lista pronta
        FillMaterials(_planMaterial, [.. _lib.Materials.Select(m => m.Name)]);
        _loadingPlan = loading;
    }

    /// <summary>Relê só o texto do desenho do Trabalho fresa (não mexe no plano, nos campos nem no Aplicar).</summary>
    private void RefreshDrawingText()
    {
        StepPlanDrawing? step = PlanStepDrawing?.Invoke();
        _srcStep.IsEnabled = step is { Ok: true };
        ToolTip.SetTip(_srcStep, _srcStep.IsEnabled ? null : "Abra um STEP no Trabalho fresa (o 3D lê a peça) para usar esta fonte.");
        if (_useStep && !_srcStep.IsEnabled)
        {
            _srcDrawing.IsChecked = true; // a peça STEP saiu do Trabalho: volta ao desenho
            return;
        }

        if (_useStep && step is { Ok: true })
        {
            _planDrawing.Text = $"Peça STEP do Trabalho fresa: {step.Contours.Count} contorno(s), espessura {step.Thickness.ToString("0.###", Br)} mm lida do modelo."
                + string.Concat(step.Notes.Select(n => "\n• " + n));
        }
        else
        {
            int n = PlanDrawing?.Invoke().Contours.Count ?? 0;
            _planDrawing.Text = n > 0
                ? $"Desenho do Trabalho fresa: {n} contorno(s)."
                : "Nenhum desenho no Trabalho fresa. Abra um DXF em CAM › Trabalho fresa e volte aqui.";
        }

        RefreshFixtureText(); // a fixação também vem do Trabalho e pode ter mudado
    }

    /// <summary>Troca a fonte do plano: o plano sugerido deixa de valer e a espessura passa a vir do modelo (ou volta ao do desenho).</summary>
    private void OnSourceChanged()
    {
        bool step = _srcStep.IsChecked == true;
        if (step == _useStep)
        {
            return;
        }

        _useStep = step;
        if (_plan is not null)
        {
            _plan = null;
            _planApply.IsEnabled = false;
            ClearPlanTools();
            _planResult.Text = "⚠ A fonte do plano mudou: sugira de novo.";
            RefreshPlanApply();
        }

        _planThickness.IsReadOnly = step;
        if (step && PlanStepDrawing?.Invoke() is { Ok: true } sd)
        {
            _loadingPlan = true;
            _planThickness.Text = sd.Thickness.ToString("0.###", Br);
            _thicknessFromJob = false;
            _loadingPlan = false;
        }
        else if (!step)
        {
            SyncThickness(fill: true);
        }

        RefreshDrawingText();
    }

    private int _suggestRun;

    private async Task SuggestPlan()
    {
        int run = ++_suggestRun;
        _planDoneStop?.Cancel();
        _plan = null;
        _planApply.IsEnabled = false;
        ClearPlanTools();
        (PlanInput? input, string? error) = BuildPlanInput();
        if (input is null)
        {
            _planResult.Text = error is not null && error.StartsWith("O desenho", StringComparison.Ordinal) ? "Abra um DXF em CAM › Trabalho fresa primeiro." : error;
            RefreshPlanApply();
            return;
        }

        if (input.Material is null)
        {
            _planResult.Text = "⚠ " + AssistPlanner.MissingMaterial;
            RefreshPlanApply();
            return;
        }

        ForgetChoicesOfOtherDrawing(input);
        input = input with { Choices = new Dictionary<string, string>(_choices) };

        // ASSIST-STEP-01: o desbaste adaptativo leva segundos para testar; a conta é feita fora da tela, sobre uma cópia das listas
        PlanInput frozen = input with { Contours = [.. input.Contours], Tools = [.. input.Tools] };
        PlanResult plan;
        try
        {
            if (input.DoneKey.Length > 0 && ReadPlanDone is { } read && PlanStepDrawing?.Invoke() is { } drawing)
            {
                if (_planDone is not { } last || last.Key != input.DoneKey || !ReferenceEquals(last.Drawing, drawing) || last.Done.NotChecked is not null)
                {
                    _planResult.Text = "Conferindo o que já foi usinado…";
                    CancellationTokenSource stop = _planDoneStop = new CancellationTokenSource();
                    PlanDone done = await read(drawing, stop.Token);
                    if (run != _suggestRun)
                    {
                        return;
                    }

                    _planDone = last = (input.DoneKey, drawing, done);
                }

                frozen = frozen with { Done = last.Done };
            }

            _planResult.Text = "Calculando o plano…";
            plan = await Task.Run(() => AssistPlanner.Plan(frozen));
        }
        catch (OperationCanceledException) when (run != _suggestRun)
        {
            return;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            _planResult.Text = "⚠ Não consegui calcular o plano: " + e.Message;
            RefreshPlanApply();
            return;
        }

        if (run != _suggestRun)
        {
            return; // outra sugestão começou depois desta
        }

        ClearPlanTools();
        _plan = plan;
        if (CheckPlanStillValid() is { } stale)
        {
            InvalidatePlan(stale); // algo mudou enquanto calculava
            return;
        }

        ShowSuggestion(plan, input);
        ShowPartBank(plan);
        ShowPlanDepths(plan, input);
        RefreshPlanApply();
    }
}
