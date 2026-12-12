// SPDX-License-Identifier: GPL-3.0-only
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using EasyNote.Features.Drawing;
using EasyNote.Features.Pages;

namespace EasyNote.Presentation.Shell;

/// <summary>
/// 页面侧栏相关逻辑。侧栏底部不重做翻页控件，而是把 Dock 的右岛整个搬过去复用，
/// 关闭侧栏时再搬回 Dock。
/// </summary>
public partial class ShellWindow
{
    private PageSidebar? _sidebar;
    private StackPanel? _pageHost;
    private Effect? _rightIslandEffect;

    private void BuildSidebar()
    {
        _sidebar = new PageSidebar();
        _sidebar.PageSelected += GoToPage;

        Panel.SetZIndex(_sidebar, ZOrder.Sidebar);

        // 放在画布与 Dock 之上、浮层之下
        Root.Children.Insert(2, _sidebar);
    }

    private void OpenSidebar()
    {
        if (_sidebar is null)
        {
            return;
        }

        HideFlyout();
        Surface.ClearSelection();

        AttachPageBar(toSidebar: true);

        var width = Surface.ActualWidth > 1 ? Surface.ActualWidth : 1920;
        var height = Surface.ActualHeight > 1 ? Surface.ActualHeight : 1080;

        _sidebar.Bind(_doc, new Size(width, height));
        _sidebar.Open(_pageIndex);
    }

    private void CloseSidebar()
    {
        if (_sidebar is null)
        {
            return;
        }

        _sidebar.Close();
        AttachPageBar(toSidebar: false);
    }

    /// <summary>把 Dock 右上角的翻页岛搬进侧栏底部复用，关闭时搬回。</summary>
    private void AttachPageBar(bool toSidebar)
    {
        if (_sidebar is null)
        {
            return;
        }

        if (RightHost.Parent is Panel current)
        {
            current.Children.Remove(RightHost);
        }

        // 搬进侧栏时把翻页岛自己的底色和阴影都收起来，让它和侧栏融成一块
        _rightIslandEffect ??= RightIslandBg.Effect;
        RightIslandBg.Effect = toSidebar ? null : _rightIslandEffect;
        RightIslandBg.Visibility = toSidebar ? Visibility.Collapsed : Visibility.Visible;

        var target = toSidebar ? (Panel)_sidebar.PageBarHost : DockHost;

        if (!target.Children.Contains(RightHost))
        {
            target.Children.Add(RightHost);
        }
    }

    private void ToggleSidebarFromPageText()
    {
        if (_sidebar is { IsOpen: true })
        {
            // 侧栏开着时，再点页码就关掉
            CloseSidebar();
            return;
        }

        OpenSidebar();
    }

    /// <summary>点侧栏以外的地方关闭侧栏（点页码文本本身除外）。返回是否发生了关闭。</summary>
    private bool CloseSidebarIfOutside(DependencyObject? source)
    {
        if (_sidebar is not { IsOpen: true })
        {
            return false;
        }

        if (IsInsideElement(_sidebar, source) || IsInsideElement(_pageHost, source))
        {
            return false;
        }

        _sidebar.Close();
        AttachPageBar(toSidebar: false);
        return true;
    }

    private static bool IsInsideElement(FrameworkElement? root, DependencyObject? node)
    {
        if (root is null)
        {
            return false;
        }

        while (node != null)
        {
            if (ReferenceEquals(node, root))
            {
                return true;
            }

            node = node is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(node)
                : LogicalTreeHelper.GetParent(node);
        }

        return false;
    }

    private void GoToPage(int index)
    {
        if (index < 0 || index >= _doc.Pages.Count || index == _pageIndex)
        {
            return;
        }

        HideFlyout();
        _pageIndex = index;
        Surface.SetPage(CurrentPage);
        UpdatePageUi();
        UpdateUndoState();
        _sidebar?.SetCurrent(_pageIndex, true);
    }

    private void AddPageAtEnd()
    {
        if (_doc.Pages.Count >= NoteDocument.MaxPages)
        {
            return;
        }

        HideFlyout();
        _doc.Pages.Add(new NotePage());
        _pageIndex = _doc.Pages.Count - 1;
        Surface.SetPage(CurrentPage);
        UpdatePageUi();
        UpdateUndoState();
        _sidebar?.RefreshPages();
        _sidebar?.SetCurrent(_pageIndex, true);
    }
}
