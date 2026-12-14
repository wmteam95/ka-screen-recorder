using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace KAScreenRecorder.Recording;

public sealed class RecordingResult
{
    public bool Ok { get; set; }
    public string? Path { get; set; }
    public string? SrtPath { get; set; }
    public string? MarkersPath { get; set; }
    public double Duration { get; set; }
    public long Size { get; set; }
    public int Markers { get; set; }
    public string? Error { get; set; }
    public List<string> Warnings { get; set; } = new();
    public string Mode { get; set; } = "";
    public bool Vertical { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public double DupPercent { get; set; }
    public string CaptureMethod { get; set; } = "";
}

/// <summary>Bitta yozuv: ekranni olish, effektlar, ffmpeg ga yuborish, ovoz, oxirida MP4 ga birlashtirish.</summary>
public sealed class RecordingSession
{
    private readonly RecordOptions _o;
    public readonly ActiveClock Clock = new();
    private readonly List<TimeSpan> _markers = new();
    private readonly List<string> _warnings = new();

    // Geometriya (haqiqiy piksellar)
    private readonly int _srcW, _srcH, _outW, _outH;
    private Rectangle _fixedRect;      // full / region
    private Rectangle _monitor;        // ergashish uchun boshlang'ich monitor
    private double _fx, _fy;            // ergashish kadri chap-yuqori burchagi (silliq)
    private double _tx, _ty;            // ergashish maqsadi

    private VideoWriter? _video;
    private AudioTrack? _mic, _sys;
    private InputHooks? _hooks;
    private OverlayRenderer? _overlay;
    private Thread? _thread;
    private volatile bool _running;
    private string _tempDir = "", _videoTemp = "", _baseName = "";
    private string _encoder = "x264";

    public string Encoder => _encoder;
    public int MarkerCount { get { lock (_markers) return _markers.Count; } }
    public bool IsPaused => Clock.Paused;

    public RecordingSession(RecordOptions o, Rectangle? region)
    {
        _o = o;
        var screens = Screen.AllScreens;
        var scr = o.Monitor >= 0 && o.Monitor < screens.Length ? screens[o.Monitor] : Screen.PrimaryScreen!;
        _monitor = scr.Bounds;

        switch (o.Mode)
        {
            case "region":
            {
                var r = region ?? _monitor;
                _fixedRect = new Rectangle(r.X, r.Y, Even(r.Width), Even(r.Height));
                (_srcW, _srcH) = (_fixedRect.Width, _fixedRect.Height);
                break;
            }
            case "window":
            {
                var h = new IntPtr(o.WindowHandle);
                if (!Native.IsWindow(h)) throw new Exception("Tanlangan oyna topilmadi. Qaytadan tanlang.");
                if (Native.IsIconic(h)) Native.ShowWindow(h, Native.SW_RESTORE);
                var b = Native.WindowBounds(h);
                _fixedRect = Rectangle.FromLTRB(b.Left, b.Top, b.Right, b.Bottom);
                (_srcW, _srcH) = (Even(Math.Max(64, _fixedRect.Width)), Even(Math.Max(64, _fixedRect.Height)));
                break;
            }
            case "follow":
            {
                var h = Math.Min(Even(o.FollowHeight), Even(_monitor.Height));
                var w = o.Vertical ? Even(h * 9 / 16) : Even(h * 16 / 9);
                if (w > _monitor.Width) { w = Even(_monitor.Width); h = Even(o.Vertical ? w * 16 / 9 : w * 9 / 16); }
                (_srcW, _srcH) = (w, h);
                Native.GetCursorPos(out var c);
                _fx = _tx = Math.Clamp(c.X - w / 2.0, _monitor.Left, _monitor.Right - w);
                _fy = _ty = Math.Clamp(c.Y - h / 2.0, _monitor.Top, _monitor.Bottom - h);
                break;
            }
            default:
            {
                if (o.Vertical)
                {
                    var h = Even(_monitor.Height);
                    var w = Even(h * 9 / 16);
                    _fixedRect = new Rectangle(_monitor.X + (_monitor.Width - w) / 2, _monitor.Y, w, h);
                }
                else _fixedRect = new Rectangle(_monitor.X, _monitor.Y, Even(_monitor.Width), Even(_monitor.Height));
                (_srcW, _srcH) = (_fixedRect.Width, _fixedRect.Height);
                break;
            }
        }

        // Chiqish o'lchami
        if (o.Vertical) (_outW, _outH) = (1080, 1920);
        else if (o.Mode == "follow" || o.OutHeight <= 0 || o.OutHeight >= _srcH) (_outW, _outH) = (_srcW, _srcH);
        else (_outW, _outH) = (Even((int)Math.Round(_srcW * (double)o.OutHeight / _srcH)), Even(o.OutHeight));
    }

