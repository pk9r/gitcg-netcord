using SharedUtils;
using System.Net;
using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.Core.Enums;
using GitcgNetCord.Core.Extensions;
using GitcgSharp.Shared.ImageCreators.MatchTracking.Abstractions;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Logging;
using NetCord;
using NetCord.Rest;
using Color = System.Drawing.Color;

namespace GitcgNetCord.Core.Infrastructure;

public record MatchCardRoleMetadata(
    string Name,
    string IconUrl
);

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

public class DiscordMatchNotificationSender : IMatchNotificationSender
{
    private readonly RestClient? client;
    private readonly ILogger<DiscordMatchNotificationSender> logger;
    private readonly HybridCache? cache;
    private readonly ApplicationEmojiCacheService? emojiCacheService;

    public DiscordMatchNotificationSender(
        RestClient? client,
        ILogger<DiscordMatchNotificationSender> logger,
        HybridCache? cache = null,
        ApplicationEmojiCacheService? emojiCacheService = null
    )
    {
        this.client = client;
        this.logger = logger;
        this.cache = cache;
        this.emojiCacheService = emojiCacheService;
    }

    public DiscordMatchNotificationSender(
        ILogger<DiscordMatchNotificationSender> logger,
        HybridCache? cache = null,
        ApplicationEmojiCacheService? emojiCacheService = null
    )
        : this(null, logger, cache, emojiCacheService)
    {
    }

