using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SyiOverlay;

internal static class Theme
{
    // NERV-терминал: тёмный корпус, светлые карточки, красный акцент
    // РЕЙ v2: Night / Slate / Hair / Mist / Frost / Eye
    public static readonly Color Night = Color.FromArgb(12, 16, 24);      // #0C1018
    public static readonly Color Slate = Color.FromArgb(21, 27, 39);      // #151B27
    public static readonly Color Hair = Color.FromArgb(38, 48, 66);       // #263042
    public static readonly Color Mist = Color.FromArgb(138, 151, 171);    // #8A97AB
    public static readonly Color Frost = Color.FromArgb(231, 237, 243);   // #E7EDF3
    public static readonly Color Eye = Color.FromArgb(224, 40, 63);       // #E0283F

    // совместимость
    public static readonly Color Shell = Night;
    public static readonly Color Shell2 = Slate;
    public static readonly Color Surface = Slate;
    public static readonly Color Border = Hair;
    public static readonly Color Card = Slate;
    public static readonly Color Paper = Slate;
    public static readonly Color Bg = Night;
    public static readonly Color CardHeader = Slate;
    public static readonly Color Ink = Frost;
    public static readonly Color Muted = Mist;
    public static readonly Color Faint = Color.FromArgb(112, 124, 142);
    public static readonly Color Line = Hair;
    public static readonly Color LineSoft = Color.FromArgb(30, 39, 54);
    public static readonly Color Red = Eye;
    public static readonly Color RedBright = Eye;
    public static readonly Color White = Frost;
    public static readonly Color ShellMuted = Mist;
    public static readonly Color ShellLine = Hair;
    public static readonly Color Blue = Mist;
    public static readonly Color Ok = Frost;
    public static readonly Color Selection = Color.FromArgb(28, 36, 51);
    public static readonly Color Hover = Color.FromArgb(23, 30, 43);
    private static Font MakeFont(string[] families, float size, FontStyle style)
    {
        foreach (string family in families)
        {
            try
            {
                using var probe = new Font(family, size, style);
                string actual = probe.Name;
                if (actual.IndexOf(family.Split(' ')[0], StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return new Font(family, size, style);
                }
            }
            catch
            {
                // пробуем следующий
            }
        }

        return new Font("Segoe UI", size, style);
    }
    // ЕДИНАЯ ШКАЛА (5 размеров): 28 / 15 / 11 / 9 / 7.5
    public static readonly Font Display = MakeFont(new[] { "Barlow Condensed SemiBold", "Barlow Condensed", "Bahnschrift Condensed" }, 16f, FontStyle.Bold);
    public static readonly Font DisplaySmall = MakeFont(new[] { "Barlow Condensed SemiBold", "Bahnschrift Condensed" }, 12f, FontStyle.Bold);
    public static readonly Font Hero = MakeFont(new[] { "Barlow Condensed Light", "Barlow Condensed", "Bahnschrift Condensed Light", "Bahnschrift Condensed" }, 34f, FontStyle.Regular);
    public static readonly Font Section = MakeFont(new[] { "Barlow", "Segoe UI" }, 15f, FontStyle.Regular);
    public static readonly Font WordFont = MakeFont(new[] { "Barlow Condensed", "Bahnschrift Condensed", "Segoe UI" }, 15f, FontStyle.Regular);
    public static readonly Font DescFont = MakeFont(new[] { "Barlow", "Segoe UI" }, 10f, FontStyle.Regular);
    public static readonly Font UiFont = MakeFont(new[] { "Barlow", "Segoe UI" }, 10f, FontStyle.Regular);
    public static readonly Font SmallFont = MakeFont(new[] { "Barlow", "Segoe UI" }, 9f, FontStyle.Regular);
    public static readonly Font SmallBold = MakeFont(new[] { "Barlow SemiBold", "Barlow", "Segoe UI Semibold", "Segoe UI" }, 9f, FontStyle.Bold);
    public static readonly Font Mono = MakeFont(new[] { "Consolas", "Cascadia Mono" }, 9f, FontStyle.Regular);
    public static readonly Font StarFont = MakeFont(new[] { "Segoe UI Symbol", "Segoe UI" }, 10f, FontStyle.Regular);
    public static readonly Font Japan = MakeFont(new[] { "Noto Sans CJK JP", "Yu Gothic UI", "MS Gothic" }, 9f, FontStyle.Regular);
    public static readonly Font JapanSmall = MakeFont(new[] { "Noto Sans CJK JP", "Yu Gothic UI", "MS Gothic" }, 8f, FontStyle.Regular);
    public static readonly Font Tiny = MakeFont(new[] { "Barlow", "Segoe UI" }, 8f, FontStyle.Regular);
    /// <summary>Текст с разрядкой — «печатная» типографика.</summary>
    public static void DrawSpaced(Graphics g, string text, Font font, Color color, int x, int y, float spacing)
    {
        float cursor = x;
        foreach (char c in text)
        {
            string s = c.ToString();
            TextRenderer.DrawText(g, s, font, new Point((int)cursor, y), color,
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            cursor += TextRenderer.MeasureText(g, s, font, Size.Empty, TextFormatFlags.NoPadding).Width + spacing;
        }
    }

    public static int MeasureSpaced(Graphics g, string text, Font font, float spacing)
    {
        float width = 0;
        foreach (char c in text)
        {
            string s = c.ToString();
            width += TextRenderer.MeasureText(g, s, font, Size.Empty, TextFormatFlags.NoPadding).Width + spacing;
        }

        return (int)Math.Max(0, width - spacing);
    }

    /// <summary>Тёмная «шумная» подложка корпуса.</summary>
    public static Bitmap ShellTexture()
    {
        var random = new Random(23);
        var bmp = new Bitmap(200, 200);
        using (Graphics g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.Transparent);
            for (int i = 0; i < 3000; i++)
            {
                int x = random.Next(200);
                int y = random.Next(200);
                int alpha = random.Next(4, 14);
                Color color = random.Next(3) == 0
                    ? Color.FromArgb(alpha, 255, 255, 255)
                    : Color.FromArgb(alpha, 0, 0, 0);
                bmp.SetPixel(x, y, color);
            }
        }

        return bmp;
    }

    /// <summary>Мягкая виньетка: прозрачный центр, затемнённые углы.</summary>
    public static void DrawVignette(Graphics g, Rectangle rect, int alpha)
    {
        if (rect.Width <= 2 || rect.Height <= 2 || alpha <= 0) return;

        Bitmap vignette = BuildVignette(alpha);
        var previous = g.InterpolationMode;
        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
        g.DrawImage(vignette, rect);
        g.InterpolationMode = previous;
    }

    private static readonly Dictionary<int, Bitmap> VignetteCache = new();

    private static Bitmap BuildVignette(int alpha)
    {
        if (VignetteCache.TryGetValue(alpha, out Bitmap? cached)) return cached;

        const int size = 192;
        var bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - size / 2f) / (size / 2f);
                float dy = (y - size / 2f) / (size / 2f);
                float radius = (float)Math.Sqrt(dx * dx + dy * dy) / 1.4142f;
                float strength = Math.Clamp((radius - 0.18f) / 0.82f, 0f, 1f);
                int a = (int)(alpha * strength * (0.35f + 0.65f * strength));
                if (a <= 0) continue;
                bmp.SetPixel(x, y, Color.FromArgb(a, 0, 0, 0));
            }
        }

        VignetteCache[alpha] = bmp;
        return bmp;
    }
    /// <summary>Светлая карточка со срезанными углами и тёмной обводкой.</summary>
    public static GraphicsPath CardPath(Rectangle rect, int cut)
    {
        var path = new GraphicsPath();
        path.AddPolygon(new[]
        {
            new Point(rect.Left + cut, rect.Top),
            new Point(rect.Right - 1, rect.Top),
            new Point(rect.Right - 1, rect.Bottom - 1 - cut),
            new Point(rect.Right - 1 - cut, rect.Bottom - 1),
            new Point(rect.Left, rect.Bottom - 1),
            new Point(rect.Left, rect.Top + cut)
        });
        return path;
    }
}