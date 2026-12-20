using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Media;
using CncStudio.Core.Execution;
using CncStudio.Core.Setup;
using CncStudio.Core.Simulation;

namespace CncStudio.App.Setup;

/// <summary>
/// SETUP-DESK-01 S2: desenho com cotas do Setup de Usinagem (aba "Cotas"). Torno: vista de frente da barra (Z na horizontal, eixo
/// no meio, face à direita). Fresa: planta (XY) e frente (XZ) lado a lado. Cota com cadeado = vem do programa (BRUTO); cota laranja =
/// editável: clicar leva ao campo dela (<see cref="CotaClicked"/>). Campo vazio vira "?" (nada suposto).
/// </summary>
public sealed class SetupDrawing : Control
{
    private readonly List<(Rect Box, string Key)> _hits = [];
    private double _scale;

    /// <summary>Bruto em edição (o painel muda os valores e chama <see cref="Refresh"/>).</summary>
    public SetupStock? Stock { get; set; }

    public MachineKind Machine { get; set; } = MachineKind.Mill;

    /// <summary>Medidas do bruto vêm do programa (cadeado) ou do cálculo automático: cotas não editáveis.</summary>
    public bool Locked { get; set; }

    /// <summary>S3: fixação em edição (null = sem fixação). A posição sai do bruto, como ao salvar.</summary>
    public SetupFixture? Fixture { get; set; }

    /// <summary>Chaves dos campos sem valor (desenhados com "?").</summary>
    public IReadOnlySet<string> Missing { get; set; } = new HashSet<string>();

    /// <summary>Cota clicada: chave do campo (diameter, inner, width, depth, height, top, x, y).</summary>
    public event Action<string>? CotaClicked;

    /// <summary>Escala do desenho na tela: pixels por mm (0 = nada desenhado).</summary>
    public double Scale => _scale;

    public void Refresh() => InvalidateVisual();

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Point p = e.GetPosition(this);
        foreach ((Rect box, string key) in _hits)
        {
            if (box.Inflate(3).Contains(p))
            {
                CotaClicked?.Invoke(key);
                e.Handled = true;
                return;
            }
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        Point p = e.GetPosition(this);
        bool over = _hits.Any(h => h.Box.Inflate(3).Contains(p));
        Cursor = over ? new Cursor(StandardCursorType.Hand) : Cursor.Default;
    }

    public override void Render(DrawingContext dc)
    {
        _hits.Clear();
        _scale = 0;
        if (Stock is not { } s || Bounds.Width < 80 || Bounds.Height < 80)
        {
            return;
        }

        var pal = new Palette(this);
        if (Machine == MachineKind.Lathe)
        {
            RenderLathe(dc, s, pal);
        }
        else
        {
            RenderMill(dc, s, pal);
        }
    }

    // ───────────────────────── Torno ─────────────────────────

