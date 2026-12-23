using System.Globalization;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Threading;
using CncStudio.App.Settings;
using CncStudio.Core.Cam;
using CncStudio.Core.Setup;

namespace CncStudio.App.Modules;

/// <summary>Painel de propriedades da operação de torno selecionada: cada campo vira uma alteração do <see cref="LatheOperationSpec"/>.</summary>
public partial class LatheJobView
{
    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    private static string Fmt(double v) => v.ToString("0.###", Br);

    private static double ParseNum(string? text)
    {
        string t = (text ?? "").Trim().Replace(',', '.');
        return double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && double.IsFinite(v) ? v : double.NaN;
    }

    /// <summary>Onde os editores escrevem: o painel direito, ou um cartão da Preparação enquanto ele é montado.</summary>
    private StackPanel? _propsTarget;

    private StackPanel PropsPanel => _propsTarget ?? OpPanel;

    /// <summary>Monta os cartões da Preparação num alvo (o mesmo editor do painel), e volta ao painel no fim.</summary>
    private void Into(StackPanel target, Action build)
    {
        target.Children.Clear();
        _propsTarget = target;
        try
        {
            build();
        }
        finally
        {
            _propsTarget = null;
        }
    }

    /// <summary>
    /// Cartões da Preparação: Peça (o editor de perfil de antes, no XAML), Bruto (só leitura: o torno não tem bruto próprio),
    /// Fixação do torno (o editor de antes) e Zero (só texto, como na fresa). Sem campo novo.
    /// </summary>
    private void BuildPrep()
    {
        MachineCard(PrepMachine);
        PrepProfileTitle.Text = LatheJobInfo.ProfileTitle(_job.Profile) + ModelTitle();
        Into(PrepStock, StockProps);
        Into(PrepFixation, () =>
        {
            PropsPanel.Children.Add(new TextBlock { Text = "Fixação do torno", FontSize = 18, FontWeight = Avalonia.Media.FontWeight.Bold });
            BuildFixationProps();
            // TORNO-T1: Programa nº, G5x e refrigeração digitados, no cartão da fixação (como na fresa)
            ProgramFields();
        });
        Into(PrepOrigin, ZeroProps);
        SetupSketch.Show(_job.Stock, _job.Fixation, _job.ZeroFace);
    }

    /// <summary>Zero do trabalho (TORNO-T5): X0 no centro e o Z0 escolhido (desenho do perfil, face pronta ou face oposta).</summary>
    private void ZeroProps()
    {
        PropsPanel.Children.Add(new TextBlock { Text = "Zero do trabalho", FontSize = 18, FontWeight = Avalonia.Media.FontWeight.Bold });
        PropsPanel.Children.Add(new TextBlock { Text = LatheJobInfo.OriginTitle(_job), TextWrapping = Avalonia.Media.TextWrapping.Wrap, FontSize = 12 });
        var combo = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
        foreach (string k in LatheZero.ChoiceNames)
        {
            combo.Items.Add(new ComboBoxItem { Content = k });
        }

        combo.SelectedIndex = _job.ZeroFace is { } zf ? (int)zf + 1 : 0;
        combo.SelectionChanged += (_, _) =>
        {
            if (combo.SelectedIndex < 0)
            {
                return;
            }

            _job.ZeroFace = combo.SelectedIndex == 0 ? null : (LatheZeroFace)(combo.SelectedIndex - 1);
            Refresh(keep: true, props: true);
        };
        PropsPanel.Children.Add(Row("Z0", combo));
        PropsPanel.Children.Add(new TextBlock
        {
            Text = "Os Z digitados nas operações continuam no desenho do perfil; só o programa sai deslocado para o Z0 escolhido.",
            Opacity = 0.7, TextWrapping = Avalonia.Media.TextWrapping.Wrap, FontSize = 12,
        });
        if (LatheZero.Problems(_job).Count > 0)
        {
            PropsPanel.Children.Add(UiKit.StatusNote(LatheZero.NeedsProfile + ".", "bad"));
        }

        PropsPanel.Children.Add(UiKit.StatusNote("Origem " + CamJobInfo.OriginState().Text + ": confira na máquina.", "pending"));
    }

    // UI-PRO-P1b: abas do painel da operação (mesmo controle da fresa); a escolha vale ao trocar de operação
    private OpTabs? _opTabs;
    private string _opTab = "ferramenta";
    private string _curTab = "ferramenta";
    private readonly Dictionary<string, (string Tab, TextBox Box)> _fieldBoxes = [];

