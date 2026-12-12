using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using GitcgNetCord.MainApp.Commands.Autocompletes;
using GitcgNetCord.MainApp.Commands.Interactions;
using GitcgNetCord.MainApp.Commands.Slash;
using GitcgSharp.Shared.ImageCreators.MatchTracking.Abstractions;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using GitcgNetCord.Core.Configuration;
using GitcgNetCord.MainApp.Configuration;
using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.Core.Enums;
using GitcgNetCord.MainApp.Entities.Repositories;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.MainApp.Infrastructure;
using GitcgNetCord.Core.Infrastructure.HoyolabServices;
using GitcgNetCord.MainApp.Infrastructure.HoyolabServices;
using GitcgNetCord.MainApp.Modules.Feats;
using HoyolabHttpClient;
using HoyolabHttpClient.Configuration;
using CardRole = HoyolabHttpClient.Models.Role;
using CardBasic = HoyolabHttpClient.Models.Basic;
using HoyolabHttpClient.Responses.CardRoles;
using HoyolabHttpClient.Responses.GcgBasicInfo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NetCord;
using NetCord.Hosting.Services.ApplicationCommands;
using NetCord.Hosting.Services.ComponentInteractions;
using NetCord.JsonModels;
using NetCord.Rest;
using NetCord.Services.ApplicationCommands;
using NetCord.Services.ComponentInteractions;
using Xunit;
using CardRolesData = HoyolabHttpClient.Responses.CardRoles.Data;
using CardRolesResponse = HoyolabHttpClient.Responses.CardRoles.Response;
using MatchListData = HoyolabHttpClient.Responses.GcgMatchList.Data;
using MatchListResponse = HoyolabHttpClient.Responses.GcgMatchList.Response;

namespace GitcgNetCord.MainApp.Tests;

