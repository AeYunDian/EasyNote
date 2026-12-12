// SPDX-License-Identifier: GPL-3.0-only
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace EasyNote.UI;

/// <summary>
/// 通用可点区域：面板行、工具条按钮。
/// </summary>
public sealed class TapArea : Border
{
    private static readonly Brush HoverBrush = Make(Color.FromArgb(0x14, 0x00, 0x00, 0x00));
    private static readonly Brush PressedBrush = Make(Color.FromArgb(0x26, 0x00, 0x00, 0x00));

    private readonly Border _highlight;

    public event EventHandler? Clicked;

    public TapArea(object? content, double cornerRadius = 12)
    {
        Background = Brushes.Transparent;
        CornerRadius = new CornerRadius(cornerRadius);

        _highlight = new Border
        {
            CornerRadius = new CornerRadius(cornerRadius),
            Background = Brushes.Transparent
        };

        var grid = new Grid();
        grid.Children.Add(_highlight);
        if (content is UIElement element)
        {
            grid.Children.Add(element);
        }

        Child = grid;

        TouchDown += (_, e) =>
        {
            e.Handled = true;
            CaptureTouch(e.TouchDevice);
            _highlight.Background = PressedBrush;
        };
        TouchUp += (_, e) =>
        {
            e.Handled = true;
            ReleaseTouchCapture(e.TouchDevice);
            _highlight.Background = Brushes.Transparent;
            Clicked?.Invoke(this, EventArgs.Empty);
        };
        MouseLeftButtonDown += (_, e) =>
        {
            if (e.StylusDevice != null) return;
            _highlight.Background = PressedBrush;
        };
        MouseLeftButtonUp += (_, e) =>
        {
            if (e.StylusDevice != null) return;
            e.Handled = true;
            _highlight.Background = HoverBrush;
            Clicked?.Invoke(this, EventArgs.Empty);
        };
        MouseEnter += (_, _) => _highlight.Background = HoverBrush;
        MouseLeave += (_, _) => _highlight.Background = Brushes.Transparent;
    }

    public TapArea() : this(new Grid())
    {
    }

    private static Brush Make(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
