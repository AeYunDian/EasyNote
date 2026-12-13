using System.Windows;

namespace EasyNote.UI.Dialogs;

/// <summary>
/// 公共弹窗入口。同步 API，内部 ShowDialog，Owner 自动取主窗口。
/// </summary>
public static class EasyDialog
{
    // ---------------------------------------------------------------- 快捷方法

    public static DialogChoice Info(string message, string? title = null,
                                    DialogButtons buttons = DialogButtons.OK)
        => Show(message, title ?? "提示", DialogIcon.Info, buttons);

    public static DialogChoice Warning(string message, string? title = null,
                                       DialogButtons buttons = DialogButtons.OK)
        => Show(message, title ?? "警告", DialogIcon.Warning, buttons);

    public static DialogChoice Error(string message, string? title = null,
                                     DialogButtons buttons = DialogButtons.OK)
        => Show(message, title ?? "错误", DialogIcon.Error, buttons);

    public static DialogChoice Success(string message, string? title = null,
                                       DialogButtons buttons = DialogButtons.OK)
        => Show(message, title ?? "提示", DialogIcon.Success, buttons);

    /// <summary>是/否询问，返回是否点了「是」。</summary>
    public static bool Confirm(string message, string? title = null)
        => Show(message, title ?? "确认", DialogIcon.Question, DialogButtons.YesNo)
           == DialogChoice.Yes;

    /// <summary>是/否/取消三选一。</summary>
    public static DialogChoice Ask(string message, string? title = null)
        => Show(message, title ?? "询问", DialogIcon.Question, DialogButtons.YesNoCancel);

    // ---------------------------------------------------------------- 完整

    public static DialogChoice Show(
        string message,
        string? title = null,
        DialogIcon icon = DialogIcon.None,
        DialogButtons buttons = DialogButtons.OK)
    {
        var specs = BuildButtons(buttons);
        return ShowWindow(message, title, icon, specs).Result;
    }

    /// <summary>自定义按钮。返回按下按钮的索引；-1 表示关闭/Esc。</summary>
    public static int ShowCustom(
        string message,
        string? title,
        DialogIcon icon,
        params DialogButton[] buttons)
        => ShowWindow(message, title, icon, buttons).ButtonIndex;

    // ---------------------------------------------------------------- 内部

    private static DialogButton[] BuildButtons(DialogButtons buttons) => buttons switch
    {
        DialogButtons.OK => new[]
        {
            new DialogButton("确定", primary: true, choice: DialogChoice.OK)
        },
        DialogButtons.OKCancel => new[]
        {
            new DialogButton("取消", choice: DialogChoice.Cancel),
            new DialogButton("确定", primary: true, choice: DialogChoice.OK)
        },
        DialogButtons.YesNo => new[]
        {
            new DialogButton("否", choice: DialogChoice.No),
            new DialogButton("是", primary: true, choice: DialogChoice.Yes)
        },
        DialogButtons.YesNoCancel => new[]
        {
            new DialogButton("取消", choice: DialogChoice.Cancel),
            new DialogButton("否", choice: DialogChoice.No),
            new DialogButton("是", primary: true, choice: DialogChoice.Yes)
        },
        DialogButtons.None => Array.Empty<DialogButton>(),
        _ => new[] { new DialogButton("确定", primary: true, choice: DialogChoice.OK) }
    };

    private static DialogWindow ShowWindow(
        string message, string? title, DialogIcon icon, DialogButton[] buttons)
    {
        var window = new DialogWindow();
        window.Setup(message, title, icon, buttons);

        var owner = Application.Current?.MainWindow;
        if (owner != null && owner.IsVisible && !ReferenceEquals(owner, window))
        {
            window.Owner = owner;
            window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        else
        {
            window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        window.ShowDialog();
        return window;
    }
}