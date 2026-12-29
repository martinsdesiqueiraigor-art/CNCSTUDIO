using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using CncStudio.Core.Cam;
using CncStudio.Core.Geometry;

namespace CncStudio.App.Modules;

/// <summary>
/// Lote B2: a peça e o bruto vistos pela ponta do eixo de giro, com o centro, a quina mais distante do bruto, a folga e a seta do sentido
/// positivo. Eixo A: vista da ponta direita (Y para a direita). Eixo B: vista da frente (X para a direita). Só mostra.
/// </summary>
internal sealed class RotaryEndView : Control
{
    private static readonly IBrush Blue = Brush.Parse(CamColors.Select), Orange = Brush.Parse(CamColors.Accent), Yellow = Brush.Parse(CamColors.Pending), Green = Brush.Parse(CamColors.Ok);
    private static readonly IBrush StockFill = new SolidColorBrush(Color.Parse(CamColors.Select), 0.18), PartFill = new SolidColorBrush(Color.Parse(CamColors.Select), 0.28);

    private readonly StockSolid? _stock;
    private readonly (double X, double Y, double Width, double Length)? _part;
    private readonly double? _partBottom;
    private readonly Point3 _zero;
    private readonly RotaryCenterState _center;
    private readonly RotaryReach? _reach;
    private readonly bool? _reversed;
    private readonly bool _onB;

    public RotaryEndView(CamJob job, string axis, MachineProfile? machine)
    {
        _onB = axis == "B";
        _stock = CamJobStock.Check(job).Solid;
        _part = CamJobInfo.PartBox(job);
        _partBottom = job.PartHeight is { } h ? -h : null;
        _zero = CamJobZero.Position(job) ?? Point3.Origin;
        _center = CamRotaryCenter.State(job, axis, machine);
        _reach = CamRotaryCenter.Reach(job, axis, machine);
        _reversed = machine?.AxisOf(axis)?.Reversed;
        Height = 190;
        ClipToBounds = true;
    }

    /// <summary>De que ponta é a vista e para que lado o eixo gira nela.</summary>
    public static string Caption(string axis, bool? reversed) =>
        (axis == "B" ? "Vista pela ponta da frente (Y−)" : "Vista pela ponta direita (X+)") + (reversed is { } r
            ? $" · seta: {axis}+ {(CamRotaryCenter.Counterclockwise(axis, r) ? "anti-horário" : "horário")}, perfil {(r ? "invertido" : "normal")}"
            : $" · sem o eixo {axis} no perfil: sentido não informado");

