// SPDX-License-Identifier: GPL-3.0-only
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using EasyNote.Features.Timer;
using EasyNote.UI;

namespace EasyNote.Presentation.Timer;

/// <summary>
/// 计时器面板：主窗口内的覆盖层，层序由 ShellWindow 的 ZIndex 管理。
/// </summary>
public partial class TimerPanel : UserControl
{
    private static readonly FontFamily Mono = new("Consolas");
    private static readonly FontFamily Chinese = new("Microsoft YaHei UI");
    private static readonly Brush Ink = Freeze(new SolidColorBrush(Color.FromRgb(0x33, 0x33, 0x33)));
    private static readonly Brush Secondary = Freeze(new SolidColorBrush(Color.FromRgb(0x99, 0x99, 0x99)));
    private static readonly Brush Warning = Freeze(new SolidColorBrush(Color.FromRgb(0xFF, 0x5A, 0x5F)));

    private readonly ClassTimer _timer = new();
    private readonly TextBlock[] _digits = new TextBlock[6];
    private readonly List<TextBlock> _colons = new();
    private readonly List<Button> _steppers = new();

    private readonly DispatcherTimer _idle = new() { Interval = TimeSpan.FromSeconds(5) };
    private bool _compact;
    private bool _faded;
    private bool _compactPressed;
    private bool _compactMoved;
    private Point _compactLast;
    private Point _dragStartScreen;
    private double _dragStartLeft;
    private double _dragStartTop;
    private int _compactTouchId = -1;
    private TimerPhase? _lastPhase;

    private bool _fullPressed;
    private bool _fullMoved;
    private Point _fullLast;
    private Point _fullStartScreen;
    private double _fullStartLeft;
    private double _fullStartTop;

    private const double CompactWidth = 600;
    private const double CompactHeight = 150;
    private const double FullWidth = 690;
    private const double FullHeight = 432;

    public event EventHandler? FullscreenRequested;
    public event EventHandler? CloseRequested;

