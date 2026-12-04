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
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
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

/// <summary>Panel с двойной буферизацией — без мерцания при перерисовке.</summary>
internal class BufferedPanel : Panel
{
    public BufferedPanel()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
    }
}

/// <summary>TableLayoutPanel с двойной буферизацией — без мерцания при перерисовке.</summary>
internal sealed class BufferedTableLayoutPanel : TableLayoutPanel
{
    public BufferedTableLayoutPanel()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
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

/// <summary>Виртуальный список слов: только видимые строки и плавная пиксельная прокрутка.</summary>
internal sealed class WordListView : Control
{
    private readonly List<WordEntry> _items = new();
    private readonly System.Windows.Forms.Timer _anim = new() { Interval = 10 };
    private float _offset;
    private int _targetOffset;
    private bool _draggingScroll;
    private int _dragStartY;
    private float _dragStartOffset;
    private Point _downPoint;
    private int _downIndex = -1;
    private bool _thumbHover;

    public event EventHandler? BeforeActivation;
    public event Action<WordEntry>? WordClicked;
    internal event EventHandler? SelectionChanged;
    public event Action<WordEntry>? WordRightClicked;
    public Action<Graphics, Rectangle, int, WordEntry, bool, bool>? RowPainter;

    internal int RowHeight = Metrics.P(40);
    internal bool Smooth = true;
    internal int SelectedIndex = -1;
    internal int HoverIndex { get; private set; } = -1;
    internal IReadOnlyList<WordEntry> Items => _items;

    public WordListView()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Card;
        TabStop = true;

