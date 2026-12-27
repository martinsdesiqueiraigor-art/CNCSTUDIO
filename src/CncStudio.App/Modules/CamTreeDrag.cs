using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace CncStudio.App.Modules;

/// <summary>Onde a operação arrastada cai: "before" e "after" (Id = posição da operação), "group" (Id = grupo) ou "end" (fim, solta).</summary>
public sealed record CamDrop(string Kind, int Id);

/// <summary>Linha que recebe o soltar, de cima para baixo: operação (com a posição) ou título de grupo (com o número).</summary>
public sealed record CamDropRow(Control Row, bool IsGroup, int Id);

/// <summary>
/// CAM-ARVORE-01: arrastar a operação pela alça (fresa e torno). Metade de cima da linha = antes dela; metade de baixo = depois; no título
/// do grupo = primeira dele; abaixo de tudo = fim da lista, solta. Um traço laranja mostra o lugar antes de soltar.
/// </summary>
/// <param name="tree">Árvore com as linhas.</param>
/// <param name="mark">Traço (ou moldura do grupo) desenhado por cima da árvore, num Canvas do mesmo tamanho.</param>
/// <param name="rows">Linhas à vista, de cima para baixo.</param>
/// <param name="drop">Soltou: posição da operação arrastada e o lugar.</param>
public sealed class CamTreeDrag(TreeView tree, Border mark, Func<IEnumerable<CamDropRow>> rows, Action<int, CamDrop> drop)
{
    private const double StartDistance = 4, EdgeScroll = 18;

    private Point? _from;
    private bool _moving;
    private CamDrop? _target;

    /// <summary>Liga a alça da operação na posição <paramref name="index"/>.</summary>
    public void Attach(Control handle, int index)
    {
        handle.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(handle).Properties.IsLeftButtonPressed)
            {
                return;
            }

            _from = e.GetPosition(tree);
            _moving = false;
            e.Pointer.Capture(handle);
            e.Handled = true;
        };
        handle.PointerMoved += (_, e) =>
        {
            if (_from is not { } from)
            {
                return;
            }

            Point at = e.GetPosition(tree);
            _moving |= Math.Abs(at.Y - from.Y) > StartDistance;
            if (_moving)
            {
                ToolTip.SetServiceEnabled(tree, false); // as dicas cobririam o lugar de soltar
                Scroll(at.Y);
                Show(at.Y);
            }
        };
        handle.PointerReleased += (_, e) =>
        {
            CamDrop? target = _moving ? _target : null;
            End();
            e.Pointer.Capture(null);
            if (target is not null)
            {
                drop(index, target);
            }
        };
        handle.PointerCaptureLost += (_, _) => End();
    }

    private void End()
    {
        _from = null;
        _moving = false;
        _target = null;
        mark.IsVisible = false;
        ToolTip.SetServiceEnabled(tree, true);
    }

    private void Scroll(double y)
    {
        if (tree.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault() is not { } view)
        {
            return;
        }

        double step = y < EdgeScroll ? -10 : y > tree.Bounds.Height - EdgeScroll ? 10 : 0;
        if (step != 0)
        {
            view.Offset = view.Offset.WithY(Math.Clamp(view.Offset.Y + step, 0, Math.Max(0, view.Extent.Height - view.Viewport.Height)));
            tree.UpdateLayout(); // o traço usa o lugar das linhas depois de rolar
        }
    }

    private void Show(double y)
    {
        _target = null;
        CamDropRow? row = null;
        double top = 0;
        double bottom = 0;
        double? next = null;
        foreach (CamDropRow r in rows())
        {
            if (!r.Row.IsEffectivelyVisible || r.Row.TranslatePoint(default, tree) is not { } p)
            {
                continue;
            }

            if (p.Y > y)
            {
                next = p.Y;
                break;
            }

            (row, top, bottom) = (r, p.Y, p.Y + r.Row.Bounds.Height);
        }

        if (row is null)
        {
            mark.IsVisible = false;
            return;
        }

        double left = row.Row.TranslatePoint(default, tree)?.X ?? 0;
        if (row.IsGroup && y <= bottom + 4)
        {
            _target = new CamDrop("group", row.Id);
            Mark(left, top, bottom - top, frame: true);
        }
        else if (next is null && y > bottom + 24)
        {
            _target = new CamDrop("end", 0);
            Mark(4, Math.Min(bottom + 12, tree.Bounds.Height - 3), 2, frame: false);
        }
        else if (row.IsGroup)
        {
            _target = new CamDrop("group", row.Id);
            Mark(left, top, bottom - top, frame: true);
        }
        else
        {
            bool before = y < (top + bottom) / 2;
            _target = new CamDrop(before ? "before" : "after", row.Id);
            Mark(left, before ? top - 1 : Math.Min(next - 3 ?? bottom + 1, tree.Bounds.Height - 3), 2, frame: false);
        }
    }

    private void Mark(double left, double top, double height, bool frame)
    {
        mark.IsVisible = true;
        mark.Width = Math.Max(10, tree.Bounds.Width - left - 6);
        mark.Height = height;
        mark.Background = frame ? null : CamColors.AccentBrush;
        mark.BorderThickness = new Thickness(frame ? 1.5 : 0);
        Canvas.SetLeft(mark, left);
        Canvas.SetTop(mark, top);
    }
}

