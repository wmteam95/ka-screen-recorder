using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using KAScreenRecorder.Recording;
using WinForms = System.Windows.Forms;

namespace KAScreenRecorder;

/// <summary>WebView2 dagi JS dan kelgan buyruqlarni bajaradi.</summary>
public sealed class Bridge
{
    private readonly MainWindow _owner;
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Bridge(MainWindow owner) => _owner = owner;

    private RecorderController Rec => _owner.Recorder ?? throw new Exception("Dastur hali tayyor emas");

    public async Task<object?> HandleAsync(string cmd, JsonNode? a)
    {
        string S(string key) => a?[key]?.GetValue<string>() ?? throw new Exception($"'{key}' parametri kerak");
        string? So(string key) => a?[key]?.GetValue<string>();

        switch (cmd)
        {
            case "appInfo":
                return new
                {
                    version = UpdateService.CurrentVersion,
                    dataDir = Paths.Data,
                    ffmpeg = Ffmpeg.Exists,
                    defaultFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "KA Screen Recorder"),
                    state = _owner.Recorder?.State ?? "idle",
                };

            case "loadData":
                return UserData.Load();

            case "saveData":
                UserData.Save(S("json"));
                return true;

            case "monitors":
                return WinForms.Screen.AllScreens.Select((s, i) => new
                {
                    index = i, name = $"Monitor {i + 1}", primary = s.Primary,
                    x = s.Bounds.X, y = s.Bounds.Y, width = s.Bounds.Width, height = s.Bounds.Height,
                }).ToList();

            case "listWindows":
                return WindowList.Get(_owner.Handle);

            case "audioDevices":
                return AudioDevices.List();

            case "audioLevels":
                return AudioDevices.Levels(So("mic") ?? "", So("output") ?? "");

            case "stopLevels":
                AudioDevices.StopMonitor();
                return true;

            case "detectEncoder":
            {
                var e = await Ffmpeg.DetectEncoderAsync();
                return new { id = e, label = Ffmpeg.EncoderLabel(e) };
            }

            case "start":
                AudioDevices.StopMonitor();
                return await Rec.StartAsync(a?["options"]);

            case "stop":
                return await Rec.StopAsync();

            case "pause":
                Rec.TogglePause();
                return true;

            case "marker":
                Rec.Marker();
                return true;

            case "applyHotkeys":
                return Rec.ApplyHotkeys(a?["map"]);

            case "pickFolder":
            {
                using var dlg = new WinForms.FolderBrowserDialog
                {
                    Description = "Videolar saqlanadigan papkani tanlang",
                    UseDescriptionForTitle = true,
                    SelectedPath = So("current") ?? "",
                };
                return new { path = dlg.ShowDialog() == WinForms.DialogResult.OK ? dlg.SelectedPath : null };
            }

            case "diskSpace":
            {
                var folder = S("folder");
                try
                {
                    var root = Path.GetPathRoot(Path.GetFullPath(folder));
                    var d = new DriveInfo(root!);
                    return new { free = d.AvailableFreeSpace, total = d.TotalSize };
                }
                catch { return new { free = -1L, total = -1L }; }
            }

            case "listRecordings":
                return Library.List(S("folder"));

            case "openFile":
                Library.Open(S("path"));
                return true;

            case "showInFolder":
                Library.ShowInFolder(S("path"));
                return true;

            case "openFolder":
            {
                var f = S("folder");
                Directory.CreateDirectory(f);
                Library.ShowInFolder(f);
                return true;
            }

            case "renameRecording":
                return new { path = Library.Rename(S("path"), S("name")) };

            case "deleteRecording":
                Library.Delete(S("path"));
                return true;

            case "readText":
            {
                var p = S("path");
                var ext = Path.GetExtension(p).ToLowerInvariant();
                if (ext != ".txt" && ext != ".srt") throw new Exception("Ruxsat etilmagan fayl");
                return File.Exists(p) ? await File.ReadAllTextAsync(p) : "";
            }

            case "speedTest":
            {
                if (_owner.Recorder?.IsActive == true) throw new Exception("Avval yozishni to'xtating.");
                AudioDevices.StopMonitor();
                var o = RecordOptions.From(a?["options"]);
                return await SpeedTest.RunAsync(o, (pct, text) => _owner.PostEvent("speedProgress", new { pct, text }));
            }

            case "checkUpdate":
                return await UpdateService.CheckAsync();

            case "installUpdate":
                if (_owner.Recorder?.IsActive == true) throw new Exception("Avval yozishni to'xtating.");
                await UpdateService.InstallAsync(S("url"), S("version"));
                return true;

            case "projects":
            {
                // Loyihalar ro'yxati saytdan olinadi (umaxmudov.uz/loyihalar)
                using var cts = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(20));
                return await UpdateService.Http.GetStringAsync("https://umaxmudov.uz/api/portfolio", cts.Token);
            }

            case "openExternal":
            {
                var url = S("url");
                if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || (u.Scheme != "https" && u.Scheme != "http"))
                    throw new Exception("Noto'g'ri havola");
                MainWindow.OpenExternal(u.AbsoluteUri);
                return true;
            }

            case "openLog":
                Library.ShowInFolder(Paths.LogFile);
                return true;

            default:
                throw new Exception("Noma'lum buyruq: " + cmd);
        }
    }
}

/// <summary>Yozish mumkin bo'lgan ochiq oynalar ro'yxati.</summary>
public static class WindowList
{
    public static object Get(IntPtr self)
    {
        var items = new List<object>();
        var shell = Native.FindWindow("Progman", null);
        Native.EnumWindows((h, _) =>
        {
            if (h == self || h == shell || !Native.IsWindowVisible(h)) return true;
            var title = Native.WindowText(h);
            if (string.IsNullOrWhiteSpace(title)) return true;
            var ex = Native.GetWindowLong(h, Native.GWL_EXSTYLE);
            if ((ex & Native.WS_EX_TOOLWINDOW) != 0) return true;
            if (Native.DwmGetWindowAttribute(h, Native.DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0) return true;
            if (Native.GetWindow(h, 4 /*GW_OWNER*/) != IntPtr.Zero) return true;
            var b = Native.WindowBounds(h);
            if (b.Right - b.Left < 100 || b.Bottom - b.Top < 80) return true;
            string proc = "";
            try
            {
                Native.GetWindowThreadProcessId(h, out var pid);
                proc = System.Diagnostics.Process.GetProcessById((int)pid).ProcessName;
            }
            catch { /* */ }
            items.Add(new { handle = h.ToInt64(), title, process = proc, width = b.Right - b.Left, height = b.Bottom - b.Top });
            return true;
        }, IntPtr.Zero);
        return items;
    }
}
