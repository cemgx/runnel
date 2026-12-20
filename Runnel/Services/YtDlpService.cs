using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Runnel.Models;

namespace Runnel.Services;

public sealed partial class YtDlpService
{
    private const string ProgressPrefix = "PROG|";
    private const string FinalPathPrefix = "FINAL_PATH:";

    [GeneratedRegex(@"[\d]+(?:[.,]\d+)?")]
    private static partial Regex NumberRegex();

    public async Task<VideoInfo> FetchMetadataAsync(
        string url,
        string cookieBrowser,
        CancellationToken ct)
    {
        var ytDlp = ToolLocator.YtDlpPath
            ?? throw new InvalidOperationException(Strings.ErrYtDlpMissing);

        var args = new List<string>
        {
            "--dump-single-json",
            "--no-playlist",
            "--no-warnings",
            "--skip-download",
            "--socket-timeout", "15"
        };

        if (!string.IsNullOrWhiteSpace(cookieBrowser) && !cookieBrowser.Equals("none", StringComparison.OrdinalIgnoreCase))
        {
            args.Add("--cookies-from-browser");
            args.Add(cookieBrowser);
        }

        args.Add(url);

        var (exitCode, stdout, stderr) = await RunProcessCaptureAsync(ytDlp, args, ct);

        if (exitCode != 0 || string.IsNullOrWhiteSpace(stdout))
        {
            throw new InvalidOperationException(FormatFriendlyError(stderr, url));
        }

        return ParseVideoInfo(stdout, url);
    }

    public static List<QualityOption> BuildAudioQualitiesForContainer(
        VideoInfo info,
        AudioContainer container)
    {
        var list = new List<QualityOption>();
        var streams = info.AudioStreams;
        double duration = info.DurationSeconds;

        var bestAudio = streams
            .OrderByDescending(a => a.BitrateKbps)
            .ThenByDescending(a => a.Bytes)
            .FirstOrDefault();

        string bestAudioId = bestAudio?.FormatId ?? string.Empty;

        // Lossless PCM / FLAC containers do not use lossy kbps tiers
        if (container is AudioContainer.Wav or AudioContainer.Flac)
        {
            // 16-bit 44.1kHz stereo PCM = 176,400 bytes/sec; FLAC averages ~60% of PCM
            long? estBytes = duration > 0
                ? (long)(duration * 176_400.0 * (container == AudioContainer.Flac ? 0.60 : 1.0))
                : null;

            list.Add(new QualityOption
            {
                Label = container == AudioContainer.Wav ? "WAV" : "FLAC",
                DetailKey = container == AudioContainer.Wav ? "lossless_pcm" : "lossless_flac",
                AudioFormatId = bestAudioId,
                IsLosslessAudio = true,
                EstimatedBytes = estBytes,
                IsAudio = true
            });

            return list;
        }

        // Direct no-reencode Original option for M4A (AAC) or OPUS when matching native stream exists
        if (container == AudioContainer.M4a)
        {
            var bestM4a = streams
                .Where(a => a.IsM4a)
                .OrderByDescending(a => a.BitrateKbps)
                .ThenByDescending(a => a.Bytes)
                .FirstOrDefault();

            if (bestM4a is not null)
            {
                long? origBytes = bestM4a.Bytes > 0
                    ? bestM4a.Bytes
                    : (duration > 0 && bestM4a.BitrateKbps > 0 ? (long)(bestM4a.BitrateKbps * 1000.0 / 8.0 * duration) : null);

                list.Add(new QualityOption
                {
                    Label = "M4A",
                    DetailKey = "original_fast",
                    AudioFormatId = bestM4a.FormatId,
                    AudioBitrateKbps = (int)Math.Round(bestM4a.BitrateKbps),
                    IsOriginalAudio = true,
                    EstimatedBytes = origBytes,
                    IsAudio = true
                });
            }
        }
        else if (container == AudioContainer.Opus)
        {
            var bestOpus = streams
                .Where(a => a.IsOpus)
                .OrderByDescending(a => a.BitrateKbps)
                .ThenByDescending(a => a.Bytes)
                .FirstOrDefault();

            if (bestOpus is not null)
            {
                long? origBytes = bestOpus.Bytes > 0
                    ? bestOpus.Bytes
                    : (duration > 0 && bestOpus.BitrateKbps > 0 ? (long)(bestOpus.BitrateKbps * 1000.0 / 8.0 * duration) : null);

                list.Add(new QualityOption
                {
                    Label = "OPUS",
                    DetailKey = "original_fast",
                    AudioFormatId = bestOpus.FormatId,
                    AudioBitrateKbps = (int)Math.Round(bestOpus.BitrateKbps),
                    IsOriginalAudio = true,
                    EstimatedBytes = origBytes,
                    IsAudio = true
                });
            }
        }

        (int Bitrate, string DetailKey)[] tiers = container == AudioContainer.Opus
            ? [(256, "highest"), (192, "high"), (128, "standard"), (96, "compact"), (64, "smallest")]
            : [(320, "highest"), (256, "high"), (192, "standard"), (128, "compact"), (96, "low"), (64, "smallest")];

        foreach (var (bitrate, detailKey) in tiers)
        {
            string chosenSourceId = bestAudioId;
            if (streams.Count > 1 && bitrate <= 128)
            {
                var efficient = streams
                    .Where(a => a.BitrateKbps >= bitrate)
                    .OrderBy(a => a.BitrateKbps)
                    .FirstOrDefault();
                if (efficient is not null)
                    chosenSourceId = efficient.FormatId;
            }

            list.Add(new QualityOption
            {
                Label = $"{bitrate} kbps",
                DetailKey = detailKey,
                AudioFormatId = chosenSourceId,
                AudioBitrateKbps = bitrate,
                IsOriginalAudio = false,
                EstimatedBytes = duration > 0 ? (long)(bitrate * 1000.0 / 8.0 * duration) : null,
                IsAudio = true
            });
        }

        return list;
    }