    private void RenderLathe(DrawingContext dc, SetupStock s, Palette pal)
    {
        double length = Math.Max(1, s.Height);
        double outer = s.Kind switch
        {
            SetupStockKind.Prism => Math.Max(s.Width, s.Depth),
            SetupStockKind.Hexagon => s.Width / Math.Cos(Math.PI / 6),
            _ => s.Diameter,
        };
        outer = Math.Max(1, outer);
        double face = s.Top;
        // o Z0 entra na vista quando a face fica perto dele (sobra para facear)
        double zMin = s.Z;
        double zMax = Math.Max(face, 0);
        if (face < 0 && -face < length)
        {
            zMax = 0;
        }

        // placa (mesmas contas da simulação, SceneMeshes.LatheChuck): corpo atrás da barra, castanhas no comprimento preso
        SetupFixture? chuck = Fixture is { Kind: SetupFixtureKind.ThreeJawChuck } fc ? fc : null;
        double rBar = outer / 2;
        double chuckR = chuck is null ? 0 : Math.Max(chuck.Width / 2, rBar * 1.3);
        double chuckL = chuck is null ? 0 : Math.Max(1, chuck.Height);
        double grip = chuck?.GripLength is > 0 and { } held ? Math.Min(held, length) : Math.Clamp(Math.Clamp(length * 0.18, 5, 25), 1, length);
        double jawLen = chuck is null ? 0 : Math.Max(chuck.JawThickness * 1.6, (chuckR - rBar) * 0.6);
        if (chuck is not null)
        {
            zMin -= chuckL;
            outer = Math.Max(outer, 2 * chuckR);
        }

        Rect area = new(40, 92, Bounds.Width - 40 - 120, Bounds.Height - 92 - 70);
        double span = Math.Max(1, zMax - zMin);
        _scale = Math.Min(area.Width / span, area.Height / outer);
        double cx = area.X + (area.Width - span * _scale) / 2;
        double cy = area.Y + area.Height / 2;
        double Sx(double z) => cx + (z - zMin) * _scale;
        double Sy(double x) => cy - x * _scale;

        Title(dc, pal, new Point(16, 18), "Vista de frente", "barra no eixo Z, face à direita");

        // eixo (traço e ponto)
        var axisPen = new Pen(pal.Muted, 1, new DashStyle([10, 3, 2, 3], 0));
        dc.DrawLine(axisPen, new Point(area.X - 30, cy), new Point(area.Right + 110, cy));
        Text(dc, "eixo", new Point(area.Right + 106, cy - 18), pal.Muted, 11, TextAlignment.Right);

        double r = rBar;
        if (chuck is not null)
        {
            var chuckRect = new Rect(new Point(Sx(s.Z - chuckL), Sy(chuckR)), new Point(Sx(s.Z), Sy(-chuckR)));
            dc.DrawRectangle(pal.FixtureFill, new Pen(pal.FixtureEdge, 1.2), chuckRect, 3, 3);
            Text(dc, "placa", new Point(chuckRect.Center.X, chuckRect.Bottom - 22), pal.Secondary, 11, TextAlignment.Center);
            TagAt(dc, pal, new Point(chuckRect.Center.X, chuckRect.Bottom + 18), "Ø" + Label("fix.width", chuck.Width), "fix.width");
        }

        var body = new Rect(new Point(Sx(s.Z), Sy(r)), new Point(Sx(face), Sy(-r)));
        var fill = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops = { new GradientStop(pal.BarLight, 0), new GradientStop(pal.BarMid, 0.45), new GradientStop(pal.BarDark, 1) },
        };
        dc.DrawRectangle(fill, new Pen(pal.BarEdge, 1.2), body);
        if (s.Kind == SetupStockKind.Hexagon)
        {
            // sextavado de lado: aresta entre faces a 1/4 e 3/4 da altura visível
            double k = s.Width / 2;
            dc.DrawLine(new Pen(pal.BarEdge, 1), new Point(body.Left, Sy(k / 2)), new Point(body.Right, Sy(k / 2)));
            dc.DrawLine(new Pen(pal.BarEdge, 1), new Point(body.Left, Sy(-k / 2)), new Point(body.Right, Sy(-k / 2)));
        }

        if (s.Kind == SetupStockKind.Tube && s.InnerDiameter > 0)
        {
            double ri = s.InnerDiameter / 2;
            var hidden = new Pen(pal.BarEdge, 1, new DashStyle([6, 4], 0));
            dc.DrawLine(hidden, new Point(body.Left, Sy(ri)), new Point(body.Right, Sy(ri)));
            dc.DrawLine(hidden, new Point(body.Left, Sy(-ri)), new Point(body.Right, Sy(-ri)));
        }

        if (chuck is not null)
        {
            // castanhas em cima e embaixo, no comprimento preso
            foreach (double sign in new[] { 1.0, -1.0 })
            {
                var jaw = new Rect(new Point(Sx(s.Z), Sy(sign * r)), new Point(Sx(s.Z + grip), Sy(sign * (r + jawLen))));
                dc.DrawRectangle(pal.JawFill, new Pen(pal.FixtureEdge, 1), jaw);
            }

            double yGrip = Sy(r + jawLen) - 22;
            string gripText = chuck.GripLength is null ? "≈" + Num(grip) : Label("fix.grip", grip);
            Cota(dc, pal, new Point(Sx(s.Z), yGrip), new Point(Sx(s.Z + grip), yGrip), gripText, "fix.grip", horizontal: true);
            Text(dc, chuck.GripLength is null ? "preso (estimado)" : "preso", new Point(Sx(s.Z), yGrip - 32), pal.Secondary, 11);
            Text(dc, "balanço " + Num(length - grip), new Point((Sx(s.Z + grip) + Sx(face)) / 2, Sy(-r) + 4), pal.Secondary, 11, TextAlignment.Center);
            if (chuck.Tailstock == true)
            {
                // contraponto: ponta encostada no centro da face
                double tip = Sx(face), h = Math.Max(8, r * _scale * 0.6);
                dc.DrawGeometry(pal.FixtureFill, new Pen(pal.FixtureEdge, 1.2), Polygon([new Point(tip, cy), new Point(tip + h * 1.4, cy - h), new Point(tip + h * 1.4, cy + h)]));
                Text(dc, "contraponto", new Point(tip + 4, cy - h - 18), pal.Secondary, 11);
            }
        }

