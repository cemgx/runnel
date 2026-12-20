namespace Runnel.Models;

public sealed class AppSettings
{
    public string DownloadDirectory { get; set; } = string.Empty;
    public bool IsDarkTheme { get; set; }
    public string CookieBrowser { get; set; } = "none"; // none, chrome, edge, firefox, brave
    /// <summary>
    /// Empty or null means follow OS display language automatically.
    /// Once manually changed by the user, stores "tr" or "en".
    /// </summary>
    public string? Language { get; set; }
}
