using System.Collections.Concurrent;
using HoyolabHttpClient;
using HoyolabHttpClient.Responses.CardRoles;
using Microsoft.Extensions.Caching.Hybrid;

namespace GitcgNetCord.Core.Infrastructure.HoyolabServices;

public class HoyolabCardRoleService(
    HoyolabHttpClientService hoyolab,
    HybridCache cache
)
{
    internal static readonly HybridCacheEntryOptions CacheEntryOptions = new()
    {
        Expiration = TimeSpan.FromHours(1),
        LocalCacheExpiration = TimeSpan.FromMinutes(5)
    };

    private readonly ConcurrentDictionary<string, byte> _cachedLanguages = new(StringComparer.OrdinalIgnoreCase);

    public async Task<Data>
        GetCardRolesAsync(string lang = "en-us")
    {
        _cachedLanguages.TryAdd(lang, 0);
        var cacheKey = GetCacheKey(lang);
        var cachedCardRoles = await cache
            .GetOrCreateAsync(
                key: cacheKey,
                factory: FetchCardRolesAsync,
                options: CacheEntryOptions
            );

        return cachedCardRoles;

        async ValueTask<Data>
            FetchCardRolesAsync(
                CancellationToken cancellationToken = default
            )
        {
            var cardRoles = await hoyolab
                .GetCardRolesAsync(lang);
            return cardRoles;
        }
    }

    /// <summary>
    /// Evicts cached card-role metadata for known languages so newly released characters resolve immediately.
    /// </summary>
    public async ValueTask InvalidateAsync(CancellationToken cancellationToken = default)
    {
        var langs = new HashSet<string>(_cachedLanguages.Keys, StringComparer.OrdinalIgnoreCase)
        {
            "en-us",
            "vi-vn"
        };

        foreach (var lang in langs)
        {
            await cache.RemoveAsync(GetCacheKey(lang), cancellationToken);
        }
    }

    internal static string GetCacheKey(string lang) => $"card-roles:{lang}";
}
