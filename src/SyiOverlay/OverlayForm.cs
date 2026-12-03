using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SyiOverlay;

internal sealed class OverlayForm : Form
{
    private readonly List<WordEntry> _all;
    private readonly AppSettings _settings;
    private readonly string _settingsPath;

    private readonly BufferedListBox _list;
    private readonly TextBox _search;
    private readonly Label _status;
    private readonly Label _count;
    private readonly FlowLayoutPanel _sidebar = new();
    private readonly List<Button> _catButtons = new();
    private readonly System.Windows.Forms.Timer _targetTimer = new();
    private readonly System.Windows.Forms.Timer _statusTimer = new();
    private readonly System.Windows.Forms.Timer _topTimer = new();
    private readonly Button _enterToggle;
    private readonly Button _slashToggle;
    private readonly TableLayoutPanel _root;
    private Panel _compactPanel = null!;
    private TextBox _compactSearch = null!;
    private BufferedListBox _compactList = null!;

    private Panel _settingsPanel = null!;
    private CheckBox _setPreOpenChat = null!;
    private CheckBox _setTopMost = null!;
    private CheckBox _setHotkeys = null!;
    private NumericUpDown _setDelay = null!;
    private TextBox _setTestBox = null!;
    private Label _setStatus = null!;

    private readonly Image? _reiBanner;
    private readonly Image? _reiFigure;

    private string? _category;
    private bool _favoritesOnly;
    private bool _compact;
    private Rectangle _normalBounds;
    private IntPtr _lastTarget;
    private string _lastTargetName = string.Empty;
    private int _hoverIndex = -1;

    private const int HotkeyToggle = 1;
    private const int HotkeyCompact = 2;
    private const int HotkeyFavoriteBase = 10;

    protected override bool ShowWithoutActivation => true;

