using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using CncStudio.App.Dialogs;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;

namespace CncStudio.App.Modules;

/// <summary>
/// CAM-OK-01: o painel direito só aplica no OK (ou Enter). Mudar um campo marca o campo, com o valor de antes ao lado, e não recalcula
/// nada; o OK aplica tudo de uma vez (um cálculo, um Desfazer) e Cancelar volta como estava. O que muda fica no rascunho do Core
/// (<see cref="CamOperationDraft"/>).
/// </summary>
public partial class JobView
{
    /// <summary>Campo do painel: o que ele mostra agora e como marcar a mudança (o valor de antes; null = igual).</summary>
    private sealed record PanelField(string Label, string Tab, Func<string> Now, Action<string?> Mark);

    private readonly List<PanelField> _fields = [];

    /// <summary>O que cada campo mostrava antes da primeira mudança.</summary>
    private Dictionary<string, string> _original = [];

    private CamOperationDraft? _draft;

    /// <summary>Campo com texto digitado que ainda não foi lido (o cursor está nele).</summary>
    private Action? _typing;

    /// <summary>Mudanças à espera do OK.</summary>
    private int _changes;

    /// <summary>Muda a cada painel montado: um campo de um painel que já saiu da tela não mexe em mais nada.</summary>
    private int _panel;

    /// <summary>Há mudança à espera do OK (pergunta ao sair do app).</summary>
    public bool HasPendingEdits => Pending;

    private bool Pending => _changes > 0 || _draft is not null || _newOpsTyped is not null;

    /// <summary>Operação com mudança à espera; null sem mudança ou quando a mudança é nos valores iniciais.</summary>
    private int? PendingOp => !Pending || _newOpsTyped is not null ? null : _draft?.Index ?? SelectedOp();

    /// <summary>O trabalho como o painel da operação o mostra: com o rascunho dela, se houver.</summary>
    private CamJob PanelJob(int i) => _draft is { } d && d.Index == i ? d.Job : _job;

    private CamOperationSpec Shown(int i) => PanelJob(i).Operations[i];

    private void InitDraft()
    {
        OkButton.Click += (_, _) => ApplyDraft();
        CancelButton.Click += (_, _) => CancelDraft();
    }

    /// <summary>Monta o painel direito de novo (com o rascunho, se houver) e acerta as marcas.</summary>
    private void BuildProps()
    {
        ReadTyping();
        _panel++;
        _fields.Clear();
        _bankWrites.Clear();
        TextBox? typing = _validarOpen && _leftoverBox is { IsFocused: true } ? _leftoverBox : null;
        _leftoverBox = typing is null ? _leftoverBox : null; // continua no campo novo: sair deste não vale como terminar de digitar
        BuildPanel();
        KeepLeftoverTyping(typing);
        if (_draft is null && _newOpsTyped is null)
        {
            _original = [];
            foreach (PanelField f in _fields)
            {
                _original[f.Label] = f.Now();
            }
        }

        ShowDraft();
    }

    /// <summary>Registra um campo do painel, para a marca de mudança e a contagem.</summary>
    private void Track(string label, Func<string> now, Action<string?> mark) => _fields.Add(new PanelField(label, _curTab, now, mark));

    /// <summary>Muda o rascunho da operação. <paramref name="rebuild"/>: refaz também o painel (muda quais campos aparecem).</summary>
    private void Edit(int i, Func<CamOperationSpec, CamOperationSpec> change, bool rebuild = false)
    {
        if (i >= _job.Operations.Count)
        {
            return;
        }

        (_draft ??= new CamOperationDraft(_job, i)).Edit(change);
        AfterEdit(rebuild);
    }

    /// <summary>Muda no rascunho a geometria da operação (cria contorno). Devolve o motivo se não deu.</summary>
    private string? EditGeometry(int i, Func<CamJob, string?> change)
    {
        CamOperationDraft draft = _draft ?? new CamOperationDraft(_job, i);
        if (draft.EditGeometry(_job, change) is { } why)
        {
            return why;
        }

        _draft = draft;
        AfterEdit(rebuild: true);
        return null;
    }

    private void AfterEdit(bool rebuild)
    {
        if (rebuild)
        {
            BuildProps();
        }
        else
        {
            ShowDraft();
        }

        if (_changes == 0)
        {
            // tudo voltou ao que era: não há o que aplicar
            _draft = null;
            if (rebuild)
            {
                BuildProps();
            }
            else
            {
                ShowDraft();
            }
        }
    }

    /// <summary>Lê o campo em que o cursor está, se ele tem texto novo.</summary>
    private void ReadTyping()
    {
        Action? read = _typing;
        _typing = null;
        read?.Invoke();
    }

