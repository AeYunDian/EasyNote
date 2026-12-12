// SPDX-License-Identifier: GPL-3.0-only
using System.Windows;

namespace EasyNote.Features.Drawing;

/// <summary>
/// 橡皮：沿轨迹按矩形足迹切断笔迹，支持撤销。
/// </summary>
public sealed partial class InkSurface
{
    // ---------------------------------------------------------------- 橡皮

    private void BeginErase(int id, Point p)
    {
        if (_eraseId != -1)
        {
            return;
        }

        _eraseId = id;
        _eraseBase = _page.Strokes;
        _erasePrev = p;
        _eraserActive = true;
        _eraserPoint = p;
        _page.BeginTransaction();
        EraseAlong(p, p);
        DrawOverlay();
    }

    private void MoveErase(int id, Point p)
    {
        if (id != _eraseId)
        {
            return;
        }

        EraseAlong(_erasePrev, p);
        _erasePrev = p;
        _eraserPoint = p;
        DrawOverlay();
    }

    private void EndErase(int id)
    {
        if (id != _eraseId)
        {
            return;
        }

        _eraseId = -1;
        _eraserActive = false;
        _page.EndTransaction();
        DrawOverlay();
    }

    private void EraseAlong(Point a, Point b)
    {
        var search = new Rect(
            Math.Min(a.X, b.X) - EraserW,
            Math.Min(a.Y, b.Y) - EraserH,
            Math.Abs(a.X - b.X) + EraserW * 2,
            Math.Abs(a.Y - b.Y) + EraserH * 2);

        var stamps = BuildStamps(a, b);
        var result = new List<Stroke>(_eraseBase.Count);
        var changed = false;

        foreach (var stroke in _eraseBase)
        {
            if (!stroke.Bounds.IntersectsWith(search))
            {
                result.Add(stroke);
                continue;
            }

            var pieces = SplitStroke(stroke, stamps);
            if (pieces is null)
            {
                result.Add(stroke);
                continue;
            }

            changed = true;
            result.AddRange(pieces);
        }

        if (!changed)
        {
            return;
        }

        _page.SetDuringTransaction(result);
        _eraseBase = result;
        SyncVisuals(result);
        StrokesChanged?.Invoke(this, EventArgs.Empty);
    }

    private static List<Rect> BuildStamps(Point a, Point b)
    {
        var stamps = new List<Rect>();
        var delta = b - a;
        var length = delta.Length;
        var steps = (int)Math.Max(1, Math.Ceiling(length / 6.0));

        for (var i = 0; i <= steps; i++)
        {
            var t = steps == 0 ? 0 : (double)i / steps;
            var c = new Point(a.X + delta.X * t, a.Y + delta.Y * t);
            stamps.Add(new Rect(c.X - EraserW / 2, c.Y - EraserH / 2, EraserW, EraserH));
        }

        return stamps;
    }

    private static List<Stroke>? SplitStroke(Stroke stroke, List<Rect> stamps)
    {
        // 手指快速划出来的线采样点很稀（可能只有 3 个点），直接按点切会把整笔切没；
        // 先按 3px 步长加密，再逐点判定，擦到哪断到哪。
        var dense = Densify(stroke.Points, 3);

        var anyRemoved = false;
        var runs = new List<Stroke>();
        var current = new List<Point>();

        foreach (var p in dense)
        {
            if (IsCovered(p, stamps))
            {
                anyRemoved = true;
                Flush(current, runs, stroke);
                current = new List<Point>();
            }
            else
            {
                current.Add(p);
            }
        }

        Flush(current, runs, stroke);
        return anyRemoved ? runs : null;
    }

    private static List<Point> Densify(IReadOnlyList<Point> points, double maxStep)
    {
        if (points.Count < 2)
        {
            return new List<Point>(points);
        }

        var result = new List<Point>(points.Count * 2) { points[0] };

        for (var i = 1; i < points.Count; i++)
        {
            var a = points[i - 1];
            var b = points[i];
            var distance = (b - a).Length;
            var steps = (int)Math.Ceiling(distance / maxStep);

            if (steps <= 1)
            {
                result.Add(b);
                continue;
            }

            for (var s = 1; s <= steps; s++)
            {
                var t = (double)s / steps;
                result.Add(new Point(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t));
            }
        }

        return result;
    }

    private static void Flush(List<Point> run, List<Stroke> output, Stroke source)
    {
        if (run.Count >= 2)
        {
            output.Add(source.WithPoints(run.ToArray()));
        }
    }

    private static bool IsCovered(Point p, List<Rect> stamps)
    {
        foreach (var r in stamps)
        {
            if (r.Contains(p))
            {
                return true;
            }
        }

        return false;
    }
}
