using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace KAScreenRecorder.Recording;

/// <summary>FFmpeg bilan ishlash: kodlovchini aniqlash, videoni yozish, ovoz bilan birlashtirish.</summary>
public static class Ffmpeg
{
    public static bool Exists => File.Exists(Paths.FfmpegExe);

    private static string? _detected;
    private static readonly SemaphoreSlim DetectGate = new(1, 1);

    /// <summary>Kompyuterda ishlaydigan eng yaxshi H.264 kodlovchisi: nvenc → qsv → amf → x264.</summary>
    public static async Task<string> DetectEncoderAsync()
    {
        if (_detected != null) return _detected;
        await DetectGate.WaitAsync();
        try
        {
            if (_detected != null) return _detected;
            foreach (var enc in new[] { "nvenc", "amf", "mf" })
            {
                if (await ProbeAsync(enc)) { _detected = enc; break; }
            }
            _detected ??= "x264";
            Log.Write("Kodlovchi: " + _detected);
            return _detected;
        }
        finally { DetectGate.Release(); }
    }

    private static async Task<bool> ProbeAsync(string enc)
    {
        if (!Exists) return false;
        var args = "-hide_banner -loglevel error -f lavfi -i color=black:s=640x360:r=30 -frames:v 10 "
                   + "-pix_fmt " + PixFmt(enc) + " " + string.Join(' ', EncoderArgs(enc, "medium", 30, 640, 360)) + " -f null -";
        try
        {
            var (code, _) = await RunAsync(args, TimeSpan.FromSeconds(15));
            return code == 0;
        }
        catch { return false; }
    }

    public static string EncoderLabel(string enc) => enc switch
    {
        "nvenc" => "NVIDIA (NVENC)",
        "mf" => "Intel / boshqa (Media Foundation)",
        "qsv" => "Intel / boshqa (Media Foundation)",
        "amf" => "AMD (AMF)",
        _ => "Protsessor (x264)",
    };

    public static IEnumerable<string> EncoderArgs(string enc, string quality, int fps, int w, int h)
    {
        int q(int hi, int mid, int lo) => quality switch { "small" => lo, "medium" => mid, _ => hi };
        var gop = (fps * 2).ToString(CultureInfo.InvariantCulture);
        switch (enc)
        {
            case "nvenc":
                return new[] { "-c:v", "h264_nvenc", "-preset", "p4", "-rc", "vbr", "-cq", q(21, 25, 29).ToString(), "-b:v", "0", "-g", gop };
            case "amf":
                var qp = q(20, 24, 28).ToString();
                return new[] { "-c:v", "h264_amf", "-quality", "balanced", "-rc", "cqp", "-qp_i", qp, "-qp_p", qp, "-g", gop };
            case "mf":
            case "qsv":
            {
                // Media Foundation: Windows'ning o'z kodlovchisi (Intel/AMD/NVIDIA videokartasi orqali)
                var bpp = quality switch { "small" => 0.035, "medium" => 0.05, _ => 0.08 };
                var kbps = (long)Math.Max(1500, w * (double)h * fps * bpp / 1000);
                return new[] { "-c:v", "h264_mf", "-hw_encoding", "1", "-rate_control", "pc_vbr", "-b:v", kbps + "k", "-g", gop };
            }
            default:
                return new[] { "-c:v", "libx264", "-preset", "veryfast", "-crf", q(20, 23, 27).ToString(), "-g", gop };
        }
    }

    /// <summary>Video filtri: o'lcham, bo'sh joylarni qora bilan to'ldirish, BT.709 rang.</summary>
    public static string VideoFilter(int srcW, int srcH, int outW, int outH, string pixFmt, string scaleQuality = "fast")
    {
        var sb = new StringBuilder();
        if (srcW != outW || srcH != outH)
            sb.Append($"scale={outW}:{outH}:force_original_aspect_ratio=decrease:flags={(scaleQuality == "best" ? "lanczos" : "bicubic")}:out_color_matrix=bt709:out_range=tv,format={pixFmt},pad={outW}:{outH}:(ow-iw)/2:(oh-ih)/2:color=black");
        else
            sb.Append($"scale=out_color_matrix=bt709:out_range=tv,format={pixFmt}");
        sb.Append(",setsar=1");
        return sb.ToString();
    }

    public static string PixFmt(string enc) => enc is "mf" or "qsv" ? "nv12" : "yuv420p";

