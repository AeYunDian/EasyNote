// SPDX-License-Identifier: GPL-3.0-only
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace EasyNote.Features.Drawing;

/// <summary>
/// 画布：多指书写、矩形橡皮局部擦除、套索选择与变换（移动/缩放/旋转/复制/删除）。
/// 所有输入都用设备 id分发，鼠标用 -1 。
/// </summary>
public sealed partial class InkSurface : FrameworkElement
{
    private const double EraserW = 32;
    private const double EraserH = 22;
    private const double HandleHit = 22;

    private static readonly Brush SelectionBrush = MakeBrush(Color.FromRgb(0x7C, 0xD3, 0xA8));
    private static readonly Pen SelectionPen = MakePen(SelectionBrush, 2, 6, 4);
    private static readonly Pen HandlePen = MakePen(SelectionBrush, 2, 0, 0);
    private static readonly Pen RotateLinePen = MakePen(SelectionBrush, 1.6, 4, 4);

    private enum SelectMode
    {
        None,
        Lasso,
        Move,
        Scale,
        Rotate
    }

    private sealed class LiveStroke
    {
        public readonly List<Point> Points = new();
        public readonly DrawingVisual Visual = new();
        public Color Color;
        public double Width;
    }

    private readonly VisualCollection _visuals;
    private readonly Dictionary<Stroke, DrawingVisual> _strokeVisuals = new();
    private readonly Dictionary<int, LiveStroke> _lives = new();
    private readonly DrawingVisual _overlay = new();

    private NotePage _page = new();
    private ToolKind _tool = ToolKind.Pen;

    private int _eraseId = -1;
    private List<Stroke> _eraseBase = new();
    private Point _erasePrev;
    private bool _eraserActive;
    private Point _eraserPoint;

    private readonly List<Stroke> _selection = new();
    private readonly List<Point> _lasso = new();
    private Rect _selBounds;
    private SelectMode _selMode = SelectMode.None;
    private int _selId = -1;
    private Point _selStart;
    private List<Point[]> _selOriginals = new();
    private Matrix _selMatrix = Matrix.Identity;
    private int _scaleCorner = -1;
    private Point _selCenterStart;
    private Point[] _selCornersStart = new Point[4];

    public InkSurface()
    {
        _visuals = new VisualCollection(this);
        _visuals.Add(_overlay);
        ClipToBounds = true;
        Focusable = false;
    }

    public Color PenColor { get; set; } = Colors.White;
    public double PenWidth { get; set; } = 8;

    public event EventHandler? StrokesChanged;
    public event EventHandler? SelectionChanged;

    public bool HasSelection => _selection.Count > 0;
    public Rect SelectionBounds => _selBounds;

    protected override int VisualChildrenCount => _visuals.Count;

