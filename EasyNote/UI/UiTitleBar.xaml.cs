// SPDX-License-Identifier: GPL-3.0-only
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace EasyNote.UI;

/// <summary>
/// 自定义标题栏：标题 + 圆形关闭按钮 + 拖动窗口。
/// 按在按钮上时不触发拖动，避免“点关闭变成拖窗口”。
/// </summary>
public partial class UiTitleBar : UserControl
{
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title),
        typeof(string),
        typeof(UiTitleBar),
        new PropertyMetadata(string.Empty));

    public event EventHandler? CloseRequested;

    public UiTitleBar()
    {
        InitializeComponent();
    }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    private void OnPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source && FindButton(source) != null)
        {
            return;
        }

        if (e.ButtonState == MouseButtonState.Pressed)
        {
            Window.GetWindow(this)?.DragMove();
        }
    }

    private void OnCloseClick(object? sender, EventArgs e) => CloseRequested?.Invoke(this, EventArgs.Empty);

    private static Button? FindButton(DependencyObject? node)
    {
        while (node != null)
        {
            if (node is Button button)
            {
                return button;
            }

            node = node is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(node)
                : LogicalTreeHelper.GetParent(node);
        }

        return null;
    }
}