    public (int w, int h) OutputSize => (_outW, _outH);

    private static int Even(int v) => Math.Max(2, v - (v & 1));

    // ======================= Boshlash =======================
    public async Task StartAsync()
    {
        if (!Ffmpeg.Exists) throw new Exception("ffmpeg.exe topilmadi. Dasturni qayta o'rnating.");
        Directory.CreateDirectory(_o.Folder);
        _tempDir = Path.Combine(_o.Folder, ".ka-temp");
        var di = Directory.CreateDirectory(_tempDir);
        try { di.Attributes |= FileAttributes.Hidden; } catch { /* */ }
        _baseName = SafeName(_o.FileName);
        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        _videoTemp = Path.Combine(_tempDir, $"{stamp}-video.mkv");

        _encoder = _o.Encoder == "auto" ? await Ffmpeg.DetectEncoderAsync() : _o.Encoder;
        _video = new VideoWriter(_srcW, _srcH, _outW, _outH, _o.Fps, _encoder, _o.Quality, Benchmark ? null : _videoTemp, _o.ScaleQuality);

        if (_o.MicEnabled)
        {
            _mic = AudioTrack.CreateMic(_o.MicDevice, Path.Combine(_tempDir, $"{stamp}-mic.wav"), Clock);
            if (_mic == null) _warnings.Add("Mikrofon topilmadi — ovozsiz yozildi.");
        }
        if (_o.SysEnabled)
        {
            _sys = AudioTrack.CreateLoopback(_o.SysDevice, Path.Combine(_tempDir, $"{stamp}-sys.wav"), Clock);
            if (_sys == null) _warnings.Add("Kompyuter ovozi qurilmasi topilmadi.");
        }

        _overlay = new OverlayRenderer(_o, _srcH);
        _hooks = new InputHooks(Clock, _o.ShowKeys, _o.KeysAll, _o.ClickEffect, _o.AppHotkeys);
        _hooks.Start();

        try { _mic?.Start(); } catch (Exception ex) { _warnings.Add("Mikrofonni yoqib bo'lmadi: " + ex.Message); _mic?.Dispose(); _mic = null; }
        try { _sys?.Start(); } catch (Exception ex) { _warnings.Add("Kompyuter ovozini yozib bo'lmadi: " + ex.Message); _sys?.Dispose(); _sys = null; }

        _running = true;
        Clock.Start();
        _thread = new Thread(CaptureLoop) { IsBackground = true, Name = "Capture", Priority = ThreadPriority.Highest };
        _thread.Start();
        Log.Write($"Yozish boshlandi: {_o.Mode} {_srcW}x{_srcH} -> {_outW}x{_outH} @{_o.Fps} {_encoder}");
    }

    public void Pause() => Clock.Pause();
    public void Resume() => Clock.Resume();

    public TimeSpan AddMarker()
    {
        var t = Clock.Elapsed;
        lock (_markers) _markers.Add(t);
        return t;
    }

    public bool ToggleCursorHighlight()
    {
        if (_overlay == null) return false;
        if (_o.MouseStyle == "none") return false;
        _overlay.CursorHighlight = !_overlay.CursorHighlight;
        return _overlay.CursorHighlight;
    }

