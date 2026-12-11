using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using KAScreenRecorder.Recording;
using KAScreenRecorder.Ui;
using WinForms = System.Windows.Forms;

namespace KAScreenRecorder;

/// <summary>Yozish jarayonini boshqaradi: oynani yashirish, sanoq, tray, global tugmalar, natija.</summary>
public sealed class RecorderController
{
    private readonly MainWindow _win;
    private readonly HotkeyManager _hotkeys;
    private readonly TrayIcon _tray;
    private readonly DispatcherTimer _timer;
    private RecordingSession? _session;
    private RecordOptions? _opts;
    private bool _busy;
    private System.Drawing.Rectangle _monitor;
    private JsonObject _hotkeyMap = new()
    {
        ["startStop"] = "Ctrl+Shift+F9",
        ["pause"] = "Ctrl+Shift+F10",
        ["marker"] = "Ctrl+Shift+F8",
        ["cursor"] = "Ctrl+Shift+H",
    };

    public string State => _session == null ? (_busy ? "busy" : "idle") : (_session.IsPaused ? "paused" : "recording");

    public RecorderController(MainWindow win, HotkeyManager hotkeys)
    {
        _win = win;
        _hotkeys = hotkeys;
        _tray = new TrayIcon(ShowWindow, () => _ = StopAsync(), TogglePause, Marker);
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _timer.Tick += (_, _) =>
        {
            if (_session == null) return;
            _tray.SetRecording(_session.Clock.Elapsed, _session.IsPaused);
            _win.PostEvent("tick", new { seconds = _session.Clock.Elapsed.TotalSeconds, paused = _session.IsPaused, markers = _session.MarkerCount });
        };
        win.Closed += (_, _) => _tray.Dispose();
    }

    public void ShowWindow()
    {
        _win.Show();
        if (_win.WindowState == WindowState.Minimized) _win.WindowState = WindowState.Normal;
        _win.Activate();
    }

    /// <summary>Global tugmalarni qayta o'rnatadi. Band bo'lganlar ro'yxati qaytadi.</summary>
    public object ApplyHotkeys(JsonNode? map)
    {
        if (map is JsonObject o)
            foreach (var k in new[] { "startStop", "pause", "marker", "cursor" })
                if (o[k]?.GetValue<string>() is { Length: > 0 } v) _hotkeyMap[k] = v;
        _hotkeys.Clear();
        var failed = new List<string>();
        void Reg(string key, Action a)
        {
            var combo = _hotkeyMap[key]!.GetValue<string>();
            if (!_hotkeys.Register(combo, a)) failed.Add(combo);
        }
        Reg("startStop", () => { if (_session != null) _ = StopAsync(); else _win.PostEvent("hotkeyStart", null); });
        Reg("pause", TogglePause);
        Reg("marker", Marker);
        Reg("cursor", () => _session?.ToggleCursorHighlight());
        return new { failed };
    }

    public string[] AppHotkeyList() => _hotkeyMap.Select(kv => kv.Value!.GetValue<string>()).ToArray();