    public static string GetExtension(DownloadMode mode, VideoContainer videoContainer, AudioContainer audioContainer) =>
        mode == DownloadMode.Video
            ? videoContainer switch
            {
                VideoContainer.Mkv => "mkv",
                VideoContainer.Webm => "webm",
                VideoContainer.Mov => "mov",
                _ => "mp4"
            }
            : audioContainer switch
            {
                AudioContainer.M4a => "m4a",
                AudioContainer.Wav => "wav",
                AudioContainer.Flac => "flac",
                AudioContainer.Opus => "opus",
                _ => "mp3"
            };

    public async Task<DownloadResult> DownloadAsync(
        VideoInfo info,
        DownloadMode mode,
        VideoContainer videoContainer,
        AudioContainer audioContainer,
        QualityOption quality,
        string outputDirectory,
        string cookieBrowser,
        IProgress<DownloadProgressInfo> progress,
        CancellationToken ct)
    {
        var ytDlp = ToolLocator.YtDlpPath;
        if (string.IsNullOrEmpty(ytDlp))
        {
            return new DownloadResult
            {
                Success = false,
                ErrorMessage = Strings.ErrYtDlpMissing
            };
        }

        Directory.CreateDirectory(outputDirectory);

        string targetExt = GetExtension(mode, videoContainer, audioContainer);
        var uniqueStem = GetUniqueFileStem(outputDirectory, info.Title, targetExt);
        var escapedDir = outputDirectory.Replace("%", "%%");
        var escapedStem = uniqueStem.Replace("%", "%%");
        var outputTemplate = Path.Combine(escapedDir, $"{escapedStem}.%(ext)s");

        var args = new List<string>
        {
            "--no-playlist",
            "--newline",
            "--progress",
            "--no-mtime",
            "--no-warnings",
            "--no-overwrites",
            "--windows-filenames",
            "--concurrent-fragments", "4",
            "--progress-template", $"download:{ProgressPrefix}%(progress._percent_str)s|%(progress._speed_str)s|%(progress._eta_str)s|%(progress.status)s",
            "--print", $"after_move:{FinalPathPrefix}%(filepath)s",
            "-o", outputTemplate
        };

        if (!string.IsNullOrEmpty(ToolLocator.FfmpegDirectory))
        {
            args.Add("--ffmpeg-location");
            args.Add(ToolLocator.FfmpegDirectory);
        }

        if (!string.IsNullOrWhiteSpace(cookieBrowser) && !cookieBrowser.Equals("none", StringComparison.OrdinalIgnoreCase))
        {
            args.Add("--cookies-from-browser");
            args.Add(cookieBrowser);
        }

        if (mode == DownloadMode.Video)
        {
            string formatSelector = BuildVideoFormatSelector(quality, videoContainer);
            args.Add("-f");
            args.Add(formatSelector);

            if (videoContainer == VideoContainer.Webm)
            {
                // Native WebM streams copy instantly; non-WebM sources (e.g. Instagram MP4) cleanly transcode to WebM
                args.Add("--merge-output-format");
                args.Add("webm");
                args.Add("--recode-video");
                args.Add("webm");
            }
            else
            {
                args.Add("--merge-output-format");
                args.Add(targetExt);
                args.Add("--remux-video");
                args.Add(targetExt);
            }
        }
        else
        {
            string audioSelector = BuildAudioFormatSelector(quality, audioContainer);
            args.Add("-f");
            args.Add(audioSelector);
            args.Add("-x");
            args.Add("--audio-format");
            args.Add(targetExt);

            if (quality.IsOriginalAudio)
            {
                args.Add("--audio-quality");
                args.Add("0");
            }
            else if (!quality.IsLosslessAudio)
            {
                int bitrate = quality.AudioBitrateKbps > 0 ? quality.AudioBitrateKbps : 320;
                args.Add("--audio-quality");
                args.Add($"{bitrate}K");
            }

            args.Add("--embed-metadata");
        }

        args.Add(info.SourceUrl);

        progress.Report(new DownloadProgressInfo
        {
            IsIndeterminate = true,
            StageKey = "starting"
        });

        string? finalFilePath = null;
        var errorLines = new List<string>();

        using var process = CreateYtDlpProcess(ytDlp, args);
        try
        {
            process.Start();
        }
        catch (Win32Exception)
        {
            return new DownloadResult
            {
                Success = false,
                ErrorMessage = Strings.ErrYtDlpMissing
            };
        }

        using var reg = ct.Register(() =>
        {
            try
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
            }
            catch { }
        });

