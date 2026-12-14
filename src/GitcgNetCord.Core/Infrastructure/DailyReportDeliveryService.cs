using SharedUtils;
using System.Globalization;
using System.Text;
using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.Core.Extensions;
using GitcgNetCord.Core.Models;
using HoyolabHttpClient.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Logging;
using NetCord.Rest;

namespace GitcgNetCord.Core.Infrastructure;

public class DailyReportDeliveryService
{
    private readonly AppDbContext dbContext;
    private readonly DiscordDailyReportService reportService;
    private readonly ICardStatsCalculator calculator;
    private readonly RestClient? client;
    private readonly ILogger<DailyReportDeliveryService> logger;
    private readonly HybridCache? cache;
    private readonly ApplicationEmojiCacheService? emojiCacheService;

    public DailyReportDeliveryService(
        AppDbContext dbContext,
        DiscordDailyReportService reportService,
        ICardStatsCalculator calculator,
        RestClient? client,
        ILogger<DailyReportDeliveryService> logger,
        HybridCache? cache = null,
        ApplicationEmojiCacheService? emojiCacheService = null
    )
    {
        this.dbContext = dbContext;
        this.reportService = reportService;
        this.calculator = calculator;
        this.client = client;
        this.logger = logger;
        this.cache = cache;
        this.emojiCacheService = emojiCacheService;
    }

    public DailyReportDeliveryService(
        AppDbContext dbContext,
        DiscordDailyReportService reportService,
        ICardStatsCalculator calculator,
        ILogger<DailyReportDeliveryService> logger,
        HybridCache? cache = null,
        ApplicationEmojiCacheService? emojiCacheService = null
    )
        : this(dbContext, reportService, calculator, null, logger, cache, emojiCacheService)
    {
    }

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
            logger.LogWarning(
                "Skipping Discord daily report delivery for account {AccountId} (UID: {UID}) because Discord RestClient is unavailable (headless mode).",
                account.Id,
                account.GameRoleId
            );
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
        var embed = BuildDailyReportEmbed(account, currentSnapshot, previousSnapshot, result, localGameDate, emojis);
        var messageProperties = new MessageProperties().AddEmbeds(embed);

