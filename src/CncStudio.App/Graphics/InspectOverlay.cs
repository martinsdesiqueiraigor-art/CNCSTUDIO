using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using CncStudio.App.Modules;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;

namespace CncStudio.App.Graphics;

/// <summary>
/// CAM-GEOM-01, Inspecionar no 3D: o quadro com as medidas à direita, a linha até o ponto clicado e, com Shift, a distância entre as duas
/// faces. Só desenho por cima da vista; as medidas vêm do Core.
/// </summary>
public sealed class InspectOverlay : Control
{
    private const double CardWidth = 200, Right = 10, Top = 150;

    private static readonly IBrush Back = new SolidColorBrush(Color.FromArgb(0xF0, 0x13, 0x1B, 0x25));
    private static readonly IPen Border = new Pen(CamColors.SelectBrush, 1);
    private static readonly IBrush Light = Brush.Parse("#9CCBFF");
    private static readonly IPen LeaderPen = new Pen(Light, 1.5);
    private static readonly IPen GapPen = new Pen(Light, 2);
    private static readonly Typeface Face = new(FontFamily.Default);
    private static readonly Typeface Strong = new(FontFamily.Default, FontStyle.Normal, FontWeight.SemiBold);

    private readonly GlSceneView _scene;
    private InspectFacts? _facts;
    private Point3 _at;
    private InspectGap? _gap;
    private string? _note;

    public InspectOverlay(GlSceneView scene)
    {
        _scene = scene;
        IsHitTestVisible = false;
        scene.CameraChanged += (_, _) => InvalidateVisual();
    }

    /// <summary>Quadro da geometria e, se houver, a distância até a de antes; <paramref name="note"/> = por que não há distância. Null apaga.</summary>
    public void Show(InspectFacts? facts, Point3 at = default, InspectGap? gap = null, string? note = null)
    {
        (_facts, _at, _gap, _note) = (facts, at, gap, note);
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        if (_facts is not { } facts || !_scene.IsVisible)
        {
            return;
        }

        var rows = new List<(FormattedText Text, double After)>
        {
            (Text(facts.Kind, 12, Strong, CamColors.TextBrush), 2), (Text(facts.Value, 18, Strong, CamColors.TextBrush), 3),
        };
        rows.AddRange(facts.Lines.Select(l => (Text($"{l.Label} {l.Text}", 12, Face, CamColors.MutedBrush, l.Label.Length), 2.0)));
        if (_gap is { } g)
        {
            rows.Add((Text("Distância " + g.Text, 14, Strong, Light), 0));
            rows.Add((Text(g.What, 11, Face, CamColors.MutedBrush), 2));
        }
        else if (_note is not null)
        {
            rows.Add((Text(_note, 11, Face, CamColors.MutedBrush), 2));
        }

        rows.Add((Text("Só confere: não muda a peça nem as operações.", 10, Face, CamColors.MutedBrush), 0));
        double height = rows.Sum(r => r.Text.Height + r.After) + 18;
        var card = new Rect(Math.Max(0, Bounds.Width - CardWidth - Right), Math.Max(0, Math.Min(Top, Bounds.Height - height - 8)), CardWidth, height);

        // o quadro não cobre o que está medindo: nesse caso vai para baixo, à esquerda
        Point?[] marks = [_scene.ToScreen(_at), _gap is null ? null : _scene.ToScreen(_gap.A), _gap is null ? null : _scene.ToScreen(_gap.B)];
        bool left = marks.Any(p => p is { } m && card.Inflate(12).Contains(m));
        if (left)
        {
            card = new Rect(Right, Math.Max(0, Bounds.Height - height - 44), CardWidth, height);
        }

        if (_scene.ToScreen(_at) is { } dot)
        {
            context.DrawLine(LeaderPen, dot, new Point(left ? card.Right : card.X, card.Y + Math.Min(40, height / 2)));
            context.DrawEllipse(Light, null, dot, 4, 4);
        }

        if (_gap is { } gap && _scene.ToScreen(gap.A) is { } a && _scene.ToScreen(gap.B) is { } b)
        {
            context.DrawLine(GapPen, a, b);
            context.DrawEllipse(Light, null, a, 3, 3);
            context.DrawEllipse(Light, null, b, 3, 3);
            FormattedText text = Text(gap.Text, 12, Strong, CamColors.TextBrush);
            var box = new Rect(((a.X + b.X) / 2) - (text.Width / 2) - 5, ((a.Y + b.Y) / 2) - (text.Height / 2) - 1, text.Width + 10, text.Height + 2);
            context.DrawRectangle(Back, Border, box, 4, 4);
            context.DrawText(text, new Point(box.X + 5, box.Y + 1));
        }

        context.DrawRectangle(Back, Border, card, 6, 6);
        double y = card.Y + 9;
        foreach ((FormattedText text, double after) in rows)
        {
            context.DrawText(text, new Point(card.X + 11, y));
            y += text.Height + after;
        }
    }

    /// <param name="muted">Quantas letras do começo ficam apagadas (o nome da medida); o resto fica claro.</param>
    private static FormattedText Text(string text, double size, Typeface face, IBrush brush, int muted = 0)
    {
        var t = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, face, size, brush) { MaxTextWidth = CardWidth - 22 };
        if (muted > 0 && muted < text.Length)
        {
            t.SetForegroundBrush(CamColors.TextBrush, muted, text.Length - muted);
        }

        return t;
    }

    /// <summary>Etiqueta azul de "Inspecionar ligado", igual na fresa e no torno.</summary>
    internal static Border Pill() => new()
    {
        Background = Brush.Parse("#E61F3146"), BorderBrush = CamColors.SelectBrush, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(11),
        Padding = new Thickness(10, 3), HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left, IsVisible = false,
        Child = new TextBlock { Text = "Inspecionar ligado", FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = Light },
    };

    /// <summary>Menu do botão direito: Inspecionar (chave), Enquadrar a peça e Limpar a escolha.</summary>
    internal static void OpenMenu(Control on, bool inspecting, Action toggle, Action? frame, Action? clear)
    {
        var menu = new MenuFlyout { Placement = PlacementMode.Pointer };
        Add("Inspecionar", toggle, inspecting);
        menu.Items.Add(new Separator());
        if (frame is not null)
        {
            Add("Enquadrar a peça", frame);
        }

        Add("Limpar a escolha", clear);
        menu.ShowAt(on, showAtPointer: true);

        void Add(string text, Action? pick, bool on = false)
        {
            var item = new MenuItem { Header = text, FontSize = 13, IsEnabled = pick is not null, Icon = on ? new TextBlock { Text = "✓", FontSize = 13 } : null };
            item.Click += (_, _) => pick?.Invoke();
            menu.Items.Add(item);
        }
    }
}
