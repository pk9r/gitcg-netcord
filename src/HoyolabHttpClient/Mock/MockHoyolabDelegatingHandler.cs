using System;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using HoyolabHttpClient.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HoyolabHttpClient.Mock;

public sealed class MockHoyolabDelegatingHandler : DelegatingHandler
{
    private readonly IOptions<HoyolabMockOptions> _options;
    private readonly IHostEnvironment _hostEnvironment;
    private readonly ILogger<MockHoyolabDelegatingHandler>? _logger;

    public MockHoyolabDelegatingHandler(
        IOptions<HoyolabMockOptions> options,
        IHostEnvironment hostEnvironment,
        ILogger<MockHoyolabDelegatingHandler>? logger = null)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _hostEnvironment = hostEnvironment ?? throw new ArgumentNullException(nameof(hostEnvironment));
        _logger = logger;
    }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var options = _options.Value;
        if (_hostEnvironment.IsProduction() || !options.Enabled)
        {
            return base.SendAsync(request, cancellationToken);
        }

        if (!HasMockTokenCookie(request, options.MockToken))
        {
            return base.SendAsync(request, cancellationToken);
        }

        var path = request.RequestUri?.AbsolutePath ?? string.Empty;
        object? payload = path switch
        {
            _ when path.EndsWith("/gcg/basicInfo", StringComparison.OrdinalIgnoreCase) =>
                HoyolabMockDatasetBuilder.BuildGcgBasicInfoResponse(options),
            _ when path.EndsWith("/gcg/cardList", StringComparison.OrdinalIgnoreCase) =>
                HoyolabMockDatasetBuilder.BuildGcgCardListResponse(options),
            _ when path.EndsWith("/gcg/matchList", StringComparison.OrdinalIgnoreCase) =>
                HoyolabMockDatasetBuilder.BuildGcgMatchListResponse(options),
            _ when path.EndsWith("/gcg/deckList", StringComparison.OrdinalIgnoreCase) =>
                HoyolabMockDatasetBuilder.BuildDeckListResponse(options),
            _ when path.EndsWith("/getGameRecordCard", StringComparison.OrdinalIgnoreCase) =>
                HoyolabMockDatasetBuilder.BuildGameRecordCardResponse(options),
            _ => null
        };

        if (payload is null)
        {
            return base.SendAsync(request, cancellationToken);
        }

        _logger?.LogDebug("Intercepted HoYoLAB mock request for {Path}.", path);

        var json = JsonSerializer.Serialize(payload, payload.GetType());
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

        return Task.FromResult(response);
    }

    internal static bool HasMockTokenCookie(HttpRequestMessage request, string mockToken)
    {
        if (string.IsNullOrWhiteSpace(mockToken))
        {
            return false;
        }

        if (!request.Headers.TryGetValues("Cookie", out var cookieHeaders))
        {
            return false;
        }

        foreach (var header in cookieHeaders)
        {
            var segments = header.Split(';', StringSplitOptions.RemoveEmptyEntries);
            foreach (var segment in segments)
            {
                var eqIndex = segment.IndexOf('=');
                if (eqIndex <= 0)
                {
                    continue;
                }

                var key = segment[..eqIndex].Trim();
                var value = segment[(eqIndex + 1)..].Trim();
                if (string.Equals(key, "ltoken_v2", StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(value, mockToken, StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
