using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Color = System.Drawing.Color;
using GitcgNetCord.MainApp.Commands.Autocompletes;
using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.MainApp.Entities.Repositories;
using GitcgNetCord.Core.Enums;
using GitcgNetCord.MainApp.Enums;
using GitcgNetCord.Core.Extensions;
using GitcgNetCord.MainApp.Extensions;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.MainApp.Infrastructure;
using GitcgNetCord.Core.Infrastructure.HoyolabServices;
using GitcgNetCord.MainApp.Infrastructure.HoyolabServices;
using GitcgNetCord.Core.Models;
using GitcgNetCord.MainApp.Models;
using GitcgSharp.Shared.ImageCreators.CardStats.Abstractions;
using HoyolabHttpClient;
using HoyolabHttpClient.Models;
using NetCord;
using NetCord.Rest;
using NetCord.Services.ApplicationCommands;

namespace GitcgNetCord.MainApp.Commands.Slash;

public static class CardSlashCommand
{
    internal const int MaxImageWinRateCount = 15;
    internal const int MaxImageUseCount = 20;

    public static async Task ExecuteAsync(
        HoyolabHttpClientService hoyolab,
        IServiceProvider serviceProvider,
        ApplicationCommandContext context,
        [
            SlashCommandParameter(
                Description = "Stats for a specific game version (e.g. 4.7)",
                AutocompleteProviderType = typeof(CardSnapshotAutocompleteProvider)
            )
        ]
        string? version = null,
        [
            SlashCommandParameter(
                Description = "Stats starting from this milestone (version or snapshot name)",
                AutocompleteProviderType = typeof(CardSnapshotAutocompleteProvider)
            )
        ]
        string? from = null,
        [
            SlashCommandParameter(
                Description = "Stats up to this milestone (default: Present)",
                AutocompleteProviderType = typeof(CardSnapshotAutocompleteProvider)
            )
        ]
        string? to = null,
        [
            SlashCommandParameter(
                Description = "Minimum use count for a card to be considered. Default: 1%."
            )
        ]
        string minUseCount = "1%",
        [
            SlashCommandParameter(
                Description = "Number of top win rates to display. Default: 5."
            )
        ]
        int topWinRateCount = 5,
        [
            SlashCommandParameter(
                Description = "Number of top use counts to display. Default: 10."
            )
        ]
        int topUseCount = 10,
        [
            SlashCommandParameter(
                Description = "Output format. Default: `img-dashboard`."
            )
        ]
        CardStatsOutputFormat format = CardStatsOutputFormat.ImageDashboard
    )
    {
        var activeHoyolabAccountService = serviceProvider
            .GetRequiredService<ActiveHoyolabAccountService>();
        var cardSnapshotService = serviceProvider
            .GetRequiredService<CardSnapshotService>();
        var gameVersionService = serviceProvider
            .GetRequiredService<GameVersionService>();
        var calculator = serviceProvider
            .GetRequiredService<ICardStatsCalculator>();

        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredMessage()
        );

        var hoyolabAccount = await activeHoyolabAccountService
            .GetActiveHoyolabAccountAsync(context.User.Id);

        if (hoyolabAccount == null)
        {
            var commands = await context.Client.Rest
                .GetGlobalApplicationCommandsAsync(context.Client.Id);

            var accountCommand = commands
                .FirstOrDefault(x => x.Name == "hoyolab");

            var commandMention = accountCommand != null
                ? $"</hoyolab list:{accountCommand.Id}>"
                : "`/hoyolab list`";

            await context.Interaction.ModifyResponseAsync(message =>
            {
                message.AddEmbeds(new EmbedProperties()
                    .WithTitle("Error")
                    .WithDescription(
                        $"""
                         You don't have an active Hoyolab account.
                         Please use the command {commandMention} to set one up.
                         """
                    )
                    .WithColor(Color.Red.ToNetCordColor())
                );
            });

            return;
        }

        var authorize = new HoyolabAuthorize(
            HoyolabUserId: hoyolabAccount.HoyolabUserId,
            Token: hoyolabAccount.Token
        );

        var uid = hoyolabAccount.GameRoleId;
        var server = hoyolabAccount.Region;

