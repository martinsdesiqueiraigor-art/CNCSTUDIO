using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using CncStudio.Core.Cam;
using CncStudio.Core.Scene;

namespace CncStudio.App.Modules;

/// <summary>TORNO-PERFIL-01: o que a operação escolhida mostra no desenho (trechos, limites de Z e área de corte).</summary>
public sealed record LatheProfileSelection(LatheContourKind Kind, int From, int To, double? ZFront, double? ZBack, IReadOnlyList<Point2>? Area);

/// <summary>CAM-TORNO-PADRAO-01: linha da superfície (ou área cheia do volume) de uma operação, na cor dela.</summary>
public sealed record LathePaint(IReadOnlyList<Point2> Points, uint Color, bool Filled);

/// <summary>
/// CAM-TORNO-PADRAO-01: o que o Perfil mostra das operações: regiões pintadas e trajetórias. <paramref name="Extent"/>: pontos de avanço de
/// todas as operações, para o desenho não mudar de tamanho a cada escolha.
/// </summary>
public sealed record LatheProfileOperations(IReadOnlyList<LathePaint> Paint, IReadOnlyList<IReadOnlyList<Point2>> Cut, IReadOnlyList<IReadOnlyList<Point2>> Entry,
    IReadOnlyList<IReadOnlyList<Point2>> Rapid, IReadOnlyList<Point2> Extent)
{
    public static LatheProfileOperations None { get; } = new([], [], [], [], []);
}

/// <summary>
/// TORNO-PERFIL-01: meia seção do torno como as telas Torno-Trabalho e Torno-Operacao do quadro: contorno de fora (azul), furo
/// (verde), face (lilás), bruto tracejado; trechos escolhidos com início e fim, limites de Z tracejados e a área de corte. Clique num
/// trecho = GeometryClicked. CAM-TORNO-PADRAO-01: o que a operação escolhida cortou na cor dela e só a trajetória dela (corte azul,
/// entrada verde, rápido amarelo tracejado), como na fresa.
/// </summary>
public sealed partial class LatheProfileView : Control
{
    private static readonly Color Outside = Color.Parse("#4C9BE8");
    private static readonly Color Bore = Color.Parse("#6CC28A");
    private static readonly Color Face = Color.Parse("#C792EA");
    private static readonly Color Stock = Color.Parse("#8A939E");
    private static readonly Color Chosen = Color.Parse("#F08A24");
    private static readonly Color Limit = Color.Parse("#F5B26B");
    private static readonly IPen EndPen = new Pen(new SolidColorBrush(Color.Parse("#C3C8CE")), 1.5);
    private static readonly IPen ChosenPen = new Pen(new SolidColorBrush(Of(CamColors.Chosen)), 5, lineCap: PenLineCap.Round);
    private static readonly IPen HoverPen = new Pen(new SolidColorBrush(Of(CamColors.Hover)), 4, lineCap: PenLineCap.Round);
    private static readonly IPen AxisPen = new Pen(new SolidColorBrush(Color.Parse("#8A939E")), 1, new DashStyle([10, 4, 2, 4], 0));
    private static readonly IPen StockPen = new Pen(new SolidColorBrush(Stock), 1, new DashStyle([6, 4], 0));
    private static readonly IPen LimitPen = new Pen(new SolidColorBrush(Limit), 1, new DashStyle([4, 4], 0));
    private static readonly Color Cut = Of(ScenePalette.Realistic.FeedPath), Entry = Of(ScenePalette.Realistic.EntryPath), Rapid = Of(ScenePalette.Realistic.RapidPath);
    private static readonly IPen CutPen = new Pen(new SolidColorBrush(Cut), 1.5);
    private static readonly IPen EntryPen = new Pen(new SolidColorBrush(Entry), 2);
    private static readonly IPen RapidPen = new Pen(new SolidColorBrush(Rapid), 1.2, new DashStyle([5, 4], 0));
    private static readonly Color Chuck = Color.Parse("#6B6F78");
    private static readonly Color Gap = Color.Parse("#F5C04A");
    private static readonly Color Parting = Color.Parse("#E5534B");
    private static readonly Color DimColor = Color.Parse("#D6DAE0");
    private static readonly IPen DimPen = new Pen(new SolidColorBrush(DimColor), 1);
    private static readonly IPen DimGuide = new Pen(new SolidColorBrush(DimColor, 0.5), 1, new DashStyle([2, 3], 0));
    private static readonly Typeface Font = new("Inter");

