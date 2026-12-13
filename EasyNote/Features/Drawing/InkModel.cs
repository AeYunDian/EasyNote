// SPDX-License-Identifier: GPL-3.0-only
using System.Windows;
using System.Windows.Media;

namespace EasyNote.Features.Drawing;

public enum ToolKind
{
    Select,
    Pen,
    Eraser
}

/// <summary>
/// 笔。除构造外不再修改，所有变换都生成新对象，撤销用列表快照即可。
/// </summary>
public sealed class Stroke
{
    public IReadOnlyList<Point> Points { get; }
    public Color Color { get; }
    public double Width { get; }
    public Rect Bounds { get; }

    public Stroke(IReadOnlyList<Point> points, Color color, double width)
    {
        Points = points;
        Color = color;
        Width = width;
        Bounds = ComputeBounds(points, width);
    }

    public Stroke WithPoints(IReadOnlyList<Point> points) => new(points, Color, Width);

    private static Rect ComputeBounds(IReadOnlyList<Point> points, double width)
    {
        if (points.Count == 0)
        {
            return Rect.Empty;
        }

        double minX = points[0].X, maxX = points[0].X;
        double minY = points[0].Y, maxY = points[0].Y;

        for (var i = 1; i < points.Count; i++)
        {
            var p = points[i];
            if (p.X < minX) minX = p.X;
            if (p.X > maxX) maxX = p.X;
            if (p.Y < minY) minY = p.Y;
            if (p.Y > maxY) maxY = p.Y;
        }

        var rect = new Rect(minX, minY, maxX - minX, maxY - minY);
        rect.Inflate(width / 2 + 1, width / 2 + 1);
        return rect;
    }
}

/// <summary>
/// 一页。撤销/重做直接保存「列表快照」；因为 Stroke 不可变，快照只存引用，成本很低。
/// </summary>
public sealed class NotePage
{
    private const int MaxUndo = 50;

    private readonly List<List<Stroke>> _undo = new();
    private readonly List<List<Stroke>> _redo = new();
    private List<Stroke>? _transactionStart;

    public List<Stroke> Strokes { get; private set; } = new();

    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;

    public void BeginTransaction() => _transactionStart = Strokes;

    public void SetDuringTransaction(List<Stroke> strokes) => Strokes = strokes;

    public void EndTransaction()
    {
        if (_transactionStart is null)
        {
            return;
        }

        if (!ReferenceEquals(_transactionStart, Strokes))
        {
            PushUndo(_transactionStart);
        }

        _transactionStart = null;
    }
    /// <summary>
    /// 加载用：直接替换内容，且不进入撤销栈。
    /// </summary>
    public void Load(List<Stroke> strokes)
    {
        _undo.Clear();
        _redo.Clear();
        _transactionStart = null;
        Strokes = strokes;
    }
    public void Replace(List<Stroke> strokes)
    {
        PushUndo(Strokes);
        Strokes = strokes;
    }

    public bool Undo()
    {
        if (_undo.Count == 0)
        {
            return false;
        }

        _redo.Add(Strokes);
        Strokes = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        return true;
    }

    public bool Redo()
    {
        if (_redo.Count == 0)
        {
            return false;
        }

        _undo.Add(Strokes);
        if (_undo.Count > MaxUndo)
        {
            _undo.RemoveAt(0);
        }

        Strokes = _redo[^1];
        _redo.RemoveAt(_redo.Count - 1);
        return true;
    }

    private void PushUndo(List<Stroke> snapshot)
    {
        _undo.Add(snapshot);
        if (_undo.Count > MaxUndo)
        {
            _undo.RemoveAt(0);
        }

        _redo.Clear();
    }
}

public sealed class NoteDocument
{
    public const int MaxPages = 200;

    public List<NotePage> Pages { get; } = new() { new NotePage() };
}
