using System;
using System.Diagnostics;
using System.Text.Json.Nodes;

namespace KAScreenRecorder.Recording;

/// <summary>Yozish sozlamalari (UI dan JSON ko'rinishida keladi).</summary>
public sealed class RecordOptions
{
    public string Mode = "full";          // full | region | window | follow
    public bool Vertical;                 // 9:16
    public int Monitor;                   // Screen.AllScreens indeksi
    public long WindowHandle;
    public int OutHeight = 1080;          // chiqish balandligi (0 = asl o'lcham)
    public int FollowHeight = 720;        // ergashish kadri balandligi (manbada)
    public int Fps = 30;
    public string Quality = "high";       // high | medium | small
    public string Encoder = "auto";       // auto | nvenc | qsv | amf | x264

    public bool MicEnabled = true;
    public string MicDevice = "";
    public int MicVolume = 100;
    public int Noise = 2;                 // 0 o'chiq, 1 past, 2 o'rta, 3 kuchli
    public bool SysEnabled = true;
    public string SysDevice = "";
    public int SysVolume = 80;

    public bool ShowKeys = true;
    public bool KeysAll;
    public string KeyPos = "bottom-center"; // bottom-center | bottom-left | bottom-right | top-center
    public string KeySize = "m";            // s | m | l
    public int KeyMs = 1500;
    public bool SaveSrt = true;

    public bool ClickEffect = true;
    public string CursorMode = "ring";     // none | ring | spotlight
    public bool ShowCursor = true;
    public string FollowSmooth = "mid";    // low | mid | high
    public bool CaptureLayered;            // CAPTUREBLT: shaffof oynalar (kursor miltillashi mumkin)

    // Sichqoncha effektlari (v1.1)
    public string MouseStyle = "glow";     // none | glow | ring | spot | dot
    public string HlColor = "#F5B400";
    public int HlSize = 64;                // 1080p dagi diametr, px
    public int HlOpacity = 45;             // %
    public string LeftColor = "#E5484D";
    public string RightColor = "#3B82F6";
    public bool HoldEffect = true;
    public int CursorScale = 125;          // %

    // Tezlik (v1.1)
    public string CaptureMethod = "auto";  // auto | dxgi | gdi
    public string ScaleQuality = "fast";   // fast (bicubic) | best (lanczos)

    public bool Countdown = true;
    public bool FocusIcons = true;
    public bool FocusNotifications = true;
    public bool Markers = true;
    public bool HideWindow = true;

    public string Folder = "";
    public string FileName = "Yozuv";
    public string[] AppHotkeys = Array.Empty<string>(); // overlay'da ko'rsatilmaydigan kombinatsiyalar

    public static RecordOptions From(JsonNode? j)
    {
        var o = new RecordOptions();
        if (j == null) return o;
        string S(string k, string d) => j[k]?.GetValue<string>() ?? d;
        int I(string k, int d) { try { return j[k]?.GetValue<int>() ?? d; } catch { return d; } }
        bool B(string k, bool d) { try { return j[k]?.GetValue<bool>() ?? d; } catch { return d; } }
        long L(string k) { try { return j[k]?.GetValue<long>() ?? 0; } catch { return 0; } }

        o.Mode = S("mode", o.Mode);
        o.Vertical = B("vertical", false);
        o.Monitor = I("monitor", 0);
        o.WindowHandle = L("windowHandle");
        o.OutHeight = I("outHeight", o.OutHeight);
        o.FollowHeight = I("followHeight", o.FollowHeight);
        o.Fps = Math.Clamp(I("fps", 30), 10, 60);
        o.Quality = S("quality", o.Quality);
        o.Encoder = S("encoder", o.Encoder);
        o.MicEnabled = B("micEnabled", true);
        o.MicDevice = S("micDevice", "");
        o.MicVolume = Math.Clamp(I("micVolume", 100), 0, 200);
        o.Noise = Math.Clamp(I("noise", 2), 0, 3);
        o.SysEnabled = B("sysEnabled", true);
        o.SysDevice = S("sysDevice", "");
        o.SysVolume = Math.Clamp(I("sysVolume", 80), 0, 200);
        o.ShowKeys = B("showKeys", true);
        o.KeysAll = B("keysAll", false);
        o.KeyPos = S("keyPos", o.KeyPos);
        o.KeySize = S("keySize", o.KeySize);
        o.KeyMs = Math.Clamp(I("keyMs", 1500), 500, 5000);
        o.SaveSrt = B("saveSrt", true);
        o.ClickEffect = B("clickEffect", true);
        o.CursorMode = S("cursorMode", o.CursorMode);
        o.ShowCursor = B("showCursor", true);
        o.FollowSmooth = S("followSmooth", o.FollowSmooth);
        o.CaptureLayered = B("captureLayered", false);
        o.MouseStyle = S("mouseStyle", o.MouseStyle);
        if (j["mouseStyle"] == null && j["cursorMode"] != null)
            o.MouseStyle = S("cursorMode", "ring") switch { "none" => "none", "spotlight" => "spot", _ => "ring" };
        o.HlColor = S("hlColor", o.HlColor);
        o.HlSize = Math.Clamp(I("hlSize", 64), 20, 160);
        o.HlOpacity = Math.Clamp(I("hlOpacity", 45), 5, 100);
        o.LeftColor = S("leftColor", o.LeftColor);
        o.RightColor = S("rightColor", o.RightColor);
        o.HoldEffect = B("holdEffect", true);
        o.CursorScale = Math.Clamp(I("cursorScale", 125), 50, 300);
        o.CaptureMethod = S("captureMethod", "auto");
        o.ScaleQuality = S("scaleQuality", "fast");
        if (o.Encoder == "qsv") o.Encoder = "mf";
        o.Countdown = B("countdown", true);
        o.FocusIcons = B("focusIcons", true);
        o.FocusNotifications = B("focusNotifications", true);
        o.Markers = B("markers", true);
        o.HideWindow = B("hideWindow", true);
        o.Folder = S("folder", "");
        o.FileName = S("fileName", "Yozuv");
        if (j["appHotkeys"] is JsonArray arr)
        {
            var list = new System.Collections.Generic.List<string>();
            foreach (var x in arr) if (x != null) list.Add(x.GetValue<string>());
            o.AppHotkeys = list.ToArray();
        }
        return o;
    }
}

/// <summary>Pauzalarni hisobga olmaydigan "faol vaqt" soati. Video, ovoz va hotkeylar shu soatga bog'langan.</summary>
public sealed class ActiveClock
{
    private readonly Stopwatch _sw = new();
    private readonly object _gate = new();

    public bool Paused { get; private set; }
    public bool Started { get; private set; }

    public void Start() { lock (_gate) { _sw.Restart(); Started = true; Paused = false; } }
    public void Pause() { lock (_gate) { if (!Paused) { _sw.Stop(); Paused = true; } } }
    public void Resume() { lock (_gate) { if (Paused) { _sw.Start(); Paused = false; } } }

    public TimeSpan Elapsed { get { lock (_gate) return _sw.Elapsed; } }
}