        HoyolabHttpClient.Responses.GcgCardList.Data data;
        try
        {
            data = await hoyolab.GetGcgCardListAsync(
                server: server,
                roleId: uid,
                authorize: authorize
            );
        }
        catch (Exception e)
        {
            await context.Interaction.ModifyResponseAsync(message =>
            {
                message.AddEmbeds(new EmbedProperties()
                    .WithTitle("Error")
                    .WithDescription(e.Message)
                    .WithColor(Color.Red.ToNetCordColor())
                );
            });
            return;
        }

        CardSnapshot? startSnapshot = null;
        CardSnapshot? endSnapshot = null;
        string periodDescription = "All-time";

        if (!string.IsNullOrWhiteSpace(version))
        {
            var ver = version.Trim();
            startSnapshot = await cardSnapshotService.GetSnapshotByNameAsync(hoyolabAccount.GameRoleId, context.User.Id, ver);
            if (startSnapshot == null)
            {
                var earliest = await cardSnapshotService.GetEarliestSnapshotAsync(hoyolabAccount.GameRoleId, context.User.Id);
                var earliestMsg = earliest != null
                    ? $" Your earliest available snapshot is '{earliest.Name}' ({earliest.CreatedAt:yyyy-MM-dd})."
                    : " You do not have any snapshots yet.";

                await context.Interaction.ModifyResponseAsync(message =>
                {
                    message.AddEmbeds(new EmbedProperties()
                        .WithTitle("Data Not Found")
                        .WithDescription($"No snapshot found for version **{ver}**.{earliestMsg}")
                        .WithColor(Color.Orange.ToNetCordColor())
                    );
                });
                return;
            }

            var nextVersion = await gameVersionService.GetNextVersionAsync(ver);
            if (nextVersion != null)
            {
                endSnapshot = await cardSnapshotService.GetSnapshotByNameAsync(hoyolabAccount.GameRoleId, context.User.Id, nextVersion.VersionNumber);
            }

            periodDescription = endSnapshot != null
                ? $"Version {ver} ({ver} to {nextVersion?.VersionNumber})"
                : $"Version {ver} ({ver} to Present)";
        }
        else if (!string.IsNullOrWhiteSpace(from))
        {
            var fromName = from.Trim();
            startSnapshot = await cardSnapshotService.GetSnapshotByNameAsync(hoyolabAccount.GameRoleId, context.User.Id, fromName);
            if (startSnapshot == null)
            {
                var earliest = await cardSnapshotService.GetEarliestSnapshotAsync(hoyolabAccount.GameRoleId, context.User.Id);
                var earliestMsg = earliest != null
                    ? $" Your earliest available snapshot is '{earliest.Name}' ({earliest.CreatedAt:yyyy-MM-dd})."
                    : " You do not have any snapshots yet.";

                await context.Interaction.ModifyResponseAsync(message =>
                {
                    message.AddEmbeds(new EmbedProperties()
                        .WithTitle("Data Not Found")
                        .WithDescription($"No snapshot found for starting point **{fromName}**.{earliestMsg}")
                        .WithColor(Color.Orange.ToNetCordColor())
                    );
                });
                return;
            }

            var toName = to?.Trim();
            if (!string.IsNullOrWhiteSpace(toName) &&
                !toName.Equals("current", StringComparison.OrdinalIgnoreCase) &&
                !toName.Equals("live", StringComparison.OrdinalIgnoreCase) &&
                !toName.Equals("present", StringComparison.OrdinalIgnoreCase))
            {
                endSnapshot = await cardSnapshotService.GetSnapshotByNameAsync(hoyolabAccount.GameRoleId, context.User.Id, toName);
                if (endSnapshot == null)
                {
                    await context.Interaction.ModifyResponseAsync(message =>
                    {
                        message.AddEmbeds(new EmbedProperties()
                            .WithTitle("Data Not Found")
                            .WithDescription($"No snapshot found for end point **{toName}**.")
                            .WithColor(Color.Orange.ToNetCordColor())
                        );
                    });
                    return;
                }

                periodDescription = $"From {startSnapshot.Name} ({startSnapshot.CreatedAt:yyyy-MM-dd}) to {endSnapshot.Name} ({endSnapshot.CreatedAt:yyyy-MM-dd})";
            }
            else
            {
                periodDescription = $"From {startSnapshot.Name} ({startSnapshot.CreatedAt:yyyy-MM-dd}) to Present";
            }
        }

