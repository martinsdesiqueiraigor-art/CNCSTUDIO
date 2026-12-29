using System.Globalization;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Threading;
using CncStudio.App.Settings;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Setup;

namespace CncStudio.App.Modules;

/// <summary>Painel de propriedades da operação selecionada (J3): cada campo vira uma alteração do <see cref="CamOperationSpec"/>.</summary>
public partial class JobView
{
    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    private static string Fmt(double v) => v.ToString("0.###", Br);

    private static double ParseNum(string? text)
    {
        string t = (text ?? "").Trim().Replace(',', '.');
        return double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && double.IsFinite(v) ? v : double.NaN;
    }

    // UI-PRO-P1a: abas do painel da operação; a escolha vale ao trocar de operação (se a nova tiver a aba)
    private OpTabs? _opTabs;
    private string _opTab = "ferramenta";
    private string _curTab = "ferramenta";
    private readonly Dictionary<string, (string Tab, TextBox Box)> _fieldBoxes = [];
    private readonly Dictionary<string, (string Tab, Control Box)> _fieldLists = [];

    /// <summary>Todos os campos da operação no painel: os de digitar e as listas que podem ficar sem escolha.</summary>
    private Dictionary<string, (string Tab, Control Box)> FieldControls => _fieldBoxes
        .Select(f => KeyValuePair.Create(f.Key, (f.Value.Tab, (Control)f.Value.Box)))
        .Concat(_fieldLists).ToDictionary();

