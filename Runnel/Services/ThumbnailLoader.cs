using System.IO;
using System.Net.Http;
using System.Windows.Media.Imaging;

namespace Runnel.Services;

public static class ThumbnailLoader
{
    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var handler = new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            AutomaticDecompression = System.Net.DecompressionMethods.All
        };

        var client = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(10)
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
        return client;
    }

    public static async Task<BitmapImage?> LoadAsync(
        string primaryUrl,
        IEnumerable<string> fallbackUrls,
        string? refererUrl,
        CancellationToken ct)
    {
        var urls = new List<string>();
        if (!string.IsNullOrWhiteSpace(primaryUrl))
            urls.Add(primaryUrl);
        urls.AddRange(fallbackUrls.Where(u => !string.IsNullOrWhiteSpace(u)));

        foreach (var url in urls.Distinct())
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                if (!string.IsNullOrWhiteSpace(refererUrl) && Uri.TryCreate(refererUrl, UriKind.Absolute, out var refUri))
                {
                    request.Headers.Referrer = new Uri($"{refUri.Scheme}://{refUri.Host}/");
                }

                using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseContentRead, ct);
                if (!response.IsSuccessStatusCode)
                    continue;

                var bytes = await response.Content.ReadAsByteArrayAsync(ct);
                if (bytes.Length < 128)
                    continue;

                var bmp = DecodeBitmap(bytes);
                if (bmp is not null)
                    return bmp;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                // Try next fallback URL
            }
        }

        return null;
    }

    private static BitmapImage? DecodeBitmap(byte[] bytes)
    {
        try
        {
            using var ms = new MemoryStream(bytes);
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.DecodePixelWidth = 360;
            bitmap.StreamSource = ms;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
        catch
        {
            return null;
        }
    }
}