        var stdoutTask = Task.Run(async () =>
        {
            while (await process.StandardOutput.ReadLineAsync(ct) is { } line)
            {
                ProcessOutputLine(line, mode, quality, progress, ref finalFilePath);
            }
        }, ct);

        var stderrTask = Task.Run(async () =>
        {
            while (await process.StandardError.ReadLineAsync(ct) is { } line)
            {
                if (line.StartsWith(ProgressPrefix, StringComparison.Ordinal))
                {
                    ProcessOutputLine(line, mode, quality, progress, ref finalFilePath);
                }
                else if (!string.IsNullOrWhiteSpace(line))
                {
                    lock (errorLines)
                        errorLines.Add(line);
                }
            }
        }, ct);

        try
        {
            await Task.WhenAll(stdoutTask, stderrTask);
            await process.WaitForExitAsync(ct);
        }
        catch (OperationCanceledException)
        {
            try
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
            }
            catch { }
            throw;
        }

        if (process.ExitCode == 0)
        {
            progress.Report(new DownloadProgressInfo
            {
                Percent = 100,
                IsIndeterminate = false,
                StageKey = "completed"
            });

            var resolvedPath = finalFilePath;
            if (string.IsNullOrEmpty(resolvedPath))
            {
                var expectedPath = Path.Combine(outputDirectory, $"{uniqueStem}.{targetExt}");
                if (File.Exists(expectedPath))
                    resolvedPath = expectedPath;
            }

            return new DownloadResult
            {
                Success = true,
                FilePath = resolvedPath ?? string.Empty
            };
        }

        var combinedError = string.Join("\n", errorLines);
        bool cookieHint = combinedError.Contains("login", StringComparison.OrdinalIgnoreCase)
            || combinedError.Contains("cookies", StringComparison.OrdinalIgnoreCase)
            || combinedError.Contains("Sign in", StringComparison.OrdinalIgnoreCase)
            || combinedError.Contains("rate-limit", StringComparison.OrdinalIgnoreCase);

        return new DownloadResult
        {
            Success = false,
            ErrorMessage = FormatFriendlyError(combinedError, info.SourceUrl),
            RequiresCookiesHint = cookieHint
        };
    }

    private static string BuildVideoFormatSelector(QualityOption quality, VideoContainer container)
    {
        int h = quality.ActualHeight;

        if (container == VideoContainer.Webm && !string.IsNullOrWhiteSpace(quality.WebmVideoFormatId))
        {
            return h > 0
                ? $"{quality.WebmVideoFormatId}+bestaudio[ext=webm]/{quality.WebmVideoFormatId}+bestaudio/bestvideo[height={h}][ext=webm]+bestaudio[ext=webm]/bestvideo[height={h}]+bestaudio/best"
                : $"{quality.WebmVideoFormatId}+bestaudio[ext=webm]/{quality.WebmVideoFormatId}+bestaudio/best";
        }

        // For MOV (QuickTime), prefer H.264 stream at the exact chosen resolution when available
        string preferredVid = container == VideoContainer.Mov && !string.IsNullOrWhiteSpace(quality.H264VideoFormatId)
            ? quality.H264VideoFormatId
            : quality.VideoFormatId;

        if (!string.IsNullOrWhiteSpace(preferredVid))
        {
            if (quality.HasMuxedAudio && preferredVid == quality.VideoFormatId)
            {
                return h > 0
                    ? $"{preferredVid}/best[height={h}]/best[height<={h}]/best"
                    : $"{preferredVid}/best";
            }

            string audioPref = container is VideoContainer.Mp4 or VideoContainer.Mov
                ? "bestaudio[ext=m4a]"
                : "bestaudio";

            return h > 0
                ? $"{preferredVid}+{audioPref}/{preferredVid}+bestaudio/bestvideo[height={h}]+bestaudio/best[height<={h}]/best"
                : $"{preferredVid}+{audioPref}/{preferredVid}+bestaudio/best";
        }

        if (h > 0)
        {
            return $"bestvideo[height={h}]+bestaudio[ext=m4a]/bestvideo[height={h}]+bestaudio/bestvideo[height<={h}]+bestaudio/best[height<={h}]/best";
        }

        return "bestvideo+bestaudio[ext=m4a]/bestvideo+bestaudio/best";
    }

    private static string BuildAudioFormatSelector(QualityOption quality, AudioContainer container)
    {
        if (quality.IsOriginalAudio)
        {
            if (container == AudioContainer.M4a)
            {
                return !string.IsNullOrWhiteSpace(quality.AudioFormatId)
                    ? $"{quality.AudioFormatId}/bestaudio[ext=m4a]/bestaudio[acodec!=none]/bestaudio/best"
                    : "bestaudio[ext=m4a]/bestaudio[acodec!=none]/bestaudio/best";
            }

            if (container == AudioContainer.Opus)
            {
                return !string.IsNullOrWhiteSpace(quality.AudioFormatId)
                    ? $"{quality.AudioFormatId}/bestaudio[acodec*=opus]/bestaudio[acodec!=none]/bestaudio/best"
                    : "bestaudio[acodec*=opus]/bestaudio[acodec!=none]/bestaudio/best";
            }
        }

        return !string.IsNullOrWhiteSpace(quality.AudioFormatId)
            ? $"{quality.AudioFormatId}/bestaudio[acodec!=none]/bestaudio/best"
            : "bestaudio[acodec!=none]/bestaudio/best";
    }

    private static void ProcessOutputLine(
        string line,
        DownloadMode mode,
        QualityOption quality,
        IProgress<DownloadProgressInfo> progress,
        ref string? finalFilePath)
    {
        if (string.IsNullOrWhiteSpace(line))
            return;

        if (line.StartsWith(FinalPathPrefix, StringComparison.Ordinal))
        {
            var path = line[FinalPathPrefix.Length..].Trim();
            if (!string.IsNullOrEmpty(path))
                finalFilePath = path;
            return;
        }

        if (line.StartsWith(ProgressPrefix, StringComparison.Ordinal))
        {
            var parts = line[ProgressPrefix.Length..].Split('|');
            if (parts.Length >= 4)
            {
                var percentStr = parts[0].Trim();
                var speedStr = CleanMetric(parts[1]);
                var etaStr = CleanMetric(parts[2]);
                var status = parts[3].Trim();

                double percent = ParsePercent(percentStr);

                if (status.Equals("finished", StringComparison.OrdinalIgnoreCase))
                {
                    string finishStage = mode == DownloadMode.Audio
                        ? (quality.IsOriginalAudio ? "finalizing_audio" : "converting_audio")
                        : "merging_video";

                    progress.Report(new DownloadProgressInfo
                    {
                        Percent = 100,
                        IsIndeterminate = true,
                        StageKey = finishStage,
                        SpeedText = string.Empty,
                        EtaRaw = string.Empty
                    });
                }
                else
                {
                    progress.Report(new DownloadProgressInfo
                    {
                        Percent = percent,
                        IsIndeterminate = false,
                        StageKey = "downloading",
                        SpeedText = speedStr,
                        EtaRaw = etaStr
                    });
                }
            }
            return;
        }

        if (line.Contains("[ExtractAudio]", StringComparison.OrdinalIgnoreCase))
        {
            progress.Report(new DownloadProgressInfo
            {
                Percent = 100,
                IsIndeterminate = true,
                StageKey = quality.IsOriginalAudio ? "finalizing_audio" : "converting_audio"
            });
        }
        else if (line.Contains("[Merger]", StringComparison.OrdinalIgnoreCase)
                 || line.Contains("[VideoRemuxer]", StringComparison.OrdinalIgnoreCase)
                 || line.Contains("[VideoConvertor]", StringComparison.OrdinalIgnoreCase))
        {
            progress.Report(new DownloadProgressInfo
            {
                Percent = 100,
                IsIndeterminate = true,
                StageKey = "merging_video"
            });
        }
        else if (line.Contains("[Metadata]", StringComparison.OrdinalIgnoreCase))
        {
            progress.Report(new DownloadProgressInfo
            {
                Percent = 100,
                IsIndeterminate = true,
                StageKey = "metadata"
            });
        }
    }

    private static VideoInfo ParseVideoInfo(string rawStdout, string sourceUrl)
    {
        var jsonStart = rawStdout.IndexOf('{');
        if (jsonStart < 0)
            throw new InvalidOperationException(Strings.ErrFetchFailed);

        var json = rawStdout[jsonStart..];
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var targetElement = root;
        bool usedEntry = false;
        if (root.TryGetProperty("entries", out var entries)
            && entries.ValueKind == JsonValueKind.Array
            && !root.TryGetProperty("formats", out _))
        {
            foreach (var entry in entries.EnumerateArray())
            {
                if (entry.ValueKind == JsonValueKind.Object)
                {
                    targetElement = entry;
                    usedEntry = true;
                    break;
                }
            }
        }

        var title = GetString(targetElement, "title")
            ?? GetString(targetElement, "fulltitle")
            ?? GetString(root, "title")
            ?? Strings.UntitledVideo;

        var uploader = GetString(targetElement, "channel")
            ?? GetString(targetElement, "uploader")
            ?? GetString(targetElement, "uploader_id")
            ?? GetString(root, "uploader")
            ?? string.Empty;

        double duration = GetDouble(targetElement, "duration")
            ?? GetDouble(root, "duration")
            ?? 0;

        var (platform, domainLabel) = UrlHelper.DetectPlatform(sourceUrl);
        if (platform == MediaPlatform.Web)
        {
            var extractor = GetString(targetElement, "extractor_key")
                ?? GetString(root, "extractor_key")
                ?? string.Empty;
            if (extractor.Contains("youtube", StringComparison.OrdinalIgnoreCase))
                platform = MediaPlatform.YouTube;
            else if (extractor.Contains("instagram", StringComparison.OrdinalIgnoreCase))
                platform = MediaPlatform.Instagram;
            else if (extractor.Contains("tiktok", StringComparison.OrdinalIgnoreCase))
                platform = MediaPlatform.TikTok;
            else if (extractor.Contains("twitter", StringComparison.OrdinalIgnoreCase))
                platform = MediaPlatform.X;
            else if (extractor.Contains("reddit", StringComparison.OrdinalIgnoreCase))
                platform = MediaPlatform.Reddit;
            else if (extractor.Contains("vimeo", StringComparison.OrdinalIgnoreCase))
                platform = MediaPlatform.Vimeo;
            else if (extractor.Contains("twitch", StringComparison.OrdinalIgnoreCase))
                platform = MediaPlatform.Twitch;
            else if (extractor.Contains("soundcloud", StringComparison.OrdinalIgnoreCase))
                platform = MediaPlatform.SoundCloud;
            else if (!string.IsNullOrWhiteSpace(extractor) && !extractor.Equals("generic", StringComparison.OrdinalIgnoreCase))
                domainLabel = extractor;
        }

        var thumbUrls = ExtractThumbnails(targetElement);
        if (thumbUrls.Count == 0 && usedEntry)
            thumbUrls = ExtractThumbnails(root);

        var primaryThumb = thumbUrls.FirstOrDefault() ?? string.Empty;
        var fallbacks = thumbUrls.Skip(1).ToList();

        var (videoQualities, audioStreams, sourceAudioSummary, isAudioOnly) =
            ExtractMediaStreams(targetElement, duration);

        var effectiveUrl = GetString(targetElement, "webpage_url") ?? sourceUrl;

        return new VideoInfo
        {
            SourceUrl = effectiveUrl,
            Platform = platform,
            CustomPlatformLabel = domainLabel,
            Title = title.Trim(),
            Uploader = uploader.Trim(),
            DurationSeconds = duration,
            ThumbnailUrl = primaryThumb,
            FallbackThumbnailUrls = fallbacks,
            VideoQualities = videoQualities,
            AudioStreams = audioStreams,
            SourceAudioSummary = sourceAudioSummary,
            IsAudioOnlySource = isAudioOnly
        };
    }

    private static List<string> ExtractThumbnails(JsonElement root)
    {
        var preferred = new List<(int Score, string Url)>();
        var mainThumb = GetString(root, "thumbnail");

        if (root.TryGetProperty("thumbnails", out var thumbs) && thumbs.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in thumbs.EnumerateArray())
            {
                var url = GetString(item, "url");
                if (string.IsNullOrWhiteSpace(url)) continue;

                int width = GetInt(item, "width") ?? 0;
                bool isJpgOrPng = url.Contains(".jpg", StringComparison.OrdinalIgnoreCase)
                    || url.Contains(".jpeg", StringComparison.OrdinalIgnoreCase)
                    || url.Contains(".png", StringComparison.OrdinalIgnoreCase);
                bool isWebp = url.Contains(".webp", StringComparison.OrdinalIgnoreCase);

                int score = 0;
                if (isJpgOrPng) score += 1000;
                else if (!isWebp) score += 500;

                if (width is >= 480 and <= 1280) score += 300 + (width / 10);
                else if (width > 1280) score += 200;
                else score += width / 5;

                preferred.Add((score, url));
            }
        }

        var ordered = preferred
            .OrderByDescending(x => x.Score)
            .Select(x => x.Url)
            .Distinct()
            .Take(5)
            .ToList();

        if (!string.IsNullOrWhiteSpace(mainThumb) && !ordered.Contains(mainThumb))
            ordered.Add(mainThumb);

        return ordered;
    }

    private static (List<QualityOption> Video, List<AudioStreamInfo> AudioStreams, string SourceAudioSummary, bool IsAudioOnly)
        ExtractMediaStreams(JsonElement root, double duration)
    {
        var audioStreams = new List<AudioStreamInfo>();
        var rawVideoEntries = new List<(string FormatId, int DisplayRes, int ActualHeight, int Fps, double Tbr, long Bytes, bool IsMp4, bool IsWebm, bool IsH264, bool HasAudio)>();

        if (root.TryGetProperty("formats", out var formats) && formats.ValueKind == JsonValueKind.Array)
        {
            // Pass 1: Collect all audio-only streams first
            foreach (var f in formats.EnumerateArray())
            {
                var formatId = GetString(f, "format_id") ?? string.Empty;
                var vcodec = GetString(f, "vcodec") ?? "none";
                var acodec = GetString(f, "acodec") ?? "none";
                var ext = (GetString(f, "ext") ?? string.Empty).ToLowerInvariant();
                var protocol = (GetString(f, "protocol") ?? string.Empty).ToLowerInvariant();

                if (ext == "mhtml" || protocol == "mhtml")
                    continue;

                bool hasVideo = !string.Equals(vcodec, "none", StringComparison.OrdinalIgnoreCase);
                bool hasAudio = !string.Equals(acodec, "none", StringComparison.OrdinalIgnoreCase);

                long bytes = GetLong(f, "filesize") ?? GetLong(f, "filesize_approx") ?? 0;
                double abr = GetDouble(f, "abr") ?? 0;
                double tbr = GetDouble(f, "tbr") ?? GetDouble(f, "vbr") ?? abr;

                if (bytes <= 0 && duration > 0 && tbr > 0)
                    bytes = (long)(tbr * 1000.0 / 8.0 * duration);

                if (!hasVideo && hasAudio)
                {
                    double bitrate = abr > 0 ? abr : tbr;
                    bool isM4a = ext is "m4a" or "mp4" || acodec.StartsWith("mp4a", StringComparison.OrdinalIgnoreCase);
                    bool isOpus = acodec.Contains("opus", StringComparison.OrdinalIgnoreCase) || ext == "opus";

                    audioStreams.Add(new AudioStreamInfo
                    {
                        FormatId = formatId,
                        Ext = ext,
                        Codec = acodec,
                        BitrateKbps = bitrate,
                        Bytes = bytes,
                        IsM4a = isM4a,
                        IsOpus = isOpus
                    });
                }
            }

            long bestAudioBytes = audioStreams.Count > 0
                ? audioStreams.OrderByDescending(a => a.IsM4a).ThenByDescending(a => a.BitrateKbps).First().Bytes
                : 0;

            // Pass 2: Collect all video streams with accurate combined sizes
            foreach (var f in formats.EnumerateArray())
            {
                var formatId = GetString(f, "format_id") ?? string.Empty;
                var vcodec = GetString(f, "vcodec") ?? "none";
                var acodec = GetString(f, "acodec") ?? "none";
                var ext = (GetString(f, "ext") ?? string.Empty).ToLowerInvariant();
                var protocol = (GetString(f, "protocol") ?? string.Empty).ToLowerInvariant();

                if (ext == "mhtml" || protocol == "mhtml")
                    continue;

                bool hasVideo = !string.Equals(vcodec, "none", StringComparison.OrdinalIgnoreCase);
                if (!hasVideo) continue;

                int height = GetInt(f, "height") ?? 0;
                int width = GetInt(f, "width") ?? 0;
                if (height <= 0 && width <= 0) continue;

                bool hasAudio = !string.Equals(acodec, "none", StringComparison.OrdinalIgnoreCase);
                long bytes = GetLong(f, "filesize") ?? GetLong(f, "filesize_approx") ?? 0;
                double tbr = GetDouble(f, "tbr") ?? GetDouble(f, "vbr") ?? 0;

                if (bytes <= 0 && duration > 0 && tbr > 0)
                    bytes = (long)(tbr * 1000.0 / 8.0 * duration);

                int shortSide = (width > 0 && height > 0) ? Math.Min(width, height) : Math.Max(width, height);
                int normalizedDisplay = NormalizeResolutionLabel(shortSide);
                int fps = (int)Math.Round(GetDouble(f, "fps") ?? 30);
                bool isMp4 = ext == "mp4";
                bool isWebm = ext == "webm"
                    || vcodec.StartsWith("vp9", StringComparison.OrdinalIgnoreCase)
                    || vcodec.StartsWith("vp09", StringComparison.OrdinalIgnoreCase)
                    || vcodec.StartsWith("av01", StringComparison.OrdinalIgnoreCase);
                bool isH264 = vcodec.StartsWith("avc", StringComparison.OrdinalIgnoreCase)
                    || vcodec.StartsWith("h264", StringComparison.OrdinalIgnoreCase);

                long totalBytes = bytes > 0
                    ? (hasAudio ? bytes : bytes + bestAudioBytes)
                    : 0;

                rawVideoEntries.Add((formatId, normalizedDisplay, height, fps, tbr, totalBytes, isMp4, isWebm, isH264, hasAudio));
            }
        }

        // Build ALL available video qualities from highest (8K/4K/...) down to lowest (240p/144p)
        var videoQualities = rawVideoEntries
            .GroupBy(c => c.DisplayRes)
            .OrderByDescending(g => g.Key)
            .Select(g =>
            {
                var best = g
                    .OrderByDescending(x => x.Fps >= 50 ? 1 : 0)
                    .ThenByDescending(x => x.IsMp4 ? 1 : 0)
                    .ThenByDescending(x => x.IsH264 ? 1 : 0)
                    .ThenByDescending(x => x.Tbr)
                    .ThenByDescending(x => x.Bytes)
                    .First();

                var bestWebm = g
                    .Where(x => x.IsWebm)
                    .OrderByDescending(x => x.Fps >= 50 ? 1 : 0)
                    .ThenByDescending(x => x.Tbr)
                    .FirstOrDefault();

                var bestH264 = g
                    .Where(x => x.IsH264)
                    .OrderByDescending(x => x.Fps >= 50 ? 1 : 0)
                    .ThenByDescending(x => x.Tbr)
                    .FirstOrDefault();

                string label = $"{g.Key}p";
                string detailRaw = g.Key switch
                {
                    >= 4320 => best.Fps >= 50 ? "8K · 60fps" : "8K",
                    >= 2160 => best.Fps >= 50 ? "4K · 60fps" : "4K",
                    >= 1440 => best.Fps >= 50 ? "2K · 60fps" : "2K",
                    >= 1080 => best.Fps >= 50 ? "Full HD · 60fps" : "Full HD",
                    >= 720 => best.Fps >= 50 ? "HD · 60fps" : "HD",
                    _ => best.Fps >= 50 ? "60fps" : string.Empty
                };

                return new QualityOption
                {
                    Label = label,
                    DetailRaw = detailRaw,
                    DisplayResolution = g.Key,
                    ActualHeight = best.ActualHeight,
                    Fps = best.Fps,
                    VideoFormatId = best.FormatId,
                    WebmVideoFormatId = bestWebm.FormatId ?? string.Empty,
                    H264VideoFormatId = bestH264.FormatId ?? string.Empty,
                    HasMuxedAudio = best.HasAudio,
                    EstimatedBytes = best.Bytes > 0 ? best.Bytes : null,
                    IsAudio = false
                };
            })
            .ToList();

        bool isAudioOnlySource = videoQualities.Count == 0 && audioStreams.Count > 0;

        if (videoQualities.Count == 0)
        {
            videoQualities.Add(new QualityOption
            {
                Label = Strings.QualityBest,
                DetailKey = "best_video",
                ActualHeight = 0,
                IsAudio = false
            });
        }

        string sourceSummary = string.Empty;
        var topAudio = audioStreams
            .OrderByDescending(a => a.BitrateKbps)
            .ThenByDescending(a => a.Bytes)
            .FirstOrDefault();

        if (topAudio is not null)
        {
            string codecName = FormatCodecName(topAudio.Codec, topAudio.Ext);
            sourceSummary = topAudio.BitrateKbps > 0
                ? $"{codecName} · ~{Math.Round(topAudio.BitrateKbps)} kbps"
                : codecName;
        }

        return (videoQualities, audioStreams, sourceSummary, isAudioOnlySource);
    }

    private static string FormatCodecName(string codec, string ext)
    {
        if (codec.Contains("opus", StringComparison.OrdinalIgnoreCase)) return "Opus";
        if (codec.StartsWith("mp4a", StringComparison.OrdinalIgnoreCase) || codec.Contains("aac", StringComparison.OrdinalIgnoreCase)) return "AAC";
        if (codec.Contains("vorbis", StringComparison.OrdinalIgnoreCase)) return "Vorbis";
        if (codec.Contains("mp3", StringComparison.OrdinalIgnoreCase)) return "MP3";
        if (codec.Contains("flac", StringComparison.OrdinalIgnoreCase)) return "FLAC";
        return string.IsNullOrWhiteSpace(ext) ? "Audio" : ext.ToUpperInvariant();
    }

    private static int NormalizeResolutionLabel(int raw)
    {
        int[] standards = [4320, 2160, 1440, 1080, 720, 480, 360, 240, 144];
        foreach (var std in standards)
        {
            if (Math.Abs(raw - std) <= Math.Max(14, (int)(std * 0.035)))
                return std;
        }
        return raw;
    }

    private static Process CreateYtDlpProcess(string ytDlpPath, IEnumerable<string> args)
    {
        var psi = new ProcessStartInfo
        {
            FileName = ytDlpPath,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };

        psi.Environment["PYTHONIOENCODING"] = "utf-8";
        psi.Environment["PYTHONUTF8"] = "1";

        foreach (var arg in args)
            psi.ArgumentList.Add(arg);

        return new Process { StartInfo = psi };
    }

    private static async Task<(int ExitCode, string Stdout, string Stderr)> RunProcessCaptureAsync(
        string exePath,
        IEnumerable<string> args,
        CancellationToken ct)
    {
        using var process = CreateYtDlpProcess(exePath, args);
        try
        {
            process.Start();
        }
        catch (Win32Exception)
        {
            throw new InvalidOperationException(Strings.ErrYtDlpMissing);
        }

        using var reg = ct.Register(() =>
        {
            try
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
            }
            catch { }
        });

        var stdoutTask = process.StandardOutput.ReadToEndAsync(ct);
        var stderrTask = process.StandardError.ReadToEndAsync(ct);

        try
        {
            await Task.WhenAll(stdoutTask, stderrTask);
            await process.WaitForExitAsync(ct);
        }
        catch (OperationCanceledException)
        {
            try
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
            }
            catch { }
            throw;
        }

        return (process.ExitCode, await stdoutTask, await stderrTask);
    }

    private static string CleanMetric(string raw)
    {
        var s = raw.Trim();
        if (string.IsNullOrEmpty(s)
            || s.Equals("NA", StringComparison.OrdinalIgnoreCase)
            || s.Equals("N/A", StringComparison.OrdinalIgnoreCase)
            || s.Contains("Unknown", StringComparison.OrdinalIgnoreCase))
        {
            return string.Empty;
        }
        return s;
    }

    private static double ParsePercent(string raw)
    {
        var match = NumberRegex().Match(raw);
        if (!match.Success) return 0;

        var normalized = match.Value.Replace(',', '.');
        return double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out var val)
            ? Math.Clamp(val, 0, 100)
            : 0;
    }

    private static string FormatFriendlyError(string stderr, string url)
    {
        if (string.IsNullOrWhiteSpace(stderr))
            return Strings.ErrFetchFailed;

        if (stderr.Contains("login required", StringComparison.OrdinalIgnoreCase)
            || stderr.Contains("rate-limit", StringComparison.OrdinalIgnoreCase)
            || stderr.Contains("Sign in to confirm", StringComparison.OrdinalIgnoreCase)
            || stderr.Contains("cookies", StringComparison.OrdinalIgnoreCase))
        {
            var (platform, _) = UrlHelper.DetectPlatform(url);
            return platform == MediaPlatform.Instagram
                ? Strings.ErrLoginInstagram
                : Strings.ErrLoginGeneric;
        }

        if (stderr.Contains("Unsupported URL", StringComparison.OrdinalIgnoreCase)
            || stderr.Contains("No video formats found", StringComparison.OrdinalIgnoreCase))
            return Strings.ErrUnsupportedUrl;

        if (stderr.Contains("Private video", StringComparison.OrdinalIgnoreCase))
            return Strings.ErrPrivateVideo;

        if (stderr.Contains("Video unavailable", StringComparison.OrdinalIgnoreCase)
            || stderr.Contains("not available", StringComparison.OrdinalIgnoreCase))
            return Strings.ErrUnavailable;

        if (stderr.Contains("ffmpeg", StringComparison.OrdinalIgnoreCase)
            && (stderr.Contains("not found", StringComparison.OrdinalIgnoreCase)
                || stderr.Contains("not installed", StringComparison.OrdinalIgnoreCase)))
        {
            return Strings.ErrFfmpegMissing;
        }

        if (stderr.Contains("getaddrinfo failed", StringComparison.OrdinalIgnoreCase)
            || stderr.Contains("Unable to download webpage", StringComparison.OrdinalIgnoreCase)
            || stderr.Contains("timed out", StringComparison.OrdinalIgnoreCase))
            return Strings.ErrNetwork;

        var firstError = stderr
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Trim())
            .FirstOrDefault(l => l.StartsWith("ERROR:", StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrEmpty(firstError))
            return firstError["ERROR:".Length..].Trim();

        return Strings.ErrGeneric;
    }

    private static readonly HashSet<string> WindowsReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
    };

    public static string GetUniqueFileStem(string outputDirectory, string rawTitle, string targetExt)
    {
        var baseName = SanitizeFileName(rawTitle);
        var candidate = baseName;
        int counter = 2;

        while (File.Exists(Path.Combine(outputDirectory, $"{candidate}.{targetExt}"))
               || File.Exists(Path.Combine(outputDirectory, $"{candidate}.{targetExt}.part")))
        {
            candidate = $"{baseName} ({counter})";
            counter++;
        }

        return candidate;
    }

    public static string SanitizeFileName(string rawTitle)
    {
        if (string.IsNullOrWhiteSpace(rawTitle))
            return "video";

        var invalidChars = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(rawTitle.Length);
        bool lastWasSpace = false;

        foreach (var ch in rawTitle)
        {
            if (char.IsControl(ch) || Array.IndexOf(invalidChars, ch) >= 0)
            {
                if (!lastWasSpace && sb.Length > 0)
                {
                    sb.Append(' ');
                    lastWasSpace = true;
                }
                continue;
            }

            if (char.IsWhiteSpace(ch))
            {
                if (!lastWasSpace && sb.Length > 0)
                {
                    sb.Append(' ');
                    lastWasSpace = true;
                }
                continue;
            }

            sb.Append(ch);
            lastWasSpace = false;
        }

        var cleaned = sb.ToString().Trim().TrimEnd('.', ' ');

        const int maxLength = 110;
        if (cleaned.Length > maxLength)
        {
            cleaned = cleaned[..maxLength].TrimEnd('.', ' ');
        }

        if (string.IsNullOrWhiteSpace(cleaned))
            return "video";

        if (WindowsReservedNames.Contains(cleaned))
            cleaned = $"_{cleaned}";

        return cleaned;
    }

    private static string? GetString(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static int? GetInt(JsonElement el, string prop)
    {
        if (!el.TryGetProperty(prop, out var v)) return null;
        if (v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i)) return i;
        if (v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var d)) return (int)Math.Round(d);
        return null;
    }

    private static long? GetLong(JsonElement el, string prop)
    {
        if (!el.TryGetProperty(prop, out var v)) return null;
        if (v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out var l)) return l;
        if (v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var d)) return (long)Math.Round(d);
        return null;
    }

    private static double? GetDouble(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var d) ? d : null;
}
