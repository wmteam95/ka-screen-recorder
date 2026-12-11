using System;
using System.Collections.Generic;
using System.Linq;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace KAScreenRecorder.Recording;

/// <summary>
/// Bitta ovoz manbasini (mikrofon yoki kompyuter ovozi) WAV faylga yozadi.
/// Kompyuterda ovoz bo'lmaganda Windows ma'lumot yubormaydi — shunda jimlik qo'shiladi, video bilan sinxron qoladi.
/// </summary>
public sealed class AudioTrack : IDisposable
{
    private readonly IWaveIn _capture;
    private readonly WaveFileWriter _writer;
    private readonly ActiveClock _clock;
    private readonly int _bytesPerSec;
    private readonly int _block;
    private readonly object _gate = new();
    private long _written;
    private DateTime _lastFlush = DateTime.UtcNow;
    private bool _stopped;
    public readonly string Path;
    public readonly string Name;

    private AudioTrack(IWaveIn capture, string path, ActiveClock clock, string name)
    {
        _capture = capture;
        _clock = clock;
        Path = path;
        Name = name;
        var f = capture.WaveFormat;
        _bytesPerSec = f.AverageBytesPerSecond;
        _block = f.BlockAlign;
        _writer = new WaveFileWriter(path, f);
        _capture.DataAvailable += OnData;
        _capture.RecordingStopped += (_, e) => { if (e.Exception != null) Log.Write($"{Name} ovoz to'xtadi: {e.Exception.Message}"); };
    }

    public static AudioTrack? CreateMic(string deviceId, string path, ActiveClock clock)
    {
        var dev = Find(DataFlow.Capture, deviceId);
        if (dev == null) return null;
        return new AudioTrack(new WasapiCapture(dev, true, 20), path, clock, "Mikrofon");
    }

    public static AudioTrack? CreateLoopback(string deviceId, string path, ActiveClock clock)
    {
        var dev = Find(DataFlow.Render, deviceId);
        if (dev == null) return null;
        return new AudioTrack(new WasapiLoopbackCapture(dev), path, clock, "Tizim ovozi");
    }

    public static MMDevice? Find(DataFlow flow, string id)
    {
        try
        {
            using var en = new MMDeviceEnumerator();
            if (!string.IsNullOrEmpty(id))
            {
                try
                {
                    var d = en.GetDevice(id);
                    if (d.State == DeviceState.Active) return d;
                }
                catch { /* qurilma yo'q — standartini olamiz */ }
            }
            return en.HasDefaultAudioEndpoint(flow, Role.Multimedia) ? en.GetDefaultAudioEndpoint(flow, Role.Multimedia) : null;
        }
        catch (Exception ex)
        {
            Log.Write("Ovoz qurilmasi topilmadi: " + ex.Message);
            return null;
        }
    }

    public void Start() => _capture.StartRecording();

    private long Expected => (long)(_clock.Elapsed.TotalSeconds * _bytesPerSec) / _block * _block;

    private void OnData(object? sender, WaveInEventArgs e)
    {
        lock (_gate)
        {
            if (_stopped || !_clock.Started || _clock.Paused || e.BytesRecorded <= 0) return;
            var expected = Expected;
            var incoming = e.BytesRecorded;
            var tolerance = _bytesPerSec / 10; // 0.1 s

            // Orqada qolgan bo'lsak (ovozsiz davr) — jimlik qo'shamiz
            var gap = expected - incoming - _written;
            if (gap > tolerance) WriteSilence(gap / _block * _block);

            // Oldinda ketib qolgan bo'lsak (qurilma soati tez) — ortiqchasini tashlaymiz
            var ahead = _written + incoming - expected;
            var offset = 0;
            if (ahead > tolerance * 2)
            {
                var drop = (int)Math.Min(incoming, (ahead - tolerance) / _block * _block);
                offset = drop;
                incoming -= drop;
            }
            if (incoming > 0)
            {
                _writer.Write(e.Buffer, offset, incoming);
                _written += incoming;
            }
            if ((DateTime.UtcNow - _lastFlush).TotalSeconds > 2)
            {
                _writer.Flush(); // sarlavha yangilanadi — dastur yopilib qolsa ham fayl ochiladi
                _lastFlush = DateTime.UtcNow;
            }
        }
    }

    private void WriteSilence(long bytes)
    {
        var buf = new byte[Math.Min(bytes, 1 << 16)];
        while (bytes > 0)
        {
            var n = (int)Math.Min(bytes, buf.Length);
            _writer.Write(buf, 0, n);
            _written += n;
            bytes -= n;
        }
    }

