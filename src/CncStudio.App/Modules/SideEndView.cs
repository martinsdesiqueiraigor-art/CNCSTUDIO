using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using CncStudio.Core.Cam;
using CncStudio.Core.Geometry;

namespace CncStudio.App.Modules;

/// <summary>
/// CAM-ZEROS-01: a peça de um lado já virada, vista pela ponta do eixo: a peça em 0° tracejada, o zero dos dois lados, o centro do giro e a
/// distância em Z entre os zeros. Só mostra.
/// </summary>
internal sealed class SideEndView : Control
{
    private static readonly IBrush Blue = Brush.Parse(CamColors.Select), Orange = Brush.Parse(CamColors.Accent), Muted = CamColors.MutedBrush, White = CamColors.TextBrush;
    private static readonly IBrush Fill = new SolidColorBrush(Color.Parse(CamColors.Select), 0.28);

    private readonly bool _onB;
    private readonly SideFace _face;
    private readonly List<Point> _turned, _still;
    private readonly Point _center;
    private readonly Point3? _shift;
    private readonly string _main, _own;

    public SideEndView(CamJob job, int side)
    {
        JobSide s = job.Sides[side - 1];
        _onB = s.Axis == "B";
        _face = CamJobSides.Face(job, side)!;
        _shift = CamJobSides.Shift(job, side);
        _turned = Hull(_face.Corners.Select(Flat));
        (double x, double y, double width, double length) = CamJobInfo.PartBox(job)!.Value;
        Point3 zero = CamJobZero.Position(job)!.Value;
        double a = _onB ? x - zero.X : y - zero.Y, b = a + (_onB ? width : length), top = -zero.Z, bottom = top - job.PartHeight!.Value;
        _still = [new(a, top), new(b, top), new(b, bottom), new(a, bottom)];
        RotaryCenterState c = CamRotaryCenter.State(job, s.Axis);
        _center = new Point(c.Horizontal!.Value, c.Z!.Value);
        _main = CamJobInfo.WorkOffsetName(job);
        _own = s.WorkOffset is { } g ? "G" + g.ToString(CultureInfo.InvariantCulture) : "G5x";
        Height = 180;
        ClipToBounds = true;
    }

    private Point Flat(Point3 p) => new(_onB ? p.X : p.Y, p.Z);

    // contorno de fora das 8 quinas (a peça girada vista de ponta é um retângulo)
    private static List<Point> Hull(IEnumerable<Point> points)
    {
        List<Point> p = [.. points.DistinctBy(q => (Math.Round(q.X, 3), Math.Round(q.Y, 3))).OrderBy(q => q.X).ThenBy(q => q.Y)];
        List<Point> Half(IEnumerable<Point> source)
        {
            var h = new List<Point>();
            foreach (Point q in source)
            {
                while (h.Count > 1 && ((h[^1].X - h[^2].X) * (q.Y - h[^2].Y)) - ((h[^1].Y - h[^2].Y) * (q.X - h[^2].X)) <= 1e-9)
                {
                    h.RemoveAt(h.Count - 1);
                }

                h.Add(q);
            }

            h.RemoveAt(h.Count - 1);
            return h;
        }

        return [.. Half(p), .. Half(p.AsEnumerable().Reverse())];
    }

    public override void Render(DrawingContext context)
    {
        Point[] all = [.. _turned, .. _still, new(0, 0), _center];
        double x0 = all.Min(p => p.X), x1 = all.Max(p => p.X), z0 = all.Min(p => p.Y), z1 = all.Max(p => p.Y);
        double scale = Math.Min((Bounds.Width - 130) / Math.Max(1, x1 - x0), (Bounds.Height - 44) / Math.Max(1, z1 - z0));
        if (scale <= 0 || !double.IsFinite(scale))
        {
            return;
        }

        Point At(Point p) => new((Bounds.Width / 2) - 20 + ((p.X - ((x0 + x1) / 2)) * scale), (Bounds.Height / 2) + 6 - ((p.Y - ((z0 + z1) / 2)) * scale));
        Geometry Shape(IReadOnlyList<Point> points)
        {
            var g = new StreamGeometry();
            using StreamGeometryContext c = g.Open();
            c.BeginFigure(At(points[0]), true);
            foreach (Point p in points.Skip(1))
            {
                c.LineTo(At(p));
            }

            c.EndFigure(true);
            return g;
        }

        context.DrawGeometry(Fill, new Pen(Blue, 1.5), Shape(_turned));
        context.DrawGeometry(null, new Pen(Muted, 1, new DashStyle([4, 3], 0)), Shape(_still));

        Point center = At(_center), main = At(new Point(0, 0));
        var line = new Pen(Orange, 1.5);
        context.DrawEllipse(null, line, center, 5, 5);
        context.DrawLine(line, center - new Vector(9, 0), center + new Vector(9, 0));
        context.DrawLine(line, center - new Vector(0, 9), center + new Vector(0, 9));
        Text(context, "centro do giro", center + new Vector(10, 4), Orange);
        context.DrawEllipse(White, null, main, 3.5, 3.5);
        if (_shift is not { } d)
        {
            Text(context, _main, main + new Vector(-32, 2), White);
            return;
        }

        Point own = At(Flat(d));
        context.DrawEllipse(Orange, null, own, 4.5, 4.5);
        bool near = Math.Abs(own.Y - main.Y) < 14 && Math.Abs(own.X - main.X) < 40;
        Text(context, _main, main + new Vector(-32, near ? 6 : 2), White);
        Text(context, _own, own + new Vector(-32, -16), Orange);
        if (d.Z != 0)
        {
            // cota da distância em Z, à direita da peça
            double x = Math.Max(_turned.Max(p => At(p).X), _still.Max(p => At(p).X)) + 14;
            var pen = new Pen(White, 1);
            context.DrawLine(pen, new Point(own.X, own.Y), new Point(x + 4, own.Y));
            context.DrawLine(pen, new Point(main.X, main.Y), new Point(x + 4, main.Y));
            context.DrawLine(pen, new Point(x, own.Y), new Point(x, main.Y));
            Text(context, $"{Math.Abs(d.Z).ToString("0.###", CultureInfo.GetCultureInfo("pt-BR"))} mm", new Point(x + 6, ((own.Y + main.Y) / 2) - 8), White);
        }
    }

    private static void Text(DrawingContext context, string text, Point at, IBrush brush) =>
        context.DrawText(new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(FontFamily.Default), 10.5, brush), at);
}
