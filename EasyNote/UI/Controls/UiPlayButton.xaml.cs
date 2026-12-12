// SPDX-License-Identifier: GPL-3.0-only
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace EasyNote.UI.Controls;

/// <summary>
/// 圆形播放 / 暂停开关。三角形视觉重心偏左，所以播放时整体右移几像素。
/// </summary>
public partial class UiPlayButton : UserControl
{
    private const string PlayIcon = "M 9 5 L 19 12 L 9 19 Z";
    private const string PauseIcon = "M 8 5 H 11 V 19 H 8 Z M 13 5 H 16 V 19 H 13 Z";

    public static readonly DependencyProperty IsPlayingProperty = DependencyProperty.Register(
        nameof(IsPlaying), typeof(bool), typeof(UiPlayButton), new PropertyMetadata(false, OnPlayingChanged));

    private static readonly Brush Accent = Freeze(new SolidColorBrush(Color.FromRgb(0x00, 0xC4, 0x6A)));

    private readonly Path _icon = new()
    {
        Width = 30,
        Height = 30,
        Stretch = Stretch.Uniform,
        Fill = Accent,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
        Data = Geometry.Parse(PlayIcon),
        Margin = new Thickness(4, 0, 0, 0)
    };

    public event EventHandler? Clicked;

    public UiPlayButton()
    {
        InitializeComponent();
        Btn.Content = _icon;
        Btn.Click += (_, _) => Clicked?.Invoke(this, EventArgs.Empty);
    }

    public bool IsPlaying
    {
        get => (bool)GetValue(IsPlayingProperty);
        set => SetValue(IsPlayingProperty, value);
    }

    private static void OnPlayingChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var control = (UiPlayButton)d;
        control._icon.Data = Geometry.Parse(control.IsPlaying ? PauseIcon : PlayIcon);

        // 播放三角形右侧是空的，视觉上会偏左，补一点右移
        control._icon.Margin = control.IsPlaying ? new Thickness(0) : new Thickness(4, 0, 0, 0);
    }

    private static Brush Freeze(Brush brush)
    {
        brush.Freeze();
        return brush;
    }
}