    /// <summary>Yozishni to'xtatadi va oxirigacha jimlik bilan to'ldiradi.</summary>
    public void Stop(TimeSpan total)
    {
        try { _capture.StopRecording(); } catch { /* */ }
        lock (_gate)
        {
            if (_stopped) return;
            _stopped = true;
            var expected = (long)(total.TotalSeconds * _bytesPerSec) / _block * _block;
            if (expected > _written) WriteSilence(expected - _written);
            _writer.Flush();
            _writer.Dispose();
        }
    }

    public void Dispose()
    {
        try { _capture.Dispose(); } catch { /* */ }
        lock (_gate) { if (!_stopped) { _stopped = true; _writer.Dispose(); } }
    }
}

/// <summary>Ovoz qurilmalari ro'yxati va daraja ko'rsatkichi (UI uchun).</summary>
public static class AudioDevices
{
    public static object List()
    {
        var mics = new List<object>();
        var outs = new List<object>();
        try
        {
            using var en = new MMDeviceEnumerator();
            string? defMic = null, defOut = null;
            try { if (en.HasDefaultAudioEndpoint(DataFlow.Capture, Role.Multimedia)) defMic = en.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Multimedia).ID; } catch { /* */ }
            try { if (en.HasDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia)) defOut = en.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia).ID; } catch { /* */ }
            foreach (var d in en.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
                mics.Add(new { id = d.ID, name = d.FriendlyName, isDefault = d.ID == defMic });
            foreach (var d in en.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
                outs.Add(new { id = d.ID, name = d.FriendlyName, isDefault = d.ID == defOut });
        }
        catch (Exception ex) { Log.Write("Qurilmalar ro'yxati: " + ex.Message); }
        return new { mics, outputs = outs };
    }

    private static WasapiCapture? _micMon;
    private static string _micMonId = "";
    private static float _micPeak;
    private static DateTime _lastAsk;
    private static System.Threading.Timer? _idle;

    /// <summary>Mikrofon va tizim ovozi darajasi (0..1). Mikrofon kuzatuvi 3 soniya so'ralmasa o'chadi.</summary>
    public static object Levels(string micId, string outId)
    {
        _lastAsk = DateTime.UtcNow;
        float sys = 0;
        try
        {
            var d = AudioTrack.Find(DataFlow.Render, outId);
            if (d != null) sys = d.AudioMeterInformation.MasterPeakValue;
        }
        catch { /* */ }

        try
        {
            if (_micMon == null || _micMonId != micId)
            {
                StopMonitor();
                var dev = AudioTrack.Find(DataFlow.Capture, micId);
                if (dev != null)
                {
                    _micMon = new WasapiCapture(dev, true, 50);
                    _micMonId = micId;
                    _micMon.DataAvailable += (_, e) => _micPeak = Math.Max(_micPeak, Peak(e, _micMon!.WaveFormat));
                    _micMon.StartRecording();
                    _idle ??= new System.Threading.Timer(_ => { if ((DateTime.UtcNow - _lastAsk).TotalSeconds > 3) StopMonitor(); }, null, 1000, 1000);
                }
            }
        }
        catch (Exception ex) { Log.Write("Mikrofon kuzatuvi: " + ex.Message); StopMonitor(); }

        var mic = _micPeak;
        _micPeak = 0;
        return new { mic, sys };
    }

    public static void StopMonitor()
    {
        try { _micMon?.StopRecording(); _micMon?.Dispose(); } catch { /* */ }
        _micMon = null;
        _micMonId = "";
    }

    private static float Peak(WaveInEventArgs e, WaveFormat f)
    {
        float max = 0;
        if (f.Encoding == WaveFormatEncoding.IeeeFloat || (f.Encoding == WaveFormatEncoding.Extensible && f.BitsPerSample == 32))
        {
            for (var i = 0; i + 4 <= e.BytesRecorded; i += 4)
                max = Math.Max(max, Math.Abs(BitConverter.ToSingle(e.Buffer, i)));
        }
        else if (f.BitsPerSample == 16)
        {
            for (var i = 0; i + 2 <= e.BytesRecorded; i += 2)
                max = Math.Max(max, Math.Abs(BitConverter.ToInt16(e.Buffer, i) / 32768f));
        }
        return Math.Min(1f, max);
    }
}