    /// <summary>O painel do que está escolhido na árvore; quem chama é o <see cref="BuildProps"/>.</summary>
    private void BuildPanel()
    {
        if (_limitPick is { } waiting && (SelectedOp() != waiting || _validarOpen || _holePanelOpen || _restSource is not null))
        {
            EndLimitPick();
        }

        _stockSection = null;
        _restFill = null;
        _restResult = null;
        _lapSummary = null;
        _layersLine = null;
        PropsPanel.Children.Clear();
        _opTabs = null;
        _fieldBoxes.Clear();
        _fieldLists.Clear();
        _fixtureKind = null;
        _bankCombo = null;
        AvisosBox.ShownElsewhere(_validarOpen);
        if (_validarOpen)
        {
            ValidarProps();
            return;
        }

        if (_holePanelOpen && _holeReport is not null)
        {
            HolePanel();
            return;
        }

        // CAM-RESTO3D-01
        if (_restSource is { } rest && rest < _job.Operations.Count && CamRest3D.Applies(_job.Operations[rest]))
        {
            RestPanel(rest);
            return;
        }

        CloseRest();
        if (Rows.SelectedItem?.Tag is TreeTag { Kind: "part" })
        {
            PartProps();
            return;
        }

        if (Rows.SelectedItem?.Tag is TreeTag { Kind: "fixture" })
        {
            FixtureProps();
            return;
        }

        if (Rows.SelectedItem?.Tag is TreeTag { Kind: "zero" })
        {
            ZeroProps();
            return;
        }

        if (Rows.SelectedItem?.Tag is TreeTag { Kind: "side" } side && side.Index <= _job.Sides.Count)
        {
            SideProps(side.Index);
            return;
        }

        if (ShowsNewOps)
        {
            NewOpsProps(); // CAM-OK-01
            return;
        }

        if (SelectedGroup() is { } groupId)
        {
            GroupProps(groupId); // CAM-ARVORE-01
            return;
        }

        if (ShowsChoice)
        {
            ChoiceProps(); // CAM-GEOM-01
            return;
        }

        if (SelectedOp() is not { } i || i >= _job.Operations.Count)
        {
            PropsPanel.Children.Add(new TextBlock { Text = "Propriedades", FontSize = 18, FontWeight = Avalonia.Media.FontWeight.Bold });
            PropsPanel.Children.Add(new TextBlock { Text = "Selecione uma operação na árvore para editar os dados dela.", Opacity = 0.7, TextWrapping = Avalonia.Media.TextWrapping.Wrap, FontSize = 12 });
            return;
        }

        CamOperationSpec s = Shown(i);
        PropsPanel.Children.Add(new TextBlock { Text = "Propriedades", FontSize = 18, FontWeight = Avalonia.Media.FontWeight.Bold });
        PropsPanel.Children.Add(new TextBlock { Text = CamJobInfo.OpTitle(i, s), Opacity = 0.75, TextWrapping = Avalonia.Media.TextWrapping.Wrap, FontSize = 12 });
        if (OpOrigin.Describe(s.Origin) is { } origin)
        {
            // marca de origem (missão 11): sempre com texto; rascunho em âmbar
            PropsPanel.Children.Add(UiKit.StatusNote(origin.Text + " (informado, não verificado)", origin.Kind));
        }

        _curTab = ""; // o nome fica acima das abas
        Text(i, "Nome", s.Label, "padrão", (x, v) => x with { Label = v.Trim() });

        List<(string, string)> tabList = [("ferramenta", "Ferramenta"), ("corte", "Corte")];
        if (s.Kind != JobOpKind.WrapText)
        {
            tabList.Add(("alturas", "Alturas"));
        }

        tabList.Add(("estrategia", "Estratégia"));
        if (_stockOn)
        {
            tabList.Add(("verificacao", "Verificação"));
        }

        _opTabs = new OpTabs(tabList, _opTab, k => _opTab = k);
        PropsPanel.Children.Add(_opTabs.Root);
        void In(string key)
        {
            _curTab = key;
            _propsTarget = _opTabs.Panel(key);
        }

        In("estrategia");
        GeometrySection(i, s);

        if (s.Kind is JobOpKind.Contour or JobOpKind.Pocket or JobOpKind.Facing or JobOpKind.Drilling or JobOpKind.Chamfer)
        {
            var combo = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
            bool drill = s.Kind == JobOpKind.Drilling;
            if (drill)
            {
                combo.Items.Add(new ComboBoxItem { Content = "Todos os círculos" });
            }

            for (int c = 0; c < PanelJob(i).Contours.Count; c++)
            {
                combo.Items.Add(new ComboBoxItem { Content = CamJobInfo.ContourTitle(PanelJob(i).Contours[c], c) });
            }

            int offset = drill ? 1 : 0;
            combo.SelectedIndex = Math.Clamp(s.ContourIndex + offset, 0, Math.Max(0, combo.Items.Count - 1));
            combo.SelectionChanged += (_, _) =>
            {
                int chosen = combo.SelectedIndex - offset;
                if (chosen != s.ContourIndex)
                {
                    Edit(i, x => x with { ContourIndex = chosen }, rebuild: true);
                }
            };
            Section("Desenho");
            PropsPanel.Children.Add(combo);
            TrackCombo("Desenho", combo, n => ((ComboBoxItem)combo.Items[n]!).Content as string ?? "");
        }

        In("ferramenta");
        BankPicker(i);
        // BANCO-T-01: nome e Ø vêm do armário (só leitura); T, rotação e avanços são da operação
        FromCabinet("Nome da ferramenta", s.Tool.Name, $"F{s.Tool.F} {s.Tool.Name} {s.Surface3D?.ToolType} {s.Surface3D?.CornerRadius}");
        Num(i, CamJobInfo.ToolNumberField, "", s.Tool.Number, (x, v) => x with { Tool = x.Tool with { Number = (int)Math.Round(v) } }, check: CamJobInfo.ToolNumberError, caption: "T no magazine");
        FromCabinet(CamJobInfo.DiameterField, s.Tool.Diameter > 0 && !CamJobInfo.Unknown(s, CamJobInfo.DiameterField) ? Fmt(s.Tool.Diameter) + " mm" : "");
        In("corte");
        Num(i, "Rotação", "rpm", s.Tool.SpindleRpm, (x, v) => x with { Tool = x.Tool with { SpindleRpm = v } }, rebuild: true);
        if (CamJobInfo.SpindleWarning(s.Tool.SpindleRpm, MachineSource?.Invoke()?.MaxSpindleRpm) is { } spindle)
        {
            // só conferência: a rotação e o programa continuam os digitados
            PropsPanel.Children.Add(UiKit.StatusNote(spindle, "pending"));
        }

        Num(i, s.Kind == JobOpKind.WrapText ? "Avanço na superfície" : "Avanço no plano", "mm/min", s.Tool.FeedXY, (x, v) => x with { Tool = x.Tool with { FeedXY = v } });
        Num(i, "Avanço de descida", "mm/min", s.Tool.FeedZ, (x, v) => x with { Tool = x.Tool with { FeedZ = v } });

        if (s.Kind != JobOpKind.WrapText)
        {
            In("alturas");
            Num(i, "Z seguro (rápido)", "mm", s.Levels.SafeZ, (x, v) => x with { Levels = x.Levels with { SafeZ = v } });
            Num(i, "Z de aproximação", "mm", s.Levels.ClearanceZ, (x, v) => x with { Levels = x.Levels with { ClearanceZ = v } });
            // CAM-LOTE-01: as alturas dos valores iniciais são medidas do topo: entram quando ele é digitado
            bool waitsTop = _job.NewOpValues.WaitsTop(_job.Operations[i]);
            Num(i, CamNewOpValues.TopField, "mm", s.Levels.TopZ, (x, v) => _job.NewOpValues.WithTop(_job.Operations[i], x, v), rebuild: waitsTop);
            if (waitsTop && s.MissingFields.Contains(CamNewOpValues.TopField))
            {
                PropsPanel.Children.Add(UiKit.StatusNote($"Digite o Z topo: {_job.NewOpValues.AboveTopText()} dos valores iniciais entram junto.", "pending"));
            }

            if (s.Kind != JobOpKind.Chamfer)
            {
                // o chanfro tem um passe só: o fundo é o topo menos a profundidade do chanfro
                Num(i, "Z fundo", "mm", s.Levels.BottomZ, (x, v) => x with { Levels = x.Levels with { BottomZ = v } });
                if ((s.Kind != JobOpKind.Drilling || s.MissingFields.Contains("Passe em Z")) // a furação desce pelo ciclo: não usa o passe
                    && s.Kind != JobOpKind.Rough3D) // CAM-RESTO3D-01, CAM-DESBASTE-ENTRADAS-01: no resto e no desbaste 3D ele fica na Estratégia
                {
                    Num(i, CamNewOpValues.StepField, "mm", s.Levels.StepDown, (x, v) => x with { Levels = x.Levels with { StepDown = v } });
                }
            }

            // CAM-FURO-02: furo passante, a ponta passa do fundo (Fusion: Drill tip through bottom + Break-through depth)
            if (s.Kind == JobOpKind.Drilling && s.Drill is { } dd)
            {
                Section("Fundo");
                Pick(i, "Ponta da broca", ["Ponta no fundo", "Ponta passa (passante)"], dd.TipThrough ? 1 : 0, (x, n) => CamJobInfo.WithTipThrough(x, n == 1), rebuild: true);
                if (dd.TipThrough)
                {
                    Num(i, CamJobInfo.DrillExitField, "mm", dd.Exit, (x, v) => x with { Drill = x.Drill! with { Exit = v } }, rebuild: true);
                    Num(i, CamJobInfo.TipAngleField, "°", dd.TipAngle, (x, v) => x with { Drill = x.Drill! with { TipAngle = v } }, rebuild: true);
                    bool known = !CamJobInfo.Unknown(s, CamJobInfo.TipAngleField) && dd.TipAngle is > 0 and < 180 && s.Tool.Diameter > 0;
                    string text = known
                        ? $"Ponta da broca (Ø{Fmt(s.Tool.Diameter)} · {Fmt(dd.TipAngle)}°): {Fmt(Math.Round(dd.TipLength(s.Tool.Diameter), 2))} mm. Z final da ponta = {Fmt(s.Levels.BottomZ)} − {Fmt(Math.Round(dd.TipLength(s.Tool.Diameter), 2))} − saída"
                            + (CamJobInfo.Unknown(s, CamJobInfo.DrillExitField) ? "." : $" = {Fmt(Math.Round(s.Levels.BottomZ - dd.BelowBottom(s.Tool.Diameter), 3))}.")
                        : "Ponta = Ø/2 ÷ tan(ângulo/2). Informe o Ø e o ângulo da ponta (o banco traz o ângulo quando tem).";
                    PropsPanel.Children.Add(new TextBlock { Text = text, Opacity = 0.65, FontSize = 11, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
                }
            }

            // CAM-AR-01b: topo a partir do material (Fusion: Top Height from Stock top)
            StartSection(i, s);
        }

        In("estrategia");
        switch (s.Kind)
        {
            case JobOpKind.Contour when s.ContourParams is { } c:
                Section("Contorno");
                Pick(i, "Lado", ["Por fora", "Por dentro", "Sobre a linha"], (int)c.Side, (x, n) => x with { ContourParams = x.ContourParams! with { Side = (ContourSide)n } }, rebuild: true);
                Check(i, "Concordante (climb)", c.Climb, (x, b) => x with { ContourParams = x.ContourParams! with { Climb = b } });
                Check(i, "Compensação no controle (G41/G42)", c.ControllerComp, (x, b) => x with { ContourParams = x.ContourParams! with { ControllerComp = b } });
                Num(i, "Sobremetal", "mm", c.Allowance, (x, v) => x with { ContourParams = x.ContourParams! with { Allowance = v } });
                Num(i, "Raio de entrada", "mm", c.LeadRadius, (x, v) => x with { ContourParams = x.ContourParams! with { LeadRadius = v } });
                // CAM-RAMPA-CONT-01: entrada vertical (como sempre) ou em rampa pelo próprio percurso
                bool ramped = CamJobInfo.ContourRamped(s);
                Pick(i, "Entrada", ["Vertical", "Rampa no contorno"], ramped ? 1 : 0, (x, n) => n == 1
                    ? CamJobInfo.SetMissing(x, CamJobInfo.ContourRampField, x.ContourParams!.RampAngle <= 0)
                    : CamJobInfo.SetMissing(x with { ContourParams = x.ContourParams! with { RampAngle = 0 } }, CamJobInfo.ContourRampField, false), rebuild: true);
                if (ramped)
                {
                    Num(i, CamJobInfo.ContourRampField, "°", c.RampAngle, (x, v) => x with { ContourParams = x.ContourParams! with { RampAngle = v } },
                        check: v => v <= 0 || v > CamOperations.MaxContourRamp ? $"De mais de 0 até {CamOperations.MaxContourRamp:0}°." : null);
                }

                break;
            case JobOpKind.Chamfer when s.Chamfer is { } ch:
                Section("Chanfro (fresa em V)");
                Pick(i, "Lado", ["Por fora do contorno", "Por dentro do contorno"], ch.Side == ContourSide.Inside ? 1 : 0, (x, n) => x with { Chamfer = x.Chamfer! with { Side = n == 1 ? ContourSide.Inside : ContourSide.Outside } });
                Num(i, CamJobInfo.TipAngleField, "°", ch.TipAngle, (x, v) => x with { Chamfer = x.Chamfer! with { TipAngle = v } });
                Num(i, CamJobInfo.ChamferWidthField, "mm", ch.Width, (x, v) => x with { Chamfer = x.Chamfer! with { Width = v } });
                Num(i, CamJobInfo.ChamferDepthField, "mm", ch.Depth, (x, v) => x with { Chamfer = x.Chamfer! with { Depth = v } });
                Num(i, CamJobInfo.ChamferLeadField, "mm", ch.LeadRadius, (x, v) => x with { Chamfer = x.Chamfer! with { LeadRadius = v } });
                PropsPanel.Children.Add(new TextBlock { Text = "O Ø da ferramenta é o Ø da fresa em V. A profundidade é da ponta, abaixo do topo. Considera ponta afiada: ponta plana deixa o chanfro menor que o digitado.", Opacity = 0.65, FontSize = 11, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
                break;
            case JobOpKind.Pocket when s.PocketParams is { Strategy: PocketStrategy.Adaptive } ap:
                // CAM-ADAPT-01c: desbaste adaptativo (Fusion 2D Adaptive: Optimal load, Minimum cutting radius, Stock to leave, Both ways)
                Section(ap.Rest ? "Desbaste de resto" : "Desbaste adaptativo");
                // CAM-RESTO-01: corta só o que as operações acima deixaram (o bruto por operação, em ordem)
                Pick(i, "Material a cortar", ["Bruto inteiro", "Resto das anteriores"], ap.Rest ? 1 : 0, (x, n) => CamJobInfo.WithRest(x, n == 1), rebuild: true);
                if (ap.Rest)
                {
                    Num(i, CamJobInfo.RestThinField, "mm", ap.RestThin, (x, v) => x with { PocketParams = x.PocketParams! with { RestThin = v } },
                        check: v => v < 0 ? "Não pode ser negativo." : null);
                    PropsPanel.Children.Add(new TextBlock { Text = "O resto é o bruto depois das operações acima (o mesmo da barra Antes/Depois). Resto mais fino que este valor fica, na lateral e no fundo (ex.: o sobremetal do acabamento). Mudar uma operação acima ou a ordem recalcula o resto.", Opacity = 0.65, FontSize = 11, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
                }

                Num(i, CamJobInfo.AdaptiveLoadField, "mm", ap.OptimalLoad, (x, v) => x with { PocketParams = x.PocketParams! with { OptimalLoad = v } },
                    check: v => v <= 0 ? "A carga ótima precisa ser maior que zero." : s.Tool.Diameter > 0 && v > (s.Tool.Diameter / 2) + 1e-9 ? "A carga ótima vai até 50% do Ø da ferramenta." : null);
                PropsPanel.Children.Add(new TextBlock { Text = "Largura de corte máxima. O passe em Z é o das Alturas (passes iguais); com carga pequena ele pode ser fundo, até o comprimento de corte da fresa.", Opacity = 0.65, FontSize = 11, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
                Num(i, "Sobremetal na parede", "mm", ap.FinishAllowance, (x, v) => x with { PocketParams = x.PocketParams! with { FinishAllowance = v } });
                Num(i, "Sobremetal no fundo", "mm", ap.FloorAllowance, (x, v) => x with { PocketParams = x.PocketParams! with { FloorAllowance = v } });
                Num(i, "Raio mínimo (preferência)", "mm", ap.MinRadius, (x, v) => x with { PocketParams = x.PocketParams! with { MinRadius = v } });
                Check(i, "Os dois sentidos (concordante e discordante)", ap.BothWays, (x, v) => x with { PocketParams = x.PocketParams! with { BothWays = v } });
                PropsPanel.Children.Add(new TextBlock { Text = "O raio mínimo é preferência: a carga ótima vale primeiro. Sem os dois sentidos, o corte prefere o concordante.", Opacity = 0.65, FontSize = 11, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
                Check(i, "Contornar ilhas (contornos do desenho dentro deste)", s.Islands, (x, v) => x with { Islands = v });
                if (s.Geometry?.Border == PocketBorder.Open)
                {
                    PropsPanel.Children.Add(new TextBlock { Text = "Borda aberta: entra por fora do bruto, sem hélice. A hélice só vale para uma região que não se alcança por fora.", Opacity = 0.65, FontSize = 11, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
                }

                if (ap.Rest)
                {
                    // CAM-RESTO-01: desce no ar sobre o que já está limpo; a hélice só se um resto não tiver lado limpo
                    PocketEntry[] restEntries = [PocketEntry.Default, PocketEntry.Helix, PocketEntry.PreDrill];
                    Pick(i, "Entrada", ["Pelo limpo (sem hélice)", "Hélice", "Pré-furo (Furação anterior)"], Math.Max(0, Array.IndexOf(restEntries, ap.Entry)),
                        (x, n) => x with { PocketParams = x.PocketParams! with { Entry = restEntries[n] } }, rebuild: true);
                }
                else
                {
                    Pick(i, "Entrada", ["Hélice", "Pré-furo (Furação anterior)"], ap.Entry == PocketEntry.PreDrill ? 1 : 0, (x, n) => x with { PocketParams = x.PocketParams! with { Entry = n == 1 ? PocketEntry.PreDrill : PocketEntry.Helix } }, rebuild: true);
                }

                if (ap.Entry == PocketEntry.Helix)
                {
                    Num(i, CamJobInfo.HelixDiameterField, "mm", ap.HelixDiameter, (x, v) => x with { PocketParams = x.PocketParams! with { HelixDiameter = v } });
                    Num(i, CamJobInfo.HelixPitchField, "mm", ap.HelixPitch, (x, v) => x with { PocketParams = x.PocketParams! with { HelixPitch = v } });
                }

                Pick(i, "Estratégia", ["Anéis de fora para dentro", "Zigue-zague", "Anéis de dentro para fora", "Espiral", "Adaptativo"], (int)ap.Strategy, (x, n) => CamPalette.WithStrategy(x, (PocketStrategy)n), rebuild: true);
                break;
            case JobOpKind.Pocket when s.PocketParams is { } p:
                Section("Bolsão");
                Num(i, "Passo lateral", "% Ø", p.StepOverPercent, (x, v) => x with { PocketParams = x.PocketParams! with { StepOverPercent = v } });
                Num(i, "Sobremetal de acabamento", "mm", p.FinishAllowance, (x, v) => x with { PocketParams = x.PocketParams! with { FinishAllowance = v } });
                Num(i, "Raio de entrada", "mm", p.LeadRadius, (x, v) => x with { PocketParams = x.PocketParams! with { LeadRadius = v } });
                Check(i, "Contornar ilhas (contornos do desenho dentro deste)", s.Islands, (x, v) => x with { Islands = v });
                Pick(i, "Entrada", ["Padrão (rampa pelo contorno)", "Rampa com ângulo", "Hélice", "Mergulho reto", "Pré-furo (Furação anterior)"], (int)p.Entry, (x, n) => x with { PocketParams = x.PocketParams! with { Entry = (PocketEntry)n } }, rebuild: true);
                if (p.Entry == PocketEntry.Ramp)
                {
                    Num(i, CamJobInfo.RampAngleField, "°", p.RampAngle, (x, v) => x with { PocketParams = x.PocketParams! with { RampAngle = v } });
                }

                if (p.Entry == PocketEntry.Helix)
                {
                    Num(i, CamJobInfo.HelixDiameterField, "mm", p.HelixDiameter, (x, v) => x with { PocketParams = x.PocketParams! with { HelixDiameter = v } });
                    Num(i, CamJobInfo.HelixPitchField, "mm", p.HelixPitch, (x, v) => x with { PocketParams = x.PocketParams! with { HelixPitch = v } });
                }

                Pick(i, "Estratégia", ["Anéis de fora para dentro", "Zigue-zague", "Anéis de dentro para fora", "Espiral", "Adaptativo"], (int)p.Strategy, (x, n) => CamPalette.WithStrategy(x, (PocketStrategy)n), rebuild: true);
                break;
            case JobOpKind.Rough3D or JobOpKind.Finish3D when s.Surface3D is { } sf:
                if (sf.Rest is not null)
                {
                    RestProps(i, s, sf);
                    break;
                }

                // CAM-3D-01: desbaste e acabamento 3D sobre a peça do Trabalho
                // CAM-LIMITE3D-01: limite de área (contorno do desenho), contenção e folga
                LimitSection(i, s);
                if (s.ContourIndex >= 0)
                {
                    Pick(i, "Contenção", ["Ferramenta dentro", "Centro no limite"], (int)sf.Containment, (x, n) => x with { Surface3D = x.Surface3D! with { Containment = (BoundaryContainment)n } });
                    Num(i, "Folga do limite", "mm", sf.BoundaryOffset, (x, v) => x with { Surface3D = x.Surface3D! with { BoundaryOffset = v } });
                    PropsPanel.Children.Add(new TextBlock { Text = "Folga: + afasta para fora, − para dentro. Fora do limite não corta.", Opacity = 0.65, FontSize = 11, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
                }

                Section(s.Kind == JobOpKind.Rough3D ? "Desbaste 3D por níveis" : "Acabamento 3D");
                bool zLevels = s.Kind == JobOpKind.Finish3D && sf.ZLevels; // CAM-NIVELZ-01
                if (s.Kind == JobOpKind.Finish3D)
                {
                    Pick(i, "Estratégia", ["Varredura em X", "Nível Z"], zLevels ? 1 : 0, (x, n) => CamSurface3D.WithZLevels(x, n == 1), rebuild: true);
                }
                else
                {
                    // CAM-DESBASTE-VOLTAS-01
                    Pick(i, "Percurso", ["Linhas em X", "Voltas no contorno"], sf.ContourLoops ? 1 : 0, (x, n) => CamSurface3D.WithLoops(x, n == 1), rebuild: true);
                }

                PropsPanel.Children.Add(new TextBlock { Text = zLevels ? "Voltas em altura fixa, de cima para baixo. Nas partes rasas entram voltas extras, até o passo lateral máximo." : (s.Kind == JobOpKind.Rough3D && sf.ContourLoops ? "Em cada camada, voltas que acompanham a peça, sem subir entre elas. " : "Superfície: a peça 3D. ") + (s.Kind == JobOpKind.Rough3D ? (s.ContourIndex >= 0 ? "Área em XY: o limite (dentro dele, fora da peça vai até o fundo)." : "Área em XY: o bruto do trabalho (fora da peça vai até o fundo).") : "Direção: ao longo de X."), Opacity = 0.65, FontSize = 11, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
                string? StepError(double v) => v <= 0 ? "O passo lateral precisa ser maior que zero." : s.Tool.Diameter > 0 && v > s.Tool.Diameter ? "O passo lateral vai até o Ø da ferramenta." : null;
                if (zLevels)
                {
                    Num(i, CamJobInfo.ZLevelStepField, "mm", sf.ZLevelStep, (x, v) => x with { Surface3D = x.Surface3D! with { ZLevelStep = v } }, check: v => v <= 0 ? "O passo em Z precisa ser maior que zero." : null);
                    Num(i, CamJobInfo.ZLevelStepOverField, "mm", sf.ZLevelStepOver, (x, v) => x with { Surface3D = x.Surface3D! with { ZLevelStepOver = v } }, check: StepError);
                }
                else
                {
                    Num(i, CamJobInfo.Surface3DStepOverField, "mm", sf.StepOver, (x, v) => x with { Surface3D = x.Surface3D! with { StepOver = v } }, check: StepError);
                }

                if (s.Kind == JobOpKind.Rough3D)
                {
                    // CAM-DESBASTE-ENTRADAS-01: o mesmo valor do "Passe em Z" das outras operações, com as camadas que ele dá
                    Num(i, CamNewOpValues.StepField, "mm", s.Levels.StepDown, (x, v) => x with { Levels = x.Levels with { StepDown = v } },
                        check: v => v <= 0 ? "A descida máxima por camada precisa ser maior que zero." : null, caption: "Descida máx. por camada");
                    PropsPanel.Children.Add(_layersLine = new TextBlock { Opacity = 0.65, FontSize = 11, TextWrapping = Avalonia.Media.TextWrapping.Wrap, Tag = i });
                    FillLayers();
                    RoughEntryFields(i, s, sf);
                    PlungeLimitField(i, sf);
                    Num(i, CamJobInfo.Surface3DWallField, "mm", sf.WallStock, (x, v) => x with { Surface3D = x.Surface3D! with { WallStock = v } }, check: v => v < 0 ? "Não pode ser negativa." : null);
                    Num(i, CamJobInfo.Surface3DFloorField, "mm", sf.FloorStock, (x, v) => x with { Surface3D = x.Surface3D! with { FloorStock = v } }, check: v => v < 0 ? "Não pode ser negativa." : null);

                    // CAM-SUPERF-01: passada que segue a superfície depois dos níveis
                    Section("Passada na superfície");
                    Check(i, "Acompanhar a superfície depois dos níveis", sf.FollowSurface, CamSurface3D.WithFollow, rebuild: true);
                    if (sf.FollowSurface)
                    {
                        Num(i, CamJobInfo.Surface3DFollowField, "mm", sf.FollowStepOver, (x, v) => x with { Surface3D = x.Surface3D! with { FollowStepOver = v } },
                            check: v => v <= 0 ? "O passo lateral precisa ser maior que zero." : s.Tool.Diameter > 0 && v > s.Tool.Diameter ? "O passo lateral vai até o Ø da ferramenta." : null, caption: "Passo lateral");
                        PropsPanel.Children.Add(new TextBlock { Text = "Tira o que ficou entre um nível e outro. Usa as mesmas sobras. A descida vai no avanço em Z.", Opacity = 0.65, FontSize = 11, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
                    }
                }
                else
                {
                    Num(i, CamJobInfo.Surface3DToleranceField, "mm", sf.Tolerance, (x, v) => x with { Surface3D = x.Surface3D! with { Tolerance = v } }, check: v => v <= 0 ? "A tolerância precisa ser maior que zero." : null);
                    PlungeLimitField(i, sf);
                }

                string shape = sf.ToolType switch
                {
                    "topo" => "fresa de topo",
                    "toroidal" => $"toroidal, raio de canto {sf.CornerRadius:0.###} mm",
                    "esferica" => "esférica",
                    null => "não informada: escolha a ferramenta no banco",
                    var other => other + " (não serve aqui)",
                };
                PropsPanel.Children.Add(new TextBlock { Text = "Forma da ferramenta (do banco): " + shape + (s.Kind == JobOpKind.Rough3D ? ". Aceita topo, toroidal ou esférica." : ". Só esférica."), Opacity = 0.65, FontSize = 11, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
                if (zLevels)
                {
                    PropsPanel.Children.Add(_lapSummary = new TextBlock { Opacity = 0.65, FontSize = 11, TextWrapping = Avalonia.Media.TextWrapping.Wrap, Tag = i });
                    FillLapSummary();
                }
                else if (sf.ToolType == "esferica" && sf.StepOver > 0 && s.Tool.Diameter > sf.StepOver)
                {
                    double r = s.Tool.Diameter / 2;
                    double cusp = r - Math.Sqrt((r * r) - (sf.StepOver * sf.StepOver / 4));
                    PropsPanel.Children.Add(new TextBlock { Text = $"Cúspide teórica em superfície plana: {cusp:0.###} mm.", Opacity = 0.65, FontSize = 11 });
                }

                break;
            case JobOpKind.Facing:
                Section("Faceamento");
                Num(i, "Passo lateral", "% Ø", s.FacingStepOverPercent, (x, v) => x with { FacingStepOverPercent = v });
                break;
            case JobOpKind.Drilling when s.Drill is { } d:
                Section("Furação");
                Pick(i, "Ciclo", ["G81 furar", "G82 com pausa", "G83 bicando", "G73 quebra-cavaco", "G84 macho (Fanuc)", "G85 mandrilhar, sai em avanço (Fanuc)", "G86 mandrilhar, fuso parado (Fanuc)"], (int)d.Cycle, (x, n) => x with { Drill = x.Drill! with { Cycle = (DrillCycleKind)n } }, rebuild: true);
                Num(i, CamJobInfo.PeckField, "mm", d.Peck, (x, v) => x with { Drill = x.Drill! with { Peck = v } });
                Num(i, CamJobInfo.DwellField, "s", d.DwellSeconds, (x, v) => x with { Drill = x.Drill! with { DwellSeconds = v } });
                break;
            case JobOpKind.WrapText when s.Wrap is { } w:
                Section("Texto no cilindro (4º eixo contínuo)");
                Text(i, "Texto", w.Text, "", (x, v) => x with { Wrap = x.Wrap! with { Text = v } });
                Num(i, "Altura das letras", "mm", w.LetterHeight, (x, v) => x with { Wrap = x.Wrap! with { LetterHeight = v } });
                Pick(i, "Eixo rotativo", ["A (gira em torno de X)", "B (gira em torno de Y)"], w.Axis == "B" ? 1 : 0, (x, n) => x with { Wrap = x.Wrap! with { Axis = n == 1 ? "B" : "A" } });
                Num(i, "Diâmetro da peça", "mm", w.Setup.Diameter, (x, v) => x with { Wrap = x.Wrap! with { Setup = x.Wrap!.Setup with { Diameter = v } } });
                Num(i, "Início ao longo do eixo", "mm", w.Setup.StartAxial, (x, v) => x with { Wrap = x.Wrap! with { Setup = x.Wrap!.Setup with { StartAxial = v } } });
                Num(i, "Ângulo inicial", "°", w.Setup.StartAngle, (x, v) => x with { Wrap = x.Wrap! with { Setup = x.Wrap!.Setup with { StartAngle = v } } });
                Num(i, "Profundidade", "mm", w.Setup.Depth, (x, v) => x with { Wrap = x.Wrap! with { Setup = x.Wrap!.Setup with { Depth = v } } });
                Num(i, "Passe em profundidade", "mm", w.Setup.PassDepth, (x, v) => x with { Wrap = x.Wrap! with { Setup = x.Wrap!.Setup with { PassDepth = v } } });
                Num(i, "Folga acima da peça", "mm", w.Setup.Clearance, (x, v) => x with { Wrap = x.Wrap! with { Setup = x.Wrap!.Setup with { Clearance = v } } });
                Num(i, "Avanço de mergulho", "mm/min", w.Setup.PlungeFeed, (x, v) => x with { Wrap = x.Wrap! with { Setup = x.Wrap!.Setup with { PlungeFeed = v } } });
                break;
        }

        if (s.Kind != JobOpKind.WrapText)
        {
            Section("4º eixo e 3+2");
            Check(i, "Face girada (perfil da máquina)", s.Face is not null, (x, b) => WithoutFaceMissing(x) with { Face = b ? new RotaryFaceSpec("A", 90, 25) : null }, rebuild: true);
            MachineProfile? machine = MachineSource?.Invoke();
            bool tableTable = machine?.Configuration == MachineConfiguration.FiveAxisTableTable;
            if (s.Face is { Axis2: not null } || (s.Face is not null && tableTable))
            {
                // 3+2 só se oferece com perfil de mesa dupla; uma face 3+2 já salva aparece sempre (o erro do perfil vem no percurso)
                Check(i, "3+2: usar os dois eixos da mesa", s.Face?.Axis2 is not null, (x, b) => WithoutFaceMissing(x) with
                {
                    Face = b && machine is { Axes.Count: 2 } m
                        ? x.Face! with { Axis = m.Axes[0].Letter, Axis2 = m.Axes[1].Letter, Angle2 = 0 }
                        : x.Face! with { Axis = x.Face!.Axis is "A" or "B" ? x.Face.Axis : "A", Axis2 = null, Angle2 = 0 },
                }, rebuild: true);
            }

            IReadOnlyList<string> faceFields = CamJobInfo.FaceFields(s.Face);
            if (s.Face is { Axis2: { } axis2 } t)
            {
                PropsPanel.Children.Add(new TextBlock { Text = $"Basculante {t.Axis} carrega o giratório {axis2} (ordem do perfil da máquina).", Opacity = 0.65, FontSize = 11, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
                Num(i, faceFields[0], "°", t.Angle, (x, v) => x with { Face = x.Face! with { Angle = v } });
                Num(i, faceFields[1], "°", t.Angle2, (x, v) => x with { Face = x.Face! with { Angle2 = v } });
                Num(i, faceFields[2], "mm", t.AxisToFace, (x, v) => x with { Face = x.Face! with { AxisToFace = v } });
                PropsPanel.Children.Add(new TextBlock { Text = $"Desenhe a face de cima (Z 0 na face), como fica com os dois giros. O programa gira {axis2} e depois {t.Axis} na altura segura; os cursos vêm do perfil da máquina.", Opacity = 0.65, FontSize = 11, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
                PropsPanel.Children.Add(UiKit.StatusNote("⚠ " + RotaryIndexing.NotMachineVerified + " Colisão da mesa e da fixação nos giros não é verificada.", "pending"));
            }
            else if (s.Face is { } f)
            {
                Pick(i, "Eixo", ["A", "B"], f.Axis == "B" ? 1 : 0, (x, n) => x with { Face = x.Face! with { Axis = n == 1 ? "B" : "A" } });
                Num(i, faceFields[0], "°", f.Angle, (x, v) => x with { Face = x.Face! with { Angle = v } });
                Num(i, faceFields[1], "mm", f.AxisToFace, (x, v) => x with { Face = x.Face! with { AxisToFace = v } });
                PropsPanel.Children.Add(new TextBlock { Text = "Desenhe a face de cima (Z 0 na face). Rode primeiro no ar e confira o sentido de A/B.", Opacity = 0.65, FontSize = 11, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
            }
        }

        _propsTarget = null;
        AddStockSection(i);
        _compareTab = null;
        if (_stockOn)
        {
            AddCompareTab(i, _opTabs.Panel("verificacao"));
        }

        RefreshTabMarks(i);
    }

    // ---------------------------------------------------------------- campos

    private TextBlock? _lapSummary;

    /// <summary>CAM-NIVELZ-01: voltas e descidas do último cálculo, na aba Estratégia.</summary>
    private void FillLapSummary()
    {
        if (_lapSummary is not { Tag: int index } line)
        {
            return;
        }

        string? laps = index < _build.Items.Count ? _build.Items[index].Result?.Operation?.Warnings.FirstOrDefault(w => w.StartsWith(CamSurface3D.LapsWarning, StringComparison.Ordinal)) : null;
        line.Text = _shownPending ? "O número de voltas sai depois do OK." : laps?[CamSurface3D.LapsWarning.Length..].TrimEnd('.') ?? "";
        line.IsVisible = line.Text.Length > 0;
    }

    private TextBlock? _layersLine;

    /// <summary>CAM-DESBASTE-ENTRADAS-01: as camadas de verdade do desbaste 3D, com o que está digitado agora.</summary>
    private void FillLayers()
    {
        if (_layersLine is { Tag: int index } line && index < _job.Operations.Count)
        {
            line.Text = CamSurface3D.LayersText(Shown(index)) ?? "";
            line.IsVisible = line.Text.Length > 0;
        }
    }

    private void Section(string title) => CamShell.AddSection(PropsPanel, title);

    private static readonly string[] TabOrder = ["ferramenta", "corte", "alturas", "estrategia"];

    /// <summary>"Ir ao campo": abre a aba do primeiro campo vazio ou inválido da operação (na ordem das abas) e põe o cursor nele.</summary>
    private void FocusMissingField(int op)
    {
        if (_opTabs is null || op >= _job.Operations.Count)
        {
            return;
        }

        CamOperationSpec spec = Shown(op);
        KeyValuePair<string, (string Tab, Control Box)> hit = FieldControls
            .Where(f => (spec.MissingFields.Contains(f.Key) || spec.InvalidFields.Contains(f.Key)) && CamJobInfo.Counts(spec, f.Key))
            .OrderBy(f => Array.IndexOf(TabOrder, f.Value.Tab))
            .FirstOrDefault();
        if (hit.Value.Box is not null)
        {
            FocusField(hit.Value.Tab, hit.Value.Box);
        }
    }

    /// <summary>Abre a aba do campo e põe o cursor nele depois que a tela terminar de montar.</summary>
    private void FocusField(string tab, Control box)
    {
        _opTabs?.Select(tab);
        Dispatcher.UIThread.Post(() =>
        {
            box.BringIntoView();
            box.Focus(NavigationMethod.Tab);
        });
    }

    /// <summary>Escolha da ferramenta no armário da operação aberta (null = sem banco ou sem ferramenta ativa).</summary>
    private ComboBox? _bankCombo;

    /// <summary>Abre a aba Ferramenta com o foco na escolha do armário.</summary>
    private void FocusTool()
    {
        _opTabs?.Select("ferramenta");
        ComboBox? combo = _bankCombo;
        Dispatcher.UIThread.Post(() =>
        {
            combo?.BringIntoView();
            combo?.Focus(NavigationMethod.Tab);
        });
    }

    /// <summary>Marca a aba que tem campo vazio ou inválido que a operação usa agora (o motivo vai na dica da aba).</summary>
    private void RefreshTabMarks(int i)
    {
        if (_opTabs is null || i >= _job.Operations.Count)
        {
            return;
        }

        CamOperationSpec spec = Shown(i);
        HashSet<string> changed = [.. _fields.Where(f => _original.TryGetValue(f.Label, out string? o) && o != f.Now()).Select(f => f.Tab)];
        foreach (string tab in _fields.Select(f => f.Tab).Distinct())
        {
            List<string> bad = [.. FieldControls.Where(f => f.Value.Tab == tab
                && (spec.MissingFields.Contains(f.Key) || spec.InvalidFields.Contains(f.Key))
                && CamJobInfo.Counts(spec, f.Key)).Select(f => f.Key)];
            string? why = bad.Count == 0 ? null : "falta: " + string.Join(", ", bad);
            _opTabs.Mark(tab, !changed.Contains(tab) ? why : why is null ? "tem mudança sem aplicar" : why + "; tem mudança sem aplicar");
        }
    }

    private static Grid Row(string label, Control field, string unit = "") => Row(label, field, unit, out _);

    /// <summary><paramref name="side"/>: a coluna da unidade, onde também entra o valor de antes.</summary>
    private static Grid Row(string label, Control field, string unit, out TextBlock side)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("130,*,52"), ColumnSpacing = 6 };
        g.Children.Add(new TextBlock { Text = label, TextWrapping = Avalonia.Media.TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, FontSize = 12 });
        Grid.SetColumn(field, 1);
        g.Children.Add(field);
        var u = new TextBlock { Text = unit, VerticalAlignment = VerticalAlignment.Center, Opacity = 0.65, FontSize = 11 };
        Grid.SetColumn(u, 2);
        g.Children.Add(u);
        side = u;
        return g;
    }

    /// <summary>Marca de mudança do campo de digitar: moldura amarela e o valor de antes na coluna da unidade.</summary>
    private static Action<string?> SideMark(TextBox box, TextBlock side, string unit) => before =>
    {
        PaintChanged(box, before is not null);
        side.Text = before is null ? unit : unit.Length == 0 ? Was(before) : unit + "\n" + Was(before);
        side.Foreground = before is null ? CamColors.TextBrush : CamColors.PendingBrush;
        side.Opacity = before is null ? 0.65 : 1;
        side.TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis;
        ToolTip.SetTip(side, before is null ? null : Was(before));
    };

    /// <summary>Liga o campo de digitar ao rascunho: marca enquanto digita, lê ao sair e aplica no Enter.</summary>
    private void WatchTyping(TextBox box, Func<bool> unread, Action commit)
    {
        int panel = _panel;
        void Read()
        {
            if (panel == _panel)
            {
                _typing = null;
                commit();
            }
        }

        box.TextChanged += (_, _) =>
        {
            if (panel == _panel)
            {
                _typing = unread() ? Read : null;
                ShowDraft();
            }
        };
        box.LostFocus += (_, _) => Read();
        box.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                Read();
                string said = Errors.Text ?? "";
                if (ApplyDraft())
                {
                    Errors.Text = said; // o motivo do campo vazio ou inválido continua à vista
                }
            }
        };
    }

    /// <summary>Lista escolhida: o rótulo diz o valor de antes.</summary>
    private void TrackCombo(string label, ComboBox combo, Func<int, string> name, TextBlock? caption = null)
    {
        TextBlock? was = null;
        Panel into = PropsPanel;
        Track(label, () => combo.SelectedIndex < 0 ? "" : name(combo.SelectedIndex), before =>
        {
            PaintChanged(combo, before is not null);
            if (caption is not null)
            {
                caption.Text = before is null ? label : $"{label} · {Was(before)}";
                caption.Foreground = before is null ? CamColors.TextBrush : CamColors.PendingBrush;
                return;
            }

            if (before is not null && was is null)
            {
                was = new TextBlock { FontSize = 11, Foreground = CamColors.PendingBrush, TextWrapping = Avalonia.Media.TextWrapping.Wrap };
                into.Children.Insert(into.Children.IndexOf(combo) + 1, was);
            }

            if (was is not null)
            {
                was.IsVisible = before is not null;
                was.Text = Was(before ?? "");
            }
        });
    }

    /// <summary>Tira da operação os campos vazios da face girada (a face foi ligada, desligada ou trocou de modo: os campos são outros).</summary>
    private static CamOperationSpec WithoutFaceMissing(CamOperationSpec x)
    {
        IReadOnlyList<string> face = CamJobInfo.FaceFields(x.Face);
        return x with { MissingFields = x.MissingFields.Where(f => !face.Contains(f)).ToList() };
    }

    /// <summary>
    /// Campo numérico da operação. Vazio ou inválido (texto, ou o que <paramref name="check"/> recusar) marca o campo na operação
    /// (<see cref="CamJobInfo.SetMissing"/>): ela fica Incompleta, não gera e o número antigo não é usado nem mostrado (CAM-12).
    /// Um valor válido grava e tira a marca.
    /// </summary>
    private void Num(int i, string label, string unit, double value, Func<CamOperationSpec, double, CamOperationSpec> apply, bool rebuild = false, Func<double, string?>? check = null, string? caption = null)
    {
        CamOperationSpec? spec = i < _job.Operations.Count ? Shown(i) : null;
        bool missing = spec?.MissingFields.Contains(label) == true;
        bool invalid = spec?.InvalidFields.Contains(label) == true;
        var box = new TextBox { Text = missing || invalid ? "" : Fmt(value), MinHeight = 26, Watermark = "sem valor" };
        // UX-04f: o mesmo tracejado laranja do torno (CamShell), no lugar do vermelho
        (Grid field, Action<string?> Mark) = CamShell.DashedField(box);
        if (_opTabs is not null)
        {
            _fieldBoxes[label] = (_curTab, box);
        }


        // só fica marcado o campo que a operação usa agora (ex.: Bicada vazia em G81 não conta)
        bool Counts() => i < _job.Operations.Count && CamJobInfo.Counts(Shown(i), label);
        if ((missing || invalid) && Counts())
        {
            Mark(invalid ? CamJobInfo.InvalidMessage(label) + ". O valor antigo não é usado." : $"Falta {label}: digite um valor. O valor antigo não é usado.");
        }

        string shown = box.Text;
        string Now()
        {
            double v = ParseNum(box.Text);
            return double.IsNaN(v) || check?.Invoke(v) is not null ? "" : Fmt(v);
        }

        void Commit()
        {
            string typed = (box.Text ?? "").Trim();
            double v = ParseNum(typed);
            bool same = typed == shown;
            shown = typed;
            bool empty = typed.Length == 0;

            // com regra própria (T), texto ou número fora da regra é "inválido"; nos outros campos, texto conta como vazio
            bool bad = !empty && check is not null && (double.IsNaN(v) || check(v) is not null);
            bool none = empty || (!bad && double.IsNaN(v));
            if (none || bad)
            {
                string why = bad ? CamJobInfo.InvalidMessage(label)
                    : empty ? $"Falta {label}: digite um valor." : $"\"{typed}\" não é um número. Falta {label}.";
                if (none != missing || bad != invalid)
                {
                    missing = none;
                    invalid = bad;
                    Edit(i, x => CamJobInfo.SetFieldState(x, label, none, bad), rebuild);
                }

                if (Counts())
                {
                    Mark(why);
                    Errors.Text = "• " + why;
                }
                else
                {
                    Mark(null);
                }

                RefreshTabMarks(i);
                return;
            }

            Mark(null);
            if (!same && (missing || invalid || Math.Abs(v - value) > 1e-9))
            {
                missing = invalid = false;
                value = v;
                Edit(i, x => CamJobInfo.SetFieldState(apply(x, v), label, false, false), rebuild);
            }

            RefreshTabMarks(i);
        }

        PropsPanel.Children.Add(Row(caption ?? label, field, unit, out TextBlock side));
        Track(label, Now, SideMark(box, side, unit));
        WatchTyping(box, () => (box.Text ?? "").Trim() != shown, Commit);
    }

    /// <summary>Valor que a operação copia do armário: mostrado, não digitado.</summary>
    /// <param name="id">O que diz se a ferramenta mudou, quando o texto mostrado não basta (o F e a forma).</param>
    private void FromCabinet(string label, string value, string? id = null)
    {
        var box = new TextBox { Text = value, IsReadOnly = true, Watermark = "vem do armário", MinHeight = 26, Opacity = 0.75 };
        PropsPanel.Children.Add(Row(label, box, "", out TextBlock side));
        Action<string?> mark = SideMark(box, side, "");
        Track(label, () => id ?? value, before => mark(before is null ? null : id is null ? before : _draft?.From.Tool.Name ?? ""));
    }

    private void Text(int i, string label, string value, string hint, Func<CamOperationSpec, string, CamOperationSpec> apply)
    {
        var box = new TextBox { Text = value, Watermark = hint, MinHeight = 26 };
        void Commit()
        {
            string v = box.Text ?? "";
            if (v != value)
            {
                value = v;
                Edit(i, x => apply(x, v));
            }
        }

        PropsPanel.Children.Add(Row(label, box, "", out TextBlock side));
        Track(label, () => (box.Text ?? "").Trim(), SideMark(box, side, ""));
        WatchTyping(box, () => (box.Text ?? "") != value, Commit);
    }

    /// <summary>CAM-DESBASTE-ENTRADAS-01: a entrada do desbaste 3D e só os campos que ela usa. Nasce sem escolha.</summary>
    private void RoughEntryFields(int i, CamOperationSpec s, Surface3DParams sf)
    {
        RoughEntryKind[] kinds = [RoughEntryKind.Ramp, RoughEntryKind.Helix, RoughEntryKind.Plunge];
        string[] names = ["Rampa", "Hélice", "A prumo"];
        var combo = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, PlaceholderText = "Escolha a entrada…", ItemsSource = names };
        bool missing = s.MissingFields.Contains(CamJobInfo.RoughEntryField) || sf.Entry is null;
        combo.SelectedIndex = missing ? -1 : Array.IndexOf(kinds, sf.Entry!.Value);
        combo.SelectionChanged += (_, _) =>
        {
            if (combo.SelectedIndex >= 0)
            {
                RoughEntryKind kind = kinds[combo.SelectedIndex];
                Edit(i, x => CamSurface3D.WithEntry(x, kind), rebuild: true);
            }
        };
        (Grid field, Action<string?> mark) = CamShell.DashedField(combo);
        mark(missing ? "Falta Entrada: escolha como a fresa desce no material." : null);
        var caption = new TextBlock { Text = CamJobInfo.RoughEntryField, TextWrapping = Avalonia.Media.TextWrapping.Wrap, FontSize = 12 };
        var stack = new StackPanel { Spacing = 2 };
        stack.Children.Add(caption);
        stack.Children.Add(field);
        PropsPanel.Children.Add(stack);
        TrackCombo(CamJobInfo.RoughEntryField, combo, n => names[n], caption);
        if (_opTabs is not null)
        {
            _fieldLists[CamJobInfo.RoughEntryField] = (_curTab, combo);
        }

        if (missing)
        {
            return;
        }

        if (sf.Entry == RoughEntryKind.Helix)
        {
            Num(i, CamJobInfo.HelixDiameterField, "mm", sf.HelixDiameter, (x, v) => x with { Surface3D = x.Surface3D! with { HelixDiameter = v } },
                check: v => v <= s.Tool.Diameter ? "O Ø da hélice precisa ser maior que o diâmetro da ferramenta." : null, caption: "Diâmetro da hélice");
        }

        if (sf.Entry is RoughEntryKind.Ramp or RoughEntryKind.Helix)
        {
            Num(i, CamJobInfo.RampAngleField, "°", sf.LoopRampAngle, (x, v) => x with { Surface3D = x.Surface3D! with { LoopRampAngle = v } },
                check: v => v is <= 0 or >= 90 ? "O ângulo da rampa precisa ser maior que zero e menor que 90°." : null);
        }

        string along = sf.ContourLoops ? "volta" : "linha";
        PropsPanel.Children.Add(new TextBlock
        {
            Text = sf.Entry switch
            {
                RoughEntryKind.Helix => $"Onde a hélice não couber, entra em rampa na {along}, com o mesmo ângulo. Com lado aberto, entra por fora do bruto.",
                RoughEntryKind.Ramp => $"Desce em rampa ao longo da {along}. Com lado aberto, entra por fora do bruto.",
                _ => "Desce reto no material: a fresa precisa cortar no centro.",
            },
            Opacity = 0.65, FontSize = 11, TextWrapping = Avalonia.Media.TextWrapping.Wrap,
        });
    }

    /// <summary>CAM-DESBASTE-ENTRADAS-01: campo opcional; vazio = avisa toda descida a prumo no material.</summary>
    private void PlungeLimitField(int i, Surface3DParams sf)
    {
        const string label = CamSurface3D.PlungeLimitName;
        double value = sf.PlungeLimit;
        var box = new TextBox { Text = value > 0 ? Fmt(value) : "", MinHeight = 26, Watermark = "avisa" };
        (Grid field, Action<string?> mark) = CamShell.DashedField(box);
        void Commit()
        {
            string typed = (box.Text ?? "").Trim();
            double v = typed.Length == 0 ? 0 : ParseNum(typed);
            string? why = typed.Length > 0 && !(v > 0) ? $"{label}: digite um valor maior que zero, ou deixe vazio. Até lá, avisa sempre." : null;
            mark(why);
            if (why is not null)
            {
                Errors.Text = "• " + why;
                v = 0;
            }

            if (Math.Abs(v - value) > 1e-9)
            {
                value = v;
                Edit(i, x => x with { Surface3D = x.Surface3D! with { PlungeLimit = v } });
            }
        }

        PropsPanel.Children.Add(Row(label, field, "mm", out TextBlock side));
        Track(label, () => value > 0 ? Fmt(value) : "", SideMark(box, side, "mm"));
        WatchTyping(box, () => (box.Text ?? "").Trim() != (value > 0 ? Fmt(value) : ""), Commit);
        PropsPanel.Children.Add(new TextBlock { Text = "Até esse valor, descer a prumo no material não pede conferência. Vazio: avisa sempre.", Opacity = 0.65, FontSize = 11, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
    }

    private void Pick(int i, string label, string[] options, int selected, Func<CamOperationSpec, int, CamOperationSpec> apply, bool rebuild = false)
    {
        var combo = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
        foreach (string o in options)
        {
            // OPS-A-02 C2: o texto quebra de linha em vez de ser cortado
            combo.Items.Add(new ComboBoxItem { Content = new TextBlock { Text = o, TextWrapping = Avalonia.Media.TextWrapping.Wrap } });
        }

        combo.SelectedIndex = Math.Clamp(selected, 0, options.Length - 1);
        int current = combo.SelectedIndex;
        combo.SelectionChanged += (_, _) =>
        {
            if (combo.SelectedIndex >= 0 && combo.SelectedIndex != current)
            {
                current = combo.SelectedIndex;
                Edit(i, x => apply(x, current), rebuild);
            }
        };
        // rótulo em cima e a lista na largura toda do painel (antes ficava numa coluna estreita e cortava o texto)
        var stack = new StackPanel { Spacing = 2 };
        var caption = new TextBlock { Text = label, TextWrapping = Avalonia.Media.TextWrapping.Wrap, FontSize = 12 };
        stack.Children.Add(caption);
        stack.Children.Add(combo);
        PropsPanel.Children.Add(stack);
        TrackCombo(label, combo, n => options[n], caption);
    }

    private void Check(int i, string label, bool value, Func<CamOperationSpec, bool, CamOperationSpec> apply, bool rebuild = false)
    {
        var box = new CheckBox { Content = label, IsChecked = value, FontSize = 12 };
        box.IsCheckedChanged += (_, _) =>
        {
            bool now = box.IsChecked == true;
            if (now != value)
            {
                value = now;
                Edit(i, x => apply(x, now), rebuild);
            }
        };
        PropsPanel.Children.Add(box);
        Track(label, () => box.IsChecked == true ? "ligado" : "desligado", before =>
        {
            box.Content = before is null ? label : $"{label} · {Was(before)}";
            box.Foreground = before is null ? CamColors.TextBrush : CamColors.PendingBrush;
        });
    }

    // ---------------------------------------------------------------- peça (forma sem DXF)

    private readonly Dictionary<string, string> _shapeText = [];

    /// <summary>
    /// Desenhar forma sem DXF (migrado da aba Fresa antiga): retângulo e círculo, com os mesmos campos e valores iniciais de lá.
    /// Cada forma entra no fim da lista de contornos, então as operações que já apontam para contornos não mudam.
    /// </summary>
    private void PartProps()
    {
        PropsPanel.Children.Add(new TextBlock { Text = "Peça", FontSize = 18, FontWeight = Avalonia.Media.FontWeight.Bold });
        PropsPanel.Children.Add(new TextBlock
        {
            Text = _job.Contours.Count == 0
                ? "Sem desenho. Abra um DXF ou desenhe uma forma abaixo."
                : $"{_job.Contours.Count} contorno(s). A forma desenhada entra no fim da lista.",
            Opacity = 0.75, FontSize = 12, TextWrapping = Avalonia.Media.TextWrapping.Wrap,
        });
        var error = new ContentControl();

        // os campos guardam o último valor digitado (como na aba antiga), mesmo depois de refazer o painel
        var fields = new List<(string Label, TextBox Box)>();
        TextBox Field(string label, double value)
        {
            var b = new TextBox { Text = _shapeText.GetValueOrDefault(label, Fmt(value)), MinHeight = 26 };
            fields.Add((label, b));
            PropsPanel.Children.Add(Row(label, b, "mm"));
            return b;
        }

        // o bloco por sobra segue o desenho: guarda o bruto de antes para avisar se ele mudou
        StockSolid? stockBefore = CamJobStock.Check(_job).Solid;

        // o Desfazer cobre só operações: a forma fica (como na aba antiga, que também não desfazia)
        void Added()
        {
            foreach ((string label, TextBox box) in fields)
            {
                _shapeText[label] = box.Text ?? "";
            }

            Refresh(keep: true);
            if (CamJobStock.RecalculatedNotice(_job, stockBefore) is { } recalculated)
            {
                Errors.Text = "• " + recalculated;
            }
        }

        PropsPanel.Children.Add(new TextBlock { Text = "Retângulo", FontWeight = Avalonia.Media.FontWeight.Bold, Margin = new Avalonia.Thickness(0, 8, 0, 0) });
        TextBox rx = Field("Canto X", 0), ry = Field("Canto Y", 0), rw = Field("Largura", 60), rh = Field("Altura", 40);
        var addRect = new Button { Content = "Adicionar retângulo", Padding = new Avalonia.Thickness(10, 5) };
        addRect.Click += (_, _) =>
        {
            double x = ParseNum(rx.Text), y = ParseNum(ry.Text), w = ParseNum(rw.Text), h = ParseNum(rh.Text);
            if (CamJobInfo.RectangleError(x, y, w, h) is { } bad)
            {
                error.Content = UiKit.StatusNote("✕ inválido: " + bad, "bad");
                return;
            }

            _job.Contours.Add(Contour.Rectangle(x, y, w, h));
            Added();
        };
        PropsPanel.Children.Add(addRect);

        PropsPanel.Children.Add(new TextBlock { Text = "Círculo", FontWeight = Avalonia.Media.FontWeight.Bold, Margin = new Avalonia.Thickness(0, 8, 0, 0) });
        TextBox cx = Field("Centro X", 30), cy = Field("Centro Y", 20), cd = Field("Diâmetro", 20);
        var addCircle = new Button { Content = "Adicionar círculo", Padding = new Avalonia.Thickness(10, 5) };
        addCircle.Click += (_, _) =>
        {
            double x = ParseNum(cx.Text), y = ParseNum(cy.Text), d = ParseNum(cd.Text);
            if (CamJobInfo.CircleError(x, y, d) is { } bad)
            {
                error.Content = UiKit.StatusNote("✕ inválido: " + bad, "bad");
                return;
            }

            _job.Contours.Add(Contour.Circle(new Point2(x, y), d / 2));
            Added();
        };
        PropsPanel.Children.Add(addCircle);
        PropsPanel.Children.Add(error);
    }

    // ---------------------------------------------------------------- fixação

    /// <summary>Campo do tipo de fixação aberto nas propriedades (a barra leva o foco até ele).</summary>
    private ComboBox? _fixtureKind;

    /// <summary>
    /// Editor da fixação (UX-01 rodada 3): tipo e descrição curta. É só registro do que o usuário informa; o app não confere
    /// fixação nem colisão. Fonte única: o Assist lê daqui.
    /// </summary>
    private void FixtureProps()
    {
        PropsPanel.Children.Add(new TextBlock { Text = ManyFixtures ? $"Fixação {CamFixtures.Index(_job) + 1}" : "Fixação", FontSize = 18, FontWeight = Avalonia.Media.FontWeight.Bold });
        FixtureHead();
        JobFixture? fx = _job.Fixture;
        PropsPanel.Children.Add(UiKit.StatusNote(
            fx is null
                ? "Fixação não definida. Escolha como a peça fica presa e clique em Definir fixação."
                : "Fixação informada por você e não verificada: o app não confere morsa, grampos, vácuo nem colisão.",
            fx is null ? "pending" : "neutral"));

        var kind = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, PlaceholderText = "Escolha o tipo…" };
        foreach ((_, string name) in JobFixture.Kinds)
        {
            kind.Items.Add(new ComboBoxItem { Content = name });
        }

        kind.SelectedIndex = fx is null ? -1 : JobFixture.Kinds.ToList().FindIndex(k => k.Code == fx.Kind);
        _fixtureKind = kind;
        // rótulo em cima e campo na largura toda: o nome do tipo e a descrição não cabem na coluna estreita dos números
        PropsPanel.Children.Add(new TextBlock { Text = "Tipo", FontSize = 12 });
        PropsPanel.Children.Add(kind);
        var description = new TextBox { Text = fx?.Description ?? "", Watermark = "ex.: morsa de 150 mm, mordente liso", MinHeight = 26, MaxLength = JobFixture.MaxDescription };
        PropsPanel.Children.Add(new TextBlock { Text = "Descrição", FontSize = 12 });
        PropsPanel.Children.Add(description);
        PropsPanel.Children.Add(new TextBlock
        {
            Text = "Opcional, até " + JobFixture.MaxDescription + " letras (obrigatória no tipo \"Outro\").",
            Opacity = 0.7, FontSize = 11, TextWrapping = Avalonia.Media.TextWrapping.Wrap,
        });

        var error = new ContentControl();
        var apply = new Button { Content = "Definir fixação", Padding = new Avalonia.Thickness(12, 5), FontWeight = Avalonia.Media.FontWeight.SemiBold };
        apply.Click += (_, _) =>
        {
            if (kind.SelectedIndex < 0)
            {
                error.Content = UiKit.StatusNote("✕ inválido: escolha o tipo de fixação.", "bad");
                return;
            }

            var chosen = new JobFixture(JobFixture.Kinds[kind.SelectedIndex].Code, (description.Text ?? "").Trim());
            if (chosen.Validate() is { } problem)
            {
                error.Content = UiKit.StatusNote("✕ inválido: " + problem + ".", "bad");
                return;
            }

            _job.Fixture = chosen;
            Refresh(keep: true);
        };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        row.Children.Add(apply);
        if (fx is not null)
        {
            var clear = new Button { Content = "Limpar", Padding = new Avalonia.Thickness(12, 5) };
            clear.Click += (_, _) =>
            {
                _job.Fixture = null;
                Refresh(keep: true);
            };
            row.Children.Add(clear);
        }

        PropsPanel.Children.Add(row);
        PropsPanel.Children.Add(error);
        ProgramFields();
    }

    /// <summary>Motivo do último número digitado que não valeu (texto, decimal, fora de 1 a 9999); some ao digitar um que vale.</summary>
    private string? _programTypedError;

    /// <summary>
    /// Programa nº e G5x da fixação 1 (UX-04g PR A): digitados, sem padrão. Vazio ou inválido: tracejado laranja com o motivo; o trabalho
    /// fica Incompleto e Gerar e Enviar travam (Salvar não). Siemens: o número não é usado (sai o nome do trabalho), só a frase.
    /// </summary>
    private void ProgramFields()
    {
        // selo "!" com o motivo enquanto faltar o número (Fanuc) ou o G5x; some quando os dois valem
        IReadOnlyList<string> problems = CamJobProgram.Problems(_job);
        if (problems.Count > 0)
        {
            var note = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Margin = new Avalonia.Thickness(0, 8, 0, 0) };
            note.Children.Add(CamShell.Badge("!", "pending"));
            note.Children.Add(new TextBlock
            {
                Text = "Incompleto: " + string.Join(" · ", problems) + ".", FontSize = 11, TextWrapping = Avalonia.Media.TextWrapping.Wrap,
                Foreground = UiKit.Status("pending").Fg, MaxWidth = 240, VerticalAlignment = VerticalAlignment.Center,
            });
            PropsPanel.Children.Add(note);
        }

        // número de arquivo antigo fora da faixa: gera como antes, só avisa (adendo de 08/11)
        foreach (string warning in CamJobProgram.Warnings(_job))
        {
            PropsPanel.Children.Add(UiKit.StatusNote("Aviso: " + warning, "pending"));
        }

        PropsPanel.Children.Add(new TextBlock { Text = CamJobProgram.ProgramNumberField, FontSize = 12, Margin = new Avalonia.Thickness(0, 8, 0, 0) });
        if (CamJobProgram.NeedsProgramNumber(_job.Dialect))
        {
            var number = new TextBox
            {
                Text = _job.ProgramNumber?.ToString(CultureInfo.InvariantCulture) ?? "", Watermark = "digite (1 a 9999)", MinHeight = 26, MaxLength = 8,
            };
            (Grid field, Action<string?> mark) = CamShell.DashedField(number);
            mark(_programTypedError ?? (_job.ProgramNumber is null ? "Falta este valor. Sem ele, Gerar e Enviar ficam travados." : null));
            string shown = number.Text;
            void Commit()
            {
                // sair do campo sem mexer não muda nada (o número de arquivo antigo fora da faixa continua valendo)
                if ((number.Text ?? "") == shown)
                {
                    return;
                }

                (int? value, string? why) = CamJobProgram.ParseProgramNumber(number.Text);
                if (value == _job.ProgramNumber && why == _programTypedError)
                {
                    return;
                }

                // inválido: o número antigo não vale (fica vazio), como nos campos das operações (CAM-12)
                _programTypedError = why;
                _job.ProgramNumber = value;
                Refresh(keep: true);
            }

            number.LostFocus += (_, _) => Commit();
            number.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    Commit();
                }
            };
            PropsPanel.Children.Add(field);
        }
        else
        {
            PropsPanel.Children.Add(new TextBlock { Text = CamJobProgram.SiemensUsesName + ".", Opacity = 0.7, FontSize = 11, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
        }

        PropsPanel.Children.Add(new TextBlock { Text = "Zero de peça (" + CamJobProgram.WorkOffsetField + ")", FontSize = 12, Margin = new Avalonia.Thickness(0, 6, 0, 0) });
        IReadOnlyList<int> offsets = CamJobProgram.WorkOffsets(_job.Dialect);
        var offset = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, PlaceholderText = "Escolha o G5x…" };
        foreach (int code in offsets)
        {
            offset.Items.Add(new ComboBoxItem { Content = "G" + code.ToString(CultureInfo.InvariantCulture) });
        }

        // valor do arquivo fora da lista (ex.: G58 com Siemens): aparece como item "do arquivo", escolhido e tracejado, até escolher outro
        int index = _job.WorkOffset is { } g ? offsets.ToList().IndexOf(g) : -1;
        if (_job.WorkOffset is { } fileOffset && index < 0)
        {
            offset.Items.Add(new ComboBoxItem { Content = "G" + fileOffset.ToString(CultureInfo.InvariantCulture) + " · do arquivo" });
            index = offsets.Count;
        }

        offset.SelectedIndex = index;
        (Grid offsetField, Action<string?> offsetMark) = CamShell.DashedField(offset);
        offsetMark(_job.WorkOffset is not { } chosen ? "Falta este valor. Sem ele, Gerar e Enviar ficam travados." : CamJobProgram.WorkOffsetError(chosen, _job.Dialect));
        offset.SelectionChanged += (_, _) =>
        {
            if (offset.SelectedIndex >= 0 && offset.SelectedIndex < offsets.Count && offsets[offset.SelectedIndex] != _job.WorkOffset)
            {
                _job.WorkOffset = offsets[offset.SelectedIndex];
                Refresh(keep: true);
            }
        };
        PropsPanel.Children.Add(offsetField);
    }

    // ---------------------------------------------------------------- banco de ferramentas (UX-04h B2)

    private ComboBox? _bankSelector;
    private bool _fillingBanks;

    /// <summary>Seletor do banco ativo no fim da faixa de operações. A escolha fica no App (config.json), nunca no trabalho.</summary>
    private void BuildBankSelector()
    {
        _bankSelector = new ComboBox { Width = 106, Height = CamShell.LineButtonHeight, MinHeight = 0, Padding = new Avalonia.Thickness(8, 0, 0, 0), PlaceholderText = "Sem banco", FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
        Avalonia.Automation.AutomationProperties.SetName(_bankSelector, "Banco ativo");
        _bankSelector.SelectionChanged += (_, _) =>
        {
            if (!_fillingBanks && _bankSelector.SelectedItem is ComboBoxItem { Tag: string id } && id != ActiveBank?.Id)
            {
                SetActiveBank?.Invoke(id);
                // não refazer a lista dentro do próprio evento de seleção (o Avalonia não aceita): só avisos e painel
                ShowWarnings();
                if (SelectedOp() is not null)
                {
                    BuildProps();
                }

                // CAM-ACHADOS-03: logo depois do evento, refaz o trabalho com o banco novo (bruto por operação, resto e programa),
                // como o "refazer" da barra; antes o resto ficava com a forma da ferramenta do banco anterior
                Avalonia.Threading.Dispatcher.UIThread.Post(() => Refresh(keep: true));
            }
        };
        _bankSelector.SelectionChanged += (_, _) => BankTip(); // o nome comprido não cabe na faixa: vai inteiro na dica
        BankSlot.Child = _bankSelector;
        FillBankSelector();
    }

    private void FillBankSelector()
    {
        if (_bankSelector is null)
        {
            return;
        }

        _fillingBanks = true;
        try
        {
            _bankSelector.Items.Clear();
            string? active = ActiveBank?.Id;
            foreach (ToolBank b in (BanksSource?.Invoke() ?? []).Where(b => b.Machine == ToolBankMachine.Mill).OrderBy(b => b.Name, StringComparer.CurrentCultureIgnoreCase))
            {
                var item = new ComboBoxItem { Content = b.Name, Tag = b.Id };
                _bankSelector.Items.Add(item);
                if (b.Id == active)
                {
                    _bankSelector.SelectedItem = item;
                }
            }
        }
        finally
        {
            _fillingBanks = false;
        }

        BankTip();
    }

    private void BankTip() => ToolTip.SetTip(_bankSelector!, $"Banco ativo: {(_bankSelector!.SelectedItem as ComboBoxItem)?.Content ?? "nenhum banco de fresa"}\n"
        + "Banco de onde a operação escolhe a ferramenta. Fica guardado no Casillas, não no arquivo do trabalho.");

    /// <summary>
    /// Escolher a ferramenta no banco ativo (preenche T, Ø e nome; rotação e avanços só se cadastrados), o que o banco diz dela, o aviso
    /// de T em conflito (só avisa) e "Adicionar ao banco" para a ferramenta digitada à mão.
    /// </summary>
    private void BankPicker(int i)
    {
        ToolBank? bank = ActiveBank;
        if (bank is null)
        {
            PropsPanel.Children.Add(UiKit.StatusNote("Nenhum banco de fresa. Crie um na aba Ferramentas para escolher a ferramenta daqui.", "pending"));
            return;
        }

        CamOperationSpec s = Shown(i);
        IReadOnlyList<BankToolChoice> choices = ToolBankPick.Choices(bank);
        if (choices.Count == 0)
        {
            PropsPanel.Children.Add(new TextBlock { Text = $"O banco \"{bank.Name}\" não tem ferramenta ativa.", Opacity = 0.7, FontSize = 11, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
        }
        else
        {
            var combo = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, PlaceholderText = "Escolher do armário…" };
            Avalonia.Automation.AutomationProperties.SetName(combo, "Escolher a ferramenta do armário");
            foreach (BankToolChoice c in choices)
            {
                combo.Items.Add(new ComboBoxItem { Content = c.Label });
            }

            combo.SelectionChanged += (_, _) =>
            {
                if (combo.SelectedIndex >= 0)
                {
                    BankTool t = choices[combo.SelectedIndex].Tool;
                    Edit(i, x => ToolBankPick.Apply(x, t, ToolBankPick.SuggestT(PanelJob(i), i, t.Number)), rebuild: true);
                }
            };
            PropsPanel.Children.Add(combo);
            _bankCombo = combo;
        }

        BankTool? inBank = ToolBankPick.Find(s.Tool, bank);
        if (inBank is not null && BankInfo(inBank) is { } info)
        {
            // tipo e medidas do armário: só leitura (o trabalho guarda F, T, Ø, nome, rotação e avanços)
            PropsPanel.Children.Add(new TextBlock { Text = $"F{inBank.Number} no armário: {info}", Opacity = 0.75, FontSize = 11, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
        }

        string? conflict = ToolBankPick.Conflict(s, bank);
        if (conflict is not null)
        {
            PropsPanel.Children.Add(UiKit.StatusNote(conflict, "pending"));
        }

        // BANCO-01: ferramenta do armário com Ø ou nome diferente: resolver com um clique (usar a do banco ou atualizar o banco)
        if (conflict is not null && inBank is not null)
        {
            var row = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Avalonia.Thickness(0, 4, 0, 0) };
            var useBank = new Button { Content = "Usar a do banco", Padding = new Avalonia.Thickness(10, 4), Margin = new Avalonia.Thickness(0, 0, 6, 4), FontSize = 12 };
            ToolTip.SetTip(useBank, "A operação passa a usar Ø, nome, rotação e avanços da ferramenta do armário (os que o banco tem). O T não muda.");
            useBank.Click += (_, _) => Edit(i, x => ToolBankPick.Apply(x, inBank,
                CamJobInfo.Unknown(x, CamJobInfo.ToolNumberField) ? ToolBankPick.SuggestT(PanelJob(i), i, inBank.Number) : x.Tool.Number), rebuild: true);
            var update = new Button { Content = "Atualizar o banco com esta", Padding = new Avalonia.Thickness(10, 4), Margin = new Avalonia.Thickness(0, 0, 0, 4), FontSize = 12 };
            ToolTip.SetTip(update, "O banco ativo passa a ter o Ø e o nome desta operação nesta ferramenta, marcada \"a conferir\". O resto do cadastro fica.");
            var message = new ContentControl();
            update.Click += (_, _) =>
            {
                if (ToolBankPick.UpdateBank(bank, _job.Operations[i]) is not { } changed)
                {
                    return;
                }

                if (SaveBank?.Invoke(changed) is { } error)
                {
                    message.Content = UiKit.StatusNote("✕ " + error, "bad");
                    return;
                }

                BuildProps();
            };
            row.Children.Add(useBank);
            if (s.Tool.F is not null)
            {
                row.Children.Add(update);
                _bankWrites.Add(update);
            }

            PropsPanel.Children.Add(row);
            PropsPanel.Children.Add(message);
        }
        else if (conflict is not null)
        {
            // ferramenta digitada à mão e fora do armário: adicionar
            AddToBankButton(i, bank);
        }
    }

    /// <summary>Tipo e medidas cadastrados ("Fresa de topo · 4 arestas · corte 22 mm"); só os informados. Null = nada além de T, Ø e nome.</summary>
    private static string? BankInfo(BankTool t)
    {
        var parts = new List<string>();
        if (ToolBankPick.TypeName(t.Type) is { } type)
        {
            parts.Add(type + (ToolBankPick.RegistryOnly(t) ? " (só cadastro)" : ""));
        }

        if (t.Flutes is { } z)
        {
            parts.Add($"{z} arestas");
        }

        if (t.CuttingLength is { } lc)
        {
            parts.Add($"corte {Fmt(lc)} mm");
        }

        if (t.OverallLength is { } lt)
        {
            parts.Add($"total {Fmt(lt)} mm");
        }

        if (t.CornerRadius is { } r)
        {
            parts.Add($"raio {Fmt(r)} mm");
        }

        if (t.TipAngle is { } a)
        {
            parts.Add($"ponta {Fmt(a)}°");
        }

        if (!t.Active)
        {
            parts.Add("inativa");
        }

        if (t.ToCheck)
        {
            parts.Add("a conferir");
        }

        return parts.Count == 0 ? null : string.Join(" · ", parts);
    }

    /// <summary>"Adicionar ao banco": cria no banco ativo com "a conferir". O número do armário (F) é o menor livre; a operação passa a ter esse F.</summary>
    private void AddToBankButton(int i, ToolBank bank)
    {
        var message = new ContentControl();
        var add = new Button { Content = "Adicionar ao banco ativo", Padding = new Avalonia.Thickness(10, 4), Margin = new Avalonia.Thickness(0, 4, 0, 0), FontSize = 12 };
        ToolTip.SetTip(add, "Cria a ferramenta digitada no banco ativo, marcada \"a conferir\". Campo vazio fica ausente no banco.");
        void Run(int? number)
        {
            CamOperationSpec s = _job.Operations[i];
            BankAddResult r = ToolBankPick.AddToBank(bank, s, number);
            if (r.Bank is null)
            {
                var panel = new StackPanel();
                panel.Children.Add(UiKit.StatusNote("✕ " + r.Error, "bad"));
                if (r.NextFree is { } free)
                {
                    var use = new Button { Content = $"Adicionar como F{free}", Padding = new Avalonia.Thickness(10, 4), Margin = new Avalonia.Thickness(0, 6, 0, 0), FontSize = 12 };
                    ToolTip.SetTip(use, $"Cria F{free} no banco \"{bank.Name}\" e a operação passa a usar essa ferramenta.");
                    use.Click += (_, _) => Run(free);
                    panel.Children.Add(use);
                }

                message.Content = panel;
                return;
            }

            if (SaveBank?.Invoke(r.Bank) is { } error)
            {
                message.Content = UiKit.StatusNote("✕ " + error, "bad");
                return;
            }

            int f = r.Tool!.Number;
            // a ferramenta já está no armário: a operação fica com ela na hora
            Edit(i, x => x with { Tool = x.Tool with { F = f } }, rebuild: true);
            ApplyDraft();
        }

        add.Click += (_, _) => Run(null);
        PropsPanel.Children.Add(add);
        _bankWrites.Add(add);
        PropsPanel.Children.Add(message);
    }
}
