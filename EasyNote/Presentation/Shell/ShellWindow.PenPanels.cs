// SPDX-License-Identifier: GPL-3.0-only
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using EasyNote.Features.Drawing;
using EasyNote.UI;
using Path = System.Windows.Shapes.Path;

namespace EasyNote.Presentation.Shell;

/// <summary>
/// 笔面板（颜色 + 三档粗细）与橡皮面板（滑动清空）。
/// </summary>
public partial class ShellWindow
{
    private FrameworkElement BuildPenPanel()
    {
        var panel = NewPanel(364, 236);
        var root = new Grid { Margin = new Thickness(18) };
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        // 左侧：三档粗细，垂直排列
        var sizes = new StackPanel
        {
            Orientation = Orientation.Vertical,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 12, 0)
        };

        for (var i = 0; i < 3; i++)
        {
            sizes.Children.Add(SizeSwatch(i));
        }

        Grid.SetColumn(sizes, 0);
        root.Children.Add(sizes);

        // 右侧：12 色 4 × 3
        var grid = new Grid();
        for (var c = 0; c < 4; c++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition());
        }

        for (var r = 0; r < 3; r++)
        {
            grid.RowDefinitions.Add(new RowDefinition());
        }

        _colorChecks.Clear();

        for (var i = 0; i < Palette.Length; i++)
        {
            var tile = ColorTile(i);
            Grid.SetRow(tile, i / 4);
            Grid.SetColumn(tile, i % 4);
            grid.Children.Add(tile);
        }

        Grid.SetColumn(grid, 1);
        root.Children.Add(grid);

        panel.Child = root;
        return panel;
    }

    private Border ColorTile(int index)
    {
        var color = Palette[index];

        var swatch = new Border
        {
            Width = 56,
            Height = 56,
            CornerRadius = new CornerRadius(4),
            Background = new SolidColorBrush(color),
            BorderBrush = color == Colors.White ? new SolidColorBrush(Color.FromRgb(0xD5, 0xDB, 0xD8)) : null,
            BorderThickness = color == Colors.White ? new Thickness(1) : new Thickness(0)
        };

        var check = new Border
        {
            Width = 28,
            Height = 28,
            CornerRadius = new CornerRadius(14),
            Background = Brushes.White,
            BorderBrush = AccentBrush,
            BorderThickness = new Thickness(2),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = index == _colorIndex ? Visibility.Visible : Visibility.Collapsed,
            Child = new Path
            {
                Data = Geometry.Parse("M 6 12 L 10.5 16.5 L 18 7.5"),
                Stroke = AccentBrush,
                StrokeThickness = 2.6,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Width = 14,
                Height = 14,
                Stretch = Stretch.Uniform
            }
        };

        _colorChecks.Add(check);

        var host = new Grid();
        host.Children.Add(swatch);
        host.Children.Add(check);

        var area = new TapArea(host, 6) { Margin = new Thickness(4) };
        area.Clicked += (_, _) =>
        {
            _colorIndex = index;
            Surface.PenColor = Palette[index];
            UpdateColorChecks();
        };

        return area;
    }

    private void UpdateColorChecks()
    {
        for (var i = 0; i < _colorChecks.Count; i++)
        {
            _colorChecks[i].Visibility = i == _colorIndex ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private Border SizeSwatch(int index)
    {
        var diameter = index switch { 0 => 6, 1 => 12, _ => 20 };

        var dot = new Ellipse
        {
            Width = diameter,
            Height = diameter,
            Fill = InkBrush,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

        var box = new Border
        {
            Width = 35,
            Height = 35,
            CornerRadius = new CornerRadius(50),
            Background = index == _sizeIndex ? AccentBrush : Brushes.Transparent,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = dot
        };

        var area = new TapArea(box, 12) { Width = 52, Height = 52, Margin = new Thickness(4) };
        area.Clicked += (_, _) =>
        {
            _sizeIndex = index;
            Surface.PenWidth = Sizes[index];
            HideFlyout();
            ToggleFlyout(_penBtn, BuildPenPanel);
        };

        return area;
    }

    private FrameworkElement BuildEraserPanel()
    {
        var panel = NewPanel(260, 96);

        var hint = new TextBlock
        {
            Text = "滑动以清除全屏",
            FontSize = 14,
            Foreground = SecondaryBrush,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

        var thumb = new Border
        {
            Width = 32,
            Height = 32,
            CornerRadius = new CornerRadius(16),
            Background = Brushes.White,
            BorderBrush = ThumbBorderBrush,
            BorderThickness = new Thickness(2),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0)
        };

        var transform = new TranslateTransform();
        thumb.RenderTransform = transform;

        var inner = new Grid();
        inner.Children.Add(hint);
        inner.Children.Add(thumb);

        var track = new Border
        {
            Width = 240,
            Height = 48,
            CornerRadius = new CornerRadius(14),
            Background = TrackBrush,
            BorderBrush = TrackBorderBrush,
            BorderThickness = new Thickness(1),
            Child = inner
        };

        const double travel = 190;
        var current = 0.0;

        void ApplyArmed(bool armed)
        {
            hint.Text = armed ? "松手清除全屏" : "滑动以清除全屏";
            hint.Foreground = armed ? DangerBrush : SecondaryBrush;
            thumb.Background = armed ? ArmedThumbBrush : Brushes.White;
            thumb.BorderBrush = armed ? DangerBrush : ThumbBorderBrush;
        }

        void SetThumb(double value)
        {
            current = Math.Clamp(value, 0, travel);
            transform.X = current;
            ApplyArmed(current >= travel * 0.92);
        }

        void Finish()
        {
            if (current >= travel * 0.92)
            {
                HideFlyout();
                Surface.ClearPage();
                SetTool(ToolKind.Pen);
                return;
            }

            var animation = new DoubleAnimation(0, TimeSpan.FromMilliseconds(220))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };

            animation.Completed += (_, _) =>
            {
                transform.BeginAnimation(TranslateTransform.XProperty, null);
                transform.X = 0;
                current = 0;
                ApplyArmed(false);
            };

            transform.BeginAnimation(TranslateTransform.XProperty, animation);
        }

        track.TouchDown += (_, e) =>
        {
            e.Handled = true;
            track.CaptureTouch(e.TouchDevice);
            transform.BeginAnimation(TranslateTransform.XProperty, null);
            SetThumb(e.GetTouchPoint(track).Position.X - 24);
        };

        track.TouchMove += (_, e) =>
        {
            if (track.AreAnyTouchesCaptured)
            {
                SetThumb(e.GetTouchPoint(track).Position.X - 24);
            }
        };

        track.TouchUp += (_, e) =>
        {
            e.Handled = true;
            track.ReleaseTouchCapture(e.TouchDevice);
            Finish();
        };

        track.MouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            track.CaptureMouse();
            transform.BeginAnimation(TranslateTransform.XProperty, null);
            SetThumb(e.GetPosition(track).X - 24);
        };

        track.MouseMove += (_, e) =>
        {
            if (track.IsMouseCaptured)
            {
                SetThumb(e.GetPosition(track).X - 24);
            }
        };

        track.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            track.ReleaseMouseCapture();
            Finish();
        };

        var host = new Grid();
        host.Children.Add(track);
        panel.Child = host;
        return panel;
    }
}
