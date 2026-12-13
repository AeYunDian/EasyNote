// SPDX-License-Identifier: GPL-3.0-only
using System.Windows;

namespace EasyNote.Presentation.Splash;

public partial class SplashWindow : Window
{
    public SplashWindow()
    {
        InitializeComponent();
    }

    public void SetStatus(string status)
    {
        StatusTextBlock.Text = status;
    }
}