    public static async Task<(int code, string err)> RunAsync(string args, TimeSpan timeout)
    {
        var psi = new ProcessStartInfo(Paths.FfmpegExe, args)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            StandardErrorEncoding = Encoding.UTF8,
        };
        using var p = Process.Start(psi)!;
        var errTask = p.StandardError.ReadToEndAsync();
        _ = p.StandardOutput.ReadToEndAsync();
        using var cts = new CancellationTokenSource(timeout);
        try { await p.WaitForExitAsync(cts.Token); }
        catch (OperationCanceledException)
        {
            try { p.Kill(true); } catch { /* */ }
            return (-1, "timeout");
        }
        return (p.ExitCode, await errTask);
    }

    /// <summary>Video (mkv) va ovoz fayllarini MP4 ga birlashtiradi. Mikrofonga shovqin filtri qo'llanadi.</summary>
    public static async Task<(bool ok, string err)> MuxAsync(string video, string? mic, string? sys, RecordOptions o, string output)
    {
        var inputs = new List<string> { Q(video) };
        var filters = new List<string>();
        var labels = new List<string>();
        var idx = 1;
        string vol(int v) => (v / 100.0).ToString("0.00", CultureInfo.InvariantCulture);

        if (mic != null)
        {
            inputs.Add(Q(mic));
            var nr = o.Noise switch { 1 => "afftdn=nr=10:nf=-45:tn=1,", 2 => "afftdn=nr=18:nf=-40:tn=1,", 3 => "afftdn=nr=28:nf=-35:tn=1,", _ => "" };
            filters.Add($"[{idx}:a]aresample=48000,aformat=sample_fmts=fltp:channel_layouts=stereo,{nr}volume={vol(o.MicVolume)}[m]");
            labels.Add("[m]");
            idx++;
        }
        if (sys != null)
        {
            inputs.Add(Q(sys));
            filters.Add($"[{idx}:a]aresample=48000,aformat=sample_fmts=fltp:channel_layouts=stereo,volume={vol(o.SysVolume)}[s]");
            labels.Add("[s]");
            idx++;
        }

        var args = new StringBuilder("-hide_banner -loglevel error -y");
        foreach (var i in inputs) args.Append(" -i ").Append(i);
        if (labels.Count > 0)
        {
            var fc = string.Join(';', filters);
            fc += labels.Count == 2 ? ";[m][s]amix=inputs=2:duration=longest:normalize=0[a]" : $";{labels[0]}anull[a]";
            args.Append(" -filter_complex \"").Append(fc).Append('"');
            args.Append(" -map 0:v -map [a] -c:v copy -c:a aac -b:a 192k -shortest");
        }
        else
        {
            args.Append(" -map 0:v -c:v copy");
        }
        args.Append(" -movflags +faststart ").Append(Q(output));

        var (code, err) = await RunAsync(args.ToString(), TimeSpan.FromMinutes(30));
        if (code != 0) Log.Write("Mux xato: " + err);
        return (code == 0 && File.Exists(output) && new FileInfo(output).Length > 0, err);
    }

    public static async Task<double> DurationAsync(string file)
    {
        // ffmpeg -i chiqishidagi "Duration: 00:01:02.34" ni o'qiymiz
        var (_, err) = await RunAsync($"-hide_banner -i {Q(file)}", TimeSpan.FromSeconds(15));
        var i = err.IndexOf("Duration:", StringComparison.Ordinal);
        if (i < 0) return 0;
        var s = err.Substring(i + 9).Trim().Split(',')[0];
        return TimeSpan.TryParse(s, CultureInfo.InvariantCulture, out var t) ? t.TotalSeconds : 0;
    }

    public static string Q(string path) => "\"" + path.Replace("\"", "") + "\"";
}

/// <summary>Xom kadrlarni (BGRA) ffmpeg ga yuboradi. Alohida oqim — yozish taymeri bir tekis qoladi.</summary>
public sealed class VideoWriter : IDisposable
{
    private readonly Process _p;
    private readonly Stream _stdin;
    private readonly Thread _thread;
    private readonly System.Collections.Concurrent.BlockingCollection<byte[]> _queue = new(boundedCapacity: 6);
    private readonly System.Collections.Concurrent.ConcurrentBag<byte[]> _pool = new();
    private readonly StringBuilder _err = new();
    public readonly int FrameBytes;
    public volatile bool Failed;
    public long Frames;

