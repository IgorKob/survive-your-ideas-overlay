using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace SyiOverlay;

/// <summary>Счётчик кадров и времени отрисовки — для замеров отзывчивости.</summary>
internal static class Perf
{
    private static readonly Stopwatch Clock = Stopwatch.StartNew();
    private static long _frames;
    private static double _totalMs;
    private static double _maxMs;

    public static long Begin() => Stopwatch.GetTimestamp();

    public static void End(long startTicks)
    {
        double ms = (Stopwatch.GetTimestamp() - startTicks) * 1000.0 / Stopwatch.Frequency;
        _frames++;
        _totalMs += ms;
        if (ms > _maxMs) _maxMs = ms;
    }

    public static string Report()
    {
        double avg = _frames == 0 ? 0 : _totalMs / _frames;
        double uptime = Clock.Elapsed.TotalSeconds;
        double fps = uptime <= 0 ? 0 : _frames / uptime;
        return $"frames={_frames} avg={avg:F2}ms max={_maxMs:F2}ms ~{fps:F0}fps";
    }

    public static void Reset()
    {
        _frames = 0;
        _totalMs = 0;
        _maxMs = 0;
    }
}