    private void BuildProps()
    {
        PropsPanel.Children.Clear();
        OpInfo.IsVisible = false;
        _opTabs = null;
        _fieldBoxes.Clear();
        if (_validarOpen)
        {
            ValidarProps();
            return;
        }

        PropsPanel.Children.Add(new TextBlock { Text = "Propriedades", FontSize = 18, FontWeight = Avalonia.Media.FontWeight.Bold });
        if (SelectedGroup() is { } groupId)
        {
            GroupProps(groupId);
            return;
        }

        if (SelectedOp() is not { } i || i >= _job.Operations.Count)
        {
            string hint = (Tree.SelectedItem as TreeViewItem)?.Tag is TreeTag { Kind: not "op" }
                ? "Peça, bruto, fixação e zero ficam na aba Preparação."
                : "Selecione uma operação na árvore para editar os dados, ou adicione uma pela faixa.";
            PropsPanel.Children.Add(new TextBlock { Text = hint, Opacity = 0.7, TextWrapping = Avalonia.Media.TextWrapping.Wrap, FontSize = 12 });
            return;
        }

        LatheOperationSpec s = _job.Operations[i];
        PropsPanel.Children.Add(new TextBlock { Text = LatheJobInfo.OpTitle(i, s), Opacity = 0.75, TextWrapping = Avalonia.Media.TextWrapping.Wrap, FontSize = 12 });
        Text(i, "Nome", s.Label, "padrão", (x, v) => x with { Label = v.Trim() });

        // TORNO-PERFIL-01: abas como a tela Torno-Operacao do quadro: Ferramenta (com o corte), Geometria (só no torneamento), Alturas e Passes
        List<(string, string)> tabs = [("ferramenta", "Ferramenta")];
        if (s.Kind == LatheOpKind.Turning)
        {
            tabs.Add(("geometria", "Geometria"));
        }

        tabs.Add(("alturas", "Alturas"));
        tabs.Add(("passes", "Passes"));
        tabs.Add(("vinculos", "Vínculos"));
        if (!tabs.Any(x => x.Item1 == _opTab))
        {
            _opTab = "ferramenta";
        }

        _opTabs = new OpTabs(tabs, _opTab, k => _opTab = k);
        PropsPanel.Children.Add(_opTabs.Root);
        void In(string key)
        {
            _curTab = key;
            _propsTarget = _opTabs.Panel(key);
        }

        In("ferramenta");
        BankPicker(i);
        if (ToolBankPick.LatheConflict(s, ActiveBank) is { } conflict)
        {
            PropsPanel.Children.Add(UiKit.StatusNote(conflict, "pending"));
        }

        if (ToolBankPick.FaceGrooveToolNote(s) is { } faceNote)
        {
            PropsPanel.Children.Add(UiKit.StatusNote(faceNote, "pending"));
        }

        Num(i, LatheJobInfo.ToolNumberField, "", s.Tool.Number, (x, v) => x with { Tool = x.Tool with { Number = (int)Math.Round(v) } }, caption: "T na torre");
        // TORNO-BANCO-01: o nome vem do banco (só leitura); o T é a posição na torre
        PropsPanel.Children.Add(Row("Nome da ferramenta", new TextBox { Text = s.Tool.Name, IsReadOnly = true, Watermark = "vem do banco", MinHeight = 26, Opacity = 0.75 }));
        // TORNO-FERR-01: o que veio do banco ao escolher, só para ler (é a cópia do trabalho: mudar o banco não muda; escolher de novo atualiza)
        PropsPanel.Children.Add(new TextBlock
        {
            Text = s.Tool.F is { } armario ? $"F{armario} no banco: " + ToolBankPick.LatheCopySummary(s.Tool) : "Escolha a ferramenta no banco: sem ela o programa não é gerado.",
            Opacity = s.Tool.HasBankData ? 0.9 : 0.6, FontSize = 11, TextWrapping = Avalonia.Media.TextWrapping.Wrap,
        });
        Section("Corte");
        // CAM-ROSCA-ROTACAO-01: na rosca (G97) só vale a "Rotação (fixa)", mais abaixo
        bool cutSpeed = s.Kind != LatheOpKind.Threading;
        if (cutSpeed)
        {
            Num(i, LatheJobInfo.SurfaceSpeedField, "m/min", s.Tool.SurfaceSpeed, (x, v) => x with { Tool = x.Tool with { SurfaceSpeed = v } });
        }

        Num(i, "Rotação máxima", "rpm", s.Tool.MaxRpm, (x, v) => x with { Tool = x.Tool with { MaxRpm = v } });
        if (cutSpeed)
        {
            Num(i, LatheJobInfo.FixedRpmField, "rpm", s.Tool.Rpm, (x, v) => x with { Tool = x.Tool with { Rpm = v } });
        }

        if (LatheJobInfo.SpindleWarning(LatheJobInfo.ProgramTool(s), MachineSource?.Invoke()?.MaxSpindleRpm) is { } spindle)
        {
            // só conferência: a rotação e o programa continuam os digitados
            PropsPanel.Children.Add(UiKit.StatusNote(spindle, "pending"));
        }

        switch (s.Kind)
        {
            case LatheOpKind.Turning when s.Turning is { } t:
                Num(i, "Avanço do desbaste", "mm/rot", t.RoughFeed, (x, v) => x with { Turning = x.Turning! with { RoughFeed = v } });
                Num(i, "Avanço do acabamento", "mm/rot", t.FinishFeed, (x, v) => x with { Turning = x.Turning! with { FinishFeed = v } });
                break;
            case LatheOpKind.Facing when s.Facing is { } f:
                Num(i, "Avanço", "mm/rot", f.Feed, (x, v) => x with { Facing = x.Facing! with { Feed = v } });
                break;
            case LatheOpKind.Drilling when s.Drill is { } d:
                Num(i, "Avanço", "mm/rot", d.Feed, (x, v) => x with { Drill = x.Drill! with { Feed = v } });
                break;
            case LatheOpKind.Threading when s.Thread is { } th:
                Num(i, "Rotação (fixa)", "rpm", th.Rpm, (x, v) => x with { Thread = x.Thread! with { Rpm = v } });
                break;
            case LatheOpKind.Grooving when s.Groove is { } g:
                Num(i, "Avanço", "mm/rot", g.Feed, (x, v) => x with { Groove = x.Groove! with { Feed = v } });
                break;
            case LatheOpKind.FaceGrooving when s.FaceGroove is { } fg:
                Num(i, "Avanço", "mm/rot", fg.Feed, (x, v) => x with { FaceGroove = x.FaceGroove! with { Feed = v } });
                Num(i, LatheJobInfo.ReducedFeedField, "mm/rot", fg.ReducedFeed, (x, v) => x with { FaceGroove = x.FaceGroove! with { ReducedFeed = v } });
                Num(i, LatheJobInfo.ReducedFromField, "mm", fg.ReducedFromDiameter, (x, v) => x with { FaceGroove = x.FaceGroove! with { ReducedFromDiameter = v } });
                break;
            case LatheOpKind.Parting when s.Parting is { } pt:
                Num(i, "Avanço", "mm/rot", pt.Feed, (x, v) => x with { Parting = x.Parting! with { Feed = v } });
                Num(i, LatheJobInfo.ReducedFeedField, "mm/rot", pt.ReducedFeed, (x, v) => x with { Parting = x.Parting! with { ReducedFeed = v } });
                Num(i, LatheJobInfo.ReducedFromField, "mm", pt.ReducedFromDiameter, (x, v) => x with { Parting = x.Parting! with { ReducedFromDiameter = v } });
                break;
        }

        if (s.Kind == LatheOpKind.Turning && s.Turning is { } geo)
        {
            In("geometria");
            GeometryTab(i, s, geo);
        }

        In("alturas");
        Num(i, "Z seguro", "mm", s.SafeZ, (x, v) => x with { SafeZ = v });
        Num(i, "Ø seguro (troca)", "mm", s.SafeDiameter, (x, v) => x with { SafeDiameter = v });
        Num(i, "Folga de aproximação", "mm", s.Clearance, (x, v) => x with { Clearance = v });

        In("passes");
        switch (s.Kind)
        {
            case LatheOpKind.Turning when s.Turning is { } t:
                CompensationSection(i, s, t);
                Section(s.IsInternal ? "Torneamento interno" : "Torneamento externo");
                Num(i, s.IsInternal ? "Ø do pré-furo" : "Ø do bruto", "mm", t.StockDiameter, (x, v) => x with { Turning = x.Turning! with { StockDiameter = v } });
                Check(i, "Desbaste", t.Rough, (x, b) => x with { Turning = x.Turning! with { Rough = b } });
                Check(i, "Acabamento", t.Finish, (x, b) => x with { Turning = x.Turning! with { Finish = b } });
                Num(i, "Profundidade de corte (raio)", "mm", t.DepthOfCut, (x, v) => x with { Turning = x.Turning! with { DepthOfCut = v } });
                Num(i, "Recuo", "mm", t.Retract, (x, v) => x with { Turning = x.Turning! with { Retract = v } });
                Num(i, "Sobremetal radial", "mm", t.AllowanceR, (x, v) => x with { Turning = x.Turning! with { AllowanceR = v } });
                Num(i, "Sobremetal em Z", "mm", t.AllowanceZ, (x, v) => x with { Turning = x.Turning! with { AllowanceZ = v } });
                break;
            case LatheOpKind.Facing when s.Facing is { } f:
                Section("Faceamento");
                Num(i, "Ø do bruto", "mm", f.StockDiameter, (x, v) => x with { Facing = x.Facing! with { StockDiameter = v } });
                Num(i, "Ø interno (0 = até o centro)", "mm", f.InnerDiameter, (x, v) => x with { Facing = x.Facing! with { InnerDiameter = v } });
                Num(i, "Z da face do bruto", "mm", f.StockFaceZ, (x, v) => x with { Facing = x.Facing! with { StockFaceZ = v } });
                Num(i, "Z da face pronta", "mm", f.FinalFaceZ, (x, v) => x with { Facing = x.Facing! with { FinalFaceZ = v } });
                Num(i, "Passe em Z", "mm", f.DepthOfCut, (x, v) => x with { Facing = x.Facing! with { DepthOfCut = v } });
                break;
            case LatheOpKind.Drilling when s.Drill is { } d:
                Section("Furação axial");
                Num(i, "Z da face", "mm", d.TopZ, (x, v) => x with { Drill = x.Drill! with { TopZ = v } });
                Num(i, "Z do fundo", "mm", d.BottomZ, (x, v) => x with { Drill = x.Drill! with { BottomZ = v } });
                Num(i, "Bicada", "mm", d.Peck, (x, v) => x with { Drill = x.Drill! with { Peck = v } });
                break;
            case LatheOpKind.Threading when s.Thread is { } th:
                Section(s.IsInternal ? "Rosca interna" : "Rosca externa");
                Num(i, s.IsInternal ? "Ø nominal (raiz)" : "Ø nominal (crista)", "mm", th.MajorDiameter, (x, v) => x with { Thread = x.Thread! with { MajorDiameter = v } });
                Num(i, "Passo", "mm", th.Pitch, (x, v) => x with { Thread = x.Thread! with { Pitch = v } });
                Num(i, "Z do início", "mm", th.StartZ, (x, v) => x with { Thread = x.Thread! with { StartZ = v } });
                Num(i, "Z do fim", "mm", th.EndZ, (x, v) => x with { Thread = x.Thread! with { EndZ = v } });
                Num(i, "Altura do filete (0 = ISO)", "mm", th.Height, (x, v) => x with { Thread = x.Thread! with { Height = v } });
                Num(i, "Passes de acabamento", "", th.FinishPasses, (x, v) => x with { Thread = x.Thread! with { FinishPasses = (int)Math.Round(v) } });
                Num(i, "Sobremetal de acabamento", "mm", th.Allowance, (x, v) => x with { Thread = x.Thread! with { Allowance = v } });
                break;
            case LatheOpKind.Grooving when s.Groove is { } g:
                Section(s.IsInternal ? "Canal interno" : "Canal externo");
                Num(i, s.IsInternal ? "Ø do furo" : "Ø da superfície", "mm", g.SurfaceDiameter, (x, v) => x with { Groove = x.Groove! with { SurfaceDiameter = v } });
                Num(i, "Ø do fundo do canal", "mm", g.BottomDiameter, (x, v) => x with { Groove = x.Groove! with { BottomDiameter = v } });
                Num(i, "Z da parede de cima", "mm", g.ZStart, (x, v) => x with { Groove = x.Groove! with { ZStart = v } });
                Num(i, "Largura do canal", "mm", g.Width, (x, v) => x with { Groove = x.Groove! with { Width = v } });
                Num(i, "Largura da ferramenta", "mm", g.ToolWidth, (x, v) => x with { Groove = x.Groove! with { ToolWidth = v } });
                Num(i, "Mergulho por passe", "mm", g.Peck, (x, v) => x with { Groove = x.Groove! with { Peck = v } });
                Num(i, "Sobremetal de acabamento (0 = sem)", "mm", g.Finish ? g.Allowance : 0, (x, v) => x with { Groove = x.Groove! with { Allowance = v, Finish = v > 0 } });
                break;
            case LatheOpKind.FaceGrooving when s.FaceGroove is { } fg:
                Section("Canal de face");
                PropsPanel.Children.Add(UiKit.StatusNote(LatheFaceGrooving.Warning, "pending"));
                Num(i, LatheJobInfo.FaceOuterField, "mm", fg.OuterDiameter, (x, v) => x with { FaceGroove = x.FaceGroove! with { OuterDiameter = v } });
                Num(i, LatheJobInfo.FaceInnerField, "mm", fg.InnerDiameter, (x, v) => x with { FaceGroove = x.FaceGroove! with { InnerDiameter = v } });
                Num(i, "Z da face", "mm", fg.FaceZ, (x, v) => x with { FaceGroove = x.FaceGroove! with { FaceZ = v } });
                Num(i, "Z do fundo", "mm", fg.BottomZ, (x, v) => x with { FaceGroove = x.FaceGroove! with { BottomZ = v } });
                Num(i, LatheJobInfo.ToolWidthField, "mm", fg.ToolWidth, (x, v) => x with { FaceGroove = x.FaceGroove! with { ToolWidth = v } });
                Num(i, "Mergulho por passe", "mm", fg.Peck, (x, v) => x with { FaceGroove = x.FaceGroove! with { Peck = v } });
                Num(i, "Recuo (quebra-cavaco)", "mm", fg.Retract, (x, v) => x with { FaceGroove = x.FaceGroove! with { Retract = v } });
                Num(i, "Sobremetal de acabamento (0 = sem)", "mm", fg.Allowance, (x, v) => x with { FaceGroove = x.FaceGroove! with { Allowance = v } });
                Section("Bedame de face (faixa de Ø)");
                Num(i, LatheJobInfo.FaceToolMinField, "mm", fg.ToolMinDiameter, (x, v) => x with { FaceGroove = x.FaceGroove! with { ToolMinDiameter = v } });
                Num(i, LatheJobInfo.FaceToolMaxField, "mm", fg.ToolMaxDiameter, (x, v) => x with { FaceGroove = x.FaceGroove! with { ToolMaxDiameter = v } });
                break;
            case LatheOpKind.Parting when s.Parting is { } pt:
                Section("Sangramento");
                PropsPanel.Children.Add(UiKit.StatusNote(LatheParting.Warning, "pending"));
                if (pt.FinalDiameter == 0 && !s.MissingFields.Contains(LatheJobInfo.PartingFinalField))
                {
                    // aviso fixo de peça solta: o app não verifica fixação nem a queda
                    PropsPanel.Children.Add(UiKit.StatusNote(LatheParting.LoosePartWarning, "bad"));
                }

                PropsPanel.Children.Add(UiKit.StatusNote(LatheParting.LastOperation, "pending"));
                Num(i, "Z do corte", "mm", pt.CutZ, (x, v) => x with { Parting = x.Parting! with { CutZ = v } });
                Num(i, "Ø de início", "mm", pt.StartDiameter, (x, v) => x with { Parting = x.Parting! with { StartDiameter = v } });
                Num(i, LatheJobInfo.PartingFinalField, "mm", pt.FinalDiameter, (x, v) => x with { Parting = x.Parting! with { FinalDiameter = v } }, rebuild: true);
                Num(i, LatheJobInfo.ToolWidthField, "mm", pt.ToolWidth, (x, v) => x with { Parting = x.Parting! with { ToolWidth = v } });
                Num(i, "Mergulho por passe", "mm", pt.Peck, (x, v) => x with { Parting = x.Parting! with { Peck = v } });
                Num(i, "Recuo (quebra-cavaco)", "mm", pt.Retract, (x, v) => x with { Parting = x.Parting! with { Retract = v } });
                break;
        }

        In("vinculos");
        LinksTab(i, s);

        _propsTarget = null;
        RefreshTabMarks(i);
    }

