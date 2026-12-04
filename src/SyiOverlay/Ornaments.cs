using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace SyiOverlay;

internal enum IconKind
{
    None,
    Search,
    Enter,
    Slash,
    Gear,
    Chat,
    Pin,
    Keyboard,
    Star,
    Eye,
    Diamond,
    Bolt,
    Crosshair,
    Warning,
    User,
    Skull,
    Paw,
    Leaf,
    Cloud,
    Building,
    Fork,
    Box,
    Smile,
    Grid
}

/// <summary>Тонкие линейные пиктограммы и типографские орнаменты в духе артбука.</summary>
internal static class Ornaments
{
    public static void DrawIcon(Graphics g, IconKind kind, Rectangle rect, Color color, float thickness = 1f)
    {
        using var pen = new Pen(color, thickness) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var brush = new SolidBrush(color);
        SmoothingMode oldSmoothing = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        int cx = rect.Left + rect.Width / 2;
        int cy = rect.Top + rect.Height / 2;
        int r = Math.Min(rect.Width, rect.Height) / 2;

        switch (kind)
        {
            case IconKind.Search:
                g.DrawEllipse(pen, cx - r + 1, cy - r + 1, r + 3, r + 3);
                g.DrawLine(pen, cx + r - 2, cy + r - 2, rect.Right - 1, rect.Bottom - 1);
                break;

            case IconKind.Enter:
                g.DrawLine(pen, rect.Right - 2, rect.Top + 2, rect.Right - 2, cy);
                g.DrawLine(pen, rect.Right - 2, cy, rect.Left + 3, cy);
                g.DrawLine(pen, rect.Left + 3, cy, rect.Left + 7, cy - 4);
                g.DrawLine(pen, rect.Left + 3, cy, rect.Left + 7, cy + 4);
                break;

            case IconKind.Slash:
                g.DrawLine(pen, rect.Right - 3, rect.Top + 2, rect.Left + 3, rect.Bottom - 2);
                break;

            case IconKind.Gear:
                g.DrawEllipse(pen, cx - r + 3, cy - r + 3, 2 * r - 6, 2 * r - 6);
                for (int i = 0; i < 8; i++)
                {
                    double angle = i * Math.PI / 4;
                    int x1 = cx + (int)(Math.Cos(angle) * (r - 2));
                    int y1 = cy + (int)(Math.Sin(angle) * (r - 2));
                    int x2 = cx + (int)(Math.Cos(angle) * r);
                    int y2 = cy + (int)(Math.Sin(angle) * r);
                    g.DrawLine(pen, x1, y1, x2, y2);
                }
                break;

            case IconKind.Chat:
                g.DrawRectangle(pen, rect.Left + 1, rect.Top + 2, rect.Width - 2, rect.Height - 5);
                g.DrawLine(pen, rect.Left + 4, rect.Bottom - 3, rect.Left + 4, rect.Bottom - 1);
                g.DrawLine(pen, rect.Left + 4, rect.Bottom - 1, rect.Left + 7, rect.Bottom - 3);
                break;

            case IconKind.Pin:
                g.DrawRectangle(pen, cx - 3, rect.Top + 1, 6, 6);
                g.DrawLine(pen, cx, rect.Top + 7, cx, rect.Bottom - 1);
                g.DrawLine(pen, cx - 2, rect.Bottom - 1, cx + 2, rect.Bottom - 1);
                break;

            case IconKind.Keyboard:
                g.DrawRectangle(pen, rect.Left + 1, cy - 3, rect.Width - 2, 7);
                for (int i = 0; i < 3; i++)
                {
                    g.FillRectangle(brush, rect.Left + 4 + i * 3, cy, 1, 1);
                }
                break;

            case IconKind.Star:
                DrawStar(g, pen, cx, cy, r - 1);
                break;

            case IconKind.Eye:
                g.DrawArc(pen, rect.Left + 1, cy - 4, rect.Width - 2, 8, 200, 140);
                g.DrawArc(pen, rect.Left + 1, cy - 4, rect.Width - 2, 8, 20, 140);
                g.FillEllipse(brush, cx - 2, cy - 2, 4, 4);
                break;

            case IconKind.Diamond:
                var points = new[]
                {
                    new Point(cx, rect.Top + 2), new Point(rect.Right - 2, cy),
                    new Point(cx, rect.Bottom - 2), new Point(rect.Left + 2, cy)
                };
                g.FillPolygon(brush, points);
                break;

            case IconKind.Bolt:
                g.DrawLines(pen, new[]
                {
                    new Point(cx + 2, rect.Top + 1), new Point(cx - 3, cy),
                    new Point(cx + 1, cy), new Point(cx - 2, rect.Bottom - 1)
                });
                break;

            case IconKind.Crosshair:
                g.DrawEllipse(pen, cx - r + 2, cy - r + 2, 2 * r - 4, 2 * r - 4);
                g.DrawLine(pen, cx, rect.Top + 1, cx, rect.Top + 5);
                g.DrawLine(pen, cx, rect.Bottom - 5, cx, rect.Bottom - 1);
                g.DrawLine(pen, rect.Left + 1, cy, rect.Left + 5, cy);
                g.DrawLine(pen, rect.Right - 5, cy, rect.Right - 1, cy);
                break;

            case IconKind.Warning:
                g.DrawPolygon(pen, new[]
                {
                    new Point(cx, rect.Top + 1), new Point(rect.Right - 1, rect.Bottom - 1),
                    new Point(rect.Left + 1, rect.Bottom - 1)
                });
                g.DrawLine(pen, cx, cy - 1, cx, cy + 3);
                g.FillEllipse(brush, cx - 1, rect.Bottom - 5, 2, 2);
                break;

            case IconKind.User:
                g.DrawEllipse(pen, cx - 3, rect.Top + 1, 6, 6);
                g.DrawArc(pen, cx - r + 1, cy + 2, 2 * r - 2, 2 * r, 200, 140);
                break;

            case IconKind.Skull:
                g.DrawEllipse(pen, cx - r + 2, rect.Top + 1, 2 * r - 4, 2 * r - 6);
                g.FillEllipse(brush, cx - 3, cy - 3, 2, 2);
                g.FillEllipse(brush, cx + 1, cy - 3, 2, 2);
                g.DrawLine(pen, cx - 2, rect.Bottom - 3, cx - 2, rect.Bottom - 1);
                g.DrawLine(pen, cx + 2, rect.Bottom - 3, cx + 2, rect.Bottom - 1);
                break;

            case IconKind.Paw:
                g.FillEllipse(brush, cx - 3, cy - 1, 6, 5);
                g.FillEllipse(brush, cx - 6, cy - 6, 3, 3);
                g.FillEllipse(brush, cx - 1, cy - 8, 3, 3);
                g.FillEllipse(brush, cx + 4, cy - 5, 3, 3);
                break;

            case IconKind.Leaf:
                g.DrawArc(pen, rect.Left + 1, rect.Top + 2, rect.Width - 2, rect.Height - 4, 90, 180);
                g.DrawArc(pen, rect.Left + 1, rect.Top + 2, rect.Width - 2, rect.Height - 4, 270, 180);
                g.DrawLine(pen, cx, rect.Top + 3, cx, rect.Bottom - 3);
                break;

            case IconKind.Cloud:
                g.DrawArc(pen, cx - 7, cy - 3, 8, 8, 180, 180);
                g.DrawArc(pen, cx - 2, cy - 6, 9, 9, 180, 180);
                g.DrawArc(pen, cx + 2, cy - 3, 7, 8, 180, 180);
                g.DrawLine(pen, cx - 6, cy + 5, cx + 7, cy + 5);
                break;

            case IconKind.Building:
                g.DrawRectangle(pen, cx - 5, cy - 6, 10, 13);
                g.FillRectangle(brush, cx - 3, cy - 4, 2, 2);
                g.FillRectangle(brush, cx + 1, cy - 4, 2, 2);
                g.FillRectangle(brush, cx - 3, cy, 2, 2);
                g.FillRectangle(brush, cx + 1, cy, 2, 2);
                break;

            case IconKind.Fork:
                g.DrawLine(pen, cx - 4, rect.Top + 2, cx - 4, cy + 2);
                g.DrawLine(pen, cx, rect.Top + 2, cx, cy + 2);
                g.DrawLine(pen, cx + 4, rect.Top + 2, cx + 4, cy + 2);
                g.DrawLine(pen, cx - 4, cy + 2, cx + 4, cy + 2);
                g.DrawLine(pen, cx, cy + 2, cx, rect.Bottom - 1);
                break;

            case IconKind.Box:
                g.DrawRectangle(pen, cx - 5, cy - 4, 10, 9);
                g.DrawLine(pen, cx - 5, cy - 4, cx, cy);
                g.DrawLine(pen, cx + 5, cy - 4, cx, cy);
                g.DrawLine(pen, cx, cy, cx, cy + 5);
                break;

            case IconKind.Smile:
                g.DrawEllipse(pen, cx - 6, cy - 6, 12, 12);
                g.FillEllipse(brush, cx - 3, cy - 2, 2, 2);
                g.FillEllipse(brush, cx + 1, cy - 2, 2, 2);
                g.DrawArc(pen, cx - 4, cy - 1, 8, 6, 20, 140);
                break;

            case IconKind.Grid:
                g.DrawRectangle(pen, cx - 6, cy - 6, 5, 5);
                g.DrawRectangle(pen, cx + 1, cy - 6, 5, 5);
                g.DrawRectangle(pen, cx - 6, cy + 1, 5, 5);
                g.DrawRectangle(pen, cx + 1, cy + 1, 5, 5);
                break;
        }

        g.SmoothingMode = oldSmoothing;
    }

