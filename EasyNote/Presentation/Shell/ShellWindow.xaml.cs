// SPDX-License-Identifier: GPL-3.0-only
using EasyNote.Features.Drawing;
using EasyNote.Features.Storage;
using EasyNote.Features.Timer;
using EasyNote.Presentation.Timer;
using EasyNote.UI;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using EasyNote.UI.Dialogs;
using Path = System.Windows.Shapes.Path;

namespace EasyNote.Presentation.Shell;

public partial class ShellWindow : Window
{
    private static readonly Color[] Palette =
    {
        Color.FromRgb(0xE8, 0x11, 0x2D), // 红
        Colors.Black,                   // 黑
        Color.FromRgb(0xF7, 0x94, 0x1D), // 橙
        Color.FromRgb(0xFF, 0xC2, 0x0E), // 黄
        Color.FromRgb(0x24, 0x22, 0x8F), // 深蓝
        Color.FromRgb(0x2D, 0x6C, 0xDF), // 蓝
        Color.FromRgb(0x1E, 0x6B, 0x34), // 深绿
        Color.FromRgb(0x6F, 0xD4, 0x4B), // 浅绿
        Color.FromRgb(0xEC, 0x0F, 0x8C), // 品红
        Color.FromRgb(0x4E, 0x9A, 0xA8), // 青灰
        Color.FromRgb(0x8B, 0x73, 0x55), // 棕
        Colors.White                    // 白
    };

    private static readonly double[] Sizes = { 2, 4, 8 };
    private DocumentMetadata _meta = new();
    private string? _currentPath;
    private bool _dirty;
    private static readonly Brush InkBrush = Freeze(Color.FromRgb(0x1A, 0x2B, 0x25));
    private static readonly Brush SecondaryBrush = Freeze(Color.FromRgb(0x5D, 0x6E, 0x66));
    private static readonly Brush DangerBrush = Freeze(Color.FromRgb(0xC0, 0x39, 0x2B));
    private static readonly Brush DividerBrush = Freeze(Color.FromRgb(0xEC, 0xF0, 0xEE));
    private static readonly Brush SoftBrush = Freeze(Color.FromRgb(0xF2, 0xF6, 0xF4));
    private static readonly Brush TrackBrush = Freeze(Color.FromRgb(0xF1, 0xF4, 0xF2));
    private static readonly Brush TrackBorderBrush = Freeze(Color.FromRgb(0xE4, 0xE9, 0xE6));
    private static readonly Brush ThumbBorderBrush = Freeze(Color.FromRgb(0xB9, 0xC2, 0xBD));
    private static readonly Brush ArmedThumbBrush = Freeze(Color.FromRgb(0xFF, 0xEC, 0xEA));
    private static readonly Brush SeparatorBrush = Freeze(Color.FromArgb(0x1C, 0x00, 0x00, 0x00));
    private static readonly Brush AccentBrush = Freeze(Color.FromRgb(0x00, 0xC4, 0x6A));

    private readonly NoteDocument _doc = new();

    private int _pageIndex;
    private ToolKind _tool = ToolKind.Pen;
    private int _colorIndex = 11;
    private int _sizeIndex = 1;

    private DockButton _menuBtn = null!;
    private DockButton _minBtn = null!;
    private DockButton _selectBtn = null!;
    private DockButton _penBtn = null!;
    private DockButton _eraserBtn = null!;
    private DockButton _undoBtn = null!;
    private DockButton _moreBtn = null!;
    private DockButton _prevBtn = null!;
    private DockButton _nextBtn = null!;
    private TextBlock _pageText = null!;

    private Border? _flyout;
    private FrameworkElement? _flyoutAnchor;
    private ClassTimer? _overlayTimer;
    private bool _closing;
    private readonly List<Border> _colorChecks = new();


