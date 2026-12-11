using System.Security.Cryptography;
using System.Text.Json;
using GitcgNetCord.MainApp.Configuration;
using HoyolabHttpClient;
using HoyolabHttpClient.Responses.GameRecordCard;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Options;

namespace GitcgNetCord.MainApp.Infrastructure;

public enum HoyolabWebAuthSessionState
{
    PendingLogin,
    PendingCharacterSelection
}

public sealed record HoyolabWebAuthSession(
    string SessionId,
    ulong DiscordUserId,
    ulong ApplicationId,
    string InteractionToken,
    DateTimeOffset InteractionCreatedAtUtc,
    string DeviceId,
    DateTimeOffset ExpiresAtUtc,
    HoyolabWebAuthSessionState State,
    int LoginAttempts,
    string? HoyolabUserId = null,
    string? Token = null,
    IReadOnlyList<GameRecord>? GameRecords = null
);

public sealed record RateLimitCheckResult(
    bool Allowed,
    int RemainingAttempts,
    TimeSpan? RetryAfter
);

internal sealed record UserRateLimitEntry(
    int Count,
    DateTimeOffset WindowExpiresAtUtc
);

public sealed class HoyolabWebAuthSessionStore(
    IDistributedCache cache,
    IOptions<HoyolabWebAuthOptions> options,
    TimeProvider? timeProvider = null
)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<HoyolabWebAuthSession> CreateSessionAsync(
        ulong discordUserId,
        ulong applicationId,
        string interactionToken,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(interactionToken);

        var now = _timeProvider.GetUtcNow();
        var ttl = TimeSpan.FromMinutes(options.Value.SessionTtlMinutes);
        var sessionId = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

        var session = new HoyolabWebAuthSession(
            SessionId: sessionId,
            DiscordUserId: discordUserId,
            ApplicationId: applicationId,
            InteractionToken: interactionToken,
            InteractionCreatedAtUtc: now,
            DeviceId: Guid.NewGuid().ToString(),
            ExpiresAtUtc: now.Add(ttl),
            State: HoyolabWebAuthSessionState.PendingLogin,
            LoginAttempts: 0
        );

        await SaveSessionAsync(session, ttl, cancellationToken);
        return session;
    }

    public async Task<HoyolabWebAuthSession?> GetSessionAsync(
        string? sessionId,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(sessionId) || sessionId.Length > 128)
            return null;

        var raw = await cache.GetStringAsync(GetSessionKey(sessionId), cancellationToken);
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        HoyolabWebAuthSession? session;
        try
        {
            session = JsonSerializer.Deserialize<HoyolabWebAuthSession>(raw);
        }
        catch (JsonException)
        {
            await ConsumeSessionAsync(sessionId, cancellationToken);
            return null;
        }

        if (session is null || session.ExpiresAtUtc <= _timeProvider.GetUtcNow())
        {
            await ConsumeSessionAsync(sessionId, cancellationToken);
            return null;
        }

        return session;
    }

    public async Task<(bool Allowed, HoyolabWebAuthSession? Session)> TryIncrementSessionAttemptAsync(
        string sessionId,
        CancellationToken cancellationToken = default
    )
    {
        var session = await GetSessionAsync(sessionId, cancellationToken);
        if (session is null)
            return (false, null);

        if (session.LoginAttempts >= options.Value.MaxLoginAttemptsPerSession)
            return (false, session);

        var updated = session with { LoginAttempts = session.LoginAttempts + 1 };
        var remaining = updated.ExpiresAtUtc - _timeProvider.GetUtcNow();
        if (remaining <= TimeSpan.Zero)
        {
            await ConsumeSessionAsync(sessionId, cancellationToken);
            return (false, null);
        }

        await SaveSessionAsync(updated, remaining, cancellationToken);
        return (true, updated);
    }

    public async Task<HoyolabWebAuthSession?> SetPendingCharacterSelectionAsync(
        string sessionId,
        HoyolabAuthorize authorize,
        IReadOnlyList<GameRecord> gameRecords,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(authorize);
        ArgumentNullException.ThrowIfNull(gameRecords);

        var session = await GetSessionAsync(sessionId, cancellationToken);
        if (session is null)
            return null;

        var remaining = session.ExpiresAtUtc - _timeProvider.GetUtcNow();
        if (remaining <= TimeSpan.Zero)
        {
            await ConsumeSessionAsync(sessionId, cancellationToken);
            return null;
        }

        var updated = session with
        {
            State = HoyolabWebAuthSessionState.PendingCharacterSelection,
            HoyolabUserId = authorize.HoyolabUserId,
            Token = authorize.Token,
            GameRecords = gameRecords
        };

        await SaveSessionAsync(updated, remaining, cancellationToken);
        return updated;
    }

    public Task ConsumeSessionAsync(
        string sessionId,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(sessionId))
            return Task.CompletedTask;

        return cache.RemoveAsync(GetSessionKey(sessionId), cancellationToken);
    }

    public async Task<RateLimitCheckResult> CheckAndConsumeUserAttemptAsync(
        ulong discordUserId,
        CancellationToken cancellationToken = default
    )
    {
        var now = _timeProvider.GetUtcNow();
        var window = TimeSpan.FromMinutes(options.Value.UserRateLimitWindowMinutes);
        var maxAttempts = options.Value.UserRateLimitMaxAttempts;
        var key = GetUserRateLimitKey(discordUserId);

        UserRateLimitEntry? entry = null;
        var raw = await cache.GetStringAsync(key, cancellationToken);
        if (!string.IsNullOrWhiteSpace(raw))
        {
            try
            {
                entry = JsonSerializer.Deserialize<UserRateLimitEntry>(raw);
            }
            catch (JsonException)
            {
                entry = null;
            }
        }

        if (entry is null || entry.WindowExpiresAtUtc <= now)
        {
            var fresh = new UserRateLimitEntry(1, now.Add(window));
            await cache.SetStringAsync(
                key,
                JsonSerializer.Serialize(fresh),
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = window },
                cancellationToken
            );
            return new RateLimitCheckResult(true, Math.Max(0, maxAttempts - 1), null);
        }

        if (entry.Count >= maxAttempts)
        {
            return new RateLimitCheckResult(false, 0, entry.WindowExpiresAtUtc - now);
        }

        var updated = entry with { Count = entry.Count + 1 };
        await cache.SetStringAsync(
            key,
            JsonSerializer.Serialize(updated),
            new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = updated.WindowExpiresAtUtc - now },
            cancellationToken
        );

        return new RateLimitCheckResult(true, Math.Max(0, maxAttempts - updated.Count), null);
    }

    private Task SaveSessionAsync(
        HoyolabWebAuthSession session,
        TimeSpan ttl,
        CancellationToken cancellationToken
    )
    {
        var json = JsonSerializer.Serialize(session);
        return cache.SetStringAsync(
            GetSessionKey(session.SessionId),
            json,
            new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = ttl },
            cancellationToken
        );
    }

    private static string GetSessionKey(string sessionId) => $"hoyolab-web-auth:session:{sessionId}";
    private static string GetUserRateLimitKey(ulong discordUserId) => $"hoyolab-web-auth:rl:user:{discordUserId}";
}