    private LatheProfile? _outside, _bore, _face;
    private double? _stockR, _stockFront, _stockBack, _stockInnerR;
    // TORNO-PERFIL-02: castanha (frente e comprimento preso), folga mínima, cotas e faixa do sangramento
    private double? _chuckFront, _chuckLength, _clearance;
    private LatheSetupDims? _dims;
    private (double Front, double Back)? _parting;
    // TORNO-RESTO-01: faixas de resto da operação escolhida (hachura laranja; o lado da reta do alcance tracejado)
    private IReadOnlyList<LatheRestArea> _rest = [];
    private static readonly Color RestColor = Color.Parse("#F0A040");
    private static readonly IPen RestLinePen = new Pen(new SolidColorBrush(RestColor), 2, new DashStyle([3, 2], 0));
    private static readonly IPen RestHatchPen = new Pen(new SolidColorBrush(RestColor, 0.9), 1);
    private LatheProfileOperations _ops = LatheProfileOperations.None;
    private Color _chosen = Chosen;
    private LatheProfileSelection? _sel;
    private double _minX, _minY, _scale, _ox, _oy;
    private bool _mapped;

    /// <summary>CAM-GEOM-01: clique perto de um trecho (contorno de fora, furo ou faces), com as teclas apertadas.</summary>
    public event EventHandler<(LatheGeoItem Item, KeyModifiers Keys)>? GeometryClicked;

    /// <summary>Botão direito no desenho.</summary>
    public event EventHandler? MenuRequested;

    /// <summary>Trecho sob o mouse; null = nenhum.</summary>
    public event EventHandler<LatheGeoItem?>? GeometryHovered;

    private LatheGeometryList _geo = LatheGeometryList.Empty;
    private IReadOnlyList<LatheGeoItem> _marked = [];
    private LatheGeoItem? _hovered;

    public void SetGeometry(LatheGeometryList geometry)
    {
        _geo = geometry;
        InvalidateVisual();
    }

    /// <summary>Trechos escolhidos (laranja) e o que está sob o mouse (branco).</summary>
    public void SetMarks(IReadOnlyList<LatheGeoItem> chosen, LatheGeoItem? hovered)
    {
        (_marked, _hovered) = (chosen, hovered);
        InvalidateVisual();
    }

    public LatheProfileView()
    {
        Cursor = new Cursor(StandardCursorType.Hand);
    }

    public void Set(LatheProfile? outside, LatheProfile? bore, LatheProfile? face, LatheJobStock? stock, LatheProfileSelection? sel)
    {
        (_outside, _bore, _face, _sel) = (outside, bore, face, sel);
        _stockR = stock?.Diameter / 2;
        _stockInnerR = stock is { Tube: true, InnerDiameter: { } inner } ? inner / 2 : null;
        _stockFront = stock?.FaceZ ?? outside?.Start.X;
        _stockBack = stock?.Length is { } len && _stockFront is { } f ? f - len : outside?.End.X;
        InvalidateVisual();
    }

    /// <summary>CAM-TORNO-PADRAO-01: regiões pintadas e trajetórias a mostrar; <paramref name="chosen"/> é a cor da operação escolhida.</summary>
    public void SetOperations(LatheProfileOperations operations, uint? chosen)
    {
        (_ops, _chosen) = (operations, chosen is { } c ? Of(c) : Chosen);
        InvalidateVisual();
    }

    private static Color Of(uint rgb) => Color.FromUInt32(0xFF000000 | rgb);

    /// <summary>
    /// TORNO-PERFIL-02: castanha (cinza, altura ilustrativa) da frente até o comprimento preso (sem ele, até o fim do bruto), folga
    /// mínima em âmbar na frente dela, cotas (peça, bruto com o "+ na face", Ø maior e Ø do bruto) e a faixa do sangramento. Nada
    /// inventado: o que falta não é desenhado.
    /// </summary>
    public void SetSetup(LatheFixation? fixation, LatheSetupDims? dims, (double Front, double Back)? parting)
    {
        _chuckFront = fixation?.ChuckFrontZ;
        _chuckLength = fixation?.GripLength;
        _clearance = fixation?.ChuckFrontZ is null ? null : fixation.MinClearance;
        (_dims, _parting) = (dims, parting);
        InvalidateVisual();
    }

