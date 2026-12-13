// SPDX-License-Identifier: GPL-3.0-only
using System.IO;
using System.Windows.Media;

namespace EasyNote.Features.Audio;

/// <summary>
/// 一组同源 MediaPlayer。轮转取用，避免共享实例被 Position 重置而打断前一个音。
/// 只在创建线程（UI 线程）访问。
/// </summary>
internal sealed class AudioClipPool
{
    private readonly MediaPlayer[] _players;
    private readonly bool[] _ready;
    private readonly string _file;
    private int _cursor;

    public AudioClipPool(string file, int size)
    {
        _file = file;
        size = Math.Max(1, size);
        _players = new MediaPlayer[size];
        _ready = new bool[size];

        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "Audio", file);
        if (!File.Exists(path))
        {
            AudioLog.Write("missing file: " + path);
            return;
        }

        for (var i = 0; i < size; i++)
        {
            var index = i;
            var player = new MediaPlayer { Volume = 1 };
            player.MediaOpened += (_, _) => _ready[index] = true;
            player.MediaFailed += (_, e) =>
                AudioLog.Write($"media failed [{file}#{index}]: {e.ErrorException}");
            player.Open(new Uri(path, UriKind.Absolute));
            _players[i] = player;
        }
    }

    public void Play()
    {
        if (_players.Length == 0) return;

        var index = FindReady();
        if (index < 0)
        {
            index = _cursor++ % _players.Length;
        }

        var player = _players[index];
        if (player is null) return;

        try
        {
            player.Position = TimeSpan.Zero;
            player.Play();
        }
        catch (Exception ex)
        {
            AudioLog.Write($"play failed [{_file}#{index}]: {ex.Message}");
        }
    }

    private int FindReady()
    {
        for (var i = 0; i < _players.Length; i++)
        {
            var index = (_cursor + i) % _players.Length;
            if (_ready[index])
            {
                _cursor = (index + 1) % _players.Length;
                return index;
            }
        }
        return -1;
    }
}