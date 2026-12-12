// SPDX-License-Identifier: GPL-3.0-only
using System.Diagnostics;
using System.IO;
using System.Windows.Media;

namespace EasyNote.UI;

/// <summary>
/// 计时提示音。mp3 以 Content 形式复制到输出目录，用 MediaPlayer 播放（SoundPlayer 只支持 wav）。
/// 加载/播放失败会写日志到 %LOCALAPPDATA%\EasyNote\audio.log，且不影响计时。
/// </summary>
public static class SoundEffects
{
    private const string WarningFile = "TimerWarning.mp3";
    private const string EndingFile = "TimerEnding.mp3";

    private static readonly object Gate = new();
    private static MediaPlayer? _warning;
    private static MediaPlayer? _ending;
    private static bool _initialized;

    public static void Preload()
    {
        lock (Gate)
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;
            _warning = Create(WarningFile);
            _ending = Create(EndingFile);
        }
    }

    /// <summary>剩 3 / 2 / 1 秒时播放。</summary>
    public static void PlayWarning() => Replay(ref _warning, WarningFile);

    /// <summary>归零时播放。</summary>
    public static void PlayEnding() => Replay(ref _ending, EndingFile);

    private static void Replay(ref MediaPlayer? player, string file)
    {
        Preload();

        try
        {
            player ??= Create(file);
            if (player is null)
            {
                return;
            }

            player.Position = TimeSpan.Zero;
            player.Play();
        }
        catch (Exception ex)
        {
            Log("play failed: " + ex.Message);
        }
    }

    private static MediaPlayer? Create(string file)
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "Assets", "Audio", file);
            if (!File.Exists(path))
            {
                Log("missing file: " + path);
                return null;
            }

            var player = new MediaPlayer();
            player.MediaFailed += (_, e) => Log("media failed: " + e.ErrorException);
            player.MediaOpened += (_, _) => Log("opened: " + file);
            player.Volume = 1;
            player.Open(new Uri(path, UriKind.Absolute));
            return player;
        }
        catch (Exception ex)
        {
            Log("load failed: " + ex.Message);
            return null;
        }
    }

    private static void Log(string message)
    {
        Debug.WriteLine("[EasyNote audio] " + message);

        try
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "EasyNote");
            Directory.CreateDirectory(dir);
            File.AppendAllText(
                Path.Combine(dir, "audio.log"),
                $"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}");
        }
        catch
        {
            // 日志失败忽略
        }
    }
}
