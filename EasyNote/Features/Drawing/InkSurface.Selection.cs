// SPDX-License-Identifier: GPL-3.0-only
using System.Windows;
using System.Windows.Media;

namespace EasyNote.Features.Drawing;

/// <summary>
/// 套索选择与变换（移动 / 缩放 / 旋转 / 复制 / 删除）。
/// </summary>
public sealed partial class InkSurface
{
    // ---------------------------------------------------------------- 选择

    private void BeginSelect(int id, Point p)
    {
        _selId = id;

        if (_selection.Count > 0)
        {
            var rotate = RotateHandle();
            if ((p - rotate).Length <= HandleHit + 6)
            {
                StartTransform(SelectMode.Rotate, p);
                return;
            }

            var corner = HitCorner(p);
            if (corner >= 0)
            {
                _scaleCorner = corner;
                StartTransform(SelectMode.Scale, p);
                return;
            }

            if (_selBounds.Contains(p))
            {
                StartTransform(SelectMode.Move, p);
                return;
            }

            _selection.Clear();
        }

        _selMode = SelectMode.Lasso;
        _lasso.Clear();
        _lasso.Add(p);
        DrawOverlay();
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    private void StartTransform(SelectMode mode, Point p)
    {
        _selMode = mode;
        _selStart = p;
        _selMatrix = Matrix.Identity;
        _selOriginals = _selection.Select(s => s.Points.ToArray()).ToList();

        // 手势开始时把中心与四角暂停：旋转/缩放过程中包围盒会变，
        // 若每次都按新包围盒算，就会出现越转越抖的反馈回路。
        _selCenterStart = new Point(_selBounds.X + _selBounds.Width / 2, _selBounds.Y + _selBounds.Height / 2);
        _selCornersStart = new[]
        {
            new Point(_selBounds.X, _selBounds.Y),
            new Point(_selBounds.X + _selBounds.Width, _selBounds.Y),
            new Point(_selBounds.X, _selBounds.Y + _selBounds.Height),
            new Point(_selBounds.X + _selBounds.Width, _selBounds.Y + _selBounds.Height)
        };

        _page.BeginTransaction();
    }

    private void MoveSelect(int id, Point p)
    {
        if (id != _selId)
        {
            return;
        }

        if (_selMode == SelectMode.Lasso)
        {
            if (_lasso.Count > 0 && (p - _lasso[^1]).Length < 2)
            {
                return;
            }

            _lasso.Add(p);
            DrawOverlay();
            return;
        }

        switch (_selMode)
        {
            case SelectMode.Move:
                _selMatrix = Matrix.Identity;
                _selMatrix.Translate(p.X - _selStart.X, p.Y - _selStart.Y);
                break;

            case SelectMode.Scale:
                _selMatrix = Matrix.Identity;
                var fixedPoint = _selCornersStart[(_scaleCorner + 2) % 4];
                var startDist = (_selStart - fixedPoint).Length;
                var nowDist = (p - fixedPoint).Length;
                if (startDist < 1)
                {
                    return;
                }

                var factor = Math.Clamp(nowDist / startDist, 0.1, 10);
                _selMatrix.ScaleAt(factor, factor, fixedPoint.X, fixedPoint.Y);
                break;

            case SelectMode.Rotate:
                _selMatrix = Matrix.Identity;
                var a0 = Math.Atan2(_selStart.Y - _selCenterStart.Y, _selStart.X - _selCenterStart.X);
                var a1 = Math.Atan2(p.Y - _selCenterStart.Y, p.X - _selCenterStart.X);
                _selMatrix.RotateAt((a1 - a0) * 180 / Math.PI, _selCenterStart.X, _selCenterStart.Y);
                break;
        }

        ApplyPreview();
    }

    private void EndSelect(int id, Point p)
    {
        if (id != _selId)
        {
            return;
        }

        _selId = -1;

        if (_selMode == SelectMode.Lasso)
        {
            FinishLasso();
            return;
        }

        if (_selMode == SelectMode.None)
        {
            return;
        }

        CommitTransform();
    }

    private void FinishLasso()
    {
        if (_lasso.Count < 3)
        {
            _selection.Clear();
            _lasso.Clear();
            _selMode = SelectMode.None;
            DrawOverlay();
            SelectionChanged?.Invoke(this, EventArgs.Empty);
            return;
        }

        var polygon = _lasso.ToArray();
        _selection.Clear();

        foreach (var stroke in _page.Strokes)
        {
            if (PolygonTouchesAny(polygon, stroke.Points))
            {
                _selection.Add(stroke);
            }
        }

        _lasso.Clear();
        _selMode = SelectMode.None;
        UpdateSelectionBounds();
        DrawOverlay();
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    private void ApplyPreview()
    {
        for (var i = 0; i < _selection.Count; i++)
        {
            var stroke = _selection[i];
            if (!_strokeVisuals.TryGetValue(stroke, out var visual))
            {
                continue;
            }

            var points = TransformPoints(_selOriginals[i], _selMatrix);
            using var dc = visual.RenderOpen();
            DrawStroke(dc, points, stroke.Color, stroke.Width);
        }

        _selBounds = PreviewBounds();
        DrawOverlay();
    }

    private void CommitTransform()
    {
        if (_selMatrix.IsIdentity)
        {
            _page.EndTransaction();
            _selMode = SelectMode.None;
            UpdateSelectionBounds();
            DrawOverlay();
            return;
        }

        var list = new List<Stroke>(_page.Strokes);
        var next = new List<Stroke>();

        for (var i = 0; i < _selection.Count; i++)
        {
            var stroke = _selection[i];
            var index = list.IndexOf(stroke);
            if (index < 0)
            {
                continue;
            }

            var moved = stroke.WithPoints(TransformPoints(_selOriginals[i], _selMatrix));
            list[index] = moved;
            next.Add(moved);
        }

        _page.SetDuringTransaction(list);
        _page.EndTransaction();

        _selection.Clear();
        _selection.AddRange(next);
        _selMode = SelectMode.None;
        RebuildAll();
        UpdateSelectionBounds();
        DrawOverlay();

        StrokesChanged?.Invoke(this, EventArgs.Empty);
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    private Rect PreviewBounds()
    {
        var bounds = Rect.Empty;
        for (var i = 0; i < _selection.Count; i++)
        {
            var points = TransformPoints(_selOriginals[i], _selMatrix);
            var stroke = new Stroke(points, _selection[i].Color, _selection[i].Width);
            bounds = bounds.IsEmpty ? stroke.Bounds : Rect.Union(bounds, stroke.Bounds);
        }

        if (!bounds.IsEmpty)
        {
            bounds.Inflate(12, 12);
        }

        return bounds;
    }

    private void UpdateSelectionBounds()
    {
        var bounds = Rect.Empty;
        foreach (var stroke in _selection)
        {
            bounds = bounds.IsEmpty ? stroke.Bounds : Rect.Union(bounds, stroke.Bounds);
        }

        if (!bounds.IsEmpty)
        {
            bounds.Inflate(12, 12);
        }

        _selBounds = bounds;
    }

    private Point RotateHandle() =>
        new(_selBounds.X + _selBounds.Width / 2, _selBounds.Y + _selBounds.Height + 40);

    private Point CornerPoint(int index) => index switch
    {
        0 => new Point(_selBounds.X, _selBounds.Y),
        1 => new Point(_selBounds.X + _selBounds.Width, _selBounds.Y),
        2 => new Point(_selBounds.X, _selBounds.Y + _selBounds.Height),
        _ => new Point(_selBounds.X + _selBounds.Width, _selBounds.Y + _selBounds.Height)
    };

    private int HitCorner(Point p)
    {
        for (var i = 0; i < 4; i++)
        {
            if ((p - CornerPoint(i)).Length <= HandleHit)
            {
                return i;
            }
        }

        return -1;
    }

    private static bool PolygonTouchesAny(Point[] polygon, IReadOnlyList<Point> points)
    {
        foreach (var p in points)
        {
            if (PolygonContains(polygon, p))
            {
                return true;
            }
        }

        return false;
    }

    private static bool PolygonContains(Point[] polygon, Point p)
    {
        var inside = false;
        for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
        {
            var pi = polygon[i];
            var pj = polygon[j];

            if (pi.Y > p.Y != pj.Y > p.Y &&
                p.X < (pj.X - pi.X) * (p.Y - pi.Y) / (pj.Y - pi.Y) + pi.X)
            {
                inside = !inside;
            }
        }

        return inside;
    }
}