    // ======================= Kadrlarni olish =======================
    // ----- Statistika (jurnal va ogohlantirish uchun) -----
    private long _statFrames, _statDups, _statReused;
    private double _statCaptureMs, _statFxMs;
    public string CaptureMethodUsed { get; private set; } = "GDI";
    public volatile bool Benchmark;          // Tezlik sinovi: kutmasdan, imkon qadar tez
    public long FramesDone => _statFrames + _statReused;

    private unsafe void CaptureLoop()
    {
        Native.timeBeginPeriod(1);
        var screenDc = Native.GetDC(IntPtr.Zero);
        var memDc = Native.CreateCompatibleDC(screenDc);
        var bmi = new Native.BITMAPINFOHEADER
        {
            biSize = Marshal.SizeOf<Native.BITMAPINFOHEADER>(),
            biWidth = _srcW,
            biHeight = -_srcH, // yuqoridan pastga
            biPlanes = 1,
            biBitCount = 32,
        };
        var dib = Native.CreateDIBSection(screenDc, ref bmi, 0, out var bits, IntPtr.Zero, 0);
        var old = Native.SelectObject(memDc, dib);
        var bitmap = new Bitmap(_srcW, _srcH, _srcW * 4, PixelFormat.Format32bppRgb, bits);
        var g = Graphics.FromImage(bitmap);
        var frameBytes = _srcW * _srcH * 4;
        long n = 0;
        var haveFrame = false;
        var windowHandle = new IntPtr(_o.WindowHandle);
        var rop = _o.CaptureLayered ? Native.SRCCOPY | Native.CAPTUREBLT : Native.SRCCOPY;
        var smooth = _o.FollowSmooth switch { "low" => 0.06, "high" => 0.25, _ => 0.12 };
        var sw = new Stopwatch();

        // Ekranni olish usuli: videokarta (DXGI) yoki eski GDI
        DxgiCapture? dx = null;
        if (_o.CaptureMethod != "gdi") dx = DxgiCapture.TryCreate(_monitor);
        if (dx != null) { dx.SeedFromGdi(); CaptureMethodUsed = "DXGI"; }
        else CaptureMethodUsed = "GDI";
        Log.Write("Ekranni olish usuli: " + CaptureMethodUsed);

        // O'zgarishni aniqlash uchun oldingi holat
        int lastX = int.MinValue, lastY = int.MinValue;
        Native.POINT lastCur = default;
        IntPtr lastCurHandle = IntPtr.Zero;
        var lastAnimating = true;

        try
        {
            while (_running)
            {
                if (Clock.Paused || _video!.Failed) { Thread.Sleep(10); continue; }
                var now = Clock.Elapsed;
                var target = Benchmark ? long.MaxValue : (long)(now.TotalSeconds * _o.Fps);
                if (!Benchmark && n > target)
                {
                    var next = TimeSpan.FromSeconds((double)n / _o.Fps);
                    var wait = (next - now).TotalMilliseconds;
                    if (wait > 1) Thread.Sleep((int)Math.Min(wait - 0.5, 20));
                    continue;
                }

                // Orqada qolgan bo'lsak — oxirgi kadr qayta yuboriladi (ffmpeg o'zi takrorlaydi, nusxa yo'q)
                if (!Benchmark)
                {
                    while (haveFrame && n < target)
                    {
                        _video.EnqueueRepeat();
                        _statDups++;
                        n++;
                    }
                }

                // Manba joyi
                int x, y;
                switch (_o.Mode)
                {
                    case "follow":
                        Follow(smooth, dx != null);
                        x = (int)Math.Round(_fx); y = (int)Math.Round(_fy);
                        break;
                    case "window":
                        if (Native.IsWindow(windowHandle) && !Native.IsIconic(windowHandle))
                        {
                            var b = Native.WindowBounds(windowHandle);
                            _fixedRect.X = b.Left; _fixedRect.Y = b.Top;
                            _fixedRect.Width = b.Right - b.Left; _fixedRect.Height = b.Bottom - b.Top;
                        }
                        x = _fixedRect.X; y = _fixedRect.Y;
                        break;
                    default:
                        x = _fixedRect.X; y = _fixedRect.Y;
                        break;
                }

                sw.Restart();
                var desktopChanged = true;
                if (dx != null)
                {
                    try { desktopChanged = dx.Acquire(0); }
                    catch (Exception ex)
                    {
                        Log.Write("DXGI xatosi, GDI ga o'tildi: " + ex.Message);
                        dx.Dispose();
                        dx = null;
                        CaptureMethodUsed = "GDI";
                    }
                }

                // Hech narsa o'zgarmagan bo'lsa — oldingi tayyor kadrni qayta yuboramiz
                while (_hooks!.Keys.TryDequeue(out var k)) { _overlay!.AddKey(k); desktopChanged = true; }
                while (_hooks.Clicks.TryDequeue(out var c)) { _overlay!.AddClick(c); desktopChanged = true; }
                _overlay!.UpdateButtons(now);
                Native.GetCursorPos(out var cp);
                var ci = new Native.CURSORINFO { cbSize = Marshal.SizeOf<Native.CURSORINFO>() };
                Native.GetCursorInfo(ref ci);
                var animating = _overlay.IsAnimating(now);
                var same = dx != null && haveFrame && !desktopChanged && !animating && !lastAnimating && !Benchmark
                           && x == lastX && y == lastY && cp.X == lastCur.X && cp.Y == lastCur.Y && ci.hCursor == lastCurHandle;
                lastAnimating = animating;
                if (same)
                {
                    _video.EnqueueRepeat();
                    _statReused++;
                    n++;
                    continue;
                }
                lastX = x; lastY = y; lastCur = cp; lastCurHandle = ci.hCursor;

                if (dx != null)
                {
                    dx.CopyRect(bits, _srcW, _srcH, x, y);
                }
                else if (_o.Mode == "window")
                {
                    Native.PatBlt(memDc, 0, 0, _srcW, _srcH, Native.BLACKNESS);
                    Native.BitBlt(memDc, 0, 0, Math.Min(_srcW, _fixedRect.Width), Math.Min(_srcH, _fixedRect.Height), screenDc, x, y, rop);
                    Native.GdiFlush();
                }
                else
                {
                    Native.BitBlt(memDc, 0, 0, _srcW, _srcH, screenDc, x, y, rop);
                    Native.GdiFlush();
                }
                _statCaptureMs += sw.Elapsed.TotalMilliseconds;

                // Effektlar
                sw.Restart();
                var cur = new Point(cp.X - x, cp.Y - y);
                _overlay.DrawUnderCursor(g, cur, (ci.flags & Native.CURSOR_SHOWING) != 0);
                g.Flush(System.Drawing.Drawing2D.FlushIntention.Sync);
                _overlay.DrawCursor(memDc, x, y, out _, out _);
                Native.GdiFlush();
                _overlay.DrawOver(g, now, x, y, _srcW, _srcH);
                g.Flush(System.Drawing.Drawing2D.FlushIntention.Sync);
                _statFxMs += sw.Elapsed.TotalMilliseconds;

                var frame = _video.Rent();
                Marshal.Copy(bits, frame, 0, frameBytes);
                _video.Enqueue(frame);
                haveFrame = true;
                _statFrames++;
                n++;
            }
        }
        catch (Exception ex)
        {
            Log.Write("Kadr olish xatosi: " + ex);
            _warnings.Add("Kadr olishda xato: " + ex.Message);
        }
        finally
        {
            dx?.Dispose();
            g.Dispose();
            bitmap.Dispose();
            Native.SelectObject(memDc, old);
            Native.DeleteObject(dib);
            Native.DeleteDC(memDc);
            Native.ReleaseDC(IntPtr.Zero, screenDc);
            Native.timeEndPeriod(1);
        }
    }

