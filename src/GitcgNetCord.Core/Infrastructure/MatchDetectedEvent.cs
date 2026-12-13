using System.Globalization;
using GitcgNetCord.Core.Configuration;
using GitcgNetCord.Core.Entities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace GitcgNetCord.Core.Infrastructure;

/// <summary>
/// Event payload published when <see cref="MatchTrackingProcessor"/> detects and persists a new tracked match.
/// </summary>
public sealed record MatchDetectedEvent(
    Guid AccountId,
    Guid TrackedMatchId,
    string GameUid,
    string Region,
    DateTimeOffset DetectedAtUtc
);

/// <summary>
/// Dispatches notifications for newly recorded tracked matches (either in-process or across services via Redis Streams).
/// </summary>
public interface IMatchNotificationDispatcher
{
    Task<int> DispatchMatchDetectedAsync(
        HoyolabAccount account,
        TrackedMatch match,
        IReadOnlyDictionary<string, string>? emojis = null,
        IReadOnlyDictionary<int, MatchCardRoleMetadata>? roleMetadata = null,
        CancellationToken cancellationToken = default
    );
}

/// <summary>
/// Serializes and parses <see cref="MatchDetectedEvent"/> payloads for Redis Streams.
/// </summary>
public static class MatchTrackingStreamSerializer
{
    public const string AccountIdField = "accountId";
    public const string MatchIdField = "matchId";
    public const string GameUidField = "gameUid";
    public const string RegionField = "region";
    public const string DetectedAtUtcField = "detectedAtUtc";

    public static NameValueEntry[] ToNameValueEntries(MatchDetectedEvent evt) =>
    [
        new(AccountIdField, evt.AccountId.ToString("D")),
        new(MatchIdField, evt.TrackedMatchId.ToString("D")),
        new(GameUidField, evt.GameUid),
        new(RegionField, evt.Region),
        new(DetectedAtUtcField, evt.DetectedAtUtc.ToString("O", CultureInfo.InvariantCulture))
    ];

    public static bool TryParse(NameValueEntry[] entries, out MatchDetectedEvent? evt)
    {
        evt = null;
        if (entries.Length == 0)
            return false;

        string? accountIdRaw = null;
        string? matchIdRaw = null;
        string? gameUid = null;
        string? region = null;
        string? detectedAtRaw = null;

        foreach (var entry in entries)
        {
            if (entry.Name == AccountIdField)
                accountIdRaw = entry.Value;
            else if (entry.Name == MatchIdField)
                matchIdRaw = entry.Value;
            else if (entry.Name == GameUidField)
                gameUid = entry.Value;
            else if (entry.Name == RegionField)
                region = entry.Value;
            else if (entry.Name == DetectedAtUtcField)
                detectedAtRaw = entry.Value;
        }

        if (!Guid.TryParse(accountIdRaw, out var accountId) ||
            !Guid.TryParse(matchIdRaw, out var matchId))
        {
            return false;
        }

        var detectedAt = DateTimeOffset.TryParse(
            detectedAtRaw,
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind,
            out var parsedTime)
            ? parsedTime
            : DateTimeOffset.UtcNow;

        evt = new MatchDetectedEvent(
            AccountId: accountId,
            TrackedMatchId: matchId,
            GameUid: gameUid ?? string.Empty,
            Region: region ?? string.Empty,
            DetectedAtUtc: detectedAt
        );
        return true;
    }
}

/// <summary>
/// No-op dispatcher used in isolated host/test modes where external backing services are disabled.
/// </summary>
public sealed class NullMatchNotificationDispatcher : IMatchNotificationDispatcher
{
    public Task<int> DispatchMatchDetectedAsync(
        HoyolabAccount account,
        TrackedMatch match,
        IReadOnlyDictionary<string, string>? emojis = null,
        IReadOnlyDictionary<int, MatchCardRoleMetadata>? roleMetadata = null,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(0);
}

/// <summary>
/// In-process dispatcher that renders and delivers Discord notifications immediately via <see cref="MatchNotificationDeliveryService"/>.
/// </summary>
public sealed class DirectMatchNotificationDispatcher(
    MatchNotificationDeliveryService deliveryService,
    IMatchNotificationSender notificationSender
) : IMatchNotificationDispatcher
{
    private IReadOnlyDictionary<string, string>? _cachedEmojis;

    public async Task<int> DispatchMatchDetectedAsync(
        HoyolabAccount account,
        TrackedMatch match,
        IReadOnlyDictionary<string, string>? emojis = null,
        IReadOnlyDictionary<int, MatchCardRoleMetadata>? roleMetadata = null,
        CancellationToken cancellationToken = default
    )
    {
        var resolvedEmojis = emojis;
        if (resolvedEmojis == null)
        {
            _cachedEmojis ??= await notificationSender.GetApplicationEmojisMapAsync(cancellationToken);
            resolvedEmojis = _cachedEmojis;
        }
        return await deliveryService.DeliverMatchNotificationAsync(
            account,
            match,
            resolvedEmojis,
            roleMetadata,
            cancellationToken
        );
    }
}

/// <summary>
/// Redis Streams producer that publishes newly recorded tracked matches so <c>MainApp</c> can render Skia cards and deliver Discord notifications.
/// </summary>
public sealed class RedisStreamMatchNotificationDispatcher(
    IConnectionMultiplexer connectionMultiplexer,
    IOptions<MatchTrackingOptions> options,
    ILogger<RedisStreamMatchNotificationDispatcher> logger,
    TimeProvider? timeProvider = null
) : IMatchNotificationDispatcher
{
    private const int MaxApproximateStreamLength = 10_000;

    public async Task<int> DispatchMatchDetectedAsync(
        HoyolabAccount account,
        TrackedMatch match,
        IReadOnlyDictionary<string, string>? emojis = null,
        IReadOnlyDictionary<int, MatchCardRoleMetadata>? roleMetadata = null,
        CancellationToken cancellationToken = default
    )
    {
        var evt = new MatchDetectedEvent(
            AccountId: account.Id,
            TrackedMatchId: match.Id,
            GameUid: match.GameUid,
            Region: match.Region,
            DetectedAtUtc: (timeProvider ?? TimeProvider.System).GetUtcNow()
        );

        var db = connectionMultiplexer.GetDatabase();
        var entries = MatchTrackingStreamSerializer.ToNameValueEntries(evt);
        var streamKey = options.Value.NotificationStreamKey;

        var entryId = await db.StreamAddAsync(
            key: streamKey,
            streamPairs: entries,
            maxLength: MaxApproximateStreamLength,
            useApproximateMaxLength: true
        );

        logger.LogDebug(
            "Published match-detected event {EntryId} to stream {StreamKey} for account {AccountId} and match {MatchId}.",
            entryId,
            streamKey,
            account.Id,
            match.Id
        );

        return 1;
    }
}
