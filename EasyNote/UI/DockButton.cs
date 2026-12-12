// SPDX-License-Identifier: GPL-3.0-only
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Path = System.Windows.Shapes.Path;

namespace EasyNote.UI;

/// <summary>
/// Dock 按钮。浅灰半透明胶囊里放深灰图标 + 小字，激活时整块变亮绿实心。
/// </summary>
public sealed class DockButton : Border
{
    public static readonly Color InkColor = Color.FromRgb(0x33, 0x33, 0x33);
    public static readonly Color SecondaryColor = Color.FromRgb(0x4A, 0x4A, 0x4A);
    public static readonly Color ActiveColor = Color.FromRgb(0x00, 0xC4, 0x6A);

    private static readonly Brush InkBrush = Freeze(new SolidColorBrush(InkColor));
    private static readonly Brush SecondaryBrush = Freeze(new SolidColorBrush(SecondaryColor));
    private static readonly Brush ActiveBrush = Freeze(new SolidColorBrush(ActiveColor));
    private static readonly Brush HoverBrush = Freeze(new SolidColorBrush(Color.FromArgb(0x22, 0x00, 0x00, 0x00)));
    private static readonly Brush PressedBrush = Freeze(new SolidColorBrush(Color.FromArgb(0x38, 0x00, 0x00, 0x00)));

    private readonly Path _icon = new();
    private readonly TextBlock _label = new();
    private bool _filled;
    private bool _active;

    public event EventHandler? Clicked;

    public DockButton(string label, string pathData, bool filled = false, double width = 72)
        : this(label, Geometry.Parse(pathData), filled, width)
    {
    }

    public DockButton(string label, Geometry geometry, bool filled = false, double width = 72)
    {
        Width = width;
        Height = 60;
        Background = Brushes.Transparent;
        CornerRadius = new CornerRadius(4);
        SnapsToDevicePixels = true;

        _filled = filled;
        _icon.Data = geometry;
        _icon.Width = 20;
        _icon.Height = 20;
        _icon.Stretch = Stretch.Uniform;
        _icon.HorizontalAlignment = HorizontalAlignment.Center;
        ApplyIconStyle();

        _label.Text = label;
        _label.FontSize = 11;
        _label.Foreground = SecondaryBrush;
        _label.HorizontalAlignment = HorizontalAlignment.Center;
        _label.Margin = new Thickness(0, 3, 0, 0);

        var panel = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        panel.Children.Add(_icon);
        panel.Children.Add(_label);
        Child = panel;

        TouchDown += OnTouchDown;
        TouchUp += OnTouchUp;
        MouseLeftButtonUp += OnMouseUp;
        MouseLeftButtonDown += OnMouseDown;
        MouseEnter += OnMouseEnter;
        MouseLeave += OnMouseLeave;
        IsEnabledChanged += OnIsEnabledChanged;
    }

    public void SetActive(bool active)
    {
        _active = active;
        Background = active ? ActiveBrush : Brushes.Transparent;
        _icon.Stroke = active ? Brushes.White : InkBrush;
        _icon.Fill = _filled ? (active ? Brushes.White : InkBrush) : null;
        _label.Foreground = active ? Brushes.White : SecondaryBrush;
    }

    public void SetIcon(string pathData, bool filled) => SetIcon(Geometry.Parse(pathData), filled);

    public void SetIcon(Geometry geometry, bool filled)
    {
        _filled = filled;
        _icon.Data = geometry;
        ApplyIconStyle();
        SetActive(_active);
    }

    public void SetLabel(string text) => _label.Text = text;

    private void ApplyIconStyle()
    {
        if (_filled)
        {
            _icon.Fill = InkBrush;
            _icon.Stroke = null;
            _icon.StrokeThickness = 0;
            return;
        }

        _icon.Fill = null;
        _icon.Stroke = InkBrush;
        _icon.StrokeThickness = 1.7;
        _icon.StrokeLineJoin = PenLineJoin.Round;
        _icon.StrokeStartLineCap = PenLineCap.Round;
        _icon.StrokeEndLineCap = PenLineCap.Round;
    }

    private void OnTouchDown(object? sender, TouchEventArgs e)
    {
        e.Handled = true;
        CaptureTouch(e.TouchDevice);
        if (!_active)
        {
            Background = PressedBrush;
        }
    }

    private void OnTouchUp(object? sender, TouchEventArgs e)
    {
        e.Handled = true;
        ReleaseTouchCapture(e.TouchDevice);
        if (!_active)
        {
            Background = Brushes.Transparent;
        }

        Raise();
    }

    private void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.StylusDevice != null)
        {
            return;
        }

        if (!_active)
        {
            Background = PressedBrush;
        }
    }

    private void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (e.StylusDevice != null)
        {
            return;
        }

        e.Handled = true;
        if (!_active)
        {
            Background = Brushes.Transparent;
        }

        Raise();
    }

    private void Raise()
    {
        if (IsEnabled)
        {
            Clicked?.Invoke(this, EventArgs.Empty);
        }
    }

    private void OnMouseEnter(object sender, MouseEventArgs e)
    {
        if (!_active && IsEnabled)
        {
            Background = HoverBrush;
        }
    }

    private void OnMouseLeave(object sender, MouseEventArgs e)
    {
        if (!_active)
        {
            Background = Brushes.Transparent;
        }
    }

    private void OnIsEnabledChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        Opacity = IsEnabled ? 1 : 0.35;
    }

    private static Brush Freeze(Brush brush)
    {
        brush.Freeze();
        return brush;
    }
}
