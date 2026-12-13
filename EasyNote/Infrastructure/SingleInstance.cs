using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Threading;

namespace EasyNote.Infrastructure;

internal static class SingleInstance
{
    private const string MutexName = @"Local\EasyNote.SingleInstance";
    private const string PipeName = "EasyNote.Activate";

    private static Mutex? _mutex;

    public static bool TryAcquire()
    {
        _mutex = new Mutex(true, MutexName, out var createdNew);
        if (createdNew) return true;
        _mutex.Dispose();
        _mutex = null;
        return false;
    }

    /// <summary>通知已存在的实例，并把要打开的文件路径传过去。</summary>
    public static void NotifyExisting(string? filePath)
    {
        try
        {
            AllowSetForegroundWindow(-1);
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out);
            client.Connect(1500);
            using var writer = new StreamWriter(client);

            // 发送 "ACTIVATE|路径"
            writer.WriteLine(string.IsNullOrEmpty(filePath) ? "ACTIVATE" : $"ACTIVATE|{filePath}");
            writer.Flush();
        }
        catch
        {
            // 唤醒失败，忽略
        }
    }

    public static class Server
    {
        private static volatile bool _running;

        public static void Start(Action<string?> onActivate)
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
                        var line = reader.ReadLine();

                        if (line != null && line.StartsWith("ACTIVATE"))
                        {
                            var parts = line.Split('|', 2);
                            var filePath = parts.Length > 1 ? parts[1] : null;

                            // 把路径抛回 UI 线程处理
                            System.Windows.Application.Current?.Dispatcher.BeginInvoke(
                                new Action(() => onActivate(filePath)));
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