/// <summary>CAM-ARVORE-01: faixa do pé da árvore: amarela com avisos, verde sem.</summary>
public sealed class CamTreeFooter : Border
{
    private readonly TextBlock _text = Label();
    private readonly TextBlock _time = Label();

    public CamTreeFooter()
    {
        Padding = new Thickness(10, 5);
        var row = new DockPanel();
        DockPanel.SetDock(_time, Dock.Right);
        row.Children.Add(_time);
        row.Children.Add(_text);
        Child = row;
        Show(0, 0, 0, "–", "");
    }

    /// <param name="warnings">Avisos das operações e do trabalho.</param>
    /// <param name="tip">O que falta ou o que conferir (aparece ao passar o mouse).</param>
    public void Show(int warnings, int groups, int operations, string time, string tip)
    {
        string size = (groups == 0 ? "" : groups == 1 ? "1 grupo · " : $"{groups} grupos · ") + (operations == 1 ? "1 op" : $"{operations} ops");
        _text.Text = operations == 0 ? "Nenhuma operação" : warnings > 0 ? $"Atenção: {warnings} {(warnings == 1 ? "aviso" : "avisos")} · {size}" : $"Pronto para gerar · {size}";
        _time.Text = operations == 0 ? "" : time;
        Background = operations == 0 ? CamColors.BandBrush : warnings > 0 ? CamColors.PendingBrush : CamColors.OkBrush;
        _text.Foreground = _time.Foreground = operations == 0 ? CamColors.MutedBrush : CamColors.ChromeBrush;
        ToolTip.SetTip(this, tip.Length > 0 ? tip : null);
    }

    /// <summary>CAM-AVISOS-01 (fresa): o texto já pronto, na cor do estado ("bad", "pending", "ok" ou "neutral").</summary>
    public void ShowState(string kind, string text, string time, string tip)
    {
        _text.Text = text;
        _time.Text = time;
        Background = kind switch { "bad" => FooterErrorBrush, "pending" => CamColors.PendingBrush, "ok" => CamColors.OkBrush, _ => CamColors.BandBrush };
        _text.Foreground = _time.Foreground = kind == "neutral" ? CamColors.MutedBrush : CamColors.ChromeBrush;
        ToolTip.SetTip(this, tip.Length > 0 ? tip : null);
    }

    private static readonly Avalonia.Media.IBrush FooterErrorBrush = Avalonia.Media.Brush.Parse("#E05A5A");

    private static TextBlock Label() => new() { FontSize = 12, FontWeight = Avalonia.Media.FontWeight.Bold, TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
}