    protected override Visual GetVisualChild(int index) => _visuals[index];

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
    }

    // ---------------------------------------------------------------- 公共接口

    public void SetPage(NotePage page)
    {
        _page = page;
        _selection.Clear();
        _selMode = SelectMode.None;
        _lasso.Clear();
        ClearLive();
        RebuildAll();
        StrokesChanged?.Invoke(this, EventArgs.Empty);
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetTool(ToolKind tool)
    {
        _tool = tool;
        ClearLive();
        if (tool != ToolKind.Select)
        {
            ClearSelection();
        }
    }

    private void ClearLive()
    {
        foreach (var live in _lives.Values)
        {
            _visuals.Remove(live.Visual);
        }

        _lives.Clear();
        _eraserActive = false;
    }

    public void Undo()
    {
        if (!_page.Undo())
        {
            return;
        }

        _selection.Clear();
        _selMode = SelectMode.None;
        RebuildAll();
        StrokesChanged?.Invoke(this, EventArgs.Empty);
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Redo()
    {
        if (!_page.Redo())
        {
            return;
        }

        _selection.Clear();
        _selMode = SelectMode.None;
        RebuildAll();
        StrokesChanged?.Invoke(this, EventArgs.Empty);
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ClearPage()
    {
        if (_page.Strokes.Count == 0)
        {
            return;
        }

        _page.Replace(new List<Stroke>());
        _selection.Clear();
        _selMode = SelectMode.None;
        RebuildAll();
        StrokesChanged?.Invoke(this, EventArgs.Empty);
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    public void DeleteSelection()
    {
        if (_selection.Count == 0)
        {
            return;
        }

        var rest = _page.Strokes.Where(s => !_selection.Contains(s)).ToList();
        _page.Replace(rest);
        _selection.Clear();
        _selMode = SelectMode.None;
        RebuildAll();
        StrokesChanged?.Invoke(this, EventArgs.Empty);
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>全选当前页所有笔迹。</summary>
    public void SelectAll()
    {
        if (_page.Strokes.Count == 0)
        {
            return;
        }

        _selection.Clear();
        _selection.AddRange(_page.Strokes);
        _selMode = SelectMode.None;
        _lasso.Clear();
        UpdateSelectionBounds();
        DrawOverlay();
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    public void DuplicateSelection()
    {
        if (_selection.Count == 0)
        {
            return;
        }

        var list = new List<Stroke>(_page.Strokes);
        var clones = new List<Stroke>();

        foreach (var stroke in _selection)
        {
            var points = stroke.Points.Select(p => new Point(p.X + 24, p.Y + 24)).ToArray();
            var clone = new Stroke(points, stroke.Color, stroke.Width);
            list.Add(clone);
            clones.Add(clone);
        }

        _page.Replace(list);
        _selection.Clear();
        _selection.AddRange(clones);
        RebuildAll();
        UpdateSelectionBounds();
        DrawOverlay();
        StrokesChanged?.Invoke(this, EventArgs.Empty);
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ClearSelection()
    {
        _selection.Clear();
        _selMode = SelectMode.None;
        _lasso.Clear();
        DrawOverlay();
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    // ---------------------------------------------------------------- 输入已拆到 InkSurface.Input.cs

    // ---------------------------------------------------------------- 笔

    private void BeginStroke(int id, Point p)
    {
        var live = new LiveStroke { Color = PenColor, Width = PenWidth };
        live.Points.Add(p);
        _visuals.Insert(Math.Max(0, _visuals.Count - 1), live.Visual);
        _lives[id] = live;
        RedrawLive(live);
    }

    private void MoveStroke(int id, Point p)
    {
        if (!_lives.TryGetValue(id, out var live))
        {
            return;
        }

        var last = live.Points[^1];
        if ((p - last).Length < 1.2)
        {
            return;
        }

        live.Points.Add(p);
        RedrawLive(live);
    }

    private void EndStroke(int id)
    {
        if (!_lives.Remove(id, out var live))
        {
            return;
        }

        _visuals.Remove(live.Visual);

        var stroke = new Stroke(live.Points.ToArray(), live.Color, live.Width);
        var list = new List<Stroke>(_page.Strokes) { stroke };
        _page.Replace(list);

        var visual = CreateStrokeVisual(stroke);
        _strokeVisuals[stroke] = visual;
        _visuals.Insert(Math.Max(0, _visuals.Count - 1), visual);

        StrokesChanged?.Invoke(this, EventArgs.Empty);
    }

    private static void RedrawLive(LiveStroke live)
    {
        using var dc = live.Visual.RenderOpen();
        DrawStroke(dc, live.Points, live.Color, live.Width);
    }

    // ---------------------------------------------------------------- 橡皮已拆到 InkSurface.Eraser.cs

    // ---------------------------------------------------------------- 选择已在 InkSurface.Selection.cs

    // ---------------------------------------------------------------- 渲染

    private void RebuildAll()
    {
        _visuals.Clear();
        _strokeVisuals.Clear();

        foreach (var stroke in _page.Strokes)
        {
            var visual = CreateStrokeVisual(stroke);
            _strokeVisuals[stroke] = visual;
            _visuals.Add(visual);
        }

        _visuals.Add(_overlay);
        DrawOverlay();
    }

    private void SyncVisuals(List<Stroke> strokes)
    {
        var set = new HashSet<Stroke>(strokes);

        foreach (var key in _strokeVisuals.Keys.ToList())
        {
            if (set.Contains(key))
            {
                continue;
            }

            _visuals.Remove(_strokeVisuals[key]);
            _strokeVisuals.Remove(key);
        }

        foreach (var stroke in strokes)
        {
            if (_strokeVisuals.ContainsKey(stroke))
            {
                continue;
            }

            var visual = CreateStrokeVisual(stroke);
            _strokeVisuals[stroke] = visual;
            _visuals.Insert(Math.Max(0, _visuals.Count - 1), visual);
        }
    }

    private static DrawingVisual CreateStrokeVisual(Stroke stroke)
    {
        var visual = new DrawingVisual();
        using var dc = visual.RenderOpen();
        DrawStroke(dc, stroke.Points, stroke.Color, stroke.Width);
        return visual;
    }

    private static void DrawStroke(DrawingContext dc, IReadOnlyList<Point> points, Color color, double width) =>
        StrokePainter.Draw(dc, points, color, width);

    private void DrawOverlay()
    {
        using var dc = _overlay.RenderOpen();

        if (_eraserActive)
        {
            var rect = new Rect(
                _eraserPoint.X - EraserW / 2,
                _eraserPoint.Y - EraserH / 2,
                EraserW,
                EraserH);

            var outline = new SolidColorBrush(Color.FromArgb(0xB4, 0xFF, 0xFF, 0xFF));
            outline.Freeze();
            var fill = new SolidColorBrush(Color.FromArgb(0x1C, 0xFF, 0xFF, 0xFF));
            fill.Freeze();

            dc.DrawRoundedRectangle(fill, new Pen(outline, 1.5), rect, 6, 6);
            return;
        }

        if (_selMode == SelectMode.Lasso && _lasso.Count > 1)
        {
            var geometry = new StreamGeometry();
            using (var ctx = geometry.Open())
            {
                ctx.BeginFigure(_lasso[0], true, true);
                ctx.PolyLineTo(_lasso.Skip(1).ToArray(), true, true);
            }

            geometry.Freeze();

            var fill = new SolidColorBrush(Color.FromArgb(0x16, 0x7C, 0xD3, 0xA8));
            fill.Freeze();
            dc.DrawGeometry(fill, SelectionPen, geometry);
            return;
        }

        if (_selection.Count == 0 || _selBounds.IsEmpty)
        {
            return;
        }

        dc.DrawRectangle(null, SelectionPen, _selBounds);

        for (var i = 0; i < 4; i++)
        {
            var c = CornerPoint(i);
            dc.DrawRectangle(Brushes.White, HandlePen, new Rect(c.X - 6, c.Y - 6, 12, 12));
        }

        var rotate = RotateHandle();
        dc.DrawLine(
            RotateLinePen,
            new Point(_selBounds.X + _selBounds.Width / 2, _selBounds.Y + _selBounds.Height),
            rotate);
        dc.DrawEllipse(Brushes.White, HandlePen, rotate, 12, 12);
    }

    // ---------------------------------------------------------------- 工具

    private static Point[] TransformPoints(Point[] points, Matrix matrix)
    {
        var result = new Point[points.Length];
        for (var i = 0; i < points.Length; i++)
        {
            result[i] = matrix.Transform(points[i]);
        }

        return result;
    }

    private static Brush MakeBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static Pen MakePen(Brush brush, double thickness, double dash, double gap)
    {
        var pen = new Pen(brush, thickness);
        if (dash > 0 && gap > 0)
        {
            pen.DashStyle = new DashStyle(new[] { dash, gap }, 0);
        }

        pen.Freeze();
        return pen;
    }
}
