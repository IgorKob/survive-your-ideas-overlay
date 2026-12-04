using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SyiOverlay;

internal sealed class OverlayForm : Form
{
    private readonly List<WordEntry> _all;
    private readonly AppSettings _settings;
    private readonly string _settingsPath;
    private readonly bool _startInSettings;
    private readonly bool _startCompact;

    private readonly Image? _reiFace;
    private readonly Image? _reiBody;
    private readonly Image? _cardEva;
    private readonly Image? _cardSide;

    private readonly Panel _header;
    private readonly CategoryList _sidebar;
    private readonly CardHost _listCard;
    private readonly Panel _searchPanel;
    private readonly TextBox _search;
    private Label _searchHint = null!;
    private readonly BufferedListBox _list;
    private readonly Panel _listThumb;
    private readonly Panel _scrollTrack;
    private readonly Panel _footer;
    private readonly System.Windows.Forms.Timer _scrollTimer = new();
    private readonly ToolTip _thumbTip = new();
    private bool _sending;
    private IntPtr _mouseHook;
    private Native.LowLevelMouseProc? _mouseProc;
    private Label _emptyLabel = null!;

    private Panel _compactPanel = null!;
    private TextBox _compactSearch = null!;
    private BufferedListBox _compactList = null!;

    private Panel _settingsPanel = null!;
    private CheckRow _setPreOpenChat = null!;
    private CheckRow _setTopMost = null!;
    private CheckRow _setHotkeys = null!;
    private Stepper _setDelay = null!;
    private TextBox _setTestBox = null!;
    private Label _setStatus = null!;
    private Label _settingsBack = null!;

    private string _statusText = string.Empty;
    private bool _statusError;

    private string? _category;
    private bool _favoritesOnly;
    private bool _compact;
    private Rectangle _normalBounds;
    private IntPtr _lastTarget;
    private string _lastTargetName = string.Empty;
    private int _hoverIndex = -1;
    private int _headerHover = -1;
    private int _footerHover = -1;

    private readonly System.Windows.Forms.Timer _targetTimer = new();
    private readonly System.Windows.Forms.Timer _statusTimer = new();
    private readonly System.Windows.Forms.Timer _topTimer = new();

    private const int HotkeyToggle = 1;
    private const int HotkeyCompact = 2;
    private const int HotkeyFavoriteBase = 10;

    protected override bool ShowWithoutActivation => true;

    public OverlayForm(List<WordEntry> all, AppSettings settings, string settingsPath, bool startInSettings = false, bool startCompact = false)
    {
        _all = all;
        _settings = settings;
        _settingsPath = settingsPath;
        _startInSettings = startInSettings;
        _startCompact = startCompact;
        _reiFace = LoadArt("rei_face_white.png");
        _reiBody = LoadArt("rei_body_ink.png");
        _cardEva = LoadArt("card_eva.png");
        _cardSide = LoadArt("card_side.png");

        Text = "SYI Overlay — словарь Survive Your Ideas";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Size = new Size(Metrics.P(560), Metrics.P(800));
        MinimumSize = new Size(Metrics.P(520), Metrics.P(680));
        BackColor = Theme.Shell;
        ForeColor = Theme.White;
        KeyPreview = true;
        DoubleBuffered = true;
        Font = Theme.UiFont;
        AutoScaleMode = AutoScaleMode.None;

        Rectangle work = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1080);
        int startX = settings.WindowX >= 0 ? settings.WindowX : work.Right - Width - Metrics.P(26);
        int startY = settings.WindowY >= 0 ? settings.WindowY : work.Top + Metrics.P(28);
        startX = Math.Clamp(startX, work.Left, Math.Max(work.Left, work.Right - Width));
        startY = Math.Clamp(startY, work.Top, Math.Max(work.Top, work.Bottom - Height));
        Location = new Point(startX, startY);

