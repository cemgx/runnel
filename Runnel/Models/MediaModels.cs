using System.Globalization;
using System.IO;
using System.Text.Json.Serialization;

namespace Runnel.Models;

public enum MediaPlatform
{
    Web,
    YouTube,
    Instagram,
    TikTok,
    X,
    Reddit,
    Vimeo,
    Twitch,
    Facebook,
    SoundCloud,
    Pinterest,
    Dailymotion,
    Kick
}

public enum DownloadMode
{
    Video,
    Audio
}

public enum VideoContainer
{
    Mp4,
    Mkv,
    Webm,
    Mov
}

public enum AudioContainer
{
    Mp3,
    M4a,
    Wav,
    Flac,
    Opus
}

public sealed class AudioStreamInfo
{
    public string FormatId { get; init; } = string.Empty;
    public string Ext { get; init; } = string.Empty;
    public string Codec { get; init; } = string.Empty;
    public double BitrateKbps { get; init; }
    public long Bytes { get; init; }
    public bool IsM4a { get; init; }
    public bool IsOpus { get; init; }
}

public sealed class QualityOption
{
    public string Label { get; init; } = string.Empty;
    public string DetailKey { get; init; } = string.Empty;
    public string DetailRaw { get; init; } = string.Empty;
    public int DisplayResolution { get; init; }
    public int ActualHeight { get; init; }
    public int Fps { get; init; }
    public string VideoFormatId { get; init; } = string.Empty;
    public string WebmVideoFormatId { get; init; } = string.Empty;
    public string H264VideoFormatId { get; init; } = string.Empty;
    public bool HasMuxedAudio { get; init; }
    public int AudioBitrateKbps { get; init; }
    public string AudioFormatId { get; init; } = string.Empty;
    public bool IsOriginalAudio { get; init; }
    public bool IsLosslessAudio { get; init; }
    public long? EstimatedBytes { get; init; }
    public bool IsAudio { get; init; }

    public string FormattedSize
    {
        get
        {
            if (EstimatedBytes is null or <= 0)
                return string.Empty;

            double mb = EstimatedBytes.Value / (1024.0 * 1024.0);
            if (mb >= 1024)
                return $"~{mb / 1024.0:0.0} GB";
            if (mb >= 10)
                return $"~{mb:0} MB";
            if (mb >= 1)
                return $"~{mb:0.0} MB";
            double kb = EstimatedBytes.Value / 1024.0;
            return $"~{kb:0} KB";
        }
    }
}

public sealed class VideoInfo
{
    public string SourceUrl { get; init; } = string.Empty;
    public MediaPlatform Platform { get; init; }
    public string CustomPlatformLabel { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Uploader { get; init; } = string.Empty;
    public double DurationSeconds { get; init; }
    public string ThumbnailUrl { get; init; } = string.Empty;
    public List<string> FallbackThumbnailUrls { get; init; } = [];
    public List<QualityOption> VideoQualities { get; init; } = [];
    public List<AudioStreamInfo> AudioStreams { get; init; } = [];
    public string SourceAudioSummary { get; init; } = string.Empty;
    public bool IsAudioOnlySource { get; init; }

    public string FormattedDuration
    {
        get
        {
            if (DurationSeconds <= 0)
                return string.Empty;

            var ts = TimeSpan.FromSeconds(Math.Round(DurationSeconds));
            return ts.TotalHours >= 1
                ? $"{(int)ts.TotalHours}:{ts.Minutes:D2}:{ts.Seconds:D2}"
                : $"{ts.Minutes}:{ts.Seconds:D2}";
        }
    }

    public string PlatformName => Platform switch
    {
        MediaPlatform.YouTube => "YouTube",
        MediaPlatform.Instagram => "Instagram",
        MediaPlatform.TikTok => "TikTok",
        MediaPlatform.X => "X",
        MediaPlatform.Reddit => "Reddit",
        MediaPlatform.Vimeo => "Vimeo",
        MediaPlatform.Twitch => "Twitch",
        MediaPlatform.Facebook => "Facebook",
        MediaPlatform.SoundCloud => "SoundCloud",
        MediaPlatform.Pinterest => "Pinterest",
        MediaPlatform.Dailymotion => "Dailymotion",
        MediaPlatform.Kick => "Kick",
        _ => string.IsNullOrWhiteSpace(CustomPlatformLabel) ? "Web" : CustomPlatformLabel
    };
}

public sealed class DownloadProgressInfo
{
    public double Percent { get; init; }
    public bool IsIndeterminate { get; init; }
    public string StageKey { get; init; } = string.Empty;
    public string SpeedText { get; init; } = string.Empty;
    public string EtaRaw { get; init; } = string.Empty;
}

public sealed class DownloadResult
{
    public bool Success { get; init; }
    public string FilePath { get; init; } = string.Empty;
    public string ErrorMessage { get; init; } = string.Empty;
    public bool RequiresCookiesHint { get; init; }
}

public sealed class HistoryItem
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public string Title { get; init; } = string.Empty;
    public string PlatformName { get; init; } = string.Empty;
    public string FormatBadge { get; init; } = string.Empty;
    public string QualityLabel { get; init; } = string.Empty;
    public string FilePath { get; init; } = string.Empty;
    public string SourceUrl { get; init; } = string.Empty;
    public DateTime DownloadedAt { get; init; } = DateTime.Now;

    [JsonIgnore]
    public bool FileExists => !string.IsNullOrEmpty(FilePath) && File.Exists(FilePath);

    public string GetLocalizedTimeLabel(bool isTurkish)
    {
        var now = DateTime.Now;
        if (DownloadedAt.Date == now.Date)
            return DownloadedAt.ToString("HH:mm", CultureInfo.InvariantCulture);

        if (DownloadedAt.Date == now.Date.AddDays(-1))
            return isTurkish ? $"Dün {DownloadedAt:HH:mm}" : $"Yesterday {DownloadedAt:HH:mm}";

        var culture = isTurkish ? CultureInfo.GetCultureInfo("tr-TR") : CultureInfo.GetCultureInfo("en-US");
        return DownloadedAt.ToString("d MMM", culture);
    }
}
