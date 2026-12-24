using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using CncStudio.Core.Cam;

namespace CncStudio.App.Modules;

/// <summary>
/// CAM-OK-01: "Valores iniciais" na árvore: com que valores toda operação nova começa. Ficam no trabalho; com "Usar também em trabalhos
/// novos", uma cópia fica neste PC. O painel aplica no OK, como o da operação; as operações que já existem não mudam.
/// </summary>
public partial class JobView
{
    private const string NewOpsKind = "newops";

    private const string KeepField = "Usar também em trabalhos novos";

    /// <summary>O que está digitado no painel, por chave do valor; null = nada mudado.</summary>
    private Dictionary<string, string>? _newOpsTyped;

    private bool ShowsNewOps => (Tree.SelectedItem as TreeViewItem)?.Tag is TreeTag { Kind: NewOpsKind };

    private CamNewOpValues _newOpsOfPc = CamNewOpValues.Empty;

    /// <summary>Valores iniciais guardados neste PC (texto do config do app); o trabalho vazio da abertura do app já começa com eles.</summary>
    public string NewOpValuesOfPc
    {
        set
        {
            _newOpsOfPc = CamNewOpValues.FromText(value);
            if (!HasUnsavedChanges && _job.Operations.Count == 0 && !CamJobInfo.HasPart(_job) && _job.NewOpValues.Filled == 0)
            {
                _job.NewOpValues = _newOpsOfPc;
                RefreshGroups(null, null);
                _saved.Mark(CamJobJson.ToJson(_job));
            }
        }
    }

    /// <summary>Guarda a cópia deste PC nas preferências do app (vazio = trabalho novo começa sem valores).</summary>
    public Action<string>? SaveNewOpValuesOfPc { get; set; }

    /// <summary>Linha "Valores iniciais: 8 de 10", entre Ferramentas e a fixação.</summary>
    private TreeViewItem NewOpsNode()
    {
        int filled = _job.NewOpValues.Filled;
        return UiKit.StateItem(CamTree.InfoRow("preparo", "Valores iniciais:", filled == 0 ? "vazios" : $"{filled} de {CamNewOpValues.Items.Count}", null,
            "Toda operação nova começa com eles."), new TreeTag(NewOpsKind, 0));
    }

    private void NewOpsProps()
    {
        PropsPanel.Children.Add(new TextBlock { Text = "Valores iniciais", FontSize = 18, FontWeight = FontWeight.Bold });
        PropsPanel.Children.Add(Note("Toda operação nova começa com estes valores. Campo vazio nasce vazio e pendente. As que já existem não mudam."));
        // CAM-LOTE-01: Z seguro e Z de aproximação são medidos do topo; sem ele, a operação nova espera
        TextBlock noTop = Note("Sem o Z topo, Z seguro e Z de aproximação só entram na operação quando o topo dela for digitado ou lido da peça.");
        noTop.Foreground = CamColors.PendingBrush;
        var heights = new Dictionary<string, TextBox>();
        void ShowNoTop() => noTop.IsVisible = string.IsNullOrWhiteSpace(heights["top"].Text)
            && !(string.IsNullOrWhiteSpace(heights["safe"].Text) && string.IsNullOrWhiteSpace(heights["clearance"].Text));
        string section = "";
        foreach (CamNewOpValues.Item item in CamNewOpValues.Items)
        {
            if (item.Section != section)
            {
                section = item.Section;
                TextBlock title = Caps(section.ToUpperInvariant());
                title.FontWeight = FontWeight.SemiBold;
                PropsPanel.Children.Add(title);
            }

            string saved = item.Get(_job.NewOpValues) is { } v ? Fmt(v) : "";
            var box = new TextBox { Text = _newOpsTyped?.GetValueOrDefault(item.Key) ?? saved, MinHeight = 26, Watermark = "vazio" };
            (Grid field, Action<string?> dash) = CamShell.DashedField(box);
            PropsPanel.Children.Add(Row(item.Name, field, item.Unit, out TextBlock side));
            if (item.Key is "safe" or "clearance" or "top")
            {
                heights[item.Key] = box;
                if (heights.Count == 3)
                {
                    PropsPanel.Children.Add(noTop);
                    ShowNoTop();
                    foreach (TextBox h in heights.Values)
                    {
                        h.TextChanged += (_, _) => ShowNoTop();
                    }
                }
            }

            Action<string?> mark = SideMark(box, side, item.Unit);
            string label = item.Section + "/" + item.Name; // o mesmo nome se repete entre as seções
            _fieldBoxes[label] = ("", box);
            Track(label, () => Same(box.Text, saved) ? saved : (box.Text ?? "").Trim(), before =>
            {
                mark(before);
                string? why = WhyNot(item, box.Text);
                dash(why ?? (string.IsNullOrWhiteSpace(box.Text) ? "Vazio: a operação nova nasce com este campo pendente." : null));
            });
            WatchTyping(box, () => false, () => { });
            int panel = _panel;
            box.TextChanged += (_, _) =>
            {
                if (panel == _panel)
                {
                    KeepTyped(item.Key, Same(box.Text, saved) ? null : box.Text ?? "");
                }
            };
        }

        string keep = _newOpsTyped?.GetValueOrDefault(KeepField) ?? (KeptOnPc ? "ligado" : "desligado");
        KeepCheck.IsChecked = keep == "ligado";
        Track(KeepField, () => KeepCheck.IsChecked == true ? "ligado" : "desligado", before => KeepCheck.Foreground = before is null ? CamColors.TextBrush : CamColors.PendingBrush);
    }

