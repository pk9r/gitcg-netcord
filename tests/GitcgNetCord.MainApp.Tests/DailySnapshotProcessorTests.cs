using System.Net;
using System.Text;
using System.Text.Json;
using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.MainApp.Entities.Repositories;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.MainApp.Infrastructure;
using GitcgNetCord.Core.Models;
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
    public async Task CardSnapshotService_GetLatestSnapshotAsync_ReturnsMostRecentSnapshotAsNoTracking()
    {
        using var dbContext = CreateInMemoryDbContext();
        var service = new CardSnapshotService(dbContext);
        var accountId = Guid.NewGuid();

        dbContext.CardSnapshots.AddRange(
            new CardSnapshot
            {
                Id = Guid.NewGuid(),
                HoyolabAccountId = accountId,
                DiscordUserId = 1,
                Name = "daily-20261124",
                SnapshotType = SnapshotType.Daily,
                CreatedAt = new DateTimeOffset(2026, 11, 24, 21, 0, 0, TimeSpan.Zero),
                TotalGames = 40,
                TotalWins = 25
            },
            new CardSnapshot
            {
                Id = Guid.NewGuid(),
                HoyolabAccountId = accountId,
                DiscordUserId = 1,
                Name = "daily-20261125",
                SnapshotType = SnapshotType.Daily,
                CreatedAt = new DateTimeOffset(2026, 11, 25, 21, 0, 0, TimeSpan.Zero),
                TotalGames = 50,
                TotalWins = 30
            }
        );
        await dbContext.SaveChangesAsync();

        var latest = await service.GetLatestSnapshotAsync(accountId);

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

        var snapshots = await dbContext.CardSnapshots.Where(x => x.HoyolabAccountId == accountId).ToListAsync();
        var baseline = Assert.Single(snapshots);
        Assert.Equal("daily-20261126", baseline.Name);
        Assert.Equal(0, baseline.TotalGames);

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
            .Where(x => x.HoyolabAccountId == accountId)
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
        var (processor, handler, dbContext, accountId) = CreateProcessorHarness(() => games, () => wins, timeProvider);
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
}