    private static void DrawStar(Graphics g, Pen pen, int cx, int cy, int r)
    {
        var points = new PointF[10];
        for (int i = 0; i < 10; i++)
        {
            double angle = -Math.PI / 2 + i * Math.PI / 5;
            double radius = i % 2 == 0 ? r : r * 0.42;
            points[i] = new PointF((float)(cx + Math.Cos(angle) * radius), (float)(cy + Math.Sin(angle) * radius));
        }

        g.DrawPolygon(pen, points);
    }

    /// <summary>Типографские уголки-метки по краям блока.</summary>
    public static void DrawCropMarks(Graphics g, Rectangle rect, Color color, int size, float thickness = 1f)
    {
        using var pen = new Pen(color, thickness);
        int s = size;
        g.DrawLine(pen, rect.Left, rect.Top, rect.Left + s, rect.Top);
        g.DrawLine(pen, rect.Left, rect.Top, rect.Left, rect.Top + s);
        g.DrawLine(pen, rect.Right, rect.Top, rect.Right - s, rect.Top);
        g.DrawLine(pen, rect.Right, rect.Top, rect.Right, rect.Top + s);
        g.DrawLine(pen, rect.Left, rect.Bottom, rect.Left + s, rect.Bottom);
        g.DrawLine(pen, rect.Left, rect.Bottom, rect.Left, rect.Bottom - s);
        g.DrawLine(pen, rect.Right, rect.Bottom, rect.Right - s, rect.Bottom);
        g.DrawLine(pen, rect.Right, rect.Bottom, rect.Right, rect.Bottom - s);
    }

