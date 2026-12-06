using GitcgNetCord.MainApp.Infrastructure.HoyolabServices;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Logging;
using NetCord;
using NetCord.Gateway;

namespace GitcgNetCord.MainApp.Infrastructure;

/// <summary>
/// Manages shared Discord Application Emoji lookup caching and invalidation.
/// </summary>
public class ApplicationEmojiCacheService
{
    public const string CacheKey = "discord:application_emojis";

    internal static readonly HybridCacheEntryOptions CacheEntryOptions = new()
    {
        Expiration = TimeSpan.FromHours(1)
    };

    private readonly HybridCache _cache;
    private readonly ILogger<ApplicationEmojiCacheService> _logger;
    private readonly HoyolabCardRoleService? _cardRoleService;
    private readonly Func<CancellationToken, Task<Dictionary<string, string>>> _fetchEmojiMapAsync;

    public ApplicationEmojiCacheService(
        GatewayClient client,
        HybridCache cache,
        ILogger<ApplicationEmojiCacheService> logger,
        HoyolabCardRoleService? cardRoleService = null
    )
        : this(
            cache,
            logger,
            async ct =>
            {
                var appEmojis = await client.Rest.GetApplicationEmojisAsync(client.Id, cancellationToken: ct);
                return BuildSafeEmojiMap(appEmojis);
            },
            cardRoleService
        )
    {
    }

    internal ApplicationEmojiCacheService(
        HybridCache cache,
        ILogger<ApplicationEmojiCacheService> logger,
        Func<CancellationToken, Task<Dictionary<string, string>>> fetchEmojiMapAsync,
        HoyolabCardRoleService? cardRoleService = null
    )
    {
        _cache = cache;
        _logger = logger;
        _fetchEmojiMapAsync = fetchEmojiMapAsync;
        _cardRoleService = cardRoleService;
    }

    public async Task<Dictionary<string, string>> GetEmojiMapAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await _cache.GetOrCreateAsync(
                CacheKey,
                async cancel => await _fetchEmojiMapAsync(cancel),
                CacheEntryOptions,
                cancellationToken: cancellationToken
            );
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Failed to resolve application emojis from Discord.");
            return [];
        }
    }

    /// <summary>
    /// Invalidates cached Discord application emojis and HoYoLAB card-role metadata.
    /// </summary>
    public async ValueTask InvalidateAsync(CancellationToken cancellationToken = default)
    {
        await _cache.RemoveAsync(CacheKey, cancellationToken);

        if (_cardRoleService != null)
        {
            await _cardRoleService.InvalidateAsync(cancellationToken);
        }
    }

    public static Dictionary<string, string> BuildSafeEmojiMap(IEnumerable<ApplicationEmoji> emojis) =>
        BuildSafeEmojiMap(emojis.Select(e => (e.Name, e.ToString())));

    public static Dictionary<string, string> BuildSafeEmojiMap(IEnumerable<(string Name, string Display)> emojis)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (name, display) in emojis)
        {
            map.TryAdd(name, display);
        }
        return map;
    }
}
