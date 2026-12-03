using System.Drawing;
using System.Windows.Forms;

namespace SyiOverlay;

internal static class Theme
{
    // «Артбук»: тёплая бумага, фиолетовые акценты, тонкие линии
    public static readonly Color Bg = Color.FromArgb(247, 244, 239);
    public static readonly Color Panel = Color.FromArgb(239, 234, 243);
    public static readonly Color Panel2 = Color.FromArgb(255, 255, 255);
    public static readonly Color Hover = Color.FromArgb(242, 236, 247);
    public static readonly Color Selected = Color.FromArgb(230, 218, 243);
    public static readonly Color Line = Color.FromArgb(216, 208, 227);
    public static readonly Color Text = Color.FromArgb(31, 27, 36);
    public static readonly Color Muted = Color.FromArgb(110, 102, 121);
    public static readonly Color Dim = Color.FromArgb(154, 147, 166);
    public static readonly Color Accent = Color.FromArgb(106, 75, 147);
    public static readonly Color AccentSoft = Color.FromArgb(138, 95, 168);
    public static readonly Color Star = Color.FromArgb(195, 154, 62);
    public static readonly Color White = Color.FromArgb(255, 255, 255);

    private static Font MakeFont(string family, float size, FontStyle style)
    {
        try
        {
            var font = new Font(family, size, style);
            if (string.Equals(font.Name, family, System.StringComparison.OrdinalIgnoreCase))
            {
                return font;
            }

            font.Dispose();
        }
        catch
        {
            // шрифта нет — используем запасной
        }

        return new Font("Segoe UI", size, style);
    }

    public static readonly Font TitleFont = MakeFont("Segoe UI Semibold", 10.5f, FontStyle.Bold);
    public static readonly Font WordFont = MakeFont("Segoe UI", 10.25f, FontStyle.Bold);
    public static readonly Font DescFont = MakeFont("Segoe UI", 8.25f, FontStyle.Regular);
    public static readonly Font UiFont = MakeFont("Segoe UI", 9f, FontStyle.Regular);
    public static readonly Font SmallFont = MakeFont("Segoe UI", 7.75f, FontStyle.Regular);
    public static readonly Font SmallBoldFont = MakeFont("Segoe UI", 7.75f, FontStyle.Bold);
    public static readonly Font StarFont = MakeFont("Segoe UI", 10f, FontStyle.Regular);
}

internal sealed class BufferedListBox : ListBox
{
    /// <summary>Срабатывает до активации окна кликом — удобно, чтобы запомнить прежнее активное окно.</summary>
    public event EventHandler? BeforeActivation;

    public BufferedListBox()
    {
        DoubleBuffered = true;
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0021 /* WM_MOUSEACTIVATE */)
        {
            BeforeActivation?.Invoke(this, EventArgs.Empty);
        }

        base.WndProc(ref m);
    }
}