public class TcgTrackCommandsTests
{
    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(handler(request));
    }

    private sealed class StubHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private sealed class NullNotificationSender : IMatchNotificationSender
    {
        public Task<Dictionary<string, string>> GetApplicationEmojisMapAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new Dictionary<string, string>());

        public Task SendMessageAsync(ulong channelId, MessageProperties message, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private static AppDbContext CreateInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"TcgTrackCmdDb_{Guid.NewGuid()}")
            .Options;
        return new AppDbContext(options);
    }

    private static HybridCache CreateMemoryHybridCache()
    {
        var services = new ServiceCollection();
        services.AddDistributedMemoryCache();
        services.AddHybridCache();
        return services.BuildServiceProvider().GetRequiredService<HybridCache>();
    }

    [Fact]
    public void AddHoyolabGcgModule_RegistersTcgTrackGroupAndToggleInteractionCleanly()
    {
        var builder = Host.CreateDefaultBuilder();
        builder.ConfigureServices(services =>
        {
            services.AddApplicationCommands();
            services.AddComponentInteractions<ButtonInteraction, ButtonInteractionContext>();
        });

        var host = builder.Build();
        host.AddHoyolabGcgModule();

        var commandService = host.Services.GetService<IApplicationCommandService>();
        Assert.NotNull(commandService);
    }

    [Fact]
    public async Task SeedBaselineAndEnableAsync_SeedsExistingMatchesSilentlyWithoutStoringStats()
    {
        using var dbContext = CreateInMemoryDbContext();
        var user = new DiscordUser { Id = 1001 };
        var account = new HoyolabAccount
        {
            Id = Guid.NewGuid(),
            DiscordUserId = 1001,
            HoyolabUserId = "254859363",
            Token = "tok",
            GameRoleId = "865311831",
            Region = "os_asia",
            IsMatchTrackingEnabled = false
        };
        dbContext.DiscordUsers.Add(user);
        dbContext.HoyolabAccounts.Add(account);
        await dbContext.SaveChangesAsync();

        var match1 = new Replay
        {
            GameId = "10",
            MatchType = "Arena of Champions",
            IsWin = true,
            MatchTime = new MatchTime { Year = 2026, Month = 12, Day = 6, Hour = 20, Minute = 10, Second = 0 },
            Self = new PlayerInfo { Name = "Player", Linups = ["u1", "u2", "u3"] },
            Opposite = new PlayerInfo { Name = "Opp1", Linups = ["u4", "u5", "u6"] }
        };
        var match2 = new Replay
        {
            GameId = "10",
            MatchType = "Matching Mode",
            IsWin = false,
            MatchTime = new MatchTime { Year = 2026, Month = 12, Day = 6, Hour = 20, Minute = 20, Second = 0 },
            Self = new PlayerInfo { Name = "Player", Linups = ["u1", "u2", "u3"] },
            Opposite = new PlayerInfo { Name = "Opp2", Linups = ["u4", "u5", "u6"] }
        };

        var handler = new StubHttpMessageHandler(req =>
        {
            var payload = req.RequestUri!.ToString().Contains("roles", StringComparison.OrdinalIgnoreCase)
                ? JsonSerializer.Serialize(new CardRolesResponse { Retcode = 0, Message = "OK", Data = new CardRolesData { Roles = [] } })
                : JsonSerializer.Serialize(new MatchListResponse { Retcode = 0, Message = "OK", Data = new MatchListData { RecentMatches = [match2, match1] } });
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            };
        });

        var hoyolab = new HoyolabHttpClientService(
            Options.Create(new HoyolabHttpClientOptions()),
            new HttpClient(handler) { BaseAddress = new Uri("https://sg-act-public-api.hoyolab.com") },
            new StubHttpClientFactory(handler)
        );
        var options = Options.Create(new MatchTrackingOptions());
        var sender = new NullNotificationSender();
        var processor = new MatchTrackingProcessor(
            dbContext,
            new HoyolabGcgMatchListService(hoyolab),
            new HoyolabCardRoleService(hoyolab, CreateMemoryHybridCache()),
            new MatchWindowDetector(),
            new MatchTypeWhitelistFilter(options),
            new TrackedMatchService(dbContext),
            new MatchNotificationDeliveryService(new MatchTrackingDestinationService(dbContext), sender, NullLogger<MatchNotificationDeliveryService>.Instance),
            sender,
            options,
            NullLogger<MatchTrackingProcessor>.Instance
        );

        var baseline = await processor.SeedBaselineAndEnableAsync(account);

        Assert.True(account.IsMatchTrackingEnabled);
        Assert.Equal(2, baseline.Count);
        Assert.Empty(await dbContext.TrackedMatches.ToListAsync());
    }

    [Fact]
    public async Task ResolveUserAccountAsync_HandlesMissingActiveAndExplicitUid()
    {
        using var dbContext = CreateInMemoryDbContext();
        var discordUserService = new DiscordUserService(dbContext);
        var accountService = new HoyolabAccountService(dbContext, discordUserService);
        var activeService = new ActiveHoyolabAccountService(accountService, dbContext);

        var (missingAcc, missingErr) = await TcgTrackSlashCommand.ResolveUserAccountAsync(activeService, accountService, 1001, null);
        Assert.Null(missingAcc);
        Assert.Contains("/hoyolab list", missingErr);

        await accountService.AddHoyolabAccountAsync(1001, "h1", "t1", "800111222", "os_asia");

        var (wrongUid, wrongErr) = await TcgTrackSlashCommand.ResolveUserAccountAsync(activeService, accountService, 1001, "999999999");
        Assert.Null(wrongUid);
        Assert.Contains("999999999", wrongErr);

        var (resolved, resolvedErr) = await TcgTrackSlashCommand.ResolveUserAccountAsync(activeService, accountService, 1001, "800111222");
        Assert.NotNull(resolved);
        Assert.Null(resolvedErr);
        Assert.Equal("800111222", resolved.GameRoleId);
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("fr-FR")]
    [InlineData("vi-VN")]
    public void BuildStatsEmbeds_FormatsWinRateDeterministicallyWithoutSpaceAcrossFourEmbeds(string cultureName)
    {
        var originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultureName);
            var account = new HoyolabAccount { GameRoleId = "865311831", Region = "os_asia" };
            var charStats = new List<CharacterTrackedStat>
            {
                new(1101, 4, 3, 0.75f),
                new(1201, 4, 3, 0.75f),
                new(1301, 4, 3, 0.75f)
            };
            var lineupStats = new List<LineupTrackedStat>
            {
                new([1101, 1201, 1301], 4, 3, 0.75f)
            };
            var oppCharStats = new List<CharacterTrackedStat>
            {
                new(2101, 4, 3, 0.75f)
            };
            var summary = new TrackedMatchStatsSummary(
                TotalGames: 4,
                TotalWins: 3,
                TotalLosses: 1,
                OverallWinRate: 0.75f,
                CharacterStats: charStats,
                MinGamesThreshold: 3,
                IsPercentThreshold: false,
                MinGamesInput: "3",
                Form: new MatchFormSummary(true, 2, 2, 1, [true, false, true, true]),
                ModeStats: [new ModeTrackedStat("Arena of Champions", 4, 3, 0.75f)],
                SelfLineupStats: lineupStats,
                BestWinRateLineups: lineupStats,
                LowestWinRateLineups: lineupStats,
                BestWinRateCharacters: charStats,
                LowestWinRateCharacters: charStats,
                OpponentCharacterStats: oppCharStats,
                HardestOpponentCharacters: oppCharStats,
                OpponentLineupStats: [new LineupTrackedStat([2101, 2201, 2301], 4, 3, 0.75f)],
                FrequentOpponents: [new OpponentTrackedStat("Rival", 3, 2, 2f / 3f)]
            );

            var embeds = TcgTrackSlashCommand.BuildStatsEmbeds(
                account,
                summary,
                matchTypeFilter: null,
                days: 7,
                characterCardId: 1101,
                roleNames: new Dictionary<int, string>
                {
                    [1101] = "Ganyu",
                    [1201] = "Kamisato Ayaka",
                    [1301] = "Shenhe",
                    [2101] = "Bennett"
                },
                emojis: new Dictionary<string, string>
                {
                    ["1101"] = "<:1101:1>",
                    ["1201"] = "<:1201:2>",
                    ["1301"] = "<:1301:3>",
                    ["2101"] = "<:2101:4>"
                }
            );

            Assert.Equal(4, embeds.Length);
            Assert.Equal("Tracked TCG Match Statistics", embeds[0].Title);
            Assert.Equal("Your Lineups", embeds[1].Title);
            Assert.Equal("Your Characters", embeds[2].Title);
            Assert.Equal("Matchups & Opponents", embeds[3].Title);

            Assert.Contains(embeds[0].Fields!, f => f.Name == "Scope" && f.Value!.Contains("Character: Ganyu"));
            Assert.Contains(embeds[0].Fields!, f => f.Name == "Wins" && f.Value == "3 (75.00%)");
            Assert.Contains(embeds[0].Fields!, f => f.Name == "Current Streak" && f.Value == "W2");
            Assert.Contains(embeds[0].Fields!, f => f.Name == "By Mode" && f.Value!.Contains("Arena of Champions"));
            Assert.Contains(embeds[1].Fields!, f => f.Name == "Most Played Lineups" && f.Value!.Contains("75.00%"));
            Assert.Contains(embeds[2].Fields!, f => f.Name == "Most Used Characters" && f.Value!.Contains("75.00%"));
            Assert.Contains(embeds[3].Fields!, f => f.Name == "Frequent Opponents" && f.Value!.Contains("66.67%"));
            Assert.All(embeds.SelectMany(e => e.Fields!), f => Assert.True(f.Value!.Length <= 1024));
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    [Fact]
    public void BuildStatsEmbeds_ZeroGames_DisplaysSingleEnglishEmptyNoticeEmbed()
    {
        var account = new HoyolabAccount { GameRoleId = "865311831", Region = "os_asia" };
        var summary = new TrackedMatchStatsSummary(0, 0, 0, 0f, []);

        var embeds = TcgTrackSlashCommand.BuildStatsEmbeds(account, summary, null, null);

        var embed = Assert.Single(embeds);
        Assert.Contains(embed.Fields!, f => f.Name == "Notice" && f.Value!.Contains("No tracked matches are included in statistics"));
    }

    [Fact]
    public void BuildBoundedFieldText_EnforcesDiscordFieldLengthLimit()
    {
        var longLines = Enumerable.Range(1, 30)
            .Select(i => $"{i}. <:emoji_{i}:123456789012345678> VeryLongCharacterNameNumber{i} - 10 games (50.00% - 5W/5L)");

        var text = TcgTrackSlashCommand.BuildBoundedFieldText(longLines, "Empty");

        Assert.True(text.Length <= 1024);
        Assert.StartsWith("1. ", text);
    }

    [Fact]
    public void AutocompleteProviders_FilterDeduplicateAndCapAt25Choices()
    {
        var roles = Enumerable.Range(1, 30)
            .Select(i => new CardRole
            {
                Basic = new CardBasic
                {
                    ItemId = 1100 + i,
                    Name = i == 5 ? "Ganyu" : i == 12 ? "Super Ganyu" : $"Character {i:00}"
                }
            })
            .Append(new CardRole { Basic = new CardBasic { ItemId = 1105, Name = "ganyu" } })
            .ToList();

        var allChoices = CharacterAutocompleteProvider.BuildChoices(roles, string.Empty).ToList();
        Assert.Equal(25, allChoices.Count);

        var ganyuChoices = CharacterAutocompleteProvider.BuildChoices(roles, "ganyu").ToList();
        Assert.Equal(2, ganyuChoices.Count);
        Assert.Equal("Ganyu", ganyuChoices[0].Name);
        Assert.Equal("Super Ganyu", ganyuChoices[1].Name);

        var modes = new[] { "Matching Mode", "Arena of Champions", "matching mode" }
            .Concat(Enumerable.Range(1, 30).Select(i => $"Custom Mode {i}"));
        var modeChoices = MatchTypeAutocompleteProvider.BuildChoices(modes, string.Empty).ToList();
        Assert.Equal(25, modeChoices.Count);

        var filteredModes = MatchTypeAutocompleteProvider.BuildChoices(modes, "arena").ToList();
        var singleMode = Assert.Single(filteredModes);
        Assert.Equal("Arena of Champions", singleMode.Name);
    }

    [Fact]
    public void BuildHistoryEmbed_And_BuildDestinationsEmbed_RenderExpectedStatusLabels()
    {
        var account = new HoyolabAccount { GameRoleId = "865311831", Region = "os_asia" };
        var matches = new List<TrackedMatch>
        {
            new()
            {
                MatchType = "Matching Mode",
                IsWin = true,
                OppositeName = "Opp1",
                MatchTimeUtc = new DateTimeOffset(2026, 12, 6, 12, 0, 0, TimeSpan.Zero),
                SelfLineupCardIds = [1101, 1201, 1301],
                IsWhitelistedMode = true,
                IsStatsIncluded = true
            },
            new()
            {
                MatchType = "Teammate Invitation",
                IsWin = false,
                OppositeName = "Friend1",
                MatchTimeUtc = new DateTimeOffset(2026, 12, 6, 11, 30, 0, TimeSpan.Zero),
                SelfLineupCardIds = [1101, 1201, 1301],
                IsWhitelistedMode = true,
                IsStatsIncluded = false
            },
            new()
            {
                MatchType = "Duel",
                IsWin = false,
                OppositeName = "NPC",
                MatchTimeUtc = new DateTimeOffset(2026, 12, 6, 11, 0, 0, TimeSpan.Zero),
                SelfLineupCardIds = [1101, 1201, 1301],
                IsWhitelistedMode = false,
                IsStatsIncluded = false
            }
        };

        var historyEmbed = TcgTrackSlashCommand.BuildHistoryEmbed(account, matches, null, false);
        Assert.Contains("[Included]", historyEmbed.Description);
        Assert.Contains("[Skipped]", historyEmbed.Description);
        Assert.Contains("[Excluded Mode]", historyEmbed.Description);

        var destEmbed = TcgTrackSlashCommand.BuildDestinationsEmbed([
            new MatchTrackingDestination { DestinationId = 111, GuildId = 0, DestinationType = MatchTrackingDestinationType.DirectMessage, HoyolabAccount = account },
            new MatchTrackingDestination { DestinationId = 222, GuildId = 333, DestinationType = MatchTrackingDestinationType.Thread, HoyolabAccount = account },
            new MatchTrackingDestination { DestinationId = 444, GuildId = 333, DestinationType = MatchTrackingDestinationType.Channel, HoyolabAccount = account }
        ]);
        Assert.Contains("Direct Messages", destEmbed.Description);
        Assert.Contains("Server Channels", destEmbed.Description);
        Assert.Contains("Server Threads", destEmbed.Description);
        Assert.Contains("<#222>", destEmbed.Description);
        Assert.Contains("<#444>", destEmbed.Description);
    }

    [Fact]
    public async Task DestinationService_ApprovedChannelAndSubscriberChecks_EnforceRestrictions()
    {
        using var dbContext = CreateInMemoryDbContext();
        var user = new DiscordUser { Id = 1001 };
        var account = new HoyolabAccount { Id = Guid.NewGuid(), DiscordUserId = 1001, GameRoleId = "865311831", Region = "os_asia" };
        dbContext.DiscordUsers.Add(user);
        dbContext.HoyolabAccounts.Add(account);
        dbContext.DiscordDailyReportChannels.Add(new DiscordDailyReportChannel { Id = 4444, GuildId = 7777 });
        await dbContext.SaveChangesAsync();

        var service = new MatchTrackingDestinationService(dbContext);

        Assert.True(await service.IsApprovedParentChannelAsync(4444));
        Assert.False(await service.IsApprovedParentChannelAsync(9999));

        await service.SubscribeThreadAsync(threadId: 5555, guildId: 7777, discordUserId: 1001, hoyolabAccountId: account.Id);
        Assert.True(await service.IsUserSubscriberAsync(5555, 1001));
        Assert.False(await service.IsUserSubscriberAsync(5555, 2002));
    }

    [Fact]
    public async Task ToggleButtonMessage_SwitchesLabelsWhenStatsInclusionToggled()
    {
        using var dbContext = CreateInMemoryDbContext();
        var user = new DiscordUser { Id = 1001 };
        var account = new HoyolabAccount { Id = Guid.NewGuid(), DiscordUserId = 1001, GameRoleId = "865311831", Region = "os_asia" };
        var match = new TrackedMatch
        {
            Id = Guid.NewGuid(),
            GameUid = account.GameRoleId,
            Region = account.Region,
            GameId = "10",
            MatchType = "Teammate Invitation",
            MatchTimeUtc = DateTimeOffset.UtcNow,
            IsWin = true,
            SelfName = "Me",
            OppositeName = "Friend",
            SelfLineupCardIds = [1101, 1201, 1301],
            OppositeLineupCardIds = [1101, 1201, 1301],
            IsWhitelistedMode = true,
            IsStatsIncluded = true
        };
        dbContext.DiscordUsers.Add(user);
        dbContext.HoyolabAccounts.Add(account);
        dbContext.TrackedMatches.Add(match);
        await dbContext.SaveChangesAsync();

        var trackedMatchService = new TrackedMatchService(dbContext);
        var beforeMsg = MatchNotificationDeliveryService.BuildMatchNotificationMessage(match, account.GameRoleId, account.Region);
        var beforeRow = Assert.IsType<ActionRowProperties>(beforeMsg.Components!.First());
        var beforeButton = Assert.IsType<ButtonProperties>(beforeRow.OfType<ButtonProperties>().First());
        Assert.Equal("Exclude from Stats", beforeButton.Label);

        var toggled = await trackedMatchService.ToggleStatsInclusionAsync(match.Id, 1001);
        Assert.True(toggled.Authorized);
        Assert.False(toggled.Match!.IsStatsIncluded);

        var afterMsg = MatchNotificationDeliveryService.BuildMatchNotificationMessage(toggled.Match, account.GameRoleId, account.Region);
        var afterRow = Assert.IsType<ActionRowProperties>(afterMsg.Components!.First());
        var afterButton = Assert.IsType<ButtonProperties>(afterRow.OfType<ButtonProperties>().First());
        Assert.Equal("Restore to Stats", afterButton.Label);
    }

    [Fact]
    public async Task CanManageThreadSubscriptionAsync_AllowsOwnerOrActiveSubscribersAndDeniesOthers()
    {
        using var dbContext = CreateInMemoryDbContext();
        const ulong botId = 9999;
        const ulong ownerUserId = 1001;
        const ulong matchSubscriberUserId = 1002;
        const ulong dailyReportSubscriberUserId = 1003;
        const ulong disabledDailyReportUserId = 1004;
        const ulong unrelatedUserId = 1005;

        const ulong threadId = 5555;
        const ulong guildId = 7777;

        var accountMatch = new HoyolabAccount
        {
            Id = Guid.NewGuid(),
            DiscordUserId = matchSubscriberUserId,
            GameRoleId = "800000002",
            Region = "os_asia"
        };
        var accountDaily = new HoyolabAccount
        {
            Id = Guid.NewGuid(),
            DiscordUserId = dailyReportSubscriberUserId,
            GameRoleId = "800000003",
            Region = "os_asia"
        };
        var accountDisabledDaily = new HoyolabAccount
        {
            Id = Guid.NewGuid(),
            DiscordUserId = disabledDailyReportUserId,
            GameRoleId = "800000004",
            Region = "os_asia"
        };

        dbContext.DiscordUsers.AddRange(
            new DiscordUser { Id = ownerUserId },
            new DiscordUser { Id = matchSubscriberUserId },
            new DiscordUser { Id = dailyReportSubscriberUserId },
            new DiscordUser { Id = disabledDailyReportUserId },
            new DiscordUser { Id = unrelatedUserId }
        );
        dbContext.HoyolabAccounts.AddRange(accountMatch, accountDaily, accountDisabledDaily);

        dbContext.MatchTrackingDestinations.Add(new MatchTrackingDestination
        {
            DestinationId = threadId,
            GuildId = guildId,
            DiscordUserId = matchSubscriberUserId,
            HoyolabAccountId = accountMatch.Id,
            IsEnabled = true
        });
        dbContext.DiscordDailyReportThreads.AddRange(
            new DiscordDailyReportThread
            {
                ThreadId = threadId,
                GuildId = guildId,
                DiscordUserId = dailyReportSubscriberUserId,
                HoyolabAccountId = accountDaily.Id,
                IsEnabled = true
            },
            new DiscordDailyReportThread
            {
                ThreadId = threadId,
                GuildId = guildId,
                DiscordUserId = disabledDailyReportUserId,
                HoyolabAccountId = accountDisabledDaily.Id,
                IsEnabled = false
            }
        );
        await dbContext.SaveChangesAsync();

        var destinationService = new MatchTrackingDestinationService(dbContext);
        var reportService = new DiscordDailyReportService(dbContext);

        // Discord thread owner is allowed
        Assert.True(await TcgTrackSlashCommand.CanManageThreadSubscriptionAsync(
            destinationService, reportService, threadId, ownerUserId, ownerUserId
        ));

        // Active match-tracking subscriber is allowed on bot-owned thread
        Assert.True(await TcgTrackSlashCommand.CanManageThreadSubscriptionAsync(
            destinationService, reportService, threadId, botId, matchSubscriberUserId
        ));

        // Active daily-report subscriber is allowed on bot-owned thread
        Assert.True(await TcgTrackSlashCommand.CanManageThreadSubscriptionAsync(
            destinationService, reportService, threadId, botId, dailyReportSubscriberUserId
        ));

        // Disabled daily-report subscriber with no match-tracking subscription is denied
        Assert.False(await TcgTrackSlashCommand.CanManageThreadSubscriptionAsync(
            destinationService, reportService, threadId, botId, disabledDailyReportUserId
        ));

        // Unrelated user is denied
        Assert.False(await TcgTrackSlashCommand.CanManageThreadSubscriptionAsync(
            destinationService, reportService, threadId, botId, unrelatedUserId
        ));
    }

    [Fact]
    public async Task GuildChannelSubscriptionRouting_EnforcesApprovalCrossGuildAndUserIsolation()
    {
        using var dbContext = CreateInMemoryDbContext();
        const ulong guildId = 7777;
        const ulong otherGuildId = 8888;
        const ulong userAId = 1001;
        const ulong userBId = 1002;
        const ulong approvedChannelId = 4001;
        const ulong unapprovedChannelId = 4002;
        const ulong reportParentId = 4003;
        const ulong approvedThreadId = 4004;

        var accountA = new HoyolabAccount
        {
            Id = Guid.NewGuid(),
            DiscordUserId = userAId,
            GameRoleId = "800000001",
            Region = "os_asia",
            IsMatchTrackingEnabled = true
        };
        var accountB = new HoyolabAccount
        {
            Id = Guid.NewGuid(),
            DiscordUserId = userBId,
            GameRoleId = "800000002",
            Region = "os_asia",
            IsMatchTrackingEnabled = true
        };

        dbContext.DiscordUsers.AddRange(new DiscordUser { Id = userAId }, new DiscordUser { Id = userBId });
        dbContext.HoyolabAccounts.AddRange(accountA, accountB);
        dbContext.DiscordMatchTrackingChannels.Add(new DiscordMatchTrackingChannel { Id = approvedChannelId, GuildId = guildId });
        dbContext.DiscordDailyReportChannels.Add(new DiscordDailyReportChannel { Id = reportParentId, GuildId = guildId });
        await dbContext.SaveChangesAsync();

        var destinationService = new MatchTrackingDestinationService(dbContext);
        var reportService = new DiscordDailyReportService(dbContext);
        var restClient = new RestClient();

        var approvedChannel = new TextGuildChannel(new JsonChannel { Id = approvedChannelId, Type = ChannelType.TextGuildChannel }, guildId, restClient);
        var unapprovedChannel = new TextGuildChannel(new JsonChannel { Id = unapprovedChannelId, Type = ChannelType.TextGuildChannel }, guildId, restClient);
        var foreignChannel = new TextGuildChannel(new JsonChannel { Id = approvedChannelId, Type = ChannelType.TextGuildChannel }, otherGuildId, restClient);
        var forumChannel = new ForumGuildChannel(new JsonChannel { Id = 4099, Type = ChannelType.ForumGuildChannel }, guildId, restClient);
        var ownedThread = new PublicGuildThread(new JsonChannel { Id = approvedThreadId, GuildId = guildId, ParentId = reportParentId, OwnerId = userAId, Type = ChannelType.PublicGuildThread }, restClient);

        // DM explicit channel rejection
        Assert.NotNull(TcgTrackSlashCommand.ValidateExplicitChannelInDmContext(isDmContext: true, approvedChannel));
        Assert.Null(TcgTrackSlashCommand.ValidateExplicitChannelInDmContext(isDmContext: true, null));
        Assert.Null(TcgTrackSlashCommand.ValidateExplicitChannelInDmContext(isDmContext: false, approvedChannel));

        // Cross-guild, unapproved, and forum channels are rejected
        var foreignMsg = await TcgTrackSlashCommand.SubscribeGuildTargetAsync(destinationService, reportService, accountA, userAId, guildId, foreignChannel);
        Assert.Contains("does not belong to this server", foreignMsg);

        var unapprovedMsg = await TcgTrackSlashCommand.SubscribeGuildTargetAsync(destinationService, reportService, accountA, userAId, guildId, unapprovedChannel);
        Assert.Contains("/server match-channel add", unapprovedMsg);

        var forumMsg = await TcgTrackSlashCommand.SubscribeGuildTargetAsync(destinationService, reportService, accountA, userAId, guildId, forumChannel);
        Assert.Contains("approved match-tracking channel", forumMsg);

        // Both User A and User B can subscribe directly to the approved guild channel
        var subAMsg = await TcgTrackSlashCommand.SubscribeGuildTargetAsync(destinationService, reportService, accountA, userAId, guildId, approvedChannel);
        var subBMsg = await TcgTrackSlashCommand.SubscribeGuildTargetAsync(destinationService, reportService, accountB, userBId, guildId, approvedChannel);
        Assert.Contains($"<#{approvedChannelId}>", subAMsg);
        Assert.Contains($"<#{approvedChannelId}>", subBMsg);

        var activeA = await destinationService.GetActiveDestinationsForAccountAsync(accountA.Id);
        var activeB = await destinationService.GetActiveDestinationsForAccountAsync(accountB.Id);
        Assert.Single(activeA);
        Assert.Equal(MatchTrackingDestinationType.Channel, activeA[0].DestinationType);
        Assert.Single(activeB);
        Assert.Equal(MatchTrackingDestinationType.Channel, activeB[0].DestinationType);

        // User A unsubscribing removes only User A's subscription in the shared channel
        var unsubAMsg = await TcgTrackSlashCommand.UnsubscribeGuildTargetAsync(destinationService, reportService, accountA, userAId, guildId, approvedChannel);
        Assert.Contains("Successfully unsubscribed", unsubAMsg);
        Assert.Empty(await destinationService.GetActiveDestinationsForAccountAsync(accountA.Id));
        Assert.Single(await destinationService.GetActiveDestinationsForAccountAsync(accountB.Id));

        // Thread routing still works and rejects non-owners
        var deniedThreadMsg = await TcgTrackSlashCommand.SubscribeGuildTargetAsync(destinationService, reportService, accountB, userBId, guildId, ownedThread);
        Assert.Contains("Only the owner or an existing subscriber", deniedThreadMsg);

        var okThreadMsg = await TcgTrackSlashCommand.SubscribeGuildTargetAsync(destinationService, reportService, accountA, userAId, guildId, ownedThread);
        Assert.Contains($"<#{approvedThreadId}>", okThreadMsg);
        var activeThreadA = await destinationService.GetActiveDestinationsForAccountAsync(accountA.Id);
        Assert.Single(activeThreadA);
        Assert.Equal(MatchTrackingDestinationType.Thread, activeThreadA[0].DestinationType);
    }

    private sealed class StubOverviewImageCreator(bool shouldThrow = false) : IMatchStatsOverviewImageCreator
    {
        public MatchStatsOverviewRenderData? LastData { get; private set; }

        public Task<Stream> CreateImageAsync(MatchStatsOverviewRenderData data, CancellationToken cancellationToken = default)
        {
            LastData = data;
            if (shouldThrow)
                throw new InvalidOperationException("Simulated overview render error");

            return Task.FromResult<Stream>(new MemoryStream([137, 80, 78, 71, 13, 10, 26, 10]));
        }
    }

    [Fact]
    public async Task ToggleComponentCore_EnforcesTeammateRuleAndRefreshesStreakAndTodayContext()
    {
        using var dbContext = CreateInMemoryDbContext();
        dbContext.DiscordUsers.Add(new DiscordUser { Id = 1001 });
        dbContext.HoyolabAccounts.Add(new HoyolabAccount
        {
            Id = Guid.NewGuid(),
            DiscordUserId = 1001,
            GameRoleId = "865311831",
            Region = "os_asia"
        });

        var teammateMatch = new TrackedMatch
        {
            Id = Guid.NewGuid(),
            GameUid = "865311831",
            Region = "os_asia",
            GameId = "10",
            MatchType = "Teammate Invitation",
            MatchTimeUtc = DateTimeOffset.UtcNow,
            IsWin = true,
            SelfName = "Me",
            OppositeName = "Friend",
            SelfLineupCardIds = [1101, 1201, 1301],
            OppositeLineupCardIds = [1101, 1201, 1301],
            IsWhitelistedMode = true,
            IsStatsIncluded = true,
            CreatedAt = DateTimeOffset.UtcNow
        };
        var randomMatch = new TrackedMatch
        {
            Id = Guid.NewGuid(),
            GameUid = "865311831",
            Region = "os_asia",
            GameId = "10",
            MatchType = "Matching Mode",
            MatchTimeUtc = DateTimeOffset.UtcNow.AddMinutes(-5),
            IsWin = true,
            SelfName = "Me",
            OppositeName = "Opp",
            IsWhitelistedMode = true,
            IsStatsIncluded = true,
            CreatedAt = DateTimeOffset.UtcNow.AddMinutes(-5)
        };
        dbContext.TrackedMatches.AddRange(randomMatch, teammateMatch);
        await dbContext.SaveChangesAsync();

        var whitelistFilter = new MatchTypeWhitelistFilter(Options.Create(new MatchTrackingOptions()));
        var trackedMatchService = new TrackedMatchService(dbContext, whitelistFilter: whitelistFilter);
        var sender = new NullNotificationSender();

        var unauthorized = await TcgTrackToggleComponentInteraction.ExecuteToggleCoreAsync(
            trackedMatchService, sender, whitelistFilter, teammateMatch.Id, requestingDiscordUserId: 9999, hasCardImage: true
        );
        Assert.False(unauthorized.Success);
        Assert.Contains("Only the owner", unauthorized.ErrorMessage);

        var nonToggleable = await TcgTrackToggleComponentInteraction.ExecuteToggleCoreAsync(
            trackedMatchService, sender, whitelistFilter, randomMatch.Id, requestingDiscordUserId: 1001, hasCardImage: true
        );
        Assert.False(nonToggleable.Success);
        Assert.Contains("teammate invitation", nonToggleable.ErrorMessage, StringComparison.OrdinalIgnoreCase);

        var excluded = await TcgTrackToggleComponentInteraction.ExecuteToggleCoreAsync(
            trackedMatchService, sender, whitelistFilter, teammateMatch.Id, requestingDiscordUserId: 1001, hasCardImage: true
        );
        Assert.True(excluded.Success);
        var excludedEmbed = Assert.Single(excluded.UpdatedMessage!.Embeds!);
        Assert.Equal($"attachment://{MatchNotificationDeliveryService.MatchCardFileName}", excludedEmbed.Image?.Url);
        Assert.Equal("W1", excludedEmbed.Fields!.First(f => f.Name == "Current Streak").Value);
        Assert.Equal("1W - 0L", excludedEmbed.Fields!.First(f => f.Name == "Today's W-L").Value);
        var restoreBtn = Assert.IsType<ButtonProperties>(Assert.IsType<ActionRowProperties>(excluded.UpdatedMessage.Components!.First()).First());
        Assert.Equal("Restore to Stats", restoreBtn.Label);
    }

    [Fact]
    public async Task BuildInteractiveStatsView_RendersOverviewImageAndTabs_WithFallbackAndLineupNames()
    {
        var account = new HoyolabAccount { GameRoleId = "865311831", Region = "os_asia" };
        var charStats = new List<CharacterTrackedStat>
        {
            new(1101, 4, 3, 0.75f),
            new(1201, 4, 3, 0.75f),
            new(1301, 4, 3, 0.75f)
        };
        var lineupStats = new List<LineupTrackedStat>
        {
            new([1101, 1201, 1301], 4, 3, 0.75f)
        };
        var summary = new TrackedMatchStatsSummary(
            TotalGames: 4,
            TotalWins: 3,
            TotalLosses: 1,
            OverallWinRate: 0.75f,
            CharacterStats: charStats,
            MinGamesThreshold: 3,
            IsPercentThreshold: false,
            MinGamesInput: "3",
            Form: new MatchFormSummary(true, 2, 2, 1, [true, false, true, true]),
            ModeStats: [new ModeTrackedStat("Arena of Champions", 4, 3, 0.75f)],
            SelfLineupStats: lineupStats,
            BestWinRateLineups: lineupStats,
            LowestWinRateLineups: lineupStats,
            BestWinRateCharacters: charStats,
            LowestWinRateCharacters: charStats,
            OpponentCharacterStats: [new(2101, 4, 3, 0.75f)],
            HardestOpponentCharacters: [new(2101, 4, 3, 0.75f)],
            OpponentLineupStats: [new([2101, 2201, 2301], 4, 3, 0.75f)],
            FrequentOpponents: [new("Rival", 3, 2, 2f / 3f)]
        );
        var roleMetadata = new Dictionary<int, MatchCardRoleMetadata>
        {
            [1101] = new("Ganyu", "https://img/1101.png"),
            [1201] = new("Kamisato Ayaka", "https://img/1201.png"),
            [1301] = new("Shenhe", "https://img/1301.png"),
            [2101] = new("Bennett", "https://img/2101.png")
        };
        var emojis = new Dictionary<string, string>
        {
            ["1101"] = "<:1101:1>",
            ["1201"] = "<:1201:2>",
            ["1301"] = "<:1301:3>",
            ["2101"] = "<:2101:4>"
        };
        var sessionId = Guid.NewGuid();

        var overviewCreator = new StubOverviewImageCreator();
        var overviewView = await TcgTrackSlashCommand.BuildInteractiveStatsViewAsync(
            account, summary, sessionId, TcgTrackStatsTab.Overview, null, null, null, roleMetadata, emojis, overviewCreator
        );
        Assert.NotNull(overviewView.OverviewImageBytes);
        Assert.Equal($"attachment://{TcgTrackSlashCommand.StatsOverviewFileName}", overviewView.Embed.Image?.Url);
        Assert.Equal(2, overviewView.Components.Length);
        var tabButtons = overviewView.Components[0].OfType<ButtonProperties>().ToList();
        Assert.Equal(4, tabButtons.Count);
        Assert.Equal(ButtonStyle.Primary, tabButtons[0].Style);
        var rangeButtons = overviewView.Components[1].OfType<ButtonProperties>().ToList();
        Assert.Equal(ButtonStyle.Primary, rangeButtons[2].Style); // "All" active

        var fallbackView = await TcgTrackSlashCommand.BuildInteractiveStatsViewAsync(
            account, summary, sessionId, TcgTrackStatsTab.Overview, null, 7, null, roleMetadata, emojis, new StubOverviewImageCreator(shouldThrow: true)
        );
        Assert.Null(fallbackView.OverviewImageBytes);
        Assert.Null(fallbackView.Embed.Image);
        Assert.Contains(fallbackView.Embed.Fields!, f => f.Name == "Games" && f.Value == "4");

        var lineupsView = await TcgTrackSlashCommand.BuildInteractiveStatsViewAsync(
            account, summary, sessionId, TcgTrackStatsTab.Lineups, null, 7, null, roleMetadata, emojis, overviewCreator
        );
        Assert.Null(lineupsView.OverviewImageBytes);
        Assert.Equal("Your Lineups", lineupsView.Embed.Title);
        Assert.Contains("Ganyu / Kamisato Ayaka / Shenhe", lineupsView.Embed.Fields!.First(f => f.Name == "Best Win Rate").Value);
        Assert.Contains("Ganyu / Kamisato Ayaka / Shenhe", lineupsView.Embed.Fields!.First(f => f.Name == "Lowest Win Rate").Value);
        Assert.Equal(ButtonStyle.Primary, lineupsView.Components[0].OfType<ButtonProperties>().ToList()[1].Style);
        Assert.Equal(ButtonStyle.Primary, lineupsView.Components[1].OfType<ButtonProperties>().ToList()[0].Style); // "7d" active

        IDistributedCache cache = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
        var state = new TcgTrackStatsSessionState(1001, account.GameRoleId, account.Region, null, 7, null, "3");
        await TcgTrackStatsComponentInteraction.SaveSessionAsync(cache, sessionId, state);
        var loaded = await TcgTrackStatsComponentInteraction.LoadSessionAsync(cache, sessionId);
        Assert.Equal(state, loaded);
    }
}
