using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Media.Imaging;
using CallPeek.Core.Storage;

namespace CallPeek.Infrastructure;

/// <summary>
/// Loads QRZ photos in the background so they never slow down a lookup.
/// HTTPS only, qrz.com hosts only, max 2 MB, image content only, cached on disk for 30 days.
/// </summary>
public sealed class PhotoService : IDisposable
{
    private const long MaxBytes = 2 * 1024 * 1024;
    private static readonly TimeSpan MaxAge = TimeSpan.FromDays(30);
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(6) };
    private readonly string _folder = Path.Combine(AppPaths.DataFolder, "photos");

    public PhotoService()
    {
        Directory.CreateDirectory(_folder);
        _ = Task.Run(Cleanup);
    }

    public async Task<BitmapSource?> GetAsync(string url, CancellationToken ct)
    {
        if (!TryNormalize(url, out var uri)) return null;
        var file = Path.Combine(_folder, Hash(uri.AbsoluteUri) + ".img");
        try
        {
            byte[]? bytes = null;
            if (File.Exists(file) && DateTime.UtcNow - File.GetLastWriteTimeUtc(file) < MaxAge)
                bytes = await File.ReadAllBytesAsync(file, ct);

            if (bytes is null)
            {
                using var response = await _http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, ct);
                if (!response.IsSuccessStatusCode) return null;
                var type = response.Content.Headers.ContentType?.MediaType ?? "";
                if (!type.StartsWith("image/", StringComparison.OrdinalIgnoreCase)) return null;
                if (response.Content.Headers.ContentLength is > MaxBytes) return null;

                await using var stream = await response.Content.ReadAsStreamAsync(ct);
                using var buffer = new MemoryStream();
                var chunk = new byte[81920];
                int read;
                while ((read = await stream.ReadAsync(chunk, ct)) > 0)
                {
                    if (buffer.Length + read > MaxBytes) return null;
                    buffer.Write(chunk, 0, read);
                }
                bytes = buffer.ToArray();
                var tmp = file + ".tmp";
                await File.WriteAllBytesAsync(tmp, bytes, ct);
                File.Move(tmp, file, overwrite: true);
            }

            return Decode(bytes);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or TaskCanceledException or NotSupportedException or InvalidOperationException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static BitmapSource? Decode(byte[] bytes)
    {
        try
        {
            var img = new BitmapImage();
            img.BeginInit();
            img.CacheOption = BitmapCacheOption.OnLoad;
            img.DecodePixelHeight = 220;
            img.StreamSource = new MemoryStream(bytes);
            img.EndInit();
            img.Freeze();
            return img;
        }
        catch (Exception ex) when (ex is NotSupportedException or FileFormatException or ArgumentException or IOException)
        {
            return null;
        }
    }

    private static bool TryNormalize(string? url, out Uri uri)
    {
        uri = null!;
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var u)) return false;
        if (u.Scheme == Uri.UriSchemeHttp)
            u = new UriBuilder(u) { Scheme = Uri.UriSchemeHttps, Port = -1 }.Uri;
        if (u.Scheme != Uri.UriSchemeHttps) return false;
        var host = u.Host.ToLowerInvariant();
        if (host != "qrz.com" && !host.EndsWith(".qrz.com", StringComparison.Ordinal)) return false;
        uri = u;
        return true;
    }

    private static string Hash(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)))[..32];

    private void Cleanup()
    {
        try
        {
            foreach (var f in Directory.EnumerateFiles(_folder))
                if (DateTime.UtcNow - File.GetLastWriteTimeUtc(f) > MaxAge) File.Delete(f);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    public void Dispose() => _http.Dispose();
}
