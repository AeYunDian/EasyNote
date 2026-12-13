using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace EasyNote.UI.Dialogs;

public partial class DialogWindow : Window
{
    private static readonly Color InfoColor = Color.FromRgb(0x2D, 0x6C, 0xDF);
    private static readonly Color WarningColor = Color.FromRgb(0xF7, 0x94, 0x1D);
    private static readonly Color QuestionColor = Color.FromRgb(0x4E, 0x9A, 0xA8);
    private static readonly Color SuccessColor = Color.FromRgb(0x00, 0xC4, 0x6A);
    private static readonly Color ErrorColor = Color.FromRgb(0xFF, 0x5A, 0x5F);

    public DialogChoice Result { get; private set; } = DialogChoice.None;
    public int ButtonIndex { get; private set; } = -1;

    public DialogWindow()
    {
        InitializeComponent();
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                Result = DialogChoice.None;
                Close();
            }
        };
    }

    public void Setup(string message, string? title, DialogIcon icon, DialogButton[] buttons)
    {
        MessageText.Text = message ?? string.Empty;
        TitleText.Text = string.IsNullOrWhiteSpace(title) ? "提示" : title;

        ApplyIcon(icon);
        BuildButtons(buttons);
    }

    private void ApplyIcon(DialogIcon icon)
    {
        if (icon == DialogIcon.None)
        {
            IconPath.Visibility = Visibility.Collapsed;
            return;
        }

        IconPath.Visibility = Visibility.Visible;
        IconPath.Data = Geometry.Parse(icon switch
        {
            DialogIcon.Info => Icons.DialogInfo,
            DialogIcon.Warning => Icons.DialogWarning,
            DialogIcon.Question => Icons.DialogQuestion,
            DialogIcon.Success => Icons.DialogSuccess,
            DialogIcon.Error => Icons.DialogError,
            _ => Icons.DialogInfo
        });

        var color = icon switch
        {
            DialogIcon.Info => InfoColor,
            DialogIcon.Warning => WarningColor,
            DialogIcon.Question => QuestionColor,
            DialogIcon.Success => SuccessColor,
            DialogIcon.Error => ErrorColor,
            _ => InfoColor
        };

        IconPath.Fill = new SolidColorBrush(color);
    }

    private void BuildButtons(DialogButton[] buttons)
    {
        ButtonPanel.Children.Clear();

        for (var i = 0; i < buttons.Length; i++)
        {
            var spec = buttons[i];
            var index = i;

            var button = new Button
            {
                Content = new TextBlock
                {
                    Text = spec.Text,
                    FontSize = 14,
                    FontWeight = spec.IsPrimary ? FontWeights.Medium : FontWeights.Normal
                },
                MinWidth = 88,
                Margin = new Thickness(8, 0, 0, 0),
                Style = (Style)FindResource(
                    spec.IsPrimary ? "DlgPrimary"
                    : spec.IsDanger ? "DlgDanger"
                    : "DlgGhost")
            };

            button.Click += (_, _) =>
            {
                ButtonIndex = index;
                Result = spec.Choice;
                Close();
            };

            ButtonPanel.Children.Add(button);
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        Result = DialogChoice.None;
        Close();
    }

    private void TitleBar_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        if (e.OriginalSource is DependencyObject src && FindButton(src) != null) return;

        try { DragMove(); } catch { /* 窗口已关闭时忽略 */ }
    }

    private static Button? FindButton(DependencyObject? node)
    {
        while (node != null)
        {
            if (node is Button b) return b;
            node = node is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(node)
                : LogicalTreeHelper.GetParent(node);
        }
        return null;
    }
}