        var deliveredCount = 0;
        foreach (var subscription in subscriptions)
        {
            if (cancellationToken.IsCancellationRequested) break;

            try
            {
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

    public static EmbedProperties BuildDailyReportEmbed(
        HoyolabAccount account,
        CardSnapshot currentSnapshot,
        CardSnapshot? previousSnapshot,
        PeriodicStatsResult result,
        DateTime localGameDate,
        IReadOnlyDictionary<string, string>? emojis = null
    )
    {
        var offset = ServerTimeUtils.GetServerUtcOffset(account.Region);
        var currDate = GetSnapshotGameDate(currentSnapshot, offset, localGameDate);
        var (periodText, dayDiff) = ResolvePeriodText(previousSnapshot, currDate, offset, localGameDate);

        var embed = new EmbedProperties()
            .WithTitle($"Daily TCG Statistics Report - {periodText}")
            .WithColor(System.Drawing.Color.Purple.ToNetCordColor());

        embed.AddFields(
            new EmbedFieldProperties().WithName("UID").WithValue(account.GameRoleId).WithInline(),
            new EmbedFieldProperties().WithName("Region").WithValue(account.Region).WithInline(),
            new EmbedFieldProperties().WithName("Period").WithValue(periodText).WithInline()
        );

        if (previousSnapshot == null || result.TotalGames == 0)
        {
            var isMultiDayEmpty = previousSnapshot != null && dayDiff > 1;
            AddEmptyPeriodNotice(embed, isMultiDayEmpty, currentSnapshot);
            return embed;
        }

        embed.AddFields(
            new EmbedFieldProperties().WithName("Games Played").WithValue($"{result.TotalGames}").WithInline(),
            new EmbedFieldProperties().WithName("Wins").WithValue($"{result.TotalWins} ({FormatWinRate(result.OverallWinRate)})").WithInline(),
            new EmbedFieldProperties().WithName("Losses").WithValue($"{result.TotalGames - result.TotalWins}").WithInline()
        );

        AddCharacterUsageFields(embed, result, emojis);
        AddTopActionsField(embed, result.TopUseActions);

        embed.WithFooter(new EmbedFooterProperties().WithText($"Total to date: {currentSnapshot.TotalGames} games ({currentSnapshot.TotalWins} wins)"));
        return embed;
    }

    private static (string PeriodText, int DayDiff) ResolvePeriodText(
        CardSnapshot? previousSnapshot,
        DateTime currDate,
        TimeSpan offset,
        DateTime localGameDate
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
            > 1 => $"{prevDate:yyyy-MM-dd} ~ {currDate:yyyy-MM-dd} ({dayDiff} days)",
            _ => $"{currDate:yyyy-MM-dd} (Today)"
        };

        return (periodText, dayDiff);
    }

    private static void AddEmptyPeriodNotice(EmbedProperties embed, bool isMultiDayEmpty, CardSnapshot currentSnapshot)
    {
        var noticeText = isMultiDayEmpty
            ? "No matches were recorded during this period."
            : "No matches were recorded for this server day.";

        embed.AddFields(
            new EmbedFieldProperties()
                .WithName("Notice")
                .WithValue(noticeText)
        );
        embed.WithFooter(new EmbedFooterProperties().WithText($"Total recorded to date: {currentSnapshot.TotalGames} games ({currentSnapshot.TotalWins} wins)"));
    }

    private static void AddCharacterUsageFields(
        EmbedProperties embed,
        PeriodicStatsResult result,
        IReadOnlyDictionary<string, string>? emojis
    )
    {
        var charactersToDisplay = result.UsedCharacters.Count > 0 ? result.UsedCharacters : result.TopUseCharacters;
        if (charactersToDisplay.Count == 0)
        {
            return;
        }

        const int maxFieldLength = 1024;
        var currentFieldName = "Characters Used";
        var sb = new StringBuilder();

        for (var i = 0; i < charactersToDisplay.Count; i++)
        {
            var card = charactersToDisplay[i];
            var emojiPrefix = emojis != null && emojis.TryGetValue(card.Id.ToString(), out var emoji)
                ? $"{emoji} "
                : string.Empty;
            var line = $"{i + 1}. {emojiPrefix}**{card.Name}** - {card.UseCount} games ({FormatWinRate(card.WinRate)} - {card.Proficiency}W/{card.UseCount - card.Proficiency}L)\n";

            if (sb.Length + line.Length > maxFieldLength && sb.Length > 0)
            {
                embed.AddFields(new EmbedFieldProperties().WithName(currentFieldName).WithValue(sb.ToString().TrimEnd()));
                sb.Clear();
                currentFieldName = "Characters Used (Cont.)";
            }

            sb.Append(line);
        }

        if (sb.Length > 0)
        {
            embed.AddFields(new EmbedFieldProperties().WithName(currentFieldName).WithValue(sb.ToString().TrimEnd()));
        }
    }

    private static void AddTopActionsField(EmbedProperties embed, IReadOnlyList<CardDeltaStat> topUseActions)
    {
        if (topUseActions.Count == 0)
        {
            return;
        }

        var sb = new StringBuilder();
        for (var i = 0; i < Math.Min(10, topUseActions.Count); i++)
        {
            var card = topUseActions[i];
            sb.AppendLine($"{i + 1}. **{card.Name}** - {card.UseCount} times");
        }

        embed.AddFields(new EmbedFieldProperties().WithName("Top Actions").WithValue(sb.ToString().TrimEnd()));
    }

    internal static string FormatWinRate(float winRate) =>
        winRate.ToString("0.0%", CultureInfo.InvariantCulture);
}
