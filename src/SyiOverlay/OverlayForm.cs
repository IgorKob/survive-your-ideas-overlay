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
    private CheckBox _setClipboard = null!;
    private CheckBox _setPreOpenChat = null!;
    private CheckBox _setTopMost = null!;
    private CheckBox _setHotkeys = null!;
    private NumericUpDown _setDelay = null!;
    private TextBox _setTestBox = null!;
    private Label _setStatus = null!;
    private readonly List<Button> _methodButtons = new();
    private string _inputMethod = "auto";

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

        Text = "SYI Overlay — словарь Survive Your Ideas";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Size = new Size(Metrics.P(492), Metrics.P(672));
        MinimumSize = new Size(Metrics.P(420), Metrics.P(500));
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
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, Metrics.P(48)));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, Metrics.P(48)));

        Panel header = BuildHeader();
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
            ForeColor = Theme.Dim,
            Font = new Font("Segoe UI", 7.75f, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        };

        var searchBox = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Panel2,
            Padding = new Padding(Metrics.P(9), Metrics.P(6), Metrics.P(9), Metrics.P(5))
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
            BackColor = Theme.Bg,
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
            ForeColor = Theme.Dim,
            Font = Theme.SmallFont,
            TextAlign = ContentAlignment.MiddleLeft,
            Location = new Point(Metrics.P(160), Metrics.P(13)),
            Size = new Size(Metrics.P(200), Metrics.P(22))
        };

        _count = new Label
        {
            ForeColor = Theme.Dim,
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

    private Panel BuildHeader()
    {
        var header = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Padding = Padding.Empty };

        var title = new Label
        {
            Text = "SURVIVE YOUR IDEAS",
            Font = Theme.TitleFont,
            ForeColor = Theme.Accent,
            AutoSize = false,
            Location = new Point(Metrics.P(14), Metrics.P(7)),
            Size = new Size(Metrics.P(250), Metrics.P(18))
        };
        var subtitle = new Label
        {
            Text = $"{_all.Count} слов · F8 скрыть · F9 поиск",
            Font = Theme.SmallFont,
            ForeColor = Theme.Dim,
            AutoSize = false,
            Location = new Point(Metrics.P(14), Metrics.P(25)),
            Size = new Size(Metrics.P(320), Metrics.P(16))
        };

        var compact = MakeGhostButton("▭", Metrics.P(32));
        var close = MakeGhostButton("✕", Metrics.P(32));
        var min = MakeGhostButton("—", Metrics.P(32));

        header.Controls.Add(title);
        header.Controls.Add(subtitle);
        header.Controls.Add(compact);
        header.Controls.Add(min);
        header.Controls.Add(close);

        header.Resize += (_, _) =>
        {
            close.Location = new Point(header.Width - close.Width - Metrics.P(8), Metrics.P(8));
            min.Location = new Point(close.Location.X - min.Width - Metrics.P(4), Metrics.P(8));
            compact.Location = new Point(min.Location.X - compact.Width - Metrics.P(4), Metrics.P(8));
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

        header.MouseDown += Drag;
        title.MouseDown += Drag;
        subtitle.MouseDown += Drag;
        return header;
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
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = Theme.Panel2;
        b.FlatAppearance.MouseDownBackColor = Theme.Selected;
        StyleToggle(b, on);
        return b;
    }

    private static void StyleToggle(Button b, bool on)
    {
        b.BackColor = on ? Color.FromArgb(45, 58, 108) : Theme.Panel2;
        b.ForeColor = on ? Theme.AccentSoft : Theme.Dim;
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
        b.FlatAppearance.MouseOverBackColor = Theme.Panel2;
        b.FlatAppearance.MouseDownBackColor = Theme.Selected;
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
            b.BackColor = active ? Theme.Selected : Theme.Panel;
            b.ForeColor = active ? Theme.Text : Theme.Muted;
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
        Color back = selected ? Theme.Selected : (hover ? Theme.Hover : Theme.Bg);
        using (var brush = new SolidBrush(back))
        {
            g.FillRectangle(brush, bounds);
        }

        using (var pen = new Pen(Theme.Line))
        {
            g.DrawLine(pen, bounds.Left + Metrics.P(12), bounds.Bottom - 1, bounds.Right - Metrics.P(12), bounds.Bottom - 1);
        }

        int left = bounds.Left + Metrics.P(13);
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
            entry.IsMeta ? Theme.AccentSoft : Theme.Text,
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
            using var badgeBrush = new SolidBrush(Theme.Panel2);
            g.FillPath(badgeBrush, path);
            TextRenderer.DrawText(g, "F" + (favoriteIndex + 1), Theme.SmallFont, badgeRect, Theme.AccentSoft,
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
            BackColor = Theme.Bg,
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
        if (_settings.ClipboardMode)
        {
            try
            {
                Clipboard.SetText(entry.Word);
                SetStatus("скопировано: " + entry.Word);
            }
            catch (Exception ex)
            {
                SetStatus("буфер обмена недоступен: " + ex.Message, true);
            }
            return;
        }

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
            string method = EffectiveMethod();
            int sent = TypeTextByMethod(text, method);

            if (_settings.SendEnter)
            {
                await Task.Delay(method == "paste" ? 180 : 40);
                Native.PressEnter();
            }

            if (sent > 0)
            {
                SetStatus($"→ {entry.Word} · {_lastTargetName} · {MethodLabel(method)}");
            }
            else
            {
                SetStatus("ввод заблокирован — попробуйте «Буфер» в настройках", true);
            }
        }
        catch (Exception ex)
        {
            SetStatus("ошибка ввода: " + ex.Message, true);
        }
    }

    private string EffectiveMethod()
    {
        string method = _settings.InputMethod;
        if (string.IsNullOrEmpty(method) || method == "auto")
        {
            return IsTargetRoblox() ? "paste" : "unicode";
        }

        return method;
    }

    private bool IsTargetRoblox()
    {
        if (_lastTarget == IntPtr.Zero) return false;

        try
        {
            Native.GetWindowThreadProcessId(_lastTarget, out uint pid);
            using Process process = Process.GetProcessById((int)pid);
            return process.ProcessName.Contains("Roblox", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private int TypeTextByMethod(string text, string method)
    {
        return method switch
        {
            "paste" => Native.PasteText(text) ? text.Length : 0,
            "vk" => Native.TypeTextVk(text, Math.Max(_settings.CharDelayMs, 12)),
            _ => Native.TypeText(text, _settings.CharDelayMs)
        };
    }

    private static string MethodLabel(string method) => method switch
    {
        "paste" => "буфер",
        "vk" => "клавиши",
        _ => "unicode"
    };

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
        _status.ForeColor = error ? Color.FromArgb(255, 122, 122) : Theme.AccentSoft;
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
        int y = Metrics.P(14);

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

        var back = MakeGhostButton("← Назад", Metrics.P(96));
        back.Height = Metrics.P(28);
        back.Click += (_, _) => ShowSettings(false);

        _setClipboard = MakeSettingCheck("Копировать слово в буфер, а не печатать", new Point(x, y + Metrics.P(56)));
        _setPreOpenChat = MakeSettingCheck("Нажимать Enter перед словом (открыть чат)", new Point(x, y + Metrics.P(88)));
        _setTopMost = MakeSettingCheck("Держать окно поверх всех окон", new Point(x, y + Metrics.P(120)));
        _setHotkeys = MakeSettingCheck("Горячие клавиши F1–F4 для избранного", new Point(x, y + Metrics.P(152)));

        var methodLabel = new Label
        {
            Text = "Способ ввода:",
            ForeColor = Theme.Muted,
            Font = Theme.UiFont,
            AutoSize = true,
            Location = new Point(x, y + Metrics.P(188))
        };

        var methodAuto = MakeMethodButton("Авто", "auto", new Point(x, y + Metrics.P(210)), Metrics.P(96));
        var methodVk = MakeMethodButton("Клавиши", "vk", new Point(x + Metrics.P(104), y + Metrics.P(210)), Metrics.P(96));
        var methodPaste = MakeMethodButton("Буфер", "paste", new Point(x + Metrics.P(208), y + Metrics.P(210)), Metrics.P(96));
        var methodUnicode = MakeMethodButton("Unicode", "unicode", new Point(x + Metrics.P(312), y + Metrics.P(210)), Metrics.P(96));

        var methodHint = new Label
        {
            Text = "Авто: Roblox — вставка через буфер, остальные — Unicode.",
            ForeColor = Theme.Dim,
            Font = Theme.SmallFont,
            AutoSize = true,
            Location = new Point(x, y + Metrics.P(240))
        };

        var delayLabel = new Label
        {
            Text = "Задержка между символами, мс:",
            ForeColor = Theme.Muted,
            Font = Theme.UiFont,
            AutoSize = true,
            Location = new Point(x, y + Metrics.P(274))
        };

        _setDelay = new NumericUpDown
        {
            Minimum = 0,
            Maximum = 60,
            Width = Metrics.P(64),
            Height = Metrics.P(24),
            BackColor = Theme.Panel2,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            Font = Theme.UiFont,
            Location = new Point(x + Metrics.P(250), y + Metrics.P(270))
        };

        var testLabel = new Label
        {
            Text = "Проверка ввода: нажмите кнопку и посмотрите на поле ниже.",
            ForeColor = Theme.Muted,
            Font = Theme.SmallFont,
            AutoSize = true,
            Location = new Point(x, y + Metrics.P(308))
        };

        _setTestBox = new TextBox
        {
            BackColor = Theme.Panel2,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Consolas", 10f),
            Location = new Point(x, y + Metrics.P(330)),
            Width = Metrics.P(420),
            Height = Metrics.P(26)
        };

        var testButton = new Button
        {
            Text = "Напечатать тест",
            Location = new Point(x, y + Metrics.P(366)),
            Size = new Size(Metrics.P(150), Metrics.P(28)),
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Panel2,
            ForeColor = Theme.Text,
            Font = Theme.SmallFont,
            Cursor = Cursors.Hand
        };
        testButton.FlatAppearance.BorderSize = 0;
        testButton.Click += async (_, _) =>
        {
            _setTestBox.Clear();
            _setTestBox.Focus();
            await Task.Delay(400);
            string method = _inputMethod == "auto" ? "vk" : _inputMethod;
            int sent = TypeTextByMethod("nuke tank 123", method);
            _setStatus.Text = sent > 0
                ? $"ввод работает ({sent} символов, {MethodLabel(method)})"
                : "ввод заблокирован системой";
            _setStatus.ForeColor = sent > 0 ? Theme.AccentSoft : Color.FromArgb(255, 122, 122);
        };

        _setStatus = new Label
        {
            Text = string.Empty,
            ForeColor = Theme.Dim,
            Font = Theme.SmallFont,
            AutoSize = true,
            Location = new Point(x + Metrics.P(162), y + Metrics.P(372))
        };

        var reset = new Button
        {
            Text = "Сбросить избранное",
            Location = new Point(x, y + Metrics.P(410)),
            Size = new Size(Metrics.P(180), Metrics.P(28)),
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Panel2,
            ForeColor = Theme.Muted,
            Font = Theme.SmallFont,
            Cursor = Cursors.Hand
        };
        reset.FlatAppearance.BorderSize = 0;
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
            BackColor = Theme.Selected,
            ForeColor = Theme.Text,
            Font = Theme.UiFont,
            Cursor = Cursors.Hand
        };
        save.FlatAppearance.BorderSize = 0;
        save.Click += (_, _) => SaveSettingsFromControls();

        var close = new Button
        {
            Text = "×",
            Size = new Size(Metrics.P(30), Metrics.P(28)),
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Panel,
            ForeColor = Theme.Muted,
            Font = Theme.UiFont,
            Cursor = Cursors.Hand,
            TabStop = false
        };
        close.FlatAppearance.BorderSize = 0;
        close.Click += (_, _) => Close();

        _settingsPanel.Controls.AddRange(new Control[]
        {
            title, hint, back, _setClipboard, _setPreOpenChat, _setTopMost, _setHotkeys,
            methodLabel, methodAuto, methodVk, methodPaste, methodUnicode, methodHint,
            delayLabel, _setDelay, testLabel, _setTestBox, testButton, _setStatus, reset, save, close
        });

        _settingsPanel.Resize += (_, _) =>
        {
            int width = _settingsPanel.ClientSize.Width;
            back.Location = new Point(width - back.Width - Metrics.P(18), y);
            close.Location = new Point(width - close.Width - Metrics.P(18), y - Metrics.P(2));
            _setTestBox.Width = Math.Max(Metrics.P(120), width - x * 2);
            _setDelay.Location = new Point(width - _setDelay.Width - Metrics.P(18), y + Metrics.P(270));
            save.Location = new Point(width - save.Width - Metrics.P(18), y + Metrics.P(408));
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

    private Button MakeMethodButton(string text, string key, Point location, int width)
    {
        var b = new Button
        {
            Text = text,
            Location = location,
            Size = new Size(width, Metrics.P(26)),
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Panel2,
            ForeColor = Theme.Dim,
            Font = Theme.SmallFont,
            Cursor = Cursors.Hand,
            TabStop = false,
            Tag = key
        };
        b.FlatAppearance.BorderSize = 0;
        b.Click += (_, _) =>
        {
            _inputMethod = key;
            UpdateMethodButtons();
        };
        _methodButtons.Add(b);
        return b;
    }

    private void UpdateMethodButtons()
    {
        foreach (Button b in _methodButtons)
        {
            bool active = b.Tag?.ToString() == _inputMethod;
            b.BackColor = active ? Color.FromArgb(45, 58, 108) : Theme.Panel2;
            b.ForeColor = active ? Theme.AccentSoft : Theme.Dim;
        }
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
            _setClipboard.Checked = _settings.ClipboardMode;
            _setPreOpenChat.Checked = _settings.PreOpenChat;
            _setTopMost.Checked = _settings.TopMost;
            _setHotkeys.Checked = _settings.FavoriteHotkeys;
            _setDelay.Value = Math.Clamp(_settings.CharDelayMs, 0, 60);
            _inputMethod = string.IsNullOrEmpty(_settings.InputMethod) ? "auto" : _settings.InputMethod;
            UpdateMethodButtons();
            _setTestBox.Clear();
            _setStatus.Text = string.Empty;
        }

        _settingsPanel.Visible = on;
        _root.Visible = !on && !_compact;
        if (!on) ForceTopMost();
    }

    private void SaveSettingsFromControls()
    {
        _settings.ClipboardMode = _setClipboard.Checked;
        _settings.PreOpenChat = _setPreOpenChat.Checked;
        _settings.TopMost = _setTopMost.Checked;
        _settings.FavoriteHotkeys = _setHotkeys.Checked;
        _settings.InputMethod = _inputMethod;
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
        Native.SetWindowTheme(_list.Handle, "DarkMode_Explorer", null);
        ForceTopMost();
        RaiseOverlay();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Native.RegisterHotKey(Handle, HotkeyToggle, 0, Native.VK_F8);
        Native.RegisterHotKey(Handle, HotkeyCompact, 0, Native.VK_F9);
        RegisterFavoriteHotkeys();
        Native.RoundCorners(Handle, true);
        Native.SetWindowTheme(_list.Handle, "DarkMode_Explorer", null);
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
