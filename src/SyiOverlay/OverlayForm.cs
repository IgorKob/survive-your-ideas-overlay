using System.Drawing.Imaging;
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
    private readonly Image? _nervEmblem;

    private readonly Panel _header;
    private readonly CategoryList _sidebar;
    private readonly BufferedPanel _listCard;
    private BufferedPanel _artPanel = null!;
    private BufferedPanel _hero = null!;
    private Button _heroInsert = null!;
    private Button _heroFav = null!;
    private BufferedPanel _toast = null!;
    private BufferedPanel _veil = null!;
    private int _veilAlpha;
    private bool _veilClosing;
    private readonly Dictionary<(int Look, bool Blink), Bitmap> _asciiCache = new();
    private bool _asciiBlink;
    private int _asciiLook;
    private DateTime _nextBlink = DateTime.UtcNow;
    private DateTime _blinkUntil = DateTime.MinValue;
    private DateTime _nextLook = DateTime.UtcNow.AddSeconds(4);
    private DateTime _lookUntil = DateTime.MinValue;
    private readonly Random _rnd = new();
    private System.Windows.Forms.Timer _asciiTimer = null!;
    private Label _toastText = null!;
    private System.Windows.Forms.Timer _toastTimer = null!;
    private readonly Panel _searchPanel;
    private readonly TextBox _search;
    private Label _searchHint = null!;
    private readonly WordListView _list;


    private readonly Panel _footer;


    private bool _sending;
    private readonly System.Windows.Forms.Timer _fxTimer = new() { Interval = 16 };
    private double _fxHighlight;      // 0..1 — подсветка только что отправленного слова
    private int _fxHighlightIndex;
    private double _fxFlash;          // 0..1 — вспышка при смене режима
    private double _fxPress;          // 0..1 — нажатие на кнопку ENTER
    private bool _compactAnimating;
    private Point _compactFromLocation;
    private Size _compactFromSize;
    private Point _compactToLocation;
    private Size _compactToSize;
    private double _compactProgress = 1;
    private bool _animSmooth;
