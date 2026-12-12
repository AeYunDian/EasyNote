// SPDX-License-Identifier: GPL-3.0-only
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace EasyNote.UI.Controls;

public partial class UiButton : UserControl
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(UiButton), new PropertyMetadata(string.Empty, OnVisualChanged));

    public static readonly DependencyProperty IconProperty = DependencyProperty.Register(
        nameof(Icon), typeof(string), typeof(UiButton), new PropertyMetadata(string.Empty, OnVisualChanged));

    public static readonly DependencyProperty IsPrimaryProperty = DependencyProperty.Register(
        nameof(IsPrimary), typeof(bool), typeof(UiButton), new PropertyMetadata(false, OnVisualChanged));

    public static readonly DependencyProperty FilledProperty = DependencyProperty.Register(
        nameof(Filled), typeof(bool), typeof(UiButton), new PropertyMetadata(false, OnVisualChanged));

    private static readonly Brush PrimaryBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x00, 0xC4, 0x6A)));
    private static readonly Brush GhostTextBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x66, 0x66, 0x66)));

    private readonly Path _icon = new()
    {
        Width = 16,
        Height = 16,
        Stretch = Stretch.Uniform,
        StrokeThickness = 1.8,
        StrokeLineJoin = PenLineJoin.Round,
        StrokeStartLineCap = PenLineCap.Round,
        StrokeEndLineCap = PenLineCap.Round,
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(0, 0, 7, 0),
        Visibility = Visibility.Collapsed
    };

    private readonly TextBlock _label = new()
    {
        FontSize = 14,
        VerticalAlignment = VerticalAlignment.Center
    };

    private readonly StackPanel _content = new()
    {
        Orientation = Orientation.Horizontal,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center
    };

    public event EventHandler? Clicked;

    public UiButton()
    {
        InitializeComponent();
        _content.Children.Add(_icon);
        _content.Children.Add(_label);
        Btn.Content = _content;
        IsEnabledChanged += (_, _) => Opacity = IsEnabled ? 1 : 0.35;
        Loaded += (_, _) => UpdateVisual();
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public string Icon
    {
        get => (string)GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public bool IsPrimary
    {
        get => (bool)GetValue(IsPrimaryProperty);
        set => SetValue(IsPrimaryProperty, value);
    }

    public bool Filled
    {
        get => (bool)GetValue(FilledProperty);
        set => SetValue(FilledProperty, value);
    }

    private static void OnVisualChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((UiButton)d).UpdateVisual();

    private void UpdateVisual()
    {
        if (Btn is null) return;

        _label.Text = Text;

        var hasIcon = !string.IsNullOrWhiteSpace(Icon);
        _icon.Visibility = hasIcon ? Visibility.Visible : Visibility.Collapsed;

        if (hasIcon)
        {
            _icon.Data = Geometry.Parse(Icon);
        }

        var foreground = IsPrimary ? Brushes.White : GhostTextBrush;
        _label.Foreground = foreground;

        if (Filled)
        {
            _icon.Fill = foreground;
            _icon.Stroke = null;
            _icon.StrokeThickness = 0;
        }
        else
        {
            _icon.Fill = null;
            _icon.Stroke = foreground;
            _icon.StrokeThickness = 1.8;
        }

        Btn.Background = IsPrimary ? PrimaryBrush : Brushes.Transparent;
    }

    private void OnClick(object sender, RoutedEventArgs e) => Clicked?.Invoke(this, EventArgs.Empty);

    private static Brush Freeze(Brush brush)
    {
        brush.Freeze();
        return brush;
    }
}