    private static bool Same(string? typed, string saved) => (typed ?? "").Trim() == saved || (saved.Length > 0 && ParseNum(typed) is var v && !double.IsNaN(v) && Fmt(v) == saved);

    /// <summary>Este trabalho usa os mesmos valores que os trabalhos novos deste PC.</summary>
    private bool KeptOnPc => _job.NewOpValues.Filled > 0 && _job.NewOpValues == _newOpsOfPc;

    private void InitNewOps() => KeepCheck.IsCheckedChanged += (_, _) =>
    {
        if (ShowsNewOps && KeepCheck.IsVisible)
        {
            KeepTyped(KeepField, KeepCheck.IsChecked == KeptOnPc ? null : KeepCheck.IsChecked == true ? "ligado" : "desligado");
            ShowDraft();
        }
    };

    /// <summary>Guarda o que foi digitado, para o painel poder ser montado de novo sem perder.</summary>
    private void KeepTyped(string key, string? text)
    {
        _newOpsTyped ??= [];
        if (text is null)
        {
            _newOpsTyped.Remove(key);
        }
        else
        {
            _newOpsTyped[key] = text;
        }

        if (_newOpsTyped.Count == 0)
        {
            _newOpsTyped = null;
        }
    }

    private static string? WhyNot(CamNewOpValues.Item item, string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : CamNewOpValues.Error(item, ParseNum(text)) is { } why ? $"{item.Name}: {why}" : null;

    /// <summary>OK do painel. Um número que não serve não é aplicado: o painel continua aberto, com o motivo.</summary>
    private bool ApplyNewOps(Dictionary<string, string> typed)
    {
        CamNewOpValues values = _job.NewOpValues;
        foreach (CamNewOpValues.Item item in CamNewOpValues.Items.Where(i => typed.ContainsKey(i.Key)))
        {
            if (WhyNot(item, typed[item.Key]) is { } why)
            {
                Errors.Text = "• " + why;
                return false;
            }

            values = item.With(values, string.IsNullOrWhiteSpace(typed[item.Key]) ? null : ParseNum(typed[item.Key]));
        }

        bool was = KeptOnPc, keep = KeepCheck.IsChecked == true;
        _job.NewOpValues = values;
        if (keep || was)
        {
            // desmarcar apaga a cópia; se nunca esteve marcada neste trabalho, a de outro trabalho fica
            _newOpsOfPc = keep ? values : CamNewOpValues.Empty;
            SaveNewOpValuesOfPc?.Invoke(_newOpsOfPc.ToText());
        }

        ForgetDraft();
        RefreshGroups(null, null); // não muda operação nem programa: nada é recalculado
        GoToTree(t => t.Kind == NewOpsKind);
        ShowBuildOutput();
        CheckFresh();
        return true;
    }

    /// <summary>Operações criadas a partir de <paramref name="before"/>: começam com os valores do usuário e com a escolha da faixa.</summary>
    private void StartNewOps(int before)
    {
        for (int k = Math.Max(0, before); k < _job.Operations.Count; k++)
        {
            _job.Operations[k] = _job.NewOpValues.Start(_job.Operations[k]);
        }

        MarkNewOps(before);
    }
}
