using GitcgNetCord.Core.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;

namespace GitcgNetCord.Core.Localization;

public sealed class BotLocaleResolver(
    AppDbContext dbContext,
    HybridCache? cache = null
) : IBotLocaleResolver
{
    private const string AutoSentinel = "";

    private static readonly HybridCacheEntryOptions CacheOptions = new()
    {
        Expiration = TimeSpan.FromMinutes(30),
        LocalCacheExpiration = TimeSpan.FromMinutes(5)
    };

    public static string UserCacheKey(ulong userId) => $"locale:user:{userId}";
    public static string GuildCacheKey(ulong guildId) => $"locale:guild:{guildId}";

    public async Task<string> ResolveInteractionAsync(
        ulong userId,
        ulong? guildId,
        string? interactionLocale,
        CancellationToken cancellationToken = default
    )
    {
        var userPref = await GetUserPreferenceAsync(userId, cancellationToken);
        if (userPref is not null)
            return BotLocale.Normalize(userPref);

        if (guildId is > 0)
        {
            var guildPref = await GetGuildDefaultAsync(guildId.Value, cancellationToken);
            if (guildPref is not null)
                return BotLocale.Normalize(guildPref);
        }

        return BotLocale.Normalize(interactionLocale);
    }

    public async Task<string> ResolveGatewayAsync(
        ulong userId,
        ulong? guildId,
        CancellationToken cancellationToken = default
    )
    {
        var userPref = await GetUserPreferenceAsync(userId, cancellationToken);
        if (userPref is not null)
            return BotLocale.Normalize(userPref);

        if (guildId is > 0)
        {
            var guildPref = await GetGuildDefaultAsync(guildId.Value, cancellationToken);
            if (guildPref is not null)
                return BotLocale.Normalize(guildPref);
        }

        return BotLocale.EnUs;
    }

    public async Task<string> ResolveDeliveryAsync(
        ulong userId,
        ulong guildId,
        bool isSharedChannel,
        CancellationToken cancellationToken = default
    )
    {
        if (isSharedChannel && guildId > 0)
        {
            var guildPref = await GetGuildDefaultAsync(guildId, cancellationToken);
            return guildPref is not null ? BotLocale.Normalize(guildPref) : BotLocale.EnUs;
        }

        var userPref = await GetUserPreferenceAsync(userId, cancellationToken);
        if (userPref is not null)
            return BotLocale.Normalize(userPref);

        if (guildId > 0)
        {
            var guildPref = await GetGuildDefaultAsync(guildId, cancellationToken);
            if (guildPref is not null)
                return BotLocale.Normalize(guildPref);
        }

        return BotLocale.EnUs;
    }

    public async Task<string?> GetUserPreferenceAsync(ulong userId, CancellationToken cancellationToken = default)
    {
        if (cache is null)
        {
            return await QueryUserPreferenceAsync(userId, cancellationToken);
        }

        var raw = await cache.GetOrCreateAsync(
            UserCacheKey(userId),
            async cancel => await QueryUserPreferenceAsync(userId, cancel) ?? AutoSentinel,
            CacheOptions,
            cancellationToken: cancellationToken
        );

        return string.IsNullOrEmpty(raw) ? null : raw;
    }

    public async Task<string?> GetGuildDefaultAsync(ulong guildId, CancellationToken cancellationToken = default)
    {
        if (cache is null)
        {
            return await QueryGuildDefaultAsync(guildId, cancellationToken);
        }

        var raw = await cache.GetOrCreateAsync(
            GuildCacheKey(guildId),
            async cancel => await QueryGuildDefaultAsync(guildId, cancel) ?? AutoSentinel,
            CacheOptions,
            cancellationToken: cancellationToken
        );

        return string.IsNullOrEmpty(raw) ? null : raw;
    }

    public ValueTask InvalidateUserAsync(ulong userId, CancellationToken cancellationToken = default)
        => cache is null ? ValueTask.CompletedTask : cache.RemoveAsync(UserCacheKey(userId), cancellationToken);

    public ValueTask InvalidateGuildAsync(ulong guildId, CancellationToken cancellationToken = default)
        => cache is null ? ValueTask.CompletedTask : cache.RemoveAsync(GuildCacheKey(guildId), cancellationToken);

    private async Task<string?> QueryUserPreferenceAsync(ulong userId, CancellationToken cancellationToken)
    {
        var pref = await dbContext.DiscordUsers
            .AsNoTracking()
            .Where(x => x.Id == userId)
            .Select(x => x.PreferredLocale)
            .FirstOrDefaultAsync(cancellationToken);

        return BotLocale.TryNormalizePreference(pref, out var normalized) ? normalized : null;
    }

    private async Task<string?> QueryGuildDefaultAsync(ulong guildId, CancellationToken cancellationToken)
    {
        var pref = await dbContext.DiscordGuildConfigs
            .AsNoTracking()
            .Where(x => x.GuildId == guildId)
            .Select(x => x.DefaultLocale)
            .FirstOrDefaultAsync(cancellationToken);

        return BotLocale.TryNormalizePreference(pref, out var normalized) ? normalized : null;
    }
}
