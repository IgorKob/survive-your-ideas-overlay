using System;
using System.Drawing;

namespace SyiOverlay;

/// <summary>Масштаб интерфейса под DPI монитора (шрифты в пунктах масштабируются системой сами).</summary>
internal static class Metrics
{
    public static float Scale { get; set; } = 1f;

    public static int P(float value) => (int)Math.Round(value * Scale);
}