        _anim.Tick += (_, _) =>
        {
            float diff = _targetOffset - _offset;
            if (Math.Abs(diff) < 0.6f)
            {
                _offset = (float)Math.Round(_targetOffset / (double)Math.Max(1, RowHeight)) * RowHeight;
                _targetOffset = (int)_offset;
                _anim.Stop();
            }
            else
            {
                _offset += diff * 0.26f;
            }

            Invalidate();
        };
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0021 /* WM_MOUSEACTIVATE */) BeforeActivation?.Invoke(this, EventArgs.Empty);
        base.WndProc(ref m);
    }

    internal void SetItems(IEnumerable<WordEntry> items, bool resetScroll = true)
    {
        _items.Clear();
        _items.AddRange(items);

        if (resetScroll)
        {
            _offset = 0;
            _targetOffset = 0;
            SelectedIndex = _items.Count > 0 ? 0 : -1;
        }
        else if (SelectedIndex >= _items.Count)
        {
            SelectedIndex = _items.Count - 1;
        }

        Clamp();
        _anim.Stop();
        Invalidate();
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    internal void ScrollByPixels(int pixels)
    {
        _targetOffset = Math.Clamp(_targetOffset + pixels, 0, MaxOffset);

        if (!Smooth)
        {
            _offset = _targetOffset;
            _anim.Stop();
            Invalidate();
            return;
        }

        if (!_anim.Enabled) _anim.Start();
    }

    internal void JumpTo(int index)
    {
        if (index < 0 || index >= _items.Count) return;
        int top = index * RowHeight;
        _offset = top;
        _targetOffset = top;
        _anim.Stop();
        Invalidate();
    }

    internal void Page(int direction)
    {
        int visible = Math.Max(1, ClientSize.Height / Math.Max(1, RowHeight));
        ScrollByPixels(direction * visible * RowHeight);
    }

    internal void MoveSelection(int delta)
    {
        if (_items.Count == 0) return;
        SelectedIndex = Math.Clamp((SelectedIndex < 0 ? 0 : SelectedIndex) + delta, 0, _items.Count - 1);
        EnsureVisible(SelectedIndex);
        Invalidate();
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    internal void GoHome()
    {
        _targetOffset = 0;
        SelectedIndex = _items.Count > 0 ? 0 : -1;
        _anim.Start();
    }

    internal void GoEnd()
    {
        _targetOffset = MaxOffset;
        SelectedIndex = _items.Count - 1;
        _anim.Start();
    }

    private int MaxOffset => Math.Max(0, _items.Count * RowHeight - ClientSize.Height);

    private void Clamp()
    {
        _offset = Math.Clamp(_offset, 0, MaxOffset);
        _targetOffset = Math.Clamp(_targetOffset, 0, MaxOffset);
    }

    private int IndexAt(int y) => _items.Count == 0 ? -1 : (int)((y + _offset) / Math.Max(1, RowHeight));

    private void EnsureVisible(int index)
    {
        if (index < 0) return;
        int top = index * RowHeight;
        if (top < _targetOffset) _targetOffset = top;
        else if (top + RowHeight > _targetOffset + ClientSize.Height) _targetOffset = top + RowHeight - ClientSize.Height;
        _targetOffset = Math.Clamp(_targetOffset, 0, MaxOffset);
        if (!_anim.Enabled) _anim.Start();
    }

    private (int Top, int Height) Thumb()
    {
        int visible = Math.Max(1, ClientSize.Height / Math.Max(1, RowHeight));
        int total = Math.Max(visible, _items.Count);
        int thumbHeight = Math.Max(Metrics.P(28), (int)((long)ClientSize.Height * visible / total));
        int maxOffset = MaxOffset;
        int thumbTop = maxOffset <= 0 ? 0 : (int)((long)(ClientSize.Height - thumbHeight) * Math.Clamp((int)_offset, 0, maxOffset) / maxOffset);
        return (thumbTop, thumbHeight);
    }

    internal void OnPaintPublic(Graphics g) => PaintList(g);

    protected override void OnPaint(PaintEventArgs e) => PaintList(e.Graphics);

    private void PaintList(Graphics g)
    {
        long frameStart = Perf.Begin();
        using (var brush = new SolidBrush(Theme.Card)) g.FillRectangle(brush, ClientRectangle);

        if (_items.Count == 0)
        {
            Perf.End(frameStart);
            return;
        }

        int rowHeight = Math.Max(1, RowHeight);
        int first = Math.Max(0, (int)(_offset / rowHeight));
        int y = (int)Math.Round(first * (double)rowHeight - _offset);

        for (int i = first; i < _items.Count && y < ClientSize.Height; i++, y += rowHeight)
        {
            var row = new Rectangle(0, y, ClientSize.Width, rowHeight);
            RowPainter?.Invoke(g, row, i, _items[i], i == SelectedIndex, i == HoverIndex);
        }

        if (MaxOffset <= 0)
        {
            Perf.End(frameStart);
            return;
        }

        int trackWidth = Metrics.P(12);
        int trackX = ClientSize.Width - trackWidth;
        using (var pen = new Pen(Theme.LineSoft))
        {
            g.DrawLine(pen, trackX + trackWidth / 2, 0, trackX + trackWidth / 2, ClientSize.Height);
        }

        var (thumbTop, thumbHeight) = Thumb();
        using var thumb = new SolidBrush(_thumbHover || _draggingScroll ? Theme.RedBright : Theme.Blue);
        g.FillRectangle(thumb, trackX + Metrics.P(4), thumbTop, Metrics.P(4), thumbHeight);
        Perf.End(frameStart);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _anim.Dispose();
        base.Dispose(disposing);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        ScrollByPixels((int)Math.Round(-e.Delta * RowHeight * 3 / 120.0));
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();

        if (e.Button == MouseButtons.Left && e.X >= ClientSize.Width - Metrics.P(12) && MaxOffset > 0)
        {
            var (thumbTop, thumbHeight) = Thumb();
            if (e.Y >= thumbTop && e.Y <= thumbTop + thumbHeight)
            {
                _draggingScroll = true;
                _dragStartY = e.Y;
                _dragStartOffset = _offset;
                Capture = true;
                return;
            }

            Page(e.Y < thumbTop ? -1 : 1);
            return;
        }

        _downIndex = IndexAt(e.Y);
        _downPoint = e.Location;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);

        if (_draggingScroll)
        {
            var (_, thumbHeight) = Thumb();
            int track = Math.Max(1, ClientSize.Height - thumbHeight);
            _offset = Math.Clamp(_dragStartOffset + (e.Y - _dragStartY) * (float)MaxOffset / track, 0, MaxOffset);
            _targetOffset = (int)Math.Round(_offset);
            Invalidate();
            return;
        }

        bool overThumb = e.X >= ClientSize.Width - Metrics.P(12) && MaxOffset > 0;
        if (overThumb != _thumbHover)
        {
            _thumbHover = overThumb;
            Invalidate();
        }

        int index = IndexAt(e.Y);
        if (index == HoverIndex) return;

        int old = HoverIndex;
        HoverIndex = index;
        InvalidateRow(old);
        InvalidateRow(index);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (HoverIndex < 0 && !_thumbHover) return;
        int old = HoverIndex;
        HoverIndex = -1;
        _thumbHover = false;
        InvalidateRow(old);
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);

        if (_draggingScroll)
        {
            _draggingScroll = false;
            Capture = false;
            Invalidate();
            return;
        }

        int index = IndexAt(e.Y);
        if (index < 0 || index >= _items.Count) return;

        if (e.Button == MouseButtons.Right)
        {
            WordRightClicked?.Invoke(_items[index]);
            return;
        }

        if (e.Button != MouseButtons.Left) return;
        if (index != _downIndex) return;
        if (Math.Abs(e.X - _downPoint.X) > Metrics.P(4) || Math.Abs(e.Y - _downPoint.Y) > Metrics.P(4)) return;

        SelectedIndex = index;
        Invalidate();
        SelectionChanged?.Invoke(this, EventArgs.Empty);
        WordClicked?.Invoke(_items[index]);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        switch (e.KeyCode)
        {
            case Keys.Down:
                MoveSelection(1);
                e.SuppressKeyPress = true;
                break;
            case Keys.Up:
                MoveSelection(-1);
                e.SuppressKeyPress = true;
                break;
            case Keys.PageDown:
                Page(1);
                e.SuppressKeyPress = true;
                break;
            case Keys.PageUp:
                Page(-1);
                e.SuppressKeyPress = true;
                break;
            case Keys.Home:
                GoHome();
                e.SuppressKeyPress = true;
                break;
            case Keys.End:
                GoEnd();
                e.SuppressKeyPress = true;
                break;
            case Keys.Enter:
                if (SelectedIndex >= 0 && SelectedIndex < _items.Count) WordClicked?.Invoke(_items[SelectedIndex]);
                e.SuppressKeyPress = true;
                break;
        }
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        Clamp();
    }

    private void InvalidateRow(int index)
    {
        if (index < 0 || index >= _items.Count) return;
        int y = (int)Math.Round(index * (double)RowHeight - _offset);
        if (y + RowHeight < 0 || y > ClientSize.Height) return;
        Invalidate(new Rectangle(0, y, ClientSize.Width, RowHeight));
    }
}