    // ======================= Boshlash =======================
    public async Task<object> StartAsync(JsonNode? args)
    {
        if (_session != null || _busy) throw new Exception("Yozish allaqachon ketmoqda.");
        _busy = true;
        try
        {
            var o = RecordOptions.From(args);
            o.AppHotkeys = AppHotkeyList();
            if (string.IsNullOrWhiteSpace(o.Folder))
                o.Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "KA Screen Recorder");
            if (!Ffmpeg.Exists) throw new Exception("ffmpeg.exe topilmadi. Dasturni qayta o'rnating.");

            var screens = WinForms.Screen.AllScreens;
            var scr = o.Monitor >= 0 && o.Monitor < screens.Length ? screens[o.Monitor] : WinForms.Screen.PrimaryScreen!;
            _monitor = scr.Bounds;

            // Oynani yashiramiz (videoga tushmasin)
            if (o.HideWindow) _win.Hide();
            else _win.WindowState = WindowState.Minimized;
            await Task.Delay(250);

            System.Drawing.Rectangle? region = null;
            if (o.Mode == "region")
            {
                region = await new RegionPicker(_monitor).PickAsync();
                if (region == null) { RestoreAfterCancel(); return new { started = false }; }
            }
            if (o.Mode == "window")
            {
                var h = new IntPtr(o.WindowHandle);
                if (Native.IsWindow(h))
                {
                    if (Native.IsIconic(h)) Native.ShowWindow(h, Native.SW_RESTORE);
                    Native.SetForegroundWindow(h);
                }
            }

            if (o.Countdown)
            {
                var ok = await new CountdownWindow(_monitor).RunAsync(3);
                if (!ok) { RestoreAfterCancel(); return new { started = false }; }
            }

            if (o.FocusIcons || o.FocusNotifications) FocusMode.Enable(o.FocusIcons, o.FocusNotifications);

            var s = new RecordingSession(o, region);
            try { await s.StartAsync(); }
            catch
            {
                s.Abort();
                FocusMode.Restore();
                throw;
            }
            _session = s;
            _opts = o;
            _timer.Start();
            _tray.SetRecording(TimeSpan.Zero, false);
            var (w, hgt) = s.OutputSize;
            _win.PostEvent("state", new { state = "recording", encoder = Ffmpeg.EncoderLabel(s.Encoder), width = w, height = hgt });
            return new { started = true };
        }
        catch
        {
            if (_session == null) RestoreAfterCancel();
            throw;
        }
        finally { _busy = false; }
    }

    private void RestoreAfterCancel()
    {
        ShowWindow();
        _win.PostEvent("state", new { state = "idle" });
    }

    public void TogglePause()
    {
        if (_session == null) return;
        if (_session.IsPaused) _session.Resume(); else _session.Pause();
        _tray.SetRecording(_session.Clock.Elapsed, _session.IsPaused);
        _win.PostEvent("state", new { state = _session.IsPaused ? "paused" : "recording" });
        ToastWindow.Show(_session.IsPaused ? "Pauza" : "Davom etmoqda", _monitor, 1000);
    }

    public void Marker()
    {
        if (_session == null || _opts == null || !_opts.Markers) return;
        var t = _session.AddMarker();
        ToastWindow.Show($"Marker #{_session.MarkerCount}  ·  {RecordingSession.Fmt(t)}", _monitor);
    }

    // ======================= To'xtatish =======================
    public async Task<object?> StopAsync()
    {
        var s = _session;
        if (s == null || _busy) return null;
        _busy = true;
        _session = null;
        _timer.Stop();
        _tray.SetIdle();
        try
        {
            _win.PostEvent("state", new { state = "saving", text = "Saqlanmoqda…" });
            ShowWindow();
            var res = await s.StopAsync(text => _win.Dispatcher.Invoke(() => _win.PostEvent("state", new { state = "saving", text })));
            FocusMode.Restore();
            if (res.Ok && res.Path != null)
            {
                Library.Add(new Library.Item
                {
                    Path = res.Path, Created = DateTime.Now, Duration = res.Duration, Size = res.Size,
                    Markers = res.Markers, Mode = res.Mode, Vertical = res.Vertical,
                });
            }
            ShowWindow();
            _win.PostEvent("recorded", res);
            _win.PostEvent("state", new { state = "idle" });
            return res;
        }
        catch (Exception ex)
        {
            Log.Write("To'xtatish xatosi: " + ex);
            FocusMode.Restore();
            ShowWindow();
            _win.PostEvent("recorded", new RecordingResult { Ok = false, Error = ex.Message });
            _win.PostEvent("state", new { state = "idle" });
            return null;
        }
        finally { _busy = false; }
    }

    /// <summary>Dastur yopilayotganda yozuv ketayotgan bo'lsa — saqlab qolamiz.</summary>
    public bool IsActive => _session != null || _busy;
}
