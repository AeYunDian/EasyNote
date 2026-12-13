namespace EasyNote.UI.Dialogs;

/// <summary>弹窗图标类型。</summary>
public enum DialogIcon
{
    None,       // 无
    Info,       // 信息
    Warning,    // 警告
    Question,   // 询问
    Success,    // 提示 / 成功
    Error       // 错误
}

/// <summary>预置按钮组合。</summary>
public enum DialogButtons
{
    OK,             // 确定
    OKCancel,       // 确定 + 取消
    YesNo,          // 是 + 否
    YesNoCancel,    // 是 + 否 + 取消
    None            // 无按钮（仅 X / Esc 关闭）
}

/// <summary>按下的结果。None 表示用户点了 X 或 Esc。</summary>
public enum DialogChoice
{
    None,
    OK,
    Cancel,
    Yes,
    No
}