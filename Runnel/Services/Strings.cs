using System.Globalization;

namespace Runnel.Services;

public static class Strings
{
    public static bool IsTurkish { get; private set; } = DetectSystemTurkish();

    public static string CurrentCode => IsTurkish ? "tr" : "en";

    public static bool DetectSystemTurkish()
    {
        return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName
            .Equals("tr", StringComparison.OrdinalIgnoreCase);
    }

    public static void SetLanguage(string? languageOverride)
    {
        if (string.IsNullOrWhiteSpace(languageOverride))
        {
            IsTurkish = DetectSystemTurkish();
        }
        else
        {
            IsTurkish = languageOverride.Equals("tr", StringComparison.OrdinalIgnoreCase);
        }
    }

    // --- App & Titlebar ---
    public static string AppTitle => "Runnel";
    public static string SettingsTooltip => IsTurkish ? "Ayarlar" : "Settings";
    public static string ThemeTooltip => IsTurkish ? "Tema Değiştir" : "Switch Theme";
    public static string LanguageTooltip => IsTurkish ? "Switch language to English (EN)" : "Dili Türkçe yap (TR)";
    public static string MinimizeTooltip => IsTurkish ? "Küçült" : "Minimize";
    public static string CloseTooltip => IsTurkish ? "Kapat" : "Close";

    // --- URL Bar ---
    public static string UrlPlaceholder => IsTurkish
        ? "YouTube, Instagram veya herhangi bir video bağlantısı yapıştırın..."
        : "Paste a YouTube, Instagram, or any video link...";
    public static string Paste => IsTurkish ? "Yapıştır" : "Paste";
    public static string Preview => IsTurkish ? "Önizle" : "Preview";
    public static string ClearTooltip => IsTurkish ? "Temizle" : "Clear";

    // --- Empty State ---
    public static string EmptyTitle => IsTurkish
        ? "Bir video bağlantısı yapıştırın"
        : "Paste a video link to get started";
    public static string EmptySubtitle => IsTurkish
        ? "YouTube, Instagram, TikTok, X, Reddit ve 1.800'den fazla siteden önizleme ve indirme."
        : "Preview and download from YouTube, Instagram, TikTok, X, Reddit, and 1,800+ sites.";
    public static string ShortcutHint => IsTurkish
        ? "Hızlı yapıştırma: Ctrl + V"
        : "Quick paste: Ctrl + V";

    // --- Loading ---
    public static string LoadingMetadata => IsTurkish
        ? "Video bilgileri ve tüm kalite seçenekleri alınıyor..."
        : "Fetching video details and all available qualities...";
    public static string Cancel => IsTurkish ? "İptal" : "Cancel";

    // --- Settings ---
    public static string SaveFolderTitle => IsTurkish ? "Kayıt Klasörü" : "Download Folder";
    public static string Change => IsTurkish ? "Değiştir" : "Change";
    public static string SelectFolderDialogTitle => IsTurkish ? "İndirme Klasörünü Seçin" : "Choose Download Folder";
    public static string CookiesTitle => IsTurkish ? "Tarayıcı Çerezleri (İsteğe Bağlı)" : "Browser Cookies (Optional)";
    public static string CookiesSubtitle => IsTurkish
        ? "Oturum veya yaş doğrulaması isteyen Instagram ve YouTube içerikleri için kullanılır."
        : "Used for login-required or age-restricted videos on Instagram, YouTube, and other sites.";
    public static string CookieOff => IsTurkish ? "Kapalı" : "Off";
    public static string EngineReady => IsTurkish
        ? "Altyapı hazır · yt-dlp ve FFmpeg algılandı"
        : "Engine ready · yt-dlp and FFmpeg detected";
    public static string EngineMissing(string items) => IsTurkish
        ? $"Eksik bileşen: {items}"
        : $"Missing dependency: {items}";

