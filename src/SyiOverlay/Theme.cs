using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace SyiOverlay;

internal static class Theme
{
    // бумага артбука
    public static readonly Color Bg = Color.FromArgb(246, 243, 238);
    public static readonly Color Paper = Color.FromArgb(246, 243, 238);
    public static readonly Color Ink = Color.FromArgb(23, 21, 26);
    public static readonly Color Muted = Color.FromArgb(109, 104, 117);
    public static readonly Color Faint = Color.FromArgb(160, 154, 164);
    public static readonly Color Line = Color.FromArgb(214, 208, 200);
    public static readonly Color LineSoft = Color.FromArgb(231, 226, 219);
    public static readonly Color Red = Color.FromArgb(163, 30, 43);
    public static readonly Color RedSoft = Color.FromArgb(198, 84, 94);
    public static readonly Color Plum = Color.FromArgb(107, 90, 144);
    public static readonly Color Selection = Color.FromArgb(239, 232, 222);
    public static readonly Color Hover = Color.FromArgb(248, 244, 238);
    public static readonly Color White = Color.FromArgb(255, 255, 255);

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

    public static readonly Font Display = MakeFont("Bahnschrift Condensed", 25f, FontStyle.Bold);
    public static readonly Font DisplaySmall = MakeFont("Bahnschrift Condensed", 15f, FontStyle.Bold);
    public static readonly Font WordFont = MakeFont("Segoe UI Semibold", 10.25f, FontStyle.Regular);
    public static readonly Font DescFont = MakeFont("Segoe UI", 8.25f, FontStyle.Regular);
    public static readonly Font UiFont = MakeFont("Segoe UI", 9f, FontStyle.Regular);
    public static readonly Font SmallFont = MakeFont("Segoe UI", 7.75f, FontStyle.Regular);
    public static readonly Font SmallBold = MakeFont("Segoe UI", 7.75f, FontStyle.Bold);
    public static readonly Font Mono = MakeFont("Consolas", 7.75f, FontStyle.Regular);
    public static readonly Font StarFont = MakeFont("Segoe UI", 10f, FontStyle.Regular);

    /// <summary>Текст с разрядкой — «печатная» типографика артбука.</summary>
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

    /// <summary>Едва заметная бумажная текстура (тайл).</summary>
    public static Bitmap PaperTexture()
    {
        var random = new Random(17);
        var bmp = new Bitmap(160, 160);
        using (Graphics g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.Transparent);
            for (int i = 0; i < 2200; i++)
            {
                int x = random.Next(160);
                int y = random.Next(160);
                int alpha = random.Next(4, 13);
                Color color = random.Next(2) == 0
                    ? Color.FromArgb(alpha, 120, 100, 80)
                    : Color.FromArgb(alpha, 255, 255, 255);
                bmp.SetPixel(x, y, color);
            }
        }

        return bmp;
    }
}
