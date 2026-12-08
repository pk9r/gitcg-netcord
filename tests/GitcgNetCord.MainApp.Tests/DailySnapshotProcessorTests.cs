using System.Net;
using System.Text;
using System.Text.Json;
using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.Core.Models;
using GitcgNetCord.MainApp.Entities.Repositories;
using GitcgNetCord.MainApp.Infrastructure;
using GitcgNetCord.MainApp.Models;
using HoyolabHttpClient;
using HoyolabHttpClient.Configuration;
using HoyolabHttpClient.Models;
using HoyolabHttpClient.Responses;
using HoyolabHttpClient.Responses.GcgCardList;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace GitcgNetCord.MainApp.Tests;

public class DailySnapshotProcessorTests
{
    private sealed class MutableTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public DateTimeOffset UtcNowValue { get; set; } = utcNow;
        public override DateTimeOffset GetUtcNow() => UtcNowValue;
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) : HttpMessageHandler
    {
        public int CallCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            return Task.FromResult(handler(request));
        }
    }

    private sealed class StubHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private sealed class SpyDailyReportDeliveryService(
        AppDbContext dbContext
    ) : DailyReportDeliveryService(
        dbContext,
        new DiscordDailyReportService(dbContext),
        new CardStatsCalculator(),
        null!,
        NullLogger<DailyReportDeliveryService>.Instance
    )
    {
        public List<(Guid AccountId, string GameUid, string SnapshotName)> Deliveries { get; } = [];

        public override Task<int> DeliverReportsAsync(
            HoyolabAccount account,
            IReadOnlyCollection<Card> allCardsMetadata,
            CardSnapshot currentSnapshot,
            DateTime localGameDate,
            CancellationToken cancellationToken = default
        )
        {
            Deliveries.Add((account.Id, account.GameRoleId, currentSnapshot.Name));
            return Task.FromResult(1);
        }
    }

    private static AppDbContext CreateInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"DailySnapshotProcessorTests_{Guid.NewGuid()}")
            .Options;
        return new AppDbContext(options);
    }

    private static HttpResponseMessage CreateCardListResponse(int totalGames, int totalWins)
    {
        var response = new Response
        {
            Retcode = 0,
            Message = "OK",
            Data = new Data
            {
                IsLast = true,
                NextOffset = 0,
                Stats = new Stats { Nickname = "Traveler", Level = 10 },
                CardList =
                [
                    new Card { Id = 1, Name = "Char 1", CardType = "CardTypeCharacter", UseCount = totalGames, Proficiency = totalWins },
                    new Card { Id = 2, Name = "Char 2", CardType = "CardTypeCharacter", UseCount = totalGames, Proficiency = totalWins },
                    new Card { Id = 3, Name = "Char 3", CardType = "CardTypeCharacter", UseCount = totalGames, Proficiency = totalWins }
                ]
            }
        };

        var json = JsonSerializer.Serialize(response);
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
    }

    private static (DailySnapshotProcessor Processor, StubHttpMessageHandler HttpHandler, AppDbContext DbContext, Guid AccountId)
        CreateProcessorHarness(Func<int> getGames, Func<int> getWins, TimeProvider timeProvider)
    {
        var dbContext = CreateInMemoryDbContext();
        var accountId = Guid.NewGuid();
        const ulong discordUserId = 10001UL;

        var account = new HoyolabAccount
        {
            Id = accountId,
            DiscordUserId = discordUserId,
            HoyolabUserId = "999999",
            Token = "test-token",
            GameRoleId = "800123456",
            Region = "os_asia",
            IsDailySnapshotEnabled = true
        };

        dbContext.HoyolabAccounts.Add(account);
        dbContext.ActiveHoyolabAccounts.Add(new ActiveHoyolabAccount
        {
            DiscordUserId = discordUserId,
            HoyolabAccountId = accountId
        });
        dbContext.SaveChanges();

        var handler = new StubHttpMessageHandler(_ => CreateCardListResponse(getGames(), getWins()));
        var httpClient = new HttpClient(handler, disposeHandler: false);
        var hoyolab = new HoyolabHttpClientService(
            Options.Create(new HoyolabHttpClientOptions()),
            httpClient,
            new StubHttpClientFactory(handler)
        );

        var cardSnapshotService = new CardSnapshotService(dbContext);
        var reportService = new DiscordDailyReportService(dbContext);
        var deliveryService = new DailyReportDeliveryService(
            dbContext,
            reportService,
            new CardStatsCalculator(),
            null!,
            NullLogger<DailyReportDeliveryService>.Instance
        );

        var processor = new DailySnapshotProcessor(
            dbContext,
            cardSnapshotService,
            hoyolab,
            deliveryService,
            NullLogger<DailySnapshotProcessor>.Instance,
            timeProvider
        );

        return (processor, handler, dbContext, accountId);
    }

    [Theory]
    [InlineData("os_asia", 8)]
    [InlineData("os_cht", 8)]
    [InlineData("OS_ASIA", 8)]
    [InlineData("os_euro", 1)]
    [InlineData("os_europe", 1)]
    [InlineData("os_usa", -5)]
    [InlineData("os_america", -5)]
    [InlineData("unknown_region", 8)]
    public void GetServerUtcOffset_ReturnsExpectedOffset(string region, int expectedHours)
    {
        var offset = DailySnapshotProcessor.GetServerUtcOffset(region);
        Assert.Equal(TimeSpan.FromHours(expectedHours), offset);
    }

    [Fact]
    public void DailyReportTriggerRequest_Defaults_ForceUpdateIsTrue()
    {
        var request = new DailyReportTriggerRequest();
        Assert.Null(request.Uid);
        Assert.True(request.ForceUpdate);
    }

    [Fact]
    public void DailyReportTriggerRequest_WithUid_SetsPropertiesCorrectly()
    {
        var request = new DailyReportTriggerRequest(Uid: "123456789", ForceUpdate: false);
        Assert.Equal("123456789", request.Uid);
        Assert.False(request.ForceUpdate);
    }

    [Fact]
    public async Task CardSnapshotService_GetLatestSystemSnapshotAsync_ReturnsMostRecentSystemSnapshotAsNoTracking()
    {
        using var dbContext = CreateInMemoryDbContext();
        var service = new CardSnapshotService(dbContext);
        const string gameUid = "800123456";

        dbContext.CardSnapshots.AddRange(
            new CardSnapshot
            {
                Id = Guid.NewGuid(),
                GameUid = gameUid,
                Region = "os_asia",
                DiscordUserId = null,
                Name = "daily-20261124",
                SnapshotType = SnapshotType.Daily,
                CreatedAt = new DateTimeOffset(2026, 11, 24, 21, 0, 0, TimeSpan.Zero),
                TotalGames = 40,
                TotalWins = 25
            },
            new CardSnapshot
            {
                Id = Guid.NewGuid(),
                GameUid = gameUid,
                Region = "os_asia",
                DiscordUserId = null,
                Name = "daily-20261125",
                SnapshotType = SnapshotType.Daily,
                CreatedAt = new DateTimeOffset(2026, 11, 25, 21, 0, 0, TimeSpan.Zero),
                TotalGames = 50,
                TotalWins = 30
            },
            new CardSnapshot
            {
                Id = Guid.NewGuid(),
                GameUid = gameUid,
                Region = "os_asia",
                DiscordUserId = 10001UL,
                Name = "custom-latest",
                SnapshotType = SnapshotType.UserCustom,
                CreatedAt = new DateTimeOffset(2026, 11, 26, 21, 0, 0, TimeSpan.Zero),
                TotalGames = 60,
                TotalWins = 40
            }
        );
        await dbContext.SaveChangesAsync();

        var latest = await service.GetLatestSystemSnapshotAsync(gameUid);

        Assert.NotNull(latest);
        Assert.Equal("daily-20261125", latest.Name);
        Assert.Equal(50, latest.TotalGames);
        Assert.Equal(EntityState.Detached, dbContext.Entry(latest).State);
    }

    [Fact]
    public async Task ProcessSnapshotsAsync_FirstRun_PersistsBaselineSnapshotEvenAtZeroGames()
    {
        // os_asia reset is 20:00 UTC -> 2026-11-25 21:00 UTC is local game date 2026-11-26
        var timeProvider = new MutableTimeProvider(new DateTimeOffset(2026, 11, 25, 21, 0, 0, TimeSpan.Zero));
        var (processor, handler, dbContext, accountId) = CreateProcessorHarness(() => 0, () => 0, timeProvider);
        using var _ = dbContext;

        var response = await processor.ProcessSnapshotsAsync(new DailyReportTriggerRequest(ForceUpdate: false));

        Assert.Equal(1, response.ProcessedCount);
        Assert.Equal(1, handler.CallCount);

        var snapshots = await dbContext.CardSnapshots.Where(x => x.GameUid == "800123456").ToListAsync();
        var baseline = Assert.Single(snapshots);
        Assert.Equal("daily-20261126", baseline.Name);
        Assert.Equal(0, baseline.TotalGames);
        Assert.Null(baseline.DiscordUserId);

        var account = await dbContext.HoyolabAccounts.SingleAsync(x => x.Id == accountId);
        Assert.Equal(new DateOnly(2026, 11, 26), account.LastDailyCheckDate);
    }

    [Fact]
    public async Task ProcessSnapshotsAsync_UnchangedTotalGames_SkipsSnapshotPersistenceAndAvoidsRepeatPolling()
    {
        var timeProvider = new MutableTimeProvider(new DateTimeOffset(2026, 11, 24, 21, 0, 0, TimeSpan.Zero));
        var games = 50;
        var wins = 35;
        var (processor, handler, dbContext, accountId) = CreateProcessorHarness(() => games, () => wins, timeProvider);
        using var _ = dbContext;

        // Day 1 (2026-11-25): baseline saved
        await processor.ProcessSnapshotsAsync(new DailyReportTriggerRequest(ForceUpdate: false));
        Assert.Equal(1, handler.CallCount);
        Assert.Equal(1, await dbContext.CardSnapshots.CountAsync());

        // Day 2 (2026-11-26): same totalGames -> skips persisting CardSnapshot, updates LastDailyCheckDate
        timeProvider.UtcNowValue = new DateTimeOffset(2026, 11, 25, 21, 0, 0, TimeSpan.Zero);
        var day2Result = await processor.ProcessSnapshotsAsync(new DailyReportTriggerRequest(ForceUpdate: false));
        Assert.Equal(1, day2Result.ProcessedCount);
        Assert.Equal("daily-20261126", day2Result.Accounts[0].SnapshotName);
        Assert.Equal(2, handler.CallCount);
        Assert.Equal(1, await dbContext.CardSnapshots.CountAsync());

        var account = await dbContext.HoyolabAccounts.SingleAsync(x => x.Id == accountId);
        Assert.Equal(new DateOnly(2026, 11, 26), account.LastDailyCheckDate);

        // Day 2 repeat tick (15 minutes later): skipped without calling HoYoLAB API
        timeProvider.UtcNowValue = new DateTimeOffset(2026, 11, 25, 21, 15, 0, TimeSpan.Zero);
        var repeatTickResult = await processor.ProcessSnapshotsAsync(new DailyReportTriggerRequest(ForceUpdate: false));
        Assert.Equal(0, repeatTickResult.ProcessedCount);
        Assert.Equal(2, handler.CallCount);

        // Day 3 (2026-11-27): new matches played -> persists new snapshot
        games = 53;
        wins = 37;
        timeProvider.UtcNowValue = new DateTimeOffset(2026, 11, 26, 21, 0, 0, TimeSpan.Zero);
        var day3Result = await processor.ProcessSnapshotsAsync(new DailyReportTriggerRequest(ForceUpdate: false));
        Assert.Equal(1, day3Result.ProcessedCount);
        Assert.Equal(3, handler.CallCount);

        var snapshots = await dbContext.CardSnapshots
            .Where(x => x.GameUid == "800123456")
            .OrderBy(x => x.CreatedAt)
            .ToListAsync();
        Assert.Equal(2, snapshots.Count);
        Assert.Equal("daily-20261125", snapshots[0].Name);
        Assert.Equal("daily-20261127", snapshots[1].Name);
        Assert.Equal(53, snapshots[1].TotalGames);
    }

    [Fact]
    public async Task ProcessSnapshotsAsync_ForceUpdate_SkipsDuplicateWhenUnchangedButUpdatesExistingTodaySnapshot()
    {
        var timeProvider = new MutableTimeProvider(new DateTimeOffset(2026, 11, 24, 21, 0, 0, TimeSpan.Zero));
        var games = 50;
        var wins = 35;
        var (processor, handler, dbContext, _) = CreateProcessorHarness(() => games, () => wins, timeProvider);
        using var _ = dbContext;

        // Day 1 (2026-11-25): baseline saved
        await processor.ProcessSnapshotsAsync(new DailyReportTriggerRequest(ForceUpdate: false));

        // Day 2 (2026-11-26) with ForceUpdate=true and unchanged games: no duplicate persisted
        timeProvider.UtcNowValue = new DateTimeOffset(2026, 11, 25, 21, 0, 0, TimeSpan.Zero);
        var forceIdleResult = await processor.ProcessSnapshotsAsync(new DailyReportTriggerRequest(ForceUpdate: true));
        Assert.Equal(1, forceIdleResult.ProcessedCount);
        Assert.Equal(1, await dbContext.CardSnapshots.CountAsync());

        // Day 2 later: games played -> saved as daily-20261126
        games = 52;
        wins = 36;
        timeProvider.UtcNowValue = new DateTimeOffset(2026, 11, 25, 22, 0, 0, TimeSpan.Zero);
        await processor.ProcessSnapshotsAsync(new DailyReportTriggerRequest(ForceUpdate: true));
        Assert.Equal(2, await dbContext.CardSnapshots.CountAsync());

        // Day 2 ForceUpdate=true again with same games: existing daily-20261126 still exists and stays updated
        timeProvider.UtcNowValue = new DateTimeOffset(2026, 11, 25, 23, 0, 0, TimeSpan.Zero);
        var forceExistingResult = await processor.ProcessSnapshotsAsync(new DailyReportTriggerRequest(ForceUpdate: true));
        Assert.Equal(1, forceExistingResult.ProcessedCount);
        Assert.Equal(2, await dbContext.CardSnapshots.CountAsync());
        Assert.Equal(4, handler.CallCount);
    }

    [Fact]
    public async Task ProcessSnapshotsAsync_NonActiveOptedInAccount_CapturesSnapshotAndDeliversReport()
    {
        using var dbContext = CreateInMemoryDbContext();
        var timeProvider = new MutableTimeProvider(new DateTimeOffset(2026, 12, 7, 21, 0, 0, TimeSpan.Zero));

        var activeAccount = new HoyolabAccount
        {
            Id = Guid.NewGuid(),
            DiscordUserId = 10001UL,
            HoyolabUserId = "111",
            Token = "tok-active",
            GameRoleId = "800000001",
            Region = "os_asia",
            IsDailySnapshotEnabled = false
        };
        var nonActiveOptedIn = new HoyolabAccount
        {
            Id = Guid.NewGuid(),
            DiscordUserId = 10001UL,
            HoyolabUserId = "222",
            Token = "tok-non-active",
            GameRoleId = "800000002",
            Region = "os_asia",
            IsDailySnapshotEnabled = true
        };

        dbContext.HoyolabAccounts.AddRange(activeAccount, nonActiveOptedIn);
        dbContext.ActiveHoyolabAccounts.Add(new ActiveHoyolabAccount
        {
            DiscordUserId = 10001UL,
            HoyolabAccountId = activeAccount.Id
        });
        await dbContext.SaveChangesAsync();

        var handler = new StubHttpMessageHandler(_ => CreateCardListResponse(12, 7));
        var hoyolab = new HoyolabHttpClientService(
            Options.Create(new HoyolabHttpClientOptions()),
            new HttpClient(handler, disposeHandler: false),
            new StubHttpClientFactory(handler)
        );
        var spyDelivery = new SpyDailyReportDeliveryService(dbContext);
        var processor = new DailySnapshotProcessor(
            dbContext,
            new CardSnapshotService(dbContext),
            hoyolab,
            spyDelivery,
            NullLogger<DailySnapshotProcessor>.Instance,
            timeProvider
        );

        var response = await processor.ProcessSnapshotsAsync(new DailyReportTriggerRequest(ForceUpdate: false));

        Assert.Equal(1, response.ProcessedCount);
        Assert.Equal(1, handler.CallCount);
        Assert.Equal("800000002", response.Accounts[0].GameRoleId);

        var snap = await dbContext.CardSnapshots.SingleAsync();
        Assert.Equal("800000002", snap.GameUid);
        Assert.Null(snap.DiscordUserId);
        Assert.Equal(new DateOnly(2026, 12, 8), nonActiveOptedIn.LastDailyCheckDate);
        Assert.Single(spyDelivery.Deliveries);
        Assert.Equal(nonActiveOptedIn.Id, spyDelivery.Deliveries[0].AccountId);
    }

    [Fact]
    public async Task ProcessSnapshotsAsync_SharedGameUid_DeduplicatesApiCallsWithFallbackAndDeliversToBothUsers()
    {
        using var dbContext = CreateInMemoryDbContext();
        var timeProvider = new MutableTimeProvider(new DateTimeOffset(2026, 12, 7, 21, 0, 0, TimeSpan.Zero));
        const string sharedUid = "800555666";

        var linkA = new HoyolabAccount
        {
            Id = Guid.Parse("00000000-0000-0000-0000-000000000001"),
            DiscordUserId = 10001UL,
            HoyolabUserId = "111",
            Token = "expired-token",
            GameRoleId = sharedUid,
            Region = "os_asia",
            IsDailySnapshotEnabled = true
        };
        var linkB = new HoyolabAccount
        {
            Id = Guid.Parse("00000000-0000-0000-0000-000000000002"),
            DiscordUserId = 20002UL,
            HoyolabUserId = "222",
            Token = "valid-token",
            GameRoleId = sharedUid,
            Region = "os_asia",
            IsDailySnapshotEnabled = true
        };

        dbContext.HoyolabAccounts.AddRange(linkA, linkB);
        await dbContext.SaveChangesAsync();

        var handler = new StubHttpMessageHandler(req =>
        {
            var cookie = req.Headers.TryGetValues("Cookie", out var vals) ? string.Join(";", vals) : string.Empty;
            if (cookie.Contains("expired-token", StringComparison.Ordinal))
            {
                return new HttpResponseMessage(HttpStatusCode.InternalServerError);
            }
            return CreateCardListResponse(20, 12);
        });

        var hoyolab = new HoyolabHttpClientService(
            Options.Create(new HoyolabHttpClientOptions()),
            new HttpClient(handler, disposeHandler: false),
            new StubHttpClientFactory(handler)
        );
        var spyDelivery = new SpyDailyReportDeliveryService(dbContext);
        var processor = new DailySnapshotProcessor(
            dbContext,
            new CardSnapshotService(dbContext),
            hoyolab,
            spyDelivery,
            NullLogger<DailySnapshotProcessor>.Instance,
            timeProvider
        );

        var response = await processor.ProcessSnapshotsAsync(new DailyReportTriggerRequest(ForceUpdate: false));

        Assert.Equal(2, response.ProcessedCount);
        Assert.All(response.Accounts, r => Assert.Null(r.Error));
        // 1st call fails on linkA, 2nd call succeeds on linkB -> no 3rd call
        Assert.Equal(2, handler.CallCount);
        Assert.Equal(1, await dbContext.CardSnapshots.CountAsync());
        Assert.Equal(new DateOnly(2026, 12, 8), linkA.LastDailyCheckDate);
        Assert.Equal(new DateOnly(2026, 12, 8), linkB.LastDailyCheckDate);
        Assert.Equal(2, spyDelivery.Deliveries.Count);
        Assert.Contains(spyDelivery.Deliveries, d => d.AccountId == linkA.Id);
        Assert.Contains(spyDelivery.Deliveries, d => d.AccountId == linkB.Id);
    }

    [Fact]
    public async Task ProcessSnapshotsAsync_CrossTickSecondUser_ReusesExistingSnapshotAndDeliversReport()
    {
        using var dbContext = CreateInMemoryDbContext();
        var timeProvider = new MutableTimeProvider(new DateTimeOffset(2026, 12, 7, 21, 0, 0, TimeSpan.Zero));
        const string sharedUid = "800555666";

        var linkA = new HoyolabAccount
        {
            Id = Guid.NewGuid(),
            DiscordUserId = 10001UL,
            HoyolabUserId = "111",
            Token = "tok-a",
            GameRoleId = sharedUid,
            Region = "os_asia",
            IsDailySnapshotEnabled = true,
            LastDailyCheckDate = new DateOnly(2026, 12, 8) // Already checked earlier today
        };
        var linkB = new HoyolabAccount
        {
            Id = Guid.NewGuid(),
            DiscordUserId = 20002UL,
            HoyolabUserId = "222",
            Token = "tok-b",
            GameRoleId = sharedUid,
            Region = "os_asia",
            IsDailySnapshotEnabled = true,
            LastDailyCheckDate = null // Newly opted in later same day
        };

        dbContext.HoyolabAccounts.AddRange(linkA, linkB);
        dbContext.CardSnapshots.Add(new CardSnapshot
        {
            Id = Guid.NewGuid(),
            GameUid = sharedUid,
            Region = "os_asia",
            DiscordUserId = null,
            Name = "daily-20261208",
            SnapshotType = SnapshotType.Daily,
            CreatedAt = new DateTimeOffset(2026, 12, 7, 20, 5, 0, TimeSpan.Zero),
            TotalGames = 30,
            TotalWins = 18
        });
        await dbContext.SaveChangesAsync();

        var handler = new StubHttpMessageHandler(_ => CreateCardListResponse(31, 19));
        var hoyolab = new HoyolabHttpClientService(
            Options.Create(new HoyolabHttpClientOptions()),
            new HttpClient(handler, disposeHandler: false),
            new StubHttpClientFactory(handler)
        );
        var spyDelivery = new SpyDailyReportDeliveryService(dbContext);
        var processor = new DailySnapshotProcessor(
            dbContext,
            new CardSnapshotService(dbContext),
            hoyolab,
            spyDelivery,
            NullLogger<DailySnapshotProcessor>.Instance,
            timeProvider
        );

        var response = await processor.ProcessSnapshotsAsync(new DailyReportTriggerRequest(ForceUpdate: false));

        Assert.Equal(1, response.ProcessedCount);
        Assert.Equal(new DateOnly(2026, 12, 8), linkB.LastDailyCheckDate);
        Assert.Single(spyDelivery.Deliveries);
        Assert.Equal(linkB.Id, spyDelivery.Deliveries[0].AccountId);
        // Existing daily-20261208 preserved without overwrite or duplicate
        var snap = await dbContext.CardSnapshots.SingleAsync();
        Assert.Equal(30, snap.TotalGames);
    }

    [Fact]
    public async Task ProcessSnapshotsAsync_IgnoresUserCustomSnapshotsWhenCheckingTotalGamesUnchanged()
    {
        using var dbContext = CreateInMemoryDbContext();
        var timeProvider = new MutableTimeProvider(new DateTimeOffset(2026, 12, 7, 21, 0, 0, TimeSpan.Zero));
        const string gameUid = "800123456";

        dbContext.HoyolabAccounts.Add(new HoyolabAccount
        {
            Id = Guid.NewGuid(),
            DiscordUserId = 10001UL,
            HoyolabUserId = "111",
            Token = "tok-1",
            GameRoleId = gameUid,
            Region = "os_asia",
            IsDailySnapshotEnabled = true
        });
        dbContext.CardSnapshots.AddRange(
            new CardSnapshot
            {
                Id = Guid.NewGuid(),
                GameUid = gameUid,
                Region = "os_asia",
                DiscordUserId = null,
                Name = "daily-20261207",
                SnapshotType = SnapshotType.Daily,
                CreatedAt = new DateTimeOffset(2026, 12, 6, 21, 0, 0, TimeSpan.Zero),
                TotalGames = 50,
                TotalWins = 30
            },
            new CardSnapshot
            {
                Id = Guid.NewGuid(),
                GameUid = gameUid,
                Region = "os_asia",
                DiscordUserId = 10001UL,
                Name = "midday-custom",
                SnapshotType = SnapshotType.UserCustom,
                CreatedAt = new DateTimeOffset(2026, 12, 7, 10, 0, 0, TimeSpan.Zero),
                TotalGames = 99,
                TotalWins = 88
            }
        );
        await dbContext.SaveChangesAsync();

        var handler = new StubHttpMessageHandler(_ => CreateCardListResponse(50, 30));
        var hoyolab = new HoyolabHttpClientService(
            Options.Create(new HoyolabHttpClientOptions()),
            new HttpClient(handler, disposeHandler: false),
            new StubHttpClientFactory(handler)
        );
        var processor = new DailySnapshotProcessor(
            dbContext,
            new CardSnapshotService(dbContext),
            hoyolab,
            new SpyDailyReportDeliveryService(dbContext),
            NullLogger<DailySnapshotProcessor>.Instance,
            timeProvider
        );

        await processor.ProcessSnapshotsAsync(new DailyReportTriggerRequest(ForceUpdate: false));

        // TotalGames == 50 matches latest system snapshot (daily-20261207), ignoring UserCustom (99)
        Assert.Equal(2, await dbContext.CardSnapshots.CountAsync());
    }

    [Fact]
    public async Task ProcessSnapshotsAsync_SpecificNonActiveUid_ProcessesMatchingLinkedAccount()
    {
        using var dbContext = CreateInMemoryDbContext();
        var timeProvider = new MutableTimeProvider(new DateTimeOffset(2026, 12, 7, 21, 0, 0, TimeSpan.Zero));

        var nonActive = new HoyolabAccount
        {
            Id = Guid.NewGuid(),
            DiscordUserId = 10001UL,
            HoyolabUserId = "222",
            Token = "tok-non-active",
            GameRoleId = "800777888",
            Region = "os_asia",
            IsDailySnapshotEnabled = false
        };
        dbContext.HoyolabAccounts.Add(nonActive);
        await dbContext.SaveChangesAsync();

        var handler = new StubHttpMessageHandler(_ => CreateCardListResponse(15, 10));
        var hoyolab = new HoyolabHttpClientService(
            Options.Create(new HoyolabHttpClientOptions()),
            new HttpClient(handler, disposeHandler: false),
            new StubHttpClientFactory(handler)
        );
        var processor = new DailySnapshotProcessor(
            dbContext,
            new CardSnapshotService(dbContext),
            hoyolab,
            new SpyDailyReportDeliveryService(dbContext),
            NullLogger<DailySnapshotProcessor>.Instance,
            timeProvider
        );

        var response = await processor.ProcessSnapshotsAsync(
            new DailyReportTriggerRequest(Uid: "800777888", ForceUpdate: true)
        );

        Assert.True(response.Success);
        Assert.Equal(1, response.ProcessedCount);
        Assert.Equal("800777888", response.Accounts[0].GameRoleId);
        Assert.Equal(1, await dbContext.CardSnapshots.CountAsync());
    }
}
