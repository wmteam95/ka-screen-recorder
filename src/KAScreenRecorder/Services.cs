using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows.Interop;
using WinForms = System.Windows.Forms;

namespace KAScreenRecorder;

/// <summary>Global tugmalar (dastur yashirin bo'lsa ham ishlaydi).</summary>
public sealed class HotkeyManager : IDisposable
{
    private readonly HwndSource _src;
    private readonly Dictionary<int, Action> _actions = new();
    private int _nextId = 0x5100;

    public HotkeyManager(HwndSource src)
    {
        _src = src;
        _src.AddHook(Hook);
    }

    private IntPtr Hook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Native.WM_HOTKEY && _actions.TryGetValue(wParam.ToInt32(), out var a))
        {
            handled = true;
            try { a(); } catch (Exception ex) { Log.Write("Hotkey: " + ex); }
        }
        return IntPtr.Zero;
    }

    public void Clear()
    {
        foreach (var id in _actions.Keys) Native.UnregisterHotKey(_src.Handle, id);
        _actions.Clear();
    }

    /// <summary>"Ctrl+Shift+F9" kabi matnni ro'yxatdan o'tkazadi. Band bo'lsa false.</summary>
    public bool Register(string combo, Action action)
    {
        if (!TryParse(combo, out var mods, out var vk)) return false;
        var id = _nextId++;
        if (!Native.RegisterHotKey(_src.Handle, id, mods | Native.MOD_NOREPEAT, vk)) return false;
        _actions[id] = action;
        return true;
    }

    public static bool TryParse(string combo, out uint mods, out uint vk)
    {
        mods = 0; vk = 0;
        foreach (var raw in combo.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            switch (raw.ToLowerInvariant())
            {
                case "ctrl": mods |= Native.MOD_CONTROL; break;
                case "alt": mods |= Native.MOD_ALT; break;
                case "shift": mods |= Native.MOD_SHIFT; break;
                case "win": mods |= Native.MOD_WIN; break;
                default:
                    var k = raw.ToUpperInvariant();
                    if (k.Length == 1 && char.IsLetterOrDigit(k[0])) vk = k[0];
                    else if (k.StartsWith('F') && int.TryParse(k[1..], out var f) && f >= 1 && f <= 24) vk = (uint)(0x6F + f);
                    else vk = k switch
                    {
                        "SPACE" => 0x20, "ENTER" => 0x0D, "TAB" => 0x09, "ESC" => 0x1B, "HOME" => 0x24, "END" => 0x23,
                        "PGUP" => 0x21, "PGDN" => 0x22, "INSERT" => 0x2D, "DELETE" => 0x2E, "PAUSE" => 0x13,
                        _ => 0,
                    };
                    break;
            }
        }
        return vk != 0;
    }

    public void Dispose()
    {
        Clear();
        _src.RemoveHook(Hook);
    }
}

/// <summary>Bildirishnomalar maydonidagi ikonka (yozish holati, taymer, menyu).</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly WinForms.NotifyIcon _icon;
    private readonly System.Drawing.Icon _app, _rec, _pause;
    private readonly WinForms.ToolStripMenuItem _stop, _pause2, _marker, _open;

    public TrayIcon(Action open, Action stop, Action pause, Action marker)
    {
        System.Drawing.Icon Load(string f) => File.Exists(Path.Combine(Paths.AppDir, f)) ? new System.Drawing.Icon(Path.Combine(Paths.AppDir, f)) : System.Drawing.SystemIcons.Application;
        _app = Load("app.ico"); _rec = Load("rec.ico"); _pause = Load("pause.ico");
        _open = new WinForms.ToolStripMenuItem("Oynani ochish", null, (_, _) => open());
        _stop = new WinForms.ToolStripMenuItem("To'xtatish va saqlash", null, (_, _) => stop());
        _pause2 = new WinForms.ToolStripMenuItem("Pauza", null, (_, _) => pause());
        _marker = new WinForms.ToolStripMenuItem("Marker qo'yish", null, (_, _) => marker());
        var menu = new WinForms.ContextMenuStrip();
        menu.Items.AddRange(new WinForms.ToolStripItem[] { _stop, _pause2, _marker, new WinForms.ToolStripSeparator(), _open });
        _icon = new WinForms.NotifyIcon { Icon = _app, Text = "KA Screen Recorder", Visible = true, ContextMenuStrip = menu };
        _icon.MouseClick += (_, e) => { if (e.Button == WinForms.MouseButtons.Left) open(); };
        SetIdle();
    }

    public void SetIdle()
    {
        _icon.Icon = _app;
        _icon.Text = "KA Screen Recorder";
        _stop.Visible = _pause2.Visible = _marker.Visible = false;
    }

    public void SetRecording(TimeSpan t, bool paused)
    {
        _icon.Icon = paused ? _pause : _rec;
        var s = (paused ? "Pauza " : "Yozilmoqda ") + Recording.RecordingSession.Fmt(t);
        _icon.Text = s.Length > 63 ? s[..63] : s;
        _stop.Visible = _pause2.Visible = _marker.Visible = true;
        _pause2.Text = paused ? "Davom ettirish" : "Pauza";
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
    }
}