    private static readonly string[] TabOrder = ["ferramenta", "geometria", "alturas", "passes", "vinculos"];

    /// <summary>Marca a aba que tem campo vazio da operação (o motivo vai na dica da aba).</summary>
    private void RefreshTabMarks(int i)
    {
        if (_opTabs is null || i >= _job.Operations.Count)
        {
            return;
        }

        LatheOperationSpec spec = _job.Operations[i];
        foreach (string tab in TabOrder)
        {
            List<string> missing = [.. _fieldBoxes.Where(f => f.Value.Tab == tab && spec.MissingFields.Contains(f.Key)).Select(f => f.Key)];
            _opTabs.Mark(tab, missing.Count == 0 ? null : "falta: " + string.Join(", ", missing));
        }
    }

    /// <summary>"Ir ao campo": abre a aba do primeiro campo vazio da operação (na ordem das abas) e põe o cursor nele.</summary>
    private void FocusMissingField(int op)
    {
        if (_opTabs is null || op >= _job.Operations.Count)
        {
            return;
        }

        LatheOperationSpec spec = _job.Operations[op];
        KeyValuePair<string, (string Tab, TextBox Box)> hit = _fieldBoxes
            .Where(f => spec.MissingFields.Contains(f.Key))
            .OrderBy(f => Array.IndexOf(TabOrder, f.Value.Tab))
            .FirstOrDefault();
        if (hit.Value.Box is not null)
        {
            FocusField(hit.Value.Tab, hit.Value.Box);
        }
    }