    public override void Render(DrawingContext context)
    {
        // retângulos no plano (horizontal, Z) do referencial interno
        double cx = (_center.Horizontal ?? 0) + (_onB ? _zero.X : _zero.Y), cz = (_center.Z ?? 0) + _zero.Z;
        double x0 = double.MaxValue, x1 = double.MinValue, z0 = double.MaxValue, z1 = double.MinValue;
        void Fit(double x, double z)
        {
            (x0, x1, z0, z1) = (Math.Min(x0, x), Math.Max(x1, x), Math.Min(z0, z), Math.Max(z1, z));
        }

        (double A, double B)? stock = _stock is { } s ? (_onB ? (s.MinX, s.MaxX) : (s.MinY, s.MaxY)) : null;
        if (stock is { } sh)
        {
            Fit(sh.A, _stock!.MinZ);
            Fit(sh.B, _stock.MaxZ);
        }

        (double A, double B)? part = _part is { } p ? (_onB ? (p.X, p.X + p.Width) : (p.Y, p.Y + p.Length)) : null;
        if (part is { } ph)
        {
            Fit(ph.A, _partBottom ?? 0);
            Fit(ph.B, 0);
        }

        double far = _reach is { } r ? r.Radius + CamRotaryCenter.Gap : 0;
        if (_center.Filled)
        {
            Fit(cx - far, cz - far);
            Fit(cx + far, cz + far);
        }

        Fit(_onB ? _zero.X : _zero.Y, _zero.Z);
        double scale = Math.Min((Bounds.Width - 60) / Math.Max(1, x1 - x0), (Bounds.Height - 16) / Math.Max(1, z1 - z0));
        if (scale <= 0 || !double.IsFinite(scale))
        {
            return;
        }

        double mx = (x0 + x1) / 2, mz = (z0 + z1) / 2;
        Point At(double x, double z) => new((Bounds.Width / 2) + ((x - mx) * scale), (Bounds.Height / 2) - ((z - mz) * scale));

        if (stock is { } sb)
        {
            var box = new Rect(At(sb.A, _stock!.MaxZ), At(sb.B, _stock.MinZ));
            if (_stock.Kind is StockSolidKind.Cylinder or StockSolidKind.Tube && _stock.Axis == (_onB ? StockAxis.Y : StockAxis.X))
            {
                context.DrawEllipse(StockFill, new Pen(Blue, 1), box);
            }
            else
            {
                context.DrawRectangle(StockFill, new Pen(Blue, 1), box);
            }
        }

        if (part is { } pb && _partBottom is { } bottom && _reach?.BarDiameter is null)
        {
            context.DrawRectangle(PartFill, new Pen(Blue, 1.5), new Rect(At(pb.A, 0), At(pb.B, bottom)));
        }

        // zero do programa: Y (ou X) para a direita, Z para cima
        Point o = At(_onB ? _zero.X : _zero.Y, _zero.Z);
        context.DrawLine(new Pen(_onB ? Brush.Parse(CamColors.Error) : Green, 2), o, o + new Vector(24, 0));
        context.DrawLine(new Pen(Blue, 2), o, o + new Vector(0, -24));
        Text(context, _onB ? "X" : "Y", o + new Vector(26, -8), _onB ? Brush.Parse(CamColors.Error) : Green);
        Text(context, "Z", o + new Vector(3, -30), Blue);
        if (!_center.Filled)
        {
            return;
        }

        Point c = At(cx, cz);
        if (_reach is { } reach)
        {
            double inner = reach.Radius * scale, outer = far * scale;
            context.DrawEllipse(null, new Pen(Yellow, 1, new DashStyle([3, 3], 0)), c, inner, inner);
            context.DrawEllipse(null, new Pen(Green, 1, new DashStyle([5, 4], 0)), c, outer, outer);
            if (reach.BarDiameter is null && stock is { } q && _stock!.Kind is not (StockSolidKind.Cylinder or StockSolidKind.Tube))
            {
                double qx = Math.Abs(q.A - cx) > Math.Abs(q.B - cx) ? q.A : q.B, qz = Math.Abs(_stock.MinZ - cz) > Math.Abs(_stock.MaxZ - cz) ? _stock.MinZ : _stock.MaxZ;
                context.DrawLine(new Pen(Yellow, 1), c, At(qx, qz));
            }

            Text(context, $"folga {CamRotaryCenter.Gap:0} mm", new Point(Bounds.Width - 66, 4), Green);
            if (_reversed is { } reversed)
            {
                Turn(context, c, outer + 7, CamRotaryCenter.Counterclockwise(_onB ? "B" : "A", reversed));
            }
        }
        else if (_reversed is { } reversed)
        {
            Turn(context, c, 30, CamRotaryCenter.Counterclockwise(_onB ? "B" : "A", reversed));
        }

        var line = new Pen(Orange, 1.5);
        context.DrawEllipse(null, line, c, 5, 5);
        context.DrawLine(line, c - new Vector(9, 0), c + new Vector(9, 0));
        context.DrawLine(line, c - new Vector(0, 9), c + new Vector(0, 9));
        Text(context, "centro do giro", c + new Vector(8, 6), Orange);
    }

    // arco do lado esquerdo com a ponta no sentido positivo do eixo
    private static void Turn(DrawingContext context, Point c, double radius, bool counterclockwise)
    {
        const int steps = 16;
        double from = Math.PI * 0.8, to = Math.PI * 1.2; // anti-horário na tela: desce pelo lado esquerdo
        if (!counterclockwise)
        {
            (from, to) = (to, from);
        }

        Point On(double a) => new(c.X + (radius * Math.Cos(a)), c.Y - (radius * Math.Sin(a)));
        var pen = new Pen(Orange, 2);
        for (int i = 0; i < steps; i++)
        {
            context.DrawLine(pen, On(from + ((to - from) * i / steps)), On(from + ((to - from) * (i + 1) / steps)));
        }

        Point tip = On(to);
        double y = counterclockwise ? -1 : 1; // a ponta aponta para baixo (anti-horário) ou para cima
        context.DrawLine(pen, tip, tip + new Vector(-6, 7 * y));
        context.DrawLine(pen, tip, tip + new Vector(6, 7 * y));
    }

    private static void Text(DrawingContext context, string text, Point at, IBrush brush) =>
        context.DrawText(new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(FontFamily.Default), 10.5, brush), at);
}
