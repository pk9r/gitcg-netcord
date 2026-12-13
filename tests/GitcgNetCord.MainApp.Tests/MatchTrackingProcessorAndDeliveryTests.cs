using System.Net;
using System.Text;
using System.Text.Json;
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
using GitcgSharp.Shared.ImageCreators.MatchTracking.Abstractions;
using HoyolabHttpClient;
using HoyolabHttpClient.Configuration;
using HoyolabHttpClient.Models;
using HoyolabHttpClient.Responses.CardRoles;
using HoyolabHttpClient.Responses.GcgBasicInfo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NetCord.Rest;
using Xunit;
using CardRolesData = HoyolabHttpClient.Responses.CardRoles.Data;
using CardRolesResponse = HoyolabHttpClient.Responses.CardRoles.Response;
using MatchListData = HoyolabHttpClient.Responses.GcgMatchList.Data;
using MatchListResponse = HoyolabHttpClient.Responses.GcgMatchList.Response;

namespace GitcgNetCord.MainApp.Tests;

public class MatchTrackingProcessorAndDeliveryTests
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

    private sealed class StubMatchNotificationSender(Func<ulong, MessageProperties, Task>? onSend = null) : IMatchNotificationSender
    {
        public List<(ulong ChannelId, MessageProperties Message)> SentMessages { get; } = [];

        public Task<Dictionary<string, string>> GetApplicationEmojisMapAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new Dictionary<string, string>
            {
                ["1101"] = "<:1101:1>",
                ["1201"] = "<:1201:2>",
                ["1301"] = "<:1301:3>"
            });

        public async Task SendMessageAsync(ulong channelId, MessageProperties message, CancellationToken cancellationToken = default)
        {
            if (onSend != null)
            {
                await onSend(channelId, message);
            }
            SentMessages.Add((channelId, message));
        }
    }

    private static AppDbContext CreateInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"MatchProcessorDb_{Guid.NewGuid()}")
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

    private static HttpResponseMessage JsonOk<T>(T payload) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
    };

    private static Replay CreateReplay(string matchType, string opposite, int minute, bool isWin = true) => new()
    {
        GameId = "10",
        MatchType = matchType,
        IsWin = isWin,
        MatchTime = new MatchTime { Year = 2026, Month = 12, Day = 6, Hour = 20, Minute = minute, Second = 0 },
        Self = new PlayerInfo { Name = "Player", Linups = ["https://img/1101.png", "https://img/1201.png", "https://img/1301.png"] },
        Opposite = new PlayerInfo { Name = opposite, Linups = ["https://img/1101.png", "https://img/1201.png", "https://img/1301.png"] }
    };

    private static MatchTrackingProcessor CreateProcessor(
        AppDbContext dbContext,
        Func<HttpRequestMessage, HttpResponseMessage> httpHandler,
        IMatchNotificationSender sender
    )
    {
        var handler = new StubHttpMessageHandler(httpHandler);
        var hoyolab = new HoyolabHttpClientService(
            Options.Create(new HoyolabHttpClientOptions()),
            new HttpClient(handler) { BaseAddress = new Uri("https://sg-act-public-api.hoyolab.com") },
            new StubHttpClientFactory(handler)
        );
        var matchListService = new HoyolabGcgMatchListService(hoyolab);
        var roleService = new HoyolabCardRoleService(hoyolab, CreateMemoryHybridCache());
        var options = Options.Create(new MatchTrackingOptions { AccountThrottleMs = 0 });
        var destService = new MatchTrackingDestinationService(dbContext);
        var deliveryService = new MatchNotificationDeliveryService(destService, sender, NullLogger<MatchNotificationDeliveryService>.Instance);
        var dispatcher = new DirectMatchNotificationDispatcher(deliveryService, sender);

        return new MatchTrackingProcessor(
            dbContext,
            matchListService,
            roleService,
            new MatchWindowDetector(),
            new MatchTypeWhitelistFilter(options),
            new TrackedMatchService(dbContext),
            dispatcher,
            options,
            NullLogger<MatchTrackingProcessor>.Instance
        );
    }

    [Fact]
    public async Task ProcessPendingAccounts_DeliversChronologically_AndIsolatesAccountFailures()
    {
        using var dbContext = CreateInMemoryDbContext();
        var acc1 = new HoyolabAccount
        {
            Id = Guid.NewGuid(),
            DiscordUserId = 1001,
            HoyolabUserId = "1",
            Token = "tok1",
            GameRoleId = "800000001",
            Region = "os_asia",
            IsMatchTrackingEnabled = true,
            RecentMatchWindow = ["EXISTING_BASELINE"]
        };
        var acc2 = new HoyolabAccount
        {
            Id = Guid.NewGuid(),
            DiscordUserId = 1002,
            HoyolabUserId = "2",
            Token = "tok2",
            GameRoleId = "800000002",
            Region = "os_asia",
            IsMatchTrackingEnabled = true,
            RecentMatchWindow = []
        };
        dbContext.DiscordUsers.AddRange(new DiscordUser { Id = 1001 }, new DiscordUser { Id = 1002 });
        dbContext.HoyolabAccounts.AddRange(acc1, acc2);
        dbContext.MatchTrackingDestinations.Add(new MatchTrackingDestination
        {
            DestinationId = 9002,
            GuildId = 0,
            DiscordUserId = 1002,
            HoyolabAccountId = acc2.Id,
            IsEnabled = true
        });
        await dbContext.SaveChangesAsync();

        var mOldest = CreateReplay("Duel", "NPC", minute: 10, isWin: false);
        var mNewest = CreateReplay("Matching Mode", "HumanOpp", minute: 20, isWin: true);

        var sender = new StubMatchNotificationSender();
        var processor = CreateProcessor(dbContext, req =>
        {
            var uri = req.RequestUri!.ToString();
            if (uri.Contains("roles", StringComparison.OrdinalIgnoreCase))
            {
                return JsonOk(new CardRolesResponse { Retcode = 0, Message = "OK", Data = new CardRolesData { Roles = [] } });
            }

            if (uri.Contains("role_id=800000001", StringComparison.Ordinal))
            {
                return JsonOk(new MatchListResponse { Retcode = 10001, Message = "Please login", Data = null });
            }

            return JsonOk(new MatchListResponse
            {
                Retcode = 0,
                Message = "OK",
                Data = new MatchListData { RecentMatches = [mNewest, mOldest] }
            });
        }, sender);

        var result = await processor.ProcessPendingAccountsAsync();

        Assert.Equal(1, result.FailedAccounts);
        Assert.Equal(1, result.ProcessedAccounts);
        Assert.Equal(2, result.NewMatchesDetected);
        Assert.Equal(2, result.NotificationsDelivered);

        // Account 1 baseline preserved on failure
        Assert.Equal(["EXISTING_BASELINE"], acc1.RecentMatchWindow);

        // Delivered chronologically: Duel (oldest) first, Matching Mode (newest) second
        Assert.Equal(2, sender.SentMessages.Count);
        var firstEmbed = sender.SentMessages[0].Message.Embeds!.First();
        var secondEmbed = sender.SentMessages[1].Message.Embeds!.First();
        Assert.Contains("Duel", firstEmbed.Title);
        Assert.Contains("Excluded from statistics", firstEmbed.Fields!.First(f => f.Name == "Statistics").Value);
        Assert.Null(sender.SentMessages[0].Message.Components);

        Assert.Contains("Matching Mode", secondEmbed.Title);
        Assert.Contains("Included in tracked statistics", secondEmbed.Fields!.First(f => f.Name == "Statistics").Value);
        Assert.Null(sender.SentMessages[1].Message.Components);
        Assert.All(secondEmbed.Fields!, f => Assert.False(string.IsNullOrWhiteSpace(f.Value)));
    }

    private sealed class StubMatchCardImageCreator(bool shouldThrow = false) : IMatchCardImageCreator
    {
        public MatchCardRenderData? LastData { get; private set; }

        public Task<Stream> CreateImageAsync(MatchCardRenderData data, CancellationToken cancellationToken = default)
        {
            LastData = data;
            if (shouldThrow)
                throw new InvalidOperationException("Simulated render failure");

            return Task.FromResult<Stream>(new MemoryStream([137, 80, 78, 71, 13, 10, 26, 10]));
        }
    }

    [Fact]
    public async Task DeliverMatchNotificationAsync_AttachesMatchCardAndContext_AndRestrictsToggleToTeammate()
    {
        using var dbContext = CreateInMemoryDbContext();
        var account = new HoyolabAccount
        {
            Id = Guid.NewGuid(),
            DiscordUserId = 1001,
            HoyolabUserId = "1",
            Token = "tok",
            GameRoleId = "800000001",
            Region = "os_asia",
            IsMatchTrackingEnabled = true
        };
        dbContext.DiscordUsers.Add(new DiscordUser { Id = 1001 });
        dbContext.HoyolabAccounts.Add(account);
        dbContext.MatchTrackingDestinations.AddRange(
            new MatchTrackingDestination
            {
                DestinationId = 9001,
                GuildId = 0,
                DiscordUserId = 1001,
                HoyolabAccountId = account.Id,
                IsEnabled = true
            },
            new MatchTrackingDestination
            {
                DestinationId = 9002,
                GuildId = 7777,
                DiscordUserId = 1001,
                HoyolabAccountId = account.Id,
                DestinationType = MatchTrackingDestinationType.Channel,
                IsEnabled = true
            }
        );

        var teammateMatch = new TrackedMatch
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
            IsStatsIncluded = true,
            CreatedAt = DateTimeOffset.UtcNow
        };
        dbContext.TrackedMatches.Add(teammateMatch);
        await dbContext.SaveChangesAsync();

        var sender = new StubMatchNotificationSender();
        var cardCreator = new StubMatchCardImageCreator();
        var whitelistFilter = new MatchTypeWhitelistFilter(Options.Create(new MatchTrackingOptions()));
        var trackedMatchService = new TrackedMatchService(dbContext, whitelistFilter: whitelistFilter);
        var delivery = new MatchNotificationDeliveryService(
            new MatchTrackingDestinationService(dbContext),
            sender,
            NullLogger<MatchNotificationDeliveryService>.Instance,
            trackedMatchService,
            whitelistFilter,
            cardCreator
        );

        var delivered = await delivery.DeliverMatchNotificationAsync(
            account,
            teammateMatch,
            roleMetadata: new Dictionary<int, MatchCardRoleMetadata>
            {
                [1101] = new("Ganyu", "https://img/1101.png")
            }
        );

        Assert.Equal(2, delivered);
        Assert.NotNull(cardCreator.LastData);
        Assert.Equal("Ganyu", cardCreator.LastData!.SelfLineup[0].Name);

        foreach (var (_, msg) in sender.SentMessages)
        {
            Assert.NotNull(msg.Attachments);
            var attachment = Assert.Single(msg.Attachments!);
            Assert.Equal(MatchNotificationDeliveryService.MatchCardFileName, attachment.FileName);

            var embed = Assert.Single(msg.Embeds!);
            Assert.Equal($"attachment://{MatchNotificationDeliveryService.MatchCardFileName}", embed.Image?.Url);
            Assert.Equal("W1", embed.Fields!.First(f => f.Name == "Current Streak").Value);
            Assert.Equal("1W - 0L", embed.Fields!.First(f => f.Name == "Today's W-L").Value);
            Assert.NotNull(msg.Components);
            Assert.Single(msg.Components!);
        }
    }

    [Fact]
    public async Task DeliverMatchNotificationAsync_WhenImageRenderFails_FallsBackToStructuredTextEmbed()
    {
        using var dbContext = CreateInMemoryDbContext();
        var account = new HoyolabAccount
        {
            Id = Guid.NewGuid(),
            DiscordUserId = 1001,
            HoyolabUserId = "1",
            Token = "tok",
            GameRoleId = "800000001",
            Region = "os_asia",
            IsMatchTrackingEnabled = true
        };
        dbContext.DiscordUsers.Add(new DiscordUser { Id = 1001 });
        dbContext.HoyolabAccounts.Add(account);
        dbContext.MatchTrackingDestinations.Add(new MatchTrackingDestination
        {
            DestinationId = 9001,
            GuildId = 0,
            DiscordUserId = 1001,
            HoyolabAccountId = account.Id,
            IsEnabled = true
        });
        var arenaMatch = new TrackedMatch
        {
            Id = Guid.NewGuid(),
            GameUid = account.GameRoleId,
            Region = account.Region,
            GameId = "10",
            MatchType = "Arena of Champions",
            MatchTimeUtc = DateTimeOffset.UtcNow,
            IsWin = false,
            SelfName = "Me",
            OppositeName = "Opp",
            SelfLineupCardIds = [1101, 1201, 1301],
            OppositeLineupCardIds = [1101, 1201, 1301],
            IsWhitelistedMode = true,
            IsStatsIncluded = true,
            CreatedAt = DateTimeOffset.UtcNow
        };
        dbContext.TrackedMatches.Add(arenaMatch);
        await dbContext.SaveChangesAsync();

        var sender = new StubMatchNotificationSender();
        var whitelistFilter = new MatchTypeWhitelistFilter(Options.Create(new MatchTrackingOptions()));
        var trackedMatchService = new TrackedMatchService(dbContext, whitelistFilter: whitelistFilter);
        var delivery = new MatchNotificationDeliveryService(
            new MatchTrackingDestinationService(dbContext),
            sender,
            NullLogger<MatchNotificationDeliveryService>.Instance,
            trackedMatchService,
            whitelistFilter,
            new StubMatchCardImageCreator(shouldThrow: true)
        );

        var delivered = await delivery.DeliverMatchNotificationAsync(account, arenaMatch);

        Assert.Equal(1, delivered);
        var msg = Assert.Single(sender.SentMessages).Message;
        Assert.Null(msg.Attachments);
        Assert.Null(msg.Components);
        var embed = Assert.Single(msg.Embeds!);
        Assert.Null(embed.Image);
        Assert.Contains("Defeat", embed.Fields!.First(f => f.Name == "Result").Value);
        Assert.Equal("L1", embed.Fields!.First(f => f.Name == "Current Streak").Value);
        Assert.All(embed.Fields!, f => Assert.False(string.IsNullOrWhiteSpace(f.Value)));
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task DeliverMatchNotificationAsync_ForbiddenOrNotFound_DisablesDestination(HttpStatusCode statusCode)
    {
        using var dbContext = CreateInMemoryDbContext();
        var account = new HoyolabAccount
        {
            Id = Guid.NewGuid(),
            DiscordUserId = 1001,
            HoyolabUserId = "1",
            Token = "tok",
            GameRoleId = "800000001",
            Region = "os_asia",
            IsMatchTrackingEnabled = true
        };
        var dest = new MatchTrackingDestination
        {
            DestinationId = 5555,
            GuildId = 0,
            DiscordUserId = 1001,
            HoyolabAccountId = account.Id,
            IsEnabled = true
        };
        var match = new TrackedMatch
        {
            Id = Guid.NewGuid(),
            GameUid = account.GameRoleId,
            Region = account.Region,
            GameId = "10",
            MatchType = "Arena of Champions",
            MatchTimeUtc = DateTimeOffset.UtcNow,
            IsWin = true,
            SelfName = "Me",
            OppositeName = "Opp",
            SelfLineupCardIds = [1101, 1201, 1301],
            OppositeLineupCardIds = [1101, 1201, 1301],
            IsWhitelistedMode = true,
            IsStatsIncluded = true
        };
        dbContext.DiscordUsers.Add(new DiscordUser { Id = 1001 });
        dbContext.HoyolabAccounts.Add(account);
        dbContext.MatchTrackingDestinations.Add(dest);
        dbContext.TrackedMatches.Add(match);
        await dbContext.SaveChangesAsync();

        var destService = new MatchTrackingDestinationService(dbContext);
        var sender = new StubMatchNotificationSender((_, _) =>
            throw new RestException(statusCode, statusCode.ToString()));
        var delivery = new MatchNotificationDeliveryService(destService, sender, NullLogger<MatchNotificationDeliveryService>.Instance);

        var delivered = await delivery.DeliverMatchNotificationAsync(account, match);

        Assert.Equal(0, delivered);
        var updatedDest = await dbContext.MatchTrackingDestinations.FirstAsync(x => x.Id == dest.Id);
        Assert.False(updatedDest.IsEnabled);
    }

    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<string> Warnings { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => logLevel == LogLevel.Warning;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        )
        {
            if (logLevel == LogLevel.Warning)
                Warnings.Add(formatter(state, exception));
        }
    }

    [Fact]
    public async Task DeliverMatchNotificationAsync_InaccessibleChannelDestination_LogsChannelTypeAndDisables()
    {
        using var dbContext = CreateInMemoryDbContext();
        var account = new HoyolabAccount
        {
            Id = Guid.NewGuid(),
            DiscordUserId = 1001,
            HoyolabUserId = "1",
            Token = "tok",
            GameRoleId = "800000001",
            Region = "os_asia",
            IsMatchTrackingEnabled = true
        };
        var channelDest = new MatchTrackingDestination
        {
            DestinationId = 6666,
            GuildId = 7777,
            DiscordUserId = 1001,
            HoyolabAccountId = account.Id,
            DestinationType = MatchTrackingDestinationType.Channel,
            IsEnabled = true
        };
        var threadDest = new MatchTrackingDestination
        {
            DestinationId = 6667,
            GuildId = 7777,
            DiscordUserId = 1001,
            HoyolabAccountId = account.Id,
            DestinationType = MatchTrackingDestinationType.Thread,
            IsEnabled = true
        };
        var match = new TrackedMatch
        {
            Id = Guid.NewGuid(),
            GameUid = account.GameRoleId,
            Region = account.Region,
            GameId = "10",
            MatchType = "Arena of Champions",
            MatchTimeUtc = DateTimeOffset.UtcNow,
            IsWin = true,
            SelfName = "Me",
            OppositeName = "Opp",
            SelfLineupCardIds = [1101, 1201, 1301],
            OppositeLineupCardIds = [1101, 1201, 1301],
            IsWhitelistedMode = true,
            IsStatsIncluded = true
        };
        dbContext.DiscordUsers.Add(new DiscordUser { Id = 1001 });
        dbContext.HoyolabAccounts.Add(account);
        dbContext.MatchTrackingDestinations.AddRange(channelDest, threadDest);
        dbContext.TrackedMatches.Add(match);
        await dbContext.SaveChangesAsync();

        Assert.Equal("DM", MatchNotificationDeliveryService.GetDestinationLogType(
            new MatchTrackingDestination { GuildId = 0, DestinationType = MatchTrackingDestinationType.DirectMessage }));
        Assert.Equal("channel", MatchNotificationDeliveryService.GetDestinationLogType(channelDest));
        Assert.Equal("thread", MatchNotificationDeliveryService.GetDestinationLogType(threadDest));

        var destService = new MatchTrackingDestinationService(dbContext);
        var sender = new StubMatchNotificationSender((id, _) =>
            id == channelDest.DestinationId
                ? throw new RestException(HttpStatusCode.Forbidden, "Forbidden")
                : Task.CompletedTask);
        var logger = new RecordingLogger<MatchNotificationDeliveryService>();
        var delivery = new MatchNotificationDeliveryService(destService, sender, logger);

        var delivered = await delivery.DeliverMatchNotificationAsync(account, match);

        Assert.Equal(1, delivered);
        Assert.Single(sender.SentMessages);
        Assert.Equal(threadDest.DestinationId, sender.SentMessages[0].ChannelId);
        Assert.Contains(logger.Warnings, w => w.Contains("Match tracking channel 6666 is inaccessible"));
        Assert.False((await dbContext.MatchTrackingDestinations.FirstAsync(x => x.Id == channelDest.Id)).IsEnabled);
        Assert.True((await dbContext.MatchTrackingDestinations.FirstAsync(x => x.Id == threadDest.Id)).IsEnabled);
    }

    [Fact]
    public async Task ProcessPendingAccounts_SharedGameUidAcrossUsers_DeduplicatesStorageWhileDeliveringToBoth_AndPreservesConsecutiveIdenticalMatches()
    {
        using var dbContext = CreateInMemoryDbContext();
        var acc1 = new HoyolabAccount
        {
            Id = Guid.NewGuid(),
            DiscordUserId = 1001,
            HoyolabUserId = "1",
            Token = "tok1",
            GameRoleId = "800000001",
            Region = "os_asia",
            IsMatchTrackingEnabled = true,
            RecentMatchWindow = []
        };
        var acc2 = new HoyolabAccount
        {
            Id = Guid.NewGuid(),
            DiscordUserId = 1002,
            HoyolabUserId = "2",
            Token = "tok2",
            GameRoleId = "800000001",
            Region = "os_asia",
            IsMatchTrackingEnabled = true,
            RecentMatchWindow = []
        };
        dbContext.DiscordUsers.AddRange(new DiscordUser { Id = 1001 }, new DiscordUser { Id = 1002 });
        dbContext.HoyolabAccounts.AddRange(acc1, acc2);
        dbContext.MatchTrackingDestinations.AddRange(
            new MatchTrackingDestination
            {
                DestinationId = 9001,
                GuildId = 0,
                DiscordUserId = 1001,
                HoyolabAccountId = acc1.Id,
                IsEnabled = true
            },
            new MatchTrackingDestination
            {
                DestinationId = 9002,
                GuildId = 0,
                DiscordUserId = 1002,
                HoyolabAccountId = acc2.Id,
                IsEnabled = true
            }
        );
        await dbContext.SaveChangesAsync();

        var matchA = CreateReplay("Matching Mode", "SameOpp", minute: 10, isWin: true);
        var matchBIdenticalInSameMinute = CreateReplay("Matching Mode", "SameOpp", minute: 10, isWin: true);

        var sender = new StubMatchNotificationSender();
        var processor = CreateProcessor(dbContext, req =>
        {
            var uri = req.RequestUri!.ToString();
            if (uri.Contains("roles", StringComparison.OrdinalIgnoreCase))
            {
                return JsonOk(new CardRolesResponse { Retcode = 0, Message = "OK", Data = new CardRolesData { Roles = [] } });
            }

            return JsonOk(new MatchListResponse
            {
                Retcode = 0,
                Message = "OK",
                Data = new MatchListData { RecentMatches = [matchBIdenticalInSameMinute, matchA] }
            });
        }, sender);

        var result = await processor.ProcessPendingAccountsAsync();

        Assert.Equal(2, result.ProcessedAccounts);
        Assert.Equal(4, result.NotificationsDelivered);

        var storedMatches = await dbContext.TrackedMatches.OrderBy(x => x.CreatedAt).ToListAsync();
        Assert.Equal(2, storedMatches.Count);
        Assert.All(storedMatches, m =>
        {
            Assert.Equal("800000001", m.GameUid);
            Assert.Equal("os_asia", m.Region);
        });
        Assert.Contains(sender.SentMessages, m => m.ChannelId == 9001);
        Assert.Contains(sender.SentMessages, m => m.ChannelId == 9002);
    }
}