        // Z0 e X0
        var zeroPen = new Pen(pal.Action, 1.2, new DashStyle([5, 4], 0));
        dc.DrawLine(zeroPen, new Point(Sx(0), area.Y - 20), new Point(Sx(0), area.Bottom + 10));
        Text(dc, "Z0", new Point(Sx(0) - 6, area.Y - 38), pal.Action, 12, TextAlignment.Right);
        dc.DrawEllipse(null, new Pen(pal.Action, 1.5), new Point(Sx(0), cy), 5, 5);
        Text(dc, "X0", new Point(Sx(0) + 8, cy + 6), pal.Action, 12);

        // cotas: comprimento embaixo, diâmetro (ou medida) à direita, sobra na face em cima
        double below = Math.Max(body.Bottom, chuck is null ? 0 : Sy(-chuckR) + 30) + 30;
        Cota(dc, pal, new Point(body.Left, below), new Point(body.Right, below), Label("height", s.Height), "height", horizontal: true);
        double right = Math.Max(body.Right, Sx(0)) + 56 + (chuck?.Tailstock == true ? Math.Max(8, r * _scale * 0.6) * 1.4 : 0);
        (string key, double value, string prefix) = s.Kind switch
        {
            SetupStockKind.Prism => ("width", s.Width, ""),
            SetupStockKind.Hexagon => ("width", s.Width, "sext. "),
            _ => ("diameter", s.Diameter, "Ø"),
        };
        Cota(dc, pal, new Point(right, Sy(r)), new Point(right, Sy(-r)), prefix + Label(key, value), key, horizontal: false);
        if (s.Kind == SetupStockKind.Tube)
        {
            double ri = s.InnerDiameter / 2;
            double x = body.Right - Math.Min(40, body.Width / 3);
            Cota(dc, pal, new Point(x, Sy(ri)), new Point(x, Sy(-ri)), "Ø" + Label("inner", s.InnerDiameter), "inner", horizontal: false);
        }

        if (s.Kind == SetupStockKind.Prism && Math.Abs(s.Depth - s.Width) > 1e-6)
        {
            Text(dc, $"seção {Label("width", s.Width)} × {Label("depth", s.Depth)}", new Point(body.Left + 8, body.Top + 6), pal.Primary, 12);
        }