        var (effectiveWinRateCount, effectiveUseCount) = ResolveEffectiveCounts(
            format,
            topWinRateCount,
            topUseCount
        );

        var result = calculator.Calculate(
            allCardsMetadata: data.CardList,
            startSnapshot: startSnapshot?.CardData,
            endSnapshot: endSnapshot?.CardData,
            minUseCount: minUseCount,
            topWinRateCount: effectiveWinRateCount,
            topUseCount: effectiveUseCount
        );

        if (result.TotalGames == 0)
        {
            await context.Interaction.ModifyResponseAsync(message =>
            {
                message.AddEmbeds(new EmbedProperties()
                    .WithTitle($"{data.Stats.Nickname} - Statistics")
                    .WithColor(Color.Purple.ToNetCordColor())
                    .AddFields(
                        new EmbedFieldProperties().WithName("UID").WithValue(uid).WithInline(),
                        new EmbedFieldProperties().WithName("Time Period").WithValue(periodDescription).WithInline(),
                        new EmbedFieldProperties().WithName("Notice").WithValue("No matches were recorded during this period.")
                    )
                );
            });
            return;
        }

        if (format != CardStatsOutputFormat.Embed)
        {
            await using var imageStream = await RenderCardStatsImageAsync(
                serviceProvider,
                cardSnapshotService,
                hoyolabAccount.DiscordUserId,
                uid,
                data,
                result,
                startSnapshot,
                endSnapshot,
                periodDescription,
                format
            );

            const string cardStatsFileName = "card-stats.png";
            const string cardStatsUrl = $"attachment://{cardStatsFileName}";

            await context.Interaction.ModifyResponseAsync(message => message
                .WithFlags(MessageFlags.IsComponentsV2)
                .AddAttachments(new AttachmentProperties(
                    fileName: cardStatsFileName,
                    stream: imageStream
                ))
                .AddComponents([
                    new ComponentContainerProperties()
                        .WithAccentColor(Color.Purple.ToNetCordColor())
                        .AddComponents(
                            new TextDisplayProperties(
                                $"## {data.Stats.Nickname} — Card Statistics"
                            ),
                            new MediaGalleryProperties().AddItems(
                                new MediaGalleryItemProperties(
                                    new ComponentMediaProperties(cardStatsUrl)
                                )
                            )
                        )
                ])
            );

            return;
        }

        var appEmojis = await context.Client.Rest
            .GetApplicationEmojisAsync(context.Client.Id);
        var emojis = appEmojis.ToSafeEmojiDictionary();

        var bestWinRateStringBuilder = new StringBuilder();
        for (var i = 0; i < result.BestWinRateCharacters.Count; i++)
        {
            var x = result.BestWinRateCharacters[i];
            var emojiStr = emojis.TryGetValue(x.Id.ToString(), out var emoji) ? $"{emoji} " : "";
            bestWinRateStringBuilder.AppendLine(
                $"{i + 1}. {emojiStr}{x.Name} - {FormatWinRate(x.WinRate)} ({x.Proficiency}/{x.UseCount})"
            );
        }
        if (result.BestWinRateCharacters.Count == 0)
        {
            bestWinRateStringBuilder.AppendLine("No matching data for current filters.");
        }

        var lowestWinRateStringBuilder = new StringBuilder();
        for (var i = 0; i < result.LowestWinRateCharacters.Count; i++)
        {
            var x = result.LowestWinRateCharacters[i];
            var emojiStr = emojis.TryGetValue(x.Id.ToString(), out var emoji) ? $"{emoji} " : "";
            lowestWinRateStringBuilder.AppendLine(
                $"{i + 1}. {emojiStr}{x.Name} - {FormatWinRate(x.WinRate)} ({x.Proficiency}/{x.UseCount})"
            );
        }
        if (result.LowestWinRateCharacters.Count == 0)
        {
            lowestWinRateStringBuilder.AppendLine("No matching data for current filters.");
        }