    public TimerPanel()
    {
        InitializeComponent();

        BuildDigits();
        SoundEffects.Preload();

        _timer.Changed += (_, _) => Refresh();
        _timer.SecondChanged += OnSecondChanged;
        _timer.Finished += (_, _) => SoundEffects.PlayEnding();

        _idle.Tick += (_, _) => CollapseToCompact();
        Loaded += (_, _) => ResetIdle();
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible)
            {
                ResetIdle();
            }
            else
            {
                _idle.Stop();
            }
        };
        PreviewMouseDown += (_, _) => ResetIdle();
        PreviewTouchDown += (_, _) => ResetIdle();

        Refresh();
    }

    public ClassTimer Timer => _timer;

    /// <summary>面板被移除时停止计时，避免后台继续走。</summary>
    public void StopTimer() => _timer.Stop();

    /// <summary>全屏倒计时时临时隐藏面板（不影响计时）。</summary>
    public void SetVisible(bool visible) =>
        Visibility = visible ? Visibility.Visible : Visibility.Collapsed;

    // ---------------------------------------------------------------- 构建

    private void BuildDigits()
    {
        for (var i = 0; i < 6; i++)
        {
            // for 的循环变量被闭包共享，必须拷贝
            var index = i;

            var cell = new Grid { Width = 88 };
            cell.RowDefinitions.Add(new RowDefinition { Height = new GridLength(34) });
            cell.RowDefinitions.Add(new RowDefinition { Height = new GridLength(140) });
            cell.RowDefinitions.Add(new RowDefinition { Height = new GridLength(34) });

            // 平铺浅灰 + 底部一条柔和阴影
            var stripHost = new Grid { Margin = new Thickness(3, 0, 3, 0) };
            var stripBase = new Border
            {
                CornerRadius = new CornerRadius(3),
                Background = new SolidColorBrush(Color.FromRgb(0xF8, 0xF9, 0xF9))
            };
            var stripShadow = new Border
            {
                Height = 30,
                VerticalAlignment = VerticalAlignment.Bottom,
                CornerRadius = new CornerRadius(0, 0, 3, 3),
                Background = new LinearGradientBrush(
                    Colors.Transparent,
                    Color.FromArgb(0x14, 0x00, 0x00, 0x00),
                    new Point(0, 0),
                    new Point(0, 1))
            };
            stripHost.Children.Add(stripBase);
            stripHost.Children.Add(stripShadow);
            Grid.SetRow(stripHost, 1);
            cell.Children.Add(stripHost);

            var plus = StepButton("+", () => _timer.AddDigit(index, 1));
            Grid.SetRow(plus, 0);
            var minus = StepButton("−", () => _timer.AddDigit(index, -1));
            Grid.SetRow(minus, 2);

            var digit = new TextBlock
            {
                Text = "0",
                FontFamily = Mono,
                FontSize = 96,
                FontWeight = FontWeights.Normal,
                Foreground = Ink,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetRow(digit, 1);

            cell.Children.Add(plus);
            cell.Children.Add(digit);
            cell.Children.Add(minus);

            _digits[i] = digit;
            _steppers.Add(plus);
            _steppers.Add(minus);

            // 时 / 分 / 秒：贴在数字底纹的右下角
            if (i == 1 || i == 3 || i == 5)
            {
                var unit = new TextBlock
                {
                    Text = i == 1 ? "时" : i == 3 ? "分" : "秒",
                    FontFamily = Chinese,
                    FontSize = 12,
                    Foreground = Secondary,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(0, 0, 6, 10)
                };
                Grid.SetRow(unit, 1);
                cell.Children.Add(unit);
            }

            DigitsHost.Children.Add(cell);

            if (i == 1 || i == 3)
            {
                AddColon();
            }
        }
    }

    private void AddColon()
    {
        var colon = new TextBlock
        {
            Text = ":",
            FontFamily = Mono,
            FontSize = 76,
            FontWeight = FontWeights.Normal,
            Foreground = Ink,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(2, 0, 2, 10)
        };

        _colons.Add(colon);
        DigitsHost.Children.Add(colon);
    }

    private Button StepButton(string glyph, Action onClick)
    {
        var button = new Button
        {
            Style = (Style)FindResource("UiStepButton"),
            Width = 46,
            Height = 30,
            Padding = new Thickness(0),
            Margin = new Thickness(0, 2, 0, 2),
            Content = new TextBlock
            {
                Text = glyph,
                FontFamily = Mono,
                FontSize = 19,
                FontWeight = FontWeights.Bold,
                Foreground = Secondary,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };

        button.Click += (_, _) => onClick();
        return button;
    }

    // ---------------------------------------------------------------- 状态

    private void OnPrimaryClicked(object? sender, EventArgs e)
    {
        switch (_timer.Phase)
        {
            case TimerPhase.Idle:
                _timer.Start();
                break;
            case TimerPhase.Running:
                _timer.Pause();
                break;
            case TimerPhase.Paused:
                _timer.Resume();
                break;
            case TimerPhase.Finished:
                _timer.Reset();
                _timer.Start();
                break;
        }
    }

    private void OnFullscreenClicked(object? sender, EventArgs e) =>
        FullscreenRequested?.Invoke(this, EventArgs.Empty);

    private void OnResetClicked(object? sender, EventArgs e) => _timer.Reset();

    private void OnCloseRequested(object? sender, EventArgs e) =>
        CloseRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>完整态拖动：按在按钮以外的位置都能拖；只有真正移动了才捕获鼠标。</summary>
    private void OnWindowMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_compact)
        {
            return;
        }

        if (e.OriginalSource is DependencyObject source && FindButton(source) != null)
        {
            return;
        }

        _fullPressed = true;
        _fullMoved = false;
        _fullLast = e.GetPosition(this);
        _fullStartScreen = PointToScreen(_fullLast);
        _fullStartLeft = CanvasLeft();
        _fullStartTop = CanvasTop();

        // 这里不捕获、不标记 Handled：否则播放键等子控件收不到点击
        ResetIdle();
    }

    private void OnWindowMouseMove(object sender, MouseEventArgs e)
    {
        if (!_fullPressed || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        var position = e.GetPosition(this);

        if (!_fullMoved && (position - _fullLast).Length > 4)
        {
            _fullMoved = true;

            // 捕获必须落在 Grid 上（事件处理也挂在 Grid），捕获到外层会导致 Grid 收不到 MouseUp
            (sender as UIElement)?.CaptureMouse();
        }

        if (!_fullMoved)
        {
            return;
        }

        var dpi = VisualTreeHelper.GetDpi(this);
        var screen = PointToScreen(position);

        Canvas.SetLeft(this, _fullStartLeft + (screen.X - _fullStartScreen.X) / dpi.DpiScaleX);
        Canvas.SetTop(this, _fullStartTop + (screen.Y - _fullStartScreen.Y) / dpi.DpiScaleY);
        e.Handled = true;
    }

    private void OnWindowMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_fullPressed)
        {
            return;
        }

        _fullPressed = false;
        _fullMoved = false;
        (sender as UIElement)?.ReleaseMouseCapture();
    }

    private void OnWindowLostCapture(object sender, MouseEventArgs e) => _fullPressed = false;

    private static Button? FindButton(DependencyObject? node)
    {
        while (node != null)
        {
            if (node is ButtonBase button)
            {
                return button as Button;
            }

            node = node is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(node)
                : LogicalTreeHelper.GetParent(node);
        }

        return null;
    }

    private void OnSecondChanged(int seconds)
    {
        if (seconds is >= 1 and <= 3)
        {
            SoundEffects.PlayWarning();
        }
    }

    private void Refresh()
    {
        var idle = _timer.Phase == TimerPhase.Idle;
        var finished = _timer.Phase == TimerPhase.Finished;

        DigitsHost.Visibility = finished ? Visibility.Collapsed : Visibility.Visible;
        FinishedText.Visibility = finished ? Visibility.Visible : Visibility.Collapsed;

        if (!finished)
        {
            var remaining = _timer.Remaining;
            if (remaining < TimeSpan.Zero)
            {
                remaining = TimeSpan.Zero;
            }

            var total = (int)Math.Ceiling(remaining.TotalSeconds);
            var warning = _timer.Phase != TimerPhase.Idle && remaining.TotalSeconds <= 10;

            var values = new[]
            {
                total / 36000 % 10,
                total / 3600 % 10,
                total % 3600 / 600,
                total / 60 % 10,
                total % 60 / 10,
                total % 10
            };

            for (var i = 0; i < 6; i++)
            {
                _digits[i].Text = values[i].ToString();
                _digits[i].Foreground = warning ? Warning : Ink;
            }

            foreach (var colon in _colons)
            {
                colon.Foreground = warning ? Warning : Ink;
            }
        }

        foreach (var step in _steppers)
        {
            step.Visibility = idle ? Visibility.Visible : Visibility.Hidden;
        }

        FullButton.IsEnabled = _timer.Phase == TimerPhase.Running;
        ResetButton.IsEnabled = _timer.Phase is TimerPhase.Paused or TimerPhase.Finished;
        PlayButton.IsPlaying = _timer.Phase == TimerPhase.Running;

        // 只有正在计时才会自动收起；变成暂停/结束/空闲时自动展开
        if (_lastPhase != _timer.Phase)
        {
            _lastPhase = _timer.Phase;

            if (_timer.Phase == TimerPhase.Running)
            {
                ResetIdle();
            }
            else
            {
                _idle.Stop();

                if (_compact)
                {
                    ExpandFromCompact();
                }
            }
        }

        UpdateCompactText();
    }

    // ---------------------------------------------------------------- 收起态

    private void ResetIdle()
    {
        if (_compact || !IsVisible || _timer.Phase != TimerPhase.Running)
        {
            return;
        }

        _idle.Stop();
        _idle.Start();
    }

    private void CollapseToCompact()
    {
        _idle.Stop();

        if (_compact || !IsVisible || _timer.Phase != TimerPhase.Running)
        {
            return;
        }

        _compact = true;
        UpdateCompactText();

        var centerX = CanvasLeft() + Width / 2;
        var centerY = CanvasTop() + Height / 2;

        FullPanel.Visibility = Visibility.Collapsed;
        CompactPanel.Visibility = Visibility.Visible;

        Width = CompactWidth;
        Height = CompactHeight;
        Canvas.SetLeft(this, centerX - CompactWidth / 2);
        Canvas.SetTop(this, centerY - CompactHeight / 2);
    }

    private void ExpandFromCompact()
    {
        if (!_compact)
        {
            return;
        }

        _compact = false;

        var centerX = CanvasLeft() + Width / 2;
        var centerY = CanvasTop() + Height / 2;

        CompactPanel.Visibility = Visibility.Collapsed;
        FullPanel.Visibility = Visibility.Visible;

        Width = FullWidth;
        Height = FullHeight;
        Canvas.SetLeft(this, centerX - FullWidth / 2);
        Canvas.SetTop(this, centerY - FullHeight / 2);

        ResetIdle();
    }

    private void UpdateCompactText()
    {
        var remaining = _timer.Remaining;
        if (remaining < TimeSpan.Zero)
        {
            remaining = TimeSpan.Zero;
        }

        var total = (int)Math.Ceiling(remaining.TotalSeconds);
        var warning = _timer.Phase != TimerPhase.Idle && remaining.TotalSeconds <= 10;

        CompactDigits.Text = $"{total / 3600:00}:{total % 3600 / 60:00}:{total % 60:00}";
        CompactDigits.Foreground = warning ? Warning : Ink;
    }

    private void OnToggleOpacity(object? sender, EventArgs e)
    {
        _faded = !_faded;
        CompactBg.Opacity = _faded ? 0.35 : 1.0;
        ResetIdle();
    }

    private void OnCompactMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source && FindButton(source) != null)
        {
            return;
        }

        _compactPressed = true;
        _compactMoved = false;
        _compactLast = e.GetPosition(this);
        _dragStartScreen = PointToScreen(_compactLast);
        _dragStartLeft = CanvasLeft();
        _dragStartTop = CanvasTop();
        CompactPanel.CaptureMouse();
        e.Handled = true;
        ResetIdle();
    }

    private void OnCompactMouseMove(object sender, MouseEventArgs e)
    {
        if (!_compactPressed || !CompactPanel.IsMouseCaptured)
        {
            return;
        }

        var position = e.GetPosition(this);

        if (!_compactMoved && (position - _compactLast).Length > 4)
        {
            _compactMoved = true;
        }

        if (!_compactMoved)
        {
            return;
        }

        // 用屏幕坐标算位移，避免窗口内坐标随面板移动产生抽搐
        var dpi = VisualTreeHelper.GetDpi(this);
        var screen = PointToScreen(position);

        Canvas.SetLeft(this, _dragStartLeft + (screen.X - _dragStartScreen.X) / dpi.DpiScaleX);
        Canvas.SetTop(this, _dragStartTop + (screen.Y - _dragStartScreen.Y) / dpi.DpiScaleY);
    }

    private void OnCompactMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_compactPressed)
        {
            return;
        }

        _compactPressed = false;
        CompactPanel.ReleaseMouseCapture();
        e.Handled = true;

        if (_compactMoved)
        {
            ResetIdle();
        }
        else
        {
            ExpandFromCompact();
        }
    }

    private void OnCompactTouchDown(object sender, TouchEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source && FindButton(source) != null)
        {
            return;
        }

        if (_compactTouchId != -1)
        {
            return;
        }

        _compactTouchId = e.TouchDevice.Id;
        _compactPressed = true;
        _compactMoved = false;
        _compactLast = e.GetTouchPoint(this).Position;
        _dragStartScreen = PointToScreen(_compactLast);
        _dragStartLeft = CanvasLeft();
        _dragStartTop = CanvasTop();

        CompactPanel.CaptureTouch(e.TouchDevice);
        e.Handled = true;
        ResetIdle();
    }

    private void OnCompactTouchMove(object sender, TouchEventArgs e)
    {
        if (e.TouchDevice.Id != _compactTouchId || !_compactPressed)
        {
            return;
        }

        var position = e.GetTouchPoint(this).Position;

        if (!_compactMoved && (position - _compactLast).Length > 4)
        {
            _compactMoved = true;
        }

        if (!_compactMoved)
        {
            return;
        }

        var dpi = VisualTreeHelper.GetDpi(this);
        var screen = PointToScreen(position);

        Canvas.SetLeft(this, _dragStartLeft + (screen.X - _dragStartScreen.X) / dpi.DpiScaleX);
        Canvas.SetTop(this, _dragStartTop + (screen.Y - _dragStartScreen.Y) / dpi.DpiScaleY);
    }

    private void OnCompactTouchUp(object sender, TouchEventArgs e)
    {
        if (e.TouchDevice.Id != _compactTouchId)
        {
            return;
        }

        _compactTouchId = -1;
        _compactPressed = false;
        CompactPanel.ReleaseTouchCapture(e.TouchDevice);
        e.Handled = true;

        if (_compactMoved)
        {
            ResetIdle();
        }
        else
        {
            ExpandFromCompact();
        }
    }

    private double CanvasLeft()
    {
        var value = Canvas.GetLeft(this);
        return double.IsNaN(value) ? 0 : value;
    }

    private double CanvasTop()
    {
        var value = Canvas.GetTop(this);
        return double.IsNaN(value) ? 0 : value;
    }

    private static Brush Freeze(Brush brush)
    {
        brush.Freeze();
        return brush;
    }
}