    // --- Preview & Controls ---
    public static string OpenInBrowserTooltip => IsTurkish ? "Tarayıcıda aç" : "Open in browser";
    public static string ModeTitle => IsTurkish ? "Tür" : "Type";
    public static string ModeSubtitle => IsTurkish ? "Video veya yalnızca ses" : "Video or audio only";
    public static string ModeVideoTab => IsTurkish ? "Video" : "Video";
    public static string ModeAudioTab => IsTurkish ? "Ses" : "Audio";
    public static string ContainerTitle => IsTurkish ? "Uzantı" : "Format";
    public static string ResolutionHeader => IsTurkish ? "Çözünürlük" : "Resolution";
    public static string AudioQualityHeader => IsTurkish ? "Ses Kalitesi" : "Audio Quality";
    public static string SourceAudioLabel(string summary) => IsTurkish
        ? $"Kaynak ses: {summary}"
        : $"Source audio: {summary}";

    // --- Quality Details ---
    public static string QualityOriginal => IsTurkish ? "Orijinal" : "Original";
    public static string QualityOriginalFast => IsTurkish ? "Dönüştürmesiz · En Hızlı" : "No re-encode · Fastest";
    public static string QualityLossless => IsTurkish ? "Kayıpsız" : "Lossless";
    public static string QualityLosslessPcm => IsTurkish ? "Sıkıştırmasız PCM" : "Uncompressed PCM";
    public static string QualityLosslessFlac => IsTurkish ? "Kayıpsız sıkıştırma" : "Lossless compression";
    public static string QualityHighest => IsTurkish ? "En Yüksek" : "Highest";
    public static string QualityHigh => IsTurkish ? "Yüksek" : "High";
    public static string QualityStandard => IsTurkish ? "Standart" : "Standard";
    public static string QualityCompact => IsTurkish ? "Kompakt" : "Compact";
    public static string QualityLow => IsTurkish ? "Düşük" : "Low";
    public static string QualitySmallest => IsTurkish ? "En Küçük" : "Smallest";
    public static string QualityBest => IsTurkish ? "En İyi" : "Best";
    public static string QualityOriginalVideo => IsTurkish ? "Orijinal Video" : "Original Video";

    public static string DownloadButtonText(string extUpper, string qualityLabel) => IsTurkish
        ? $"{extUpper} İndir · {qualityLabel}"
        : $"Download {extUpper} · {qualityLabel}";
    public static string DownloadDefault(string extUpper) => IsTurkish
        ? $"{extUpper} İndir"
        : $"Download {extUpper}";

    // --- Progress Stages ---
    public static string StagePreparing => IsTurkish ? "Hazırlanıyor..." : "Preparing...";
    public static string StageStarting => IsTurkish ? "İndirme başlatılıyor..." : "Starting download...";
    public static string StageDownloading => IsTurkish ? "İndiriliyor..." : "Downloading...";
    public static string StageConvertingAudio(string extUpper) => IsTurkish
        ? $"{extUpper} dönüştürülüyor..."
        : $"Converting to {extUpper}...";
    public static string StageFinalizingAudio(string extUpper) => IsTurkish
        ? $"{extUpper} hazırlanıyor..."
        : $"Finalizing {extUpper}...";
    public static string StageMergingVideo(string extUpper) => IsTurkish
        ? $"{extUpper} birleştiriliyor..."
        : $"Packaging {extUpper}...";
    public static string StageMetadata => IsTurkish ? "Bilgiler yazılıyor..." : "Embedding metadata...";
    public static string StageCompleted => IsTurkish ? "Tamamlandı" : "Completed";
    public static string EtaPrefix(string eta) => IsTurkish ? $"Kalan {eta}" : $"ETA {eta}";

    // --- Completion Banner ---
    public static string DownloadComplete => IsTurkish ? "İndirme tamamlandı" : "Download complete";
    public static string ShowInFolder => IsTurkish ? "Klasörde Göster" : "Show in Folder";
    public static string Open => IsTurkish ? "Aç" : "Open";

