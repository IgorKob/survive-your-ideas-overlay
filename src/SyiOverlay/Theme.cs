using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SyiOverlay;

internal static class Theme
{
    // NERV-терминал: тёмный корпус, светлые карточки, красный акцент
    // ПАЛИТРА РЕДИЗАЙНА (§4): пять токенов — весь набор
    public static readonly Color Void = Color.FromArgb(10, 11, 16);       // #0A0B10 фон окна
    public static readonly Color Panel = Color.FromArgb(20, 22, 31);      // #14161F поверхности
    public static readonly Color Line = Color.FromArgb(43, 47, 61);       // #2B2F3D линии 1px
    public static readonly Color Ink = Color.FromArgb(236, 232, 223);     // #ECE8DF основной текст
    public static readonly Color Ink2 = Color.FromArgb(154, 160, 180);    // #9AA0B4 вторичный
    public static readonly Color Signal = Color.FromArgb(255, 90, 31);    // #FF5A1F сигнальный

    // совместимость со старыми именами
    public static readonly Color Shell = Void;
    public static readonly Color Shell2 = Panel;
    public static readonly Color Surface = Panel;
    public static readonly Color Border = Line;
    public static readonly Color Card = Panel;
    public static readonly Color Paper = Panel;
    public static readonly Color Bg = Void;
    public static readonly Color CardHeader = Panel;
    public static readonly Color Muted = Ink2;
    public static readonly Color Faint = Color.FromArgb(120, 126, 146);
    public static readonly Color Red = Signal;
    public static readonly Color RedBright = Color.FromArgb(255, 122, 70);
    public static readonly Color White = Ink;
    public static readonly Color ShellMuted = Ink2;
    public static readonly Color ShellLine = Line;
    public static readonly Color LineSoft = Color.FromArgb(58, 63, 80);
    public static readonly Color Blue = Ink2;
    public static readonly Color Ok = Color.FromArgb(87, 214, 149);
    public static readonly Color Selection = Color.FromArgb(32, 35, 47);
    public static readonly Color Hover = Color.FromArgb(26, 29, 40);
    private static Font MakeFont(string family, float size, FontStyle style)
    {
        try
        {
            var font = new Font(family, size, style);
            if (string.Equals(font.Name, family, StringComparison.OrdinalIgnoreCase))
            {
                return font;
            }

            font.Dispose();
        }
        catch
        {
            // шрифта нет — берём запасной
        }

        return new Font("Segoe UI", size, style);
    }

    // ЕДИНАЯ ШКАЛА (5 размеров): 28 / 15 / 11 / 9 / 7.5
    public static readonly Font Display = MakeFont("Bahnschrift Condensed", 32f, FontStyle.Bold);   // 32 заголовок окна
    public static readonly Font Hero = MakeFont("Bahnschrift Condensed", 30f, FontStyle.Bold);       // 64 слово в герое (примерно)
    public static readonly Font Section = MakeFont("Segoe UI", 20f / 1.333f, FontStyle.Regular);     // 20 разделы
    public static readonly Font WordFont = MakeFont("Segoe UI", 16f / 1.333f, FontStyle.Regular);    // 16 строка
    public static readonly Font DescFont = MakeFont("Segoe UI", 14f / 1.333f, FontStyle.Regular);    // 14 описание
    public static readonly Font SmallFont = MakeFont("Segoe UI", 12f / 1.333f, FontStyle.Regular);   // 12 подписи
    public static readonly Font SmallBold = MakeFont("Segoe UI Semibold", 12f / 1.333f, FontStyle.Regular);
    public static readonly Font UiFont = MakeFont("Segoe UI", 10f, FontStyle.Regular);
    public static readonly Font Mono = MakeFont("Consolas", 12f / 1.333f, FontStyle.Regular);
    public static readonly Font DisplaySmall = MakeFont("Bahnschrift Condensed", 15f, FontStyle.Bold);
    public static readonly Font StarFont = MakeFont("Segoe UI", 10f, FontStyle.Regular);
    public static readonly Font Japan = MakeFont("Yu Gothic UI", 9f, FontStyle.Regular);
    public static readonly Font JapanSmall = MakeFont("Yu Gothic UI", 8f, FontStyle.Regular);
    public static readonly Font Tiny = MakeFont("Segoe UI", 9f / 1.333f, FontStyle.Regular);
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