private bool _settingsHover;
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
    private CheckRow _setSmooth = null!;
    private CheckRow _setTransitions = null!;
    private CheckRow _setVignette = null!;
    private CheckRow _setAscii = null!;
    private Stepper _setDelay = null!;
    private Stepper _setOpacity = null!;
    private TextBox _setTestBox = null!;
    private Label _setStatus = null!;
    private Button _settingsBack = null!;

    private string _statusText = string.Empty;
    private bool _statusError;

    private string? _category;
    private bool _favoritesOnly;
    private bool _recentOnly;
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
        _nervEmblem = LoadArt("nerv_emblem.png");

        Text = "SYI Overlay — словарь Survive Your Ideas";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Size = new Size(Metrics.P(820), Metrics.P(900));
        MinimumSize = new Size(Metrics.P(780), Metrics.P(700));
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
            ColumnCount = 3,
            RowCount = 3,
            BackColor = Theme.Shell,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Metrics.P(160)));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, Metrics.P(56)));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, Metrics.P(24)));

        _header = new BufferedPanel { Dock = DockStyle.Fill, BackColor = Theme.Shell };
        _header.Paint += Header_Paint;
        _header.MouseDown += Header_MouseDown;
        _header.MouseMove += Header_MouseMove;
        _header.MouseLeave += (_, _) => ClearHover(ref _headerHover, _header);
        root.Controls.Add(_header, 0, 0);
        root.SetColumnSpan(_header, 3);

        var sideHost = new BufferedPanel { Dock = DockStyle.Fill, BackColor = Theme.Night, Padding = new Padding(Metrics.P(24), Metrics.P(16), Metrics.P(8), Metrics.P(8)) };
        _sidebar = new CategoryList { Dock = DockStyle.Fill };
        _sidebar.SelectionChanged += (_, _) => OnCategoryChanged();
        sideHost.Controls.Add(_sidebar);
        root.Controls.Add(sideHost, 0, 1);

        var listHost = new BufferedPanel { Dock = DockStyle.Fill, BackColor = Theme.Night, Padding = new Padding(0) };
        _listCard = new BufferedPanel { Dock = DockStyle.Fill, BackColor = Theme.Night };
        listHost.Controls.Add(_listCard);
        root.Controls.Add(listHost, 1, 1);

        _artPanel = new BufferedPanel { Dock = DockStyle.Fill, BackColor = Theme.Night };
        _artPanel.Paint += Art_Paint;
        root.Controls.Add(_artPanel, 2, 1);

        _heroInsert = new Button
        {
            Text = "Вставить  Enter",
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Frost,
            ForeColor = Theme.Night,
            Font = Theme.SmallBold,
            Cursor = Cursors.Hand,
            Size = new Size(Metrics.P(130), Metrics.P(44))
        };
        _heroInsert.FlatAppearance.BorderSize = 0;
        _heroInsert.Click += (_, _) => { if (CurrentEntry() is WordEntry e) _ = SendWordAsync(e); };
        _artPanel.Controls.Add(_heroInsert);

        _heroFav = new Button
        {
            Text = "Избранное  F1",
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Night,
            ForeColor = Theme.Frost,
            Font = Theme.SmallBold,
            Cursor = Cursors.Hand,
            Size = new Size(Metrics.P(120), Metrics.P(44))
        };
        _heroFav.FlatAppearance.BorderSize = 1;
        _heroFav.FlatAppearance.BorderColor = Theme.Hair;
        _heroFav.Click += (_, _) => { if (CurrentEntry() is WordEntry e) ToggleFavorite(e); };
        _artPanel.Controls.Add(_heroFav);

        _artPanel.Resize += (_, _) =>
        {
            _heroInsert.Location = new Point(_artPanel.Width - _heroInsert.Width - Metrics.P(32), _artPanel.Height - _heroInsert.Height - Metrics.P(32));
            _heroFav.Location = new Point(_heroInsert.Right - _heroFav.Width, _heroInsert.Top - _heroFav.Height - Metrics.P(8));
        };



        var inner = new BufferedTableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Theme.Night,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        inner.RowStyles.Add(new RowStyle(SizeType.Absolute, Metrics.P(56)));
        inner.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        inner.RowStyles.Add(new RowStyle(SizeType.Absolute, Metrics.P(150)));

        _searchPanel = new BufferedPanel { Dock = DockStyle.Fill, BackColor = Theme.Card };
        _searchPanel.Paint += Search_Paint;
        _searchPanel.Resize += (_, _) => LayoutSearch();

        _search = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Night,
            ForeColor = Theme.Frost,
            Font = new Font("Segoe UI", 12f),
            Text = "Слово или описание",
            TextAlign = HorizontalAlignment.Left,
            TabStop = false
        };
        _search.GotFocus += (_, _) =>
        {
            if (_search.Text == SearchPlaceholder) { _search.Text = string.Empty; _search.ForeColor = Theme.Frost; }
        };
        _search.LostFocus += (_, _) =>
        {
            if (_search.Text.Length == 0) { _search.Text = SearchPlaceholder; _search.ForeColor = Theme.Mist; }
        };

        _search.TextChanged += (_, _) =>
        {
            UpdateSearchHint();
            RebuildList();
            _artPanel?.Invalidate();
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
            Font = new Font("Segoe UI", 12f),
            TextAlign = ContentAlignment.MiddleLeft,
            Cursor = Cursors.IBeam
        };
        _searchHint.MouseDown += (_, _) => _search.Focus();
        _searchHint.Visible = false;

        inner.Controls.Add(_searchPanel, 0, 0);

        _list = new WordListView
        {
            Dock = DockStyle.Fill,
            RowHeight = RowHeightPx(),
            TabStop = true
        };
        _list.BeforeActivation += (_, _) => RefreshTargetFromForeground();
        _list.WordClicked += entry => _ = SendWordAsync(entry);
        _list.WordRightClicked += entry => ToggleFavorite(entry);
        _list.RowPainter = (g, bounds, index, entry, selected, hover) =>
            DrawRow(g, bounds, index, entry, selected, hover, true);
        inner.Controls.Add(_list, 0, 1);

        inner.Resize += (_, _) =>
        {
            int searchHeight = Metrics.P(58);
            int raw = Math.Max(0, inner.ClientSize.Height - searchHeight);
            int pad = raw % Math.Max(1, _list.RowHeight);
            var desired = new Padding(0, 0, 0, pad);
            if (inner.Padding == desired) return;
            inner.Padding = desired;
        };
        _hero = new BufferedPanel { Dock = DockStyle.Fill, BackColor = Theme.Night };
        _hero.Paint += Hero_Paint;
        inner.Controls.Add(_hero, 0, 2);

        _list.SelectionChanged += (_, _) => UpdateHero();
        _listCard.Controls.Add(inner);

        _emptyLabel = new Label
        {
            Text = "Ничего не найдено\r\nПопробуйте описание: «взрыв», «пушка» — или очистите поиск",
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
        _footer.MouseDown += Footer_MouseDown;
        _footer.MouseMove += Footer_MouseMove;
        _footer.MouseLeave += (_, _) => ClearHover(ref _footerHover, _footer);
        _footer.Cursor = Cursors.Hand;
        root.Controls.Add(_footer, 0, 2);
        root.SetColumnSpan(_footer, 2);

        Controls.Add(root);

        BuildCompactPanel();
        BuildSettingsPanel();

        _fxTimer.Tick += (_, _) => FxTick();

        _asciiTimer = new System.Windows.Forms.Timer { Interval = 120 };
        _asciiTimer.Tick += (_, _) => AsciiTick();
        _asciiTimer.Start();
        _fxTimer.Start();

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
        return Math.Max(Metrics.P(40), word + desc + Metrics.P(14));
    }

    private Rectangle SettingsButtonRect => new(Width - Metrics.P(112), Metrics.P(8), Metrics.P(24), Metrics.P(20));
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
        g.Clear(Theme.Night);

        TextRenderer.DrawText(g, "索引", Theme.Japan, new Point(Metrics.P(32), Metrics.P(18)),
            Theme.Mist, TextFormatFlags.NoPrefix);

        TextRenderer.DrawText(g, "Word Index", Theme.Display, new Point(Metrics.P(78), Metrics.P(14)),
            Theme.Frost, TextFormatFlags.NoPrefix);
        int nameWidth = TextRenderer.MeasureText(g, "Word Index", Theme.Display).Width;

        TextRenderer.DrawText(g, $"{_all.Count} слов", Theme.SmallFont,
            new Point(Metrics.P(78) + nameWidth + Metrics.P(12), Metrics.P(20)), Theme.Mist, TextFormatFlags.NoPrefix);

        const string keys = "F8 скрыть · F9 компакт · F1–F4 избранное";
        int keysWidth = TextRenderer.MeasureText(g, keys, Theme.SmallFont).Width;
        TextRenderer.DrawText(g, keys, Theme.SmallFont,
            new Point(Width - keysWidth - Metrics.P(120), Metrics.P(20)), Theme.Mist, TextFormatFlags.NoPrefix);

        DrawWindowButton(g, SettingsButtonRect, "⚙", _headerHover == 3);
        DrawWindowButton(g, CompactButtonRect, "▭", _headerHover == 2);
        DrawWindowButton(g, MinButtonRect, "—", _headerHover == 1);
        DrawWindowButton(g, CloseButtonRect, "✕", _headerHover == 0);

        using var bottom = new Pen(Theme.Hair);
        g.DrawLine(bottom, 0, Height - 1, Width, Height - 1);
    }
    private void DrawEmblem(Graphics g)
    {
        if (_nervEmblem == null) return;

        int height = Metrics.P(46);
        int width = (int)(height * (_nervEmblem.Width / (float)_nervEmblem.Height));
        var rect = new Rectangle(Metrics.P(12), Metrics.P(18), width, height);
        g.DrawImage(_nervEmblem, rect);
    }
    private void DrawPortrait(Graphics g)
    {
        if (_reiFace == null) return;

        int height = Metrics.P(214);
        int width = (int)(height * (_reiFace.Width / (float)_reiFace.Height));
        var rect = new Rectangle(_header.Width - width + Metrics.P(14), Metrics.P(16), width, height);
        g.DrawImage(_reiFace, rect);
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

        TextRenderer.DrawText(g, glyph, Theme.SmallFont, rect, Color.FromArgb(12, 16, 24),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }

    private void Header_MouseMove(object? sender, MouseEventArgs e)
    {
        int hover = CloseButtonRect.Contains(e.Location) ? 0
            : MinButtonRect.Contains(e.Location) ? 1
            : CompactButtonRect.Contains(e.Location) ? 2
            : SettingsButtonRect.Contains(e.Location) ? 3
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

        if (SettingsButtonRect.Contains(e.Location))
        {
            ShowSettings(true);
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
        g.Clear(Theme.Night);

        using (var pen = new Pen(Theme.Hair))
        {
            g.DrawLine(pen, 0, _searchPanel.Height - 1, _searchPanel.Width, _searchPanel.Height - 1);
        }

        const string hint = "Esc — очистить";
        int hintWidth = TextRenderer.MeasureText(g, hint, Theme.SmallFont).Width;
        TextRenderer.DrawText(g, hint, Theme.SmallFont,
            new Point(_searchPanel.Width - hintWidth - Metrics.P(32), Metrics.P(20)), Theme.Mist, TextFormatFlags.NoPrefix);
    }
    private void LayoutSearch()
    {
        _search.Left = Metrics.P(32);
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
        _searchHint.Visible = false;
    }

    // ================= подвал =================

    private void Footer_Paint(object? sender, PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(Theme.Night);

        using (var pen = new Pen(Theme.Hair))
        {
            g.DrawLine(pen, 0, 0, _footer.Width, 0);
        }

        int statusWidth = string.IsNullOrEmpty(_statusText) ? 0 : TextRenderer.MeasureText(g, _statusText, Theme.SmallFont).Width;
        int hintsWidth = Math.Max(Metrics.P(120), _footer.Width - statusWidth - Metrics.P(72));

        TextRenderer.DrawText(g, "Enter вставить · ↑↓ выбрать · Esc очистить · ? шпаргалка",
            Theme.SmallFont, new Rectangle(Metrics.P(32), Metrics.P(4), hintsWidth, Metrics.P(18)),
            Theme.Mist, TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

        if (statusWidth == 0) return;

        TextRenderer.DrawText(g, _statusText, Theme.SmallFont,
            new Point(_footer.Width - statusWidth - Metrics.P(32), Metrics.P(4)),
            _statusError ? Theme.Eye : Theme.Frost, TextFormatFlags.NoPrefix);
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

    private void Footer_MouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        if (!EnterRect.Contains(e.Location) && !SlashRect.Contains(e.Location) && !GearRect.Contains(e.Location)) return;

        _fxPress = AnimationsOn ? 1 : 0;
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
            new() { Label = "Все", Count = _all.Count, Icon = IconKind.Grid },
            new() { Label = "Избранное", Favorites = true, Count = _settings.Favorites.Count, Icon = IconKind.Star }
        };

        foreach (string category in _all.Select(w => w.Category).Distinct())
        {
            items.Add(new CategoryList.Item
            {
                Label = char.ToUpperInvariant(category[0]) + category[1..].ToLowerInvariant(),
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
        if (_list != null)
        {
            _list.AnimOffset = Metrics.P(12);
            _fxTimer.Interval = 16;
            _fxTimer.Start();
        }
        CategoryList.Item? item = _sidebar.Selected;
        if (item == null) return;

        _favoritesOnly = item.Favorites;
        _category = item.Key;
        RebuildList();
    }

    // ================= список =================

    private int _lastItemCount;

    /// <summary>Ранжирование: точное → префикс → вхождение в слово → вхождение в описание.</summary>
    private static int Score(WordEntry entry, string query)
    {
        string w = entry.Word;
        if (w.Equals(query, StringComparison.OrdinalIgnoreCase)) return 100;
        if (w.StartsWith(query, StringComparison.OrdinalIgnoreCase)) return 80;
        if (w.Contains(query, StringComparison.OrdinalIgnoreCase)) return 60;
        if (entry.Description.Contains(query, StringComparison.OrdinalIgnoreCase)) return 40;
        return 0;
    }

    private void RebuildList()
    {
        string search = SearchQuery;

        // при активном поиске ищем по всему словарю, а не только в текущей категории
        IEnumerable<WordEntry> query;
        if (search.Length > 0)
        {
            query = _all.Where(w => Score(w, search) > 0)
                .OrderByDescending(w => Score(w, search))
                .ThenBy(w => w.Word.Length)
                .ThenBy(w => w.Word, StringComparer.OrdinalIgnoreCase);
        }
        else
        {
            query = _all;
            if (_favoritesOnly) query = query.Where(w => _settings.IsFavorite(w.Word));
            else if (_category != null) query = query.Where(w => w.Category == _category);

            if (_recentOnly) query = query.Where(w => _settings.Recent.Contains(w.Word));
        }

        List<WordEntry> items = query.ToList();

        _list.SetItems(items);
        _itemCount = items.Count;
        if (_emptyLabel != null) _emptyLabel.Visible = items.Count == 0;
        _footer.Invalidate();
    }
    private int _itemCount;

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
        Color back = selected ? Theme.Slate : (hover ? Theme.Hover : Theme.Night);
        using (var brush = new SolidBrush(back))
        {
            g.FillRectangle(brush, bounds);
        }

        if (selected)
        {
            using var accent = new SolidBrush(Theme.Eye);
            g.FillRectangle(accent, bounds.Left, bounds.Top, Metrics.P(2), bounds.Height);
        }

        using (var separator = new Pen(Theme.Hair))
        {
            g.DrawLine(separator, bounds.Left, bounds.Bottom - 1, bounds.Right, bounds.Bottom - 1);
        }

        int top = bounds.Top + Metrics.P(9);

        if (withNumber)
        {
            TextRenderer.DrawText(g, (index + 1).ToString("000"), Theme.Mono,
                new Point(bounds.Left, top + Metrics.P(2)), Theme.Mist,
                TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }

        int textLeft = bounds.Left + Metrics.P(44);
        string query = SearchQuery;
        int match = query.Length > 0 ? entry.Word.IndexOf(query, StringComparison.OrdinalIgnoreCase) : -1;

        TextRenderer.DrawText(g, entry.Word, Theme.WordFont,
            new Point(textLeft, top), selected ? Theme.Frost : Theme.Frost,
            TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);

        if (match >= 0)
        {
            string before = entry.Word[..match];
            int beforeWidth = TextRenderer.MeasureText(g, before, Theme.WordFont, Size.Empty, TextFormatFlags.NoPadding).Width;
            TextRenderer.DrawText(g, entry.Word.Substring(match, query.Length), Theme.SmallBold,
                new Point(textLeft + beforeWidth, top + Metrics.P(1)), Theme.Frost,
                TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }

        TextRenderer.DrawText(g, entry.Description, Theme.DescFont,
            new Point(textLeft, top + Metrics.P(26)), Theme.Mist,
            TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
    }
    private void ToggleFavorite(WordEntry entry)
    {
        _settings.ToggleFavorite(entry.Word);
        SaveSettings();
        RegisterFavoriteHotkeys();
        BuildCategories();
        _list.Invalidate();
    }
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
            await Task.Delay(200);

            if (_settings.PreOpenChat)
            {
                Native.PressEnter();
                await Task.Delay(220);
            }

            string text = (_settings.PrefixSlash ? "/" : string.Empty) + entry.Word;

            // 1) быстрый путь: нашли поле ввода игры — пишем прямо в него, буфер не трогаем
            IntPtr edit = Native.FindFocusedEdit(target);
            bool inserted = edit != IntPtr.Zero && Native.SetEditText(edit, text);

            // 2) запасной путь: вставка через буфер обмена
            bool pasted = inserted || await Native.PasteTextAsync(text, true);
            {
                await Task.Delay(Math.Max(80, _settings.CharDelayMs));
                Native.PressEnter();
            }

            if (pasted)
            {
                _settings.PushRecent(entry.Word);
                SaveSettings();
            }

            string how = inserted ? "вставлено" : (pasted ? "вставлено через буфер" : "ошибка буфера");
            if (pasted) ShowToast($"Вставлено: {entry.Word}");
            SetStatus($"{entry.Word} → {how} · {_lastTargetName}", !pasted);

            if (pasted && AnimationsOn)
            {
                _fxHighlightIndex = _list.Items.ToList().FindIndex(w => w.Word == entry.Word);
                _fxHighlight = _fxHighlightIndex >= 0 ? 1 : 0;
                _fxPress = 1;
                _fxTimer.Interval = 16;
                _list.Invalidate();
                _footer.Invalidate();
            }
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

        _compactAnimating = false;
        _compact = on;

        var work = Screen.FromControl(this).WorkingArea;
        int targetW = Metrics.P(470);
        int targetH = Metrics.P(84);
        var compactLocation = new Point(
            work.Left + Math.Max(0, (work.Width - targetW) / 2),
            work.Top + Math.Max(0, work.Height / 4));
        var compactSize = new Size(targetW, targetH);

        if (on)
        {
            _normalBounds = Bounds;
            _settingsPanel.Visible = false;

            HideMain();
            _compactPanel.Visible = true;
            MinimumSize = Size.Empty;
            LayoutCompact();
            _compactSearch.Clear();
            UpdateCompactMatches();

            AnimateBounds(compactLocation, compactSize);
            ForceTopMost();
            _compactPanel.Invalidate();
            Activate();
            _compactSearch.Focus();
        }
        else
        {
            _suppressCompactRebuild = true;
            _compactSearch.Clear();
            _suppressCompactRebuild = false;

            // СНАЧАЛА возвращаем окну полный размер, и только потом показываем панели:
            // иначе они верстаются в компактных 470px и разъезжаются
            _compactPanel.Visible = false;
            _normalRestored = false;

            if (AnimationsOn)
            {
                // панели показываем сразу — окно уже меняет размер синхронно
                Bounds = _normalBounds;
                MinimumSize = new Size(Metrics.P(780), Metrics.P(700));
                ShowMainAfterCompact();
            }
            else
            {
                Bounds = _normalBounds;
                MinimumSize = new Size(Metrics.P(780), Metrics.P(700));
                ShowMainAfterCompact();
            }
        }
    }

    private void ShowMainAfterCompact()
    {
        ShowMain();
        PerformLayout();
        _normalRestored = true;
        RepaintAll();
        ForceTopMost();
    }

    private bool _normalRestored;

    private void AnimateBounds(Point toLocation, Size toSize)
    {
        if (!AnimationsOn)
        {
            Bounds = new Rectangle(toLocation, toSize);
            return;
        }

        _compactFromLocation = Location;
        _compactFromSize = Size;
        _compactToLocation = toLocation;
        _compactToSize = toSize;
        _compactProgress = 0;
        _compactAnimating = true;
        FxTick();
        _fxTimer.Interval = 16;
    }
    private void FinishCompactAnimation()
    {
        if (_compact)
        {
            Bounds = new Rectangle(_compactToLocation, _compactToSize);
            LayoutCompact();
            _compactPanel.Invalidate();
        }
        else
        {
            Bounds = _normalBounds;
            MinimumSize = new Size(Metrics.P(780), Metrics.P(700));
            if (!_normalRestored) ShowMainAfterCompact();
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

        _settingsBack = new Button
        {
            Text = "Назад",
            Font = Theme.SmallBold,
            ForeColor = Theme.Red,
            BackColor = Theme.Card,
            FlatStyle = FlatStyle.Flat,
            Size = new Size(Metrics.P(84), Metrics.P(28)),
            Cursor = Cursors.Hand
        };
        _settingsBack.FlatAppearance.BorderSize = 0;
        _settingsBack.AutoSize = false;
        _settingsBack.TextAlign = ContentAlignment.MiddleCenter;
        _settingsBack.Size = new Size(Metrics.P(84), Metrics.P(28));

        _settingsBack.Click += (_, _) => { ApplySettingsFromControls(); ShowSettings(false); };

        _setPreOpenChat = new CheckRow { Text = "Нажимать Enter перед словом (открыть чат)", BackColor = Theme.Card };
        _setTopMost = new CheckRow { Text = "Держать окно поверх всех окон", BackColor = Theme.Card };
        _setHotkeys = new CheckRow { Text = "Горячие клавиши F1–F4 для избранного", BackColor = Theme.Card };
        _setSmooth = new CheckRow { Text = "Плавная прокрутка списка", BackColor = Theme.Card };
        _setTransitions = new CheckRow { Text = "Анимации переходов и нажатий", BackColor = Theme.Card };
        _setVignette = new CheckRow { Text = "Виньетка (затемнение углов)", BackColor = Theme.Card };
        _setAscii = new CheckRow { Text = "Арт Рей в ASCII (моргает и смотрит)", BackColor = Theme.Card };

        _setOpacity = new Stepper
        {
            Minimum = 60,
            Maximum = 100,
            Step = 5,
            Size = new Size(Metrics.P(76), Metrics.P(26)),
            Value = Math.Clamp(_settings.Opacity, 60, 100)
        };

        _setDelay = new Stepper
        {
            Minimum = 0,
            Maximum = 600,
            Size = new Size(Metrics.P(76), Metrics.P(26)),
            Value = Math.Clamp(_settings.CharDelayMs, 0, 600)
        };

        _setTestBox = new TextBox
        {
            BackColor = Color.FromArgb(240, 242, 247),
            ForeColor = Color.FromArgb(12, 16, 24),
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Consolas", 10f),
            Height = Metrics.P(28)
        };

        _setStatus = new Label { Text = string.Empty, ForeColor = Theme.Muted, Font = Theme.SmallFont, AutoSize = true };

        var testButton = MakeOutlineButton("Проверить вставку", Metrics.P(190));
        testButton.Click += async (_, _) =>
        {
            _setTestBox.Clear();
            _setTestBox.Focus();
            await Task.Delay(400);
            bool ok = Native.PasteText("nuke tank 123");
            _setStatus.Text = ok ? "ввод через буфер работает" : "не удалось вставить текст";
            _setStatus.ForeColor = ok ? Theme.Ok : Theme.Red;
        };

        var reset = MakeDestructiveButton("Сбросить избранное", Metrics.P(210));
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
            Text = "Сохранить",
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
            _settingsBack, _setPreOpenChat, _setTopMost, _setHotkeys, _setSmooth, _setTransitions, _setVignette, _setAscii, _setDelay, _setOpacity,
            _setTestBox, testButton, reset, save, _setStatus
        });

        _settingsPanel.Resize += (_, _) =>
        {
            int width = _settingsPanel.ClientSize.Width;
            int height = _settingsPanel.ClientSize.Height;
            _settingsBack.Location = new Point(width - _settingsBack.Width - Metrics.P(36), Metrics.P(34));
            _setPreOpenChat.Location = new Point(Metrics.P(36), Metrics.P(142));
            _setDelay.Location = new Point(width - Metrics.P(36) - _setDelay.Width, Metrics.P(208));
            _setTestBox.Location = new Point(Metrics.P(36), Metrics.P(266));
            _setTestBox.Width = Math.Max(Metrics.P(160), width - Metrics.P(120));
            testButton.Location = new Point(Metrics.P(36), Metrics.P(302));
            _setStatus.Location = new Point(Metrics.P(36), Metrics.P(342));
            _setSmooth.Location = new Point(Metrics.P(36), Metrics.P(448));
            _setTransitions.Location = new Point(Metrics.P(36), Metrics.P(482));
            _setVignette.Location = new Point(Metrics.P(36), Metrics.P(516));
            _setAscii.Location = new Point(Metrics.P(36), Metrics.P(550));
            _setAscii.Width = width - Metrics.P(72);
            _setOpacity.Location = new Point(width - Metrics.P(36) - _setOpacity.Width, Metrics.P(606));
            _setTopMost.Location = new Point(Metrics.P(36), Metrics.P(642));
            _setHotkeys.Location = new Point(Metrics.P(36), Metrics.P(718));
            _setPreOpenChat.Width = _setTopMost.Width = _setHotkeys.Width = width - Metrics.P(72);
            _setSmooth.Width = _setTransitions.Width = _setVignette.Width = width - Metrics.P(72);
            reset.Location = new Point(Metrics.P(36), height - Metrics.P(40));
            save.Location = new Point(width - Metrics.P(36) - save.Width, height - Metrics.P(40));
            _settingsPanel.Invalidate();
        };

        Controls.Add(_settingsPanel);
    }

    private static Button MakeDestructiveButton(string text, int width)
    {
        var b = new Button
        {
            Text = text,
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Card,
            ForeColor = Theme.Red,
            Font = Theme.SmallBold,
            Cursor = Cursors.Hand,
            Size = new Size(width, Metrics.P(32))
        };
        b.FlatAppearance.BorderSize = 1;
        b.FlatAppearance.BorderColor = Theme.Red;
        b.FlatAppearance.MouseOverBackColor = Color.FromArgb(250, 225, 228);
        return b;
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

        DrawVignetteIfNeeded(g, ClientRectangle, 105);

        Theme.DrawSpaced(g, "EVA-00 // SETTINGS", Theme.SmallBold, Theme.Red, Metrics.P(36), Metrics.P(26), 2f);

        TextRenderer.DrawText(g, "Настройки", Theme.Display, new Point(Metrics.P(34), Metrics.P(38)),
            Theme.Ink, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

        Theme.DrawSpaced(g, "Интерфейс · Ввод · Внешний вид · Клавиши", Theme.SmallFont, Theme.Muted,
            Metrics.P(36), Metrics.P(96), 1.3f);

        using (var pen = new Pen(Theme.Line))
        {
            g.DrawLine(pen, Metrics.P(36), Metrics.P(116), width - Metrics.P(36), Metrics.P(116));
        }

        DrawSection(g, "Ввод", Metrics.P(118));
        DrawSection(g, "Задержка перед Enter, мс", _setDelay.Top - Metrics.P(22));
        DrawSection(g, "Проверка вставки", _setTestBox.Top - Metrics.P(22));
        DrawSection(g, "Внешний вид", Metrics.P(420));
        DrawSection(g, "Прозрачность окна, %", _setOpacity.Top - Metrics.P(22));
        DrawSection(g, "Горячие клавиши", Metrics.P(694));

        TextRenderer.DrawText(g,
            "Текст попадает в игру вставкой через буфер обмена (Ctrl+V). Roblox не принимает эмуляцию клавиатуры, поэтому работает только вставка.",
            Theme.SmallFont,
            new Rectangle(Metrics.P(36), _setStatus.Top + Metrics.P(24), Math.Max(Metrics.P(160), width - Metrics.P(80)), Metrics.P(44)),
            Theme.Muted, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);

        Ornaments.DrawRotatedSpaced(g, "設定 ・ SYSTEM CONFIG", Theme.JapanSmall, Color.FromArgb(120, Theme.Faint),
            width - Metrics.P(44), height - Metrics.P(40), -90f, 1.4f);

        if (_reiBody != null && width >= Metrics.P(540))
        {
            int bodyHeight = Metrics.P(190);
            int bodyWidth = (int)(bodyHeight * (_reiBody.Width / (float)_reiBody.Height));
            var bodyRect = new Rectangle(width - bodyWidth - Metrics.P(14), height - bodyHeight - Metrics.P(52), bodyWidth, bodyHeight);

            using var attributes = new System.Drawing.Imaging.ImageAttributes();
            var matrix = new System.Drawing.Imaging.ColorMatrix { Matrix33 = 0.10f };
            attributes.SetColorMatrix(matrix);
            g.DrawImage(_reiBody, bodyRect, 0, 0, _reiBody.Width, _reiBody.Height, GraphicsUnit.Pixel, attributes);
        }
    }
    private static void DrawSection(Graphics g, string text, int y)
    {
        Ornaments.DrawIcon(g, IconKind.Diamond, new Rectangle(Metrics.P(36), y + Metrics.P(4), Metrics.P(6), Metrics.P(6)), Theme.Red);
        Theme.DrawSpaced(g, text, Theme.SmallBold, Theme.Muted, Metrics.P(50), y, 1.2f);
    }

    private void ShowSettings(bool on)
    {
        if (on && _compact) SetCompactMode(false);

        if (on)
        {
            _setPreOpenChat.Checked = _settings.PreOpenChat;
            _setTopMost.Checked = _settings.TopMost;
            _setHotkeys.Checked = _settings.FavoriteHotkeys;
            _setSmooth.Checked = _settings.SmoothScroll;
            _setAscii.Checked = _settings.AsciiArt;
            _setOpacity.Value = Math.Clamp(_settings.Opacity, 60, 100);
            _setTransitions.Checked = _settings.Transitions;
            _setVignette.Checked = _settings.Vignette;
            _setDelay.Value = Math.Clamp(_settings.CharDelayMs, 0, 600);
            _setTestBox.Clear();
            _setStatus.Text = string.Empty;
        }

        if (on)
        {
            _settingsPanel.Visible = true;
            _settingsPanel.BringToFront();
            if (AnimationsOn) AnimateVeil(false);
        }
        else
        {
            _settingsPanel.Visible = false;
            if (AnimationsOn) AnimateVeil(false);
        }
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
        _settings.SmoothScroll = _setSmooth.Checked;
        _settings.Transitions = _setTransitions.Checked;
        _settings.Vignette = _setVignette.Checked;
        _settings.AsciiArt = _setAscii.Checked;
        _settings.CharDelayMs = _setDelay.Value;
        _settings.Opacity = _setOpacity.Value;
        Opacity = _settings.Opacity / 100.0;
        ApplyAnimationSettings();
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

    private bool AnimationsOn => _settings.Transitions;

    private void AnimateVeil(bool closing)
    {
        _veilClosing = closing;
        _veilAlpha = closing ? 0 : 255;
        _veil.Visible = true;
        _veil.BringToFront();
        _fxTimer.Interval = 16;
        _fxTimer.Start();
        FxTick();
    }

    private void FxTick()
    {
        bool dirty = false;

        if (_veil != null && (_veil.Visible || _veilAlpha > 0))
        {
            _veilAlpha += _veilClosing ? 26 : -26;
            if (_veilClosing)
            {
                if (_veilAlpha >= 255)
                {
                    _veilAlpha = 255;
                    if (_settingsPanel != null) _settingsPanel.Visible = false;
                    _veilClosing = false;
                }
            }
            else if (_veilAlpha <= 0)
            {
                _veilAlpha = 0;
                if (_veil.Visible) _veil.Visible = false;
            }

            _veil.Invalidate();
            dirty = true;
        }

        if (_list != null && _list.AnimOffset != 0)
        {
            _list.AnimOffset = Math.Abs(_list.AnimOffset) <= 2 ? 0 : _list.AnimOffset - Math.Sign(_list.AnimOffset) * 2;
            _list.Invalidate();
            dirty = true;
        }

        if (_fxHighlight > 0)
        {
            _fxHighlight = Math.Max(0, _fxHighlight - 0.035);
            if (_list != null) _list.Invalidate();
            dirty = true;
        }

        if (_fxPress > 0)
        {
            _fxPress = Math.Max(0, _fxPress - 0.08);
            _footer.Invalidate();
            dirty = true;
        }

        if (_fxFlash > 0)
        {
            _fxFlash = Math.Max(0, _fxFlash - 0.05);
            if (!_compact) _header.Invalidate();
            dirty = true;
        }

        if (_compactAnimating)
        {
            _compactProgress = Math.Min(1, _compactProgress + 0.12);
            double eased = 1 - Math.Pow(1 - _compactProgress, 3);
            int x = (int)(_compactFromLocation.X + (_compactToLocation.X - _compactFromLocation.X) * eased);
            int y = (int)(_compactFromLocation.Y + (_compactToLocation.Y - _compactFromLocation.Y) * eased);
            int w = (int)(_compactFromSize.Width + (_compactToSize.Width - _compactFromSize.Width) * eased);
            int h = (int)(_compactFromSize.Height + (_compactToSize.Height - _compactFromSize.Height) * eased);
            Bounds = new Rectangle(x, y, Math.Max(Metrics.P(200), w), Math.Max(Metrics.P(80), h));
            dirty = true;

            if (_compactProgress >= 1)
            {
                _compactAnimating = false;
                FinishCompactAnimation();
            }
        }

        if (!dirty && !AnimationsOn) _fxTimer.Interval = 60;
        else _fxTimer.Interval = 16;
    }

    private void StartCompactAnimation(Point toLocation, Size toSize)
    {
        _compactFromLocation = Location;
        _compactFromSize = Size;
        _compactToLocation = toLocation;
        _compactToSize = toSize;
        _compactProgress = 0;
        _compactAnimating = true;
        _fxTimer.Interval = 16;
    }

    private const string SearchPlaceholder = "Слово или описание";

    private string SearchQuery => _search.Text == SearchPlaceholder ? string.Empty : _search.Text.Trim();

    private WordEntry? CurrentEntry()
    {
        int index = _list.SelectedIndex;
        return index >= 0 && index < _list.Items.Count ? _list.Items[index] : null;
    }

    private void ShowToast(string text)
    {
        if (_toast == null) return;

        _toastText.Text = text;
        int width = TextRenderer.MeasureText(text, Theme.SmallFont).Width + Metrics.P(24);
        _toast.Size = new Size(Math.Max(Metrics.P(160), width), Metrics.P(36));
        _toast.Location = new Point(Metrics.P(32), ClientSize.Height - Metrics.P(24) - _toast.Height - Metrics.P(16));
        _toast.Visible = true;
        _toast.BringToFront();
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    private void UpdateHero()
    {
        if (_hero == null) return;
        WordEntry? entry = CurrentEntry();
        if (_heroInsert != null) _heroInsert.Enabled = entry != null;
        if (_heroFav != null)
        {
            _heroFav.Enabled = entry != null;
            _heroFav.Text = entry != null && _settings.IsFavorite(entry.Word) ? "В избранном  F1" : "Избранное  F1";
        }
        _hero.Invalidate();
        _artPanel?.Invalidate();
    }

    private void AsciiTick()
    {
        if (!_settings.AsciiArt) return;

        DateTime now = DateTime.UtcNow;
        bool changed = false;

        if (now >= _nextBlink)
        {
            _asciiBlink = true;
            _blinkUntil = now.AddMilliseconds(120);
            _nextBlink = now.AddSeconds(_rnd.Next(3, 8));
            changed = true;
        }
        else if (_asciiBlink && now >= _blinkUntil)
        {
            _asciiBlink = false;
            changed = true;
        }

        if (now >= _nextLook)
        {
            _asciiLook = _rnd.Next(-2, 3);
            _lookUntil = now.AddMilliseconds(_rnd.Next(700, 1500));
            _nextLook = now.AddSeconds(_rnd.Next(4, 9));
            changed = true;
        }
        else if (_asciiLook != 0 && now >= _lookUntil)
        {
            _asciiLook = 0;
            changed = true;
        }

        if (changed) _artPanel?.Invalidate();
    }

    private const int AsciiCols = 140;
    private const int AsciiRows = 84;
    private char[,]? _asciiGrid;
    private (int R0, int R1, int C0, int C1)[] _eyes = Array.Empty<(int, int, int, int)>();

    private char[,] BuildAsciiGrid(Bitmap src)
    {
        const string ramp = " .:-=+*#%@";
        var grid = new char[AsciiRows, AsciiCols];
        int sampleW = Math.Max(1, src.Width - 28);

        for (int r = 0; r < AsciiRows; r++)
        {
            for (int c = 0; c < AsciiCols; c++)
            {
                int sx = (int)((c + 0.5f) / AsciiCols * sampleW);
                int sy = (int)((r + 0.5f) / AsciiRows * src.Height);
                int alpha = src.GetPixel(Math.Clamp(sx, 0, sampleW - 1), sy).A;
                grid[r, c] = alpha < 45 ? ' ' : ramp[Math.Max(1, alpha * (ramp.Length - 1) / 255)];
            }
        }

        DetectEyes(grid);
        return grid;
    }

    // ищем глаза по самым длинным ярким горизонтальным участкам
    private void DetectEyes(char[,] grid)
    {
        var bestLeft = (Len: 0, R: -1, C0: 0, C1: 0);
        var bestRight = (Len: 0, R: -1, C0: 0, C1: 0);

        for (int r = 42; r <= 58; r++)
        {
            int c = 0;
            while (c < AsciiCols)
            {
                if ("*#%@".IndexOf(grid[r, c]) < 0) { c++; continue; }
                int start = c;
                while (c < AsciiCols && "*#%@".IndexOf(grid[r, c]) >= 0) c++;
                int len = c - start;
                if (len < 3) continue;

                if (start + len / 2 < 70)
                {
                    if (len > bestLeft.Len) bestLeft = (len, r, start, c - 1);
                }
                else if (len > bestRight.Len) bestRight = (len, r, start, c - 1);
            }
        }

        var eyes = new List<(int, int, int, int)>(2);
        if (bestLeft.R >= 0) eyes.Add((bestLeft.R - 2, bestLeft.R + 2, Math.Max(0, bestLeft.C0 - 1), Math.Min(AsciiCols - 1, bestLeft.C1 + 1)));
        if (bestRight.R >= 0) eyes.Add((bestRight.R - 2, bestRight.R + 2, Math.Max(0, bestRight.C0 - 1), Math.Min(AsciiCols - 1, bestRight.C1 + 1)));

        _eyes = eyes.Count > 0 ? eyes.ToArray() : new[] { (49, 54, 51, 64), (49, 53, 94, 106) };
    }

    private char EyeCell(char[,] art, int r, int c, int look, bool closed)
    {
        foreach ((int r0, int r1, int c0, int c1) in _eyes)
        {
            if (r < r0 || r > r1 || c < c0 || c > c1) continue;

            int mid = (r0 + r1) / 2;

            if (closed)
            {
                if (r < mid - 1 || r > mid + 1) return art[r, c];
                return r == mid ? '-' : ' ';
            }

            if (look != 0 && r >= mid - 1 && r <= mid + 1)
            {
                int shifted = c - look;
                return shifted >= c0 && shifted <= c1 ? art[r, shifted] : ' ';
            }

            return art[r, c];
        }

        return art[r, c];
    }

    private Bitmap? AsciiArt(int look, bool blink)
    {
        if (_reiFace is not Bitmap src) return null;

        _asciiGrid ??= BuildAsciiGrid(src);

        var key = (look, blink);
        if (_asciiCache.TryGetValue(key, out Bitmap? cached)) return cached;
        if (_asciiCache.Count > 8)
        {
            foreach (Bitmap old in _asciiCache.Values) old.Dispose();
            _asciiCache.Clear();
        }

        const int cellW = 5;
        const int cellH = 9;
        var bmp = new Bitmap(AsciiCols * cellW, AsciiRows * cellH);
        using (var g = Graphics.FromImage(bmp))
        using (var font = new Font("Consolas", 5.5f, FontStyle.Regular))
        using (var brush = new SolidBrush(Theme.Frost))
        {
            g.Clear(Theme.Night);
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.SingleBitPerPixelGridFit;

            for (int r = 0; r < AsciiRows; r++)
            {
                for (int c = 0; c < AsciiCols; c++)
                {
                    char ch = EyeCell(_asciiGrid, r, c, look, blink);
                    if (ch == ' ') continue;
                    g.DrawString(ch.ToString(), font, brush, c * cellW, r * cellH);
                }
            }
        }

        _asciiCache[key] = bmp;
        return bmp;
    }

    private void Art_Paint(object? sender, PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(Theme.Night);
        if (_reiFace == null) return;

        if (_settings.AsciiArt)
        {
            Bitmap? ascii = AsciiArt(_asciiLook, _asciiBlink);
            if (ascii == null) return;

            int ah = (int)(_artPanel.Height * 0.97);
            int aw = (int)(ah * (ascii.Width / (float)ascii.Height));
            int maxW = Math.Max(1, _artPanel.Width - Metrics.P(8));
            if (aw > maxW) { aw = maxW; ah = (int)(aw * (ascii.Height / (float)ascii.Width)); }
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.DrawImage(ascii, new Rectangle(_artPanel.Width - aw - Metrics.P(4), Metrics.P(6), aw, ah));
            return;
        }

        float opacity = SearchQuery.Length > 0 ? 0.35f : 1f;
        int height = (int)(_artPanel.Height * 0.98);
        int width = (int)(height * (_reiFace.Width / (float)_reiFace.Height));
        if (width > _artPanel.Width) { width = _artPanel.Width; height = (int)(width * (_reiFace.Height / (float)_reiFace.Width)); }

        var dest = new Rectangle(_artPanel.Width - width, Metrics.P(0), width, height);

        using (var attributes = new ImageAttributes())
        {
            var matrix = new ColorMatrix { Matrix33 = opacity };
            attributes.SetColorMatrix(matrix, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            int srcWidth = Math.Max(1, _reiFace.Width - 26);
            g.DrawImage(_reiFace, dest, 0, 0, srcWidth, _reiFace.Height, GraphicsUnit.Pixel, attributes);
        }

        int fadeW = Math.Max(Metrics.P(60), dest.Width / 3);
        for (int x = 0; x < fadeW; x++)
        {
            int alpha = (int)(255 * (1f - x / (float)fadeW));
            using var brush = new SolidBrush(Color.FromArgb(alpha, Theme.Night));
            g.FillRectangle(brush, dest.Left + x, dest.Top, 1, dest.Height);
        }

        int fadeRight = Math.Max(Metrics.P(24), dest.Width / 8);
        for (int x = 0; x < fadeRight; x++)
        {
            int alpha = (int)(255 * (1f - x / (float)fadeRight));
            using var brush = new SolidBrush(Color.FromArgb(alpha, Theme.Night));
            g.FillRectangle(brush, dest.Right - 1 - x, dest.Top, 1, dest.Height);
        }

        int fadeH = Math.Max(Metrics.P(40), dest.Height / 4);
        for (int y = 0; y < fadeH; y++)
        {
            int alpha = (int)(255 * (1f - y / (float)fadeH));
            using var brush = new SolidBrush(Color.FromArgb(alpha, Theme.Night));
            g.FillRectangle(brush, dest.Left, dest.Bottom - 1 - y, dest.Width, 1);
        }
    }

    private void Hero_Paint(object? sender, PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(Theme.Night);

        WordEntry? entry = CurrentEntry();
        if (entry == null) return;

        int top = Metrics.P(10);
        TextRenderer.DrawText(g, entry.Word, Theme.Hero, new Point(0, top), Theme.Frost,
            TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);

        int wordHeight = TextRenderer.MeasureText(g, entry.Word, Theme.Hero).Height;
        using (var line = new SolidBrush(Theme.Eye))
        {
            g.FillRectangle(line, 0, top + wordHeight + Metrics.P(4), Metrics.P(28), Metrics.P(3));
        }

        TextRenderer.DrawText(g, entry.Description, Theme.DescFont,
            new Point(0, top + wordHeight + Metrics.P(14)), Theme.Mist, TextFormatFlags.NoPrefix);
    }

    private void DrawVignetteIfNeeded(Graphics g, Rectangle rect, int alpha)
    {
        if (!_settings.Vignette) return;
        Theme.DrawVignette(g, rect, alpha);
    }

    private void ApplyAnimationSettings()
    {
        if (_list != null) _list.Smooth = _settings.SmoothScroll;
        RepaintAll();
    }

    private void RepaintAll()
    {
        foreach (Control control in Controls) control.Invalidate(true);
        _header.Invalidate();
        _footer.Invalidate();
        _sidebar.Invalidate();
        _listCard.Invalidate();
        _searchPanel.Invalidate();
        _list.Invalidate();
        _settingsPanel.Invalidate();
        _compactPanel.Invalidate();
        Invalidate(true);
        Update();
    }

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
                _list.ScrollByPixels((int)Math.Round(-delta * _list.RowHeight * 3 / 120.0));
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
            if (keyData == Keys.PageDown) _list.Page(1);
            else if (keyData == Keys.PageUp) _list.Page(-1);
            else if (keyData == Keys.Home) _list.GoHome();
            else _list.GoEnd();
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



            _reiFace?.Dispose();
            _reiBody?.Dispose();
            _cardEva?.Dispose();
            _nervEmblem?.Dispose();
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