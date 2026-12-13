// SPDX-License-Identifier: GPL-3.0-only
using EasyNote.Features.Audio;
using EasyNote.Infrastructure;

namespace EasyNote.UI;

/// <summary>
/// 计时提示音。wav 以 Content 形式复制到输出目录，用 MediaPlayer 池轮转播放。
/// 加载/播放失败写 %LOCALAPPDATA%\EasyNote\audio.log，且不影响计时。
/// </summary>
public static class SoundEffects
{
    private const int PoolSize = 3;

    private static readonly object Gate = new();
    private static AudioClipPool? _warning;
    private static AudioClipPool? _ending;
    private static bool _initialized;

    public static void Preload()
    {
        lock (Gate)
        {
            if (_initialized) return;
            _initialized = true;

            if (AssetVerifier.IsAvailable(@"Assets\Audio\TimerWarning.wav"))
            {
                _warning = new AudioClipPool("TimerWarning.wav", PoolSize);
            }
            else
            {
                AudioLog.Write("skip TimerWarning.wav: 完整性校验未通过");
            }

            if (AssetVerifier.IsAvailable(@"Assets\Audio\TimerEnding.wav"))
            {
                _ending = new AudioClipPool("TimerEnding.wav", PoolSize);
            }
            else
            {
                AudioLog.Write("skip TimerEnding.wav: 完整性校验未通过");
            }
        }
    }

    /// <summary>剩 3 / 2 / 1 秒时播放。</summary>
    public static void PlayWarning()
    {
        Preload();
        _warning?.Play();
    }

    /// <summary>归零时播放。</summary>
    public static void PlayEnding()
    {
        Preload();
        _ending?.Play();
    }
}