    /// <summary>TORNO-RESTO-01: resto da operação escolhida (vazio = nada).</summary>
    public void SetRest(IReadOnlyList<LatheRestArea> rest)
    {
        _rest = rest;
        InvalidateVisual();
    }

    /// <summary>Altura ilustrativa da castanha acima do bruto (não é medida).</summary>
    private double ChuckHeight(double r) => Math.Max(r * 0.35, 4);

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (e.GetCurrentPoint(this).Properties.IsRightButtonPressed && _geo.Items.Count > 0)
        {
            MenuRequested?.Invoke(this, EventArgs.Empty);
            return;
        }

        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed && HitAt(e.GetPosition(this)) is { } hit)
        {
            GeometryClicked?.Invoke(this, (hit, e.KeyModifiers));
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        LatheGeoItem? hit = HitAt(e.GetPosition(this));
        if (hit?.Key != _hovered?.Key)
        {
            GeometryHovered?.Invoke(this, hit);
        }
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        GeometryHovered?.Invoke(this, null);
    }

    /// <summary>Trecho mais perto do ponto da tela, a até 8 pixels.</summary>
    private LatheGeoItem? HitAt(Point at)
    {
        if (!_mapped)
        {
            return null;
        }

        var world = new Point2(_minX + ((at.X - _ox) / _scale), _minY + ((Bounds.Height - _oy - at.Y) / _scale));
        return _geo.Items.Where(i => i.Line is not null).Select(i => (Item: i, Distance: Distance(i.Line!.Value, world)))
            .Where(x => x.Distance < 8 / _scale).OrderBy(x => x.Distance).Select(x => x.Item).FirstOrDefault();
    }

    /// <summary>Meio do trecho na tela, para os testes clicarem nele.</summary>
    public Point? PointOn(string key)
    {
        if (!_mapped || _geo.Find(key)?.Line is not { } line)
        {
            return null;
        }

        List<Point2> points = [.. line.Sample(0.02)];
        Point2 m = points.Count > 2 ? points[points.Count / 2] : line.Start + ((line.End - line.Start) * 0.5);
        return new Point(_ox + ((m.X - _minX) * _scale), Bounds.Height - _oy - ((m.Y - _minY) * _scale));
    }

    private static double Distance(Segment2 s, Point2 p)
    {
        double best = double.MaxValue;
        Point2 a = s.Start;
        foreach (Point2 b in s.Sample(0.02).Skip(1))
        {
            Point2 d = b - a;
            double t = Math.Clamp((p - a).Dot(d) / Math.Max(d.Dot(d), 1e-12), 0, 1);
            best = Math.Min(best, p.DistanceTo(a + (d * t)));
            a = b;
        }

        return best;
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        _mapped = false;
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        var pts = new List<Point2>();
        foreach (LatheProfile? p in new[] { _outside, _bore, _face })
        {
            if (p is not null)
            {
                pts.AddRange(p.Segments.SelectMany(s => s.Sample(0.05)));
            }
        }

        pts.AddRange(_ops.Extent);
        if (_stockR is { } sr && _stockFront is { } sf && _stockBack is { } sb)
        {
            pts.Add(new Point2(sf, sr));
            pts.Add(new Point2(sb, sr));
        }

        if (pts.Count == 0)
        {
            return;
        }

        double rTop = _stockR ?? pts.Max(p => p.Y);
        if (ChuckBox(rTop) is { } box)
        {
            pts.Add(box.A);
            pts.Add(box.B);
        }

        pts.Add(new Point2(pts.Max(p => p.X), 0));
        double minX = pts.Min(p => p.X), maxX = pts.Max(p => p.X), minY = Math.Min(0, pts.Min(p => p.Y)), maxY = pts.Max(p => p.Y);
        double w = Math.Max(maxX - minX, 1e-6), h = Math.Max(maxY - minY, 1e-6);
        const double margin = 40;
        var legend = LegendLayout(rTop, out double legendHeight);
        double topMargin = Math.Max(margin, legendHeight + (ChuckBox(rTop) is not null ? 26 : 8)); // espaço da legenda e do rótulo da castanha
        if (Inspecting)
        {
            topMargin += 30; // e das cotas em cima da peça
        }

        if (Math.Abs(legendHeight - _legendHeight) > 0.5)
        {
            _legendHeight = legendHeight;
            Avalonia.Threading.Dispatcher.UIThread.Post(() => LegendResized?.Invoke(_legendHeight));
        }

        double bottomMargin = HasLengthDims ? 76 : margin; // as cotas de comprimento ficam embaixo do eixo
        double scale = Math.Min((Bounds.Width - (2 * margin)) / w, (Bounds.Height - topMargin - bottomMargin) / h);
        if (scale <= 0 || double.IsNaN(scale) || double.IsInfinity(scale))
        {
            return;
        }

        double ox = (Bounds.Width - (w * scale)) / 2, oy = bottomMargin + ((Bounds.Height - topMargin - bottomMargin - (h * scale)) / 2);
        (_minX, _minY, _scale, _ox, _oy, _mapped) = (minX, minY, scale, ox, oy, true);
        Point Map(Point2 p) => new(ox + ((p.X - minX) * scale), Bounds.Height - oy - ((p.Y - minY) * scale));

        // eixo (linha de centro)
        Point a0 = Map(new Point2(minX, 0)), a1 = Map(new Point2(maxX, 0));
        context.DrawLine(AxisPen, new Point(a0.X - 16, a0.Y), new Point(a1.X + 16, a1.Y));

        // área de corte (embaixo de tudo)
        if (_sel?.Area is { Count: > 2 } area)
        {
            context.DrawGeometry(new SolidColorBrush(_chosen, 0.18), null, Poly([.. area.Select(Map)], true));
        }

        if (_stockR is { } r && _stockFront is { } front && _stockBack is { } back)
        {
            context.DrawGeometry(null, StockPen, Poly([Map(new Point2(front, 0)), Map(new Point2(front, r)), Map(new Point2(back, r)), Map(new Point2(back, 0))], false));
            if (_stockInnerR is { } ri)
            {
                context.DrawLine(StockPen, Map(new Point2(front, ri)), Map(new Point2(back, ri)));
            }
        }

        // TORNO-PERFIL-02: faixa do sangramento, folga e castanha (embaixo dos contornos)
        if (_parting is { } cut && _stockR is { } pr)
        {
            context.FillRectangle(new SolidColorBrush(Parting, 0.4), new Rect(Map(new Point2(cut.Back, pr)), Map(new Point2(cut.Front, _stockInnerR ?? 0))));
        }

        if (ChuckBox(rTop) is { } jaw)
        {
            if (_clearance is { } gap && gap > 0)
            {
                context.FillRectangle(new SolidColorBrush(Gap, 0.35), new Rect(Map(new Point2(jaw.B.X, jaw.B.Y)), Map(new Point2(jaw.B.X + gap, 0))));
            }

            context.FillRectangle(new SolidColorBrush(Chuck), new Rect(Map(jaw.A), Map(jaw.B)));
            Point label = Map(new Point2(jaw.A.X, jaw.B.Y));
            Label(context, $"castanha · frente Z{Fmt(jaw.B.X)}" + (_clearance is { } cl ? $" · folga {Fmt(cl)}" : ""), new Point(label.X, label.Y - 16), Color.Parse("#C3C8CE"));
        }

        // peça cheia em cinza entre o furo (ou o eixo) e o contorno de fora
        if (_outside is { } o)
        {
            var body = o.Segments.SelectMany(s => s.Sample(0.05)).ToList();
            body.Add(new Point2(o.End.X, 0));
            body.Add(new Point2(o.Start.X, 0));
            context.DrawGeometry(new SolidColorBrush(Color.Parse("#3A4048")), null, Poly([.. body.Select(Map)], true));
            if (_bore is { } bo)
            {
                var hole = bo.Segments.SelectMany(s => s.Sample(0.05)).ToList();
                hole.Add(new Point2(bo.End.X, 0));
                hole.Add(new Point2(bo.Start.X, 0));
                context.DrawGeometry(new SolidColorBrush(Color.Parse("#24272D")), null, Poly([.. hole.Select(Map)], true));
            }
        }

        // volume tirado, por baixo dos contornos
        foreach (IGrouping<uint, LathePaint> g in _ops.Paint.Where(p => p.Filled).GroupBy(p => p.Color))
        {
            context.DrawGeometry(new SolidColorBrush(Of(g.Key), 0.55), null, Many(g.Select(p => p.Points), Map, closed: true));
        }

        DrawContour(context, _outside, Outside, Map);
        DrawContour(context, _bore, Bore, Map);
        DrawContour(context, _face, Face, Map);
        foreach (LatheGeoItem end in _geo.Items.Where(i => i.Contour is null && i.Line is not null))
        {
            // face da frente ou de trás que o desenho não traz: fina, para dar para clicar
            context.DrawGeometry(null, EndPen, Poly([.. end.Line!.Value.Sample(0.05).Select(Map)], false));
        }

        if (_sel is { } sel && (sel.Kind == LatheContourKind.Bore ? _bore : _outside) is { } c && sel.From >= 1 && sel.To <= c.Segments.Count && sel.From <= sel.To)
        {
            var chosen = c.Segments.Skip(sel.From - 1).Take(sel.To - sel.From + 1).SelectMany(s => s.Sample(0.05)).ToList();
            context.DrawGeometry(null, new Pen(new SolidColorBrush(_chosen), 4), Poly([.. chosen.Select(Map)], false));
            Dot(context, Map(chosen[0]), "início", _chosen);
            Dot(context, Map(chosen[^1]), "fim", _chosen);
            foreach ((double? z, string name) in new[] { (sel.ZFront, "Z frente"), (sel.ZBack, "Z trás") })
            {
                if (z is { } zv)
                {
                    Point top = Map(new Point2(zv, maxY)), bottom = Map(new Point2(zv, 0));
                    context.DrawLine(LimitPen, new Point(top.X, top.Y - 18), bottom);
                    Label(context, $"{name} {Fmt(zv)}", new Point(top.X, top.Y - 34), Limit, center: true);
                }
            }
        }

        // superfície que a operação deixou, na cor dela, e a trajetória por cima
        foreach (IGrouping<uint, LathePaint> g in _ops.Paint.Where(p => !p.Filled).GroupBy(p => p.Color))
        {
            context.DrawGeometry(null, new Pen(new SolidColorBrush(Of(g.Key)), 5, lineCap: PenLineCap.Round), Many(g.Select(p => p.Points), Map, closed: false));
        }

        // com cota na tela a trajetória fica apagada: as duas são linhas finas azuis e a medida se perdia no meio dos passes
        using (context.PushOpacity(_cotas.Count > 0 ? 0.22 : 1))
        {
            context.DrawGeometry(null, CutPen, Many(_ops.Cut, Map, closed: false));
            context.DrawGeometry(null, RapidPen, Many(_ops.Rapid, Map, closed: false));
            context.DrawGeometry(null, EntryPen, Many(_ops.Entry, Map, closed: false));
        }

        foreach (LatheGeoItem item in _marked)
        {
            Mark(item, ChosenPen);
        }

        if (_hovered is not null)
        {
            Mark(_hovered, HoverPen);
        }

        void Mark(LatheGeoItem item, IPen pen)
        {
            if (item.Line is { } line)
            {
                context.DrawGeometry(null, pen, Poly([.. line.Sample(0.05).Select(Map)], false));
            }
        }

        foreach (LatheRestArea restArea in _rest)
        {
            DrawRest(context, restArea, Map);
        }

        DrawDims(context, Map, maxY);
        DrawInspect(context, Map);

        // legenda numa faixa no alto, à esquerda (à direita fica o botão 3D); quebra a linha quando não cabe
        foreach ((string text, Color color, Point at) in legend)
        {
            context.FillRectangle(new SolidColorBrush(color), new Rect(at.X, at.Y + 3, 10, 10), 2);
            Label(context, text, new Point(at.X + 16, at.Y), Color.Parse("#C3C8CE"));
        }
    }

    /// <summary>Itens da legenda com a posição de cada um; <paramref name="height"/> = altura ocupada pela faixa.</summary>
    private List<(string Text, Color Color, Point At)> LegendLayout(double rTop, out double height)
    {
        bool jawShown = ChuckBox(rTop) is not null;
        var list = new List<(string, Color, Point)>();
        double x = 12, y = 10, right = Bounds.Width - 90;
        foreach ((string text, Color color, bool show) in new[]
        {
            ("contorno de fora", Outside, _outside is not null), ("furo", Bore, _bore is not null), ("face", Face, _face is not null),
            (_stockInnerR is null ? "bruto (barra)" : "bruto (tubo)", Stock, _stockR is not null),
            ("castanha (altura ilustrativa)", Chuck, jawShown), ($"folga mínima {(_clearance is { } g ? Fmt(g) : "")} mm", Gap, jawShown && _clearance is > 0),
            ("faixa do sangramento", Parting, _parting is not null && _stockR is not null),
            ("resto (a pastilha não alcança)", RestColor, _rest.Count > 0),
            ("corte", Cut, _ops.Cut.Count > 0), ("entrada", Entry, _ops.Entry.Count > 0), ("rápido", Rapid, _ops.Rapid.Count > 0),
        })
        {
            if (!show)
            {
                continue;
            }

            double w = 16 + (text.Length * 6.6) + 14; // largura aproximada (fonte 12)
            if (x > 12 && x + w > right)
            {
                x = 12;
                y += 18;
            }

            list.Add((text, color, new Point(x, y)));
            x += w;
        }

        height = list.Count == 0 ? 0 : y + 18;
        return list;
    }

    private bool HasLengthDims => _dims is { PartLength: not null } or { StockLength: not null };

    /// <summary>Castanha: da frente até o comprimento preso (ou até o fim do bruto), acima do bruto. Null sem a frente.</summary>
    private (Point2 A, Point2 B)? ChuckBox(double rTop)
    {
        if (_chuckFront is not { } front)
        {
            return null;
        }

        double back = _chuckLength is { } len ? front - len : _stockBack ?? front - 10;
        return (new Point2(back, rTop + ChuckHeight(rTop)), new Point2(front, rTop));
    }

    /// <summary>Cotas: comprimento da peça e do bruto embaixo do eixo; Ø maior da peça e Ø do bruto como linhas verticais.</summary>
    private void DrawDims(DrawingContext context, Func<Point2, Point> map, double maxY)
    {
        if (_dims is not { } d)
        {
            return;
        }

        double axisY = map(new Point2(0, 0)).Y;
        if (d.PartLength is { } pl && _outside is { } o)
        {
            DimLine(context, map(new Point2(o.Start.X - pl, 0)).X, map(new Point2(o.Start.X, 0)).X, axisY + 24, $"{Fmt(pl)} (peça)");
        }

        if (d.StockLength is { } sl && _stockFront is { } sf)
        {
            string extra = d.FaceExtra is { } e && Math.Abs(e) > 5e-4 ? $", {(e > 0 ? "+" : "")}{Fmt(e)} na face" : "";
            DimLine(context, map(new Point2(sf - sl, 0)).X, map(new Point2(sf, 0)).X, axisY + 54, $"{Fmt(sl)} (bruto{extra})");
        }

        if (d.MaxDiameter is { } md && _outside is { } part)
        {
            // na metade do trecho de maior raio
            Segment2 seg = part.Segments.OrderByDescending(s => Math.Max(s.Start.Y, s.End.Y)).First();
            double z = (seg.Start.X + seg.End.X) / 2;
            Point top = map(new Point2(z, md / 2)), bottom = map(new Point2(z, 0));
            context.DrawLine(DimGuide, top, bottom);
            Label(context, "Ø" + Fmt(md), new Point(top.X + 4, (top.Y + bottom.Y) / 2), DimColor);
        }

        if (d.StockDiameter is { } sd && _stockBack is { } sb)
        {
            double z = sb + Math.Min(4, (_stockFront ?? sb) - sb);
            Point top = map(new Point2(z, sd / 2)), bottom = map(new Point2(z, 0));
            context.DrawLine(DimGuide, top, bottom);
            Label(context, "Ø" + Fmt(sd), new Point(top.X + 4, (top.Y + bottom.Y) / 2 - 14), DimColor);
        }
    }

    private static void DimLine(DrawingContext context, double x0, double x1, double y, string text)
    {
        context.DrawLine(DimPen, new Point(x0, y), new Point(x1, y));
        context.DrawLine(DimPen, new Point(x0, y - 5), new Point(x0, y + 5));
        context.DrawLine(DimPen, new Point(x1, y - 5), new Point(x1, y + 5));
        Label(context, text, new Point((x0 + x1) / 2, y + 3), DimColor, center: true);
    }

    private static void DrawContour(DrawingContext context, LatheProfile? p, Color color, Func<Point2, Point> map)
    {
        if (p is null)
        {
            return;
        }

        var pen = new Pen(new SolidColorBrush(color), 2.5);
        context.DrawGeometry(null, pen, Poly([.. p.Segments.SelectMany(s => s.Sample(0.05)).Select(map)], false));
    }

    private static void Dot(DrawingContext context, Point at, string text, Color color)
    {
        context.DrawEllipse(new SolidColorBrush(color), null, at, 6, 6);
        Label(context, text, new Point(at.X, at.Y - 24), Limit, center: true);
    }

    private static void Label(DrawingContext context, string text, Point at, Color color, bool center = false)
    {
        var ft = new FormattedText(text, System.Globalization.CultureInfo.GetCultureInfo("pt-BR"), FlowDirection.LeftToRight, Font, 11, new SolidColorBrush(color));
        context.DrawText(ft, center ? new Point(at.X - (ft.Width / 2), at.Y) : at);
    }

    private static string Fmt(double v) => (Math.Abs(v) < 5e-4 ? 0 : v).ToString("0.##", System.Globalization.CultureInfo.GetCultureInfo("pt-BR")).Replace("-", "−", StringComparison.Ordinal);

    /// <summary>Várias linhas (ou áreas) num desenho só.</summary>
    private static StreamGeometry Many(IEnumerable<IReadOnlyList<Point2>> lines, Func<Point2, Point> map, bool closed)
    {
        var geometry = new StreamGeometry();
        using StreamGeometryContext g = geometry.Open();
        g.SetFillRule(FillRule.NonZero);
        foreach (IReadOnlyList<Point2> line in lines.Where(l => l.Count > 1))
        {
            g.BeginFigure(map(line[0]), closed);
            foreach (Point2 p in line.Skip(1))
            {
                g.LineTo(map(p));
            }

            g.EndFigure(closed);
        }

        return geometry;
    }

    private static StreamGeometry Poly(List<Point> points, bool closed)
    {
        var geometry = new StreamGeometry();
        if (points.Count < 2)
        {
            return geometry;
        }

        using (StreamGeometryContext g = geometry.Open())
        {
            g.BeginFigure(points[0], closed);
            for (int i = 1; i < points.Count; i++)
            {
                g.LineTo(points[i]);
            }

            g.EndFigure(closed);
        }

        return geometry;
    }

    /// <summary>Resto: preenchimento leve, hachura a 45° recortada no polígono e a reta do alcance (último → primeiro ponto) tracejada.</summary>
    private static void DrawRest(DrawingContext context, LatheRestArea area, Func<Point2, Point> map)
    {
        if (area.Polygon.Count < 3)
        {
            return;
        }

        Point[] pts = [.. area.Polygon.Select(map)];
        Geometry poly = Poly([.. pts], true);
        context.DrawGeometry(new SolidColorBrush(RestColor, 0.2), null, poly);
        double minX = pts.Min(p => p.X), maxX = pts.Max(p => p.X), minY = pts.Min(p => p.Y), maxY = pts.Max(p => p.Y);
        using (context.PushGeometryClip(poly))
        {
            for (double x = minX - (maxY - minY); x < maxX; x += 6)
            {
                context.DrawLine(RestHatchPen, new Point(x, maxY), new Point(x + (maxY - minY), minY));
            }
        }

        context.DrawLine(RestLinePen, pts[^1], pts[0]);
    }
}
