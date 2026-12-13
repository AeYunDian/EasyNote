// SPDX-License-Identifier: GPL-3.0-only
using System.Diagnostics;
using System.IO;

namespace EasyNote.Features.Audio;

/// <summary>
/// 音频相关日志。写 %LOCALAPPDATA%\EasyNote\audio.log，失败静默。
/// </summary>
internal static class AudioLog
{
    public static void Write(string message)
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