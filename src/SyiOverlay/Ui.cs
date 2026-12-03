using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace SyiOverlay;

/// <summary>Список без мерцания, запоминающий активное окно до клика.</summary>
internal sealed class BufferedListBox : ListBox
{
    public event EventHandler? BeforeActivation;

    public BufferedListBox()
    {
        DoubleBuffered = true;
        BorderStyle = BorderStyle.None;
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

/// <summary>Нумерованный индекс категорий в духе содержания артбука.</summary>
internal sealed class CategoryList : Panel
{
    public sealed class Item
    {
        public string Label = string.Empty;
        public string? Key;
        public bool Favorites;
        public int Count;
    }

    private readonly List<Item> _items = new();
    private int _hover = -1;

    public int SelectedIndex { get; private set; } = 0;
    public event EventHandler? SelectionChanged;

    public CategoryList()
    {
        DoubleBuffered = true;
        BackColor = Theme.Paper;
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer, true);
    }

    public void SetItems(IEnumerable<Item> items, int selected)
    {
        _items.Clear();
        _items.AddRange(items);
        SelectedIndex = Math.Clamp(selected, 0, Math.Max(0, _items.Count - 1));
        Invalidate();
    }

    public Item? Selected => SelectedIndex >= 0 && SelectedIndex < _items.Count ? _items[SelectedIndex] : null;

    private int RowHeight => Metrics.P(35);
    private int TopPad => Metrics.P(10);

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        using (var paper = new SolidBrush(Theme.Paper))
        {
            g.FillRectangle(paper, ClientRectangle);
        }

        using (var edge = new Pen(Theme.LineSoft))
        {
            g.DrawLine(edge, Width - 1, 0, Width - 1, Height);
        }

        const TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;

        for (int i = 0; i < _items.Count; i++)
        {
            Item item = _items[i];
            int y = TopPad + i * RowHeight;
            var row = new Rectangle(0, y, Width - 1, RowHeight);
            bool active = i == SelectedIndex;
            bool hover = i == _hover;

            if (active)
            {
                using var brush = new SolidBrush(Theme.Selection);
                g.FillRectangle(brush, row);
                using var accent = new SolidBrush(Theme.Red);
                g.FillRectangle(accent, 0, y, Metrics.P(2), RowHeight);
            }
            else if (hover)
            {
                using var brush = new SolidBrush(Theme.Hover);
                g.FillRectangle(brush, row);
            }

            TextRenderer.DrawText(g, (i + 1).ToString("00"), Theme.Mono,
                new Point(Metrics.P(18), y + Metrics.P(11)), active ? Theme.Red : Theme.Faint, flags);

            string label = item.Label;
            Color labelColor = active ? Theme.Ink : Theme.Muted;
            Font labelFont = active ? Theme.SmallBold : Theme.SmallFont;
            TextRenderer.DrawText(g, label, labelFont, new Point(Metrics.P(44), y + Metrics.P(10)), labelColor, flags);

            string count = item.Count.ToString();
            int countWidth = TextRenderer.MeasureText(g, count, Theme.Mono, Size.Empty, flags).Width;
            int countX = Width - Metrics.P(14) - countWidth;
            TextRenderer.DrawText(g, count, Theme.Mono, new Point(countX, y + Metrics.P(11)),
                active ? Theme.Ink : Theme.Faint, flags);

            int labelWidth = TextRenderer.MeasureText(g, label, labelFont, Size.Empty, flags).Width;
            int dotsStart = Metrics.P(44) + labelWidth + Metrics.P(8);
            int dotsEnd = countX - Metrics.P(8);
            using var dot = new SolidBrush(active ? Theme.Muted : Theme.Line);
            for (int x = dotsStart; x < dotsEnd; x += Metrics.P(6))
            {
                g.FillRectangle(dot, x, y + Metrics.P(19), Math.Max(1, Metrics.P(1)), Math.Max(1, Metrics.P(1)));
            }
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int index = e.Y < TopPad ? -1 : (e.Y - TopPad) / RowHeight;
        if (index >= _items.Count) index = -1;
        if (index != _hover)
        {
            _hover = index;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hover = -1;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        int index = e.Y < TopPad ? -1 : (e.Y - TopPad) / RowHeight;
        if (index < 0 || index >= _items.Count || index == SelectedIndex) return;

        SelectedIndex = index;
        Invalidate();
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>Строка-галочка в настройках: тонкая рамка, красная отметка.</summary>
internal sealed class CheckRow : Control
{
    private bool _checked;

    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal bool Checked
    {
        get => _checked;
        set
        {
            _checked = value;
            Invalidate();
        }
    }

    public event EventHandler? CheckedChanged;

    public CheckRow()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Height = Metrics.P(30);
        BackColor = Theme.Paper;
        ForeColor = Theme.Ink;
        Font = Theme.UiFont;
        Cursor = Cursors.Hand;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        using (var paper = new SolidBrush(Theme.Paper))
        {
            g.FillRectangle(paper, ClientRectangle);
        }

        int box = Metrics.P(14);
        int top = (Height - box) / 2;
        var rect = new Rectangle(Metrics.P(2), top, box, box);

        if (_checked)
        {
            using var fill = new SolidBrush(Theme.Red);
            g.FillRectangle(fill, rect);
            using var pen = new Pen(Theme.White, Math.Max(1.4f, Metrics.P(1.4f)));
            g.DrawLines(pen, new[]
            {
                new Point(rect.Left + Metrics.P(3), rect.Top + Metrics.P(7)),
                new Point(rect.Left + Metrics.P(6), rect.Top + Metrics.P(10)),
                new Point(rect.Left + Metrics.P(11), rect.Top + Metrics.P(4))
            });
        }
        else
        {
            using var pen = new Pen(Theme.Ink, 1f);
            g.DrawRectangle(pen, rect);
        }

        TextRenderer.DrawText(g, Text, Font, new Point(Metrics.P(26), (Height - Font.Height) / 2),
            Enabled ? Theme.Ink : Theme.Faint, TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        Checked = !Checked;
        CheckedChanged?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        Invalidate();
    }
}
