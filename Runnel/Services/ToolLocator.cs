using System.IO;

namespace Runnel.Services;

public static class ToolLocator
{
    private static string? _ytDlpPath;
    private static string? _ffmpegPath;
    private static bool _initialized;

    public static string? YtDlpPath
    {
        get
        {
            EnsureInitialized();
            return _ytDlpPath;
        }
    }

    public static string? FfmpegPath
    {
        get
        {
            EnsureInitialized();
            return _ffmpegPath;
        }
    }

    public static string? FfmpegDirectory =>
        string.IsNullOrEmpty(FfmpegPath) ? null : Path.GetDirectoryName(FfmpegPath);

    public static void Refresh()
    {
        _initialized = false;
        EnsureInitialized();
    }

    private static void EnsureInitialized()
    {
        if (_initialized) return;
        _initialized = true;

        _ytDlpPath = FindExecutable("yt-dlp.exe", GetYtDlpExtraDirs());
        _ffmpegPath = FindExecutable("ffmpeg.exe", GetFfmpegExtraDirs());
    }

    private static string? FindExecutable(string exeName, IEnumerable<string> extraDirs)
    {
        var baseDir = AppContext.BaseDirectory;
        foreach (var candidate in new[] { Path.Combine(baseDir, exeName), Path.Combine(baseDir, "bin", exeName) })
        {
            if (File.Exists(candidate))
                return candidate;
        }

        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var trimmed = dir.Trim().Trim('"');
                if (string.IsNullOrEmpty(trimmed)) continue;
                var candidate = Path.Combine(trimmed, exeName);
                if (File.Exists(candidate))
                    return candidate;
            }
            catch { }
        }

        foreach (var dir in extraDirs)
        {
            try
            {
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) continue;
                var candidate = Path.Combine(dir, exeName);
                if (File.Exists(candidate))
                    return candidate;
            }
            catch { }
        }

        return null;
    }

    private static IEnumerable<string> GetYtDlpExtraDirs()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        var dirs = new List<string>
        {
            Path.Combine(localAppData, "Microsoft", "WinGet", "Links"),
            Path.Combine(userProfile, "scoop", "shims"),
            @"C:\ProgramData\chocolatey\bin",
            @"C:\yt-dlp"
        };

        var pythonRoot = Path.Combine(localAppData, "Programs", "Python");
        if (Directory.Exists(pythonRoot))
        {
            try
            {
                foreach (var pyDir in Directory.GetDirectories(pythonRoot, "Python*").OrderByDescending(d => d))
                {
                    dirs.Add(Path.Combine(pyDir, "Scripts"));
                }
            }
            catch { }
        }

        return dirs;
    }

    private static IEnumerable<string> GetFfmpegExtraDirs()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        return
        [
            @"C:\ffmpeg\bin",
            @"C:\Program Files\ffmpeg\bin",
            Path.Combine(localAppData, "Microsoft", "WinGet", "Links"),
            Path.Combine(userProfile, "scoop", "shims"),
            @"C:\ProgramData\chocolatey\bin"
        ];
    }
}
