using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace KAScreenRecorder.Recording;

public readonly record struct KeyPress(TimeSpan At, string[] Parts);
public readonly record struct ClickPress(TimeSpan At, int X, int Y, bool Right);

/// <summary>
/// Klaviatura va sichqonchani global kuzatadi (faqat yozish vaqtida).
/// Standart holatda faqat kombinatsiyalar (Ctrl/Alt/Win + tugma) va maxsus tugmalar (F1–F24, Esc, Tab, Delete...) olinadi —
/// oddiy matn (parollar ham) hech qayerga yozilmaydi.
/// </summary>
public sealed class InputHooks : IDisposable
{
    private readonly ActiveClock _clock;
    private readonly bool _keys, _keysAll, _clicks;
    private readonly HashSet<string> _ignore;
    private Thread? _thread;
    private uint _threadId;
    private IntPtr _kbHook, _msHook;
    private Native.HookProc? _kbProc, _msProc;
    private readonly HashSet<int> _down = new();

    public readonly ConcurrentQueue<KeyPress> Keys = new();
    public readonly ConcurrentQueue<ClickPress> Clicks = new();

    public InputHooks(ActiveClock clock, bool keys, bool keysAll, bool clicks, IEnumerable<string> ignore)
    {
        _clock = clock;
        _keys = keys;
        _keysAll = keysAll;
        _clicks = clicks;
        _ignore = new HashSet<string>(ignore.Select(Normalize), StringComparer.OrdinalIgnoreCase);
    }

    public void Start()
    {
        if (!_keys && !_clicks) return;
        var ready = new ManualResetEventSlim();
        _thread = new Thread(() =>
        {
            _threadId = Native.GetCurrentThreadId();
            var mod = Native.GetModuleHandle(null);
            if (_keys) { _kbProc = KbProc; _kbHook = Native.SetWindowsHookEx(Native.WH_KEYBOARD_LL, _kbProc, mod, 0); }
            if (_clicks) { _msProc = MsProc; _msHook = Native.SetWindowsHookEx(Native.WH_MOUSE_LL, _msProc, mod, 0); }
            if ((_keys && _kbHook == IntPtr.Zero) || (_clicks && _msHook == IntPtr.Zero))
                Log.Write("Hook o'rnatilmadi: " + Marshal.GetLastWin32Error());
            ready.Set();
            while (Native.GetMessage(out var msg, IntPtr.Zero, 0, 0) > 0) { /* hooklar uchun xabar sikli */ }
            if (_kbHook != IntPtr.Zero) Native.UnhookWindowsHookEx(_kbHook);
            if (_msHook != IntPtr.Zero) Native.UnhookWindowsHookEx(_msHook);
        }) { IsBackground = true, Name = "InputHooks", Priority = ThreadPriority.AboveNormal };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
        ready.Wait(2000);
    }

    public void Dispose()
    {
        if (_thread == null) return;
        Native.PostThreadMessage(_threadId, Native.WM_QUIT, IntPtr.Zero, IntPtr.Zero);
        _thread.Join(1000);
        _thread = null;
    }

    private bool Recording => _clock.Started && !_clock.Paused;

    private IntPtr KbProc(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0)
        {
            try
            {
                var k = Marshal.PtrToStructure<Native.KBDLLHOOKSTRUCT>(lParam);
                var msg = (int)wParam;
                if (msg == Native.WM_KEYDOWN || msg == Native.WM_SYSKEYDOWN)
                {
                    var repeat = !_down.Add(k.vkCode);
                    if (!repeat && Recording) OnKey(k.vkCode);
                }
                else if (msg == Native.WM_KEYUP || msg == Native.WM_SYSKEYUP)
                {
                    _down.Remove(k.vkCode);
                }
            }
            catch { /* hook hech qachon yiqilmasligi kerak */ }
        }
        return Native.CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
    }

    private IntPtr MsProc(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0 && Recording)
        {
            var msg = (int)wParam;
            if (msg == Native.WM_LBUTTONDOWN || msg == Native.WM_RBUTTONDOWN)
            {
                var m = Marshal.PtrToStructure<Native.MSLLHOOKSTRUCT>(lParam);
                Clicks.Enqueue(new ClickPress(_clock.Elapsed, m.pt.X, m.pt.Y, msg == Native.WM_RBUTTONDOWN));
            }
        }
        return Native.CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
    }

    private static bool IsDown(int vk) => (Native.GetAsyncKeyState(vk) & 0x8000) != 0;

    private void OnKey(int vk)
    {
        if (IsModifier(vk)) return;
        var name = KeyName(vk);
        if (name == null) return;

        bool ctrl = IsDown(0x11), alt = IsDown(0x12), shift = IsDown(0x10), win = IsDown(0x5B) || IsDown(0x5C);
        bool special = IsSpecial(vk);
        if (!(ctrl || alt || win || special || _keysAll)) return;

        var parts = new List<string>(5);
        if (ctrl) parts.Add("Ctrl");
        if (alt) parts.Add("Alt");
        if (shift) parts.Add("Shift");
        if (win) parts.Add("Win");
        parts.Add(name);
        if (_ignore.Contains(string.Join("+", parts))) return;
        Keys.Enqueue(new KeyPress(_clock.Elapsed, parts.ToArray()));
    }

    public static string Normalize(string combo) =>
        string.Join("+", combo.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));

    private static bool IsModifier(int vk) => vk is 0x10 or 0x11 or 0x12 or 0xA0 or 0xA1 or 0xA2 or 0xA3 or 0xA4 or 0xA5 or 0x5B or 0x5C or 0x14 or 0x90 or 0x91;

    // F1–F24, Esc, Tab, Delete, Insert, PrintScreen
    private static bool IsSpecial(int vk) => (vk >= 0x70 && vk <= 0x87) || vk is 0x1B or 0x09 or 0x2E or 0x2D or 0x2C;

    public static string? KeyName(int vk)
    {
        if (vk >= 0x41 && vk <= 0x5A) return ((char)vk).ToString();
        if (vk >= 0x30 && vk <= 0x39) return ((char)vk).ToString();
        if (vk >= 0x70 && vk <= 0x87) return "F" + (vk - 0x6F);
        if (vk >= 0x60 && vk <= 0x69) return "Num " + (vk - 0x60);
        return vk switch
        {
            0x08 => "Backspace", 0x09 => "Tab", 0x0D => "Enter", 0x1B => "Esc", 0x20 => "Space",
            0x21 => "PgUp", 0x22 => "PgDn", 0x23 => "End", 0x24 => "Home",
            0x25 => "←", 0x26 => "↑", 0x27 => "→", 0x28 => "↓",
            0x2C => "PrtSc", 0x2D => "Insert", 0x2E => "Delete",
            0x6A => "Num *", 0x6B => "Num +", 0x6D => "Num -", 0x6E => "Num .", 0x6F => "Num /",
            0xBA => ";", 0xBB => "=", 0xBC => ",", 0xBD => "-", 0xBE => ".", 0xBF => "/", 0xC0 => "`",
            0xDB => "[", 0xDC => "\\", 0xDD => "]", 0xDE => "'",
            0x5D => "Menu",
            _ => null,
        };
    }
}
