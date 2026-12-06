using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using GitcgNetCord.MainApp.Commands.Slash;
using GitcgNetCord.MainApp.Configuration;
using GitcgNetCord.MainApp.Entities;
using GitcgNetCord.MainApp.Entities.Repositories;
using GitcgNetCord.MainApp.Infrastructure;
using GitcgNetCord.MainApp.Infrastructure.HoyolabServices;
using GitcgNetCord.MainApp.Modules.Feats;
using HoyolabHttpClient;
using HoyolabHttpClient.Configuration;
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
    public void BuildStatsEmbed_FormatsWinRateDeterministicallyWithoutSpace(string cultureName)
    {
        var originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultureName);
            var account = new HoyolabAccount { GameRoleId = "865311831", Region = "os_asia" };
            var summary = new TrackedMatchStatsSummary(
                TotalGames: 4,
                TotalWins: 3,
                TotalLosses: 1,
                OverallWinRate: 0.75f,
                CharacterStats: [new CharacterTrackedStat(1101, 4, 3, 0.75f)]
            );

            var embed = TcgTrackSlashCommand.BuildStatsEmbed(
                account,
                summary,
                matchTypeFilter: null,
                days: 7,
                roleNames: new Dictionary<int, string> { [1101] = "Ganyu" },
                emojis: new Dictionary<string, string> { ["1101"] = "<:1101:1>" }
            );

            Assert.Equal("Tracked TCG Match Statistics", embed.Title);
            Assert.Contains(embed.Fields!, f => f.Name == "Wins" && f.Value == "3 (75.00%)");
            Assert.Contains(embed.Fields!, f => f.Name == "Top Characters" && f.Value!.Contains("75.00%"));
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    [Fact]
    public void BuildStatsEmbed_ZeroGames_DisplaysEnglishEmptyNotice()
    {
        var account = new HoyolabAccount { GameRoleId = "865311831", Region = "os_asia" };
        var summary = new TrackedMatchStatsSummary(0, 0, 0, 0f, []);

        var embed = TcgTrackSlashCommand.BuildStatsEmbed(account, summary, null, null);

        Assert.Contains(embed.Fields!, f => f.Name == "Notice" && f.Value!.Contains("No tracked matches are included in statistics"));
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
            new MatchTrackingDestination { DestinationId = 111, GuildId = 0, HoyolabAccount = account },
            new MatchTrackingDestination { DestinationId = 222, GuildId = 333, HoyolabAccount = account }
        ]);
        Assert.Contains("Direct Messages", destEmbed.Description);
        Assert.Contains("<#222>", destEmbed.Description);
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
            HoyolabAccountId = account.Id,
            DiscordUserId = 1001,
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
}