    /// <summary>Abre a aba do campo e põe o cursor nele depois que a tela terminar de montar.</summary>
    private void FocusField(string tab, TextBox box)
    {
        _opTabs?.Select(tab);
        Dispatcher.UIThread.Post(() =>
        {
            box.BringIntoView();
            box.Focus(NavigationMethod.Tab);
        });
    }

    /// <summary>Fixação: tipo e medidas opcionais. Só informativa; o aviso "não verificada" fica sempre visível.</summary>
    private void BuildFixationProps()
    {
        PropsPanel.Children.Add(UiKit.StatusNote("Fixação não verificada: o app não confere se a peça está presa nem colisão com a placa. Primeira execução sempre no ar.", "pending"));
        LatheFixation? f = _job.Fixation;
        string[] kinds = ["Não informada", .. LatheFixation.KindNames];
        var combo = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
        foreach (string k in kinds)
        {
            combo.Items.Add(new ComboBoxItem { Content = k });
        }

        combo.SelectedIndex = f is null ? 0 : (int)f.Kind + 1;
        combo.SelectionChanged += (_, _) =>
        {
            if (combo.SelectedIndex < 0)
            {
                return;
            }

            // trocar o tipo guarda as medidas já digitadas; "Não informada" apaga a fixação
            LatheFixation? now = combo.SelectedIndex == 0 ? null : (_job.Fixation ?? new LatheFixation(LatheFixationKind.Jaws)) with { Kind = (LatheFixationKind)(combo.SelectedIndex - 1) };
            // DESK-01: "Entre pontas (castanhas + contraponto)" já marca o contraponto (dá para desmarcar)
            if (now is { Kind: LatheFixationKind.Center } && _job.Fixation?.Kind != LatheFixationKind.Center)
            {
                now = now with { Tailstock = true };
            }
            SetFixation(now, rebuild: true);
        };
        PropsPanel.Children.Add(Row("Tipo", combo));
        if (f is null)
        {
            return;
        }

        FixNum("Ø de fixação", f.GripDiameter, (x, v) => x with { GripDiameter = v });
        FixNum("Comprimento preso", f.GripLength, (x, v) => x with { GripLength = v });
        FixNum("Balanço livre", f.StickOut, (x, v) => x with { StickOut = v });
        // TORNO-PERFIL-02: frente da castanha (Z no desenho do perfil) e folga mínima até os cortes; vazias = não conferidas
        FixNum("Frente da castanha", f.ChuckFrontZ, (x, v) => x with { ChuckFrontZ = v }, double.IsFinite, "Z mm");
        FixNum("Folga mínima", f.MinClearance, (x, v) => x with { MinClearance = v }, y => y >= 0);
        // TORNO-T4: apoios informativos
        FixCheck("Contraponto", f.Tailstock, (x, v) => x with { Tailstock = v });
        FixCheck("Luneta", f.SteadyRest, (x, v) => x with { SteadyRest = v });
        if (f.Validate() is { } error)
        {
            PropsPanel.Children.Add(UiKit.StatusNote(error, "bad"));
        }
    }

