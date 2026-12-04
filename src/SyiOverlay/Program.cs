using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace SyiOverlay;

internal static class Program
{
    public const string DictionaryFileName = "Survive Your Ideas — все слова.txt";

    [STAThread]
    private static void Main(string[] args)
    {
        Application.ThreadException += (_, e) => { try { System.IO.File.WriteAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "crash.txt"), e.Exception.ToString()); } catch { } };
        AppDomain.CurrentDomain.UnhandledException += (_, e) => { try { System.IO.File.WriteAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "crash.txt"), e.ExceptionObject?.ToString() ?? "null"); } catch { } };
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        using (Graphics probe = Graphics.FromHwnd(IntPtr.Zero))
        {
            Metrics.Scale = probe.DpiX / 96f;
        }

        string baseDir = AppContext.BaseDirectory;
        string dictPath = Path.Combine(baseDir, DictionaryFileName);
        string settingsPath = Path.Combine(baseDir, "settings.json");

        if (args.Length > 0 && args[0].Equals("--bench", StringComparison.OrdinalIgnoreCase))
        {
            Bench(dictPath);
            return;
        }

        if (args.Length > 0 && args[0].Equals("--dump", StringComparison.OrdinalIgnoreCase))
        {
            Dump(dictPath, baseDir);
            return;
        }

        if (args.Length > 0 && args[0].Equals("--type", StringComparison.OrdinalIgnoreCase))
        {
            SelfTypeTest(args);
            return;
        }

        if (args.Length > 0 && args[0].Equals("--receiver", StringComparison.OrdinalIgnoreCase))
        {
            string logPath = args.Length > 1 ? args[1] : Path.Combine(baseDir, "receive.txt");
            var receiver = new Form
            {
                Text = "SYI-RECEIVER",
                StartPosition = FormStartPosition.CenterScreen,
                Size = new Size(560, 240),
                BackColor = Color.White
            };
            var box = new TextBox
            {
                Multiline = true,
                Dock = DockStyle.Fill,
                Font = new Font("Consolas", 14f),
                BorderStyle = BorderStyle.None
            };
            box.TextChanged += (_, _) =>
            {
                try { File.WriteAllText(logPath, box.Text); } catch { }
            };
            receiver.KeyPreview = true;
            string keysPath = logPath + ".keys";
            receiver.KeyDown += (_, e) =>
            {
                try { File.AppendAllText(keysPath, e.KeyCode + " "); } catch { }
            };
            receiver.Controls.Add(box);
            receiver.Shown += (_, _) =>
            {
                Native.ForceForeground(receiver.Handle);
                box.Focus();
                try { File.WriteAllText(logPath + ".diag", $"focused={box.Focused} active={Form.ActiveForm == receiver} fg={Native.GetForegroundWindow()}"); } catch { }
            };
            Application.Run(receiver);
            return;
        }

        if (args.Length > 0 && args[0].Equals("--sendto", StringComparison.OrdinalIgnoreCase))
        {
            SendToTest(args);
            return;
        }

        if (!File.Exists(dictPath))
        {
            MessageBox.Show(
                "Рядом с программой не найден файл словаря:\n" + dictPath +
                "\n\nПоложите его в ту же папку, что и SYI-Overlay.exe.",
                "SYI Overlay", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        List<WordEntry> words;
        try
        {
            words = WordData.Load(dictPath);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Не удалось прочитать словарь:\n" + ex.Message,
                "SYI Overlay", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        if (words.Count == 0)
        {
            MessageBox.Show("В файле словаря не найдено ни одного слова.",
                "SYI Overlay", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        using var single = new Mutex(true, "SYI_Overlay_SingleInstance_7f3a", out bool isFirst);
        if (!isFirst)
        {
            MessageBox.Show("Оверлей уже запущен.\nНажмите F8, чтобы показать или скрыть окно.",
                "SYI Overlay", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        Application.Run(new OverlayForm(words, AppSettings.Load(settingsPath), settingsPath,
            args.Any(a => a.Equals("--settings", StringComparison.OrdinalIgnoreCase)),
            args.Any(a => a.Equals("--compact", StringComparison.OrdinalIgnoreCase))));
    }

    /// <summary>Служебный режим: --sendto hwnd "текст" — проверка ввода в конкретное окно.</summary>
    private static void SendToTest(string[] args)
    {
        long handle = 0;
        if (args.Length > 1) long.TryParse(args[1], out handle);
        string text = args.Length > 2 ? args[2] : "nuke";

        var hwnd = new IntPtr(handle);
        bool ok = Native.ForceForeground(hwnd);
        Thread.Sleep(400);
        IntPtr foreground = Native.GetForegroundWindow();
        int sent = Native.TypeText(text, 12);
        Thread.Sleep(120);
        bool enter = Native.PressEnter();
        Thread.Sleep(120);

        File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "sendto.log"),
            $"hwnd={handle} ok={ok} fg={foreground} match={foreground == hwnd} sent={sent}/{text.Length} enter={enter} text={text}");
    }

    /// <summary>Прогон синтетической нагрузки: отрисовка кадров списка и поиска.</summary>
    private static void Bench(string dictPath)
    {
        List<WordEntry> words = WordData.Load(dictPath);

        using var surface = new Bitmap(560, 700);
        using Graphics g = Graphics.FromImage(surface);
        var control = new WordListView { RowHeight = Metrics.P(40), Smooth = true, Width = 560, Height = 700 };

        // прогреваем шрифты и картинки
        control.RowPainter = (gr, bounds, index, entry, selected, hover) => PaintSample(gr, bounds, entry, selected);
        control.SetItems(words);
        control.OnPaintPublic(g);
        Perf.Reset();

        var rnd = new Random(7);
        var sw = Stopwatch.StartNew();
        int frames = 0;
        long worst = 0;
        while (sw.ElapsedMilliseconds < 2000)
        {
            long start = Stopwatch.GetTimestamp();
            control.ScrollByPixels(rnd.Next(0, 120) - 40);
            control.OnPaintPublic(g);
            long spent = (Stopwatch.GetTimestamp() - start) * 1000 / Stopwatch.Frequency;
            if (spent > worst) worst = spent;
            frames++;
        }

        sw.Stop();
        double fps = frames / sw.Elapsed.TotalSeconds;

        // поиск по всем словам
        var searchSw = Stopwatch.StartNew();
        int hits = 0;
        for (int i = 0; i < 200; i++)
        {
            WordEntry sample = words[rnd.Next(words.Count)];
            string q = sample.Word[..Math.Min(3, sample.Word.Length)];
            hits += words.Count(w => w.Word.Contains(q, StringComparison.OrdinalIgnoreCase));
        }

        searchSw.Stop();

        string report = string.Join(Environment.NewLine,
            $"words={words.Count}",
            $"frames={frames} fps={fps:F0} worst_frame={worst}ms",
            Perf.Report(),
            $"search_200_queries={searchSw.ElapsedMilliseconds}ms hits={hits}");

        File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "bench.txt"), report, new UTF8Encoding(true));
        Console.WriteLine(report);
    }

    private static void PaintSample(Graphics g, Rectangle bounds, WordEntry entry, bool selected)
    {
        using (var back = new SolidBrush(selected ? Theme.Selection : Theme.Card)) g.FillRectangle(back, bounds);
        using (var pen = new Pen(Theme.LineSoft)) g.DrawLine(pen, bounds.Left + 40, bounds.Bottom - 1, bounds.Right - 12, bounds.Bottom - 1);
        TextRenderer.DrawText(g, entry.Word, Theme.WordFont, new Point(bounds.Left + 46, bounds.Top + 6), Theme.Ink,
            TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, entry.Description, Theme.DescFont, new Point(bounds.Left + 46, bounds.Top + 24), Theme.Muted,
            TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        TextRenderer.DrawText(g, entry.Category, Theme.Tiny, new Point(bounds.Right - 80, bounds.Top + 6), Theme.Faint,
            TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
    }

    private static void Dump(string dictPath, string baseDir)
    {
        var sb = new StringBuilder();
        try
        {
            var words = WordData.Load(dictPath);
            sb.AppendLine("total=" + words.Count);
            foreach (var group in words.GroupBy(w => w.Category))
            {
                sb.AppendLine(group.Key + "=" + group.Count());
            }
            sb.AppendLine("meta=" + words.Count(w => w.IsMeta));
        }
        catch (Exception ex)
        {
            sb.AppendLine("error=" + ex.Message);
        }

        File.WriteAllText(Path.Combine(baseDir, "dump.txt"), sb.ToString(), Encoding.UTF8);
    }

    /// <summary>Служебный режим для проверки ввода: --type "текст" [hwnd].</summary>
    private static void SelfTypeTest(string[] args)
    {
        string text = args.Length > 1 ? args[1] : "hello";
        long handle = 0;
        if (args.Length > 2) long.TryParse(args[2], out handle);

        if (handle != 0)
        {
            var hwnd = new IntPtr(handle);
            if (Native.IsIconic(hwnd)) Native.ShowWindow(hwnd, Native.SW_RESTORE);
            Native.SetForegroundWindow(hwnd);
            Thread.Sleep(500);
        }
        else
        {
            Thread.Sleep(2500);
        }

        Native.TypeText(text, 5);
    }
}