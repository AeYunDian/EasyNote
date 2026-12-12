using System.Windows;
using System.Windows.Input;

namespace EasyNote.Presentation.Shell;

public partial class AboutWindow : Window
{
    public AboutWindow()
    {
        InitializeComponent();
#if DEBUG
        TestLabel.Visibility = Visibility.Visible;
#endif
    }

    private void Ok_Click(object sender, RoutedEventArgs e) => Close();

    private void OnCloseClicked(object? sender, EventArgs e) => Close();

    private void TitleBar_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left)
        {
            DragMove();
        }
    }
}
