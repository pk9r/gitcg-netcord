using SharedUtils;
using System.Net;
using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.Core.Enums;
using GitcgNetCord.Core.Extensions;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Logging;
using NetCord;
using NetCord.Rest;
using Color = System.Drawing.Color;

namespace GitcgNetCord.Core.Infrastructure;

public interface IMatchNotificationSender
{
    Task SendMessageAsync(
        ulong channelId,
        MessageProperties message,
        CancellationToken cancellationToken = default
    );

    Task<Dictionary<string, string>> GetApplicationEmojisMapAsync(
        CancellationToken cancellationToken = default
    );
}

public class DiscordMatchNotificationSender(
    RestClient client,
    ILogger<DiscordMatchNotificationSender> logger,
    HybridCache? cache = null,
    ApplicationEmojiCacheService? emojiCacheService = null
) : IMatchNotificationSender
{
    public async Task SendMessageAsync(
        ulong channelId,
        MessageProperties message,
        CancellationToken cancellationToken = default
    )
    {
        await client.SendMessageAsync(
            channelId,
            message,
            cancellationToken: cancellationToken
        );
    }

    public async Task<Dictionary<string, string>> GetApplicationEmojisMapAsync(
        CancellationToken cancellationToken = default
    )
    {
        if (emojiCacheService != null)
        {
            return await emojiCacheService.GetEmojiMapAsync(cancellationToken);
        }

        try
        {
            if (cache != null)
            {
                return await cache.GetOrCreateAsync(
                    ApplicationEmojiCacheService.CacheKey,
                    async cancel =>
                    {
                        var appId = await ApplicationEmojiCacheService.ResolveApplicationIdAsync(client, cancel);
                        var appEmojis = await client.GetApplicationEmojisAsync(appId, cancellationToken: cancel);
                        return ApplicationEmojiCacheService.BuildSafeEmojiMap(appEmojis);
                    },
                    ApplicationEmojiCacheService.CacheEntryOptions,
                    cancellationToken: cancellationToken
                );
            }

            var applicationId = await ApplicationEmojiCacheService.ResolveApplicationIdAsync(client, cancellationToken);
            var emojis = await client.GetApplicationEmojisAsync(applicationId, cancellationToken: cancellationToken);
            return ApplicationEmojiCacheService.BuildSafeEmojiMap(emojis);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Failed to resolve application emojis for match tracking delivery.");
            return [];
        }
    }
}

public class MatchNotificationDeliveryService(
    MatchTrackingDestinationService destinationService,
    IMatchNotificationSender sender,
    ILogger<MatchNotificationDeliveryService> logger
)
{
    public const string ToggleStatsCustomId = "ttrk-toggle";

    public static string GetToggleCustomId(Guid matchId) => $"{ToggleStatsCustomId}:{matchId}";

    public async Task<int> DeliverMatchNotificationAsync(
        HoyolabAccount account,
        TrackedMatch match,
        IReadOnlyDictionary<string, string>? emojis = null,
        CancellationToken cancellationToken = default
    )
    {
        var destinations = await destinationService.GetActiveDestinationsForAccountAsync(account.Id, cancellationToken);
        if (destinations.Count == 0)
            return 0;

        var message = BuildMatchNotificationMessage(match, account.GameRoleId, account.Region, emojis);
        var deliveredCount = 0;

        foreach (var destination in destinations)
        {
            if (cancellationToken.IsCancellationRequested)
                break;

            try
            {
                await sender.SendMessageAsync(destination.DestinationId, message, cancellationToken);
                deliveredCount++;
            }
            catch (RestException ex) when (ex.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden)
            {
                var destType = GetDestinationLogType(destination);
                logger.LogWarning(
                    ex,
                    "Match tracking {DestType} {DestinationId} is inaccessible ({StatusCode}). Disabling destination {Id}.",
                    destType,
                    destination.DestinationId,
                    ex.StatusCode,
                    destination.Id
                );
                await destinationService.DisableDestinationAsync(destination.Id, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(
                    ex,
                    "Failed to deliver match notification for account {AccountId} to destination {DestinationId}.",
                    account.Id,
                    destination.DestinationId
                );
            }
        }

        return deliveredCount;
    }

    internal static string GetDestinationLogType(MatchTrackingDestination destination)
    {
        if (destination.GuildId == 0)
            return "DM";

        return destination.DestinationType == MatchTrackingDestinationType.Channel
            ? "channel"
            : "thread";
    }

    public static MessageProperties BuildMatchNotificationMessage(
        TrackedMatch match,
        string uid,
        string region,
        IReadOnlyDictionary<string, string>? emojis = null
    )
    {
        var embed = BuildMatchNotificationEmbed(match, uid, region, emojis);
        var message = new MessageProperties().AddEmbeds(embed);

        if (match.IsWhitelistedMode)
        {
            var button = new ButtonProperties(
                customId: GetToggleCustomId(match.Id),
                label: match.IsStatsIncluded ? "Exclude from Stats" : "Restore to Stats",
                style: match.IsStatsIncluded ? ButtonStyle.Secondary : ButtonStyle.Success
            );
            message.AddComponents(new ActionRowProperties { button });
        }

        return message;
    }

    public static EmbedProperties BuildMatchNotificationEmbed(
        TrackedMatch match,
        string uid,
        string region,
        IReadOnlyDictionary<string, string>? emojis = null
    )
    {
        var offset = ServerTimeUtils.GetServerUtcOffset(region);
        var serverTime = match.MatchTimeUtc.ToOffset(offset);
        var color = match.IsWin ? Color.Green.ToNetCordColor() : Color.Red.ToNetCordColor();

        var statsStatus = !match.IsWhitelistedMode
            ? "Excluded from statistics (mode not tracked)"
            : match.IsStatsIncluded
                ? "Included in tracked statistics"
                : "Excluded from statistics (skipped by user)";

        var selfLineup = FormatLineupEmojis(match.SelfLineupCardIds, emojis);
        var oppLineup = FormatLineupEmojis(match.OppositeLineupCardIds, emojis);
        var resultText = match.IsWin ? "Victory" : "Defeat";

        return new EmbedProperties()
            .WithColor(color)
            .WithTitle($"New Match: {match.MatchType}")
            .AddFields(
                new EmbedFieldProperties().WithName($"{selfLineup} - {match.SelfName}"),
                new EmbedFieldProperties().WithName(resultText),
                new EmbedFieldProperties().WithName($"{oppLineup} - {match.OppositeName}"),
                new EmbedFieldProperties().WithName("Statistics").WithValue(statsStatus)
            )
            .WithFooter(new EmbedFooterProperties()
                .WithText($"{serverTime:yyyy/MM/dd HH:mm} • UID {uid}")
            );
    }

    public static string FormatLineupEmojis(
        IReadOnlyCollection<int> cardIds,
        IReadOnlyDictionary<string, string>? emojis
    )
    {
        if (cardIds.Count == 0)
            return ":question: :question: :question:";

        return string.Join(
            " ",
            cardIds.Select(id =>
                id > 0 && emojis != null && emojis.TryGetValue(id.ToString(), out var emoji)
                    ? emoji
                    : ":question:"
            )
        );
    }
}