    /// <summary>Kadrlar statistikasi: (jami, takrorlangan — ulgurmadi, foiz).</summary>
    public (long total, long dups, double pct) DupStats()
    {
        var total = _statFrames + _statReused + _statDups;
        return (total, _statDups, total > 0 ? 100.0 * _statDups / total : 0);
    }

    private string StatsLine()
    {
        var (total, dups, pct) = DupStats();
        var cap = _statFrames > 0 ? _statCaptureMs / _statFrames : 0;
        var fx = _statFrames > 0 ? _statFxMs / _statFrames : 0;
        return $"usul: {CaptureMethodUsed}, kadrlar: {total}, yangi: {_statFrames}, o'zgarmagan: {_statReused}, ulgurmadi: {dups} ({pct:0.0}%), olish: {cap:0.0} ms, effekt: {fx:0.0} ms";
    }

    /// <summary>Ergashish: kursor kadrning ichki 60% qismidan chiqsa, kadr silliq suriladi.</summary>
    private void Follow(double smooth, bool lockMonitor)
    {
        Native.GetCursorPos(out var c);
        var mon = lockMonitor ? _monitor : Screen.FromPoint(new Point(c.X, c.Y)).Bounds;
        double w = _srcW, h = _srcH;
        double mx = w * 0.2, my = h * 0.2;
        if (c.X < _tx + mx) _tx = c.X - mx;
        else if (c.X > _tx + w - mx) _tx = c.X - w + mx;
        if (c.Y < _ty + my) _ty = c.Y - my;
        else if (c.Y > _ty + h - my) _ty = c.Y - h + my;
        _tx = Math.Clamp(_tx, mon.Left, Math.Max(mon.Left, mon.Right - w));
        _ty = Math.Clamp(_ty, mon.Top, Math.Max(mon.Top, mon.Bottom - h));
        // Monitor almashganda darhol o'tamiz
        if (!mon.Contains((int)_fx + 1, (int)_fy + 1)) { _fx = _tx; _fy = _ty; return; }
        _fx += (_tx - _fx) * smooth;
        _fy += (_ty - _fy) * smooth;
        if (Math.Abs(_tx - _fx) < 0.5) _fx = _tx;
        if (Math.Abs(_ty - _fy) < 0.5) _fy = _ty;
    }

