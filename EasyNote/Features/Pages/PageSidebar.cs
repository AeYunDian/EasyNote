// SPDX-License-Identifier: GPL-3.0-only
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using EasyNote.Features.Drawing;
using EasyNote.UI;

namespace EasyNote.Features.Pages;

/// <summary>
/// 右侧页面侧栏：竖向缩略图列表。
/// 底部的翻页条由 ShellWindow 把 Dock 的右岛整个搬进来复用。
/// </summary>
public sealed class PageSidebar : UserControl
{
    public const double PanelWidth = 248;

    private static readonly Brush PanelBrush = Make(Color.FromRgb(0xF4, 0xF5, 0xF4));
    private static readonly Brush CanvasBrush = Make(StrokePainter.CanvasColor);
    private static readonly Brush AccentBrush = Make(Color.FromRgb(0x00, 0xC4, 0x6A));
    private static readonly Brush ThinBorderBrush = Make(Color.FromArgb(0x24, 0x00, 0x00, 0x00));
    private static readonly Brush HoverBrush = Make(Color.FromArgb(0x12, 0x00, 0x00, 0x00));
    private static readonly Brush TextBrush = Make(Color.FromRgb(0x33, 0x33, 0x33));
    private static readonly Brush MutedBrush = Make(Color.FromRgb(0x77, 0x77, 0x77));

    private readonly StackPanel _items = new();
    private readonly ScrollViewer _scroller;
    private readonly List<Card> _cards = new();
    private readonly List<int> _queue = new();

    private NoteDocument? _doc;
    private Size _canvasSize = new(1920, 1080);
    private int _current;
    private bool _pumping;
    private int _tapId = -1;
    private Point _tapStart;

    public event Action<int>? PageSelected;

    /// <summary>底部放 Dock 右岛的空位。</summary>
    public Grid PageBarHost { get; } = new() { Height = 72 };

    private sealed class Card
    {
        public required int Index { get; init; }
        public required FrameworkElement Root { get; init; }
        public required Border Frame { get; init; }
        public required Image Preview { get; init; }
        public required TextBlock Number { get; init; }
    }

    public PageSidebar()
    {
        Width = PanelWidth;
        HorizontalAlignment = HorizontalAlignment.Right;
        VerticalAlignment = VerticalAlignment.Stretch;
        Visibility = Visibility.Collapsed;

        var background = new Border { Background = PanelBrush, Opacity = 0.86 };
        var divider = new Border
        {
            Width = 1,
            HorizontalAlignment = HorizontalAlignment.Left,
            Background = ThinBorderBrush
        };

        _scroller = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            PanningMode = PanningMode.VerticalOnly,
            PanningDeceleration = 0.001,
            Margin = new Thickness(16, 16, 6, 0),
            Content = _items
        };

        // 滚动容器会接管触摸，卡片的 TouchUp 收不到；在滚动层统一做「轻点」判定
        _scroller.PreviewTouchDown += OnScrollerTouchDown;
        _scroller.PreviewTouchUp += OnScrollerTouchUp;

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        Grid.SetRow(_scroller, 0);
        Grid.SetRow(PageBarHost, 1);
        root.Children.Add(_scroller);
        root.Children.Add(PageBarHost);

