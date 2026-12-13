namespace EasyNote.UI.Dialogs;

/// <summary>
/// 自定义按钮描述。
/// </summary>
public sealed class DialogButton
{
    public DialogButton(
        string text,
        bool primary = false,
        bool danger = false,
        DialogChoice choice = DialogChoice.None)
    {
        Text = text;
        IsPrimary = primary;
        IsDanger = danger;
        Choice = choice;
    }

    public string Text { get; }
    public bool IsPrimary { get; }
    public bool IsDanger { get; }
    public DialogChoice Choice { get; }
}