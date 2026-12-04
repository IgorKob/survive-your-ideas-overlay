using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace SyiOverlay;

/// <summary>Тонкая обёртка над Win32: ввод текста, фокус окна, горячие клавиши, скругление углов.</summary>
internal static class Native
{
    public const int WM_HOTKEY = 0x0312;
    public const int WM_NCLBUTTONDOWN = 0x00A1;
    public const int HTCAPTION = 2;
    public const int SW_RESTORE = 9;
    public const int SW_SHOWNOACTIVATE = 4;

    public const ulong EF_INSERT = 0x0010;
    public const ulong EF_MARQUEE = 0x4000;
    public static readonly IntPtr HWND_TOPMOST = new(-1);
    public static readonly IntPtr HWND_NOTOPMOST = new(-2);
    public const uint MOD_NOREPEAT = 0x4000;
    public const int WM_MOUSEWHEEL = 0x020A;
    public const int WH_MOUSE_LL = 14;
    public const uint SWP_NOSIZE = 0x0001;
    public const uint SWP_NOMOVE = 0x0002;
    public const uint SWP_NOACTIVATE = 0x0010;

    [DllImport("user32.dll")]
    public static extern bool SetWindowPos(IntPtr hWnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    public static extern bool BringWindowToTop(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool ShowScrollBar(IntPtr hWnd, int bar, bool show);

    [DllImport("user32.dll")]
    public static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll")]
    public static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    public delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MSLLHOOKSTRUCT
    {
        public POINT pt;
        public uint mouseData;
        public uint flags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [DllImport("user32.dll")]
    public static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool attach);

    [DllImport("kernel32.dll")]
    public static extern uint GetCurrentThreadId();

    /// <summary>Надёжно поднимает окно на передний план (обход foreground-lock).</summary>
    public static bool ForceForeground(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return false;
        if (IsIconic(hwnd)) ShowWindow(hwnd, SW_RESTORE);

        IntPtr foreground = GetForegroundWindow();
        if (foreground == hwnd) return true;

        uint foregroundThread = GetWindowThreadProcessId(foreground, out _);
        uint currentThread = GetCurrentThreadId();

        bool attached = false;
        if (foregroundThread != 0 && foregroundThread != currentThread)
        {
            attached = AttachThreadInput(currentThread, foregroundThread, true);
        }

        try
        {
            BringWindowToTop(hwnd);
            return SetForegroundWindow(hwnd);
        }
        finally
        {
            if (attached) AttachThreadInput(currentThread, foregroundThread, false);
        }
    }

    [DllImport("user32.dll")]
    public static extern int GetWindowLong(IntPtr hWnd, int index);

    public const uint INPUT_KEYBOARD = 1;
    public const uint KEYEVENTF_KEYUP = 0x0002;
    public const uint KEYEVENTF_UNICODE = 0x0004;
    public const ushort VK_RETURN = 0x0D;
    public const ushort VK_SHIFT = 0x10;
    public const ushort VK_CONTROL = 0x11;
    public const ushort VK_V = 0x56;
    public const int VK_F1 = 0x70;
    public const int VK_F8 = 0x77;
    public const int VK_F9 = 0x78;

    [StructLayout(LayoutKind.Sequential)]
    public struct INPUT
    {
        public uint type;
        public InputUnion U;
    }

    // На x64 размер INPUT = 40 байт: 4 (type) + 4 (выравнивание) + 32 (объединение).
    // Без явного Size = 32 Windows отвергает SendInput (cbSize неверный).
    [StructLayout(LayoutKind.Explicit, Size = 32)]
    public struct InputUnion
    {
        [FieldOffset(0)] public KEYBDINPUT ki;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    public static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetWindowTextLength(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetWindowText(IntPtr hWnd, System.Text.StringBuilder text, int maxCount);

    [DllImport("user32.dll")]
    public static extern bool ReleaseCapture();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    public static extern int SetWindowTheme(IntPtr hWnd, string? appName, string? idList);

    public static int TypeText(string text, int delayMs)
    {
        int sent = 0;
        foreach (char c in text)
        {
            bool down = SendUnicode(c, false);
            bool up = SendUnicode(c, true);
            if (down && up) sent++;
            if (delayMs > 0) Thread.Sleep(delayMs);
        }
        return sent;
    }

    public static bool PressEnter()
    {
        return SendVk(VK_RETURN, false) && SendVk(VK_RETURN, true);
    }

    [DllImport("user32.dll")]
    public static extern IntPtr GetKeyboardLayout(uint idThread);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern short VkKeyScanEx(char ch, IntPtr dwhkl);

    [DllImport("user32.dll")]
    public static extern uint MapVirtualKey(uint uCode, uint uMapType);

    /// <summary>Печать виртуальными клавишами со скан-кодами (как AutoHotkey) — лучше проходит в играх.</summary>
    public static int TypeTextVk(string text, int delayMs)
    {
        IntPtr layout = GetKeyboardLayout(0);
        int sent = 0;

        foreach (char c in text)
        {
            short keyScan = VkKeyScanEx(c, layout);
            if (keyScan == -1)
            {
                if (SendUnicode(c, false) && SendUnicode(c, true)) sent++;
                if (delayMs > 0) Thread.Sleep(delayMs);
                continue;
            }

            ushort vk = (ushort)(keyScan & 0xFF);
            bool shift = (keyScan & 0x100) != 0;

            if (shift) SendVk(VK_SHIFT, false);
            bool ok = SendVk(vk, false) && SendVk(vk, true);
            if (shift) SendVk(VK_SHIFT, true);

            if (ok) sent++;
            if (delayMs > 0) Thread.Sleep(delayMs);
        }

        return sent;
    }

    public static bool SendVk(ushort vk, bool keyUp)
    {
        var input = new INPUT { type = INPUT_KEYBOARD };
        input.U.ki = new KEYBDINPUT
        {
            wVk = vk,
            wScan = (ushort)MapVirtualKey(vk, 0),
            dwFlags = keyUp ? KEYEVENTF_KEYUP : 0,
            time = 0,
            dwExtraInfo = IntPtr.Zero
        };
        return SendInput(1, new[] { input }, Marshal.SizeOf<INPUT>()) == 1;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, string lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessageI(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    private const uint WM_SETTEXT = 0x000C;
    private const uint EM_SETREADONLY = 0x00CF;
    private const uint EM_SETSEL = 0x00B1;

    [DllImport("user32.dll")]
    private static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);


    private delegate bool EnumChildProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumChildWindows(IntPtr hWndParent, EnumChildProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetGUIThreadInfo(int idThread, ref GUITHREADINFO lpgui);

    [StructLayout(LayoutKind.Sequential)]
    private struct GUITHREADINFO
    {
        public int cbSize;
        public int flags;
        public IntPtr hwndActive;
        public IntPtr hwndFocus;
        public IntPtr hwndCapture;
        public IntPtr hwndMenuOwner;
        public IntPtr hwndMoveSize;
        public IntPtr hwndCaret;
        public RECT rcCaret;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    /// <summary>Находит видимое поле ввода в окне-цели (чат Roblox).</summary>
    public static IntPtr FindFocusedEdit(IntPtr target)
    {
        if (target == IntPtr.Zero) return IntPtr.Zero;

        int thread = (int)GetWindowThreadProcessId(target, out _);
        var info = new GUITHREADINFO { cbSize = Marshal.SizeOf<GUITHREADINFO>() };
        if (GetGUIThreadInfo(thread, ref info) && info.hwndFocus != IntPtr.Zero)
        {
            var cls = new System.Text.StringBuilder(128);
            GetClassName(info.hwndFocus, cls, cls.Capacity);
            string name = cls.ToString();
            if (name.Contains("Edit", StringComparison.OrdinalIgnoreCase) || name.Contains("Text", StringComparison.OrdinalIgnoreCase))
            {
                return info.hwndFocus;
            }
        }

        IntPtr found = IntPtr.Zero;
        EnumChildWindows(target, (h, _) =>
        {
            var cls = new System.Text.StringBuilder(128);
            GetClassName(h, cls, cls.Capacity);
            string name = cls.ToString();
            if (!name.Contains("Edit", StringComparison.OrdinalIgnoreCase)) return true;
            if (!IsWindowVisible(h)) return true;
            found = h;
            return false;
        }, IntPtr.Zero);

        return found;
    }

    /// <summary>Кладёт слово прямо в поле ввода игры, не трогая буфер обмена.</summary>
    public static bool SetEditText(IntPtr edit, string text)
    {
        if (edit == IntPtr.Zero) return false;

        SendMessage(edit, EM_SETREADONLY, IntPtr.Zero, null!);
        SendMessage(edit, WM_SETTEXT, IntPtr.Zero, text);
        SendMessageI(edit, EM_SETSEL, (IntPtr)text.Length, (IntPtr)text.Length);
        return true;
    }

    /// <summary>Низкоуровневая вставка: кладёт текст в буфер, ждёт, шлёт Ctrl+V, возвращает прежний буфер.</summary>
    public static bool PasteText(string text, bool restoreClipboard = true)
    {
        IDataObject? old = null;
        try
        {
            if (Clipboard.ContainsText() || Clipboard.ContainsImage() || Clipboard.ContainsFileDropList())
            {
                old = Clipboard.GetDataObject();
            }

            var data = new DataObject();
            data.SetData(DataFormats.UnicodeText, text);
            Clipboard.SetDataObject(data, true, 6, 60);
        }
        catch
        {
            return false;
        }

        Thread.Sleep(50);

        bool sent = SendVk(VK_CONTROL, false) & SendVk(VK_V, false);
        SendVk(VK_V, true);
        SendVk(VK_CONTROL, true);
        Thread.Sleep(150);

        if (restoreClipboard && old != null)
        {
            try
            {
                Clipboard.SetDataObject(old, true, 6, 40);
            }
            catch
            {
                // буфер могли занять после восстановления — не критично
            }
        }

        return sent;
    }

    /// <summary>Асинхронный вариант: не блокирует UI-поток.</summary>
    public static async System.Threading.Tasks.Task<bool> PasteTextAsync(string text, bool restoreClipboard = true)
    {
        IDataObject? old = null;
        try
        {
            if (Clipboard.ContainsText() || Clipboard.ContainsImage() || Clipboard.ContainsFileDropList())
            {
                old = Clipboard.GetDataObject();
            }

            var data = new DataObject();
            data.SetData(DataFormats.UnicodeText, text);
            Clipboard.SetDataObject(data, true, 6, 60);
        }
        catch
        {
            return false;
        }

        await System.Threading.Tasks.Task.Delay(50).ConfigureAwait(true);

        bool sent = SendVk(VK_CONTROL, false) & SendVk(VK_V, false);
        SendVk(VK_V, true);
        SendVk(VK_CONTROL, true);
        await System.Threading.Tasks.Task.Delay(150).ConfigureAwait(true);

        if (restoreClipboard && old != null)
        {
            try
            {
                Clipboard.SetDataObject(old, true, 6, 30);
            }
            catch
            {
            }
        }

        return sent;
    }
    private static bool SendUnicode(char c, bool keyUp)
    {
        var input = new INPUT { type = INPUT_KEYBOARD };
        input.U.ki = new KEYBDINPUT
        {
            wVk = 0,
            wScan = c,
            dwFlags = KEYEVENTF_UNICODE | (keyUp ? KEYEVENTF_KEYUP : 0),
            time = 0,
            dwExtraInfo = IntPtr.Zero
        };
        return SendInput(1, new[] { input }, Marshal.SizeOf<INPUT>()) == 1;
    }

    private static bool SendKey(ushort vk, bool keyUp)
    {
        var input = new INPUT { type = INPUT_KEYBOARD };
        input.U.ki = new KEYBDINPUT
        {
            wVk = vk,
            wScan = 0,
            dwFlags = keyUp ? KEYEVENTF_KEYUP : 0,
            time = 0,
            dwExtraInfo = IntPtr.Zero
        };
        return SendInput(1, new[] { input }, Marshal.SizeOf<INPUT>()) == 1;
    }

    public static string WindowTitle(IntPtr hwnd)
    {
        try
        {
            int len = GetWindowTextLength(hwnd);
            if (len <= 0) return string.Empty;
            var sb = new System.Text.StringBuilder(len + 1);
            GetWindowText(hwnd, sb, sb.Capacity);
            return sb.ToString();
        }
        catch
        {
            return string.Empty;
        }
    }

    /// <summary>Включает/выключает скруглённые углы окна (Windows 11).</summary>
    public static void RoundCorners(IntPtr hwnd, bool rounded)
    {
        try
        {
            int pref = rounded ? 2 : 1; // 2 = DWMWCP_ROUND, 1 = DWMWCP_DONOTROUND
            DwmSetWindowAttribute(hwnd, 33 /* DWMWA_WINDOW_CORNER_PREFERENCE */, ref pref, sizeof(int));
        }
        catch
        {
            // на Windows 10 просто не сработает
        }
    }
}
