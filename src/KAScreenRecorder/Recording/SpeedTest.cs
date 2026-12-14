using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace KAScreenRecorder.Recording;

/// <summary>
/// Tezlik sinovi: ekranni bir necha sozlamada "kutmasdan" yozib (faylga saqlamay),
/// kompyuter sekundiga nechta kadrni ulgurishini o'lchaydi va mos sozlamani tavsiya qiladi.
/// </summary>
public static class SpeedTest
{
    public sealed class Row
    {
        public string Name { get; set; } = "";
        public int Height { get; set; }
        public int Fps { get; set; }
        public double Got { get; set; }
        public string Verdict { get; set; } = "";   // ok | edge | bad
    }

    public static async Task<object> RunAsync(RecordOptions baseOpts, Action<int, string> progress)
    {
        var screens = Screen.AllScreens;
        var mon = baseOpts.Monitor >= 0 && baseOpts.Monitor < screens.Length ? screens[baseOpts.Monitor].Bounds : Screen.PrimaryScreen!.Bounds;
        var hi = Math.Min(1080, mon.Height);
        var configs = new List<(int h, int fps)> { (hi, 60), (hi, 30) };
        if (mon.Height > 720) { configs.Add((720, 60)); configs.Add((720, 30)); }

        var encoder = baseOpts.Encoder == "auto" ? await Ffmpeg.DetectEncoderAsync() : baseOpts.Encoder;
        var rows = new List<Row>();
        string method = "";
        double capMs = 0;
        var step = 0;
        foreach (var (h, fps) in configs)
        {
            progress((int)(100.0 * step / configs.Count), $"{h}p · {fps} fps sinovi…");
            var o = new RecordOptions
            {
                Mode = "full", Monitor = baseOpts.Monitor, OutHeight = h >= mon.Height ? 0 : h, Fps = fps,
                Quality = baseOpts.Quality, Encoder = encoder, CaptureMethod = baseOpts.CaptureMethod, ScaleQuality = baseOpts.ScaleQuality,
                MicEnabled = false, SysEnabled = false, ShowKeys = false, ClickEffect = false,
                MouseStyle = baseOpts.MouseStyle, HlSize = baseOpts.HlSize, HlOpacity = baseOpts.HlOpacity, HlColor = baseOpts.HlColor,
                CursorScale = baseOpts.CursorScale, Folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "kasr-speed"), FileName = "speed",
            };
            var s = new RecordingSession(o, null) { Benchmark = true };
            await s.StartAsync();
            await Task.Delay(2500);
            var (got, cap, m) = await s.StopBenchmarkAsync();
            method = m; capMs = Math.Max(capMs, cap);
            var verdict = got >= fps * 1.1 ? "ok" : got >= fps * 0.9 ? "edge" : "bad";
            rows.Add(new Row { Name = $"{h}p · {fps} fps", Height = h, Fps = fps, Got = Math.Round(Math.Min(got, 999), 0), Verdict = verdict });
            Log.Write($"Tezlik sinovi {h}p{fps}: {got:0.0} fps ({m}, olish {cap:0.0} ms)");
            step++;
        }
        progress(100, "Tayyor");

        // Tavsiya: avval 1080p/hi 30 fps, so'ng 720p 30 fps; 60 fps faqat bemalol ulgursa
        Row? rec = rows.Find(r => r.Height == hi && r.Fps == 30 && r.Verdict == "ok")
                   ?? rows.Find(r => r.Height == 720 && r.Fps == 30 && r.Verdict == "ok")
                   ?? rows.Find(r => r.Fps == 30 && r.Verdict == "edge")
                   ?? rows[^1];
        return new
        {
            method,
            encoder = Ffmpeg.EncoderLabel(encoder),
            captureMs = Math.Round(capMs, 1),
            rows,
            recommend = new { height = rec.Height, fps = rec.Fps, name = rec.Name, ok = rec.Verdict == "ok", native = rec.Height >= mon.Height },
        };
    }
}
