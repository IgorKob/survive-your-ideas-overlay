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

    private readonly Image? _reiFace;
    private readonly Image? _reiFigure;
    private readonly Bitmap _grain;

    private readonly Panel _header;
    private readonly CategoryList _sidebar;
    private readonly Panel _searchPanel;
    private readonly TextBox _search;
    private Label _searchHint = null!;
    private readonly BufferedListBox _list;
    private readonly Panel _footer;

    private Panel _compactPanel = null!;
    private TextBox _compactSearch = null!;
    private BufferedListBox _compactList = null!;

    private Panel _settingsPanel = null!;
    private CheckRow _setPreOpenChat = null!;
    private CheckRow _setTopMost = null!;
    private CheckRow _setHotkeys = null!;
    private NumericUpDown _setDelay = null!;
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
    private int _itemCount = 0;

    private readonly System.Windows.Forms.Timer _targetTimer = new();
    private readonly System.Windows.Forms.Timer _statusTimer = new();
    private readonly System.Windows.Forms.Timer _topTimer = new();

    private const int HotkeyToggle = 1;
    private const int HotkeyCompact = 2;
    private const int HotkeyFavoriteBase = 10;

    protected override bool ShowWithoutActivation => true;

    private readonly bool _startInSettings;
    private readonly bool _startCompact;
    private bool _suppressActivation;

    public OverlayForm(List<WordEntry> all, AppSettings settings, string settingsPath, bool startInSettings = false, bool startCompact = false)
    {
        _all = all;
        _settings = settings;
        _settingsPath = settingsPath;
        _startInSettings = startInSettings;
        _startCompact = startCompact;
        _reiFace = LoadArt("rei_face.png");
        _reiFigure = LoadArt("rei_figure.png");
        _grain = Theme.PaperTexture();

        Text = "SYI Overlay — словарь Survive Your Ideas";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Size = new Size(Metrics.P(520), Metrics.P(800));
        MinimumSize = new Size(Metrics.P(460), Metrics.P(640));
        BackColor = Theme.Paper;
        ForeColor = Theme.Ink;
        KeyPreview = true;
        DoubleBuffered = true;
        Font = Theme.UiFont;
        AutoScaleMode = AutoScaleMode.None;
        Padding = new Padding(1);

        Rectangle work = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1080);
        Location = settings.WindowX >= 0 && settings.WindowY >= 0
            ? new Point(settings.WindowX, settings.WindowY)
            : new Point(work.Right - Width - Metrics.P(26), work.Top + Metrics.P(34));

        _root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 3,
            BackColor = Theme.Paper,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        _root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Metrics.P(152)));
        _root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _root.RowStyles.Add(new RowStyle(SizeType.Absolute, Metrics.P(236)));
        _root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _root.RowStyles.Add(new RowStyle(SizeType.Absolute, Metrics.P(44)));

        _header = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Paper,
            BackgroundImage = _grain,
            BackgroundImageLayout = ImageLayout.Tile
        };
        _header.Paint += Header_Paint;
        _header.MouseDown += Header_MouseDown;
        _root.Controls.Add(_header, 0, 0);
        _root.SetColumnSpan(_header, 2);

        _sidebar = new CategoryList { Dock = DockStyle.Fill };
        _sidebar.SelectionChanged += (_, _) => OnCategoryChanged();
        _root.Controls.Add(_sidebar, 0, 1);

        var content = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Theme.Paper,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        content.RowStyles.Add(new RowStyle(SizeType.Absolute, Metrics.P(58)));
        content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _searchPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Paper,
            BackgroundImage = _grain,
            BackgroundImageLayout = ImageLayout.Tile
        };
        _searchPanel.Paint += Search_Paint;

        _search = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Paper,
            ForeColor = Theme.Ink,
            Font = new Font("Segoe UI", 10.5f),
            TabStop = false
        };
        _search.TextChanged += (_, _) =>
        {
            UpdateSearchHint();
            RebuildList();
        };
        _search.GotFocus += (_, _) => UpdateSearchHint();
        _search.LostFocus += (_, _) => UpdateSearchHint();
        _searchPanel.Controls.Add(_search);

        _searchHint = new Label
        {
            Text = "слово или описание…",
            AutoSize = false,
            BackColor = Theme.Paper,
            ForeColor = Theme.Faint,
            Font = new Font("Segoe UI", 10.5f),
            TextAlign = ContentAlignment.MiddleLeft,
            Cursor = Cursors.IBeam
        };
        _searchHint.MouseDown += (_, _) => _search.Focus();
        _searchPanel.Controls.Add(_searchHint);
        _searchHint.BringToFront();

        _searchPanel.Resize += (_, _) => LayoutSearch();
        content.Controls.Add(_searchPanel, 0, 0);

        _list = new BufferedListBox
        {
            Dock = DockStyle.Fill,
            DrawMode = DrawMode.OwnerDrawFixed,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Paper,
            ForeColor = Theme.Ink,
            IntegralHeight = false,
            Font = Theme.UiFont,
            ItemHeight = RowHeightPx()
        };
        _list.DrawItem += List_DrawItem;
        _list.MouseMove += List_MouseMove;
        _list.MouseLeave += (_, _) => { _hoverIndex = -1; _list.Invalidate(); };
        _list.MouseUp += List_MouseUp;
        _list.KeyDown += List_KeyDown;
        _list.BeforeActivation += (_, _) => RefreshTargetFromForeground();
        content.Controls.Add(_list, 0, 1);

        _root.Controls.Add(content, 1, 1);

        _footer = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Paper,
            BackgroundImage = _grain,
            BackgroundImageLayout = ImageLayout.Tile
        };
        _footer.Paint += Footer_Paint;
        _footer.MouseUp += Footer_MouseUp;
        _footer.MouseMove += (_, _) => _footer.Cursor = Cursors.Hand;
        _root.Controls.Add(_footer, 0, 2);
        _root.SetColumnSpan(_footer, 2);

        Controls.Add(_root);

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

        _topTimer.Interval = 1500;
        _topTimer.Tick += (_, _) => ForceTopMost();
        _topTimer.Start();

        BuildCategories();
        ShowIdleStatus();
        RebuildList();
    }

    private readonly TableLayoutPanel _root;

    // ================= геометрия =================

    private static int RowHeightPx()
    {
        int word = (int)Math.Ceiling(Theme.WordFont.GetHeight());
        int desc = (int)Math.Ceiling(Theme.DescFont.GetHeight());
        return Math.Max(Metrics.P(44), word + desc + Metrics.P(18));
    }

    private Rectangle CompactButtonRect => new(Width - Metrics.P(78), Metrics.P(8), Metrics.P(20), Metrics.P(20));
    private Rectangle MinButtonRect => new(Width - Metrics.P(54), Metrics.P(8), Metrics.P(20), Metrics.P(20));
    private Rectangle CloseButtonRect => new(Width - Metrics.P(30), Metrics.P(8), Metrics.P(20), Metrics.P(20));

    private Rectangle EnterRect => new(Metrics.P(20), Metrics.P(10), Metrics.P(56), Metrics.P(24));
    private Rectangle SlashRect => new(Metrics.P(86), Metrics.P(10), Metrics.P(22), Metrics.P(24));
    private Rectangle GearRect => new(Metrics.P(118), Metrics.P(10), Metrics.P(24), Metrics.P(24));

    // ================= шапка =================

    private void Header_Paint(object? sender, PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        DrawPortrait(g);

        Theme.DrawSpaced(g, "EVANGELION", Theme.SmallBold, Theme.Red, Metrics.P(28), Metrics.P(24), 2.2f);
        int brandWidth = Theme.MeasureSpaced(g, "EVANGELION", Theme.SmallBold, 2.2f);
        Theme.DrawSpaced(g, "· WORD INDEX", Theme.SmallFont, Theme.Faint,
            Metrics.P(28) + brandWidth + Metrics.P(8), Metrics.P(25), 1.6f);

        TextRenderer.DrawText(g, "SURVIVE", Theme.Display, new Point(Metrics.P(25), Metrics.P(38)),
            Theme.Ink, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g, "YOUR IDEAS", Theme.Display, new Point(Metrics.P(25), Metrics.P(70)),
            Theme.Ink, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

        using (var rule = new SolidBrush(Theme.Red))
        {
            g.FillRectangle(rule, Metrics.P(28), Metrics.P(116), Metrics.P(64), Metrics.P(2));
        }

        Theme.DrawSpaced(g, $"СЛОВАРЬ · {_all.Count} СЛОВ", Theme.SmallFont, Theme.Muted, Metrics.P(28), Metrics.P(130), 1.4f);
        Theme.DrawSpaced(g, "F8 — СКРЫТЬ · F9 — ПОИСК", Theme.SmallFont, Theme.Faint, Metrics.P(28), Metrics.P(150), 1.1f);
        Theme.DrawSpaced(g, "F1–F4 — ИЗБРАННОЕ", Theme.SmallFont, Theme.Faint, Metrics.P(28), Metrics.P(166), 1.1f);

        DrawButtonGlyph(g, CompactButtonRect, "▭");
        DrawButtonGlyph(g, MinButtonRect, "—");
        DrawButtonGlyph(g, CloseButtonRect, "✕");

        using var linePen = new Pen(Theme.Line);
        g.DrawLine(linePen, 0, Height - 1, Width, Height - 1);
    }

    private void DrawButtonGlyph(Graphics g, Rectangle rect, string glyph)
    {
        using var pen = new Pen(Theme.Faint);
        g.DrawRectangle(pen, rect);
        TextRenderer.DrawText(g, glyph, Theme.SmallFont, rect, Theme.Ink,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }

    private void DrawPortrait(Graphics g)
    {
        if (_reiFace == null) return;

        int height = Metrics.P(214);
        int width = (int)(height * (_reiFace.Width / (float)_reiFace.Height));
        var rect = new Rectangle(_header.Width - width - Metrics.P(12), Metrics.P(26), width, height);
        g.DrawImage(_reiFace, rect);

        Color paper = Theme.Paper;

        using (var left = new LinearGradientBrush(
                   new Rectangle(rect.X - 1, rect.Y, Metrics.P(44), rect.Height),
                   Color.FromArgb(240, paper), Color.FromArgb(0, paper), LinearGradientMode.Horizontal))
        {
            g.FillRectangle(left, rect.X - 1, rect.Y, Metrics.P(44), rect.Height);
        }

        using (var bottom = new LinearGradientBrush(
                   new Rectangle(rect.X, rect.Bottom - Metrics.P(34), rect.Width, Metrics.P(34)),
                   Color.FromArgb(0, paper), Color.FromArgb(255, paper), LinearGradientMode.Vertical))
        {
            g.FillRectangle(bottom, rect.X, rect.Bottom - Metrics.P(34), rect.Width, Metrics.P(34));
        }

        using (var top = new LinearGradientBrush(
                   new Rectangle(rect.X, rect.Y, rect.Width, Metrics.P(14)),
                   Color.FromArgb(235, paper), Color.FromArgb(0, paper), LinearGradientMode.Vertical))
        {
            g.FillRectangle(top, rect.X, rect.Y, rect.Width, Metrics.P(14));
        }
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
            SetCompactMode(!_compact);
            return;
        }

        Native.ReleaseCapture();
        Native.SendMessage(Handle, Native.WM_NCLBUTTONDOWN, (IntPtr)Native.HTCAPTION, IntPtr.Zero);
    }

    // ================= поиск =================

    private void Search_Paint(object? sender, PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        Theme.DrawSpaced(g, "ПОИСК", Theme.SmallBold, Theme.Red, Metrics.P(20), Metrics.P(21), 2f);
        using var pen = new Pen(Theme.Line);
        g.DrawLine(pen, Metrics.P(20), _searchPanel.Height - Metrics.P(9), _searchPanel.Width - Metrics.P(20), _searchPanel.Height - Metrics.P(9));
    }

    private void LayoutSearch()
    {
        _search.Left = Metrics.P(88);
        _search.Top = Metrics.P(14);
        _search.Width = Math.Max(Metrics.P(60), _searchPanel.Width - _search.Left - Metrics.P(22));
        _search.Height = Metrics.P(26);
        _searchHint.Bounds = _search.Bounds;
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
        using (var pen = new Pen(Theme.Line))
        {
            g.DrawLine(pen, 0, 0, _footer.Width, 0);
        }

        DrawToggle(g, EnterRect, "ENTER", _settings.SendEnter);
        DrawToggle(g, SlashRect, "/", _settings.PrefixSlash);

        TextRenderer.DrawText(g, "⚙", Theme.UiFont, GearRect, Theme.Muted,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

        string count = _itemCount == _all.Count ? _all.Count.ToString() : $"{_itemCount}/{_all.Count}";
        int countWidth = TextRenderer.MeasureText(g, count, Theme.Mono).Width;
        TextRenderer.DrawText(g, count, Theme.Mono,
            new Point(_footer.Width - Metrics.P(20) - countWidth, Metrics.P(15)), Theme.Muted,
            TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);

        if (string.IsNullOrEmpty(_statusText)) return;

        int statusWidth = Theme.MeasureSpaced(g, _statusText, Theme.SmallFont, 1f);
        int statusX = Math.Max(Metrics.P(150), _footer.Width - Metrics.P(70) - statusWidth);
        Theme.DrawSpaced(g, _statusText, Theme.SmallFont, _statusError ? Theme.Red : Theme.Faint,
            statusX, Metrics.P(15), 1f);
    }

    private void DrawToggle(Graphics g, Rectangle rect, string text, bool active)
    {
        Theme.DrawSpaced(g, text, Theme.SmallBold, active ? Theme.Red : Theme.Faint,
            rect.X, rect.Y + Metrics.P(5), 1.5f);
        if (!active) return;
        using var pen = new Pen(Theme.Red, 1.2f);
        int width = Theme.MeasureSpaced(g, text, Theme.SmallBold, 1.5f);
        g.DrawLine(pen, rect.X, rect.Y + Metrics.P(21), rect.X + width, rect.Y + Metrics.P(21));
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
            new() { Label = "ВСЕ", Count = _all.Count },
            new() { Label = "★", Favorites = true, Count = _settings.Favorites.Count }
        };

        foreach (string category in _all.Select(w => w.Category).Distinct())
        {
            items.Add(new CategoryList.Item
            {
                Label = category.ToUpperInvariant(),
                Key = category,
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
        _list.Invalidate();
        _footer.Invalidate();
    }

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
        DrawRow(e.Graphics, e.Bounds, e.Index, entry, selected, false, false);
    }

    private void DrawRow(Graphics g, Rectangle bounds, int index, WordEntry entry, bool selected, bool hover, bool withNumber)
    {
        Color back = selected ? Theme.Selection : (hover ? Theme.Hover : Theme.Paper);
        using (var brush = new SolidBrush(back))
        {
            g.FillRectangle(brush, bounds);
        }

        if (selected)
        {
            using var accent = new SolidBrush(Theme.Red);
            g.FillRectangle(accent, bounds.Left, bounds.Top, Metrics.P(2), bounds.Height);
        }

        int left = bounds.Left + (withNumber ? Metrics.P(54) : Metrics.P(16));
        int right = bounds.Right - Metrics.P(14);
        int top = bounds.Top + Metrics.P(7);
        int wordHeight = (int)Math.Ceiling(Theme.WordFont.GetHeight());
        int descHeight = (int)Math.Ceiling(Theme.DescFont.GetHeight());

        using (var pen = new Pen(Theme.LineSoft))
        {
            g.DrawLine(pen, left, bounds.Bottom - 1, bounds.Right - Metrics.P(16), bounds.Bottom - 1);
        }

        if (withNumber)
        {
            TextRenderer.DrawText(g, (index + 1).ToString("000"), Theme.Mono,
                new Point(bounds.Left + Metrics.P(16), top + Metrics.P(1)),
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
            entry.IsMeta ? Theme.Plum : Theme.Ink,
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
            BuildCategories();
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

    // ================= отправка =================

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
        _compactPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Paper,
            BackgroundImage = _grain,
            BackgroundImageLayout = ImageLayout.Tile,
            Visible = false
        };
        _compactPanel.Paint += Compact_Paint;

        _compactSearch = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Paper,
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
            BackColor = Theme.Paper,
            ForeColor = Theme.Ink,
            IntegralHeight = false,
            Font = Theme.UiFont,
            ItemHeight = RowHeightPx(),
            Visible = false
        };
        _compactList.DrawItem += CompactList_DrawItem;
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

    private void LayoutCompact()
    {
        _compactSearch.Left = Metrics.P(18);
        _compactSearch.Top = Metrics.P(16);
        _compactSearch.Width = Math.Max(Metrics.P(80), _compactPanel.Width - Metrics.P(36));
        _compactSearch.Height = Metrics.P(28);

        _compactList.Left = 0;
        _compactList.Top = Metrics.P(58);
        _compactList.Width = _compactPanel.Width;
        _compactList.Height = Math.Max(0, _compactPanel.Height - Metrics.P(58) - Metrics.P(24));
    }

    private void Compact_Paint(object? sender, PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        using (var pen = new Pen(Theme.Line))
        {
            g.DrawLine(pen, Metrics.P(18), Metrics.P(52), _compactPanel.Width - Metrics.P(18), Metrics.P(52));
        }

        Theme.DrawSpaced(g, "ENTER — ВВЕСТИ · ↑↓ — ВЫБОР · ESC — СЛОВАРЬ",
            Theme.SmallFont, Theme.Faint, Metrics.P(18), _compactPanel.Height - Metrics.P(18), 0.9f);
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

    private void CompactList_MouseUp(object? sender, MouseEventArgs e)
    {
        int index = _compactList.IndexFromPoint(e.Location);
        if (index < 0 || index >= _compactList.Items.Count) return;
        if (_compactList.Items[index] is not WordEntry entry) return;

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
            _root.Visible = false;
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
            if (!_suppressActivation)
            {
                Activate();
                _compactSearch.Focus();
            }
        }
        else
        {
            _compactPanel.Visible = false;
            _root.Visible = true;
            MinimumSize = new Size(Metrics.P(460), Metrics.P(640));
            Bounds = _normalBounds;
            _compactSearch.Clear();
            ForceTopMost();
            RaiseOverlay();
        }
    }

    // ================= настройки =================

    private void BuildSettingsPanel()
    {
        _settingsPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Paper,
            BackgroundImage = _grain,
            BackgroundImageLayout = ImageLayout.Tile,
            Visible = false
        };
        _settingsPanel.Paint += Settings_Paint;

        _settingsBack = new Label
        {
            Text = "← НАЗАД",
            Font = Theme.SmallBold,
            ForeColor = Theme.Red,
            AutoSize = true,
            Cursor = Cursors.Hand
        };
        _settingsBack.Click += (_, _) => ShowSettings(false);

        _setPreOpenChat = new CheckRow { Text = "Нажимать Enter перед словом (открыть чат)" };
        _setTopMost = new CheckRow { Text = "Держать окно поверх всех окон" };
        _setHotkeys = new CheckRow { Text = "Горячие клавиши F1–F4 для избранного" };

        _setDelay = new NumericUpDown
        {
            Minimum = 0,
            Maximum = 600,
            Width = Metrics.P(70),
            Height = Metrics.P(26),
            BackColor = Theme.Paper,
            ForeColor = Theme.Ink,
            BorderStyle = BorderStyle.FixedSingle,
            Font = Theme.UiFont
        };

        _setTestBox = new TextBox
        {
            BackColor = Theme.Paper,
            ForeColor = Theme.Ink,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Consolas", 10f),
            Height = Metrics.P(28)
        };

        _setStatus = new Label
        {
            Text = string.Empty,
            ForeColor = Theme.Muted,
            Font = Theme.SmallFont,
            AutoSize = true
        };

        _setPreOpenChat.Location = new Point(Metrics.P(28), Metrics.P(118));
        _setTopMost.Location = new Point(Metrics.P(28), Metrics.P(152));
        _setHotkeys.Location = new Point(Metrics.P(28), Metrics.P(186));
        _setTestBox.Location = new Point(Metrics.P(28), Metrics.P(322));
        _setStatus.Location = new Point(Metrics.P(28), Metrics.P(406));

        var back = _settingsBack;
        var testButton = MakeOutlineButton("НАПЕЧАТАТЬ ТЕСТ", Metrics.P(176));
        testButton.Click += async (_, _) =>
        {
            _setTestBox.Clear();
            _setTestBox.Focus();
            await Task.Delay(400);
            bool ok = Native.PasteText("nuke tank 123");
            _setStatus.Text = ok ? "ввод через буфер работает" : "не удалось вставить текст";
            _setStatus.ForeColor = ok ? Theme.Muted : Theme.Red;
        };

        var reset = MakeOutlineButton("СБРОСИТЬ ИЗБРАННОЕ", Metrics.P(196));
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
            Size = new Size(Metrics.P(128), Metrics.P(34))
        };
        save.FlatAppearance.BorderSize = 0;
        save.FlatAppearance.MouseOverBackColor = Theme.RedSoft;
        save.Click += (_, _) => SaveSettingsFromControls();

        _settingsPanel.Controls.AddRange(new Control[]
        {
            _settingsBack, _setPreOpenChat, _setTopMost, _setHotkeys, _setDelay,
            _setTestBox, testButton, reset, save, _setStatus
        });

        _settingsPanel.Resize += (_, _) =>
        {
            int width = _settingsPanel.ClientSize.Width;
            int contentWidth = Math.Max(Metrics.P(160), width - Metrics.P(56));
            _settingsBack.Location = new Point(width - _settingsBack.Width - Metrics.P(28), Metrics.P(30));
            _setPreOpenChat.Width = contentWidth;
            _setTopMost.Width = contentWidth;
            _setHotkeys.Width = contentWidth;
            _setDelay.Location = new Point(width - _setDelay.Width - Metrics.P(28), Metrics.P(258));
            _setTestBox.Width = Math.Max(Metrics.P(160), width - Metrics.P(160));
            testButton.Location = new Point(Metrics.P(28), Metrics.P(360));
            save.Location = new Point(width - save.Width - Metrics.P(28), _settingsPanel.Height - Metrics.P(70));
            reset.Location = new Point(Metrics.P(28), _settingsPanel.Height - Metrics.P(70));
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
            BackColor = Theme.Paper,
            ForeColor = Theme.Ink,
            Font = Theme.SmallBold,
            Cursor = Cursors.Hand,
            Size = new Size(width, Metrics.P(34))
        };
        b.FlatAppearance.BorderSize = 1;
        b.FlatAppearance.BorderColor = Theme.Ink;
        b.FlatAppearance.MouseOverBackColor = Theme.Hover;
        return b;
    }

    private void Settings_Paint(object? sender, PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        int width = _settingsPanel.Width;

        TextRenderer.DrawText(g, "НАСТРОЙКИ", Theme.Display, new Point(Metrics.P(25), Metrics.P(22)),
            Theme.Ink, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

        Theme.DrawSpaced(g, "ИНТЕРФЕЙС · ВВОД · ГОРЯЧИЕ КЛАВИШИ", Theme.SmallFont, Theme.Faint,
            Metrics.P(28), Metrics.P(74), 1.3f);

        using (var pen = new Pen(Theme.Line))
        {
            g.DrawLine(pen, Metrics.P(28), Metrics.P(96), width - Metrics.P(28), Metrics.P(96));
        }

        // подписи строк
        Theme.DrawSpaced(g, "ЗАДЕРЖКА ПЕРЕД ENTER, МС", Theme.SmallBold, Theme.Faint,
            Metrics.P(28), Metrics.P(262), 1.2f);

        Theme.DrawSpaced(g, "ПРОВЕРКА ВВОДА", Theme.SmallBold, Theme.Faint,
            Metrics.P(28), Metrics.P(302), 1.2f);

        Theme.DrawSpaced(g, "ВВОД", Theme.SmallBold, Theme.Faint, Metrics.P(28), Metrics.P(452), 1.4f);
        using (var pen = new Pen(Theme.Line))
        {
            g.DrawLine(pen, Metrics.P(28), Metrics.P(470), Metrics.P(28) + Metrics.P(56), Metrics.P(470));
        }

        TextRenderer.DrawText(g,
            "Текст попадает в игру вставкой через буфер обмена (Ctrl+V). Roblox не принимает эмуляцию клавиатуры, поэтому работает только вставка.",
            Theme.SmallFont,
            new Rectangle(Metrics.P(28), Metrics.P(480), Math.Max(Metrics.P(160), width - Metrics.P(190)), Metrics.P(58)),
            Theme.Muted, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);

        if (_reiFigure != null)
        {
            int height = Metrics.P(430);
            int artWidth = (int)(height * (_reiFigure.Width / (float)_reiFigure.Height));
            var rect = new Rectangle(width - artWidth - Metrics.P(8), Metrics.P(330), artWidth, height);

            using var attributes = new System.Drawing.Imaging.ImageAttributes();
            var matrix = new System.Drawing.Imaging.ColorMatrix { Matrix33 = 0.30f };
            attributes.SetColorMatrix(matrix);
            g.DrawImage(_reiFigure, rect, 0, 0, _reiFigure.Width, _reiFigure.Height, GraphicsUnit.Pixel, attributes);

            var fadeRect = new Rectangle(rect.X - Metrics.P(8), rect.Y, rect.Width + Metrics.P(16), Metrics.P(170));
            using var fade = new LinearGradientBrush(fadeRect, Theme.Paper, Color.FromArgb(0, Theme.Paper), LinearGradientMode.Vertical);
            g.FillRectangle(fade, fadeRect);
        }
    }

    private void ShowSettings(bool on)
    {
        if (on && _compact) SetCompactMode(false);
        if (on && !_settingsPanel.Visible) BuildCategories();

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

    private void SaveSettingsFromControls()
    {
        _settings.PreOpenChat = _setPreOpenChat.Checked;
        _settings.TopMost = _setTopMost.Checked;
        _settings.FavoriteHotkeys = _setHotkeys.Checked;
        _settings.CharDelayMs = (int)_setDelay.Value;
        SaveSettings();
        RegisterFavoriteHotkeys();
        BuildCategories();
        RebuildList();
        _header.Invalidate();
        ShowSettings(false);
        ForceTopMost();
    }

    // ================= прочее =================

    private void SaveSettings() => _settings.Save(_settingsPath);

    private void ForceTopMost()
    {
        if (!_settings.TopMost || !IsHandleCreated || !Visible) return;

        bool alreadyTopMost = (Native.GetWindowLong(Handle, -20) & 0x8) != 0;
        if (alreadyTopMost) return;

        TopMost = false;
        TopMost = true;
    }

    private void RaiseOverlay()
    {
        if (!_settings.TopMost || !IsHandleCreated || !Visible) return;
        TopMost = false;
        TopMost = true;
        Native.BringWindowToTop(Handle);
    }

    private void RegisterFavoriteHotkeys()
    {
        if (!IsHandleCreated) return;

        for (int i = 0; i < 4; i++) Native.UnregisterHotKey(Handle, HotkeyFavoriteBase + i);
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

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(Theme.Line);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        LayoutSearch();
        UpdateSearchHint();
        if (_startInSettings) ShowSettings(true);
        if (_startCompact)
        {
            _suppressActivation = true;
            SetCompactMode(true);
            _suppressActivation = false;
        }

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