    public ShellWindow()
    {

        InitializeComponent();

        #if DEBUG
            TestLabel.Visibility = Visibility.Visible;
            TestLabel2.Visibility = Visibility.Visible;
        #endif
        BuildDock();
        BuildSidebar();
        BuildSelectionBar();

        SoundEffects.Preload();

        Surface.PenColor = Palette[_colorIndex];
        Surface.PenWidth = Sizes[_sizeIndex];
        Surface.SetPage(CurrentPage);
        Surface.SetTool(_tool);

        Surface.StrokesChanged += (_, _) =>
        {
            UpdateUndoState();
            _sidebar?.Invalidate(CurrentPage);
            MarkDirty();
        };
        Surface.SelectionChanged += (_, _) => UpdateSelectionBar();

        UpdateToolButtons();
        UpdatePageUi();
        UpdateUndoState();
        UpdateUndoState();
        UpdateWindowTitle();

        SizeChanged += (_, _) => UpdateIslandClips();
        Loaded += (_, _) =>
        {
            UpdateIslandClips();
            Surface.Focus();
        };

        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                HideFlyout();
                CloseSidebar();
            }
        };
    }

    private NotePage CurrentPage => _doc.Pages[_pageIndex];

    // ---------------------------------------------------------------- Dock

    private void BuildDock()
    {
        _menuBtn = new DockButton("菜单", Icons.Menu, filled: true);
        _menuBtn.Clicked += (_, _) => ToggleFlyout(_menuBtn, BuildMenuPanel);

        _minBtn = new DockButton("最小化", Icons.Minimize, filled: true);
        _minBtn.Clicked += (_, _) => Minimize();

        _selectBtn = new DockButton("选择", Icons.Pointer, filled: true);
        _selectBtn.Clicked += (_, _) => OnSelectClick();

        _penBtn = new DockButton("笔", Icons.Pencil, filled: true);
        _penBtn.Clicked += (_, _) => OnPenClick();

        _eraserBtn = new DockButton("橡皮", Icons.Eraser, filled: true);
        _eraserBtn.Clicked += (_, _) => OnEraserClick();

        _undoBtn = new DockButton("撤销", Icons.Undo, filled: true);
        _undoBtn.Clicked += (_, _) => Surface.Undo();

        _moreBtn = new DockButton("更多", Icons.More, filled: true);
        _moreBtn.Clicked += (_, _) => ToggleFlyout(_moreBtn, BuildMorePanel);

        _prevBtn = new DockButton("上一页", Icons.ChevronLeft, filled: true);
        _prevBtn.Clicked += (_, _) => GoPage(-1);

        _nextBtn = new DockButton("下一页", Icons.ChevronRight, filled: true);
        _nextBtn.Clicked += (_, _) => NextOrCreate();

        _pageText = new TextBlock
        {
            Text = "1 / 1",
            FontSize = 16,
            FontWeight = FontWeights.SemiBold,
            Foreground = InkBrush,
            TextAlignment = TextAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center
        };

        var pageLabel = new TextBlock
        {
            Text = "页码",
            FontSize = 10,
            Foreground = SecondaryBrush,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 1, 0, 0)
        };

        var pageHost = new StackPanel
        {
            Width = 80,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        pageHost.Children.Add(_pageText);
        pageHost.Children.Add(pageLabel);

        _pageHost = pageHost;

        pageHost.TouchDown += (_, e) =>
        {
            e.Handled = true;
            pageHost.CaptureTouch(e.TouchDevice);
        };
        pageHost.TouchUp += (_, e) =>
        {
            e.Handled = true;
            pageHost.ReleaseTouchCapture(e.TouchDevice);
            ToggleSidebarFromPageText();
        };
        pageHost.MouseLeftButtonUp += (_, e) =>
        {
            if (e.StylusDevice != null)
            {
                return;
            }

            e.Handled = true;
            ToggleSidebarFromPageText();
        };

        LeftBar.Children.Add(_menuBtn);
        LeftBar.Children.Add(_minBtn);
        SetGap(_menuBtn, true);
        SetGap(_minBtn, false);

        var sepForMore = MakeSeparator();
        CenterBar.Children.Add(_selectBtn);
        CenterBar.Children.Add(_penBtn);
        CenterBar.Children.Add(_eraserBtn);
        CenterBar.Children.Add(_undoBtn);
        CenterBar.Children.Add(sepForMore);
        CenterBar.Children.Add(_moreBtn);
        SetGap(_selectBtn, true);
        SetGap(_penBtn, true);
        SetGap(_eraserBtn, true);
        SetGap(_undoBtn, true);
        SetGap(_moreBtn, false);

        var sep1 = MakeSeparator();
        var sep2 = MakeSeparator();

        RightBar.Children.Add(_prevBtn);
        RightBar.Children.Add(sep1);
        RightBar.Children.Add(pageHost);
        RightBar.Children.Add(sep2);
        RightBar.Children.Add(_nextBtn);

        _prevBtn.Margin = new Thickness(2, 0, 0, 0);
        sep1.Margin = new Thickness(2, 0, 2, 0);
        pageHost.Margin = new Thickness(2, 0, 2, 0);
        sep2.Margin = new Thickness(2, 0, 2, 0);
        _nextBtn.Margin = new Thickness(0, 0, 2, 0);
    }

    private static Border MakeSeparator() => new()
    {
        Width = 1,
        Height = 26,
        Background = SeparatorBrush,
        VerticalAlignment = VerticalAlignment.Center
    };

    private static void SetGap(FrameworkElement element, bool gap)
    {
        element.Margin = gap ? new Thickness(0, 0, 4, 0) : new Thickness(0);
    }

    private void UpdateIslandClips()
    {
        LeftIsland.Clip = RoundedAll(LeftIsland.ActualWidth, LeftIsland.ActualHeight);
        CenterIsland.Clip = RoundedAll(CenterIsland.ActualWidth, CenterIsland.ActualHeight);
        RightIsland.Clip = RoundedAll(RightIsland.ActualWidth, RightIsland.ActualHeight);
    }

    private static Geometry RoundedAll(double width, double height)
    {
        const double radius = 5;

        if (width <= 0 || height <= 0)
        {
            return Geometry.Empty;
        }

        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(new Point(radius, 0), true, true);
            ctx.LineTo(new Point(width - radius, 0), true, false);
            ctx.ArcTo(new Point(width, radius), new Size(radius, radius), 0, false, SweepDirection.Clockwise, true, false);
            ctx.LineTo(new Point(width, height - radius), true, false);
            ctx.ArcTo(new Point(width - radius, height), new Size(radius, radius), 0, false, SweepDirection.Clockwise, true, false);
            ctx.LineTo(new Point(radius, height), true, false);
            ctx.ArcTo(new Point(0, height - radius), new Size(radius, radius), 0, false, SweepDirection.Clockwise, true, false);
            ctx.LineTo(new Point(0, radius), true, false);
            ctx.ArcTo(new Point(radius, 0), new Size(radius, radius), 0, false, SweepDirection.Clockwise, true, false);
        }

        geometry.Freeze();
        return geometry;
    }

    // ---------------------------------------------------------------- 工具

    private void OnSelectClick()
    {
        if (_tool != ToolKind.Select)
        {
            HideFlyout();
            SetTool(ToolKind.Select);
            return;
        }

        ToggleFlyout(_selectBtn, BuildSelectPanel);
    }

    private void OnPenClick()
    {
        if (_tool != ToolKind.Pen)
        {
            HideFlyout();
            SetTool(ToolKind.Pen);
            return;
        }

        ToggleFlyout(_penBtn, BuildPenPanel);
    }

    private void OnEraserClick()
    {
        if (_tool != ToolKind.Eraser)
        {
            HideFlyout();
            SetTool(ToolKind.Eraser);
            return;
        }

        ToggleFlyout(_eraserBtn, BuildEraserPanel);
    }

    private void SetTool(ToolKind tool)
    {
        _tool = tool;
        Surface.SetTool(tool);
        UpdateToolButtons();
    }

    private void UpdateToolButtons()
    {
        _penBtn.SetActive(_tool == ToolKind.Pen);
        _eraserBtn.SetActive(_tool == ToolKind.Eraser);
        _selectBtn.SetActive(_tool == ToolKind.Select);
    }

    private void UpdateUndoState() => _undoBtn.IsEnabled = CurrentPage.CanUndo;

    // ---------------------------------------------------------------- 页面

    private void GoPage(int delta) => GoToPage(_pageIndex + delta);

    private void NextOrCreate()
    {
        if (_pageIndex < _doc.Pages.Count - 1)
        {
            GoToPage(_pageIndex + 1);
            return;
        }

        AddPageAtEnd();
    }

    private void UpdatePageUi()
    {
        _pageText.Text = $"{_pageIndex + 1} / {_doc.Pages.Count}";
        _prevBtn.IsEnabled = _pageIndex > 0;

        var last = _pageIndex == _doc.Pages.Count - 1;
        if (last && _doc.Pages.Count < NoteDocument.MaxPages)
        {
            _nextBtn.SetLabel("加页");
            _nextBtn.SetIcon(Icons.Plus, true);
        }
        else
        {
            _nextBtn.SetLabel("下一页");
            _nextBtn.SetIcon(Icons.ChevronRight, true);
        }

        _nextBtn.IsEnabled = !(last && _doc.Pages.Count >= NoteDocument.MaxPages);
    }

    // ---------------------------------------------------------------- 浮层

    private void ToggleFlyout(FrameworkElement anchor, Func<FrameworkElement> factory)
    {
        if (_flyout != null && ReferenceEquals(_flyoutAnchor, anchor))
        {
            HideFlyout();
            return;
        }

        HideFlyout();

        var panel = factory();
        _flyout = panel as Border;
        _flyoutAnchor = anchor;

        FlyoutLayer.Children.Add(panel);
        PositionFlyout(panel, anchor);
    }

    private void PositionFlyout(FrameworkElement panel, FrameworkElement anchor)
    {
        panel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var size = panel.DesiredSize;

        double x;
        double y;

        if (ReferenceEquals(anchor, _menuBtn))
        {
            // 菜单：左边贴屏幕左边缘，下边和 Dock 留出 18px，避免被阴影糊在一起
            x = 0;
            y = Root.ActualHeight - 18 - 60 - size.Height;
        }
        else
        {
            var origin = anchor.TransformToAncestor(Root).Transform(new Point(0, 0));
            x = origin.X + anchor.ActualWidth / 2 - size.Width / 2;
            y = origin.Y - size.Height - 12;

            if (y < 12)
            {
                y = origin.Y + anchor.ActualHeight + 12;
            }

            x = Math.Clamp(x, 12, Math.Max(12, Root.ActualWidth - size.Width - 12));
        }

        Canvas.SetLeft(panel, x);
        Canvas.SetTop(panel, y);
    }

    private void HideFlyout()
    {
        if (_flyout is null)
        {
            return;
        }

        FlyoutLayer.Children.Remove(_flyout);
        _flyout = null;
        _flyoutAnchor = null;
    }

    protected override void OnPreviewTouchDown(TouchEventArgs e)
    {
        base.OnPreviewTouchDown(e);

        var sidebarClosed = CloseSidebarIfOutside(e.OriginalSource as DependencyObject);

        if (sidebarClosed && ReferenceEquals(e.OriginalSource, Surface))
        {
            e.Handled = true;
            return;
        }

        if (_flyout != null && ReferenceEquals(e.OriginalSource, Surface))
        {
            HideFlyout();
            e.Handled = true;
        }
    }

    protected override void OnPreviewMouseDown(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseDown(e);

        var sidebarClosed = CloseSidebarIfOutside(e.OriginalSource as DependencyObject);

        if (sidebarClosed && ReferenceEquals(e.OriginalSource, Surface))
        {
            e.Handled = true;
            return;
        }

        if (_flyout != null && ReferenceEquals(e.OriginalSource, Surface))
        {
            HideFlyout();
            e.Handled = true;
        }
    }

    // ---------------------------------------------------------------- 选区工具条

    private void BuildSelectionBar()
    {
        SelectionBarContent.Children.Add(MakeSelectionButton("复制", Icons.Copy, InkBrush, () => Surface.DuplicateSelection()));
        SelectionBarContent.Children.Add(MakeSelectionButton("删除", Icons.Trash, DangerBrush, () => Surface.DeleteSelection()));
    }

    private Border MakeSelectionButton(string label, string iconData, Brush foreground, Action action)
    {
        var icon = new Path
        {
            Data = Geometry.Parse(iconData),
            Stroke = foreground,
            StrokeThickness = 1.7,
            Width = 18,
            Height = 18,
            Stretch = Stretch.Uniform,
            StrokeLineJoin = PenLineJoin.Round,
            VerticalAlignment = VerticalAlignment.Center
        };

        var text = new TextBlock
        {
            Text = label,
            FontSize = 13,
            Foreground = foreground,
            Margin = new Thickness(6, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center
        };

        var content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(10, 0, 10, 0)
        };
        content.Children.Add(icon);
        content.Children.Add(text);

        var area = new TapArea(content, 10) { Height = 44, MinWidth = 84 };
        area.Clicked += (_, _) => action();
        return area;
    }

    private void UpdateSelectionBar()
    {
        if (!Surface.HasSelection)
        {
            SelectionBar.Visibility = Visibility.Collapsed;
            return;
        }

        var bounds = Surface.SelectionBounds;
        // Surface 与 Root 同原点、同尺寸，直接用画布坐标即可
        var anchorPoint = new Point(bounds.X + bounds.Width / 2, bounds.Y);

        SelectionBar.Visibility = Visibility.Visible;
        SelectionBar.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));

        var size = SelectionBar.DesiredSize;
        var x = Math.Clamp(anchorPoint.X - size.Width / 2, 8, Math.Max(8, Root.ActualWidth - size.Width - 8));
        var y = anchorPoint.Y - size.Height - 16;

        if (y < 8)
        {
            y = anchorPoint.Y + bounds.Height + 16;
        }

        SelectionBar.Margin = new Thickness(x, y, 0, 0);
    }

    // ---------------------------------------------------------------- 窗口行为

    private void Minimize()
    {
        HideFlyout();
        HideTimerOverlay();
        CloseSidebar();
        SystemCommands.MinimizeWindow(this);
    }
    // ---------------------------------------------------------------- 文件

    private void MarkDirty()
    {
        if (_dirty) return;
        _dirty = true;
        UpdateWindowTitle();
    }

    private void UpdateWindowTitle()
    {
        var name = string.IsNullOrEmpty(_meta.Title) ? "未命名笔记" : _meta.Title;
        Title = _dirty ? $"{name} • - EasyNote" : $"{name} - EasyNote";
    }

    private void OpenDocument()
    {
        HideFlyout();
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "EasyNote 文稿 (*.enf)|*.enf",
            CheckFileExists = true
        };

        if (dlg.ShowDialog(this) != true) return;

       LoadDocument(dlg.FileName);
    }
    public void LoadDocument(string filePath)
    {
        if (!ConfirmDiscard()) return;

        try
        {
            var (doc, meta) = EnfPackage.Load(filePath);
            _doc.Pages.Clear();
            _doc.Pages.AddRange(doc.Pages);

            _meta = meta;
            _currentPath = filePath;
            _pageIndex = 0;

            ApplyCanvasToDocument(meta);

            Surface.SetPage(CurrentPage);
            Surface.SetTool(_tool);
            UpdatePageUi();
            UpdateUndoState();
            _sidebar?.RefreshPages();

            _dirty = false;
            UpdateWindowTitle();
        }
        catch (Exception ex)
        {
            EasyDialog.Error("打开失败：" + ex.Message, "EasyNote");
        }
    }
    /// <summary>窗口尺寸与保存时不一致时，等比缩放并居中笔迹，避免溢出/偏小。</summary>
    private void ApplyCanvasToDocument(DocumentMetadata meta)
    {
        var w = Surface.ActualWidth > 1 ? Surface.ActualWidth : 1920;
        var h = Surface.ActualHeight > 1 ? Surface.ActualHeight : 1080;

        if (Math.Abs(w - meta.CanvasWidth) < 2 && Math.Abs(h - meta.CanvasHeight) < 2)
        {
            return;
        }

        var scale = Math.Min(w / meta.CanvasWidth, h / meta.CanvasHeight);
        var dx = (w - meta.CanvasWidth * scale) / 2;
        var dy = (h - meta.CanvasHeight * scale) / 2;

        var matrix = Matrix.Identity;
        matrix.Scale(scale, scale);
        matrix.Translate(dx, dy);

        foreach (var page in _doc.Pages)
        {
            var moved = page.Strokes
                .Select(s => s.WithPoints(s.Points.Select(p => matrix.Transform(p)).ToArray()))
                .ToList();

            page.Load(moved);
        }
    }

    private void SaveDocument(bool saveAs)
    {
        HideFlyout();
        if (saveAs || _currentPath is null)
        {
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "EasyNote 文稿 (*.enf)|*.enf",
                DefaultExt = EnfPackage.Extension,
                AddExtension = true,
                FileName = string.IsNullOrEmpty(_meta.Title) ? "未命名笔记" : _meta.Title
            };

            if (dlg.ShowDialog(this) != true) return;
            _currentPath = dlg.FileName;
        }

        try
        {
            _meta.CanvasWidth = Surface.ActualWidth > 1 ? Surface.ActualWidth : 1920;
            _meta.CanvasHeight = Surface.ActualHeight > 1 ? Surface.ActualHeight : 1080;

            EnfPackage.Save(_currentPath!, _doc, _meta);

            _dirty = false;
            UpdateWindowTitle();
        }
        catch (Exception ex)
        {
            EasyDialog.Error(ex.Message, "保存失败");
        }

        EasyDialog.Show(
            "共 " + _doc.Pages.Count + " 页，已导出至 " + _currentPath!,
            title: "导出完成",
            icon: DialogIcon.Success,
            buttons: DialogButtons.OK);

    }
    private bool ConfirmDiscard()
    {
        if (!_dirty) return true;

        // 还没关联任何文件（新建、从未打开/保存过），不打断关闭
        if (_currentPath is null) return true;

        var r = EasyDialog.Show(
            "有未保存的修改，是否保存？",
            "EasyNote",
            DialogIcon.Question,
            DialogButtons.YesNoCancel);

        if (r == DialogChoice.Cancel) return false;
        if (r == DialogChoice.No) return true;
        if (r == DialogChoice.Yes) SaveDocument(false);

        return !_dirty;
    }
 

    private void CloseApp()
    {
        if (_closing) return;
        if (!ConfirmDiscard()) return;
        _closing = true;

        HideFlyout();
        _timerPanel?.StopTimer();
        Application.Current.Shutdown();
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);

        if (!_closing)
        {
            _closing = true;
            Application.Current.Shutdown();
        }
    }

    private static Brush Freeze(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
