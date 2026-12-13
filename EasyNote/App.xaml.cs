// SPDX-License-Identifier: GPL-3.0-only
using System.IO;
using System.Windows;
using System.Windows.Threading;
using EasyNote.Infrastructure;
using EasyNote.Presentation.Shell;
using EasyNote.Presentation.Splash;
using EasyNote.UI.Dialogs;
namespace EasyNote;

public partial class App : Application
{
    private ShellWindow? _shell;
    private string? _pendingFile; // 暂存双击打开的文件路径
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args.Length > 0)
        {
            var path = e.Args[0];
            if (File.Exists(path) && path.EndsWith(".enf", StringComparison.OrdinalIgnoreCase))
            {
                _pendingFile = path;
            }
        }
        // 单实例：已有进程就唤醒它，然后自己退出
        if (!SingleInstance.TryAcquire())
        {
            SingleInstance.NotifyExisting(_pendingFile);
            Shutdown(0);
            return;
        }
        SingleInstance.Server.Start(path =>
        {
            ActivateShell();
            if (!string.IsNullOrEmpty(path))
            {
                _shell?.LoadDocument(path);
            }
        });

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
            splash.SetStatus("正在校验资源完整性……");
            // 后台校验，Splash 保持显示
            var result = await Task.Run(AssetVerifier.Verify);
            splash.SetStatus("正在启动……");
            if (result.HasCriticalFailure)
            {
                splash.Close();
                ShowCriticalFailure(result);
                Shutdown(2);
                return;
            }

            _shell = new ShellWindow();
            _shell.Show();
            _shell.Activate();
            splash.Close();
            if (!string.IsNullOrEmpty(_pendingFile))
            {
                var file = _pendingFile;
                _pendingFile = null;
                _shell.LoadDocument(file);
            }
            // 仅非敏感失败 → 启动后提示
            if (result.HasNonCriticalFailure)
            {
                ShowNonCriticalWarning(result);
            }
        }
        catch (Exception ex)
        {
            WriteCrashLog(ex);
            splash.Close();
            MessageBox.Show("EasyNote 启动失败：" + ex.Message, "EasyNote");
            Shutdown(1);
        }
    }

    private static void ShowCriticalFailure(AssetVerifier.VerifyResult result)
    {
        var lines = result.Failures
            .Where(f => f.IsCritical)
            .Select(f => $"· {f.Description}（{f.RelativePath}）：{f.Reason}");

        EasyDialog.Error(
            "以下关键资源校验失败，EasyNote 无法启动，请重新安装 EasyNote：\n\n" + string.Join('\n', lines),
            "EasyNote");
    }

    private static void ShowNonCriticalWarning(AssetVerifier.VerifyResult result)
    {
        var lines = result.Failures
            .Where(f => !f.IsCritical)
            .Select(f => $"· {f.Description}：{f.Reason}");

        EasyDialog.Error(
            "以下文件资源损坏，相关功能可能不可用，建议重新安装 EasyNote：\n\n" + string.Join('\n', lines),
            "EasyNote");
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