    /// <summary>OK: aplica tudo de uma vez. False = não havia mudança.</summary>
    private bool ApplyDraft()
    {
        ReadTyping();
        if (_newOpsTyped is { } typed)
        {
            return ApplyNewOps(typed);
        }

        if (_draft is not { } draft)
        {
            return false;
        }

        EndLimitPick();
        Snap();
        draft.Apply(_job);
        ForgetDraft();
        Refresh(op: draft.Index);
        return true;
    }

    /// <summary>Cancelar: os campos voltam ao que eram; nada foi calculado nem criado.</summary>
    private void CancelDraft()
    {
        ForgetDraft();
        EndLimitPick();
        Errors.Text = "";
        BuildProps();
        ShowSelectedPath();
    }

    private void ForgetDraft()
    {
        _typing = null;
        _draft = null;
        _newOpsTyped = null;
        _changes = 0;
        _panel++;
    }

    // ---------------------------------------------------------------- sair com mudança pendente

    private bool _asking;

    /// <summary>
    /// Antes de sair do painel com mudança à espera: Aplicar, Descartar ou Continuar editando. True = pode seguir (sem mudança, aplicou
    /// ou descartou).
    /// </summary>
    public async Task<bool> LeaveDraftAsync()
    {
        ReadTyping();
        if (!Pending)
        {
            return true;
        }

        if (_asking || TopLevel.GetTopLevel(this) is not Window owner)
        {
            return false;
        }

        _asking = true;
        try
        {
            string question = $"{PendingPlace(full: true)}: {ChangesText(_changes)} sem aplicar.\n\nO que fazer antes de continuar?";
            int? answer = await new ConfirmDialog(question, ["Aplicar", "Descartar", "Continuar editando"], defaultButton: 0, cancelButton: 2).AskAsync(owner);
            switch (answer)
            {
                case 0:
                    ApplyDraft();
                    return !Pending;
                case 1:
                    CancelDraft();
                    return true;
                default:
                    return false;
            }
        }
        finally
        {
            _asking = false;
        }
    }

    /// <summary>Com mudança à espera, pergunta e só faz <paramref name="then"/> se puder seguir. False = nada pendente: faça na hora.</summary>
    private bool AskFirst(Action then)
    {
        ReadTyping();
        if (!Pending)
        {
            return false;
        }

        _ = Run();
        return true;

        async Task Run()
        {
            if (await LeaveDraftAsync())
            {
                then();
            }
        }
    }

