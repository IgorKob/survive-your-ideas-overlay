using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace SyiOverlay;

/// <summary>Компактный степпер в стиле страницы: рамка 1 px, значение, треугольники.</summary>
internal sealed class Stepper : Control
{
    private int _value;

    internal int Minimum;
    internal int Maximum = 600;
    internal int Step = 10;

    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal int Value
    {
        get => _value;
        set
        {
            int clamped = Math.Clamp(value, Minimum, Maximum);
            if (clamped == _value) return;
            _value = clamped;
            Invalidate();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public event EventHandler? ValueChanged;

    public Stepper()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Height = Metrics.P(26);
        Width = Metrics.P(70);
        BackColor = Theme.Paper;
        Cursor = Cursors.Hand;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        using (var paper = new SolidBrush(Theme.Paper))
        {
            g.FillRectangle(paper, ClientRectangle);
        }

        using (var pen = new Pen(Theme.Line))
        {
            g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            g.DrawLine(pen, Width - Metrics.P(18), 0, Width - Metrics.P(18), Height - 1);
        }

        TextRenderer.DrawText(g, _value.ToString(), Theme.Mono,
            new Rectangle(Metrics.P(6), 0, Width - Metrics.P(26), Height), Theme.Ink,
            TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

        using var brush = new SolidBrush(Theme.Muted);
        int cx = Width - Metrics.P(9);
        g.FillPolygon(brush, new[]
        {
            new Point(cx - Metrics.P(3), Height / 2 - Metrics.P(4)),
            new Point(cx + Metrics.P(3), Height / 2 - Metrics.P(4)),
            new Point(cx, Height / 2 - Metrics.P(8))
        });
        g.FillPolygon(brush, new[]
        {
            new Point(cx - Metrics.P(3), Height / 2 + Metrics.P(4)),
            new Point(cx + Metrics.P(3), Height / 2 + Metrics.P(4)),
            new Point(cx, Height / 2 + Metrics.P(8))
        });
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.X < Width - Metrics.P(18)) return;

        Value += e.Y < Height / 2 ? Step : -Step;
    }
}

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
        public IconKind Icon = IconKind.None;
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

    private int RowHeight => Metrics.P(33);
    private int TopPad => Metrics.P(36);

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

        Theme.DrawSpaced(g, "ИНДЕКС", Theme.SmallBold, Theme.Faint, Metrics.P(16), Metrics.P(14), 2f);
        Ornaments.DrawDottedRule(g, Metrics.P(16), Width - Metrics.P(16), Metrics.P(30), Theme.Line);

        const TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;

        int number = 0;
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

            string label;
            if (item.Favorites)
            {
                Ornaments.DrawIcon(g, IconKind.Star, new Rectangle(Metrics.P(22), y + Metrics.P(10), Metrics.P(12), Metrics.P(12)),
                    active ? Theme.Red : Theme.Muted, 1f);
                label = "ИЗБРАННОЕ";
                TextRenderer.DrawText(g, label, active ? Theme.SmallBold : Theme.SmallFont,
                    new Point(Metrics.P(44), y + Metrics.P(9)), active ? Theme.Ink : Theme.Muted, flags);
            }
            else
            {
                number++;
                TextRenderer.DrawText(g, number.ToString("00"), Theme.Mono,
                    new Point(Metrics.P(20), y + Metrics.P(10)), active ? Theme.Red : Theme.Faint, flags);
                Ornaments.DrawIcon(g, item.Icon, new Rectangle(Metrics.P(42), y + Metrics.P(10), Metrics.P(12), Metrics.P(12)),
                    active ? Theme.Red : Theme.Muted, 1f);
                label = item.Label;
                TextRenderer.DrawText(g, label, active ? Theme.SmallBold : Theme.SmallFont,
                    new Point(Metrics.P(62), y + Metrics.P(9)), active ? Theme.Ink : Theme.Muted, flags);
            }

            string count = item.Count.ToString();
            int countWidth = TextRenderer.MeasureText(g, count, Theme.Mono, Size.Empty, flags).Width;
            int countX = Width - Metrics.P(12) - countWidth;
            TextRenderer.DrawText(g, count, Theme.Mono, new Point(countX, y + Metrics.P(10)),
                active ? Theme.Ink : Theme.Faint, flags);

            int labelX = item.Favorites ? Metrics.P(44) : Metrics.P(62);
            int labelWidth = TextRenderer.MeasureText(g, label, active ? Theme.SmallBold : Theme.SmallFont, Size.Empty, flags).Width;
            int dotsStart = labelX + labelWidth + Metrics.P(5);
            int dotsEnd = countX - Metrics.P(5);
            if (dotsEnd - dotsStart < Metrics.P(4)) continue;

            using var dot = new SolidBrush(active ? Theme.Muted : Theme.Line);
            for (int x = dotsStart; x < dotsEnd; x += Metrics.P(4))
            {
                g.FillRectangle(dot, x, y + Metrics.P(18), Math.Max(1, Metrics.P(1)), Math.Max(1, Metrics.P(1)));
            }
        }

        if (_items.Count == 0) return;

        int categories = Math.Max(0, _items.Count - 2);
        Ornaments.DrawDottedRule(g, Metrics.P(16), Width - Metrics.P(16), Height - Metrics.P(34), Theme.Line);
        Theme.DrawSpaced(g, $"{categories} КАТЕГОРИЙ", Theme.SmallFont, Theme.Faint,
            Metrics.P(16), Height - Metrics.P(26), 1.2f);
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