        var layout = new Grid();
        layout.Children.Add(background);
        layout.Children.Add(divider);
        layout.Children.Add(root);
        Content = layout;
    }

    // ---------------------------------------------------------------- 对外接口

    public void Bind(NoteDocument document, Size canvasSize)
    {
        _doc = document;
        _canvasSize = canvasSize;
    }

    public void Open(int currentIndex)
    {
        if (_doc is null)
        {
            return;
        }

        _current = currentIndex;
        Rebuild();
        UpdateSelection();
        ScrollToCurrent();
        Visibility = Visibility.Visible;
    }

    public void Close() => Visibility = Visibility.Collapsed;

    public bool IsOpen => Visibility == Visibility.Visible;

    public void SetCurrent(int index, bool scroll)
    {
        _current = index;

        if (!IsOpen)
        {
            return;
        }

        if (_doc is null || _cards.Count != _doc.Pages.Count)
        {
            Rebuild();
        }

        UpdateSelection();

        if (scroll)
        {
            ScrollToCurrent();
        }

        Pump(restart: true);
    }

    /// <summary>页数变化（加页）后重建列表。</summary>
    public void RefreshPages()
    {
        if (!IsOpen)
        {
            return;
        }

        Rebuild();
        UpdateSelection();
        ScrollToCurrent();
    }

    /// <summary>某页内容变化，重画它的缩略图。</summary>
    public void Invalidate(NotePage page)
    {
        if (!IsOpen || _doc is null)
        {
            return;
        }

        var index = _doc.Pages.IndexOf(page);
        if (index < 0 || index >= _cards.Count)
        {
            return;
        }

        _cards[index].Preview.Source = ThumbnailRenderer.Render(page, _canvasSize);
    }

    // ---------------------------------------------------------------- 构建

    private void Rebuild()
    {
        if (_doc is null)
        {
            return;
        }

        _items.Children.Clear();
        _cards.Clear();
        _queue.Clear();
        _pumping = false;

        for (var i = 0; i < _doc.Pages.Count; i++)
        {
            var card = CreateCard(i);
            _cards.Add(card);
            _items.Children.Add(card.Root);
        }

        QueueThumbnails();
    }

    private Card CreateCard(int index)
    {
        var number = new TextBlock
        {
            Text = (index + 1).ToString(),
            FontSize = 12,
            Foreground = MutedBrush,
            Margin = new Thickness(2, 0, 0, 4)
        };

        var preview = new Image
        {
            Width = ThumbnailRenderer.Width,
            Height = ThumbnailRenderer.Height,
            Stretch = Stretch.Fill
        };

        var frame = new Border
        {
            Width = ThumbnailRenderer.Width,
            Height = ThumbnailRenderer.Height,
            Background = CanvasBrush,
            BorderBrush = ThinBorderBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            ClipToBounds = true,
            Child = preview
        };

        var host = new StackPanel
        {
            Width = ThumbnailRenderer.Width,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 14)
        };
        host.Children.Add(number);
        host.Children.Add(frame);

        var area = new Border
        {
            Tag = index,
            Width = ThumbnailRenderer.Width,
            HorizontalAlignment = HorizontalAlignment.Center,
            Background = Brushes.Transparent,
            CornerRadius = new CornerRadius(8),
            Child = host
        };

        // 不拦截 TouchDown，让 ScrollViewer 能正常手指滑动；只有「点一下没移动」才算选页
        var downPoint = default(Point);
        area.TouchDown += (_, e) => downPoint = e.GetTouchPoint(area).Position;
        area.TouchUp += (_, e) =>
        {
            var point = e.GetTouchPoint(area).Position;
            if ((point - downPoint).Length > 10)
            {
                return;
            }

            PageSelected?.Invoke(index);
        };
        area.MouseLeftButtonUp += (_, e) =>
        {
            if (e.StylusDevice != null)
            {
                return;
            }

            PageSelected?.Invoke(index);
        };
        area.MouseEnter += (_, _) => area.Background = HoverBrush;
        area.MouseLeave += (_, _) => area.Background = Brushes.Transparent;

        return new Card
        {
            Index = index,
            Root = area,
            Frame = frame,
            Preview = preview,
            Number = number
        };
    }

    private void OnScrollerTouchDown(object sender, TouchEventArgs e)
    {
        if (_tapId != -1)
        {
            return;
        }

        _tapId = e.TouchDevice.Id;
        _tapStart = e.GetTouchPoint(_scroller).Position;
    }

    private void OnScrollerTouchUp(object sender, TouchEventArgs e)
    {
        if (e.TouchDevice.Id != _tapId)
        {
            return;
        }

        _tapId = -1;

        var point = e.GetTouchPoint(_scroller).Position;
        if ((point - _tapStart).Length > 10)
        {
            // 位移超过阈值，按滚动处理，不切页
            return;
        }

        var index = FindCardIndex(point);
        if (index >= 0)
        {
            PageSelected?.Invoke(index);
        }
    }

    private int FindCardIndex(Point point)
    {
        var hit = VisualTreeHelper.HitTest(_scroller, point);
        var node = hit?.VisualHit;

        while (node != null && !ReferenceEquals(node, _scroller))
        {
            if (node is FrameworkElement { Tag: int index })
            {
                return index;
            }

            node = VisualTreeHelper.GetParent(node);
        }

        return -1;
    }

    private void QueueThumbnails()
    {
        if (_doc is null)
        {
            return;
        }

        _queue.Clear();

        for (var d = -2; d <= 2; d++)
        {
            var i = _current + d;
            if (i >= 0 && i < _doc.Pages.Count && _cards[i].Preview.Source is null)
            {
                _queue.Add(i);
            }
        }

        for (var i = 0; i < _cards.Count; i++)
        {
            if (_cards[i].Preview.Source is null && !_queue.Contains(i))
            {
                _queue.Add(i);
            }
        }

        Pump(restart: true);
    }

    private void Pump(bool restart)
    {
        if (restart)
        {
            _pumping = false;
        }

        if (_pumping || _doc is null)
        {
            return;
        }

        _pumping = true;
        var done = 0;

        while (_queue.Count > 0 && done < 3)
        {
            var index = _queue[0];
            _queue.RemoveAt(0);

            if (index < 0 || index >= _cards.Count)
            {
                continue;
            }

            var card = _cards[index];
            if (card.Preview.Source is null)
            {
                card.Preview.Source = ThumbnailRenderer.Render(_doc.Pages[index], _canvasSize);
            }

            done++;
        }

        _pumping = false;

        if (_queue.Count > 0)
        {
            Dispatcher.BeginInvoke(new Action(() => Pump(restart: false)), DispatcherPriority.Background);
        }
    }

    // ---------------------------------------------------------------- 状态

    private void UpdateSelection()
    {
        for (var i = 0; i < _cards.Count; i++)
        {
            var selected = i == _current;
            _cards[i].Frame.BorderBrush = selected ? AccentBrush : ThinBorderBrush;
            _cards[i].Frame.BorderThickness = selected ? new Thickness(2) : new Thickness(1);
            _cards[i].Number.Foreground = selected ? TextBrush : MutedBrush;
        }
    }

    private void ScrollToCurrent()
    {
        if (_current >= 0 && _current < _cards.Count)
        {
            _cards[_current].Frame.BringIntoView();
        }
    }

    private static Brush Make(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
