using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace KAScreenRecorder;

/// <summary>Dastur papkalari. Foydalanuvchi ma'lumotlari %LocalAppData%\KAScreenRecorder da turadi —
/// dastur yangilanganda yoki qayta o'rnatilganda o'chmaydi.</summary>
public static class Paths
{
    public static readonly string AppDir = AppContext.BaseDirectory;
    public static readonly string WwwRoot = Path.Combine(AppDir, "wwwroot");
    public static readonly string Data = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KAScreenRecorder");
    public static readonly string WebViewData = Path.Combine(Data, "WebView2");
    public static readonly string SettingsFile = Path.Combine(Data, "window.json");
    public static readonly string UserDataFile = Path.Combine(Data, "data.json");
    public static readonly string LogFile = Path.Combine(Data, "log.txt");
    public static readonly string RecordingsFile = Path.Combine(Data, "recordings.json");
    public static readonly string FocusStateFile = Path.Combine(Data, "focus-restore.json");
    public static readonly string FfmpegExe = Path.Combine(AppDir, "ffmpeg", "ffmpeg.exe");

    static Paths()
    {
        Directory.CreateDirectory(Data);
    }
}

/// <summary>Foydalanuvchi ma'lumotlari (sozlamalar, statistika) — bitta JSON fayl.
/// Yozishda avval .tmp ga yoziladi, eski nusxa .bak bo'lib qoladi.</summary>
public static class UserData
{
    private static readonly object Gate = new();

    public static string? Load()
    {
        lock (Gate)
        {
            foreach (var f in new[] { Paths.UserDataFile, Paths.UserDataFile + ".bak" })
            {
                try
                {
                    if (!File.Exists(f)) continue;
                    var text = File.ReadAllText(f, Encoding.UTF8);
                    JsonNode.Parse(text); // buzilgan bo'lsa — keyingisi
                    return text;
                }
                catch { /* keyingi faylni sinaymiz */ }
            }
            return null;
        }
    }

    public static void Save(string json)
    {
        JsonNode.Parse(json); // noto'g'ri JSON yozilmasin
        lock (Gate)
        {
            var tmp = Paths.UserDataFile + ".tmp";
            File.WriteAllText(tmp, json, new UTF8Encoding(false));
            if (File.Exists(Paths.UserDataFile))
                File.Replace(tmp, Paths.UserDataFile, Paths.UserDataFile + ".bak", true);
            else
                File.Move(tmp, Paths.UserDataFile);
        }
    }
}

public static class Settings
{
    private static readonly object Gate = new();

    public static string? Get(string key)
    {
        lock (Gate)
        {
            try
            {
                if (!File.Exists(Paths.SettingsFile)) return null;
                return JsonNode.Parse(File.ReadAllText(Paths.SettingsFile))?[key]?.GetValue<string>();
            }
            catch { return null; }
        }
    }

    public static void Set(string key, string? value)
    {
        lock (Gate)
        {
            JsonObject obj;
            try
            {
                obj = File.Exists(Paths.SettingsFile)
                    ? JsonNode.Parse(File.ReadAllText(Paths.SettingsFile)) as JsonObject ?? new JsonObject()
                    : new JsonObject();
            }
            catch { obj = new JsonObject(); }
            obj[key] = value;
            File.WriteAllText(Paths.SettingsFile, obj.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        }
    }
}

public static class Log
{
    private static readonly object Gate = new();

    public static void Write(string text)
    {
        lock (Gate)
        {
            try
            {
                var fi = new FileInfo(Paths.LogFile);
                if (fi.Exists && fi.Length > 1_000_000) fi.Delete();
                File.AppendAllText(Paths.LogFile, $"[{DateTime.Now:dd/MM/yyyy HH:mm:ss}] {text}{Environment.NewLine}");
            }
            catch { /* */ }
        }
    }
}
