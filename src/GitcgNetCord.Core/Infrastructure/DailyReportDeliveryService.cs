using SharedUtils;
using System.Globalization;
using System.Text;
using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.Core.Extensions;
using GitcgNetCord.Core.Localization;
using GitcgNetCord.Core.Models;
using HoyolabHttpClient.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Logging;
using NetCord.Rest;

namespace GitcgNetCord.Core.Infrastructure;

public class DailyReportDeliveryService(
    AppDbContext dbContext,
    DiscordDailyReportService reportService,
    ICardStatsCalculator calculator,
    RestClient? client,
    ILogger<DailyReportDeliveryService> logger,
    HybridCache? cache = null,
    ApplicationEmojiCacheService? emojiCacheService = null,
    IBotLocaleResolver? localeResolver = null,
    IBotLocalizer? localizer = null
)
{
    public virtual async Task<int> DeliverReportsAsync(
        HoyolabAccount account,
        IReadOnlyCollection<Card> allCardsMetadata,
        CardSnapshot currentSnapshot,
        DateTime localGameDate,
        CancellationToken cancellationToken = default
    )
    {
        if (client is null)
        {
            logger.LogInformation("Skipping daily report delivery in headless mode for account {AccountId}.", account.Id);
            return 0;
        }

        var subscriptions = await reportService.GetActiveSubscriptionsForAccountAsync(account.Id, cancellationToken);
        if (subscriptions.Count == 0) return 0;

        var previousSnapshot = await GetPreviousSnapshotAsync(account.GameRoleId, currentSnapshot, cancellationToken);

        var result = calculator.Calculate(
            allCardsMetadata: allCardsMetadata,
            startSnapshot: previousSnapshot?.CardData,
            endSnapshot: currentSnapshot.CardData,
            minUseCount: "1%",
            topWinRateCount: 5,
            topUseCount: 10
        );

        var emojis = await GetApplicationEmojisMapAsync(cancellationToken);
        var activeLocalizer = localizer ?? DefaultLocalizer;
        var embedsByLocale = new Dictionary<string, MessageProperties>(StringComparer.OrdinalIgnoreCase);

        var deliveredCount = 0;
        foreach (var subscription in subscriptions)
        {
            if (cancellationToken.IsCancellationRequested) break;

            try
            {
                var targetLocale = localeResolver is not null
                    ? await localeResolver.ResolveDeliveryAsync(
                        subscription.DiscordUserId,
                        subscription.GuildId,
                        isSharedChannel: false,
                        cancellationToken
                    )
                    : BotLocale.EnUs;

                if (!embedsByLocale.TryGetValue(targetLocale, out var messageProperties))
                {
                    var embed = BuildDailyReportEmbed(
                        account,
                        currentSnapshot,
                        previousSnapshot,
                        result,
                        localGameDate,
                        emojis,
                        activeLocalizer,
                        targetLocale
                    );
                    messageProperties = new MessageProperties().AddEmbeds(embed);
                    embedsByLocale[targetLocale] = messageProperties;
                }

                await client.SendMessageAsync(
                    subscription.ThreadId,
                    messageProperties,
                    cancellationToken: cancellationToken
                );

                var destType = subscription.GuildId == 0 ? "DM" : "thread";
                deliveredCount++;
                logger.LogInformation(
                    "Delivered daily report for account {AccountId} (UID: {UID}) to {DestType} {DestinationId}.",
                    account.Id,
                    account.GameRoleId,
                    destType,
                    subscription.ThreadId
                );
            }
            catch (RestException ex) when (ex.StatusCode is System.Net.HttpStatusCode.NotFound or System.Net.HttpStatusCode.Forbidden)
            {
                var destType = subscription.GuildId == 0 ? "DM" : "thread";
                logger.LogWarning(
                    ex,
                    "{DestType} {DestinationId} is inaccessible ({StatusCode}). Disabling subscription {SubscriptionId}.",
                    destType,
                    subscription.ThreadId,
                    ex.StatusCode,
                    subscription.Id
                );
                await reportService.DisableSubscriptionAsync(subscription.Id, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                var destType = subscription.GuildId == 0 ? "DM" : "thread";
                logger.LogWarning(
                    ex,
                    "Failed to deliver daily report for account {AccountId} to {DestType} {DestinationId}.",
                    account.Id,
                    destType,
                    subscription.ThreadId
                );
            }

            await Task.Delay(500, cancellationToken);
        }

        return deliveredCount;
    }

    public Task<CardSnapshot?> GetPreviousSnapshotAsync(
        string gameUid,
        CardSnapshot currentSnapshot,
        CancellationToken cancellationToken = default
    )
    {
        return dbContext.CardSnapshots
            .AsNoTracking()
            .Where(x => x.GameUid == gameUid &&
                        x.SnapshotType != SnapshotType.UserCustom &&
                        x.Id != currentSnapshot.Id &&
                        x.CreatedAt < currentSnapshot.CreatedAt)
            .OrderByDescending(x => x.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<Dictionary<string, string>> GetApplicationEmojisMapAsync(CancellationToken cancellationToken = default)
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
            logger.LogWarning(ex, "Failed to resolve application emojis for daily report delivery.");
            return [];
        }
    }

    public static DateTime GetSnapshotGameDate(CardSnapshot snapshot, TimeSpan offset, DateTime fallbackDate)
    {
        if (snapshot.Name.StartsWith("daily-", StringComparison.OrdinalIgnoreCase) &&
            DateTime.TryParseExact(snapshot.Name[6..], "yyyyMMdd", null, System.Globalization.DateTimeStyles.None, out var parsedDate))
        {
            return parsedDate;
        }

        if (snapshot.CreatedAt != default)
        {
            return (snapshot.CreatedAt.ToOffset(offset) - TimeSpan.FromHours(4)).Date;
        }

        return fallbackDate;
    }

    private static readonly IBotLocalizer DefaultLocalizer = new JsonBotLocalizer();

    public static EmbedProperties BuildDailyReportEmbed(
        HoyolabAccount account,
        CardSnapshot currentSnapshot,
        CardSnapshot? previousSnapshot,
        PeriodicStatsResult result,
        DateTime localGameDate,
        IReadOnlyDictionary<string, string>? emojis = null,
        IBotLocalizer? localizer = null,
        string? locale = null
    )
    {
        var loc = localizer ?? DefaultLocalizer;
        var resolvedLocale = BotLocale.Normalize(locale);
        var offset = ServerTimeUtils.GetServerUtcOffset(account.Region);
        var currDate = GetSnapshotGameDate(currentSnapshot, offset, localGameDate);
        var (periodText, dayDiff) = ResolvePeriodText(previousSnapshot, currDate, offset, localGameDate, loc, resolvedLocale);

        var embed = new EmbedProperties()
            .WithTitle(loc.Format(resolvedLocale, "daily_report.title", ("period", periodText)))
            .WithColor(System.Drawing.Color.Purple.ToNetCordColor());

        embed.AddFields(
            new EmbedFieldProperties().WithName(loc.Get(resolvedLocale, "daily_report.field_uid")).WithValue(account.GameRoleId).WithInline(),
            new EmbedFieldProperties().WithName(loc.Get(resolvedLocale, "daily_report.field_region")).WithValue(account.Region).WithInline(),
            new EmbedFieldProperties().WithName(loc.Get(resolvedLocale, "daily_report.field_period")).WithValue(periodText).WithInline()
        );

        if (previousSnapshot == null || result.TotalGames == 0)
        {
            var isMultiDayEmpty = previousSnapshot != null && dayDiff > 1;
            AddEmptyPeriodNotice(embed, isMultiDayEmpty, currentSnapshot, loc, resolvedLocale);
            return embed;
        }

        embed.AddFields(
            new EmbedFieldProperties().WithName(loc.Get(resolvedLocale, "daily_report.field_games_played")).WithValue($"{result.TotalGames}").WithInline(),
            new EmbedFieldProperties().WithName(loc.Get(resolvedLocale, "daily_report.field_wins")).WithValue($"{result.TotalWins} ({FormatWinRate(result.OverallWinRate)})").WithInline(),
            new EmbedFieldProperties().WithName(loc.Get(resolvedLocale, "daily_report.field_losses")).WithValue($"{result.TotalGames - result.TotalWins}").WithInline()
        );

        AddCharacterUsageFields(embed, result, emojis, loc, resolvedLocale);
        AddTopActionsField(embed, result.TopUseActions, loc, resolvedLocale);

        embed.WithFooter(new EmbedFooterProperties().WithText(
            loc.Format(resolvedLocale, "daily_report.footer_total", ("games", currentSnapshot.TotalGames), ("wins", currentSnapshot.TotalWins))
        ));
        return embed;
    }

    private static (string PeriodText, int DayDiff) ResolvePeriodText(
        CardSnapshot? previousSnapshot,
        DateTime currDate,
        TimeSpan offset,
        DateTime localGameDate,
        IBotLocalizer loc,
        string locale
    )
    {
        if (previousSnapshot == null)
        {
            return ($"{currDate:yyyy-MM-dd}", 0);
        }

        var prevDate = GetSnapshotGameDate(previousSnapshot, offset, localGameDate);
        var dayDiff = (currDate - prevDate).Days;

        var periodText = dayDiff switch
        {
            1 => $"{prevDate:yyyy-MM-dd}",
            > 1 => loc.Format(locale, "daily_report.period_multi_day", ("start", $"{prevDate:yyyy-MM-dd}"), ("end", $"{currDate:yyyy-MM-dd}"), ("days", dayDiff)),
            _ => loc.Format(locale, "daily_report.period_today", ("date", $"{currDate:yyyy-MM-dd}"))
        };

        return (periodText, dayDiff);
    }

    private static void AddEmptyPeriodNotice(
        EmbedProperties embed,
        bool isMultiDayEmpty,
        CardSnapshot currentSnapshot,
        IBotLocalizer loc,
        string locale
    )
    {
        var noticeText = loc.Get(locale, isMultiDayEmpty ? "daily_report.empty_multi_day" : "daily_report.empty_single_day");

        embed.AddFields(
            new EmbedFieldProperties()
                .WithName(loc.Get(locale, "daily_report.field_notice"))
                .WithValue(noticeText)
        );
        embed.WithFooter(new EmbedFooterProperties().WithText(
            loc.Format(locale, "daily_report.footer_recorded", ("games", currentSnapshot.TotalGames), ("wins", currentSnapshot.TotalWins))
        ));
    }

    private static void AddCharacterUsageFields(
        EmbedProperties embed,
        PeriodicStatsResult result,
        IReadOnlyDictionary<string, string>? emojis,
        IBotLocalizer loc,
        string locale
    )
    {
        var charactersToDisplay = result.UsedCharacters.Count > 0 ? result.UsedCharacters : result.TopUseCharacters;
        if (charactersToDisplay.Count == 0)
        {
            return;
        }

        const int maxFieldLength = 1024;
        var currentFieldName = loc.Get(locale, "daily_report.field_characters_used");
        var sb = new StringBuilder();

        for (var i = 0; i < charactersToDisplay.Count; i++)
        {
            var card = charactersToDisplay[i];
            var emojiPrefix = emojis != null && emojis.TryGetValue(card.Id.ToString(), out var emoji)
                ? $"{emoji} "
                : string.Empty;
            var line = loc.Format(
                locale,
                "daily_report.char_line",
                ("rank", i + 1),
                ("emoji", emojiPrefix),
                ("name", card.Name),
                ("count", card.UseCount),
                ("win_rate", FormatWinRate(card.WinRate)),
                ("wins", card.Proficiency),
                ("losses", card.UseCount - card.Proficiency)
            ) + "\n";

            if (sb.Length + line.Length > maxFieldLength && sb.Length > 0)
            {
                embed.AddFields(new EmbedFieldProperties().WithName(currentFieldName).WithValue(sb.ToString().TrimEnd()));
                sb.Clear();
                currentFieldName = loc.Get(locale, "daily_report.field_characters_used_cont");
            }

            sb.Append(line);
        }

        if (sb.Length > 0)
        {
            embed.AddFields(new EmbedFieldProperties().WithName(currentFieldName).WithValue(sb.ToString().TrimEnd()));
        }
    }

    private static void AddTopActionsField(
        EmbedProperties embed,
        IReadOnlyList<CardDeltaStat> topUseActions,
        IBotLocalizer loc,
        string locale
    )
    {
        if (topUseActions.Count == 0)
        {
            return;
        }

        var sb = new StringBuilder();
        for (var i = 0; i < Math.Min(10, topUseActions.Count); i++)
        {
            var card = topUseActions[i];
            sb.AppendLine(loc.Format(locale, "daily_report.action_line", ("rank", i + 1), ("name", card.Name), ("count", card.UseCount)));
        }

        embed.AddFields(new EmbedFieldProperties().WithName(loc.Get(locale, "daily_report.field_top_actions")).WithValue(sb.ToString().TrimEnd()));
    }

    internal static string FormatWinRate(float winRate) =>
        winRate.ToString("0.0%", CultureInfo.InvariantCulture);
}
