using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using Runnel.Models;

namespace Runnel.Services;

public static class SettingsStore
{
    public static readonly string AppDataDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Runnel");

    private static readonly string LegacyAppDataDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Indirici");

    private static readonly string SettingsPath = Path.Combine(AppDataDir, "settings.json");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public static void MigrateLegacyDataIfNeeded()
    {
        try
        {
            if (Directory.Exists(AppDataDir) || !Directory.Exists(LegacyAppDataDir))
                return;

            Directory.CreateDirectory(AppDataDir);
            foreach (var name in new[] { "settings.json", "history.json" })
            {
                var src = Path.Combine(LegacyAppDataDir, name);
                var dst = Path.Combine(AppDataDir, name);
                if (File.Exists(src) && !File.Exists(dst))
                    File.Copy(src, dst);
            }
        }
        catch { }
    }

    public static AppSettings Load()
    {
        MigrateLegacyDataIfNeeded();

        AppSettings? settings = null;
        try
        {
            if (File.Exists(SettingsPath))
            {
                var json = File.ReadAllText(SettingsPath);
                settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
            }
        }
        catch { }

        settings ??= new AppSettings();

        if (string.IsNullOrWhiteSpace(settings.DownloadDirectory) || !Directory.Exists(settings.DownloadDirectory))
        {
            settings.DownloadDirectory = GetDefaultDownloadsFolder();
        }

        if (string.IsNullOrWhiteSpace(settings.CookieBrowser))
        {
            settings.CookieBrowser = "none";
        }

        if (!string.IsNullOrWhiteSpace(settings.Language))
        {
            var normalized = settings.Language.Trim().ToLowerInvariant();
            settings.Language = normalized is "tr" or "en" ? normalized : null;
        }
        else
        {
            settings.Language = null;
        }

        return settings;
    }

    public static void Save(AppSettings settings)
    {
        try
        {
            Directory.CreateDirectory(AppDataDir);
            var json = JsonSerializer.Serialize(settings, JsonOptions);
            var tempPath = SettingsPath + ".tmp";
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, SettingsPath, overwrite: true);
        }
        catch { }
    }

    public static string GetDefaultDownloadsFolder()
    {
        try
        {
            Guid downloadsGuid = new("374DE290-123F-4565-9164-39C4925E467B");
            if (SHGetKnownFolderPath(ref downloadsGuid, 0, nint.Zero, out var pPath) == 0 && pPath != nint.Zero)
            {
                try
                {
                    var path = Marshal.PtrToStringUni(pPath);
                    if (!string.IsNullOrWhiteSpace(path) && Directory.Exists(path))
                        return path;
                }
                finally
                {
                    Marshal.FreeCoTaskMem(pPath);
                }
            }
        }
        catch { }

        var fallback = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        try
        {
            Directory.CreateDirectory(fallback);
        }
        catch
        {
            return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        }

        return fallback;
    }

    [DllImport("shell32.dll")]
    private static extern int SHGetKnownFolderPath(ref Guid rfid, uint dwFlags, nint hToken, out nint ppszPath);
}
