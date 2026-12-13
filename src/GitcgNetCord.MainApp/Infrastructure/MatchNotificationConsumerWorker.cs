using GitcgNetCord.Core.Configuration;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.Core.Infrastructure.HoyolabServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace GitcgNetCord.MainApp.Infrastructure;

/// <summary>
/// Consumes match-detected events from Redis Streams, renders Skia match cards, and delivers Discord notifications.
/// </summary>
public sealed class MatchNotificationConsumerWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<MatchTrackingOptions> options,
    ILogger<MatchNotificationConsumerWorker> logger,
    IConnectionMultiplexer? connectionMultiplexer = null
) : BackgroundService
{
    private const int BatchSize = 20;
    private static readonly TimeSpan IdlePollDelay = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan ErrorRetryDelay = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan PendingReclaimIdleTime = TimeSpan.FromSeconds(60);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (connectionMultiplexer == null)
        {
            logger.LogWarning(
                "MatchNotificationConsumerWorker did not start because no Redis IConnectionMultiplexer is registered."
            );
            return;
        }

        var db = connectionMultiplexer.GetDatabase();
        var streamKey = options.Value.NotificationStreamKey;
        var groupName = options.Value.NotificationConsumerGroup;
        var consumerName = options.Value.NotificationConsumerName;

        logger.LogInformation(
            "MatchNotificationConsumerWorker listening on stream {StreamKey} (group: {GroupName}, consumer: {ConsumerName}).",
            streamKey,
            groupName,
            consumerName
        );

        var groupInitialized = false;
        var checkOwnedPending = true;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (!groupInitialized)
                {
                    await EnsureConsumerGroupAsync(db, streamKey, groupName);
                    groupInitialized = true;
                }

                var processedCount = await PollAndProcessOnceAsync(
                    db,
                    streamKey,
                    groupName,
                    consumerName,
                    includeOwnedPending: checkOwnedPending,
                    stoppingToken
                );
                checkOwnedPending = false;

                if (processedCount < BatchSize)
                {
                    await Task.Delay(IdlePollDelay, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Unexpected error in MatchNotificationConsumerWorker.");
                try
                {
                    await Task.Delay(ErrorRetryDelay, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }

        logger.LogInformation("MatchNotificationConsumerWorker stopped.");
    }

    internal static async Task EnsureConsumerGroupAsync(
        IDatabase db,
        string streamKey,
        string groupName
    )
    {
        try
        {
            await db.StreamCreateConsumerGroupAsync(
                key: streamKey,
                groupName: groupName,
                position: StreamPosition.Beginning,
                createStream: true
            );
        }
        catch (RedisServerException ex) when (ex.Message.Contains("BUSYGROUP", StringComparison.OrdinalIgnoreCase))
        {
            // Consumer group already exists.
        }
    }

    internal async Task<int> PollAndProcessOnceAsync(
        IDatabase db,
        string streamKey,
        string groupName,
        string consumerName,
        bool includeOwnedPending,
        CancellationToken cancellationToken
    )
    {
        var entries = new List<StreamEntry>();

        if (includeOwnedPending)
        {
            var ownedPending = await db.StreamReadGroupAsync(
                key: streamKey,
                groupName: groupName,
                consumerName: consumerName,
                position: StreamPosition.Beginning,
                count: BatchSize
            );
            entries.AddRange(ownedPending);
        }

        var reclaimed = await db.StreamAutoClaimAsync(
            key: streamKey,
            consumerGroup: groupName,
            claimingConsumer: consumerName,
            minIdleTimeInMs: (long)PendingReclaimIdleTime.TotalMilliseconds,
            startAtId: StreamPosition.Beginning,
            count: BatchSize
        );
        if (reclaimed.ClaimedEntries.Length > 0)
        {
            entries.AddRange(reclaimed.ClaimedEntries);
        }

        var newEntries = await db.StreamReadGroupAsync(
            key: streamKey,
            groupName: groupName,
            consumerName: consumerName,
            position: StreamPosition.NewMessages,
            count: BatchSize
        );
        entries.AddRange(newEntries);

        if (entries.Count == 0)
            return 0;

        var processed = 0;
        var seenIds = new HashSet<RedisValue>();

        foreach (var entry in entries)
        {
            if (cancellationToken.IsCancellationRequested)
                break;

            if (!seenIds.Add(entry.Id))
                continue;

            if (!MatchTrackingStreamSerializer.TryParse(entry.Values, out var evt) || evt == null)
            {
                logger.LogWarning(
                    "Discarding malformed match-detected stream entry {EntryId} from {StreamKey}.",
                    entry.Id,
                    streamKey
                );
                await db.StreamAcknowledgeAsync(streamKey, groupName, entry.Id);
                processed++;
                continue;
            }

            var handled = await ProcessEventAsync(evt, cancellationToken);
            if (handled)
            {
                await db.StreamAcknowledgeAsync(streamKey, groupName, entry.Id);
                processed++;
            }
        }

        return processed;
    }

    internal async Task<bool> ProcessEventAsync(
        MatchDetectedEvent evt,
        CancellationToken cancellationToken
    )
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var cardRoleService = scope.ServiceProvider.GetRequiredService<HoyolabCardRoleService>();
            var notificationSender = scope.ServiceProvider.GetRequiredService<IMatchNotificationSender>();
            var deliveryService = scope.ServiceProvider.GetRequiredService<MatchNotificationDeliveryService>();

            var account = await dbContext.HoyolabAccounts
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == evt.AccountId, cancellationToken);
            if (account == null)
            {
                logger.LogDebug(
                    "Skipping match notification for match {MatchId}: account {AccountId} was not found or is deleted.",
                    evt.TrackedMatchId,
                    evt.AccountId
                );
                return true;
            }

            var match = await dbContext.TrackedMatches
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == evt.TrackedMatchId, cancellationToken);
            if (match == null)
            {
                logger.LogDebug(
                    "Skipping match notification for account {AccountId}: tracked match {MatchId} was not found.",
                    evt.AccountId,
                    evt.TrackedMatchId
                );
                return true;
            }

            var (_, roleMetadata) = await MatchTrackingProcessor.BuildCardRoleMapsAsync(cardRoleService, logger);
            var emojis = await notificationSender.GetApplicationEmojisMapAsync(cancellationToken);

            await deliveryService.DeliverMatchNotificationAsync(
                account,
                match,
                emojis,
                roleMetadata,
                cancellationToken
            );
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(
                ex,
                "Failed to process match-detected event for account {AccountId} and match {MatchId}; leaving stream entry pending for retry.",
                evt.AccountId,
                evt.TrackedMatchId
            );
            return false;
        }
    }
}
