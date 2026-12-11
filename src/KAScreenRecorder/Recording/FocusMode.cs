using System;
using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace KAScreenRecorder.Recording;

/// <summary>
/// Fokus rejimi: yozish vaqtida ish stoli ikonkalari yashiriladi va Windows bildirishnomalari o'chiriladi.
/// Holat faylga yoziladi — dastur kutilmaganda yopilsa ham keyingi ishga tushishda tiklanadi.
/// </summary>
public static class FocusMode
{
    private const string NotifKey = @"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings";
    private const string NotifValue = "NOC_GLOBAL_SETTING_TOASTS_ENABLED";

    private sealed class State
    {
        public bool IconsHidden { get; set; }
        public bool NotifChanged { get; set; }
        public int? NotifOld { get; set; }
    }

    public static void Enable(bool icons, bool notifications)
    {
        var st = new State();
        try
        {
            if (icons)
            {
                var lv = DesktopListView();
                if (lv != IntPtr.Zero && Native.IsWindowVisible(lv))
                {
                    Native.ShowWindow(lv, Native.SW_HIDE);
                    st.IconsHidden = true;
                }
            }
            if (notifications)
            {
                using var k = Registry.CurrentUser.CreateSubKey(NotifKey, true);
                st.NotifOld = k.GetValue(NotifValue) as int?;
                k.SetValue(NotifValue, 0, RegistryValueKind.DWord);
                st.NotifChanged = true;
            }
        }
        catch (Exception ex) { Log.Write("Fokus rejimi: " + ex.Message); }
        Save(st);
    }

    public static void Restore()
    {
        if (!File.Exists(Paths.FocusStateFile)) return;
        try
        {
            var st = JsonSerializer.Deserialize<State>(File.ReadAllText(Paths.FocusStateFile));
            if (st != null)
            {
                if (st.IconsHidden)
                {
                    var lv = DesktopListView();
                    if (lv != IntPtr.Zero) Native.ShowWindow(lv, Native.SW_SHOW);
                }
                if (st.NotifChanged)
                {
                    using var k = Registry.CurrentUser.CreateSubKey(NotifKey, true);
                    if (st.NotifOld.HasValue) k.SetValue(NotifValue, st.NotifOld.Value, RegistryValueKind.DWord);
                    else k.DeleteValue(NotifValue, false);
                }
            }
        }
        catch (Exception ex) { Log.Write("Fokus rejimini tiklash: " + ex.Message); }
        try { File.Delete(Paths.FocusStateFile); } catch { /* */ }
    }

    private static void Save(State st)
    {
        try { File.WriteAllText(Paths.FocusStateFile, JsonSerializer.Serialize(st)); } catch { /* */ }
    }

    /// <summary>Ish stoli ikonkalari oynasi (SysListView32 "FolderView").</summary>
    private static IntPtr DesktopListView()
    {
        var defView = Native.FindWindowEx(Native.FindWindow("Progman", null), IntPtr.Zero, "SHELLDLL_DefView", null);
        if (defView == IntPtr.Zero)
        {
            // Fon rasmi slayd-shou bo'lsa, ikonkalar WorkerW ichida turadi
            Native.EnumWindows((h, _) =>
            {
                if (Native.ClassName(h) != "WorkerW") return true;
                var dv = Native.FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (dv == IntPtr.Zero) return true;
                defView = dv;
                return false;
            }, IntPtr.Zero);
        }
        return defView == IntPtr.Zero ? IntPtr.Zero : Native.FindWindowEx(defView, IntPtr.Zero, "SysListView32", null);
    }
}