    public VideoWriter(int srcW, int srcH, int outW, int outH, int fps, string encoder, string quality, string? path, string scaleQuality = "fast")
    {
        FrameBytes = srcW * srcH * 4;
        var args = new List<string>
        {
            "-hide_banner", "-loglevel", "error", "-y",
            "-f", "rawvideo", "-pix_fmt", "bgr0", "-video_size", $"{srcW}x{srcH}", "-framerate", fps.ToString(CultureInfo.InvariantCulture),
            "-i", "pipe:0",
            "-vf", Ffmpeg.VideoFilter(srcW, srcH, outW, outH, Ffmpeg.PixFmt(encoder), scaleQuality),
        };
        args.AddRange(Ffmpeg.EncoderArgs(encoder, quality, fps, outW, outH));
        args.AddRange(new[] { "-pix_fmt", Ffmpeg.PixFmt(encoder) });
        args.AddRange(new[] { "-color_primaries", "bt709", "-color_trc", "bt709", "-colorspace", "bt709", "-an" });
        args.AddRange(path == null ? new[] { "-f", "null", "-" } : new[] { "-f", "matroska", path });

        var psi = new ProcessStartInfo(Paths.FfmpegExe)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardError = true,
        };
        foreach (var a in args) psi.ArgumentList.Add(a);
        _p = Process.Start(psi)!;
        try { _p.PriorityClass = ProcessPriorityClass.AboveNormal; } catch { /* */ }
        _p.ErrorDataReceived += (_, e) => { if (e.Data != null) lock (_err) _err.AppendLine(e.Data); };
        _p.BeginErrorReadLine();
        _stdin = _p.StandardInput.BaseStream;
        Log.Write("ffmpeg video: " + string.Join(' ', args));

        _thread = new Thread(Loop) { IsBackground = true, Name = "VideoWriter", Priority = ThreadPriority.AboveNormal };
        _thread.Start();
    }

    private static readonly byte[] Repeat = Array.Empty<byte>();
    private byte[]? _last;

    public byte[] Rent() => _pool.TryTake(out var b) ? b : new byte[FrameBytes];

    /// <summary>Oldingi kadrni yana bir marta yuboradi (nusxa olinmaydi).</summary>
    public void EnqueueRepeat()
    {
        if (Failed) return;
        try { _queue.Add(Repeat); } catch (InvalidOperationException) { /* */ }
    }

    /// <summary>Kadrni navbatga qo'yadi (navbat to'lsa kutadi).</summary>
    public void Enqueue(byte[] frame)
    {
        if (Failed) { _pool.Add(frame); return; }
        try { _queue.Add(frame); }
        catch (InvalidOperationException) { /* yopilgan */ }
    }

    private void Loop()
    {
        foreach (var f in _queue.GetConsumingEnumerable())
        {
            var buf = ReferenceEquals(f, Repeat) ? _last : f;
            if (!Failed && buf != null)
            {
                try
                {
                    _stdin.Write(buf, 0, FrameBytes);
                    Interlocked.Increment(ref Frames);
                }
                catch (Exception ex)
                {
                    Failed = true;
                    Log.Write("ffmpeg ga yozib bo'lmadi: " + ex.Message + " / " + Error);
                }
            }
            if (!ReferenceEquals(f, Repeat))
            {
                if (_last != null) _pool.Add(_last);
                _last = f;
            }
        }
    }

    public string Error { get { lock (_err) return _err.ToString(); } }

    /// <summary>Navbatni tugatib, ffmpeg yopilishini kutadi.</summary>
    public async Task<bool> FinishAsync()
    {
        _queue.CompleteAdding();
        await Task.Run(() => _thread.Join());
        try { _stdin.Flush(); _stdin.Close(); } catch { /* */ }
        using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        try { await _p.WaitForExitAsync(cts.Token); }
        catch (OperationCanceledException) { try { _p.Kill(true); } catch { /* */ } return false; }
        if (_p.ExitCode != 0) Log.Write("ffmpeg video xato: " + Error);
        return _p.ExitCode == 0 && !Failed;
    }

    public void Dispose()
    {
        try { if (!_p.HasExited) _p.Kill(true); } catch { /* */ }
        _p.Dispose();
        _queue.Dispose();
    }
}