        var root = new BufferedTableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 3,
            BackColor = Theme.Shell,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Metrics.P(186)));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, Metrics.P(250)));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, Metrics.P(44)));

        _header = new BufferedPanel { Dock = DockStyle.Fill, BackColor = Theme.Shell };
        _header.Paint += Header_Paint;
        _header.MouseDown += Header_MouseDown;
        _header.MouseMove += Header_MouseMove;
        _header.MouseLeave += (_, _) => ClearHover(ref _headerHover, _header);
        root.Controls.Add(_header, 0, 0);
        root.SetColumnSpan(_header, 2);

        var sideHost = new BufferedPanel { Dock = DockStyle.Fill, BackColor = Theme.Shell, Padding = new Padding(Metrics.P(14), Metrics.P(6), Metrics.P(6), Metrics.P(10)) };
        _sidebar = new CategoryList { Dock = DockStyle.Fill };
        _sidebar.SelectionChanged += (_, _) => OnCategoryChanged();
        sideHost.Controls.Add(_sidebar);
        root.Controls.Add(sideHost, 0, 1);

        var listHost = new BufferedPanel { Dock = DockStyle.Fill, BackColor = Theme.Shell, Padding = new Padding(Metrics.P(6), Metrics.P(6), Metrics.P(14), Metrics.P(10)) };
        _listCard = new CardHost { Dock = DockStyle.Fill };
        listHost.Controls.Add(_listCard);
        root.Controls.Add(listHost, 1, 1);

        var inner = new BufferedTableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Theme.Card,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        inner.RowStyles.Add(new RowStyle(SizeType.Absolute, Metrics.P(58)));
        inner.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _searchPanel = new BufferedPanel { Dock = DockStyle.Fill, BackColor = Theme.Card };
        _searchPanel.Paint += Search_Paint;
        _searchPanel.Resize += (_, _) => LayoutSearch();

        _search = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Card,
            ForeColor = Theme.Ink,
            Font = new Font("Segoe UI", 10.5f),
            TabStop = false
        };
        _search.TextChanged += (_, _) =>
        {
            UpdateSearchHint();
            RebuildList();
        };
        _search.KeyDown += Search_KeyDown;
        _search.GotFocus += (_, _) => UpdateSearchHint();
        _search.LostFocus += (_, _) => UpdateSearchHint();
        _searchPanel.Controls.Add(_search);

        _searchHint = new Label
        {
            Text = "слово или описание…",
            AutoSize = false,
            BackColor = Theme.Card,
            ForeColor = Theme.Faint,
            Font = new Font("Segoe UI", 10.5f),
            TextAlign = ContentAlignment.MiddleLeft,
            Cursor = Cursors.IBeam
        };
        _searchHint.MouseDown += (_, _) => _search.Focus();
        _searchPanel.Controls.Add(_searchHint);
        _searchHint.BringToFront();

        inner.Controls.Add(_searchPanel, 0, 0);

        _list = new BufferedListBox
        {
            Dock = DockStyle.Fill,
            DrawMode = DrawMode.OwnerDrawFixed,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Card,
            ForeColor = Theme.Ink,
            IntegralHeight = false,
            Font = Theme.UiFont,
            ItemHeight = RowHeightPx()
        };
        _list.DrawItem += List_DrawItem;
        _list.MouseMove += List_MouseMove;
        _list.MouseLeave += (_, _) => { _hoverIndex = -1; _list.Invalidate(); };
        _list.MouseDown += List_MouseDown;
        _list.MouseUp += List_MouseUp;
        _list.KeyDown += List_KeyDown;
        _list.BeforeActivation += (_, _) => RefreshTargetFromForeground();
        inner.Controls.Add(_list, 0, 1);

        _scrollTrack = new Panel
        {
            Width = Metrics.P(12),
            Height = Metrics.P(30),
            Visible = false,
            BackColor = Theme.Card,
            Cursor = Cursors.Hand
        };
        _scrollTrack.Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.LineSoft);
            e.Graphics.DrawLine(pen, _scrollTrack.Width / 2, 0, _scrollTrack.Width / 2, _scrollTrack.Height);
        };
        _scrollTrack.MouseDown += ScrollTrack_MouseDown;
        _list.Controls.Add(_scrollTrack);

        _listThumb = new Panel
        {
            Width = Metrics.P(7),
            Height = Metrics.P(30),
            Visible = false,
            BackColor = Theme.Card,
            Cursor = Cursors.SizeNS
        };
        _listThumb.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var brush = new SolidBrush(_thumbHover ? Theme.RedBright : Theme.Blue);
            using var path = new GraphicsPath();
            int radius = Metrics.P(2);
            Rectangle r = new(0, 0, _listThumb.Width - 1, _listThumb.Height - 1);
            path.AddArc(r.Left, r.Top, radius * 2, radius * 2, 180, 90);
            path.AddArc(r.Right - radius * 2, r.Top, radius * 2, radius * 2, 270, 90);
            path.AddArc(r.Right - radius * 2, r.Bottom - radius * 2, radius * 2, radius * 2, 0, 90);
            path.AddArc(r.Left, r.Bottom - radius * 2, radius * 2, radius * 2, 90, 90);
            path.CloseFigure();
            e.Graphics.FillPath(brush, path);
        };
        _listThumb.MouseEnter += (_, _) => { _thumbHover = true; _listThumb.Invalidate(); };
        _listThumb.MouseLeave += (_, _) => { _thumbHover = false; _listThumb.Invalidate(); };
        _thumbTip.SetToolTip(_listThumb, "Потяните, чтобы прокрутить список");
        _listThumb.MouseDown += ListThumb_MouseDown;
        _listThumb.MouseMove += ListThumb_MouseMove;
        _listThumb.MouseUp += ListThumb_MouseUp;
        _list.Controls.Add(_listThumb);
        _listThumb.BringToFront();
        _list.HandleCreated += (_, _) =>
        {
            Native.ShowScrollBar(_list.Handle, 3, false);
            UpdateScrollThumb();
        };
        _list.Resize += (_, _) =>
        {
            if (_list.IsHandleCreated) Native.ShowScrollBar(_list.Handle, 3, false);
            UpdateScrollThumb();
        };
        _list.MouseWheel += (_, _) => BeginInvoke(new Action(() => UpdateScrollThumb()));
        _list.KeyUp += (_, _) => UpdateScrollThumb();
        _list.MouseUp += (_, _) => BeginInvoke(new Action(() => UpdateScrollThumb()));

        _scrollTimer.Interval = 250;
        _scrollTimer.Tick += (_, _) => UpdateScrollThumb();
        _scrollTimer.Start();

        inner.Resize += (_, _) =>
        {
            int searchHeight = Metrics.P(58);
            int raw = Math.Max(0, inner.ClientSize.Height - searchHeight);
            int pad = raw % Math.Max(1, _list.ItemHeight);
            var desired = new Padding(0, 0, 0, pad);
            if (inner.Padding == desired) return;
            inner.Padding = desired;
            if (_list.IsHandleCreated) Native.ShowScrollBar(_list.Handle, 3, false);
            UpdateScrollThumb();
        };

        _listCard.Controls.Add(inner);

        _emptyLabel = new Label
        {
            Text = "ничего не найдено\r\nизмените запрос или категорию",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = Theme.Card,
            ForeColor = Theme.Muted,
            Font = Theme.DescFont,
            Visible = false
        };
        inner.Controls.Add(_emptyLabel, 0, 1);
        _emptyLabel.BringToFront();

        _footer = new BufferedPanel { Dock = DockStyle.Fill, BackColor = Theme.Shell };
        _footer.Paint += Footer_Paint;
        _footer.MouseUp += Footer_MouseUp;
        _footer.MouseMove += Footer_MouseMove;
        _footer.MouseLeave += (_, _) => ClearHover(ref _footerHover, _footer);
        _footer.Cursor = Cursors.Hand;
        root.Controls.Add(_footer, 0, 2);
        root.SetColumnSpan(_footer, 2);

        Controls.Add(root);

        BuildCompactPanel();
        BuildSettingsPanel();

        _targetTimer.Interval = 150;
        _targetTimer.Tick += (_, _) => TrackTarget();
        _targetTimer.Start();

        _statusTimer.Interval = 2800;
        _statusTimer.Tick += (_, _) =>
        {
            _statusTimer.Stop();
            ShowIdleStatus();
        };

        _topTimer.Interval = 4000;
        _topTimer.Tick += (_, _) => ForceTopMost();
        _topTimer.Start();

        BuildCategories();
        ShowIdleStatus();
        RebuildList();
    }

    private void ClearHover(ref int field, Control control)
    {
        if (field == -1) return;
        field = -1;
        control.Invalidate();
    }

    // ================= геометрия =================

    private static int RowHeightPx()
    {
        int word = (int)Math.Ceiling(Theme.WordFont.GetHeight());
        int desc = (int)Math.Ceiling(Theme.DescFont.GetHeight());
        return Math.Max(Metrics.P(46), word + desc + Metrics.P(20));
    }

    private Rectangle CompactButtonRect => new(Width - Metrics.P(78), Metrics.P(8), Metrics.P(20), Metrics.P(20));
    private Rectangle MinButtonRect => new(Width - Metrics.P(54), Metrics.P(8), Metrics.P(20), Metrics.P(20));
    private Rectangle CloseButtonRect => new(Width - Metrics.P(30), Metrics.P(8), Metrics.P(20), Metrics.P(20));

    private Rectangle EnterRect => new(Metrics.P(16), Metrics.P(8), Metrics.P(100), Metrics.P(22));
    private Rectangle SlashRect => new(Metrics.P(126), Metrics.P(8), Metrics.P(22), Metrics.P(24));
    private Rectangle GearRect => new(Metrics.P(156), Metrics.P(8), Metrics.P(22), Metrics.P(24));

    // ================= шапка =================

    private void Header_Paint(object? sender, PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        using (var bg = new LinearGradientBrush(_header.ClientRectangle, Theme.Shell, Theme.Shell2, LinearGradientMode.Vertical))
        {
            g.FillRectangle(bg, ClientRectangle);
        }

        DrawPortrait(g);


        if (_header.Width >= Metrics.P(548))
        {
            DrawPhotoCard(g, _cardEva, new Rectangle(_header.Width - Metrics.P(286), Metrics.P(28), Metrics.P(94), Metrics.P(106)), -7f);
            DrawPhotoCard(g, _cardSide, new Rectangle(_header.Width - Metrics.P(268), Metrics.P(148), Metrics.P(116), Metrics.P(74)), 6f);
        }
        DrawEmblem(g);

        Theme.DrawSpaced(g, "GOD'S IN HIS", Theme.Tiny, Theme.White, Metrics.P(18), Metrics.P(72), 0.3f);
        Theme.DrawSpaced(g, "HEAVEN, ALL'S", Theme.Tiny, Theme.ShellMuted, Metrics.P(18), Metrics.P(80), 0.3f);
        Theme.DrawSpaced(g, "RIGHT WITH", Theme.Tiny, Theme.ShellMuted, Metrics.P(18), Metrics.P(88), 0.3f);
        Theme.DrawSpaced(g, "THE WORLD.", Theme.Tiny, Theme.White, Metrics.P(18), Metrics.P(96), 0.3f);

        Theme.DrawSpaced(g, "EVANGELION", Theme.SmallBold, Theme.RedBright, Metrics.P(80), Metrics.P(18), 2.2f);
        int brand = Theme.MeasureSpaced(g, "EVANGELION", Theme.SmallBold, 2.2f);
        Theme.DrawSpaced(g, "WORD INDEX", Theme.SmallFont, Theme.White, Metrics.P(80) + brand + Metrics.P(8), Metrics.P(19), 1.6f);

        TextRenderer.DrawText(g, "SURVIVE", Theme.Display, new Point(Metrics.P(77), Metrics.P(32)),
            Theme.White, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g, "YOUR IDEAS", Theme.Display, new Point(Metrics.P(77), Metrics.P(66)),
            Theme.White, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

        TextRenderer.DrawText(g, "生き残る、あなたのアイデア", Theme.Japan,
            new Point(Metrics.P(80), Metrics.P(112)), Theme.ShellMuted, TextFormatFlags.NoPrefix);

        Theme.DrawSpaced(g, $"СЛОВАРЬ · {_all.Count} СЛОВ", Theme.SmallFont, Theme.White,
            Metrics.P(80), Metrics.P(130), 1.4f);

        Ornaments.DrawIcon(g, IconKind.Eye, new Rectangle(Metrics.P(80), Metrics.P(152), Metrics.P(11), Metrics.P(11)), Theme.White);
        Theme.DrawSpaced(g, "F8 — СКРЫТЬ · F9 — ПОИСК", Theme.SmallFont, Theme.ShellMuted,
            Metrics.P(98), Metrics.P(151), 1.1f);

        Ornaments.DrawIcon(g, IconKind.Star, new Rectangle(Metrics.P(80), Metrics.P(168), Metrics.P(11), Metrics.P(11)), Theme.White);
        Theme.DrawSpaced(g, "F1–F4 — ИЗБРАННОЕ", Theme.SmallFont, Theme.ShellMuted,
            Metrics.P(98), Metrics.P(167), 1.1f);

        var stamp = new Rectangle(Metrics.P(80), Metrics.P(192), Metrics.P(26), Metrics.P(17));
        using (var pen = new Pen(Theme.RedBright, 1.2f))
        {
            g.DrawRectangle(pen, stamp);
        }

        TextRenderer.DrawText(g, "00", Theme.Mono, stamp, Theme.RedBright,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        Theme.DrawSpaced(g, "REF. 00—549 · ISSUE A", Theme.SmallFont, Theme.White,
            Metrics.P(114), Metrics.P(195), 1.2f);

        DrawWindowButton(g, CompactButtonRect, "▭", _headerHover == 2);
        DrawWindowButton(g, MinButtonRect, "—", _headerHover == 1);
        DrawWindowButton(g, CloseButtonRect, "✕", _headerHover == 0);

        Ornaments.DrawRotatedSpaced(g, "EVANGELION: 00", Theme.SmallFont, Color.FromArgb(150, Theme.ShellMuted),
            Metrics.P(548), Metrics.P(244), -90f, 2.2f);
    }

    private static void DrawEmblem(Graphics g)
    {
        var state = g.Save();
        g.TranslateTransform(Metrics.P(16), Metrics.P(10));

        using var leaf = new GraphicsPath();
        leaf.StartFigure();
        leaf.AddBezier(Metrics.P(6), Metrics.P(64), Metrics.P(10), Metrics.P(32), Metrics.P(28), Metrics.P(12), Metrics.P(50), Metrics.P(4));
        leaf.AddBezier(Metrics.P(50), Metrics.P(4), Metrics.P(56), Metrics.P(28), Metrics.P(40), Metrics.P(50), Metrics.P(18), Metrics.P(62));
        leaf.CloseFigure();

        using (var fill = new SolidBrush(Theme.Red))
        {
            g.FillPath(fill, leaf);
        }

        using (var cut = new SolidBrush(Theme.Shell))
        {
            g.FillPolygon(cut, new[]
            {
                new Point(Metrics.P(24), Metrics.P(38)),
                new Point(Metrics.P(44), Metrics.P(28)),
                new Point(Metrics.P(38), Metrics.P(40)),
                new Point(Metrics.P(30), Metrics.P(48))
            });
        }

        TextRenderer.DrawText(g, "NERV", Theme.SmallBold,
            new Rectangle(0, Metrics.P(48), Metrics.P(56), Metrics.P(12)), Theme.White,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);

        g.Restore(state);
    }

    private void DrawPortrait(Graphics g)
    {
        if (_reiFace == null) return;

        int height = Metrics.P(232);
        int width = (int)(height * (_reiFace.Width / (float)_reiFace.Height));
        var rect = new Rectangle(_header.Width - width + Metrics.P(14), Metrics.P(16), width, height);
        g.DrawImage(_reiFace, rect);
    }
    private void DrawPhotoCard(Graphics g, Image? image, Rectangle rect, float angle)
    {
        if (image == null) return;

        var center = new Point(rect.Left + rect.Width / 2, rect.Top + rect.Height / 2);
        var state = g.Save();
        g.TranslateTransform(center.X, center.Y);
        g.RotateTransform(angle);
        var local = new Rectangle(-rect.Width / 2, -rect.Height / 2, rect.Width, rect.Height);

        using (var shadow = new SolidBrush(Color.FromArgb(80, 0, 0, 0)))
        {
            g.FillRectangle(shadow, new Rectangle(local.X + Metrics.P(3), local.Y + Metrics.P(3), local.Width, local.Height));
        }

        g.DrawImage(image, local);

        using (var frame = new Pen(Theme.White, 1.2f))
        {
            g.DrawRectangle(frame, local);
        }

        using (var red = new Pen(Theme.RedBright, 2f))
        {
            g.DrawLine(red, local.Left, local.Bottom - Metrics.P(3), local.Left + Metrics.P(16), local.Bottom - Metrics.P(3));
        }

        g.Restore(state);
    }

    private void DrawWindowButton(Graphics g, Rectangle rect, string glyph, bool hover)
    {
        using (var fill = new SolidBrush(hover ? Theme.White : Color.FromArgb(230, Theme.White)))
        {
            g.FillRectangle(fill, rect);
        }

        using (var pen = new Pen(Theme.Red))
        {
            g.DrawRectangle(pen, rect);
        }

        TextRenderer.DrawText(g, glyph, Theme.SmallFont, rect, Theme.Ink,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }

    private void Header_MouseMove(object? sender, MouseEventArgs e)
    {
        int hover = CloseButtonRect.Contains(e.Location) ? 0
            : MinButtonRect.Contains(e.Location) ? 1
            : CompactButtonRect.Contains(e.Location) ? 2
            : -1;

        if (hover == _headerHover) return;
        _headerHover = hover;
        _header.Invalidate();
    }

    private void Header_MouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;

        if (CloseButtonRect.Contains(e.Location))
        {
            Close();
            return;
        }

        if (MinButtonRect.Contains(e.Location))
        {
            WindowState = FormWindowState.Minimized;
            return;
        }

        if (CompactButtonRect.Contains(e.Location))
        {
            SetCompactMode(true);
            return;
        }

        Native.ReleaseCapture();
        Native.SendMessage(Handle, Native.WM_NCLBUTTONDOWN, (IntPtr)Native.HTCAPTION, IntPtr.Zero);
    }

    // ================= поиск =================

    private void Search_Paint(object? sender, PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(Theme.Card);

        Ornaments.DrawIcon(g, IconKind.Search,
            new Rectangle(Metrics.P(4), Metrics.P(18), Metrics.P(16), Metrics.P(16)), Theme.Red, 1.4f);
        TextRenderer.DrawText(g, "ПОИСК", Theme.SmallBold, new Point(Metrics.P(26), Metrics.P(20)), Theme.Red,
            TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);

        int y = _searchPanel.Height - Metrics.P(8);
        using var pen = new Pen(Theme.Line);
        g.DrawLine(pen, 0, y, _searchPanel.Width, y);

        using var red = new SolidBrush(Theme.Red);
        g.FillRectangle(red, 0, y - Metrics.P(1), Metrics.P(10), Metrics.P(2));

        using var tick = new Pen(Theme.LineSoft);
        for (int x = Metrics.P(110); x < _searchPanel.Width; x += Metrics.P(22))
        {
            g.DrawLine(tick, x, y - Metrics.P(3), x, y);
        }
    }

    private void LayoutSearch()
    {
        _search.Left = Metrics.P(110);
        _search.Top = Metrics.P(14);
        _search.Width = Math.Max(Metrics.P(60), _searchPanel.Width - _search.Left - Metrics.P(8));
        _search.Height = Metrics.P(26);
        _searchHint.Bounds = _search.Bounds;
    }

    private void Search_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter)
        {
            e.SuppressKeyPress = true;
            if (_list.Items.Count > 0 && _list.Items[0] is WordEntry first) _ = SendWordAsync(first);
        }
        else if (e.KeyCode == Keys.Down && _list.Items.Count > 0)
        {
            e.SuppressKeyPress = true;
            _list.SelectedIndex = Math.Min(_list.Items.Count - 1, _list.SelectedIndex + 1);
        }
        else if (e.KeyCode == Keys.Up && _list.Items.Count > 0)
        {
            e.SuppressKeyPress = true;
            _list.SelectedIndex = Math.Max(0, _list.SelectedIndex - 1);
        }
    }

    private void UpdateSearchHint()
    {
        if (_searchHint == null) return;
        _searchHint.Visible = _search.Text.Length == 0 && !_search.Focused;
    }

    // ================= подвал =================

    private void Footer_Paint(object? sender, PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        using (var bg = new LinearGradientBrush(_footer.ClientRectangle, Theme.Shell2, Theme.Shell, LinearGradientMode.Vertical))
        {
            g.FillRectangle(bg, ClientRectangle);
        }

        using (var line = new Pen(Theme.ShellLine))
        {
            g.DrawLine(line, 0, 0, _footer.Width, 0);
        }

        var enter = new[]
        {
            new Point(Metrics.P(16), Metrics.P(8)),
            new Point(Metrics.P(106), Metrics.P(8)),
            new Point(Metrics.P(116), Metrics.P(18)),
            new Point(Metrics.P(106), Metrics.P(28)),
            new Point(Metrics.P(16), Metrics.P(28))
        };

        using (var fill = new SolidBrush(_footerHover == 0 ? Theme.RedBright : Theme.Red))
        {
            g.FillPolygon(fill, enter);
        }

        TextRenderer.DrawText(g, "ENTER", Theme.SmallBold,
            new Rectangle(Metrics.P(26), Metrics.P(8), Metrics.P(58), Metrics.P(20)), Theme.White,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

        using (var chevron = new Pen(Theme.White, 1.3f))
        {
            g.DrawLines(chevron, new[]
            {
                new Point(Metrics.P(88), Metrics.P(13)),
                new Point(Metrics.P(94), Metrics.P(18)),
                new Point(Metrics.P(88), Metrics.P(23))
            });
        }

        Ornaments.DrawIcon(g, IconKind.Slash,
            new Rectangle(Metrics.P(128), Metrics.P(11), Metrics.P(16), Metrics.P(16)),
            _footerHover == 1 ? Theme.RedBright : Theme.ShellMuted, 1.4f);

        Ornaments.DrawIcon(g, IconKind.Gear,
            new Rectangle(Metrics.P(158), Metrics.P(10), Metrics.P(16), Metrics.P(16)),
            _footerHover == 2 ? Theme.RedBright : Theme.ShellMuted, 1.3f);

        int centerX = _footer.Width / 2;
        TextRenderer.DrawText(g, "また、会えるよ", Theme.Japan,
            new Point(centerX - Metrics.P(62), Metrics.P(8)), Theme.White, TextFormatFlags.NoPrefix);
        Theme.DrawSpaced(g, "SEE YOU AGAIN", Theme.SmallFont, Theme.ShellMuted,
            centerX - Metrics.P(44), Metrics.P(24), 1.2f);

        string status = string.IsNullOrEmpty(_statusText) ? "ЦЕЛЬ — НЕ НАЙДЕНА" : _statusText;
        int statusWidth = Theme.MeasureSpaced(g, status, Theme.SmallFont, 1f);
        Theme.DrawSpaced(g, status, Theme.SmallFont, _statusError ? Theme.RedBright : Theme.White,
            _footer.Width - Metrics.P(16) - statusWidth, Metrics.P(9), 1f);

        string count = _itemCount == _all.Count ? _all.Count.ToString() : $"{_itemCount}/{_all.Count}";
        int countWidth = TextRenderer.MeasureText(g, count, Theme.Mono).Width;
        TextRenderer.DrawText(g, count, Theme.Mono,
            new Point(_footer.Width - Metrics.P(16) - countWidth, Metrics.P(24)), Theme.ShellMuted,
            TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);

        DrawCaution(g, new Point(0, _footer.Height - 10));
    }

    private static void DrawCaution(Graphics g, Point origin)
    {
        using var red = new SolidBrush(Theme.Red);
        for (int i = 0; i < 5; i++)
        {
            g.FillPolygon(red, new[]
            {
                new Point(origin.X + i * Metrics.P(7), origin.Y + Metrics.P(8)),
                new Point(origin.X + i * Metrics.P(7) + Metrics.P(4), origin.Y + Metrics.P(8)),
                new Point(origin.X + i * Metrics.P(7) + Metrics.P(8), origin.Y),
                new Point(origin.X + i * Metrics.P(7) + Metrics.P(4), origin.Y)
            });
        }
    }

    private void Footer_MouseMove(object? sender, MouseEventArgs e)
    {
        int hover = EnterRect.Contains(e.Location) ? 0
            : SlashRect.Contains(e.Location) ? 1
            : GearRect.Contains(e.Location) ? 2
            : -1;

        if (hover == _footerHover) return;
        _footerHover = hover;
        _footer.Invalidate();
    }

    private void Footer_MouseUp(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;

        if (EnterRect.Contains(e.Location))
        {
            _settings.SendEnter = !_settings.SendEnter;
            SaveSettings();
            _footer.Invalidate();
        }
        else if (SlashRect.Contains(e.Location))
        {
            _settings.PrefixSlash = !_settings.PrefixSlash;
            SaveSettings();
            _footer.Invalidate();
        }
        else if (GearRect.Contains(e.Location))
        {
            ShowSettings(true);
        }
    }

    // ================= категории =================

    private void BuildCategories()
    {
        var items = new List<CategoryList.Item>
        {
            new() { Label = "ВСЕ", Count = _all.Count, Icon = IconKind.Grid },
            new() { Label = "★", Favorites = true, Count = _settings.Favorites.Count, Icon = IconKind.Star }
        };

        foreach (string category in _all.Select(w => w.Category).Distinct())
        {
            items.Add(new CategoryList.Item
            {
                Label = category.ToUpperInvariant(),
                Key = category,
                Icon = IconFor(category),
                Count = _all.Count(w => w.Category == category)
            });
        }

        int selected = _favoritesOnly
            ? 1
            : _category == null
                ? 0
                : Math.Max(0, items.FindIndex(i => i.Key == _category));

        _sidebar.SetItems(items, selected);
    }

    private static IconKind IconFor(string category) => category switch
    {
        "ОРУЖИЕ" => IconKind.Crosshair,
        "МОНСТРЫ" => IconKind.Skull,
        "ЖИВОТНЫЕ" => IconKind.Paw,
        "ПРИРОДА" => IconKind.Leaf,
        "ПОГОДА" => IconKind.Cloud,
        "КАТАСТРОФЫ" => IconKind.Warning,
        "МЕСТА" => IconKind.Building,
        "ЕДА" => IconKind.Fork,
        "ПРЕДМЕТЫ" => IconKind.Box,
        "МЕМЫ" => IconKind.Smile,
        "МЕТА-СЛОВА" => IconKind.Slash,
        _ => IconKind.Diamond
    };

    private void OnCategoryChanged()
    {
        CategoryList.Item? item = _sidebar.Selected;
        if (item == null) return;

        _favoritesOnly = item.Favorites;
        _category = item.Key;
        RebuildList();
    }

    // ================= список =================

    private void RebuildList()
    {
        IEnumerable<WordEntry> query = _all;

        if (_favoritesOnly)
        {
            query = query.Where(w => _settings.IsFavorite(w.Word));
        }
        else if (_category != null)
        {
            query = query.Where(w => w.Category == _category);
        }

        string search = _search.Text.Trim();
        if (search.Length > 0)
        {
            query = query.Where(w =>
                w.Word.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                w.Description.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        List<WordEntry> items = query.ToList();

        _list.BeginUpdate();
        try
        {
            _list.Items.Clear();
            foreach (WordEntry entry in items) _list.Items.Add(entry);
        }
        finally
        {
            _list.EndUpdate();
        }

        _hoverIndex = -1;
        _itemCount = items.Count;
        if (_emptyLabel != null) _emptyLabel.Visible = items.Count == 0;
        _list.Invalidate();
        _footer.Invalidate();
        if (_list.IsHandleCreated) Native.ShowScrollBar(_list.Handle, 3, false);
        UpdateScrollThumb();
    }

    private int _itemCount;

    private void List_DrawItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _list.Items.Count) return;
        if (_list.Items[e.Index] is not WordEntry entry) return;

        bool selected = (e.State & DrawItemState.Selected) != 0;
        DrawRow(e.Graphics, e.Bounds, e.Index, entry, selected, e.Index == _hoverIndex, true);
    }

    private void CompactList_DrawItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _compactList.Items.Count) return;
        if (_compactList.Items[e.Index] is not WordEntry entry) return;

        bool selected = (e.State & DrawItemState.Selected) != 0;
        Graphics g = e.Graphics;
        Rectangle bounds = e.Bounds;

        using (var brush = new SolidBrush(selected ? Theme.Selection : Theme.Card))
        {
            g.FillRectangle(brush, bounds);
        }

        if (selected)
        {
            using var accent = new SolidBrush(Theme.Red);
            g.FillRectangle(accent, bounds.Left, bounds.Top, Metrics.P(3), bounds.Height);
        }

        TextRenderer.DrawText(g, entry.Word, Theme.WordFont,
            new Rectangle(bounds.Left + Metrics.P(12), bounds.Top + Metrics.P(4), bounds.Width - Metrics.P(70), Metrics.P(22)),
            Theme.Ink, TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        TextRenderer.DrawText(g, entry.Description, Theme.DescFont,
            new Rectangle(bounds.Left + Metrics.P(12), bounds.Top + Metrics.P(25), bounds.Width - Metrics.P(24), Metrics.P(17)),
            Theme.Muted, TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

        string category = entry.Category.ToUpperInvariant();
        int categoryWidth = TextRenderer.MeasureText(g, category, Theme.Tiny).Width;
        TextRenderer.DrawText(g, category, Theme.Tiny,
            new Point(bounds.Right - Metrics.P(12) - categoryWidth, bounds.Top + Metrics.P(6)), Theme.Faint,
            TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
    }

    private void DrawRow(Graphics g, Rectangle bounds, int index, WordEntry entry, bool selected, bool hover, bool withNumber)
    {
        Color back = selected ? Theme.Selection : (hover ? Theme.Hover : Theme.Card);
        using (var brush = new SolidBrush(back))
        {
            g.FillRectangle(brush, bounds);
        }

        if (selected)
        {
            using var accent = new SolidBrush(Theme.Red);
            g.FillRectangle(accent, bounds.Left, bounds.Top, Metrics.P(3), bounds.Height);
        }

        int left = bounds.Left + (withNumber ? Metrics.P(46) : Metrics.P(12));
        int right = bounds.Right - Metrics.P(12);
        int top = bounds.Top + Metrics.P(7);
        int wordHeight = (int)Math.Ceiling(Theme.WordFont.GetHeight());
        int descHeight = (int)Math.Ceiling(Theme.DescFont.GetHeight());

        Ornaments.DrawDottedRule(g, left, right, bounds.Bottom - 1, Theme.LineSoft, 2, 3);

        if (withNumber)
        {
            TextRenderer.DrawText(g, (index + 1).ToString("000"), Theme.Mono,
                new Point(bounds.Left + Metrics.P(12), top + Metrics.P(1)),
                selected ? Theme.Red : Theme.Faint, TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }

        bool isFavorite = _settings.IsFavorite(entry.Word);
        int favoriteIndex = isFavorite && _settings.FavoriteHotkeys ? _settings.Favorites.IndexOf(entry.Word) : -1;
        bool hasBadge = favoriteIndex >= 0 && favoriteIndex < 4;

        int reserve = Metrics.P(2);
        if (isFavorite) reserve += Metrics.P(18);
        if (hasBadge) reserve += Metrics.P(30);

        var wordRect = new Rectangle(left, top, Math.Max(Metrics.P(10), right - left - reserve), wordHeight);
        var descRect = new Rectangle(left, top + wordHeight, Math.Max(Metrics.P(10), right - left - Metrics.P(2)), descHeight);

        TextRenderer.DrawText(g, entry.Word, Theme.WordFont, wordRect,
            entry.IsMeta ? Theme.Blue : Theme.Ink,
            TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

        TextRenderer.DrawText(g, entry.Description, Theme.DescFont, descRect, Theme.Muted,
            TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

        int x = right;
        if (isFavorite)
        {
            x -= Metrics.P(18);
            TextRenderer.DrawText(g, "★", Theme.StarFont,
                new Rectangle(x, top, Metrics.P(16), wordHeight), Theme.Red, TextFormatFlags.Left);
        }

        if (!hasBadge) return;

        x -= Metrics.P(30);
        var badgeRect = new Rectangle(x, top + Metrics.P(1), Metrics.P(24), Metrics.P(15));
        using (var pen = new Pen(Theme.Red))
        {
            g.DrawRectangle(pen, badgeRect);
        }

        TextRenderer.DrawText(g, "F" + (favoriteIndex + 1), Theme.Mono, badgeRect, Theme.Red,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }

    private bool _thumbHover;
    private bool _thumbDragging;

    private void ScrollTrack_MouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;

        int visible = Math.Max(1, _list.ClientSize.Height / Math.Max(1, _list.ItemHeight));
        int maxTop = Math.Max(0, _list.Items.Count - visible);
        bool pageDown = e.Y >= _listThumb.Top + _listThumb.Height / 2;
        _list.TopIndex = Math.Clamp(_list.TopIndex + (pageDown ? visible : -visible), 0, maxTop);
        UpdateScrollThumb(true);
    }
    private int _thumbDragY;
    private int _thumbDragTop;
    private int _thumbTrack = 1;

    private void ListThumb_MouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;

        _thumbDragging = true;
        _thumbDragY = Cursor.Position.Y;
        _thumbDragTop = _list.TopIndex;
        _thumbTrack = Math.Max(1, _list.ClientSize.Height - _listThumb.Height);
        _listThumb.Capture = true;
    }

    private void ListThumb_MouseMove(object? sender, MouseEventArgs e)
    {
        if (!_thumbDragging) return;

        int dy = Cursor.Position.Y - _thumbDragY;
        int count = _list.Items.Count;
        int visible = Math.Max(1, _list.ClientSize.Height / Math.Max(1, _list.ItemHeight));
        int maxTop = Math.Max(0, count - visible);
        int target = _thumbDragTop + (int)Math.Round(dy * (double)maxTop / Math.Max(1, _thumbTrack));
        _list.TopIndex = Math.Clamp(target, 0, maxTop);
        UpdateScrollThumb(true);
    }

    private void ListThumb_MouseUp(object? sender, MouseEventArgs e)
    {
        _thumbDragging = false;
        _listThumb.Capture = false;
        UpdateScrollThumb(true);
    }

    private void UpdateScrollThumb(bool force = false)
    {
        if (_listThumb == null || !_list.IsHandleCreated) return;
        if (_thumbDragging && !force) return;

        int count = _list.Items.Count;
        int itemHeight = Math.Max(1, _list.ItemHeight);
        int height = _list.ClientSize.Height;
        int visible = Math.Max(1, height / itemHeight);
        bool needed = count > visible;

        if (_listThumb.Visible != needed) _listThumb.Visible = needed;
        if (_scrollTrack.Visible != needed) _scrollTrack.Visible = needed;
        if (!needed) return;

        var trackBounds = new Rectangle(_list.ClientSize.Width - Metrics.P(12), 0, Metrics.P(12), _list.ClientSize.Height);
        if (_scrollTrack.Bounds != trackBounds) _scrollTrack.Bounds = trackBounds;
        _scrollTrack.SendToBack();
        _listThumb.BringToFront();

        int thumbHeight = Math.Max(Metrics.P(28), (int)(height * (double)visible / count));
        int maxTop = Math.Max(0, height - thumbHeight);
        int top = count <= visible ? 0 : (int)((double)maxTop * _list.TopIndex / Math.Max(1, count - visible));
        var bounds = new Rectangle(_list.ClientSize.Width - Metrics.P(10), top, Metrics.P(9), thumbHeight);
        if (_listThumb.Bounds != bounds) _listThumb.Bounds = bounds;

    }

    private void List_MouseMove(object? sender, MouseEventArgs e)
    {
        int index = _list.IndexFromPoint(e.Location);
        if (index == _hoverIndex) return;

        int old = _hoverIndex;
        _hoverIndex = index;

        if (old >= 0 && old < _list.Items.Count) _list.Invalidate(_list.GetItemRectangle(old));
        if (index >= 0 && index < _list.Items.Count) _list.Invalidate(_list.GetItemRectangle(index));
    }

    private int _listMouseDownIndex = -1;
    private Point _listMouseDownPoint;

    private void List_MouseDown(object? sender, MouseEventArgs e)
    {
        _listMouseDownIndex = _list.IndexFromPoint(e.Location);
        _listMouseDownPoint = e.Location;
    }

    private void List_MouseUp(object? sender, MouseEventArgs e)
    {
        int index = _list.IndexFromPoint(e.Location);
        if (index < 0 || index >= _list.Items.Count) return;
        if (_list.Items[index] is not WordEntry entry) return;

        if (e.Button == MouseButtons.Left)
        {
            bool sameRow = index == _listMouseDownIndex;
            bool still = Math.Abs(e.X - _listMouseDownPoint.X) <= Metrics.P(4) &&
                         Math.Abs(e.Y - _listMouseDownPoint.Y) <= Metrics.P(4);
            if (!sameRow || !still) return;
        }

        if (e.Button == MouseButtons.Right)
        {
            _settings.ToggleFavorite(entry.Word);
            SaveSettings();
            RegisterFavoriteHotkeys();
            BuildCategories();
            _list.Invalidate();
            return;
        }

        if (e.Button == MouseButtons.Left)
        {
            _ = SendWordAsync(entry);
        }
    }

    private void List_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter && _list.SelectedItem is WordEntry entry)
        {
            e.SuppressKeyPress = true;
            _ = SendWordAsync(entry);
        }
        else if (e.KeyCode == Keys.Escape)
        {
            Hide();
        }
    }

    // ================= отправка =================

    private async Task SendWordAsync(WordEntry entry)
    {
        if (_sending) return;

        IntPtr target = _lastTarget;
        if (target == IntPtr.Zero || target == Handle)
        {
            SetStatus("сначала откройте окно игры", true);
            return;
        }

        _sending = true;
        try
        {
            if (!Native.IsWindow(target))
            {
                _lastTarget = IntPtr.Zero;
                SetStatus("окно-цель закрыто", true);
                return;
            }

            Native.ForceForeground(target);
            await Task.Delay(220);

            if (_settings.PreOpenChat)
            {
                Native.PressEnter();
                await Task.Delay(240);
            }

            string text = (_settings.PrefixSlash ? "/" : string.Empty) + entry.Word;
            bool pasted = Native.PasteText(text);

            if (_settings.SendEnter)
            {
                await Task.Delay(Math.Max(80, _settings.CharDelayMs));
                Native.PressEnter();
            }

            SetStatus(pasted ? $"→ {entry.Word} · {_lastTargetName}" : "буфер занят другой программой", !pasted);
        }
        catch (Exception ex)
        {
            SetStatus("ошибка: " + ex.Message, true);
        }
        finally
        {
            _sending = false;
        }
    }

    private void SetStatus(string text, bool error = false)
    {
        _statusText = text.ToUpperInvariant();
        _statusError = error;
        _footer.Invalidate();
        _statusTimer.Stop();
        _statusTimer.Start();
    }

    private void ShowIdleStatus()
    {
        _statusText = _lastTarget == IntPtr.Zero ? "ЦЕЛЬ — НЕ НАЙДЕНА" : "ЦЕЛЬ — " + _lastTargetName.ToUpperInvariant();
        _statusError = false;
        _footer.Invalidate();
    }

    private void TrackTarget()
    {
        IntPtr foreground = Native.GetForegroundWindow();
        if (foreground == IntPtr.Zero || foreground == Handle) return;

        Native.GetWindowThreadProcessId(foreground, out uint pid);
        if (pid == (uint)Environment.ProcessId) return;
        if (foreground == _lastTarget) return;

        _lastTarget = foreground;
        _lastTargetName = DescribeProcess(pid);
        ShowIdleStatus();
    }

    private void RefreshTargetFromForeground()
    {
        IntPtr foreground = Native.GetForegroundWindow();
        if (foreground == IntPtr.Zero || foreground == Handle) return;

        Native.GetWindowThreadProcessId(foreground, out uint pid);
        if (pid == (uint)Environment.ProcessId) return;

        _lastTarget = foreground;
        _lastTargetName = DescribeProcess(pid);
        ShowIdleStatus();
    }

    private static string DescribeProcess(uint pid)
    {
        try
        {
            using Process process = Process.GetProcessById((int)pid);
            string name = process.ProcessName;
            return name.Length > 20 ? name[..20] + "…" : name;
        }
        catch
        {
            return "ОКНО";
        }
    }

    // ================= компактный режим =================

    private void BuildCompactPanel()
    {
        _compactPanel = new BufferedPanel { Dock = DockStyle.Fill, BackColor = Theme.Shell, Visible = false };
        _compactPanel.Paint += Compact_Paint;

        _compactSearch = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Card,
            ForeColor = Theme.Ink,
            Font = new Font("Segoe UI", 12.5f),
            PlaceholderText = "начните вводить слово…"
        };
        _compactSearch.TextChanged += (_, _) => UpdateCompactMatches();
        _compactSearch.KeyDown += CompactSearch_KeyDown;
        _compactPanel.Controls.Add(_compactSearch);

        _compactList = new BufferedListBox
        {
            DrawMode = DrawMode.OwnerDrawFixed,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Card,
            ForeColor = Theme.Ink,
            IntegralHeight = false,
            Font = Theme.UiFont,
            ItemHeight = Metrics.P(42),
            Visible = false
        };
        _compactList.DrawItem += CompactList_DrawItem;
        _compactList.MouseDown += (_, e) =>
        {
            _compactDownIndex = _compactList.IndexFromPoint(e.Location);
            _compactDownPoint = e.Location;
        };
        _compactList.MouseUp += CompactList_MouseUp;
        _compactList.BeforeActivation += (_, _) => RefreshTargetFromForeground();
        _compactPanel.Controls.Add(_compactList);

        _compactPanel.Resize += (_, _) => LayoutCompact();
        _compactPanel.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            Native.ReleaseCapture();
            Native.SendMessage(Handle, Native.WM_NCLBUTTONDOWN, (IntPtr)Native.HTCAPTION, IntPtr.Zero);
        };

        Controls.Add(_compactPanel);
    }

    private void Compact_Paint(object? sender, PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(Theme.Shell);

        var card = new Rectangle(Metrics.P(8), Metrics.P(8), _compactPanel.Width - Metrics.P(16), _compactPanel.Height - Metrics.P(16));
        using (var path = Theme.CardPath(card, Metrics.P(8)))
        {
            using var fill = new SolidBrush(Theme.Card);
            g.FillPath(fill, path);
            using var pen = new Pen(Theme.Ink, 1.3f);
            g.DrawPath(pen, path);
        }

        Ornaments.DrawIcon(g, IconKind.Search,
            new Rectangle(Metrics.P(18), Metrics.P(18), Metrics.P(15), Metrics.P(15)), Theme.Red, 1.4f);
        TextRenderer.DrawText(g, "ПОИСК", Theme.SmallBold, new Point(Metrics.P(38), Metrics.P(20)), Theme.Red,
            TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);

        int y = Metrics.P(50);
        using (var pen = new Pen(Theme.Line))
        {
            g.DrawLine(pen, Metrics.P(16), y, _compactPanel.Width - Metrics.P(16), y);
        }

        using (var red = new SolidBrush(Theme.Red))
        {
            g.FillRectangle(red, Metrics.P(16), y - Metrics.P(1), Metrics.P(8), Metrics.P(2));
        }

        Theme.DrawSpaced(g, "ENTER — ВВЕСТИ · ↑↓ — ВЫБОР · ESC — СЛОВАРЬ",
            Theme.Tiny, Theme.Muted, Metrics.P(16), _compactPanel.Height - Metrics.P(20), 1f);
    }

    private void LayoutCompact()
    {
        _compactSearch.Left = Metrics.P(96);
        _compactSearch.Top = Metrics.P(13);
        _compactSearch.Width = Math.Max(Metrics.P(80), _compactPanel.Width - Metrics.P(114));
        _compactSearch.Height = Metrics.P(26);

        _compactList.Left = Metrics.P(14);
        _compactList.Top = Metrics.P(54);
        _compactList.Width = _compactPanel.Width - Metrics.P(28);
        _compactList.Height = Math.Max(0, _compactPanel.Height - Metrics.P(54) - Metrics.P(28));
    }

    private bool _suppressCompactRebuild;

    private void UpdateCompactMatches()
    {
        if (!_compact || _suppressCompactRebuild || _compactPanel == null) return;

        string query = _compactSearch.Text.Trim();
        List<WordEntry> items = new();

        if (query.Length > 0)
        {
            List<WordEntry> starts = _all
                .Where(w => w.Word.StartsWith(query, StringComparison.OrdinalIgnoreCase))
                .OrderBy(w => w.Word.Length)
                .ThenBy(w => w.Word, StringComparer.OrdinalIgnoreCase)
                .Take(7)
                .ToList();

            items = starts.Count > 0
                ? starts
                : _all.Where(w => w.Word.Contains(query, StringComparison.OrdinalIgnoreCase)).Take(7).ToList();
        }

        _compactList.BeginUpdate();
        try
        {
            _compactList.Items.Clear();
            foreach (WordEntry entry in items) _compactList.Items.Add(entry);
        }
        finally
        {
            _compactList.EndUpdate();
        }

        _compactList.Visible = items.Count > 0;
        if (items.Count > 0) _compactList.SelectedIndex = 0;

        int height = Metrics.P(84) + (items.Count > 0 ? items.Count * _compactList.ItemHeight + Metrics.P(4) : 0);
        Rectangle work = Screen.FromControl(this).WorkingArea;
        Height = Math.Min(height, Math.Max(Metrics.P(84), work.Bottom - Top - Metrics.P(12)));
        LayoutCompact();
        _compactPanel.Invalidate();
    }

    private void CompactSearch_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter)
        {
            e.SuppressKeyPress = true;
            WordEntry? entry = _compactList.SelectedItem as WordEntry
                ?? _compactList.Items.Cast<WordEntry>().FirstOrDefault();
            if (entry != null)
            {
                _ = SendWordAsync(entry);
                _compactSearch.Clear();
            }
        }
        else if (e.KeyCode == Keys.Escape)
        {
            e.SuppressKeyPress = true;
            SetCompactMode(false);
        }
        else if (e.KeyCode == Keys.Down && _compactList.Items.Count > 0)
        {
            e.SuppressKeyPress = true;
            _compactList.SelectedIndex = Math.Min(_compactList.Items.Count - 1, _compactList.SelectedIndex + 1);
        }
        else if (e.KeyCode == Keys.Up && _compactList.Items.Count > 0)
        {
            e.SuppressKeyPress = true;
            _compactList.SelectedIndex = Math.Max(0, _compactList.SelectedIndex - 1);
        }
    }

    private int _compactDownIndex = -1;
    private Point _compactDownPoint;

    private void CompactList_MouseUp(object? sender, MouseEventArgs e)
    {
        int index = _compactList.IndexFromPoint(e.Location);
        if (index < 0 || index >= _compactList.Items.Count) return;
        if (_compactList.Items[index] is not WordEntry entry) return;
        if (index != _compactDownIndex) return;
        if (Math.Abs(e.X - _compactDownPoint.X) > Metrics.P(4) ||
            Math.Abs(e.Y - _compactDownPoint.Y) > Metrics.P(4)) return;

        _ = SendWordAsync(entry);
        _compactSearch.Clear();
    }

    private void SetCompactMode(bool on)
    {
        if (_compact == on || _compactPanel == null) return;

        _compact = on;

        if (on)
        {
            _settingsPanel.Visible = false;
            _normalBounds = Bounds;
            HideMain();
            _compactPanel.Visible = true;
            MinimumSize = Size.Empty;

            var work = Screen.FromControl(this).WorkingArea;
            Width = Metrics.P(470);
            Height = Metrics.P(84);
            Location = new Point(
                work.Left + Math.Max(0, (work.Width - Width) / 2),
                work.Top + Math.Max(0, work.Height / 4));

            LayoutCompact();
            _compactSearch.Clear();
            UpdateCompactMatches();
            ForceTopMost();
            RaiseOverlay();
            Activate();
            _compactSearch.Focus();
        }
        else
        {
            _suppressCompactRebuild = true;
            _compactSearch.Clear();
            _suppressCompactRebuild = false;

            _compactPanel.Visible = false;
            ShowMain();
            Bounds = _normalBounds;
            MinimumSize = new Size(Metrics.P(520), Metrics.P(680));
            ForceTopMost();
            RaiseOverlay();
        }
    }

    private void HideMain()
    {
        foreach (Control control in Controls)
        {
            if (control != _compactPanel) control.Visible = false;
        }
    }

    private void ShowMain()
    {
        foreach (Control control in Controls)
        {
            if (control != _compactPanel && control != _settingsPanel) control.Visible = true;
        }
    }

    // ================= настройки =================

    private void BuildSettingsPanel()
    {
        _settingsPanel = new BufferedPanel { Dock = DockStyle.Fill, BackColor = Theme.Shell, Visible = false };
        _settingsPanel.Paint += Settings_Paint;

        _settingsBack = new Label
        {
            Text = "← НАЗАД",
            Font = Theme.SmallBold,
            ForeColor = Theme.Red,
            BackColor = Theme.Card,
            AutoSize = true,
            Cursor = Cursors.Hand
        };
        _settingsBack.Click += (_, _) => { ApplySettingsFromControls(); ShowSettings(false); };

        _setPreOpenChat = new CheckRow { Text = "Нажимать Enter перед словом (открыть чат)", BackColor = Theme.Card };
        _setTopMost = new CheckRow { Text = "Держать окно поверх всех окон", BackColor = Theme.Card };
        _setHotkeys = new CheckRow { Text = "Горячие клавиши F1–F4 для избранного", BackColor = Theme.Card };

        _setDelay = new Stepper
        {
            Minimum = 0,
            Maximum = 600,
            Size = new Size(Metrics.P(76), Metrics.P(26)),
            Value = Math.Clamp(_settings.CharDelayMs, 0, 600)
        };

        _setTestBox = new TextBox
        {
            BackColor = Color.FromArgb(236, 239, 246),
            ForeColor = Theme.Ink,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Consolas", 10f),
            Height = Metrics.P(28)
        };

        _setStatus = new Label { Text = string.Empty, ForeColor = Theme.Muted, Font = Theme.SmallFont, AutoSize = true };

        var testButton = MakeOutlineButton("НАПЕЧАТАТЬ ТЕСТ", Metrics.P(190));
        testButton.Click += async (_, _) =>
        {
            _setTestBox.Clear();
            _setTestBox.Focus();
            await Task.Delay(400);
            bool ok = Native.PasteText("nuke tank 123");
            _setStatus.Text = ok ? "ввод через буфер работает" : "не удалось вставить текст";
            _setStatus.ForeColor = ok ? Theme.Muted : Theme.Red;
        };

        var reset = MakeOutlineButton("СБРОСИТЬ ИЗБРАННОЕ", Metrics.P(210));
        reset.Click += (_, _) =>
        {
            _settings.Favorites.Clear();
            SaveSettings();
            RegisterFavoriteHotkeys();
            BuildCategories();
            _list.Invalidate();
            _setStatus.Text = "избранное очищено";
            _setStatus.ForeColor = Theme.Muted;
        };

        var save = new Button
        {
            Text = "СОХРАНИТЬ",
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Red,
            ForeColor = Theme.White,
            Font = Theme.SmallBold,
            Cursor = Cursors.Hand,
            Size = new Size(Metrics.P(140), Metrics.P(34))
        };
        save.FlatAppearance.BorderSize = 0;
        save.FlatAppearance.MouseOverBackColor = Theme.RedBright;
        save.Click += (_, _) => SaveSettingsFromControls();

        _settingsPanel.Controls.AddRange(new Control[]
        {
            _settingsBack, _setPreOpenChat, _setTopMost, _setHotkeys, _setDelay,
            _setTestBox, testButton, reset, save, _setStatus
        });

        _settingsPanel.Resize += (_, _) =>
        {
            int width = _settingsPanel.ClientSize.Width;
            int height = _settingsPanel.ClientSize.Height;
            _settingsBack.Location = new Point(width - _settingsBack.Width - Metrics.P(36), Metrics.P(34));
            _setPreOpenChat.Location = new Point(Metrics.P(36), Metrics.P(158));
            _setTopMost.Location = new Point(Metrics.P(36), Metrics.P(192));
            _setHotkeys.Location = new Point(Metrics.P(36), Metrics.P(226));
            _setPreOpenChat.Width = _setTopMost.Width = _setHotkeys.Width = width - Metrics.P(72);
            _setDelay.Location = new Point(width - Metrics.P(36) - _setDelay.Width, Metrics.P(266));
            _setTestBox.Location = new Point(Metrics.P(36), Metrics.P(336));
            _setTestBox.Width = Math.Max(Metrics.P(160), width - Metrics.P(72));
            testButton.Location = new Point(Metrics.P(36), Metrics.P(374));
            _setStatus.Location = new Point(Metrics.P(36), Metrics.P(420));
            reset.Location = new Point(Metrics.P(36), height - Metrics.P(72));
            save.Location = new Point(width - Metrics.P(36) - save.Width, height - Metrics.P(72));
            _settingsPanel.Invalidate();
        };

        Controls.Add(_settingsPanel);
    }

    private static Button MakeOutlineButton(string text, int width)
    {
        var b = new Button
        {
            Text = text,
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Card,
            ForeColor = Theme.Ink,
            Font = Theme.SmallBold,
            Cursor = Cursors.Hand,
            Size = new Size(width, Metrics.P(32))
        };
        b.FlatAppearance.BorderSize = 1;
        b.FlatAppearance.BorderColor = Theme.Ink;
        b.FlatAppearance.MouseOverBackColor = Theme.Hover;
        return b;
    }

    private void Settings_Paint(object? sender, PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(Theme.Shell);

        int width = _settingsPanel.Width;
        int height = _settingsPanel.Height;

        var card = new Rectangle(Metrics.P(14), Metrics.P(14), width - Metrics.P(28), height - Metrics.P(28));
        using (var path = Theme.CardPath(card, Metrics.P(10)))
        {
            using var fill = new SolidBrush(Theme.Card);
            g.FillPath(fill, path);
            using var pen = new Pen(Theme.Ink, 1.4f);
            g.DrawPath(pen, path);
        }

        using (var accent = new Pen(Theme.Red, 2f))
        {
            g.DrawLine(accent, card.Right - Metrics.P(42), card.Top + 1, card.Right - Metrics.P(3), card.Top + 1);
            g.DrawLine(accent, card.Right - Metrics.P(3), card.Top + 1, card.Right - Metrics.P(3), card.Top + Metrics.P(9));
        }

        Theme.DrawSpaced(g, "EVA-00 // SETTINGS", Theme.SmallBold, Theme.Red, Metrics.P(36), Metrics.P(32), 2f);

        TextRenderer.DrawText(g, "НАСТРОЙКИ", Theme.Display, new Point(Metrics.P(34), Metrics.P(46)),
            Theme.Ink, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

        Theme.DrawSpaced(g, "ИНТЕРФЕЙС · ВВОД · ГОРЯЧИЕ КЛАВИШИ", Theme.SmallFont, Theme.Muted,
            Metrics.P(36), Metrics.P(96), 1.3f);

        using (var pen = new Pen(Theme.Line))
        {
            g.DrawLine(pen, Metrics.P(36), Metrics.P(116), width - Metrics.P(36), Metrics.P(116));
        }

        DrawSection(g, "ПОВЕДЕНИЕ", "行動", Metrics.P(136));
        DrawSection(g, "ЗАДЕРЖКА ПЕРЕД ENTER, МС", "遅延", Metrics.P(272));
        DrawSection(g, "ПРОВЕРКА ВВОДА", "記録", Metrics.P(312));
        DrawSection(g, "ВВОД", "入力", Metrics.P(462));

        Ornaments.DrawRotatedSpaced(g, "設定 ・ SYSTEM CONFIG", Theme.JapanSmall, Color.FromArgb(120, Theme.Faint),
            width - Metrics.P(44), height - Metrics.P(40), -90f, 1.4f);

        using (var pen = new Pen(Theme.LineSoft))
        {
            g.DrawLine(pen, Metrics.P(36), Metrics.P(480), Metrics.P(36) + Metrics.P(56), Metrics.P(480));
        }

        TextRenderer.DrawText(g,
            "Текст попадает в игру вставкой через буфер обмена (Ctrl+V). Roblox не принимает эмуляцию клавиатуры, поэтому работает только вставка.",
            Theme.SmallFont,
            new Rectangle(Metrics.P(36), Metrics.P(490), Math.Max(Metrics.P(160), width - Metrics.P(240)), Metrics.P(64)),
            Theme.Muted, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);

        if (_reiBody != null && width >= Metrics.P(540))
        {
            int bodyHeight = Metrics.P(330);
            int bodyWidth = (int)(bodyHeight * (_reiBody.Width / (float)_reiBody.Height));
            var bodyRect = new Rectangle(width - bodyWidth - Metrics.P(30), height - bodyHeight - Metrics.P(94), bodyWidth, bodyHeight);

            using var attributes = new System.Drawing.Imaging.ImageAttributes();
            var matrix = new System.Drawing.Imaging.ColorMatrix { Matrix33 = 0.20f };
            attributes.SetColorMatrix(matrix);
            g.DrawImage(_reiBody, bodyRect, 0, 0, _reiBody.Width, _reiBody.Height, GraphicsUnit.Pixel, attributes);
        }
    }

    private static void DrawSection(Graphics g, string text, string jp, int y)
    {
        Ornaments.DrawIcon(g, IconKind.Diamond, new Rectangle(Metrics.P(36), y + Metrics.P(4), Metrics.P(6), Metrics.P(6)), Theme.Red);
        Theme.DrawSpaced(g, text, Theme.SmallBold, Theme.Muted, Metrics.P(50), y, 1.5f);
        int textWidth = Theme.MeasureSpaced(g, text, Theme.SmallBold, 1.5f);
        TextRenderer.DrawText(g, jp, Theme.JapanSmall, new Point(Metrics.P(50) + textWidth + Metrics.P(12), y - Metrics.P(1)),
            Theme.Faint, TextFormatFlags.NoPrefix);
    }

    private void ShowSettings(bool on)
    {
        if (on && _compact) SetCompactMode(false);

        if (on)
        {
            _setPreOpenChat.Checked = _settings.PreOpenChat;
            _setTopMost.Checked = _settings.TopMost;
            _setHotkeys.Checked = _settings.FavoriteHotkeys;
            _setDelay.Value = Math.Clamp(_settings.CharDelayMs, 0, 600);
            _setTestBox.Clear();
            _setStatus.Text = string.Empty;
        }

        _settingsPanel.Visible = on;
        foreach (Control control in Controls)
        {
            if (control == _settingsPanel || control == _compactPanel) continue;
            control.Visible = !on && !_compact;
        }

        if (on)
        {
            ForceTopMost();
            RaiseOverlay();
        }
        else
        {
            ForceTopMost();
        }
    }

    private void ApplySettingsFromControls()
    {
        _settings.PreOpenChat = _setPreOpenChat.Checked;
        _settings.TopMost = _setTopMost.Checked;
        _settings.FavoriteHotkeys = _setHotkeys.Checked;
        _settings.CharDelayMs = _setDelay.Value;
        SaveSettings();
        RegisterFavoriteHotkeys();
        BuildCategories();
        RebuildList();
        _header.Invalidate();
        ForceTopMost();
    }

    private void SaveSettingsFromControls()
    {
        ApplySettingsFromControls();
        ShowSettings(false);
    }

    // ================= прочее =================

    private void SaveSettings() => _settings.Save(_settingsPath);

    private void ForceTopMost()
    {
        if (!IsHandleCreated || !Visible) return;

        Native.SetWindowPos(
            Handle,
            _settings.TopMost ? Native.HWND_TOPMOST : Native.HWND_NOTOPMOST,
            0, 0, 0, 0,
            Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
    }

    private void RaiseOverlay()
    {
        ForceTopMost();
    }

    private void RegisterFavoriteHotkeys()
    {
        if (!IsHandleCreated) return;

        for (int i = 0; i < 4; i++) Native.UnregisterHotKey(Handle, HotkeyFavoriteBase + i);
        if (!_settings.FavoriteHotkeys) return;

        int count = Math.Min(4, _settings.Favorites.Count);
        for (int i = 0; i < count; i++)
        {
            Native.RegisterHotKey(Handle, HotkeyFavoriteBase + i, Native.MOD_NOREPEAT, (uint)(Native.VK_F1 + i));
        }
    }

    private void SendFavorite(int index)
    {
        if (index < 0 || index >= _settings.Favorites.Count) return;
        RefreshTargetFromForeground();
        string word = _settings.Favorites[index];
        WordEntry? entry = _all.FirstOrDefault(w => w.Word == word);
        if (entry != null) _ = SendWordAsync(entry);
    }

    private void ToggleVisible()
    {
        if (Visible)
        {
            Hide();
            return;
        }

        Show();
        Native.ShowWindow(Handle, Native.SW_SHOWNOACTIVATE);
        ForceTopMost();
        RaiseOverlay();
    }

    private static Image? LoadArt(string name)
    {
        try
        {
            using System.IO.Stream? stream = typeof(OverlayForm).Assembly.GetManifestResourceStream("SyiOverlay." + name);
            if (stream == null) return null;
            using var image = Image.FromStream(stream);
            return new Bitmap(image);
        }
        catch
        {
            return null;
        }
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        LayoutSearch();
        UpdateSearchHint();
        if (_startInSettings) ShowSettings(true);
        if (_startCompact)
        {
            SetCompactMode(true);
            if (!_settings.TopMost) return;
        }

        ForceTopMost();
        RaiseOverlay();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        bool toggleOk = Native.RegisterHotKey(Handle, HotkeyToggle, Native.MOD_NOREPEAT, Native.VK_F8);
        bool compactOk = Native.RegisterHotKey(Handle, HotkeyCompact, Native.MOD_NOREPEAT, Native.VK_F9);
        if (!toggleOk || !compactOk)
        {
            SetStatus("F8/F9 заняты другой программой", true);
        }
        RegisterFavoriteHotkeys();
        Native.RoundCorners(Handle, false);

        _mouseProc = MouseHookCallback;
        _mouseHook = Native.SetWindowsHookEx(Native.WH_MOUSE_LL, _mouseProc, IntPtr.Zero, 0);

        ForceTopMost();
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        Native.UnregisterHotKey(Handle, HotkeyToggle);
        Native.UnregisterHotKey(Handle, HotkeyCompact);
        for (int i = 0; i < 4; i++) Native.UnregisterHotKey(Handle, HotkeyFavoriteBase + i);
        if (_mouseHook != IntPtr.Zero)
        {
            Native.UnhookWindowsHookEx(_mouseHook);
            _mouseHook = IntPtr.Zero;
        }

        base.OnHandleDestroyed(e);
    }

    private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && wParam == (IntPtr)Native.WM_MOUSEWHEEL && Visible && !_compact &&
            (_settingsPanel == null || !_settingsPanel.Visible))
        {
            var info = Marshal.PtrToStructure<Native.MSLLHOOKSTRUCT>(lParam);
            Rectangle listRect = _list.RectangleToScreen(_list.ClientRectangle);
            if (listRect.Contains(info.pt.X, info.pt.Y) && _list.Items.Count > 0)
            {
                int delta = (short)((info.mouseData >> 16) & 0xFFFF);
                int lines = Math.Max(1, SystemInformation.MouseWheelScrollLines);
                int visible = Math.Max(1, _list.ClientSize.Height / Math.Max(1, _list.ItemHeight));
                int maxTop = Math.Max(0, _list.Items.Count - visible);
                _list.TopIndex = Math.Clamp(_list.TopIndex - Math.Sign(delta) * lines, 0, maxTop);
                UpdateScrollThumb(true);
                return (IntPtr)1;
            }
        }

        return Native.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == Native.WM_HOTKEY)
        {
            int id = m.WParam.ToInt32();
            if (id == HotkeyToggle)
            {
                ToggleVisible();
                return;
            }

            if (id == HotkeyCompact)
            {
                SetCompactMode(!_compact);
                return;
            }

            if (id >= HotkeyFavoriteBase && id < HotkeyFavoriteBase + 4)
            {
                SendFavorite(id - HotkeyFavoriteBase);
                return;
            }
        }

        base.WndProc(ref m);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape)
        {
            if (_settingsPanel != null && _settingsPanel.Visible)
            {
                ShowSettings(false);
                return true;
            }

            if (_compact)
            {
                SetCompactMode(false);
                return true;
            }

            Hide();
            return true;
        }

        if (!_compact && (_settingsPanel == null || !_settingsPanel.Visible) &&
            (keyData == Keys.PageDown || keyData == Keys.PageUp || keyData == Keys.Home || keyData == Keys.End))
        {
            int visible = Math.Max(1, _list.ClientSize.Height / Math.Max(1, _list.ItemHeight));
            int maxTop = Math.Max(0, _list.Items.Count - visible);
            int top = keyData switch
            {
                Keys.PageDown => _list.TopIndex + visible,
                Keys.PageUp => _list.TopIndex - visible,
                Keys.Home => 0,
                _ => maxTop
            };

            _list.TopIndex = Math.Clamp(top, 0, maxTop);
            UpdateScrollThumb(true);
            return true;
        }

        if (keyData == (Keys.Control | Keys.F))
        {
            if (_compact)
            {
                _compactSearch.Focus();
                _compactSearch.SelectAll();
            }
            else if (_settingsPanel == null || !_settingsPanel.Visible)
            {
                _search.Focus();
                _search.SelectAll();
            }

            return true;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _targetTimer.Dispose();
            _statusTimer.Dispose();
            _topTimer.Dispose();
            _scrollTimer.Dispose();
            _thumbTip.Dispose();
            _reiFace?.Dispose();
            _reiBody?.Dispose();
            _cardEva?.Dispose();
            _cardSide?.Dispose();
        }

        base.Dispose(disposing);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        Rectangle bounds = _compact ? _normalBounds : Bounds;
        _settings.WindowX = bounds.X;
        _settings.WindowY = bounds.Y;
        _settings.Save(_settingsPath);
        base.OnFormClosing(e);
    }
}