    // ======================= To'xtatish =======================
    public async Task<RecordingResult> StopAsync(Action<string>? progress = null)
    {
        var res = new RecordingResult { Mode = _o.Mode, Vertical = _o.Vertical, Width = _outW, Height = _outH };
        if (Clock.Paused) Clock.Resume();
        var total = Clock.Elapsed;
        _running = false;
        _thread?.Join(3000);
        _hooks?.Dispose();

        progress?.Invoke("Video yakunlanmoqda…");
        var videoOk = _video != null && await _video.FinishAsync();
        var videoErr = _video?.Error ?? "";
        _video?.Dispose();

        _mic?.Stop(total);
        _sys?.Stop(total);
        _mic?.Dispose();
        _sys?.Dispose();

        res.Warnings.AddRange(_warnings);
        res.Duration = total.TotalSeconds;
        res.DupPercent = Math.Round(DupStats().pct, 1);
        res.CaptureMethod = CaptureMethodUsed;
        lock (_markers) res.Markers = _markers.Count;

        if (!videoOk || !File.Exists(_videoTemp))
        {
            res.Error = "Video yozilmadi. " + FirstLine(videoErr);
            Log.Write("Video xato: " + videoErr);
            _overlay?.Dispose();
            return res;
        }

        var final = Unique(Path.Combine(_o.Folder, _baseName + ".mp4"));
        var stem = Path.Combine(_o.Folder, Path.GetFileNameWithoutExtension(final));

        progress?.Invoke("Ovoz qo'shilmoqda…");
        var (ok, err) = await Ffmpeg.MuxAsync(_videoTemp, _mic?.Path, _sys?.Path, _o, final);
        if (!ok)
        {
            // Birlashtirib bo'lmadi — xom fayllarni saqlab qolamiz
            var mkv = Unique(stem + ".mkv");
            try { File.Move(_videoTemp, mkv); } catch { /* */ }
            foreach (var t in new[] { _mic, _sys })
                if (t != null) try { File.Move(t.Path, Unique(stem + "-" + (t == _mic ? "mikrofon" : "kompyuter") + ".wav")); } catch { /* */ }
            res.Warnings.Add("Ovozni birlashtirib bo'lmadi. Video va ovoz alohida fayllarda saqlandi.");
            Log.Write("Mux xato: " + err);
            final = mkv;
        }
        else
        {
            TryDelete(_videoTemp);
            if (_mic != null) TryDelete(_mic.Path);
            if (_sys != null) TryDelete(_sys.Path);
        }
        TryDeleteDir(_tempDir);

        if (_o.ShowKeys && _o.SaveSrt && _overlay != null && _overlay.SrtCount > 0)
        {
            res.SrtPath = stem + ".srt";
            File.WriteAllText(res.SrtPath, _overlay.BuildSrt(), new UTF8Encoding(true));
        }
        lock (_markers)
        {
            if (_markers.Count > 0)
            {
                res.MarkersPath = stem + "_markerlar.txt";
                var sb = new StringBuilder();
                sb.AppendLine("Markerlar — " + Path.GetFileName(final));
                for (var i = 0; i < _markers.Count; i++)
                    sb.AppendLine($"{i + 1}. {Fmt(_markers[i])}");
                File.WriteAllText(res.MarkersPath, sb.ToString(), new UTF8Encoding(true));
            }
        }
        _overlay?.Dispose();

        res.Ok = true;
        res.Path = final;
        res.Size = File.Exists(final) ? new FileInfo(final).Length : 0;
        Log.Write($"Yozuv tayyor: {final} ({res.Duration:0.0}s, {res.Size} bayt) — {StatsLine()}");
        return res;
    }