/// <summary>Светлая карточка со срезанными углами поверх тёмного корпуса.</summary>
internal class CardHost : Panel
{
    public CardHost()
    {
        DoubleBuffered = true;
        BackColor = Theme.Shell;
        Padding = new Padding(Metrics.P(10), Metrics.P(8), Metrics.P(10), Metrics.P(10));
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(Theme.Shell);

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = Theme.CardPath(rect, Metrics.P(10));
        using (var fill = new SolidBrush(Theme.Card))
        {
            g.FillPath(fill, path);
        }

        using (var pen = new Pen(Theme.Ink, 1.4f))
        {
            g.DrawPath(pen, path);
        }

        using (var accent = new Pen(Theme.Red, 2f))
        {
            g.DrawLine(accent, rect.Right - Metrics.P(42), rect.Top + 1, rect.Right - Metrics.P(3), rect.Top + 1);
            g.DrawLine(accent, rect.Right - Metrics.P(3), rect.Top + 1, rect.Right - Metrics.P(3), rect.Top + Metrics.P(9));
        }

        Ornaments.DrawBrackets(g, new Rectangle(Metrics.P(4), Metrics.P(4), Width - Metrics.P(8), Height - Metrics.P(8)),
            Color.FromArgb(150, Theme.Line), Metrics.P(12));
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
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
    }

    public void SetItems(IEnumerable<Item> items, int selected)
    {
        _items.Clear();
        _items.AddRange(items);
        SelectedIndex = Math.Clamp(selected, 0, Math.Max(0, _items.Count - 1));
        Invalidate();
    }

    public Item? Selected => SelectedIndex >= 0 && SelectedIndex < _items.Count ? _items[SelectedIndex] : null;

    private int RowHeight => Metrics.P(34);
    private int TopPad => Metrics.P(44);

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(Theme.Void);

        TextRenderer.DrawText(g, "Категории", Theme.Section, new Point(0, Metrics.P(6)),
            Theme.Ink, TextFormatFlags.NoPrefix);

        const TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;

        for (int i = 0; i < _items.Count; i++)
        {
            Item item = _items[i];
            int y = TopPad + i * RowHeight;
            var row = new Rectangle(0, y, Width, RowHeight);
            bool active = i == SelectedIndex;
            bool hover = i == _hover;

            if (active)
            {
                using var brush = new SolidBrush(Theme.Selection);
                g.FillRectangle(brush, row);
                using var accent = new SolidBrush(Theme.Signal);
                g.FillRectangle(accent, 0, y, Metrics.P(2), RowHeight);
            }
            else if (hover)
            {
                using var brush = new SolidBrush(Theme.Hover);
                g.FillRectangle(brush, row);
            }

            TextRenderer.DrawText(g, item.Label, active ? Theme.SmallBold : Theme.SmallFont,
                new Point(Metrics.P(12), y + Metrics.P(8)), active ? Theme.Ink : Theme.Ink2, flags);

            string count = item.Count.ToString();
            int countWidth = TextRenderer.MeasureText(g, count, Theme.Mono, Size.Empty, flags).Width;
            TextRenderer.DrawText(g, count, Theme.Mono,
                new Point(Width - Metrics.P(6) - countWidth, y + Metrics.P(8)),
                active ? Theme.Ink : Theme.Ink2, flags);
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