    /// <summary>Apoio da fixação (contraponto ou luneta): marcado ou não. Só informativo.</summary>
    private void FixCheck(string label, bool value, Func<LatheFixation, bool, LatheFixation> apply)
    {
        var box = new CheckBox { Content = label, IsChecked = value };
        box.IsCheckedChanged += (_, _) =>
        {
            if (_job.Fixation is { } f)
            {
                SetFixation(apply(f, box.IsChecked == true), rebuild: false);
            }
        };
        PropsPanel.Children.Add(box);
    }

    /// <summary>Medida opcional da fixação: vazio = não informada.</summary>
    private void FixNum(string label, double? value, Func<LatheFixation, double?, LatheFixation> apply, Func<double, bool>? valid = null, string unit = "mm")
    {
        var box = new TextBox { Text = value is { } v0 ? Fmt(v0) : "", Watermark = "não informado", MinHeight = 26 };
        void Commit()
        {
            double? v = null;
            if (!string.IsNullOrWhiteSpace(box.Text))
            {
                double parsed = ParseNum(box.Text);
                if (double.IsNaN(parsed))
                {
                    box.Foreground = Avalonia.Media.Brushes.IndianRed;
                    Errors.Text = $"• Valor inválido em \"{label}\".";
                    return;
                }

                v = parsed;
            }

            box.ClearValue(TemplatedControl.ForegroundProperty);
            if (v != value && _job.Fixation is { } f)
            {
                value = v;
                LatheFixation next = apply(f, v);
                // sem refazer o painel (o foco segue para o próximo campo); medida inválida fica em vermelho aqui e na árvore
                if (v is { } x && !(valid ?? (y => y > 0))(x))
                {
                    box.Foreground = Avalonia.Media.Brushes.IndianRed;
                }

                SetFixation(next, rebuild: false);
            }
        }

        box.LostFocus += (_, _) => Commit();
        box.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                Commit();
            }
        };
        PropsPanel.Children.Add(Row(label, box, unit));
    }

    private void SetFixation(LatheFixation? f, bool rebuild)
    {
        _job.Fixation = f;
        Refresh(keep: true, props: rebuild);
    }

    // ---------------------------------------------------------------- campos

    private void Section(string title) => CamShell.AddSection(PropsPanel, title);

    /// <summary>
    /// TORNO-TNR-01: compensação do raio da ponta como na tela Torno-Passes-Sequencia do quadro: três botões lado a lado (o escolhido em
    /// laranja) e a linha de ajuda. Atualiza também a linha Info sob o desenho (tela Torno-Operacao).
    /// </summary>
    private void CompensationSection(int i, LatheOperationSpec s, TurningParams t)
    {
        Section("Compensação do raio da ponta");
        var seg = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), Margin = new Avalonia.Thickness(0, 2, 0, 0) };
        NoseCompensation[] modes = [NoseCompensation.Computer, NoseCompensation.Controller, NoseCompensation.None];
        for (int k = 0; k < modes.Length; k++)
        {
            NoseCompensation mode = modes[k];
            bool on = t.Compensation == mode;
            var b = new Button
            {
                Content = NoseCompensations.Label(mode), FontSize = 11, Padding = new Avalonia.Thickness(1, 5), MinWidth = 0,
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center,
                Background = Avalonia.Media.Brush.Parse(on ? "#3A2A18" : "#23262C"),
                BorderBrush = Avalonia.Media.Brush.Parse(on ? "#F08A24" : "#3A3F47"), BorderThickness = new Avalonia.Thickness(1),
                Foreground = Avalonia.Media.Brush.Parse(on ? "#FFFFFF" : "#C3C8CE"),
                CornerRadius = new Avalonia.CornerRadius(k == 0 ? 4 : 0, k == modes.Length - 1 ? 4 : 0, k == modes.Length - 1 ? 4 : 0, k == 0 ? 4 : 0),
            };
            Avalonia.Automation.AutomationProperties.SetName(b, "Compensação do raio: " + NoseCompensations.Label(mode));
            b.Click += (_, _) => Edit(i, x => x with { Turning = x.Turning! with { Compensation = mode } }, rebuild: true);
            Grid.SetColumn(b, k);
            seg.Children.Add(b);
        }

        PropsPanel.Children.Add(seg);
        PropsPanel.Children.Add(new TextBlock
        {
            Text = "No comando: G41/G42 só no acabamento, com o raio no corretor. Nenhuma: aviso amarelo.",
            FontSize = 11, Opacity = 0.65, TextWrapping = Avalonia.Media.TextWrapping.Wrap,
        });

        OpInfoText.Text = "Info: " + InfoText(_job, s, t) + ".";
        OpInfoText.Foreground = Avalonia.Media.Brush.Parse(t.Compensation == NoseCompensation.None
            || (t.Compensation == NoseCompensation.Computer && (s.Tool.NoseRadius is null || s.Tool.Reference is null)) ? "#E8B33A" : "#C3C8CE");
        OpInfo.IsVisible = true;
    }

    private static Grid Row(string label, Control field, string unit = "")
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("130,*,52"), ColumnSpacing = 6 };
        g.Children.Add(new TextBlock { Text = label, TextWrapping = Avalonia.Media.TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, FontSize = 12 });
        Grid.SetColumn(field, 1);
        g.Children.Add(field);
        var u = new TextBlock { Text = unit, VerticalAlignment = VerticalAlignment.Center, Opacity = 0.65, FontSize = 11 };
        Grid.SetColumn(u, 2);
        g.Children.Add(u);
        return g;
    }

    /// <summary>Aplica uma alteração à operação <paramref name="i"/> e refaz tela e programa. <paramref name="rebuild"/>: refazer também o painel (muda quais campos aparecem).</summary>
    private static readonly string[] RapidOrders = ["X e Z juntos", "Z, depois X", "X, depois Z"];

    /// <summary>TORNO-VINCULOS-01: como a ferramenta chega e sai, e quanto o corte passa das pontas.</summary>
    private void LinksTab(int i, LatheOperationSpec s)
    {
        Section("Movimento rápido");
        if (s.AllowsRapidOrder)
        {
            Pick(i, "Aproximação", RapidOrders, (int)s.ApproachOrder, (x, v) => x with { ApproachOrder = (LatheRapidOrder)v }, stacked: true);
            Pick(i, "Saída", RapidOrders, (int)s.ExitOrder, (x, v) => x with { ExitOrder = (LatheRapidOrder)v }, stacked: true);
        }
        else
        {
            PropsPanel.Children.Add(new TextBlock { Text = "Nesta operação o caminho do rápido é fixo.", FontSize = 11, Opacity = 0.7, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
        }

        if (s.Kind == LatheOpKind.Turning && s.Turning is { } t)
        {
            Section("Entrada e saída do perfil");
            Optional(i, "Prolongar a entrada", t.LeadIn, "sem", (x, v) => x with { Turning = x.Turning! with { LeadIn = v } });
            Optional(i, "Prolongar a saída", t.LeadOut, "sem", (x, v) => x with { Turning = x.Turning! with { LeadOut = v } });
        }

        if (s.Kind == LatheOpKind.Threading && s.Thread is { } th)
        {
            Section("Entrada e saída da rosca");
            Optional(i, "Entrada antes da rosca", th.Approach, "2 passos", (x, v) => x with { Thread = x.Thread! with { Approach = v } });
            Optional(i, "Saída depois da rosca", th.Overrun, "1 passo", (x, v) => x with { Thread = x.Thread! with { Overrun = v } });
        }
    }

    /// <summary>Campo que pode ficar vazio: vazio grava 0, e o texto apagado diz o que vale então.</summary>
    private void Optional(int i, string label, double value, string whenEmpty, Func<LatheOperationSpec, double, LatheOperationSpec> apply)
    {
        var box = new TextBox { Text = value > 0 ? Fmt(value) : "", Watermark = whenEmpty, MinHeight = 26 };
        void Commit()
        {
            string typed = (box.Text ?? "").Trim();
            double v = typed.Length == 0 ? 0 : ParseNum(typed);
            if (double.IsNaN(v) || v < 0)
            {
                Errors.Text = $"• {label}: digite zero ou mais, ou deixe em branco.";
                return;
            }

            if (Math.Abs(v - value) > 1e-9)
            {
                value = v;
                Edit(i, x => apply(x, v));
            }
        }

        box.LostFocus += (_, _) => Commit();
        box.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                Commit();
            }
        };
        PropsPanel.Children.Add(Row(label, box, "mm"));
    }

    private void Edit(int i, Func<LatheOperationSpec, LatheOperationSpec> change, bool rebuild = false)
    {
        if (i >= _job.Operations.Count)
        {
            return;
        }

        Snap();
        _job.Operations[i] = change(_job.Operations[i]);
        Refresh(op: i, props: rebuild);
    }

    /// <summary>
    /// Campo numérico da operação (regra do CAM-12, UX-04e). Vazio ou com texto marca o campo na operação
    /// (<see cref="LatheJobInfo.SetMissing"/>): ela fica Incompleta, não gera e o número antigo não é usado nem mostrado. O campo
    /// obrigatório vazio fica com borda tracejada laranja. Um valor válido grava e tira a marca.
    /// </summary>
    private void Num(int i, string label, string unit, double value, Func<LatheOperationSpec, double, LatheOperationSpec> apply, bool rebuild = false, string? caption = null)
    {
        bool missing = i < _job.Operations.Count && _job.Operations[i].MissingFields.Contains(label);
        var box = new TextBox { Text = missing ? "" : Fmt(value), MinHeight = 26, Watermark = "sem valor" };
        (Grid field, Action<string?> Mark) = CamShell.DashedField(box);
        if (_opTabs is not null)
        {
            _fieldBoxes[label] = (_curTab, box);
        }

        if (missing)
        {
            Mark($"Falta {label}: digite um valor. O valor antigo não é usado.");
        }

        void Commit()
        {
            string typed = (box.Text ?? "").Trim();
            double v = ParseNum(typed);
            if (typed.Length == 0 || double.IsNaN(v))
            {
                string why = typed.Length == 0 ? $"Falta {label}: digite um valor." : $"\"{typed}\" não é um número. Falta {label}.";
                Mark(why);
                Errors.Text = "• " + why;
                if (!missing)
                {
                    missing = true;
                    // TORNO-T1: o número antigo é zerado (o arquivo pode ser salvo com o campo vazio e não guarda valor que não aparece)
                    Edit(i, x => LatheJobInfo.SetMissing(apply(x, 0), label, true), rebuild);
                }

                RefreshTabMarks(i);
                return;
            }

            Mark(null);
            if (missing || Math.Abs(v - value) > 1e-9)
            {
                missing = false;
                value = v;
                Edit(i, x => LatheJobInfo.SetMissing(apply(x, v), label, false), rebuild);
            }

            RefreshTabMarks(i);
        }

        box.LostFocus += (_, _) => Commit();
        box.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                Commit();
            }
        };
        PropsPanel.Children.Add(Row(caption ?? label, field, unit));
    }

    private void Text(int i, string label, string value, string hint, Func<LatheOperationSpec, string, LatheOperationSpec> apply)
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

        box.LostFocus += (_, _) => Commit();
        box.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                Commit();
            }
        };
        PropsPanel.Children.Add(Row(label, box));
    }

    private void Pick(int i, string label, string[] options, int selected, Func<LatheOperationSpec, int, LatheOperationSpec> apply, bool rebuild = false, bool stacked = false)
    {
        var combo = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
        foreach (string o in options)
        {
            combo.Items.Add(new ComboBoxItem { Content = o });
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
        PropsPanel.Children.Add(stacked ? new StackPanel { Spacing = 2, Children = { new TextBlock { Text = label, FontSize = 12 }, combo } } : Row(label, combo));
    }

    private void Check(int i, string label, bool value, Func<LatheOperationSpec, bool, LatheOperationSpec> apply, bool rebuild = false)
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
    }

    // ---------------------------------------------------------------- banco de ferramentas

    private ComboBox? _bankSelector;
    private bool _fillingBanks;

    /// <summary>Seletor do banco ativo do torno no fim da faixa (UX-04h D1, como na fresa). A escolha fica no App, nunca no trabalho.</summary>
    private void BuildBankSelector()
    {
        _bankSelector = new ComboBox { Width = 140, PlaceholderText = "Nenhum banco de torno", FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
        ToolTip.SetTip(_bankSelector, "Banco de onde a operação escolhe a ferramenta e de onde o Code lê as ferramentas do torno. Fica guardado no Casillas, não no arquivo do trabalho.");
        Avalonia.Automation.AutomationProperties.SetName(_bankSelector, "Banco ativo");
        _bankSelector.SelectionChanged += (_, _) =>
        {
            if (!_fillingBanks && _bankSelector.SelectedItem is ComboBoxItem { Tag: string id } && id != ActiveBank?.Id)
            {
                SetActiveBank?.Invoke(id);
                // não refazer a lista dentro do próprio evento de seleção (o Avalonia não aceita): só o painel
                if (SelectedOp() is not null)
                {
                    BuildProps();
                }
            }
        };
        var box = new StackPanel { Spacing = 3 };
        box.Children.Add(new Border { Height = CamShell.PaletteButtonHeight, Child = _bankSelector });
        box.Children.Add(new TextBlock { Text = "BANCO ATIVO", FontSize = 10, Foreground = CamColors.MutedBrush, HorizontalAlignment = HorizontalAlignment.Center });
        BankSlot.Child = box;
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
            foreach (ToolBank b in (BanksSource?.Invoke() ?? []).Where(b => b.Machine == ToolBankMachine.Lathe).OrderBy(b => b.Name, StringComparer.CurrentCultureIgnoreCase))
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
    }

    /// <summary>Ao abrir o módulo ou mudar um banco: refaz o seletor do banco ativo e o painel (o programa não muda).</summary>
    public void RefreshBank()
    {
        FillBankSelector();
        Refresh(keep: true, props: false);
        if (SelectedOp() is not null)
        {
            BuildProps();
        }
    }

    /// <summary>
    /// Canal de face e sangramento (TORNO-T2/T3): a largura da ferramenta vem da largura do inserto do bedame escolhido no banco, quando
    /// cadastrada (só leitura do banco). Outras operações e ferramentas sem largura: nada muda.
    /// </summary>
    private static LatheOperationSpec ApplyBankWidth(LatheOperationSpec s, BankTool t) =>
        BankToolTypes.IsParting(t.Type) && t.InsertWidth is { } w && w > 0 ? LatheJobInfo.WithToolWidth(s, w) : s;

    /// <summary>Escolher a ferramenta no banco ativo do torno (só as ativas): copia T, nome e rotação (se cadastrada).</summary>
    private void BankPicker(int i)
    {
        ToolBank? bank = ActiveBank;
        if (bank is null)
        {
            PropsPanel.Children.Add(UiKit.StatusNote("Nenhum banco de torno. Crie um na aba Ferramentas para escolher a ferramenta daqui.", "pending"));
            return;
        }

        IReadOnlyList<BankTool> choices = ToolBankPick.Choices(bank).Select(c => c.Tool).ToList();
        if (choices.Count == 0)
        {
            PropsPanel.Children.Add(new TextBlock { Text = $"O banco \"{bank.Name}\" não tem ferramenta ativa.", Opacity = 0.7, FontSize = 11, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
            return;
        }

        var combo = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, PlaceholderText = "Escolher do banco (F)…" };
        Avalonia.Automation.AutomationProperties.SetName(combo, "Escolher a ferramenta do banco");
        foreach (BankTool t in choices)
        {
            combo.Items.Add(new ComboBoxItem { Content = ToolBankPick.LatheLabel(t) });
        }

        combo.SelectionChanged += (_, _) =>
        {
            if (combo.SelectedIndex >= 0)
            {
                BankTool t = choices[combo.SelectedIndex];
                int position = ToolBankPick.LatheSuggestT(_job, i, t.Number);
                Edit(i, x => ApplyBankWidth(LatheJobInfo.SetMissing(ToolBankPick.ApplyLathe(x, t, position), LatheJobInfo.ToolNumberField, false), t), rebuild: true);
            }
        };
        PropsPanel.Children.Add(combo);
    }
}
