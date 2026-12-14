using System;
using System.IO;
using System.Threading.Tasks;
using KAScreenRecorder.Recording;
using NAudio.Wave;

namespace KAScreenRecorder;

/// <summary>
/// CI uchun tezkor sinov: KAScreenRecorder.exe --selftest
/// Ekranni bir necha soniya yozadi, ovoz bilan birlashtiradi va natijani tekshiradi. 0 = hammasi joyida.
/// </summary>
public static class SelfTest
{
    public static async Task<int> RunAsync()
    {
        var dir = Path.Combine(Path.GetTempPath(), "kasr-selftest");
        try
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(dir);
            Log.Write("=== SELFTEST ===");
            if (!Ffmpeg.Exists) { Log.Write("FAIL: ffmpeg yo'q"); return 2; }

            var enc = await Ffmpeg.DetectEncoderAsync();
            Log.Write("Encoder: " + enc);

            // 1) Butun ekran, ovozsiz
            var r1 = await Record(new RecordOptions { Mode = "full", Folder = dir, FileName = "full", MicEnabled = false, SysEnabled = false, OutHeight = 720, MouseStyle = "glow" }, 3);
            if (!await Check(r1, 2.0, 4.5)) return 3;

            // 2) Sichqonchaga ergashish, vertikal
            var r2 = await Record(new RecordOptions { Mode = "follow", Vertical = true, FollowHeight = 720, Folder = dir, FileName = "follow", MicEnabled = false, SysEnabled = false, MouseStyle = "spot", CursorScale = 150 }, 2);
            if (!await Check(r2, 1.2, 3.5)) return 4;

            // 2b) Eski usul (GDI) ham ishlashi kerak
            var r3 = await Record(new RecordOptions { Mode = "full", Folder = dir, FileName = "gdi", MicEnabled = false, SysEnabled = false, OutHeight = 720, CaptureMethod = "gdi", MouseStyle = "dot" }, 2);
            if (!await Check(r3, 1.2, 3.5)) return 8;

            // 2c) Tezlik sinovi
            var st = await SpeedTest.RunAsync(new RecordOptions(), (p, t) => Log.Write($"  sinov {p}%: {t}"));
            Log.Write("Tezlik sinovi: " + System.Text.Json.JsonSerializer.Serialize(st));

            // 3) Ovozni birlashtirish (shovqin filtri bilan)
            var mic = Path.Combine(dir, "mic.wav");
            var sys = Path.Combine(dir, "sys.wav");
            WriteTone(mic, new WaveFormat(44100, 16, 1), 3);
            WriteTone(sys, WaveFormat.CreateIeeeFloatWaveFormat(48000, 2), 3);
            var video = Path.Combine(dir, "v.mkv");
            var (code, err) = await Ffmpeg.RunAsync($"-hide_banner -loglevel error -y -f lavfi -i testsrc=s=640x360:r=30:d=3 -c:v libx264 -pix_fmt yuv420p {Ffmpeg.Q(video)}", TimeSpan.FromSeconds(60));
            if (code != 0) { Log.Write("FAIL: test video: " + err); return 5; }
            var outp = Path.Combine(dir, "mux.mp4");
            var (ok, merr) = await Ffmpeg.MuxAsync(video, mic, sys, new RecordOptions { Noise = 2 }, outp);
            if (!ok) { Log.Write("FAIL: mux: " + merr); return 6; }
            var d = await Ffmpeg.DurationAsync(outp);
            Log.Write($"Mux davomiyligi: {d:0.00}s");
            if (d < 2.5 || d > 3.6) { Log.Write("FAIL: mux davomiyligi"); return 7; }

            Log.Write("SELFTEST OK");
            return 0;
        }
        catch (Exception ex)
        {
            Log.Write("FAIL: " + ex);
            return 1;
        }
    }

    private static async Task<RecordingResult> Record(RecordOptions o, int seconds)
    {
        var s = new RecordingSession(o, null);
        await s.StartAsync();
        await Task.Delay(TimeSpan.FromSeconds(seconds) / 2);
        s.AddMarker();
        await Task.Delay(TimeSpan.FromSeconds(seconds) / 2);
        return await s.StopAsync(t => Log.Write(t));
    }

    private static async Task<bool> Check(RecordingResult r, double min, double max)
    {
        if (!r.Ok || r.Path == null || !File.Exists(r.Path)) { Log.Write("FAIL: " + r.Error); return false; }
        var d = await Ffmpeg.DurationAsync(r.Path);
        Log.Write($"OK {Path.GetFileName(r.Path)}: {r.Width}x{r.Height}, {d:0.00}s, {r.Size} bayt, markerlar: {r.Markers}, usul: {r.CaptureMethod}, ulgurmadi: {r.DupPercent}%");
        foreach (var w in r.Warnings) Log.Write("  ogohlantirish: " + w);
        if (d < min || d > max) { Log.Write($"FAIL: davomiylik {d}"); return false; }
        return true;
    }

    private static void WriteTone(string path, WaveFormat f, int seconds)
    {
        using var w = new WaveFileWriter(path, f);
        var n = f.SampleRate * seconds;
        for (var i = 0; i < n; i++)
        {
            var v = (float)(0.2 * Math.Sin(2 * Math.PI * 440 * i / f.SampleRate));
            for (var ch = 0; ch < f.Channels; ch++)
            {
                w.WriteSample(v);
            }
        }
    }
}