        double top = body.Top - 26;
        if (Math.Abs(face) < 1e-6)
        {
            TagAt(dc, pal, new Point(body.Right, top), "face em Z0", "top");
        }
        else
        {
            Cota(dc, pal, new Point(Sx(0), top), new Point(Sx(face), top), Label("top", Math.Abs(face)), "top", horizontal: true);
            Text(dc, face > 0 ? "sobra na face" : "face antes do Z0", new Point(Math.Min(Sx(0), Sx(face)) - 26, top - 8), pal.Secondary, 11, TextAlignment.Right);
        }
    }

    // ───────────────────────── Fresa ─────────────────────────

    private void RenderMill(DrawingContext dc, SetupStock s, Palette pal)
    {
        // caixa do bruto no programa (os três eixos)
        double r = s.Diameter / 2;
        double hexR = s.Width / 2 / Math.Cos(Math.PI / 6);
        (double x0, double x1, double y0, double y1, double z0, double z1) = s.Kind switch
        {
            SetupStockKind.Prism => (s.X, s.X + s.Width, s.Y, s.Y + s.Depth, s.Z, s.Top),
            SetupStockKind.Hexagon => (s.X - hexR, s.X + hexR, s.Y - s.Width / 2, s.Y + s.Width / 2, s.Z, s.Top),
            _ when s.IsLying && s.Axis == SetupAxis.Y => (s.X - r, s.X + r, s.Y, s.Y + s.Height, s.Z - r, s.Z + r),
            _ when s.IsLying => (s.X, s.X + s.Height, s.Y - r, s.Y + r, s.Z - r, s.Z + r),
            _ => (s.X - r, s.X + r, s.Y - r, s.Y + r, s.Z, s.Top),
        };
        // a vista inclui o zero do programa quando ele está perto do bruto (ver onde o bruto fica em relação ao zero)
        double size = Math.Max(x1 - x0, Math.Max(y1 - y0, z1 - z0));
        bool showOrigin = Math.Max(Math.Abs(x0 + x1), Math.Abs(y0 + y1)) / 2 < 2 * size;
        bool showZ0 = Math.Abs(z0 + z1) / 2 < 2 * size;
        double vx0 = showOrigin ? Math.Min(x0, 0) : x0, vx1 = showOrigin ? Math.Max(x1, 0) : x1;
        double vy0 = showOrigin ? Math.Min(y0, 0) : y0, vy1 = showOrigin ? Math.Max(y1, 0) : y1;
        double vz0 = showZ0 ? Math.Min(z0, 0) : z0, vz1 = showZ0 ? Math.Max(z1, 0) : z1;
        // S3: a fixação entra na vista (centrada no bruto, topo no fundo do bruto; morsa com os mordentes por cima da base)
        SetupFixture? fix = Fixture;
        (double fcx, double fcy, double fBottom) = FixtureStep.Anchor(s);
        double fDepth = fix is { Kind: SetupFixtureKind.ThreeJawChuck } ? fix.Width : fix?.Depth ?? 0;
        double viseJaw = fix is { Kind: SetupFixtureKind.Vise } ? Math.Min(fix.JawThickness, fDepth / 4) : 0;
        if (fix is not null)
        {
            double a = fix.Rotation * Math.PI / 180;
            double ex = Math.Abs(Math.Cos(a)) * fix.Width / 2 + Math.Abs(Math.Sin(a)) * fDepth / 2;
            double ey = Math.Abs(Math.Sin(a)) * fix.Width / 2 + Math.Abs(Math.Cos(a)) * fDepth / 2;
            (vx0, vx1, vy0, vy1) = (Math.Min(vx0, fcx - ex), Math.Max(vx1, fcx + ex), Math.Min(vy0, fcy - ey), Math.Max(vy1, fcy + ey));
            (vz0, vz1) = (Math.Min(vz0, fBottom - fix.Height), Math.Max(vz1, fBottom + viseJaw));
        }

        double wx = Math.Max(1, vx1 - vx0);
        double wy = Math.Max(1, vy1 - vy0);
        double wz = Math.Max(1, vz1 - vz0);

        const double left = 64, right = 70, gap = 120;
        // S5: com a faixa Conferência a área fica mais baixa em 1280×720; as folgas das cotas encolhem para o desenho não sumir
        double k = Bounds.Height < 420 ? 0.7 : 1;
        double top = 80 * k, bottom = 60 * k, gapV = 124 * k;
        // painel estreito (ao lado do editor): planta em cima e frente embaixo; largo: lado a lado
        bool stacked = Bounds.Width < 760;
        double planLeft, planTop, frontLeft, frontTop;
        if (stacked)
        {
            double full = Bounds.Width - left - right;
            double avail = Bounds.Height - top - bottom - gapV;
            _scale = Math.Max(0.05, Math.Min(full / wx, avail / (wy + wz)));
            double used = (wy + wz) * _scale + gapV;
            planLeft = frontLeft = left + (full - wx * _scale) / 2;
            planTop = top + (Bounds.Height - top - bottom - used) / 2;
            frontTop = planTop + wy * _scale + gapV;
        }
        else
        {
            double half = (Bounds.Width - left - right - gap) / 2;
            double avail = Bounds.Height - top - bottom;
            _scale = Math.Max(0.05, Math.Min(half / wx, avail / Math.Max(wy, wz)));
            planLeft = left + (half - wx * _scale) / 2;
            planTop = top + (avail - wy * _scale) / 2;
            frontLeft = left + half + gap + (half - wx * _scale) / 2;
            frontTop = top + (avail - wz * _scale) / 2;
        }

        double PX(double x) => planLeft + (x - vx0) * _scale;
        double PY(double y) => planTop + (vy1 - y) * _scale;
        double FX(double x) => frontLeft + (x - vx0) * _scale;
        double FZ(double z) => frontTop + (vz1 - z) * _scale;

        Title(dc, pal, new Point(16, stacked ? Math.Max(18, planTop - 58) : 18), "Planta", "vista de cima (XY)");
        Title(dc, pal, stacked ? new Point(16, frontTop - 72) : new Point(left + (Bounds.Width - left - right - gap) / 2 + gap / 2, 18), "Frente", "vista de frente (XZ)");

        var edge = new Pen(pal.BarEdge, 1.2);
        IBrush fill = pal.StockFill;
        var fixPen = new Pen(pal.FixtureEdge, 1.1);
        Rect fixPlan = default, fixFront = default;
        Matrix fixTurn = Matrix.Identity;
        if (fix is not null)
        {
            // base da fixação, atrás do bruto (planta girada pela rotação Z; na tela Y cresce para baixo)
            fixPlan = new Rect(new Point(PX(fcx - fix.Width / 2), PY(fcy + fDepth / 2)), new Point(PX(fcx + fix.Width / 2), PY(fcy - fDepth / 2)));
            Point c = fixPlan.Center;
            fixTurn = Matrix.CreateTranslation(-c.X, -c.Y) * Matrix.CreateRotation(-fix.Rotation * Math.PI / 180) * Matrix.CreateTranslation(c.X, c.Y);
            using (dc.PushTransform(fixTurn))
            {
                if (fix.Kind == SetupFixtureKind.ThreeJawChuck)
                {
                    dc.DrawEllipse(pal.FixtureFill, fixPen, c, fixPlan.Width / 2, fixPlan.Width / 2);
                }
                else
                {
                    dc.DrawRectangle(pal.FixtureFill, fixPen, fixPlan, 2, 2);
                    if (fix.Kind == SetupFixtureKind.Clamp)
                    {
                        // tira do grampo (60 % da base), como no 3D
                        dc.DrawRectangle(pal.JawFill, fixPen, new Rect(fixPlan.X + fixPlan.Width * 0.2, fixPlan.Y + fixPlan.Height * 0.2, fixPlan.Width * 0.6, fixPlan.Height * 0.6));
                    }
                }
            }

            fixFront = new Rect(new Point(FX(fcx - fix.Width / 2), FZ(fBottom)), new Point(FX(fcx + fix.Width / 2), FZ(fBottom - fix.Height)));
            dc.DrawRectangle(pal.FixtureFill, fixPen, fixFront, 2, 2);
            if (viseJaw > 0)
            {
                dc.DrawRectangle(new SolidColorBrush(((ISolidColorBrush)pal.JawFill).Color, 0.55), fixPen,
                    new Rect(new Point(fixFront.Left, FZ(fBottom + viseJaw)), new Point(fixFront.Right, FZ(fBottom))));
            }
        }

        // planta
        var planRect = new Rect(new Point(PX(x0), PY(y1)), new Point(PX(x1), PY(y0)));
        if (s.Kind == SetupStockKind.Hexagon)
        {
            dc.DrawGeometry(fill, edge, Polygon(Enumerable.Range(0, 6).Select(i =>
                new Point(PX(s.X + hexR * Math.Cos(i * Math.PI / 3)), PY(s.Y + hexR * Math.Sin(i * Math.PI / 3))))));
        }
        else if (s.IsRound && !s.IsLying)
        {
            dc.DrawEllipse(fill, edge, planRect.Center, r * _scale, r * _scale);
            if (s.Kind == SetupStockKind.Tube)
            {
                double ri = s.InnerDiameter / 2 * _scale;
                dc.DrawEllipse(pal.Background, edge, planRect.Center, ri, ri);
            }
        }
        else
        {
            dc.DrawRectangle(fill, edge, planRect);
        }

        // frente
        var frontRect = new Rect(new Point(FX(x0), FZ(z1)), new Point(FX(x1), FZ(z0)));
        if (s.IsLying && s.Axis == SetupAxis.Y)
        {
            dc.DrawEllipse(fill, edge, frontRect.Center, r * _scale, r * _scale);
            if (s.Kind == SetupStockKind.Tube)
            {
                double ri = s.InnerDiameter / 2 * _scale;
                dc.DrawEllipse(pal.Background, edge, frontRect.Center, ri, ri);
            }
        }
        else
        {
            dc.DrawRectangle(fill, edge, frontRect);
            if (s.Kind == SetupStockKind.Tube)
            {
                double ri = s.InnerDiameter / 2;
                var hidden = new Pen(pal.BarEdge, 1, new DashStyle([6, 4], 0));
                if (s.IsLying)
                {
                    dc.DrawLine(hidden, new Point(frontRect.Left, FZ(s.Z + ri)), new Point(frontRect.Right, FZ(s.Z + ri)));
                    dc.DrawLine(hidden, new Point(frontRect.Left, FZ(s.Z - ri)), new Point(frontRect.Right, FZ(s.Z - ri)));
                }
                else
                {
                    dc.DrawLine(hidden, new Point(FX(s.X - ri), frontRect.Top), new Point(FX(s.X - ri), frontRect.Bottom));
                    dc.DrawLine(hidden, new Point(FX(s.X + ri), frontRect.Top), new Point(FX(s.X + ri), frontRect.Bottom));
                }
            }
        }

        if (fix is not null)
        {
            // por cima do bruto na planta: mordentes da morsa e castanhas da placa
            using (dc.PushTransform(fixTurn))
            {
                if (fix.Kind == SetupFixtureKind.Vise)
                {
                    double opening = Math.Min(fix.JawOpening, fDepth - 2 * viseJaw);
                    double margin = Math.Max(0, (fDepth - opening - 2 * viseJaw) / 2);
                    double yFixed = fcy - fDepth / 2 + margin, yMoving = yFixed + viseJaw + opening;
                    foreach (double y in new[] { yFixed, yMoving })
                    {
                        dc.DrawRectangle(pal.JawFill, fixPen, new Rect(new Point(fixPlan.Left, PY(y + viseJaw)), new Point(fixPlan.Right, PY(y))));
                    }

                    Text(dc, "mordente fixo", new Point(fixPlan.Center.X, PY(yFixed + viseJaw / 2) - 7), pal.Primary, 10.5, TextAlignment.Center);
                    Text(dc, "mordente móvel", new Point(fixPlan.Center.X, PY(yMoving + viseJaw / 2) - 7), pal.Primary, 10.5, TextAlignment.Center);
                    double xo = fixPlan.Right + 30;
                    Cota(dc, pal, new Point(xo, PY(yFixed + viseJaw)), new Point(xo, PY(yMoving)), Label("fix.opening", fix.JawOpening), "fix.opening", horizontal: false);
                }
                else if (fix.Kind == SetupFixtureKind.ThreeJawChuck)
                {
                    // castanhas a 120°, mesmas contas do 3D (SceneMeshes.Fixture)
                    double radius = fix.Width / 2;
                    double stockRadius = s.Kind == SetupStockKind.Prism ? Math.Max(s.Width, s.Depth) / 2 : s.Diameter / 2;
                    double jl = Math.Max(fix.JawThickness * 1.65, radius * 0.24), jw = Math.Max(fix.JawThickness * 0.55, radius * 0.085);
                    double rj = Math.Clamp(Math.Max(stockRadius + jl * 0.30, fix.JawOpening / 2), 0, Math.Max(0, radius - jl / 2));
                    for (int j = 0; j < 3; j++)
                    {
                        double a = j * 120 * Math.PI / 180;
                        var p = new Point(PX(fcx + Math.Cos(a) * rj), PY(fcy + Math.Sin(a) * rj));
                        Matrix turn = Matrix.CreateTranslation(-p.X, -p.Y) * Matrix.CreateRotation(-a) * Matrix.CreateTranslation(p.X, p.Y);
                        using (dc.PushTransform(turn))
                        {
                            dc.DrawRectangle(pal.JawFill, fixPen, new Rect(p.X - jl * _scale / 2, p.Y - jw * _scale / 2, jl * _scale, jw * _scale));
                        }
                    }
                }
            }

            Cota(dc, pal, new Point(fixPlan.Left, fixPlan.Top - 22), new Point(fixPlan.Right, fixPlan.Top - 22),
                (fix.Kind == SetupFixtureKind.ThreeJawChuck ? "Ø" : "") + Label("fix.width", fix.Width), "fix.width", horizontal: true);
            Cota(dc, pal, new Point(fixFront.Left - 30, fixFront.Bottom), new Point(fixFront.Left - 30, fixFront.Top), Label("fix.height", fix.Height), "fix.height", horizontal: false);
        }

        // zero do programa: cruz na planta (se perto), Z0 na frente
        if (showOrigin)
        {
            var zp = new Point(PX(0), PY(0));
            var pen = new Pen(pal.Action, 1.5);
            dc.DrawEllipse(null, pen, zp, 6, 6);
            dc.DrawLine(pen, zp + new Point(-10, 0), zp + new Point(10, 0));
            dc.DrawLine(pen, zp + new Point(0, -10), zp + new Point(0, 10));
            Text(dc, "X0 Y0", zp + new Point(9, -22), pal.Action, 12);
        }

        if (showZ0)
        {
            var zeroPen = new Pen(pal.Action, 1.2, new DashStyle([5, 4], 0));
            dc.DrawLine(zeroPen, new Point(frontRect.Left - 24, FZ(0)), new Point(frontRect.Right + 12, FZ(0)));
            Text(dc, "Z0", new Point(frontRect.Left - 28, FZ(0) - 9), pal.Action, 12, TextAlignment.Right);
        }

        // cotas da planta: X embaixo, Y à esquerda
        string xKey = s.Kind switch
        {
            SetupStockKind.Prism => "width",
            SetupStockKind.Hexagon => "width",
            _ when s.IsLying && s.Axis != SetupAxis.Y => "height",
            _ => "diameter",
        };
        string yKey = s.Kind switch
        {
            SetupStockKind.Prism => "depth",
            SetupStockKind.Hexagon => "width",
            _ when s.IsLying && s.Axis == SetupAxis.Y => "height",
            _ => "diameter",
        };
        string Pre(string key) => key == "diameter" ? "Ø" : "";
        double xVal = Value(s, xKey);
        double yVal = Value(s, yKey);
        if (s.Kind == SetupStockKind.Hexagon)
        {
            // sextavado: só a chave (entre faces), que é a medida Y da planta
            Cota(dc, pal, new Point(planRect.Left - 34, planRect.Bottom), new Point(planRect.Left - 34, planRect.Top), "chave " + Label("width", s.Width), "width", horizontal: false);
        }
        else
        {
            Cota(dc, pal, new Point(planRect.Left, planRect.Bottom + 30), new Point(planRect.Right, planRect.Bottom + 30), Pre(xKey) + Label(xKey, xVal), xKey, horizontal: true);
            if (yKey != xKey)
            {
                Cota(dc, pal, new Point(planRect.Left - 34, planRect.Bottom), new Point(planRect.Left - 34, planRect.Top), Pre(yKey) + Label(yKey, yVal), yKey, horizontal: false);
            }
        }

        // cota da frente: altura (ou Ø deitado) à direita e topo em Z
        string zKey = s.IsLying ? "diameter" : "height";
        Cota(dc, pal, new Point(frontRect.Right + 34, frontRect.Bottom), new Point(frontRect.Right + 34, frontRect.Top), Pre(zKey) + Label(zKey, Value(s, zKey)), zKey, horizontal: false);
        if (!s.IsLying)
        {
            TagAt(dc, pal, new Point(frontRect.Center.X, frontRect.Top - 26), "topo Z" + Num(s.Top), "top");
        }
    }

    // ───────────────────────── Peças do desenho ─────────────────────────

    private static double Value(SetupStock s, string key) => key switch
    {
        "width" => s.Width,
        "depth" => s.Depth,
        "height" => s.Height,
        "diameter" => s.Diameter,
        "inner" => s.InnerDiameter,
        "top" => s.Top,
        "x" => s.X,
        "y" => s.Y,
        _ => 0,
    };

    private string Label(string key, double value) => Missing.Contains(key) ? "?" : Num(value);

    internal static string Num(double v) => Math.Round(v, 3).ToString("0.###", CultureInfo.GetCultureInfo("pt-BR"));

    private static StreamGeometry Polygon(IEnumerable<Point> points)
    {
        var g = new StreamGeometry();
        using StreamGeometryContext c = g.Open();
        bool first = true;
        foreach (Point p in points)
        {
            if (first)
            {
                c.BeginFigure(p, true);
                first = false;
            }
            else
            {
                c.LineTo(p);
            }
        }

        c.EndFigure(true);
        return g;
    }

    private void Title(DrawingContext dc, Palette pal, Point at, string title, string note)
    {
        FormattedText t = Format(title, pal.Primary, 14, FontWeight.SemiBold);
        dc.DrawText(t, at);
        dc.DrawText(Format(note, pal.Muted, 12), at + new Point(t.Width + 12, 1.5));
    }

    /// <summary>Linha de cota com extremos e etiqueta no meio (cadeado = do programa; laranja = editável e clicável).</summary>
    private void Cota(DrawingContext dc, Palette pal, Point a, Point b, string label, string key, bool horizontal)
    {
        var pen = new Pen(pal.Secondary, 1);
        dc.DrawLine(pen, a, b);
        Vector n = horizontal ? new Vector(0, 5) : new Vector(5, 0);
        dc.DrawLine(pen, a - n, a + n);
        dc.DrawLine(pen, b - n, b + n);
        Point mid = new((a.X + b.X) / 2, (a.Y + b.Y) / 2);
        TagAt(dc, pal, mid, label, key);
    }

    /// <summary>Etiqueta de medida centrada em <paramref name="center"/>.</summary>
    private void TagAt(DrawingContext dc, Palette pal, Point center, string label, string key)
    {
        bool locked = Locked && !key.StartsWith("fix.", StringComparison.Ordinal);
        bool missing = Missing.Contains(key);
        IBrush fg = locked ? pal.Primary : pal.ActionText;
        FormattedText t = Format(label, fg, 13, FontWeight.Medium);
        double lockW = locked ? 14 : 0;
        double w = t.Width + 14 + lockW;
        double h = t.Height + 6;
        var box = new Rect(center.X - w / 2, center.Y - h / 2, w, h);
        IPen border = locked ? new Pen(pal.Border, 1) : new Pen(missing ? pal.Error : pal.Action, 1.4);
        dc.DrawRectangle(pal.Card, border, box, 4, 4);
        if (locked)
        {
            DrawLock(dc, pal.Secondary, new Point(box.X + 7, box.Center.Y));
        }

        dc.DrawText(t, new Point(box.X + 7 + lockW, box.Y + 3));
        _hits.Add((box, key));
    }

    private static void DrawLock(DrawingContext dc, IBrush brush, Point at)
    {
        dc.DrawRectangle(brush, null, new Rect(at.X, at.Y - 1, 9, 7), 1.5, 1.5);
        var g = new StreamGeometry();
        using (StreamGeometryContext c = g.Open())
        {
            c.BeginFigure(new Point(at.X + 1.8, at.Y - 1), false);
            c.LineTo(new Point(at.X + 1.8, at.Y - 3.5));
            c.ArcTo(new Point(at.X + 7.2, at.Y - 3.5), new Size(2.7, 2.7), 0, false, SweepDirection.Clockwise);
            c.LineTo(new Point(at.X + 7.2, at.Y - 1));
            c.EndFigure(false);
        }

        dc.DrawGeometry(null, new Pen(brush, 1.4), g);
    }

    private void Text(DrawingContext dc, string text, Point at, IBrush brush, double size, TextAlignment align = TextAlignment.Left)
    {
        FormattedText t = Format(text, brush, size);
        double x = align switch { TextAlignment.Right => at.X - t.Width, TextAlignment.Center => at.X - t.Width / 2, _ => at.X };
        dc.DrawText(t, new Point(x, at.Y));
    }

    private FormattedText Format(string text, IBrush brush, double size, FontWeight weight = FontWeight.Normal) =>
        new(text, CultureInfo.GetCultureInfo("pt-BR"), FlowDirection.LeftToRight,
            new Typeface(TextElement.GetFontFamily(this), FontStyle.Normal, weight), size, brush);

    /// <summary>Cores do tema atual (recursos do App.axaml), lidas a cada desenho.</summary>
    private sealed class Palette
    {
        public Palette(Control owner)
        {
            IBrush Get(string key, string fallback) =>
                owner.TryFindResource(key, owner.ActualThemeVariant, out object? v) && v is IBrush b ? b : Brush.Parse(fallback);

            bool light = owner.ActualThemeVariant == Avalonia.Styling.ThemeVariant.Light;
            Primary = Get("TextPrimary", light ? "#1B2430" : "#E6EDF3");
            Secondary = Get("TextSecondary", light ? "#4A5668" : "#AEB8C4");
            Muted = Get("TextMuted", light ? "#6B7686" : "#7D8896");
            Action = Get("ActionBrush", "#F08A24");
            ActionText = Get("ActionText", light ? "#B85E00" : "#F5B26B");
            Border = Get("SubtleBorder", light ? "#C9D1DC" : "#30363D");
            Card = Get("CardBackground", light ? "#FFFFFF" : "#1C2330");
            Background = Get("PanelBackground", light ? "#F4F6F9" : "#0D1117");
            Error = Get("ErrorBrush", "#E5534B");
            BarLight = Color.Parse(light ? "#CFE2F5" : "#9CC3E6");
            BarMid = Color.Parse(light ? "#8DB6DE" : "#4F86BC");
            BarDark = Color.Parse(light ? "#5E8DBB" : "#24507D");
            BarEdge = Brush.Parse(light ? "#3D6E9E" : "#9CC3E6");
            StockFill = new SolidColorBrush(Color.Parse(light ? "#8DB6DE" : "#2F5E8C"), 0.55);
            FixtureFill = Brush.Parse(light ? "#C3CAD3" : "#3A4553");
            JawFill = Brush.Parse(light ? "#9AA5B1" : "#6B7886");
            FixtureEdge = Brush.Parse(light ? "#6B7686" : "#8B96A3");
        }

        public IBrush Primary { get; }
        public IBrush Secondary { get; }
        public IBrush Muted { get; }
        public IBrush Action { get; }
        public IBrush ActionText { get; }
        public IBrush Border { get; }
        public IBrush Card { get; }
        public IBrush Background { get; }
        public IBrush Error { get; }
        public Color BarLight { get; }
        public Color BarMid { get; }
        public Color BarDark { get; }
        public IBrush BarEdge { get; }
        public IBrush StockFill { get; }
        public IBrush FixtureFill { get; }
        public IBrush JawFill { get; }
        public IBrush FixtureEdge { get; }
    }
}