    /// <summary>Tezlik sinovi uchun: to'xtatadi va sekundiga necha kadr ishlanganini qaytaradi.</summary>
    public async Task<(double fps, double captureMs, string method)> StopBenchmarkAsync()
    {
        var t = Clock.Elapsed.TotalSeconds;
        var frames = FramesDone;
        _running = false;
        _thread?.Join(3000);
        _hooks?.Dispose();
        if (_video != null) { await _video.FinishAsync(); _video.Dispose(); }
        _overlay?.Dispose();
        TryDeleteDir(_tempDir);
        var cap = _statFrames > 0 ? _statCaptureMs / _statFrames : 0;
        return (t > 0 ? frames / t : 0, cap, CaptureMethodUsed);
    }

    /// <summary>Xato bo'lsa — hammasini to'xtatib, vaqtinchalik fayllarni qoldiradi.</summary>
    public void Abort()
    {
        _running = false;
        try { _hooks?.Dispose(); } catch { /* */ }
        try { _mic?.Dispose(); } catch { /* */ }
        try { _sys?.Dispose(); } catch { /* */ }
        try { _video?.Dispose(); } catch { /* */ }
    }

    public static string Fmt(TimeSpan t) =>
        t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes:00}:{t.Seconds:00}";

    private static string FirstLine(string s) => s.Split('\n').FirstOrDefault(l => l.Trim().Length > 0)?.Trim() ?? "";

    public static string SafeName(string name)
    {
        var bad = Path.GetInvalidFileNameChars();
        var s = new string(name.Select(ch => bad.Contains(ch) ? '-' : ch).ToArray()).Trim().TrimEnd('.');
        return string.IsNullOrWhiteSpace(s) ? "Yozuv" : (s.Length > 150 ? s[..150] : s);
    }

    public static string Unique(string path)
    {
        if (!File.Exists(path)) return path;
        var dir = Path.GetDirectoryName(path)!;
        var stem = Path.GetFileNameWithoutExtension(path);
        var ext = Path.GetExtension(path);
        for (var i = 2; ; i++)
        {
            var p = Path.Combine(dir, $"{stem} ({i}){ext}");
            if (!File.Exists(p)) return p;
        }
    }

    private static void TryDelete(string p) { try { File.Delete(p); } catch { /* */ } }
    private static void TryDeleteDir(string p) { try { if (Directory.Exists(p) && !Directory.EnumerateFileSystemEntries(p).Any()) Directory.Delete(p); } catch { /* */ } }
}
