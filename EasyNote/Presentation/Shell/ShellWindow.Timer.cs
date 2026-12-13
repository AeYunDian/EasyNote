// SPDX-License-Identifier: GPL-3.0-only
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using EasyNote.Features.Timer;
using EasyNote.Presentation.Timer;

namespace EasyNote.Presentation.Shell;

/// <summary>
/// 计时器面板与全屏遮罩。
/// </summary>
public partial class ShellWindow
{
    private TimerPanel? _timerPanel;

    // ---------------------------------------------------------------- 计时器

    private void OpenTimer()
    {
        HideFlyout();

        if (_timerPanel != null)
        {
            // 已经打开：重新显示并居中，置于计时器层最前
            _timerPanel.Visibility = Visibility.Visible;
            CenterTimerPanel(_timerPanel);
            Panel.SetZIndex(_timerPanel, ZOrder.Timer);
            return;
        }

        var panel = new TimerPanel();
        panel.FullscreenRequested += (_, _) => ShowTimerOverlay(panel.Timer);
        panel.CloseRequested += (_, _) => CloseTimerPanel();

        _timerPanel = panel;
        TimerLayer.Children.Add(panel);
        CenterTimerPanel(panel);
    }

    private void CenterTimerPanel(TimerPanel panel)
    {
        var width = Root.ActualWidth > 1 ? Root.ActualWidth : 1920;
        var height = Root.ActualHeight > 1 ? Root.ActualHeight : 1080;

        Canvas.SetLeft(panel, (width - panel.Width) / 2);
        Canvas.SetTop(panel, (height - panel.Height) / 2);
    }

    private void CloseTimerPanel()
    {
        if (_timerPanel is null)
        {
            return;
        }

        HideTimerOverlay();

        TimerLayer.Children.Remove(_timerPanel);
        _timerPanel.StopTimer();
        _timerPanel = null;
    }

    private void ShowTimerOverlay(ClassTimer timer)
    {
        HideTimerOverlay();

        // 全屏倒计时期间收起页面侧栏，避免遮挡
        CloseSidebar();

        _timerPanel?.SetVisible(false);

        _overlayTimer = timer;
        timer.Changed += OnOverlayTick;

        UpdateOverlayText();
        TimerOverlay.Visibility = Visibility.Visible;
    }

    private void HideTimerOverlay()
    {
        var wasVisible = TimerOverlay.Visibility == Visibility.Visible;

        if (_overlayTimer != null)
        {
            _overlayTimer.Changed -= OnOverlayTick;
            _overlayTimer = null;
        }

        TimerOverlay.Visibility = Visibility.Collapsed;

        if (wasVisible)
        {
            _timerPanel?.SetVisible(true);
        }
    }

    private void OnOverlayTick(object? sender, EventArgs e) => UpdateOverlayText();

    private void UpdateOverlayText()
    {
        if (_overlayTimer is null)
        {
            return;
        }

        if (_overlayTimer.Phase == TimerPhase.Finished)
        {
            OverlayDigits.Text = "倒计时已结束";
            OverlayDigits.FontSize = 136;
            OverlayDigits.FontWeight = FontWeights.Bold;
            OverlayDigits.Foreground = Brushes.White;
            return;
        }

        OverlayDigits.FontSize = 300;
        OverlayDigits.FontWeight = FontWeights.Normal;

        var remaining = _overlayTimer.Remaining;
        if (remaining < TimeSpan.Zero)
        {
            remaining = TimeSpan.Zero;
        }

        var total = (int)Math.Ceiling(remaining.TotalSeconds);
        OverlayDigits.Text = $"{total / 3600:00}:{total % 3600 / 60:00}:{total % 60:00}";
        OverlayDigits.Foreground = remaining.TotalSeconds <= 10
            ? new SolidColorBrush(Color.FromRgb(0xFF, 0x5A, 0x5F))
            : Brushes.White;
    }

    private void TimerOverlay_Click(object sender, MouseButtonEventArgs e)
    {
        HideTimerOverlay();
        e.Handled = true;
    }

    private void TimerOverlay_Touch(object sender, TouchEventArgs e)
    {
        HideTimerOverlay();
        e.Handled = true;
    }
}