/// <summary>Yozuvlar ro'yxati (recordings.json). Fayllar o'zi foydalanuvchi papkasida turadi.</summary>
public static class Library
{
    private static readonly object Gate = new();

    public sealed class Item
    {
        public string Path { get; set; } = "";
        public DateTime Created { get; set; }
        public double Duration { get; set; }
        public long Size { get; set; }
        public int Markers { get; set; }
        public string Mode { get; set; } = "";
        public bool Vertical { get; set; }
    }

    private static List<Item> Read()
    {
        try
        {
            if (File.Exists(Paths.RecordingsFile))
                return JsonSerializer.Deserialize<List<Item>>(File.ReadAllText(Paths.RecordingsFile)) ?? new();
        }
        catch { /* */ }
        return new();
    }

    private static void Write(List<Item> items)
    {
        var tmp = Paths.RecordingsFile + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(items, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
        File.Move(tmp, Paths.RecordingsFile, true);
    }

    public static void Add(Item it)
    {
        lock (Gate)
        {
            var list = Read();
            list.RemoveAll(x => string.Equals(x.Path, it.Path, StringComparison.OrdinalIgnoreCase));
            list.Insert(0, it);
            Write(list);
        }
    }

    /// <summary>Ro'yxat: indeksdagi mavjud fayllar + papkadagi boshqa videolar.</summary>
    public static object List(string folder)
    {
        lock (Gate)
        {
            var list = Read();
            var alive = list.Where(x => File.Exists(x.Path)).ToList();
            if (alive.Count != list.Count) Write(alive);
            var known = new HashSet<string>(alive.Select(x => x.Path), StringComparer.OrdinalIgnoreCase);
            var result = alive.Select(x => new
            {
                path = x.Path, name = System.IO.Path.GetFileNameWithoutExtension(x.Path), ext = System.IO.Path.GetExtension(x.Path),
                created = x.Created, duration = x.Duration, size = new FileInfo(x.Path).Length, markers = x.Markers, mode = x.Mode, vertical = x.Vertical,
                srt = File.Exists(Companion(x.Path, ".srt")), markerFile = File.Exists(Companion(x.Path, "_markerlar.txt")),
            }).Cast<object>().ToList();
            try
            {
                if (Directory.Exists(folder))
                {
                    foreach (var f in Directory.EnumerateFiles(folder).Where(f => f.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".mkv", StringComparison.OrdinalIgnoreCase)))
                    {
                        if (known.Contains(f)) continue;
                        var fi = new FileInfo(f);
                        result.Add(new
                        {
                            path = f, name = System.IO.Path.GetFileNameWithoutExtension(f), ext = fi.Extension, created = fi.LastWriteTime, duration = 0.0,
                            size = fi.Length, markers = 0, mode = "", vertical = false,
                            srt = File.Exists(Companion(f, ".srt")), markerFile = File.Exists(Companion(f, "_markerlar.txt")),
                        });
                    }
                }
            }
            catch { /* */ }
            return result;
        }
    }

    public static string Companion(string video, string suffix) =>
        System.IO.Path.Combine(System.IO.Path.GetDirectoryName(video)!, System.IO.Path.GetFileNameWithoutExtension(video) + suffix);

    private static readonly string[] Suffixes = { ".srt", "_markerlar.txt" };

    public static string Rename(string path, string newName)
    {
        newName = Recording.RecordingSession.SafeName(newName);
        var dir = System.IO.Path.GetDirectoryName(path)!;
        var target = System.IO.Path.Combine(dir, newName + System.IO.Path.GetExtension(path));
        if (string.Equals(target, path, StringComparison.OrdinalIgnoreCase)) return path;
        if (File.Exists(target)) throw new Exception("Bu nomli fayl allaqachon bor.");
        File.Move(path, target);
        foreach (var s in Suffixes)
        {
            var c = Companion(path, s);
            if (File.Exists(c)) File.Move(c, Companion(target, s), true);
        }
        lock (Gate)
        {
            var list = Read();
            foreach (var x in list.Where(x => string.Equals(x.Path, path, StringComparison.OrdinalIgnoreCase))) x.Path = target;
            Write(list);
        }
        return target;
    }

    /// <summary>Videoni (va .srt, markerlar faylini) Savatchaga o'tkazadi.</summary>
    public static void Delete(string path)
    {
        foreach (var f in new[] { path }.Concat(Suffixes.Select(s => Companion(path, s))))
        {
            if (!File.Exists(f)) continue;
            Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(f, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
        }
        lock (Gate)
        {
            var list = Read();
            list.RemoveAll(x => string.Equals(x.Path, path, StringComparison.OrdinalIgnoreCase));
            Write(list);
        }
    }

    public static void ShowInFolder(string path)
    {
        if (File.Exists(path)) Process.Start("explorer.exe", $"/select,\"{path}\"");
        else if (Directory.Exists(path)) Process.Start("explorer.exe", $"\"{path}\"");
    }

    public static void Open(string path)
    {
        if (File.Exists(path)) Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }
}
