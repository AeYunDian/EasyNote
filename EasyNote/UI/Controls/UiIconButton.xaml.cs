// SPDX-License-Identifier: GPL-3.0-only
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace EasyNote.UI.Controls;

/// <summary>
/// 方形悬浮底的图标按钮（关闭 / 最小化等）。
/// </summary>
public partial class UiIconButton : UserControl
{
    public static readonly DependencyProperty IconProperty = DependencyProperty.Register(
        nameof(Icon), typeof(string), typeof(UiIconButton), new PropertyMetadata(string.Empty, OnIconChanged));

    public static readonly DependencyProperty IconBrushProperty = DependencyProperty.Register(
        nameof(IconBrush), typeof(Brush), typeof(UiIconButton), new PropertyMetadata(Brushes.Gray, OnIconChanged));

    public static readonly DependencyProperty FilledProperty = DependencyProperty.Register(
        nameof(Filled), typeof(bool), typeof(UiIconButton), new PropertyMetadata(false, OnIconChanged));

    private readonly Path _path = new()
    {
        Width = 14,
        Height = 14,
        Stretch = Stretch.Uniform,
        StrokeThickness = 2,
        StrokeLineJoin = PenLineJoin.Round,
        StrokeStartLineCap = PenLineCap.Round,
        StrokeEndLineCap = PenLineCap.Round,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center
    };

    public event EventHandler? Clicked;

    public UiIconButton()
    {
        InitializeComponent();
        Btn.Content = _path;
        Btn.Click += (_, _) => Clicked?.Invoke(this, EventArgs.Empty);
        Loaded += (_, _) => UpdateVisual();
    }

    public string Icon
    {
        get => (string)GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public Brush IconBrush
    {
        get => (Brush)GetValue(IconBrushProperty);
        set => SetValue(IconBrushProperty, value);
    }

    public bool Filled
    {
        get => (bool)GetValue(FilledProperty);
        set => SetValue(FilledProperty, value);
    }

    private static void OnIconChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((UiIconButton)d).UpdateVisual();

    private void UpdateVisual()
    {
        if (_path is null)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(Icon))
        {
            _path.Data = Geometry.Parse(Icon);
        }

        if (Filled)
        {
            _path.Fill = IconBrush;
            _path.Stroke = null;
        }
        else
        {
            _path.Fill = null;
            _path.Stroke = IconBrush;
        }
    }
}