        var topUseCountsStringBuilder = new StringBuilder();
        for (var i = 0; i < result.TopUseCharacters.Count; i++)
        {
            var x = result.TopUseCharacters[i];
            var emojiStr = emojis.TryGetValue(x.Id.ToString(), out var emoji) ? $"{emoji} " : "";
            topUseCountsStringBuilder.AppendLine(
                $"{i + 1}. {emojiStr}{x.Name} - {x.UseCount}"
            );
        }
        if (result.TopUseCharacters.Count == 0)
        {
            topUseCountsStringBuilder.AppendLine("No data.");
        }

        var topActionUseCountsStringBuilder = new StringBuilder();
        for (var i = 0; i < result.TopUseActions.Count; i++)
        {
            var card = result.TopUseActions[i];
            topActionUseCountsStringBuilder.AppendLine(
                $"{i + 1}. {card.Name} - {card.UseCount}"
            );
        }
        if (result.TopUseActions.Count == 0)
        {
            topActionUseCountsStringBuilder.AppendLine("No data.");
        }

        await context.Interaction.ModifyResponseAsync(message =>
        {
            message.AddEmbeds(
                new EmbedProperties()
                    .WithColor(Color.Purple.ToNetCordColor())
                    .WithTitle($"{data.Stats.Nickname}")
                    .AddFields(
                        new EmbedFieldProperties()
                            .WithName("UID")
                            .WithValue($"{uid}")
                            .WithInline(),
                        new EmbedFieldProperties()
                            .WithName("Time Period")
                            .WithValue(periodDescription)
                            .WithInline(),
                        new EmbedFieldProperties()
                            .WithName("Total games")
                            .WithValue($"{result.TotalGames}")
                            .WithInline(),
                        new EmbedFieldProperties()
                            .WithName("Total wins")
                            .WithValue($"{result.TotalWins} ({FormatWinRate(result.OverallWinRate)})")
                            .WithInline()
                    ),
                new EmbedProperties()
                    .WithColor(Color.Purple.ToNetCordColor())
                    .AddFields(
                        new EmbedFieldProperties()
                            .WithName("Best win rate")
                            .WithValue(bestWinRateStringBuilder.ToString())
                            .WithInline(),
                        new EmbedFieldProperties()
                            .WithName("Lowest win rate")
                            .WithValue(lowestWinRateStringBuilder.ToString())
                            .WithInline()
                    )
                    .WithFooter(new EmbedFooterProperties()
                        .WithText(
                            "Win rate stats only include cards " +
                            (result.IsPercentThreshold
                                ? $"with use count > {result.MinUseCountThreshold} ({result.MinUseCountInput} total games)."
                                : $"with use count > {result.MinUseCountThreshold}.")
                        )
                    ),
                new EmbedProperties()
                    .WithColor(Color.Purple.ToNetCordColor())
                    .AddFields(
                        new EmbedFieldProperties()
                            .WithName("Top use count characters")
                            .WithValue(topUseCountsStringBuilder.ToString())
                            .WithInline(),
                        new EmbedFieldProperties()
                            .WithName("Top use count actions")
                            .WithValue(topActionUseCountsStringBuilder.ToString())
                            .WithInline()
                    )
            );
        });
    }

    public static string FormatWinRate(float winRate) =>
        winRate.ToString("0.00%", CultureInfo.InvariantCulture);

    internal sealed class CardStatsImageResult(
        bool success,
        string? nickname,
        Stream? imageStream,
        string? errorTitle,
        string? errorMessage
    ) : IAsyncDisposable
    {
        public bool Success { get; } = success;
        public string? Nickname { get; } = nickname;
        public Stream? ImageStream { get; } = imageStream;
        public string? ErrorTitle { get; } = errorTitle;
        public string? ErrorMessage { get; } = errorMessage;

        public async ValueTask DisposeAsync()
        {
            if (ImageStream != null)
            {
                await ImageStream.DisposeAsync();
            }
        }
    }

    internal static async Task<CardStatsImageResult> ExecuteCardStatsImageForAccountAsync(
        HoyolabHttpClientService hoyolab,
        IServiceProvider serviceProvider,
        HoyolabAccount hoyolabAccount,
        string minUseCount = "1%",
        int topWinRateCount = 5,
        int topUseCount = 10,
        CardStatsOutputFormat format = CardStatsOutputFormat.ImageDashboard
    )
    {
        var cardSnapshotService = serviceProvider.GetRequiredService<CardSnapshotService>();
        var calculator = serviceProvider.GetRequiredService<ICardStatsCalculator>();

        var authorize = new HoyolabAuthorize(
            HoyolabUserId: hoyolabAccount.HoyolabUserId,
            Token: hoyolabAccount.Token
        );

        HoyolabHttpClient.Responses.GcgCardList.Data data;
        try
        {
            data = await hoyolab.GetGcgCardListAsync(
                server: hoyolabAccount.Region,
                roleId: hoyolabAccount.GameRoleId,
                authorize: authorize
            );
        }
        catch (Exception e)
        {
            return new CardStatsImageResult(false, null, null, "Error", e.Message);
        }

        var (effectiveWinRateCount, effectiveUseCount) = ResolveEffectiveCounts(
            format,
            topWinRateCount,
            topUseCount
        );

        var result = calculator.Calculate(
            allCardsMetadata: data.CardList,
            startSnapshot: null,
            endSnapshot: null,
            minUseCount: minUseCount,
            topWinRateCount: effectiveWinRateCount,
            topUseCount: effectiveUseCount
        );

        if (result.TotalGames == 0)
        {
            return new CardStatsImageResult(
                false,
                data.Stats.Nickname,
                null,
                $"{data.Stats.Nickname} - Statistics",
                "No matches were recorded for this account."
            );
        }

        var stream = await RenderCardStatsImageAsync(
            serviceProvider,
            cardSnapshotService,
            hoyolabAccount.DiscordUserId,
            hoyolabAccount.GameRoleId,
            data,
            result,
            startSnapshot: null,
            endSnapshot: null,
            periodDescription: "All-time",
            format: format
        );

        return new CardStatsImageResult(true, data.Stats.Nickname, stream, null, null);
    }

    private static async Task<Stream> RenderCardStatsImageAsync(
        IServiceProvider serviceProvider,
        CardSnapshotService cardSnapshotService,
        ulong discordUserId,
        string uid,
        HoyolabHttpClient.Responses.GcgCardList.Data data,
        PeriodicStatsResult result,
        CardSnapshot? startSnapshot,
        CardSnapshot? endSnapshot,
        string periodDescription,
        CardStatsOutputFormat format
    )
    {
        var creatorCollection = serviceProvider.GetRequiredService<CardStatsImageCreatorCollection>();
        var cardRoleService = serviceProvider.GetService<HoyolabCardRoleService>();

        IReadOnlyDictionary<int, string>? characterAvatarUrls = null;
        if (cardRoleService != null)
        {
            try
            {
                var rolesData = await cardRoleService.GetCardRolesAsync();
                var map = new Dictionary<int, string>(rolesData.Roles.Count);
                foreach (var role in rolesData.Roles)
                {
                    if (!string.IsNullOrWhiteSpace(role.Basic.IconSmall))
                    {
                        map[role.Basic.ItemId] = HoyolabSharedUtils.NormalizeIconUrl(role.Basic.IconSmall);
                    }
                }
                characterAvatarUrls = map;
            }
            catch
            {
                // Fall back to cardList metadata URLs if card roles metadata cannot be retrieved
            }
        }

        IReadOnlyList<SnapshotTrendPoint> trendPoints = [];
        var isIntervalTrend = false;
        if (format == CardStatsOutputFormat.ImageCharts)
        {
            var snapshots = await cardSnapshotService.GetSnapshotsInRangeAsync(
                uid,
                discordUserId,
                startSnapshot?.CreatedAt,
                endSnapshot?.CreatedAt
            );

            var (liveTotalGames, liveTotalWins) = ComputeLiveTotals(data.CardList);
            (trendPoints, isIntervalTrend) = BuildSnapshotTrendSeries(
                snapshots,
                startSnapshot,
                endSnapshot,
                liveTotalGames,
                liveTotalWins,
                DateTimeOffset.UtcNow
            );
        }

        var renderData = BuildRenderData(
            nickname: data.Stats.Nickname,
            uid: uid,
            periodDescription: periodDescription,
            result: result,
            cardsMetadata: data.CardList,
            snapshotTrend: trendPoints,
            characterAvatarUrls: characterAvatarUrls,
            isIntervalTrend: isIntervalTrend
        );

        ICardStatsImageCreator creator = format switch
        {
            CardStatsOutputFormat.ImageCharts => creatorCollection.Charts,
            _ => creatorCollection.Dashboard
        };

        return await creator.CreateImageAsync(renderData);
    }

    internal static (int WinRateCount, int UseCount) ResolveEffectiveCounts(
        CardStatsOutputFormat format,
        int topWinRateCount,
        int topUseCount
    )
    {
        if (format == CardStatsOutputFormat.Embed)
        {
            return (topWinRateCount, topUseCount);
        }

        return (
            Math.Clamp(topWinRateCount, 1, MaxImageWinRateCount),
            Math.Clamp(topUseCount, 1, MaxImageUseCount)
        );
    }

    internal static (int TotalGames, int TotalWins) ComputeLiveTotals(
        IReadOnlyCollection<Card> cardsMetadata
    )
    {
        var charCards = cardsMetadata.Where(x => x.CardType == "CardTypeCharacter");
        var totalUse = 0;
        var totalProf = 0;
        foreach (var card in charCards)
        {
            totalUse += card.UseCount;
            totalProf += card.Proficiency;
        }

        return (totalUse / 3, totalProf / 3);
    }

    internal static string SelectCardImageUrl(
        Card card,
        IReadOnlyDictionary<int, string>? characterAvatarUrls = null
    )
    {
        var isCharacter = string.Equals(card.CardType, "CardTypeCharacter", StringComparison.Ordinal);
        if (isCharacter)
        {
            if (characterAvatarUrls != null &&
                characterAvatarUrls.TryGetValue(card.Id, out var avatarUrl) &&
                !string.IsNullOrWhiteSpace(avatarUrl))
            {
                return avatarUrl;
            }

            return FirstNonWhiteSpace(card.LargeIcon, card.Icon, card.Image);
        }

        return FirstNonWhiteSpace(card.Image, card.LargeIcon, card.Icon);
    }

    private static string FirstNonWhiteSpace(string? first, string? second, string? third)
    {
        if (!string.IsNullOrWhiteSpace(first)) return first;
        if (!string.IsNullOrWhiteSpace(second)) return second;
        if (!string.IsNullOrWhiteSpace(third)) return third;
        return string.Empty;
    }

    internal static CardStatsRenderData BuildRenderData(
        string nickname,
        string uid,
        string periodDescription,
        PeriodicStatsResult result,
        IReadOnlyCollection<Card> cardsMetadata,
        IReadOnlyList<SnapshotTrendPoint> snapshotTrend,
        IReadOnlyDictionary<int, string>? characterAvatarUrls = null,
        bool isIntervalTrend = false
    )
    {
        var iconById = new Dictionary<int, string>(cardsMetadata.Count);
        foreach (var card in cardsMetadata)
        {
            iconById[card.Id] = SelectCardImageUrl(card, characterAvatarUrls);
        }

        IReadOnlyList<CardStatRenderItem> MapList(IReadOnlyList<CardDeltaStat> source)
        {
            var mapped = new List<CardStatRenderItem>(source.Count);
            foreach (var item in source)
            {
                iconById.TryGetValue(item.Id, out var iconUrl);
                mapped.Add(new CardStatRenderItem(
                    Id: item.Id,
                    Name: item.Name,
                    CardType: item.CardType,
                    IconUrl: iconUrl ?? string.Empty,
                    UseCount: item.UseCount,
                    Proficiency: item.Proficiency,
                    WinRate: item.WinRate
                ));
            }
            return mapped;
        }

        return new CardStatsRenderData(
            Nickname: nickname,
            Uid: uid,
            PeriodDescription: periodDescription,
            TotalGames: result.TotalGames,
            TotalWins: result.TotalWins,
            OverallWinRate: result.OverallWinRate,
            MinUseCountThreshold: result.MinUseCountThreshold,
            IsPercentThreshold: result.IsPercentThreshold,
            MinUseCountInput: result.MinUseCountInput,
            BestWinRateCharacters: MapList(result.BestWinRateCharacters),
            LowestWinRateCharacters: MapList(result.LowestWinRateCharacters),
            TopUseCharacters: MapList(result.TopUseCharacters),
            TopUseActions: MapList(result.TopUseActions),
            UsedCharacters: MapList(result.UsedCharacters),
            SnapshotTrend: snapshotTrend,
            IsIntervalTrend: isIntervalTrend
        );
    }

    internal static (IReadOnlyList<SnapshotTrendPoint> Points, bool IsInterval) BuildSnapshotTrendSeries(
        IReadOnlyList<CardSnapshotSummaryItem> snapshots,
        CardSnapshot? startSnapshot,
        CardSnapshot? endSnapshot,
        int liveTotalGames,
        int liveTotalWins,
        DateTimeOffset now
    )
    {
        // Build ordered raw timeline points (snapshots in range + live Present if open-ended)
        var rawTimeline = new List<(string Label, DateTimeOffset Timestamp, int TotalGames, int TotalWins)>(snapshots.Count + 1);
        foreach (var snap in snapshots)
        {
            rawTimeline.Add((FormatSnapshotLabel(snap.Name), snap.CreatedAt, snap.TotalGames, snap.TotalWins));
        }

        if (endSnapshot == null && (snapshots.Count == 0 || snapshots[^1].TotalGames != liveTotalGames))
        {
            rawTimeline.Add(("Present", now, liveTotalGames, liveTotalWins));
        }

        // 1) Try interval-by-interval win rates across consecutive points with new matches
        var intervalPoints = new List<SnapshotTrendPoint>(rawTimeline.Count);
        int? prevGames = startSnapshot?.TotalGames;
        int? prevWins = startSnapshot?.TotalWins;

        foreach (var entry in rawTimeline)
        {
            if (prevGames is null || prevWins is null)
            {
                prevGames = entry.TotalGames;
                prevWins = entry.TotalWins;
                continue;
            }

            var intervalGames = entry.TotalGames - prevGames.Value;
            var intervalWins = Math.Max(0, entry.TotalWins - prevWins.Value);
            if (intervalGames <= 0)
                continue;

            intervalPoints.Add(new SnapshotTrendPoint(
                Label: entry.Label,
                Timestamp: entry.Timestamp,
                TotalGames: intervalGames,
                TotalWins: intervalWins,
                WinRate: Math.Clamp((float)intervalWins / intervalGames, 0f, 1f)
            ));

            prevGames = entry.TotalGames;
            prevWins = entry.TotalWins;
        }

        if (intervalPoints.Count >= 2)
        {
            return (intervalPoints, true);
        }

        // 2) Fallback: cumulative deltas from period start when fewer than 2 interval steps exist
        var baseGames = startSnapshot?.TotalGames ?? 0;
        var baseWins = startSnapshot?.TotalWins ?? 0;
        var cumulativePoints = new List<SnapshotTrendPoint>(rawTimeline.Count);

        foreach (var entry in rawTimeline)
        {
            var deltaGames = entry.TotalGames - baseGames;
            var deltaWins = Math.Max(0, entry.TotalWins - baseWins);
            if (deltaGames <= 0)
                continue;

            cumulativePoints.Add(new SnapshotTrendPoint(
                Label: entry.Label,
                Timestamp: entry.Timestamp,
                TotalGames: deltaGames,
                TotalWins: deltaWins,
                WinRate: Math.Clamp((float)deltaWins / deltaGames, 0f, 1f)
            ));
        }

        return (cumulativePoints, false);
    }

    internal static IReadOnlyList<SnapshotTrendPoint> BuildSnapshotTrendPoints(
        IReadOnlyList<CardSnapshotSummaryItem> snapshots,
        CardSnapshot? startSnapshot,
        CardSnapshot? endSnapshot,
        int liveTotalGames,
        int liveTotalWins,
        DateTimeOffset now
    ) => BuildSnapshotTrendSeries(snapshots, startSnapshot, endSnapshot, liveTotalGames, liveTotalWins, now).Points;

    private static string FormatSnapshotLabel(string snapshotName)
    {
        if (snapshotName.StartsWith("daily-", StringComparison.OrdinalIgnoreCase) &&
            snapshotName.Length == 14 &&
            DateTime.TryParseExact(snapshotName[6..], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            return date.ToString("MM-dd", CultureInfo.InvariantCulture);
        }

        return snapshotName;
    }
}