    // --- History ---
    public static string HistoryTitle => IsTurkish ? "İndirme Geçmişi" : "Download History";
    public static string ClearHistory => IsTurkish ? "Geçmişi Temizle" : "Clear History";
    public static string ClearHistoryTooltip => IsTurkish
        ? "Yalnızca listeden kaldırır, bilgisayarınızdaki dosyaları silmez"
        : "Clears list only; downloaded files on your computer are kept";
    public static string RemoveFromHistoryTooltip => IsTurkish
        ? "Geçmişten kaldır (dosya silinmez)"
        : "Remove from history (keeps file on disk)";
    public static string FileMovedWarning => IsTurkish
        ? "Dosya taşındı veya silindi."
        : "File was moved or deleted from disk.";

    // --- Errors ---
    public static string InvalidClipboardUrl => IsTurkish
        ? "Panodaki metin geçerli bir web bağlantısı değil."
        : "Clipboard text is not a valid web URL.";
    public static string InvalidInputUrl => IsTurkish
        ? "Lütfen geçerli bir video bağlantısı (http/https) girin."
        : "Please enter a valid video URL (http/https).";
    public static string BusyDownloading => IsTurkish
        ? "Devam eden indirme tamamlanana kadar yeni video analiz edilemez."
        : "Wait for the current download to finish before loading a new video.";
    public static string OpenCookiesHint => IsTurkish
        ? "Tarayıcı çerezlerini aç →"
        : "Open browser cookies settings →";
    public static string UntitledVideo => IsTurkish ? "Adsız Video" : "Untitled Video";

    public static string ErrYtDlpMissing => IsTurkish
        ? "yt-dlp bulunamadı. Lütfen yt-dlp kurulu olduğundan emin olun."
        : "yt-dlp was not found. Please make sure yt-dlp is installed.";
    public static string ErrFfmpegMissing => IsTurkish
        ? "Ses/video birleştirme veya dönüştürme için FFmpeg gerekli ancak sistemde bulunamadı."
        : "FFmpeg is required for merging or converting audio/video, but was not found.";
    public static string ErrLoginInstagram => IsTurkish
        ? "Instagram bu içerik için oturum istiyor. Sağ üstteki ayarlardan tarayıcı çerezlerini etkinleştirip tekrar deneyin."
        : "Instagram requires sign-in for this content. Enable browser cookies in Settings and try again.";
    public static string ErrLoginGeneric => IsTurkish
        ? "Bu içerik doğrulama veya oturum istiyor. Sağ üstteki ayarlardan tarayıcı çerezlerini etkinleştirip tekrar deneyin."
        : "This content requires sign-in or verification. Enable browser cookies in Settings and try again.";
    public static string ErrPrivateVideo => IsTurkish
        ? "Bu video gizli olarak işaretlenmiş, indirilemiyor."
        : "This video is private and cannot be downloaded.";
    public static string ErrUnavailable => IsTurkish
        ? "Video şu anda erişilebilir değil veya kaldırılmış."
        : "This video is unavailable or has been removed.";
    public static string ErrUnsupportedUrl => IsTurkish
        ? "Bu bağlantıda indirilebilir bir video bulunamadı."
        : "No downloadable video was found at this link.";
    public static string ErrNetwork => IsTurkish
        ? "Bağlantı kurulamadı. İnternet bağlantınızı kontrol edin."
        : "Connection failed. Please check your internet connection.";
    public static string ErrFetchFailed => IsTurkish
        ? "Video bilgisi alınamadı. Bağlantıyı kontrol edip tekrar deneyin."
        : "Could not fetch video information. Check the link and try again.";
    public static string ErrGeneric => IsTurkish
        ? "İşlem sırasında bir hata oluştu. Lütfen tekrar deneyin."
        : "An error occurred during the operation. Please try again.";
}
