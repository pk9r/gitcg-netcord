using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace GitcgSkia.Preview;

/// <summary>
/// HTTP message handler that caches successful GET image payloads on local disk keyed by SHA-256 of the URI.
/// </summary>
public sealed class DiskCachingHttpMessageHandler : DelegatingHandler
{
    private readonly string _cacheDirectory;

    public DiskCachingHttpMessageHandler(string cacheDirectory, HttpMessageHandler? innerHandler = null)
        : base(innerHandler ?? new HttpClientHandler { UseCookies = false })
    {
        _cacheDirectory = cacheDirectory;
        Directory.CreateDirectory(_cacheDirectory);
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        if (request.Method != HttpMethod.Get || request.RequestUri is null)
        {
            return await base.SendAsync(request, cancellationToken);
        }

        var cacheKey = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(request.RequestUri.AbsoluteUri)));
        var cachePath = Path.Combine(_cacheDirectory, $"{cacheKey}.bin");

        if (File.Exists(cachePath))
        {
            var cachedBytes = await File.ReadAllBytesAsync(cachePath, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(cachedBytes)
            };
        }

        var response = await base.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return response;
        }

        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        var tempPath = $"{cachePath}.{Guid.NewGuid():N}.tmp";
        await File.WriteAllBytesAsync(tempPath, bytes, cancellationToken);
        File.Move(tempPath, cachePath, overwrite: true);

        response.Dispose();
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(bytes)
        };
    }
}