    /// <summary>Уголковые скобки карточки — 8 коротких линий.</summary>
    public static void DrawBrackets(Graphics g, Rectangle rect, Color color, int length)
    {
        using var pen = new Pen(color);
        int l = length;
        g.DrawLine(pen, rect.Left, rect.Top, rect.Left + l, rect.Top);
        g.DrawLine(pen, rect.Left, rect.Top, rect.Left, rect.Top + l);
        g.DrawLine(pen, rect.Right, rect.Top, rect.Right - l, rect.Top);
        g.DrawLine(pen, rect.Right, rect.Top, rect.Right, rect.Top + l);
        g.DrawLine(pen, rect.Left, rect.Bottom, rect.Left + l, rect.Bottom);
        g.DrawLine(pen, rect.Left, rect.Bottom, rect.Left, rect.Bottom - l);
        g.DrawLine(pen, rect.Right, rect.Bottom, rect.Right - l, rect.Bottom);
        g.DrawLine(pen, rect.Right, rect.Bottom, rect.Right, rect.Bottom - l);
    }

    /// <summary>Полутоновая сетка точек (очень тихая).</summary>
    public static void DrawHalftone(Graphics g, Rectangle rect, Color color, int step, int dot)
    {
        using var brush = new SolidBrush(color);
        for (int y = rect.Top; y < rect.Bottom; y += step)
        {
            for (int x = rect.Left; x < rect.Right; x += step)
            {
                g.FillRectangle(brush, x, y, dot, dot);
            }
        }
    }

    /// <summary>Двойная линейка — тонкая и волосяная.</summary>
    public static void DrawDoubleRule(Graphics g, int left, int right, int y, Color color)
    {
        using var pen = new Pen(color);
        g.DrawLine(pen, left, y, right, y);
        using var hair = new Pen(Color.FromArgb(120, color));
        g.DrawLine(hair, left, y + 3, right, y + 3);
    }

    /// <summary>Пунктирная линейка.</summary>
    public static void DrawDottedRule(Graphics g, int left, int right, int y, Color color, int dash = 2, int gap = 4)
    {
        using var pen = new Pen(color);
        for (int x = left; x < right; x += dash + gap)
        {
            g.DrawLine(pen, x, y, Math.Min(x + dash, right), y);
        }
    }

    /// <summary>Повёрнутый текст с разрядкой (использует DrawString, поэтому трансформации работают).</summary>
    public static void DrawRotatedSpaced(Graphics g, string text, Font font, Color color, int x, int y, float angle, float spacing)
    {
        var state = g.Save();
        g.TranslateTransform(x, y);
        g.RotateTransform(angle);
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

        float cursor = 0;
        using var brush = new SolidBrush(color);
        foreach (char c in text)
        {
            string s = c.ToString();
            g.DrawString(s, font, brush, cursor, 0, StringFormat.GenericTypographic);
            cursor += g.MeasureString(s, font, PointF.Empty, StringFormat.GenericTypographic).Width + spacing;
        }

        g.Restore(state);
    }
}
