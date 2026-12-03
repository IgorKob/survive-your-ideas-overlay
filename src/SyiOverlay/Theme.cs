using System.Drawing;
using System.Windows.Forms;

namespace SyiOverlay;

internal static class Theme
{
    public static readonly Color Bg = Color.FromArgb(15, 17, 22);
    public static readonly Color Panel = Color.FromArgb(21, 25, 33);
    public static readonly Color Panel2 = Color.FromArgb(27, 32, 43);
    public static readonly Color Hover = Color.FromArgb(25, 30, 41);
    public static readonly Color Selected = Color.FromArgb(40, 51, 94);
    public static readonly Color Line = Color.FromArgb(37, 43, 56);
    public static readonly Color Text = Color.FromArgb(231, 234, 240);
    public static readonly Color Muted = Color.FromArgb(138, 147, 166);
    public static readonly Color Dim = Color.FromArgb(96, 105, 124);
    public static readonly Color Accent = Color.FromArgb(108, 140, 255);
    public static readonly Color AccentSoft = Color.FromArgb(150, 176, 255);
    public static readonly Color Star = Color.FromArgb(255, 203, 92);

    public static readonly Font WordFont = new("Segoe UI", 10.5f, FontStyle.Bold);
    public static readonly Font DescFont = new("Segoe UI", 8.25f);
    public static readonly Font UiFont = new("Segoe UI", 9f);
    public static readonly Font SmallFont = new("Segoe UI", 7.75f);
    public static readonly Font TitleFont = new("Segoe UI", 9.5f, FontStyle.Bold);
    public static readonly Font StarFont = new("Segoe UI", 10f);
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
