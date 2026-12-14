using System;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Text.Json.Nodes;

namespace KAScreenRecorder;

/// <summary>GitHub Releases orqali yangi versiyani tekshiradi va o'rnatadi.</summary>
public static class UpdateService
{
    public const string Repo = "wmteam95/ka-screen-recorder";

    public static readonly HttpClient Http = CreateHttp();

    private static HttpClient CreateHttp()
    {
        var h = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        h.DefaultRequestHeaders.UserAgent.ParseAdd("KAScreenRecorder/" + CurrentVersion);
        return h;
    }

    public static string CurrentVersion
    {
        get
        {
            var info = typeof(UpdateService).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            if (!string.IsNullOrEmpty(info)) return info.Split('+')[0];
            return typeof(UpdateService).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";
        }
    }

    private static Version Parse(string v)
    {
        var core = v.TrimStart('v', 'V').Split('-', '+')[0];
        return Version.TryParse(core, out var ver) ? ver : new Version(0, 0);
    }

    public static async Task<object> CheckAsync()
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{Repo}/releases/latest");
        req.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var resp = await Http.SendAsync(req, cts.Token);
        resp.EnsureSuccessStatusCode();
        var j = JsonNode.Parse(await resp.Content.ReadAsStringAsync(cts.Token))!;
        var latest = (j["tag_name"]?.GetValue<string>() ?? "").TrimStart('v', 'V');
        string? url = null;
        foreach (var a in j["assets"]?.AsArray() ?? new JsonArray())
        {
            var name = a?["name"]?.GetValue<string>() ?? "";
            if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                url = a!["browser_download_url"]!.GetValue<string>();
                break;
            }
        }
        var current = CurrentVersion;
        return new
        {
            current,
            latest,
            hasUpdate = url != null && Parse(latest) > Parse(current),
            notes = j["body"]?.GetValue<string>(),
            url,
            page = j["html_url"]?.GetValue<string>(),
        };
    }

    /// <summary>Installerni yuklab, jim rejimda ishga tushiradi. Dastur yopiladi, installer uni qayta ochadi.</summary>
    public static async Task InstallAsync(string url, string version)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || u.Scheme != Uri.UriSchemeHttps ||
            !(u.Host == "github.com" || u.Host.EndsWith(".githubusercontent.com")))
            throw new Exception("Ruxsat etilmagan yangilanish manzili.");

        var dir = Path.Combine(Path.GetTempPath(), "KAScreenRecorder-update");
        Directory.CreateDirectory(dir);
        // Eski installerlarni tozalaymiz (band bo'lsa — tegmaymiz)
        foreach (var old in Directory.GetFiles(dir))
            try { File.Delete(old); } catch { /* antivirus tekshirayotgan yoki ishlab turgan bo'lishi mumkin */ }

        // Har safar yangi nom: oldingi urinishdan qolgan, band fayl xalaqit bermaydi
        var safe = string.Concat(version.Split(Path.GetInvalidFileNameChars()));
        var file = Path.Combine(dir, $"KA-Screen-Recorder-Setup-{safe}-{DateTime.Now:HHmmss}.exe");
        try
        {
            using var resp = await Http.GetAsync(u, HttpCompletionOption.ResponseHeadersRead);
            resp.EnsureSuccessStatusCode();
            await using var fs = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
            await resp.Content.CopyToAsync(fs);
        }
        catch (Exception ex)
        {
            Log.Write("Update download failed: " + ex);
            throw new Exception("Yangi versiyani yuklab bo'lmadi: internet aloqasini tekshiring yoki birozdan keyin qayta urinib ko'ring.");
        }
        Log.Write($"Update downloaded: {file}");

        // Antivirus yangi faylni bir necha soniya tekshirishi mumkin — shu vaqtda qayta urinamiz
        Exception? last = null;
        for (var attempt = 0; attempt < 6; attempt++)
        {
            try
            {
                Process.Start(new ProcessStartInfo(file, "/SILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS") { UseShellExecute = true });
                last = null;
                break;
            }
            catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
            {
                throw new Exception("O'rnatish bekor qilindi (administrator ruxsati berilmadi).");
            }
            catch (Exception ex)
            {
                last = ex;
                Log.Write($"Update start attempt {attempt + 1} failed: {ex.Message}");
                await Task.Delay(1500);
            }
        }
        if (last != null)
        {
            // Oxirgi chora: installerni Explorer'da ko'rsatamiz, foydalanuvchi o'zi ishga tushiradi
            try { Process.Start("explorer.exe", $"/select,\"{file}\""); } catch { /* */ }
            throw new Exception("Installerni avtomatik ishga tushirib bo'lmadi (antivirus to'sgan bo'lishi mumkin). Ochilgan papkadagi faylni o'zingiz ishga tushiring.");
        }

        await Task.Delay(800);
        System.Windows.Application.Current.Dispatcher.Invoke(() => System.Windows.Application.Current.Shutdown());
    }
}
