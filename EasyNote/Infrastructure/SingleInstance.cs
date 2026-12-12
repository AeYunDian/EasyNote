// SPDX-License-Identifier: GPL-3.0-only
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Threading;

namespace EasyNote.Infrastructure;

/// <summary>
/// 命名互斥体判定首实例；首实例起一个命名管道服务端，后来者只发唤醒信号后退出。
/// </summary>
internal static class SingleInstance
{
    private const string MutexName = @"Local\EasyNote.SingleInstance";
    private const string PipeName = "EasyNote.Activate";

    private static Mutex? _mutex;

    public static bool TryAcquire()
    {
        _mutex = new Mutex(true, MutexName, out var createdNew);
        if (createdNew)
        {
            return true;
        }

        _mutex.Dispose();
        _mutex = null;
        return false;
    }

    public static void NotifyExisting()
    {
        try
        {
            // 允许已有进程把自己带到前台
            AllowSetForegroundWindow(-1);

            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out);
            client.Connect(1500);
            using var writer = new StreamWriter(client);
            writer.WriteLine("ACTIVATE");
            writer.Flush();
        }
        catch
        {
            // 唤醒失败就安静退出，避免出现第二个窗口
        }
    }

    public static class Server
    {
        private static volatile bool _running;

        public static void Start(Action onActivate)
        {
            _running = true;
            var thread = new Thread(() =>
            {
                while (_running)
                {
                    try
                    {
                        using var server = new NamedPipeServerStream(PipeName, PipeDirection.In, 1);
                        server.WaitForConnection();
                        using var reader = new StreamReader(server);
                        if (reader.ReadLine() == "ACTIVATE")
                        {
                            onActivate();
                        }
                    }
                    catch
                    {
                        Thread.Sleep(200);
                    }
                }
            })
            {
                IsBackground = true,
                Name = "EasyNote.ActivationServer"
            };
            thread.Start();
        }

        public static void Stop() => _running = false;
    }

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int dwProcessId);
}