    public async Task SendMessageAsync(
        ulong channelId,
        MessageProperties message,
        CancellationToken cancellationToken = default
    )
    {
        if (client is null)
        {
            logger.LogWarning(
                "Skipping Discord match notification to channel {ChannelId} because Discord RestClient is unavailable (headless mode).",
                channelId
            );
            return;
        }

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

        if (client is null)
        {
            return [];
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
    ILogger<MatchNotificationDeliveryService> logger,
    TrackedMatchService? trackedMatchService = null,
    MatchTypeWhitelistFilter? whitelistFilter = null,
    IMatchCardImageCreator? matchCardImageCreator = null
)
{
    public const string ToggleStatsCustomId = "ttrk-toggle";
    public const string MatchCardFileName = "match-card.png";

    public static string GetToggleCustomId(Guid matchId) => $"{ToggleStatsCustomId}:{matchId}";

    public async Task<int> DeliverMatchNotificationAsync(
        HoyolabAccount account,
        TrackedMatch match,
        IReadOnlyDictionary<string, string>? emojis = null,
        IReadOnlyDictionary<int, MatchCardRoleMetadata>? roleMetadata = null,
        CancellationToken cancellationToken = default
    )
    {
        var destinations = await destinationService.GetActiveDestinationsForAccountAsync(account.Id, cancellationToken);
        if (destinations.Count == 0)
            return 0;

        var context = await TryGetNotificationContextAsync(account, cancellationToken);
        byte[]? matchCardBytes = await TryRenderMatchCardBytesAsync(match, account.GameRoleId, account.Region, roleMetadata, cancellationToken);
        var isToggleable = IsToggleableMatch(match, whitelistFilter);
        var deliveredCount = 0;

        foreach (var destination in destinations)
        {
            if (cancellationToken.IsCancellationRequested)
                break;

            if (await DeliverToDestinationAsync(account, destination, match, emojis, context, isToggleable, matchCardBytes, cancellationToken))
            {
                deliveredCount++;
            }
        }

        return deliveredCount;
    }

    private async Task<MatchNotificationContext?> TryGetNotificationContextAsync(
        HoyolabAccount account,
        CancellationToken cancellationToken
    )
    {
        if (trackedMatchService == null)
            return null;

        try
        {
            return await trackedMatchService.GetNotificationContextAsync(
                account.GameRoleId,
                account.Region,
                cancellationToken
            );
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Failed to compute match notification context for UID {UID}.", account.GameRoleId);
            return null;
        }
    }

    private async Task<bool> DeliverToDestinationAsync(
        HoyolabAccount account,
        MatchTrackingDestination destination,
        TrackedMatch match,
        IReadOnlyDictionary<string, string>? emojis,
        MatchNotificationContext? context,
        bool isToggleable,
        byte[]? matchCardBytes,
        CancellationToken cancellationToken
    )
    {
        try
        {
            using var imageStream = matchCardBytes != null
                ? new MemoryStream(matchCardBytes, writable: false)
                : null;

            var message = BuildMatchNotificationMessage(
                match,
                account.GameRoleId,
                account.Region,
                emojis,
                context,
                isToggleable,
                imageStream
            );

            await sender.SendMessageAsync(destination.DestinationId, message, cancellationToken);
            return true;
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
            return false;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(
                ex,
                "Failed to deliver match notification for account {AccountId} to destination {DestinationId}.",
                account.Id,
                destination.DestinationId
            );
            return false;
        }
    }

    private async Task<byte[]?> TryRenderMatchCardBytesAsync(
        TrackedMatch match,
        string uid,
        string region,
        IReadOnlyDictionary<int, MatchCardRoleMetadata>? roleMetadata,
        CancellationToken cancellationToken
    )
    {
        if (matchCardImageCreator == null)
            return null;

        try
        {
            var renderData = BuildMatchCardRenderData(match, uid, region, roleMetadata);
            await using var stream = await matchCardImageCreator.CreateImageAsync(renderData, cancellationToken);
            using var ms = new MemoryStream();
            await stream.CopyToAsync(ms, cancellationToken);
            return ms.ToArray();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to render Skia match card for match {MatchId}; falling back to text embed.", match.Id);
            return null;
        }
    }

    public static MatchCardRenderData BuildMatchCardRenderData(
        TrackedMatch match,
        string uid,
        string region,
        IReadOnlyDictionary<int, MatchCardRoleMetadata>? roleMetadata = null
    )
    {
        var offset = ServerTimeUtils.GetServerUtcOffset(region);
        var serverTime = match.MatchTimeUtc.ToOffset(offset);

        return new MatchCardRenderData(
            MatchType: match.MatchType,
            IsWin: match.IsWin,
            SelfName: match.SelfName,
            OppositeName: match.OppositeName,
            SelfLineup: MapLineup(match.SelfLineupCardIds, roleMetadata),
            OppositeLineup: MapLineup(match.OppositeLineupCardIds, roleMetadata),
            TimestampText: $"{serverTime:yyyy/MM/dd HH:mm}",
            Uid: uid,
            IsStatsIncluded: match.IsStatsIncluded,
            IsWhitelistedMode: match.IsWhitelistedMode
        );
    }

    private static IReadOnlyList<MatchCardCharacterItem> MapLineup(
        IReadOnlyList<int> cardIds,
        IReadOnlyDictionary<int, MatchCardRoleMetadata>? roleMetadata
    )
    {
        if (cardIds.Count == 0)
            return [];

        var list = new List<MatchCardCharacterItem>(cardIds.Count);
        foreach (var id in cardIds)
        {
            if (id > 0 && roleMetadata != null && roleMetadata.TryGetValue(id, out var meta))
            {
                list.Add(new MatchCardCharacterItem(id, meta.Name, meta.IconUrl));
            }
            else
            {
                var name = id > 0 ? $"Card #{id}" : "Unknown";
                list.Add(new MatchCardCharacterItem(id, name, string.Empty));
            }
        }

        return list;
    }

    internal static bool IsToggleableMatch(TrackedMatch match, MatchTypeWhitelistFilter? whitelistFilter = null)
    {
        if (!match.IsWhitelistedMode)
            return false;

        if (whitelistFilter != null)
            return whitelistFilter.IsToggleable(match.MatchType);

        return string.Equals(match.MatchType?.Trim(), "Teammate Invitation", StringComparison.OrdinalIgnoreCase);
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
        IReadOnlyDictionary<string, string>? emojis = null,
        MatchNotificationContext? notificationContext = null,
        bool? isToggleableOverride = null,
        Stream? matchCardImageStream = null
    )
    {
        var hasImage = matchCardImageStream != null;
        var embed = BuildMatchNotificationEmbed(match, uid, region, emojis, notificationContext, hasImage);
        var message = new MessageProperties().AddEmbeds(embed);

        if (matchCardImageStream != null)
        {
            message.AddAttachments(new AttachmentProperties(MatchCardFileName, matchCardImageStream));
        }

        var isToggleable = isToggleableOverride ?? IsToggleableMatch(match);
        if (isToggleable)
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
        IReadOnlyDictionary<string, string>? emojis = null,
        MatchNotificationContext? notificationContext = null,
        bool hasCardImage = false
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

        var embed = new EmbedProperties()
            .WithColor(color)
            .WithTitle($"New Match: {match.MatchType}")
            .WithFooter(new EmbedFooterProperties()
                .WithText($"{serverTime:yyyy/MM/dd HH:mm} • UID {uid}")
            );

        if (hasCardImage)
        {
            embed.WithImage($"attachment://{MatchCardFileName}");
        }
        else
        {
            var selfLineup = FormatLineupEmojis(match.SelfLineupCardIds, emojis);
            var oppLineup = FormatLineupEmojis(match.OppositeLineupCardIds, emojis);
            var resultText = match.IsWin ? "Victory" : "Defeat";
            var selfName = string.IsNullOrWhiteSpace(match.SelfName) ? "You" : match.SelfName;
            var oppName = string.IsNullOrWhiteSpace(match.OppositeName) ? "Opponent" : match.OppositeName;

            embed.AddFields(
                new EmbedFieldProperties()
                    .WithName("Matchup")
                    .WithValue($"{selfLineup} **{selfName}** vs **{oppName}** {oppLineup}"),
                new EmbedFieldProperties()
                    .WithName("Result")
                    .WithValue(resultText)
                    .WithInline()
            );
        }

        if (notificationContext != null)
        {
            var streakText = notificationContext.CurrentStreakCount > 0
                ? $"{(notificationContext.IsCurrentWinStreak ? "W" : "L")}{notificationContext.CurrentStreakCount}"
                : "-";
            var todayText = $"{notificationContext.TodayWins}W - {notificationContext.TodayLosses}L";

            embed.AddFields(
                new EmbedFieldProperties()
                    .WithName("Current Streak")
                    .WithValue(streakText)
                    .WithInline(),
                new EmbedFieldProperties()
                    .WithName("Today's W-L")
                    .WithValue(todayText)
                    .WithInline()
            );
        }

        embed.AddFields(
            new EmbedFieldProperties()
                .WithName("Statistics")
                .WithValue(statsStatus)
        );

        return embed;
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