    /// <summary>A árvore foi para outra linha com mudança à espera: volta para a operação e pergunta. True = segurou.</summary>
    private bool HoldSelection()
    {
        if (!Pending || (PendingOp is { } op ? SelectedOp() == op : ShowsNewOps))
        {
            return false;
        }

        var wanted = Rows.SelectedItem;
        var tag = wanted?.Tag as TreeTag;
        IReadOnlyList<PartItem>? picked = wanted is not null && _pickRows.TryGetValue(wanted, out (CamGeoRow Row, IReadOnlyList<PartItem> Items) row) ? row.Items : null;
        // a troca não pode ser desfeita dentro do próprio evento de seleção
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            SelectPending();
            if (!AskFirst(Follow))
            {
                Follow();
            }
        });
        return true;

        void Follow()
        {
            if (picked is not null)
            {
                Choose(picked, add: false);
            }
            else if (tag is not null)
            {
                GoToTree(t => t == tag);
            }
        }
    }

    /// <summary>Linha da árvore dona do painel com mudança.</summary>
    private TreeTag PendingTag => PendingOp is { } op ? new TreeTag("op", op) : new TreeTag(NewOpsKind, 0);

    private void SelectPending()
    {
        TreeTag tag = PendingTag;
        _busy = true;
        try
        {
            Rows.SelectedItem = Rows.Items.FirstOrDefault(x => x.Tag is TreeTag t && t == tag);
        }
        finally
        {
            _busy = false;
        }
    }

    // ---------------------------------------------------------------- o que a tela mostra

    private string PendingPlace(bool full = false) => PendingOp is { } op ? (full ? "Operação " : "Op. ") + (op + 1) : "Valores iniciais";

    /// <summary>Barra de baixo com mudança à espera: Gerar e Enviar desligados, com o motivo; o clique leva ao campo.</summary>
    private void ShowPendingBar()
    {
        var item = new JobBarItem("pending", $"{PendingPlace()} · {ChangesText(_changes)}: OK ou Cancelar", GoToChange) { Plain = true };
        Bar.Update([item], 0, false, false, title: "Falta aplicar");
        CopyButton.IsEnabled = false;
        CodeTitle.Text = "Código CNC: falta aplicar as mudanças (OK ou Cancelar em Operações)";
    }

    /// <summary>Abre a aba do primeiro campo mudado e põe o cursor nele.</summary>
    private void GoToChange()
    {
        foreach (PanelField f in _fields.Where(f => _original.TryGetValue(f.Label, out string? o) && o != f.Now()))
        {
            if (_fieldBoxes.TryGetValue(f.Label, out (string Tab, Control Box) box))
            {
                FocusField(box.Tab, box.Box);
            }
            else
            {
                _opTabs?.Select(f.Tab);
            }

            return;
        }
    }

    /// <summary>Faixa no alto do 3D: a escolha do limite ou o aviso de que a trajetória é a de antes.</summary>
    private void ShowBanner() => Scene3D.Banner = _limitPick is { } limit ? $"Op. {limit + 1}: clique na aresta do limite · Esc cancela"
        : _shownPending && PendingOp is { } op ? $"Trajetória de antes das mudanças da op. {op + 1}" : null;

    private void ShowUndo()
    {
        UndoButton.IsEnabled = _undo.CanUndo && !Pending;
        ToolTip.SetTip(UndoButton, Pending ? "Desfazer: antes, aplique ou cancele as mudanças do painel." : "Desfazer");
    }

    private static string ChangesText(int n) => n == 1 ? "1 mudança" : $"{n} mudanças";

    /// <summary>Marca os campos mudados e as abas, e mostra no rodapé, na árvore, no 3D e na barra que falta aplicar.</summary>
    private void ShowDraft()
    {
        bool was = _shownPending;
        _changes = 0;
        foreach (PanelField f in _fields)
        {
            string now = f.Now();
            string? before = !_original.TryGetValue(f.Label, out string? o) || o == now ? null : o;
            f.Mark(before);
            _changes += before is null ? 0 : 1;
        }

        if (SelectedOp() is { } i && _opTabs is not null)
        {
            RefreshTabMarks(i);
        }

        bool newOps = _opTabs is null && ShowsNewOps && _fields.Count > 0;
        PanelFooter.IsVisible = _opTabs is not null || newOps;
        KeepCheck.IsVisible = newOps;
        PendingText.Text = _changes == 0 ? "Nada para aplicar" : ChangesText(_changes) + " sem aplicar";
        PendingText.Foreground = _changes == 0 ? CamColors.MutedBrush : CamColors.PendingBrush;
        PendingText.FontWeight = _changes == 0 ? FontWeight.Normal : FontWeight.SemiBold;
        OkButton.IsEnabled = CancelButton.IsEnabled = _changes > 0;
        foreach (Button b in _bankWrites)
        {
            b.IsEnabled = _changes == 0;
        }

        _shownPending = _changes > 0;
        ShowUndo();
        if (_shownPending)
        {
            ShowPendingBar();
        }

        if (was != _shownPending)
        {
            foreach ((int k, OpView view) in _opViews)
            {
                view.Row.SetUnapplied(k == PendingOp);
            }

            ShowBanner();
            if (!_shownPending)
            {
                ShowBuildOutput();
                CheckFresh();
            }

            FillStockSection();
            FillStartSection();
            FillRestResult();
            FillLapSummary();
            FillLayers();
        }
    }

    private bool _shownPending;

    /// <summary>Botões do painel que gravam no armário: esperam o OK.</summary>
    private readonly List<Button> _bankWrites = [];

    /// <summary>Moldura e fundo do campo mudado (o tema troca as cores do campo com o cursor em cima ou dentro dele).</summary>
    private static void PaintChanged(TemplatedControl box, bool changed)
    {
        string[] fills = ["TextControlBackgroundFocused", "TextControlBackgroundPointerOver", "ComboBoxBackgroundPointerOver"];
        string[] lines = ["TextControlBorderBrushFocused", "TextControlBorderBrushPointerOver", "ComboBoxBorderBrushPointerOver"];
        if (!changed)
        {
            box.ClearValue(TemplatedControl.BackgroundProperty);
            box.ClearValue(TemplatedControl.BorderBrushProperty);
            foreach (string k in fills.Concat(lines))
            {
                box.Resources.Remove(k);
            }

            return;
        }

        box.Background = CamColors.PendingBgBrush;
        box.BorderBrush = CamColors.PendingBrush;
        foreach (string k in fills)
        {
            box.Resources[k] = CamColors.PendingBgBrush;
        }

        foreach (string k in lines)
        {
            box.Resources[k] = CamColors.PendingBrush;
        }
    }

    /// <summary>"era 25" ("era vazio" se não tinha valor).</summary>
    private static string Was(string before) => "era " + (before.Length == 0 ? "vazio" : before);
}
