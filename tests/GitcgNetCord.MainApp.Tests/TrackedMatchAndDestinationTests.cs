using GitcgNetCord.MainApp.Entities;
using GitcgNetCord.MainApp.Entities.Repositories;
using GitcgNetCord.MainApp.Infrastructure;
using HoyolabHttpClient.Responses.GcgBasicInfo;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GitcgNetCord.MainApp.Tests;

public class TrackedMatchAndDestinationTests
{
    private static AppDbContext CreateInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: $"MatchTrackingDb_{Guid.NewGuid()}")
            .Options;

        return new AppDbContext(options);
    }

    private static HoyolabAccount SeedAccount(AppDbContext dbContext, ulong discordUserId = 1001, string region = "os_asia")
    {
        var user = new DiscordUser { Id = discordUserId };
        var account = new HoyolabAccount
        {
            Id = Guid.NewGuid(),
            DiscordUserId = discordUserId,
            HoyolabUserId = "254859363",
            Token = "token",
            GameRoleId = "865311831",
            Region = region,
            IsMatchTrackingEnabled = true
        };
        dbContext.DiscordUsers.Add(user);
        dbContext.HoyolabAccounts.Add(account);
        dbContext.SaveChanges();
        return account;
    }

    private static Replay CreateReplay(string matchType, string oppositeName, bool isWin, int hour, int minute) => new()
    {
        GameId = "10",
        MatchType = matchType,
        IsWin = isWin,
        MatchTime = new MatchTime { Year = 2026, Month = 12, Day = 6, Hour = hour, Minute = minute, Second = 0 },
        Self = new PlayerInfo { Name = "@Meow-Meow", Linups = ["https://img/1101.png", "https://img/1201.png", "https://img/unknown.png"] },
        Opposite = new PlayerInfo { Name = oppositeName, Linups = ["https://img/1301.png", "https://img/1401.png", "https://img/1501.png"] }
    };

    [Fact]
    public async Task RecordMatchAsync_ResolvesLineupIdsWithFallbackAndConvertsServerTimeToUtc()
    {
        using var dbContext = CreateInMemoryDbContext();
        var account = SeedAccount(dbContext, region: "os_asia");
        var service = new TrackedMatchService(dbContext);
        var map = new Dictionary<string, int>
        {
            ["https://img/1101.png"] = 1101,
            ["https://img/1201.png"] = 1201,
            ["https://img/1301.png"] = 1301
        };

        var saved = await service.RecordMatchAsync(
            account,
            CreateReplay("Arena of Champions", "OppA", isWin: true, hour: 21, minute: 12),
            isWhitelisted: true,
            map
        );

        Assert.Equal([1101, 1201, 0], saved.SelfLineupCardIds);
        Assert.Equal([1301, 0, 0], saved.OppositeLineupCardIds);
        Assert.True(saved.IsWhitelistedMode);
        Assert.True(saved.IsStatsIncluded);
        // os_asia is UTC+8 -> 21:12 becomes 13:12 UTC
        Assert.Equal(TimeSpan.Zero, saved.MatchTimeUtc.Offset);
        Assert.Equal(13, saved.MatchTimeUtc.Hour);
        Assert.Equal(12, saved.MatchTimeUtc.Minute);
    }

    [Fact]
    public async Task ToggleStatsInclusionAsync_OwnerCanToggleWhitelisted_NonOwnerAndNonWhitelistedRejected()
    {
        using var dbContext = CreateInMemoryDbContext();
        var account = SeedAccount(dbContext, discordUserId: 1001);
        var service = new TrackedMatchService(dbContext);

        var whitelisted = await service.RecordMatchAsync(
            account,
            CreateReplay("Teammate Invitation", "Friend", isWin: true, hour: 20, minute: 0),
            isWhitelisted: true,
            new Dictionary<string, int>()
        );
        var nonWhitelisted = await service.RecordMatchAsync(
            account,
            CreateReplay("Duel", "NPC", isWin: false, hour: 20, minute: 5),
            isWhitelisted: false,
            new Dictionary<string, int>()
        );

        var nonOwnerResult = await service.ToggleStatsInclusionAsync(whitelisted.Id, requestingDiscordUserId: 9999);
        Assert.True(nonOwnerResult.Found);
        Assert.False(nonOwnerResult.Authorized);
        Assert.True(whitelisted.IsStatsIncluded);

        var nonWhitelistedResult = await service.ToggleStatsInclusionAsync(nonWhitelisted.Id, requestingDiscordUserId: 1001);
        Assert.True(nonWhitelistedResult.Found);
        Assert.True(nonWhitelistedResult.Authorized);
        Assert.False(nonWhitelistedResult.IsWhitelisted);
        Assert.False(nonWhitelisted.IsStatsIncluded);

        var excludeResult = await service.ToggleStatsInclusionAsync(whitelisted.Id, requestingDiscordUserId: 1001);
        Assert.True(excludeResult.Authorized);
        Assert.False(excludeResult.Match!.IsStatsIncluded);

        var restoreResult = await service.ToggleStatsInclusionAsync(whitelisted.Id, requestingDiscordUserId: 1001);
        Assert.True(restoreResult.Authorized);
        Assert.True(restoreResult.Match!.IsStatsIncluded);
    }

    [Fact]
    public async Task GetStatsAsync_AggregatesOnlyIncludedMatches()
    {
        using var dbContext = CreateInMemoryDbContext();
        var account = SeedAccount(dbContext);
        var service = new TrackedMatchService(dbContext);
        var map = new Dictionary<string, int>
        {
            ["https://img/1101.png"] = 1101,
            ["https://img/1201.png"] = 1201
        };

        await service.RecordMatchAsync(account, CreateReplay("Matching Mode", "Opp1", isWin: true, hour: 20, minute: 10), true, map);
        var skipped = await service.RecordMatchAsync(account, CreateReplay("Teammate Invitation", "Friend", isWin: false, hour: 20, minute: 15), true, map);
        await service.RecordMatchAsync(account, CreateReplay("Duel", "NPC", isWin: false, hour: 20, minute: 20), false, map);

        await service.ToggleStatsInclusionAsync(skipped.Id, account.DiscordUserId);

        var stats = await service.GetStatsAsync(account.Id);

        Assert.Equal(1, stats.TotalGames);
        Assert.Equal(1, stats.TotalWins);
        Assert.Equal(0, stats.TotalLosses);
        Assert.Equal(1.0f, stats.OverallWinRate);
        Assert.Equal(2, stats.CharacterStats.Count);
        Assert.All(stats.CharacterStats, c => Assert.Equal(1, c.Games));
    }

    [Fact]
    public async Task DestinationService_AndAccountRemoval_DisablesTrackingAndDestinationsPreservingMatches()
    {
        using var dbContext = CreateInMemoryDbContext();
        var discordUserService = new DiscordUserService(dbContext);
        var accountService = new HoyolabAccountService(dbContext, discordUserService);
        var destService = new MatchTrackingDestinationService(dbContext);
        var matchService = new TrackedMatchService(dbContext);

        var account = await accountService.AddHoyolabAccountAsync(1001, "254859363", "tok", "865311831", "os_asia");
        account.IsMatchTrackingEnabled = true;
        await dbContext.SaveChangesAsync();

        await destService.SubscribeDmAsync(555001, 1001, account.Id);
        await destService.SubscribeThreadAsync(666001, 777001, 1001, account.Id);
        await matchService.RecordMatchAsync(account, CreateReplay("Matching Mode", "Opp1", true, 20, 10), true, new Dictionary<string, int>());

        var activeDests = await destService.GetActiveDestinationsForAccountAsync(account.Id);
        Assert.Equal(2, activeDests.Count);

        var removal = await accountService.RemoveHoyolabAccountAsync(1001, "865311831");
        Assert.True(removal.Success);

        var deletedAccount = await dbContext.HoyolabAccounts.IgnoreQueryFilters().FirstAsync(x => x.Id == account.Id);
        Assert.False(deletedAccount.IsMatchTrackingEnabled);
        Assert.Empty(await destService.GetActiveDestinationsForAccountAsync(account.Id));
        Assert.Single(await dbContext.TrackedMatches.ToListAsync());
    }
}
