// SPDX-License-Identifier: GPL-3.0-only
using System.Windows;
using System.Windows.Media;

namespace EasyNote.Features.Drawing;

/// <summary>
/// 笔迹绘制。画布和缩略图都用这里，两边一样。
/// </summary>
public static class StrokePainter
{
    public static void Draw(DrawingContext dc, IReadOnlyList<Point> points, Color color, double width)
    {
        if (points.Count == 0)
        {
            return;
        }

        var brush = new SolidColorBrush(color);
        brush.Freeze();

        if (points.Count == 1)
        {
            dc.DrawEllipse(brush, null, points[0], width / 2, width / 2);
            return;
        }

        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(points[0], false, false);
            ctx.PolyLineTo(points.Skip(1).ToArray(), true, true);
        }

        geometry.Freeze();

        var pen = new Pen(brush, width)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };
        pen.Freeze();

        dc.DrawGeometry(null, pen, geometry);
    }

    public static readonly Color CanvasColor = Color.FromRgb(0x1A, 0x2B, 0x25);
}
