// SPDX-License-Identifier: GPL-3.0-only
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace EasyNote.UI;

/// <summary>
/// UI 套件的统一取值与控件工厂。所有自绘控件都从这里拿颜色和尺寸，避免各处硬编码。
/// </summary>
public static class UiTheme
{
    public static readonly Color Accent = Color.FromRgb(0x00, 0xC4, 0x6A);
    public static readonly Color Ink = Color.FromRgb(0x33, 0x33, 0x33);
    public static readonly Color InkSoft = Color.FromRgb(0x66, 0x66, 0x66);
    public static readonly Color Danger = Color.FromRgb(0xFF, 0x5A, 0x5F);
    public static readonly Color Surface = Colors.White;

    public static readonly Brush AccentBrush = Make(Accent);
    public static readonly Brush InkBrush = Make(Ink);
    public static readonly Brush InkSoftBrush = Make(InkSoft);
    public static readonly Brush DangerBrush = Make(Danger);
    public static readonly Brush HoverBrush = Make(Color.FromArgb(0x14, 0, 0, 0));
    public static readonly Brush PressedBrush = Make(Color.FromArgb(0x26, 0, 0, 0));

    public const double ButtonRadius = 8;
    public const double IconSize = 18;

    public static Path Icon(string pathData, double size = IconSize, Brush? stroke = null, double thickness = 1.7)
    {
        var path = new Path
        {
            Data = Geometry.Parse(pathData),
            Width = size,
            Height = size,
            Stretch = Stretch.Uniform,
            Stroke = stroke ?? InkSoftBrush,
            StrokeThickness = thickness,
            StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            VerticalAlignment = VerticalAlignment.Center
        };

        return path;
    }

    public static Path FilledIcon(string pathData, double size, Brush fill)
    {
        var path = new Path
        {
            Data = Geometry.Parse(pathData),
            Width = size,
            Height = size,
            Stretch = Stretch.Uniform,
            Fill = fill,
            VerticalAlignment = VerticalAlignment.Center
        };

        return path;
    }

    public static TextBlock Label(string text, double size = 14, Brush? foreground = null, FontWeight? weight = null)
    {
        return new TextBlock
        {
            Text = text,
            FontSize = size,
            Foreground = foreground ?? InkSoftBrush,
            FontWeight = weight ?? FontWeights.Normal,
            VerticalAlignment = VerticalAlignment.Center
        };
    }

    public static StackPanel Row(UIElement icon, string text, double gap = 8)
    {
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

        icon.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, gap, 0));
        row.Children.Add(icon);
        row.Children.Add(Label(text));
        return row;
    }

    private static Brush Make(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
