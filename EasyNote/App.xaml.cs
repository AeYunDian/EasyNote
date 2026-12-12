// SPDX-License-Identifier: GPL-3.0-only
using System.IO;
using System.Windows;
using System.Windows.Threading;
using EasyNote.Infrastructure;
using EasyNote.Presentation.Shell;
using EasyNote.Presentation.Splash;

namespace EasyNote;

public partial class App : Application
{
    private ShellWindow? _shell;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // 单实例：已有进程就唤醒它，然后自己退出
        if (!SingleInstance.TryAcquire())
        {
            SingleInstance.NotifyExisting();
            Shutdown(0);
            return;
        }

        SingleInstance.Server.Start(() => Dispatcher.BeginInvoke(new Action(ActivateShell)));

        var splash = new SplashWindow();
        splash.Show();

        Dispatcher.BeginInvoke(new Action(() => _ = StartAsync(splash)), DispatcherPriority.ApplicationIdle);
    }

    private async Task StartAsync(SplashWindow splash)
    {
        // 甲方加钱了
        // // 最短 1s；初始化再快也要等满
        // await Task.Delay(3000);

        try
        {
            _shell = new ShellWindow();
            _shell.Show();
            _shell.Activate();
        }
        catch (Exception ex)
        {
            WriteCrashLog(ex);
            MessageBox.Show("EasyNote 启动失败：" + ex.Message, "EasyNote");
            Shutdown(1);
            return;
        }

        splash.Close();
    }

    private static void WriteCrashLog(Exception ex)
    {
        try
        {
            var dir = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "EasyNote");
            Directory.CreateDirectory(dir);
            File.AppendAllText(
                System.IO.Path.Combine(dir, "crash.log"),
                $"[{DateTime.Now:u}]{Environment.NewLine}{ex}{Environment.NewLine}{Environment.NewLine}");
        }
        catch
        {
            // 日志失败不影响启动
        }
    }

    private void ActivateShell()
    {
        if (_shell is null) return;

        if (_shell.WindowState == WindowState.Minimized)
        {
            _shell.WindowState = WindowState.Maximized;
        }

        _shell.Show();
        _shell.Activate();
    }
}
