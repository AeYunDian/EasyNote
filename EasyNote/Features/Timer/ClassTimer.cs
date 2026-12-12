// SPDX-License-Identifier: GPL-3.0-only
using System.Windows.Threading;

namespace EasyNote.Features.Timer;

public enum TimerPhase
{
    Idle,
    Running,
    Paused,
    Finished
}

/// <summary>
/// 六位倒计时（时:分:秒）。每一位是独立的数字：加减只改本位，
/// 位与位之间不联动。
/// </summary>
public sealed class ClassTimer
{
    /// <summary>HHMMSS 六位数字，初始 00:05:00。</summary>
    private readonly int[] _digits = { 0, 0, 0, 5, 0, 0 };

    /// <summary>每位允许的最大值：分钟的十位、秒的十位封顶 5，避免超过 59。</summary>
    private static readonly int[] MaxDigit = { 9, 9, 5, 9, 5, 9 };

    private readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private readonly System.Diagnostics.Stopwatch _watch = new();

    private TimeSpan _remaining;
    private int _lastSecond = -1;

    public ClassTimer()
    {
        _tick.Tick += (_, _) => OnTick();
        _remaining = Configured;
    }

    public TimerPhase Phase { get; private set; } = TimerPhase.Idle;

    /// <summary>用户设定时长（由六位数字拼出来）。</summary>
    public TimeSpan Configured => new(
        _digits[0] * 10 + _digits[1],
        _digits[2] * 10 + _digits[3],
        _digits[4] * 10 + _digits[5]);

    public TimeSpan Remaining => Phase switch
    {
        TimerPhase.Running => _remaining - _watch.Elapsed,
        TimerPhase.Idle => Configured,
        _ => _remaining
    };

    public event EventHandler? Changed;
    public event EventHandler? Finished;

    /// <summary>剩余整秒数变化时触发（用于 3/2/1 秒提示音）。</summary>
    public event Action<int>? SecondChanged;

    /// <summary>不联动，到顶回绕到 0，到底回绕到最大值。</summary>
    public void AddDigit(int index, int delta)
    {
        if (Phase != TimerPhase.Idle || index < 0 || index >= _digits.Length)
        {
            return;
        }

        var max = MaxDigit[index];
        var value = _digits[index] + delta;

        if (value > max)
        {
            value = 0;
        }
        else if (value < 0)
        {
            value = max;
        }

        _digits[index] = value;
        _remaining = Configured;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Start()
    {
        if (Phase != TimerPhase.Idle || Configured <= TimeSpan.Zero)
        {
            return;
        }

        _remaining = Configured;
        _watch.Restart();
        Phase = TimerPhase.Running;
        _lastSecond = -1;
        _tick.Start();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Pause()
    {
        if (Phase != TimerPhase.Running)
        {
            return;
        }

        _remaining -= _watch.Elapsed;
        if (_remaining < TimeSpan.Zero)
        {
            _remaining = TimeSpan.Zero;
        }

        _watch.Stop();
        _tick.Stop();
        Phase = TimerPhase.Paused;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Resume()
    {
        if (Phase != TimerPhase.Paused)
        {
            return;
        }

        _watch.Restart();
        Phase = TimerPhase.Running;
        _lastSecond = -1;
        _tick.Start();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Reset()
    {
        _tick.Stop();
        _watch.Reset();
        _remaining = Configured;
        _lastSecond = -1;
        Phase = TimerPhase.Idle;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Stop()
    {
        _tick.Stop();
        _watch.Reset();
        _remaining = Configured;
        Phase = TimerPhase.Idle;
    }

    private void OnTick()
    {
        if (Phase != TimerPhase.Running)
        {
            return;
        }

        var left = _remaining - _watch.Elapsed;
        var seconds = (int)Math.Ceiling(left.TotalSeconds);

        if (seconds != _lastSecond)
        {
            _lastSecond = seconds;
            SecondChanged?.Invoke(seconds);
        }

        if (left <= TimeSpan.Zero)
        {
            _tick.Stop();
            _watch.Stop();
            _remaining = TimeSpan.Zero;
            Phase = TimerPhase.Finished;
            Changed?.Invoke(this, EventArgs.Empty);
            Finished?.Invoke(this, EventArgs.Empty);
            return;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }
}