    public OverlayForm(List<WordEntry> all, AppSettings settings, string settingsPath)
    {
        _all = all;
        _settings = settings;
        _settingsPath = settingsPath;
        _reiBanner = LoadArt("rei_banner.png");
        _reiFigure = LoadArt("rei_figure.png");

        Text = "SYI Overlay — словарь Survive Your Ideas";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Size = new Size(Metrics.P(500), Metrics.P(760));
        MinimumSize = new Size(Metrics.P(430), Metrics.P(580));
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        KeyPreview = true;
        DoubleBuffered = true;
        Font = Theme.UiFont;
        AutoScaleMode = AutoScaleMode.None;

        Rectangle work = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1080);
        Location = settings.WindowX >= 0 && settings.WindowY >= 0
            ? new Point(settings.WindowX, settings.WindowY)
            : new Point(work.Right - Width - Metrics.P(28), work.Top + Metrics.P(56));

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 3,
            BackColor = Theme.Bg,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Metrics.P(126)));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, Metrics.P(160)));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, Metrics.P(48)));

        Panel header = BuildBanner();
        root.Controls.Add(header, 0, 0);
        root.SetColumnSpan(header, 2);

        var side = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Panel,
            Padding = new Padding(Metrics.P(9), Metrics.P(8), 0, Metrics.P(8))
        };
        _sidebar.Dock = DockStyle.Fill;
        _sidebar.FlowDirection = FlowDirection.TopDown;
        _sidebar.WrapContents = false;
        _sidebar.BackColor = Theme.Panel;
        _sidebar.AutoScroll = true;
        side.Controls.Add(_sidebar);
        root.Controls.Add(side, 0, 1);

        var content = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Theme.Bg,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        content.RowStyles.Add(new RowStyle(SizeType.Absolute, Metrics.P(46)));
        content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var searchWrap = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Theme.Bg,
            Padding = new Padding(Metrics.P(10), Metrics.P(8), Metrics.P(10), Metrics.P(6)),
            Margin = Padding.Empty
        };
        searchWrap.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Metrics.P(54)));
        searchWrap.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        searchWrap.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var searchCaption = new Label
        {
            Text = "ПОИСК",
            Dock = DockStyle.Fill,
            ForeColor = Theme.Accent,
            Font = Theme.SmallBoldFont,
            TextAlign = ContentAlignment.MiddleLeft
        };

        var searchBox = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Panel2,
            Padding = new Padding(Metrics.P(9), Metrics.P(6), Metrics.P(9), Metrics.P(5))
        };
        searchBox.Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.Line);
            e.Graphics.DrawRectangle(pen, 0, 0, searchBox.Width - 1, searchBox.Height - 1);
        };
        _search = new TextBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Panel2,
            ForeColor = Theme.Text,
            Font = new Font("Segoe UI", 9.75f)
        };
        _search.TextChanged += (_, _) => RebuildList();
        searchBox.Controls.Add(_search);

        searchWrap.Controls.Add(searchCaption, 0, 0);
        searchWrap.Controls.Add(searchBox, 1, 0);
        content.Controls.Add(searchWrap, 0, 0);

        _list = new BufferedListBox
        {
            Dock = DockStyle.Fill,
            DrawMode = DrawMode.OwnerDrawFixed,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Panel2,
            ForeColor = Theme.Text,
            IntegralHeight = false,
            Font = Theme.UiFont,
            ItemHeight = ItemHeightPx()
        };
        _list.DrawItem += List_DrawItem;
        _list.MouseMove += List_MouseMove;
        _list.MouseLeave += (_, _) => { _hoverIndex = -1; _list.Invalidate(); };
        _list.MouseUp += List_MouseUp;
        _list.KeyDown += List_KeyDown;
        _list.BeforeActivation += (_, _) => RefreshTargetFromForeground();
        content.Controls.Add(_list, 0, 1);
        root.Controls.Add(content, 1, 1);

        var footer = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Panel };

        _enterToggle = MakeToggle("ENTER", _settings.SendEnter, Metrics.P(64));
        _enterToggle.Location = new Point(Metrics.P(10), Metrics.P(11));
        _enterToggle.Click += (_, _) =>
        {
            _settings.SendEnter = !_settings.SendEnter;
            StyleToggle(_enterToggle, _settings.SendEnter);
            SaveSettings();
        };

        _slashToggle = MakeToggle("/", _settings.PrefixSlash, Metrics.P(34));
        _slashToggle.Location = new Point(Metrics.P(80), Metrics.P(11));
        _slashToggle.Click += (_, _) =>
        {
            _settings.PrefixSlash = !_settings.PrefixSlash;
            StyleToggle(_slashToggle, _settings.PrefixSlash);
            SaveSettings();
        };

        var gear = MakeGhostButton("⚙", Metrics.P(30));
        gear.Location = new Point(Metrics.P(120), Metrics.P(10));
        gear.Click += (_, _) => ShowSettings(true);

        _status = new Label
        {
            AutoEllipsis = true,
            ForeColor = Theme.Muted,
            Font = Theme.SmallFont,
            TextAlign = ContentAlignment.MiddleLeft,
            Location = new Point(Metrics.P(160), Metrics.P(13)),
            Size = new Size(Metrics.P(200), Metrics.P(22))
        };

        _count = new Label
        {
            ForeColor = Theme.Muted,
            Font = Theme.SmallFont,
            TextAlign = ContentAlignment.MiddleRight,
            Size = new Size(Metrics.P(54), Metrics.P(22)),
            Location = new Point(Metrics.P(300), Metrics.P(13))
        };

        footer.Controls.Add(_enterToggle);
        footer.Controls.Add(_slashToggle);
        footer.Controls.Add(gear);
        footer.Controls.Add(_status);
        footer.Controls.Add(_count);
        footer.Resize += (_, _) =>
        {
            _count.Location = new Point(footer.Width - Metrics.P(60), Metrics.P(13));
            _status.Width = Math.Max(Metrics.P(40), footer.Width - Metrics.P(160) - Metrics.P(68));
        };
        root.Controls.Add(footer, 0, 2);
        root.SetColumnSpan(footer, 2);

        Controls.Add(root);
        _root = root;
        BuildCompactPanel();
        BuildSettingsPanel();

        BuildSidebar();

        _targetTimer.Interval = 150;
        _targetTimer.Tick += (_, _) => TrackTarget();
        _targetTimer.Start();

        _statusTimer.Interval = 2600;
        _statusTimer.Tick += (_, _) =>
        {
            _statusTimer.Stop();
            ShowIdleStatus();
        };

        _topTimer.Interval = 1500;
        _topTimer.Tick += (_, _) => ForceTopMost();
        _topTimer.Start();

        UpdateToggles();
        ShowIdleStatus();
        RebuildList();
        UpdateCategoryButtons();
    }

    private static int ItemHeightPx()
    {
        int word = (int)Math.Ceiling(Theme.WordFont.GetHeight());
        int desc = (int)Math.Ceiling(Theme.DescFont.GetHeight());
        return Math.Max(Metrics.P(40), word + desc + Metrics.P(11));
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

    private Panel BuildBanner()
    {
        var banner = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Padding = Padding.Empty };

        var code = new Label
        {
            Text = "EVA-00 · WORD INDEX",
            Font = Theme.SmallBoldFont,
            ForeColor = Theme.AccentSoft,
            AutoSize = true,
            Location = new Point(Metrics.P(18), Metrics.P(14))
        };

        var title = new Label
        {
            Text = "SURVIVE YOUR IDEAS",
            Font = Theme.TitleFont,
            BackColor = Theme.Accent,
            ForeColor = Theme.White,
            TextAlign = ContentAlignment.MiddleCenter,
            AutoSize = false,
            Location = new Point(Metrics.P(18), Metrics.P(32)),
            Size = new Size(Metrics.P(214), Metrics.P(26))
        };

        var subtitle = new Label
        {
            Text = $"{_all.Count} слов · клик по слову = ввод",
            Font = Theme.SmallFont,
            ForeColor = Theme.Muted,
            AutoSize = true,
            Location = new Point(Metrics.P(18), Metrics.P(68))
        };

        var hints = new Label
        {
            Text = "F8 скрыть · F9 поиск · F1–F4 избранное",
            Font = Theme.SmallFont,
            ForeColor = Theme.Dim,
            AutoSize = true,
            Location = new Point(Metrics.P(18), Metrics.P(84))
        };

        var compact = MakePageButton("▭", Metrics.P(28), Metrics.P(24));
        var min = MakePageButton("—", Metrics.P(28), Metrics.P(24));
        var close = MakePageButton("✕", Metrics.P(28), Metrics.P(24));

        banner.Controls.Add(code);
        banner.Controls.Add(title);
        banner.Controls.Add(subtitle);
        banner.Controls.Add(hints);
        banner.Controls.Add(compact);
        banner.Controls.Add(min);
        banner.Controls.Add(close);

        banner.Paint += (_, e) =>
        {
            if (_reiBanner != null)
            {
                int artHeight = Metrics.P(250);
                int artWidth = (int)(artHeight * (_reiBanner.Width / (float)_reiBanner.Height));
                e.Graphics.DrawImage(_reiBanner,
                    new Rectangle(banner.Width - artWidth - Metrics.P(16), -Metrics.P(6), artWidth, artHeight));
            }

            using var pen = new Pen(Theme.Line);
            e.Graphics.DrawLine(pen, Metrics.P(18), banner.Height - 1, banner.Width - Metrics.P(18), banner.Height - 1);
        };

        banner.Resize += (_, _) =>
        {
            close.Location = new Point(banner.Width - close.Width - Metrics.P(12), Metrics.P(10));
            min.Location = new Point(close.Location.X - min.Width - Metrics.P(6), Metrics.P(10));
            compact.Location = new Point(min.Location.X - compact.Width - Metrics.P(6), Metrics.P(10));
        };

        close.Click += (_, _) => Close();
        min.Click += (_, _) => WindowState = FormWindowState.Minimized;
        compact.Click += (_, _) => SetCompactMode(!_compact);

        void Drag(object? s, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                Native.ReleaseCapture();
                Native.SendMessage(Handle, Native.WM_NCLBUTTONDOWN, (IntPtr)Native.HTCAPTION, IntPtr.Zero);
            }
        }

        banner.MouseDown += Drag;
        title.MouseDown += Drag;
        subtitle.MouseDown += Drag;
        hints.MouseDown += Drag;
        code.MouseDown += Drag;
        return banner;
    }

    private static Button MakePageButton(string text, int width, int height)
    {
        var b = new Button
        {
            Text = text,
            Width = width,
            Height = height,
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Panel2,
            ForeColor = Theme.Text,
            Font = Theme.UiFont,
            Cursor = Cursors.Hand,
            TabStop = false
        };
        b.FlatAppearance.BorderSize = 1;
        b.FlatAppearance.BorderColor = Theme.Line;
        b.FlatAppearance.MouseOverBackColor = Theme.Hover;
        b.FlatAppearance.MouseDownBackColor = Theme.Selected;
        return b;
    }

    private static Button MakeGhostButton(string text, int width)
    {
        var b = new Button
        {
            Text = text,
            Width = width,
            Height = Metrics.P(30),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.Transparent,
            ForeColor = Theme.Muted,
            Font = Theme.UiFont,
            Cursor = Cursors.Hand,
            TabStop = false
        };
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = Theme.Panel2;
        b.FlatAppearance.MouseDownBackColor = Theme.Selected;
        return b;
    }

    private static Button MakeToggle(string text, bool on, int width)
    {
        var b = new Button
        {
            Text = text,
            Width = width,
            Height = Metrics.P(26),
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 7.75f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            TabStop = false
        };
        b.FlatAppearance.BorderSize = 1;
        b.FlatAppearance.BorderColor = Theme.Line;
        b.FlatAppearance.MouseOverBackColor = Theme.Hover;
        b.FlatAppearance.MouseDownBackColor = Theme.Selected;
        StyleToggle(b, on);
        return b;
    }

    private static void StyleToggle(Button b, bool on)
    {
        b.BackColor = on ? Theme.Accent : Theme.Panel2;
        b.ForeColor = on ? Theme.White : Theme.Muted;
    }

    private void UpdateToggles()
    {
        StyleToggle(_enterToggle, _settings.SendEnter);
        StyleToggle(_slashToggle, _settings.PrefixSlash);
    }

    private void BuildSidebar()
    {
        AddCategoryButton("ВСЕ", null, false);
        AddCategoryButton("★", "★FAV", true);

        foreach (string category in _all.Select(w => w.Category).Distinct())
        {
            AddCategoryButton(Pretty(category), category, false);
        }
    }

    private void AddCategoryButton(string label, string? key, bool favorites)
    {
        var b = new Button
        {
            Text = label,
            Width = Metrics.P(107),
            Height = Metrics.P(29),
            Margin = new Padding(0, 0, 0, Metrics.P(3)),
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Panel,
            ForeColor = Theme.Muted,
            Font = Theme.SmallFont,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(Metrics.P(8), 0, 0, 0),
            Cursor = Cursors.Hand,
            TabStop = false,
            Tag = key ?? "ALL"
        };
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = Theme.Hover;
        b.FlatAppearance.MouseDownBackColor = Theme.Selected;
        b.Paint += (_, e) =>
        {
            if (b.BackColor != Theme.Panel2) return;
            using var brush = new SolidBrush(Theme.Accent);
            e.Graphics.FillRectangle(brush, 0, 0, Metrics.P(3), b.Height);
        };
        b.Click += (_, _) =>
        {
            _favoritesOnly = favorites;
            _category = favorites ? null : key;
            UpdateCategoryButtons();
            _list.TopIndex = 0;
            RebuildList();
        };
        _catButtons.Add(b);
        _sidebar.Controls.Add(b);
    }

    private void UpdateCategoryButtons()
    {
        foreach (Button b in _catButtons)
        {
            bool active = b.Tag?.ToString() == "★FAV"
                ? _favoritesOnly
                : !_favoritesOnly && b.Tag?.ToString() == (_category ?? "ALL");
            b.BackColor = active ? Theme.Panel2 : Theme.Panel;
            b.ForeColor = active ? Theme.Accent : Theme.Muted;
            b.Invalidate();
        }
    }

    private static string Pretty(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        return char.ToUpper(s[0]) + s[1..].ToLowerInvariant();
    }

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
        _count.Text = items.Count == _all.Count ? items.Count.ToString() : $"{items.Count}/{_all.Count}";
    }

    private void List_DrawItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _list.Items.Count) return;
        if (_list.Items[e.Index] is not WordEntry entry) return;

        bool selected = (e.State & DrawItemState.Selected) != 0;
        DrawRow(e.Graphics, e.Bounds, entry, selected, e.Index == _hoverIndex);
    }

    private void CompactList_DrawItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _compactList.Items.Count) return;
        if (_compactList.Items[e.Index] is not WordEntry entry) return;

        bool selected = (e.State & DrawItemState.Selected) != 0;
        DrawRow(e.Graphics, e.Bounds, entry, selected, false);
    }

    private void DrawRow(Graphics g, Rectangle bounds, WordEntry entry, bool selected, bool hover)
    {
        Color back = selected ? Theme.Selected : (hover ? Theme.Hover : Theme.Panel2);
        using (var brush = new SolidBrush(back))
        {
            g.FillRectangle(brush, bounds);
        }

        if (selected)
        {
            using var accentBrush = new SolidBrush(Theme.Accent);
            g.FillRectangle(accentBrush, bounds.Left, bounds.Top, Metrics.P(3), bounds.Height);
        }

        using (var pen = new Pen(Theme.Line))
        {
            g.DrawLine(pen, bounds.Left + Metrics.P(12), bounds.Bottom - 1, bounds.Right - Metrics.P(12), bounds.Bottom - 1);
        }

        int left = bounds.Left + Metrics.P(15);
        int right = bounds.Right - Metrics.P(10);
        int top = bounds.Top + Metrics.P(3);
        int wordHeight = (int)Math.Ceiling(Theme.WordFont.GetHeight());
        int descHeight = (int)Math.Ceiling(Theme.DescFont.GetHeight());

        bool isFavorite = _settings.IsFavorite(entry.Word);
        int favoriteIndex = isFavorite && _settings.FavoriteHotkeys ? _settings.Favorites.IndexOf(entry.Word) : -1;
        bool hasBadge = favoriteIndex >= 0 && favoriteIndex < 4;

        int reserve = Metrics.P(2);
        if (isFavorite) reserve += Metrics.P(16);
        if (hasBadge) reserve += Metrics.P(28);

        var wordRect = new Rectangle(left, top, Math.Max(Metrics.P(10), right - left - reserve), wordHeight);
        var descRect = new Rectangle(left, top + wordHeight, Math.Max(Metrics.P(10), right - left - Metrics.P(2)), descHeight);

        TextRenderer.DrawText(g, entry.Word, Theme.WordFont, wordRect,
            entry.IsMeta ? Theme.Accent : Theme.Text,
            TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

        TextRenderer.DrawText(g, entry.Description, Theme.DescFont, descRect, Theme.Muted,
            TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

        int x = right;
        if (isFavorite)
        {
            x -= Metrics.P(16);
            TextRenderer.DrawText(g, "★", Theme.StarFont,
                new Rectangle(x, top, Metrics.P(16), wordHeight), Theme.Star, TextFormatFlags.Left);
        }

        if (hasBadge)
        {
            x -= Metrics.P(28);
            var badgeRect = new Rectangle(x, top, Metrics.P(24), wordHeight);
            using var path = RoundedRect(badgeRect, Metrics.P(4));
            using var badgeBrush = new SolidBrush(Color.FromArgb(233, 225, 244));
            g.FillPath(badgeBrush, path);
            TextRenderer.DrawText(g, "F" + (favoriteIndex + 1), Theme.SmallBoldFont, badgeRect, Theme.Accent,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }

    private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
    {
        int d = Math.Max(1, radius) * 2;
        var path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private void List_MouseMove(object? sender, MouseEventArgs e)
    {
        int index = _list.IndexFromPoint(e.Location);
        if (index != _hoverIndex)
        {
            _hoverIndex = index;
            _list.Invalidate();
        }
    }

    private void List_MouseUp(object? sender, MouseEventArgs e)
    {
        int index = _list.IndexFromPoint(e.Location);
        if (index < 0 || index >= _list.Items.Count) return;
        if (_list.Items[index] is not WordEntry entry) return;

        if (e.Button == MouseButtons.Right)
        {
            _settings.ToggleFavorite(entry.Word);
            SaveSettings();
            RegisterFavoriteHotkeys();
            _list.Invalidate();
            if (_favoritesOnly) RebuildList();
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

    // ================= компактный режим «только поиск» =================

    private void BuildCompactPanel()
    {
        _compactPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Bg,
            Padding = new Padding(Metrics.P(8)),
            Visible = false
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Theme.Bg,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, Metrics.P(46)));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, Metrics.P(18)));

        var box = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Panel2,
            Padding = new Padding(Metrics.P(10), Metrics.P(9), Metrics.P(10), Metrics.P(6)),
            Margin = Padding.Empty
        };
        box.Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.Line);
            e.Graphics.DrawRectangle(pen, 0, 0, box.Width - 1, box.Height - 1);
        };

        _compactSearch = new TextBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Panel2,
            ForeColor = Theme.Text,
            Font = new Font("Segoe UI", 12f),
            PlaceholderText = "начните вводить слово…"
        };
        _compactSearch.TextChanged += (_, _) => UpdateCompactMatches();
        _compactSearch.KeyDown += CompactSearch_KeyDown;
        box.Controls.Add(_compactSearch);

        _compactList = new BufferedListBox
        {
            Dock = DockStyle.Fill,
            DrawMode = DrawMode.OwnerDrawFixed,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Panel2,
            ForeColor = Theme.Text,
            IntegralHeight = false,
            Font = Theme.UiFont,
            ItemHeight = ItemHeightPx(),
            Visible = false
        };
        _compactList.DrawItem += CompactList_DrawItem;
        _compactList.MouseUp += CompactList_MouseUp;
        _compactList.BeforeActivation += (_, _) => RefreshTargetFromForeground();

        var hint = new Label
        {
            Text = "Enter — ввести · ↑↓ — выбор · Esc — обычный вид",
            Dock = DockStyle.Fill,
            ForeColor = Theme.Dim,
            Font = Theme.SmallFont,
            TextAlign = ContentAlignment.MiddleLeft
        };

        layout.Controls.Add(box, 0, 0);
        layout.Controls.Add(_compactList, 0, 1);
        layout.Controls.Add(hint, 0, 2);
        _compactPanel.Controls.Add(layout);
        _compactPanel.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            Native.ReleaseCapture();
            Native.SendMessage(Handle, Native.WM_NCLBUTTONDOWN, (IntPtr)Native.HTCAPTION, IntPtr.Zero);
        };

        Controls.Add(_compactPanel);
    }

    private void SetCompactMode(bool on)
    {
        if (_compact == on) return;
        if (_compactPanel == null) return;

        _compact = on;

        if (on)
        {
            _settingsPanel.Visible = false;
            _normalBounds = Bounds;
            _root.Visible = false;
            _compactPanel.Visible = true;
            MinimumSize = Size.Empty;

            var work = Screen.FromControl(this).WorkingArea;
            Width = Metrics.P(440);
            Height = Metrics.P(82);
            Location = new Point(
                work.Left + Math.Max(0, (work.Width - Width) / 2),
                work.Top + Math.Max(0, work.Height / 4));

            _compactSearch.Clear();
            UpdateCompactMatches();
            ForceTopMost();
            RaiseOverlay();
            Activate();
            _compactSearch.Focus();
        }
        else
        {
            _compactPanel.Visible = false;
            _root.Visible = true;
            MinimumSize = new Size(Metrics.P(420), Metrics.P(500));
            Bounds = _normalBounds;
            _compactSearch.Clear();
            ForceTopMost();
            RaiseOverlay();
        }
    }

    private void UpdateCompactMatches()
    {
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

            if (starts.Count > 0)
            {
                items = starts;
            }
            else
            {
                items = _all
                    .Where(w => w.Word.Contains(query, StringComparison.OrdinalIgnoreCase))
                    .Take(7)
                    .ToList();
            }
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

        int height = Metrics.P(82) + (items.Count > 0 ? items.Count * _compactList.ItemHeight + Metrics.P(4) : 0);
        Rectangle work = Screen.FromControl(this).WorkingArea;
        Height = Math.Min(height, Math.Max(Metrics.P(82), work.Bottom - Top - Metrics.P(12)));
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

    private void CompactList_MouseUp(object? sender, MouseEventArgs e)
    {
        int index = _compactList.IndexFromPoint(e.Location);
        if (index < 0 || index >= _compactList.Items.Count) return;
        if (_compactList.Items[index] is not WordEntry entry) return;

        _ = SendWordAsync(entry);
        _compactSearch.Clear();
    }

    // ================= горячие клавиши =================

    private void RegisterFavoriteHotkeys()
    {
        if (!IsHandleCreated) return;

        for (int i = 0; i < 4; i++)
        {
            Native.UnregisterHotKey(Handle, HotkeyFavoriteBase + i);
        }

        if (!_settings.FavoriteHotkeys) return;

        int count = Math.Min(4, _settings.Favorites.Count);
        for (int i = 0; i < count; i++)
        {
            Native.RegisterHotKey(Handle, HotkeyFavoriteBase + i, 0, (uint)(Native.VK_F1 + i));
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

    /// <summary>Перед отправкой по горячей клавише берём окно, которое сейчас в фокусе.</summary>
    private void RefreshTargetFromForeground()
    {
        IntPtr foreground = Native.GetForegroundWindow();
        if (foreground == IntPtr.Zero || foreground == Handle) return;

        Native.GetWindowThreadProcessId(foreground, out uint pid);
        if (pid == (uint)Environment.ProcessId) return;

        _lastTarget = foreground;
        _lastTargetName = DescribeProcess(pid);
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

    private async Task SendWordAsync(WordEntry entry)
    {
        IntPtr target = _lastTarget;
        if (target == IntPtr.Zero || target == Handle)
        {
            SetStatus("сначала откройте окно игры", true);
            return;
        }

        try
        {
            if (!Native.IsWindow(target))
            {
                _lastTarget = IntPtr.Zero;
                SetStatus("окно-цель закрыто — откройте игру", true);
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

            if (pasted)
            {
                SetStatus($"→ {entry.Word} · {_lastTargetName} · буфер");
            }
            else
            {
                SetStatus("буфер обмена занят другой программой", true);
            }
        }
        catch (Exception ex)
        {
            SetStatus("ошибка ввода: " + ex.Message, true);
        }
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

    private static string DescribeProcess(uint pid)
    {
        try
        {
            using Process process = Process.GetProcessById((int)pid);
            string name = process.ProcessName;
            return name.Length > 22 ? name[..22] + "…" : name;
        }
        catch
        {
            return "окно";
        }
    }

    private void SetStatus(string text, bool error = false)
    {
        _status.Text = text;
        _status.ForeColor = error ? Color.FromArgb(178, 58, 72) : Theme.Accent;
        _statusTimer.Stop();
        _statusTimer.Start();
    }

    private void ShowIdleStatus()
    {
        _status.Text = _lastTarget == IntPtr.Zero ? "цель: откройте игру" : "цель: " + _lastTargetName;
        _status.ForeColor = Theme.Dim;
    }

    private void ForceTopMost()
    {
        if (!_settings.TopMost || !IsHandleCreated || !Visible) return;

        bool alreadyTopMost = (Native.GetWindowLong(Handle, -20) & 0x8) != 0;
        if (!alreadyTopMost)
        {
            // Сброс и повторная установка через свойство WinForms — надёжнее прямого SetWindowPos
            TopMost = false;
            TopMost = true;
        }
    }

    /// <summary>Поднять окно наверх в полосе topmost (по F8 и после показа).</summary>
    private void RaiseOverlay()
    {
        if (!_settings.TopMost || !IsHandleCreated || !Visible) return;
        TopMost = false;
        TopMost = true;
        Native.BringWindowToTop(Handle);
    }

    private void SaveSettings() => _settings.Save(_settingsPath);

    // ================= настройки внутри окна =================

    private void BuildSettingsPanel()
    {
        _settingsPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Bg,
            Visible = false
        };

        int x = Metrics.P(18);
        int y = Metrics.P(16);

        var title = new Label
        {
            Text = "НАСТРОЙКИ",
            Font = Theme.TitleFont,
            ForeColor = Theme.Accent,
            AutoSize = true,
            Location = new Point(x, y)
        };

        var hint = new Label
        {
            Text = "Изменения применятся после «Сохранить».",
            Font = Theme.SmallFont,
            ForeColor = Theme.Dim,
            AutoSize = true,
            Location = new Point(x, y + Metrics.P(24))
        };

        var back = MakePageButton("← Назад", Metrics.P(92), Metrics.P(28));
        back.Click += (_, _) => ShowSettings(false);

        _setPreOpenChat = MakeSettingCheck("Нажимать Enter перед словом (открыть чат)", new Point(x, y + Metrics.P(58)));
        _setTopMost = MakeSettingCheck("Держать окно поверх всех окон", new Point(x, y + Metrics.P(90)));
        _setHotkeys = MakeSettingCheck("Горячие клавиши F1–F4 для избранного", new Point(x, y + Metrics.P(122)));

        var delayLabel = new Label
        {
            Text = "Задержка перед Enter, мс:",
            ForeColor = Theme.Muted,
            Font = Theme.UiFont,
            AutoSize = true,
            Location = new Point(x, y + Metrics.P(168))
        };

        _setDelay = new NumericUpDown
        {
            Minimum = 0,
            Maximum = 600,
            Width = Metrics.P(64),
            Height = Metrics.P(24),
            BackColor = Theme.Panel2,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            Font = Theme.UiFont,
            Location = new Point(x + Metrics.P(250), y + Metrics.P(164))
        };

        var testLabel = new Label
        {
            Text = "Проверка ввода: нажмите кнопку и посмотрите на поле ниже.",
            ForeColor = Theme.Muted,
            Font = Theme.SmallFont,
            AutoSize = true,
            Location = new Point(x, y + Metrics.P(204))
        };

        _setTestBox = new TextBox
        {
            BackColor = Theme.Panel2,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Consolas", 10f),
            Location = new Point(x, y + Metrics.P(226)),
            Width = Metrics.P(420),
            Height = Metrics.P(26)
        };

        var testButton = new Button
        {
            Text = "Напечатать тест",
            Location = new Point(x, y + Metrics.P(262)),
            Size = new Size(Metrics.P(150), Metrics.P(28)),
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Panel2,
            ForeColor = Theme.Text,
            Font = Theme.SmallFont,
            Cursor = Cursors.Hand
        };
        testButton.FlatAppearance.BorderSize = 1;
        testButton.FlatAppearance.BorderColor = Theme.Line;
        testButton.FlatAppearance.MouseOverBackColor = Theme.Hover;
        testButton.Click += async (_, _) =>
        {
            _setTestBox.Clear();
            _setTestBox.Focus();
            await Task.Delay(400);
            bool ok = Native.PasteText("nuke tank 123");
            _setStatus.Text = ok ? "ввод через буфер работает" : "не удалось вставить текст";
            _setStatus.ForeColor = ok ? Theme.Accent : Color.FromArgb(178, 58, 72);
        };

        _setStatus = new Label
        {
            Text = string.Empty,
            ForeColor = Theme.Dim,
            Font = Theme.SmallFont,
            AutoSize = true,
            Location = new Point(x + Metrics.P(162), y + Metrics.P(268))
        };

        var reset = new Button
        {
            Text = "Сбросить избранное",
            Location = new Point(x, y + Metrics.P(310)),
            Size = new Size(Metrics.P(180), Metrics.P(28)),
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Panel2,
            ForeColor = Theme.Muted,
            Font = Theme.SmallFont,
            Cursor = Cursors.Hand
        };
        reset.FlatAppearance.BorderSize = 1;
        reset.FlatAppearance.BorderColor = Theme.Line;
        reset.FlatAppearance.MouseOverBackColor = Theme.Hover;
        reset.Click += (_, _) =>
        {
            _settings.Favorites.Clear();
            SaveSettings();
            RegisterFavoriteHotkeys();
            _list.Invalidate();
            SetSettingsStatus("избранное очищено");
        };

        var save = new Button
        {
            Text = "Сохранить",
            Size = new Size(Metrics.P(130), Metrics.P(30)),
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Accent,
            ForeColor = Theme.White,
            Font = Theme.UiFont,
            Cursor = Cursors.Hand
        };
        save.FlatAppearance.BorderSize = 0;
        save.Click += (_, _) => SaveSettingsFromControls();

        var close = MakePageButton("×", Metrics.P(28), Metrics.P(28));
        close.Visible = false;
        close.Click += (_, _) => Close();

        _settingsPanel.Controls.AddRange(new Control[]
        {
            title, hint, back, _setPreOpenChat, _setTopMost, _setHotkeys,
            delayLabel, _setDelay, testLabel, _setTestBox, testButton, _setStatus, reset, save, close
        });

        _settingsPanel.Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.Line);
            e.Graphics.DrawLine(pen, Metrics.P(18), y + Metrics.P(46), _settingsPanel.Width - Metrics.P(18), y + Metrics.P(46));

            if (_reiFigure == null) return;

            int height = Metrics.P(430);
            int width = (int)(height * (_reiFigure.Width / (float)_reiFigure.Height));
            var rect = new Rectangle(
                _settingsPanel.Width - width - Metrics.P(4),
                _settingsPanel.Height - height + Metrics.P(60),
                width,
                height);

            using var attributes = new System.Drawing.Imaging.ImageAttributes();
            var matrix = new System.Drawing.Imaging.ColorMatrix { Matrix33 = 0.32f };
            attributes.SetColorMatrix(matrix);
            e.Graphics.DrawImage(_reiFigure, rect, 0, 0, _reiFigure.Width, _reiFigure.Height,
                GraphicsUnit.Pixel, attributes);

            // мягкое растворение верхнего края, чтобы фигура не обрывалась линией
            var fadeRect = new Rectangle(rect.X - Metrics.P(6), rect.Y, rect.Width + Metrics.P(12), Metrics.P(150));
            using var fade = new System.Drawing.Drawing2D.LinearGradientBrush(
                fadeRect, Theme.Bg, Color.FromArgb(0, Theme.Bg), System.Drawing.Drawing2D.LinearGradientMode.Vertical);
            e.Graphics.FillRectangle(fade, fadeRect);
        };

        _settingsPanel.Resize += (_, _) =>
        {
            int width = _settingsPanel.ClientSize.Width;
            back.Location = new Point(width - back.Width - Metrics.P(18), y);
            close.Location = new Point(width - close.Width - Metrics.P(18), y + Metrics.P(34));
            _setTestBox.Width = Math.Max(Metrics.P(120), width - x * 2 - Metrics.P(120));
            _setDelay.Location = new Point(width - _setDelay.Width - Metrics.P(18), y + Metrics.P(164));
            save.Location = new Point(width - save.Width - Metrics.P(18), y + Metrics.P(308));
            _settingsPanel.Invalidate();
        };

        Controls.Add(_settingsPanel);
    }

    private CheckBox MakeSettingCheck(string text, Point location)
    {
        return new CheckBox
        {
            Text = text,
            Location = location,
            Size = new Size(Metrics.P(430), Metrics.P(24)),
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Bg,
            ForeColor = Theme.Text,
            Font = Theme.UiFont
        };
    }

    private void SetSettingsStatus(string text)
    {
        _setStatus.Text = text;
        _setStatus.ForeColor = Theme.AccentSoft;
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
        _root.Visible = !on && !_compact;
        if (!on) ForceTopMost();
    }

    private void SaveSettingsFromControls()
    {
        _settings.PreOpenChat = _setPreOpenChat.Checked;
        _settings.TopMost = _setTopMost.Checked;
        _settings.FavoriteHotkeys = _setHotkeys.Checked;
        _settings.CharDelayMs = (int)_setDelay.Value;
        SaveSettings();
        UpdateToggles();
        RegisterFavoriteHotkeys();
        RebuildList();
        ShowSettings(false);
        ForceTopMost();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        ForceTopMost();
        RaiseOverlay();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Native.RegisterHotKey(Handle, HotkeyToggle, 0, Native.VK_F8);
        Native.RegisterHotKey(Handle, HotkeyCompact, 0, Native.VK_F9);
        RegisterFavoriteHotkeys();
        Native.RoundCorners(Handle, false);
        ForceTopMost();
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        Native.UnregisterHotKey(Handle, HotkeyToggle);
        Native.UnregisterHotKey(Handle, HotkeyCompact);
        for (int i = 0; i < 4; i++) Native.UnregisterHotKey(Handle, HotkeyFavoriteBase + i);
        base.OnHandleDestroyed(e);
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

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        Rectangle bounds = _compact ? _normalBounds : Bounds;
        _settings.WindowX = bounds.X;
        _settings.WindowY = bounds.Y;
        _settings.Save(_settingsPath);
        base.OnFormClosing(e);
    }
}
