// SPDX-License-Identifier: GPL-3.0-only
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using EasyNote.UI;
using EasyNote.UI.Dialogs;
using Path = System.Windows.Shapes.Path;

namespace EasyNote.Presentation.Shell;

/// <summary>
/// 菜单类浮层：菜单面板、选择面板、更多面板，以及它们共用的行组件。
/// </summary>
public partial class ShellWindow
{
    private static Border NewPanel(double width, double height) => new()
    {
        Width = width,
        Height = height,
        Background = Brushes.White,
        CornerRadius = new CornerRadius(8),
        Effect = new DropShadowEffect
        {
            BlurRadius = 26,
            ShadowDepth = 8,
            Opacity = 0.28,
            Color = Colors.Black
        }
    };

    private static void SetRowEnabled(FrameworkElement element, bool enabled)
    {
        element.Opacity = enabled ? 1 : 0.35;
        element.IsHitTestVisible = enabled;
    }

    private TapArea MenuRow(string label, string iconData, Brush foreground, Action action,
        double fontSize = 16, double iconSize = 20, double rowHeight = 52, bool filled = false)
    {
        var icon = new Path
        {
            Data = Geometry.Parse(iconData),
            Width = iconSize,
            Height = iconSize,
            Stretch = Stretch.Uniform,
            VerticalAlignment = VerticalAlignment.Center
        };

        if (filled)
        {
            icon.Fill = foreground;
        }
        else
        {
            icon.Stroke = foreground;
            icon.StrokeThickness = 1.8;
            icon.StrokeLineJoin = PenLineJoin.Round;
            icon.StrokeStartLineCap = PenLineCap.Round;
            icon.StrokeEndLineCap = PenLineCap.Round;
        }

        var text = new TextBlock
        {
            Text = label,
            FontSize = fontSize,
            Foreground = foreground,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12, 0, 0, 0)
        };

        var grid = new Grid { Margin = new Thickness(14, 0, 14, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(icon, 0);
        Grid.SetColumn(text, 1);
        grid.Children.Add(icon);
        grid.Children.Add(text);

        var area = new TapArea(grid) { Height = rowHeight, Margin = new Thickness(6, 2, 6, 2) };
        area.Clicked += (_, _) => action();
        return area;
    }

    private FrameworkElement BuildMenuPanel()
    {
        var panel = NewPanel(300, 350);
        var stack = new StackPanel { Margin = new Thickness(4, 8, 4, 8) };

        stack.Children.Add(MenuRow("打开", Icons.Folder, InkBrush, OpenDocument, 18, 22, 60, filled: true));
        stack.Children.Add(MenuRow("保存", Icons.Save, InkBrush, () => SaveDocument(false), 18, 22, 60, filled: true));
        stack.Children.Add(MenuRow("另存为", Icons.SaveAs, InkBrush, () => SaveDocument(true), 18, 22, 60, filled: true));
        stack.Children.Add(MenuRow("关于", Icons.Info, InkBrush, ShowAbout, 18, 22, 60, filled: true));
        stack.Children.Add(new Border { Height = 1, Background = DividerBrush, Margin = new Thickness(14, 2, 14, 2) });
        stack.Children.Add(MenuRow("关闭", Icons.CloseCircle, DangerBrush, CloseApp, 18, 22, 60, filled: true));
#if DEBUG
        stack.Children.Add(MenuRow("测试Dialog", Icons.Pencil, InkBrush, TestDialog, 18, 22, 60, filled: true));
        panel.Height += 65;
#endif
        panel.Child = stack;
        return panel;
    }
#if DEBUG
    private void TestDialog()
    {
        HideFlyout();
        EasyDialog.Success("0 操作完成");


        EasyDialog.Error("文件已损坏。");

        if (EasyDialog.Confirm("删除这一页？"))
        {
            EasyDialog.Info("是");
        }

        // 是 / 否 / 取消
        var r = EasyDialog.Ask("有未保存的修改，是否保存？");
        if (r == DialogChoice.Cancel) { 
            EasyDialog.Warning("取消"); 
        };

        // 完整控制
        EasyDialog.Show(
            "共 12 页，已导出为 PDF。",
            title: "导出完成",
            icon: DialogIcon.Success,
            buttons: DialogButtons.OK);

        // 自定义按钮（返回按下按钮索引，-1 = 关闭/Esc）
        var index = EasyDialog.ShowCustom(
            "选择要执行的操作：",
            title: "选择",
            icon: DialogIcon.Question,
            new DialogButton("保存并关闭", primary: true, choice: DialogChoice.OK),
            new DialogButton("仅保存"),
            new DialogButton("放弃", danger: true, choice: DialogChoice.Cancel));

        switch (index)
        {
            case 0: EasyDialog.Success("0 操作完成"); break;
            case 1: EasyDialog.Success("1 操作完成"); break;
            case 2: EasyDialog.Success("2 操作完成"); break;
        }
    }
#endif
    private FrameworkElement BuildSelectPanel()
    {
        var panel = NewPanel(80, 80);

        // --- 手动构建垂直的图标+文字按钮 ---

        var icon = new Path
        {
            Data = Geometry.Parse(Icons.SelectAll),
            Width = 20,
            Height = 20,
            Stretch = Stretch.Uniform,
            Fill = InkBrush,
            HorizontalAlignment = HorizontalAlignment.Center
        };

        var text = new TextBlock
        {
            Text = "全选",
            FontSize = 16,
            Foreground = InkBrush,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 4, 0, 0)
        };

        var contentStack = new StackPanel
        {
            Orientation = Orientation.Vertical,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        contentStack.Children.Add(icon);
        contentStack.Children.Add(text);

        var area = new TapArea(contentStack)
        {
            Height = 52,
            Margin = new Thickness(6, 2, 6, 2)
        };

        area.Clicked += (_, _) =>
        {
            HideFlyout();
            Surface.SelectAll();
        };

        panel.Child = area;
        return panel;
    }

    private void ShowAbout()
    {
        HideFlyout();
        var about = new AboutWindow { Owner = this };
        about.Show();
    }

    private FrameworkElement BuildMorePanel()
    {
        var panel = NewPanel(270, 150);
        var stack = new StackPanel { Margin = new Thickness(0, 8, 0, 8) };

        var redo = MenuRow("恢复", Icons.Redo, InkBrush, () =>
        {
            HideFlyout();
            Surface.Redo();
        }, 14, 20, 52, filled: true);
        SetRowEnabled(redo, CurrentPage.CanRedo);

        var timer = MenuRow("计时器", Icons.Timer, InkBrush, OpenTimer, 14, 20, 52, filled: true);

        stack.Children.Add(redo);
        stack.Children.Add(timer);
        panel.Child = stack;
        return panel;
    }
}
