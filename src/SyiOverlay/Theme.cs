using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SyiOverlay;

internal static class Theme
{
    // NERV-терминал: тёмный корпус, светлые карточки, красный акцент
    // токены из дизайн-ревью (§4)
    public static readonly Color Shell = Color.FromArgb(11, 16, 32);      // bg-0
    public static readonly Color Shell2 = Color.FromArgb(19, 26, 46);      // bg-1
    public static readonly Color Surface = Color.FromArgb(27, 36, 68);     // surface
    public static readonly Color Border = Color.FromArgb(42, 53, 88);      // border
    public static readonly Color Card = Color.FromArgb(232, 236, 245);     // text-primary на bg-1
    public static readonly Color Ok = Color.FromArgb(61, 220, 151);        // success
    public static readonly Color Paper = Card;
    public static readonly Color Bg = Shell;
    public static readonly Color CardHeader = Color.FromArgb(198, 205, 222);
    public static readonly Color Ink = Color.FromArgb(15, 23, 42);
    public static readonly Color Muted = Color.FromArgb(74, 86, 118);      // ~5.2:1 на Card
    public static readonly Color Faint = Color.FromArgb(96, 108, 138);     // ~4.6:1 на Card
    public static readonly Color Line = Color.FromArgb(152, 162, 190);
    public static readonly Color LineSoft = Color.FromArgb(185, 193, 212);
    public static readonly Color Red = Color.FromArgb(224, 52, 68);        // accent NERV (#E0344F)
    public static readonly Color RedBright = Color.FromArgb(240, 90, 104);
    public static readonly Color White = Color.FromArgb(232, 236, 245);
    public static readonly Color ShellMuted = Color.FromArgb(167, 176, 200); // ~7.5:1 на Shell
    public static readonly Color ShellLine = Color.FromArgb(58, 76, 108);
    public static readonly Color Blue = Color.FromArgb(71, 99, 155);
    public static readonly Color Selection = Color.FromArgb(186, 193, 219);
    public static readonly Color Hover = Color.FromArgb(230, 234, 243);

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
    public static readonly Font Display = MakeFont("Bahnschrift Condensed", 28f, FontStyle.Bold);
    public static readonly Font DisplaySmall = MakeFont("Bahnschrift Condensed", 15f, FontStyle.Bold);
    public static readonly Font WordFont = MakeFont("Segoe UI Semibold", 11f, FontStyle.Regular);
    public static readonly Font DescFont = MakeFont("Segoe UI", 9f, FontStyle.Regular);
    public static readonly Font UiFont = MakeFont("Segoe UI", 9f, FontStyle.Regular);
    public static readonly Font SmallFont = MakeFont("Segoe UI", 9f, FontStyle.Regular);
    public static readonly Font SmallBold = MakeFont("Segoe UI", 9f, FontStyle.Bold);
    public static readonly Font Mono = MakeFont("Consolas", 9f, FontStyle.Regular);
    public static readonly Font StarFont = MakeFont("Segoe UI", 10f, FontStyle.Regular);
    public static readonly Font Japan = MakeFont("Yu Gothic UI", 9f, FontStyle.Regular);
    public static readonly Font JapanSmall = MakeFont("Yu Gothic UI", 8f, FontStyle.Regular);
    public static readonly Font Tiny = MakeFont("Segoe UI", 7.5f, FontStyle.Regular);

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
