using System.Text.RegularExpressions;
using Runnel.Models;

namespace Runnel.Services;

public static partial class UrlHelper
{
    [GeneratedRegex(@"https?://[^\s<>""']+", RegexOptions.IgnoreCase)]
    private static partial Regex UrlExtractRegex();

    public static string ExtractUrl(string rawInput)
    {
        if (string.IsNullOrWhiteSpace(rawInput))
            return string.Empty;

        var trimmed = rawInput.Trim();
        var match = UrlExtractRegex().Match(trimmed);
        if (match.Success)
            return match.Value.TrimEnd('.', ',', ')', ']', ';', '!');

        if (trimmed.Contains('.') && !trimmed.Contains(' ') && !trimmed.Contains('\n'))
        {
            var withScheme = "https://" + trimmed;
            if (Uri.TryCreate(withScheme, UriKind.Absolute, out var uri) && IsValidWebHost(uri.Host))
                return withScheme;
        }

        return string.Empty;
    }

    public static (MediaPlatform Platform, string DomainLabel) DetectPlatform(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return (MediaPlatform.Web, string.Empty);

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return (MediaPlatform.Web, string.Empty);

        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            return (MediaPlatform.Web, string.Empty);

        var host = uri.Host.ToLowerInvariant();
        if (host.StartsWith("www."))
            host = host[4..];
        else if (host.StartsWith("m."))
            host = host[2..];

        if (host is "youtube.com" or "youtu.be" or "music.youtube.com" or "youtube-nocookie.com"
            || host.EndsWith(".youtube.com"))
            return (MediaPlatform.YouTube, "YouTube");

        if (host is "instagram.com" or "instagr.am" || host.EndsWith(".instagram.com"))
            return (MediaPlatform.Instagram, "Instagram");

        if (host is "tiktok.com" or "vm.tiktok.com" or "vt.tiktok.com" || host.EndsWith(".tiktok.com"))
            return (MediaPlatform.TikTok, "TikTok");

        if (host is "x.com" or "twitter.com" or "fxtwitter.com" or "vxtwitter.com")
            return (MediaPlatform.X, "X");

        if (host is "reddit.com" or "redd.it" or "old.reddit.com" || host.EndsWith(".reddit.com"))
            return (MediaPlatform.Reddit, "Reddit");

        if (host is "vimeo.com" or "player.vimeo.com")
            return (MediaPlatform.Vimeo, "Vimeo");

        if (host is "twitch.tv" or "clips.twitch.tv" || host.EndsWith(".twitch.tv"))
            return (MediaPlatform.Twitch, "Twitch");

        if (host is "facebook.com" or "fb.watch" or "fb.com" || host.EndsWith(".facebook.com"))
            return (MediaPlatform.Facebook, "Facebook");

        if (host is "soundcloud.com" or "on.soundcloud.com")
            return (MediaPlatform.SoundCloud, "SoundCloud");

        if (host is "pinterest.com" or "pin.it" || host.EndsWith(".pinterest.com"))
            return (MediaPlatform.Pinterest, "Pinterest");

        if (host is "dailymotion.com" or "dai.ly")
            return (MediaPlatform.Dailymotion, "Dailymotion");

        if (host is "kick.com")
            return (MediaPlatform.Kick, "Kick");

        return (MediaPlatform.Web, host);
    }

    public static bool TryNormalizeHttpUrl(string rawInput, out string normalizedUrl, out MediaPlatform platform)
    {
        normalizedUrl = ExtractUrl(rawInput);
        platform = MediaPlatform.Web;

        if (string.IsNullOrWhiteSpace(normalizedUrl))
            return false;

        if (!Uri.TryCreate(normalizedUrl, UriKind.Absolute, out var uri))
            return false;

        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            return false;

        if (!IsValidWebHost(uri.Host))
            return false;

        (platform, _) = DetectPlatform(normalizedUrl);
        return true;
    }

    private static bool IsValidWebHost(string host)
    {
        if (string.IsNullOrWhiteSpace(host))
            return false;

        return host.Contains('.') && !host.StartsWith('.') && !host.EndsWith('.');
    }
}
