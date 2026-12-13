using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.MainApp.Entities.Repositories;
using GitcgNetCord.Core.Infrastructure;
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

        Assert.Equal("865311831", saved.GameUid);
        Assert.Equal("os_asia", saved.Region);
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

        var stats = await service.GetStatsAsync(account.GameRoleId);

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

    [Theory]
    [InlineData(null, true, 3, false, 10, 3)]
    [InlineData("", true, 3, false, 10, 3)]
    [InlineData("0", true, 0, false, 10, 0)]
    [InlineData("3", true, 3, false, 10, 3)]
    [InlineData("20%", true, 0, true, 10, 2)]
    [InlineData("20%", true, 0, true, 2, 1)]
    [InlineData("0%", true, 0, true, 10, 0)]
    [InlineData("-1", false, 0, false, 10, 0)]
    [InlineData("101%", false, 0, false, 10, 0)]
    [InlineData("abc", false, 0, false, 10, 0)]
    [InlineData("%", false, 0, false, 10, 0)]
    public void TryParseMinGames_HandlesCountsPercentagesAndInvalidInputs(
        string? input,
        bool expectedValid,
        int expectedFixed,
        bool expectedIsPct,
        int totalGames,
        int expectedResolved
    )
    {
        var ok = TrackedMatchService.TryParseMinGames(input, out var rule, out var error);

        Assert.Equal(expectedValid, ok);
        if (expectedValid)
        {
            Assert.Null(error);
            Assert.Equal(expectedFixed, rule.FixedCount);
            Assert.Equal(expectedIsPct, rule.IsPercentage);
            Assert.Equal(expectedResolved, rule.ResolveThreshold(totalGames));
        }
        else
        {
            Assert.False(string.IsNullOrWhiteSpace(error));
        }
    }

    [Fact]
    public async Task GetStatsAsync_ComputesFormModesCanonicalLineupsMatchupsAndCharacterFilter()
    {
        using var dbContext = CreateInMemoryDbContext();
        var account = SeedAccount(dbContext);
        var service = new TrackedMatchService(dbContext);

        static TrackedMatch MakeMatch(
            string gameUid,
            string region,
            string mode,
            string oppName,
            bool isWin,
            int minuteOffset,
            List<int> self,
            List<int> opp,
            bool included = true
        ) => new()
        {
            Id = Guid.NewGuid(),
            GameUid = gameUid,
            Region = region,
            GameId = "10",
            MatchType = mode,
            MatchTimeUtc = new DateTimeOffset(2026, 12, 6, 10, 0, 0, TimeSpan.Zero).AddMinutes(minuteOffset),
            IsWin = isWin,
            SelfName = "Player",
            OppositeName = oppName,
            SelfLineupCardIds = self,
            OppositeLineupCardIds = opp,
            IsWhitelistedMode = true,
            IsStatsIncluded = included,
            CreatedAt = new DateTimeOffset(2026, 12, 6, 10, 0, 0, TimeSpan.Zero).AddMinutes(minuteOffset)
        };

        dbContext.TrackedMatches.AddRange(
            // Deck A canonical [1101, 1201, 1301] (different slot orders), vs OppDeck [2101, 2201, 2301]
            MakeMatch(account.GameRoleId, account.Region, "Arena of Champions", "RivalA", true, 1, [1301, 1101, 1201], [2301, 2101, 2201]),
            MakeMatch(account.GameRoleId, account.Region, "Arena of Champions", "RivalA", true, 2, [1101, 1201, 1301], [2101, 2201, 2301]),
            MakeMatch(account.GameRoleId, account.Region, "Matching Mode", "RivalB", false, 3, [1201, 1301, 1101], [2201, 2301, 2101]),
            // Deck B canonical [1101, 1401, 1501]
            MakeMatch(account.GameRoleId, account.Region, "Matching Mode", "RivalA", false, 4, [1101, 1401, 1501], [2401, 2501, 2601]),
            MakeMatch(account.GameRoleId, account.Region, "Matching Mode", "SoloOpp", true, 5, [1401, 1501, 1101], [2401, 2501, 2601]),
            // Incomplete lineup containing 0 should not appear in SelfLineupStats but counts for valid characters
            MakeMatch(account.GameRoleId, account.Region, "Arena of Champions", "PartialOpp", true, 6, [1601, 1701, 0], [2701, 0, 0]),
            // Excluded match must be ignored completely
            MakeMatch(account.GameRoleId, account.Region, "Teammate Invitation", "SkippedOpp", false, 7, [1101, 1201, 1301], [2101, 2201, 2301], included: false)
        );
        await dbContext.SaveChangesAsync();

        var summary = await service.GetStatsAsync(account.GameRoleId, minGames: "2");

        Assert.Equal(6, summary.TotalGames);
        Assert.Equal(4, summary.TotalWins);
        Assert.Equal(2, summary.TotalLosses);
        Assert.Equal(2, summary.MinGamesThreshold);

        // Form: W, W, L, L, W, W -> Current W2, BestWin 2, WorstLoss 2
        Assert.NotNull(summary.Form);
        Assert.True(summary.Form!.IsCurrentWinStreak);
        Assert.Equal(2, summary.Form.CurrentStreakCount);
        Assert.Equal(2, summary.Form.BestWinStreak);
        Assert.Equal(2, summary.Form.WorstLossStreak);
        Assert.Equal([true, true, false, false, true, true], summary.Form.RecentResults);

        // Mode breakdown: Arena of Champions (3g, 3W) and Matching Mode (3g, 1W)
        Assert.Equal(2, summary.ModeStats!.Count);
        Assert.Equal("Arena of Champions", summary.ModeStats[0].MatchType);
        Assert.Equal(3, summary.ModeStats[0].Games);
        Assert.Equal(3, summary.ModeStats[0].Wins);

        // Canonical lineups: Deck A = 3g (2W), Deck B = 2g (1W), incomplete excluded
        Assert.Equal(2, summary.SelfLineupStats!.Count);
        Assert.Equal([1101, 1201, 1301], summary.SelfLineupStats[0].CardIds);
        Assert.Equal(3, summary.SelfLineupStats[0].Games);
        Assert.Equal(2, summary.SelfLineupStats[0].Wins);
        Assert.Equal([1101, 1401, 1501], summary.SelfLineupStats[1].CardIds);
        Assert.Equal(2, summary.SelfLineupStats[1].Games);

        // Threshold >= 2: 1601 & 1701 (1 game) excluded from Best/Lowest WinRate characters
        Assert.DoesNotContain(summary.BestWinRateCharacters!, c => c.CardId is 1601 or 1701);
        Assert.Equal([1201, 1301], summary.BestWinRateCharacters!.Take(2).Select(c => c.CardId).ToArray());

        // Opponent lineups canonicalized: [2101,2201,2301] (3g, 2W) and [2401,2501,2601] (2g, 1W)
        Assert.Equal(2, summary.OpponentLineupStats!.Count);
        Assert.Equal([2101, 2201, 2301], summary.OpponentLineupStats[0].CardIds);
        Assert.Equal(3, summary.OpponentLineupStats[0].Games);

        // Frequent opponents (>= 2 matches): only RivalA (3g, 2W)
        var opp = Assert.Single(summary.FrequentOpponents!);
        Assert.Equal("RivalA", opp.Name);
        Assert.Equal(3, opp.Games);
        Assert.Equal(2, opp.Wins);

        // Character filter: card 1401 appears only in the 2 Deck B matches
        var filtered = await service.GetStatsAsync(account.GameRoleId, characterCardId: 1401, minGames: "1");
        Assert.Equal(2, filtered.TotalGames);
        Assert.Equal(1, filtered.TotalWins);
        Assert.Single(filtered.SelfLineupStats!);
    }

    [Fact]
    public async Task MatchChannelManagement_AddSubscribeRemove_LifecycleWorksAndDisablesActiveDestinations()
    {
        using var dbContext = CreateInMemoryDbContext();
        var discordUserService = new DiscordUserService(dbContext);
        var accountService = new HoyolabAccountService(dbContext, discordUserService);
        var destService = new MatchTrackingDestinationService(dbContext);

        var account1 = await accountService.AddHoyolabAccountAsync(1001, "111", "tok1", "800000001", "os_asia");
        var account2 = await accountService.AddHoyolabAccountAsync(1002, "222", "tok2", "800000002", "os_asia");

        const ulong guildId = 9001;
        const ulong otherGuildId = 9002;
        const ulong channelId = 55001;
        const ulong otherThreadId = 55002;

        var (added, isNew) = await destService.AddMatchChannelAsync(channelId, guildId);
        Assert.True(isNew);
        Assert.Equal(channelId, added.Id);
        Assert.True(await destService.IsApprovedMatchChannelAsync(channelId, guildId));
        Assert.False(await destService.IsApprovedMatchChannelAsync(channelId, otherGuildId));

        var (_, isNewAgain) = await destService.AddMatchChannelAsync(channelId, guildId);
        Assert.False(isNewAgain);
        Assert.Single(await destService.GetMatchChannelsByGuildAsync(guildId));

        var chSub1 = await destService.SubscribeChannelAsync(channelId, guildId, 1001, account1.Id);
        var chSub2 = await destService.SubscribeChannelAsync(channelId, guildId, 1002, account2.Id);
        var threadSub = await destService.SubscribeThreadAsync(otherThreadId, guildId, 1001, account1.Id);

        Assert.Equal(GitcgNetCord.Core.Enums.MatchTrackingDestinationType.Channel, chSub1.DestinationType);
        Assert.Equal(GitcgNetCord.Core.Enums.MatchTrackingDestinationType.Channel, chSub2.DestinationType);
        Assert.Equal(GitcgNetCord.Core.Enums.MatchTrackingDestinationType.Thread, threadSub.DestinationType);

        // Removing from wrong guild fails safely
        Assert.False(await destService.RemoveMatchChannelAsync(channelId, otherGuildId));
        Assert.True(await destService.IsApprovedMatchChannelAsync(channelId, guildId));

        // Removing from owning guild deletes approved channel and disables matching channel destinations only
        Assert.True(await destService.RemoveMatchChannelAsync(channelId, guildId));
        Assert.False(await destService.IsApprovedMatchChannelAsync(channelId, guildId));
        Assert.Empty(await destService.GetMatchChannelsByGuildAsync(guildId));

        var storedSub1 = await dbContext.MatchTrackingDestinations.FirstAsync(x => x.Id == chSub1.Id);
        var storedSub2 = await dbContext.MatchTrackingDestinations.FirstAsync(x => x.Id == chSub2.Id);
        var storedThreadSub = await dbContext.MatchTrackingDestinations.FirstAsync(x => x.Id == threadSub.Id);

        Assert.False(storedSub1.IsEnabled);
        Assert.NotNull(storedSub1.UpdatedAt);
        Assert.False(storedSub2.IsEnabled);
        Assert.True(storedThreadSub.IsEnabled);

        // Removing again returns false
        Assert.False(await destService.RemoveMatchChannelAsync(channelId, guildId));
    }

    [Fact]
    public async Task SharedGameUid_DeduplicatesAcrossDiscordUsers_PreservesConsecutiveIdenticalMatches_AndAuthorizesLinkedUsers()
    {
        using var dbContext = CreateInMemoryDbContext();
        var discordUserService = new DiscordUserService(dbContext);
        var accountService = new HoyolabAccountService(dbContext, discordUserService);
        var service = new TrackedMatchService(dbContext);

        var accountUser1 = await accountService.AddHoyolabAccountAsync(1001, "254859363", "tok1", "865311831", "os_asia");
        var accountUser2 = await accountService.AddHoyolabAccountAsync(2002, "254859363", "tok2", "865311831", "os_asia");
        var map = new Dictionary<string, int>
        {
            ["https://img/1101.png"] = 1101,
            ["https://img/1201.png"] = 1201,
            ["https://img/1301.png"] = 1301
        };

        var replay = CreateReplay("Teammate Invitation", "OppA", isWin: true, hour: 20, minute: 10);

        // User 1 records match (occurrence 1), User 2 detects the same match (occurrence 1) -> reused
        var first = await service.RecordMatchAsync(accountUser1, replay, isWhitelisted: true, map, occurrenceIndex: 1);
        var duplicate = await service.RecordMatchAsync(accountUser2, replay, isWhitelisted: true, map, occurrenceIndex: 1);
        Assert.Equal(first.Id, duplicate.Id);
        Assert.Single(await dbContext.TrackedMatches.ToListAsync());

        // Consecutive identical match in the same minute (occurrence 2) -> creates a second row
        var secondIdentical = await service.RecordMatchAsync(accountUser1, replay, isWhitelisted: true, map, occurrenceIndex: 2);
        Assert.NotEqual(first.Id, secondIdentical.Id);
        Assert.Equal(2, (await dbContext.TrackedMatches.ToListAsync()).Count);

        // Both linked Discord users can toggle Teammate Invitation; unlinked user cannot
        var user2Toggle = await service.ToggleStatsInclusionAsync(first.Id, requestingDiscordUserId: 2002);
        Assert.True(user2Toggle.Authorized);
        Assert.True(user2Toggle.IsToggleable);
        Assert.False(user2Toggle.Match!.IsStatsIncluded);

        // Removing user 1's account revokes user 1's toggle authorization but preserves matches for user 2 / UID
        await accountService.RemoveHoyolabAccountAsync(1001, "865311831");
        var removedUserToggle = await service.ToggleStatsInclusionAsync(first.Id, requestingDiscordUserId: 1001);
        Assert.False(removedUserToggle.Authorized);

        var history = await service.GetRecentHistoryAsync("865311831");
        Assert.Equal(2, history.Count);
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    [Fact]
    public async Task ToggleStatsInclusionAsync_RejectsRandomMatchmakingModes()
    {
        using var dbContext = CreateInMemoryDbContext();
        var account = SeedAccount(dbContext, discordUserId: 1001);
        var service = new TrackedMatchService(dbContext);

        var matchingMode = await service.RecordMatchAsync(
            account,
            CreateReplay("Matching Mode", "Opp1", isWin: true, hour: 20, minute: 0),
            isWhitelisted: true,
            new Dictionary<string, int>()
        );
        var arena = await service.RecordMatchAsync(
            account,
            CreateReplay("Arena of Champions", "Opp2", isWin: false, hour: 20, minute: 5),
            isWhitelisted: true,
            new Dictionary<string, int>()
        );

        var r1 = await service.ToggleStatsInclusionAsync(matchingMode.Id, 1001);
        var r2 = await service.ToggleStatsInclusionAsync(arena.Id, 1001);

        Assert.True(r1.Found);
        Assert.True(r1.Authorized);
        Assert.True(r1.IsWhitelisted);
        Assert.False(r1.IsToggleable);
        Assert.True(matchingMode.IsStatsIncluded);

        Assert.False(r2.IsToggleable);
        Assert.True(arena.IsStatsIncluded);
    }

    [Fact]
    public async Task GetNotificationContextAsync_Uses0400ServerResetAndExcludesSkippedMatches()
    {
        using var dbContext = CreateInMemoryDbContext();
        var account = SeedAccount(dbContext, region: "os_asia"); // UTC+8
        // 2026-12-12 10:00 +08:00 = 2026-12-12 02:00 UTC -> reset date is 2026-12-12
        var nowUtc = new DateTimeOffset(2026, 12, 12, 2, 0, 0, TimeSpan.Zero);
        var service = new TrackedMatchService(dbContext, new FixedTimeProvider(nowUtc));

        static TrackedMatch MatchAtServerTime(string uid, int day, int hour, int minute, bool isWin, bool included = true) => new()
        {
            Id = Guid.NewGuid(),
            GameUid = uid,
            Region = "os_asia",
            GameId = "10",
            MatchType = "Matching Mode",
            MatchTimeUtc = new DateTimeOffset(2026, 12, day, hour, minute, 0, TimeSpan.FromHours(8)).ToUniversalTime(),
            IsWin = isWin,
            SelfName = "Me",
            OppositeName = "Opp",
            IsWhitelistedMode = true,
            IsStatsIncluded = included,
            CreatedAt = new DateTimeOffset(2026, 12, day, hour, minute, 0, TimeSpan.FromHours(8)).ToUniversalTime()
        };

        dbContext.TrackedMatches.AddRange(
            // 03:55 on Dec 12 belongs to Dec 11 reset day (counts for streak, NOT Today's W-L)
            MatchAtServerTime(account.GameRoleId, 12, 3, 55, isWin: true),
            // 04:05 on Dec 12 belongs to Dec 12 reset day
            MatchAtServerTime(account.GameRoleId, 12, 4, 5, isWin: true),
            // Excluded match ignored by both streak and Today's W-L
            MatchAtServerTime(account.GameRoleId, 12, 5, 0, isWin: false, included: false),
            MatchAtServerTime(account.GameRoleId, 12, 6, 0, isWin: true)
        );
        await dbContext.SaveChangesAsync();

        var ctx = await service.GetNotificationContextAsync(account.GameRoleId, account.Region);

        Assert.True(ctx.IsCurrentWinStreak);
        Assert.Equal(3, ctx.CurrentStreakCount);
        Assert.Equal(2, ctx.TodayWins);
        Assert.Equal(0, ctx.TodayLosses);
    }

    [Fact]
    public async Task TrackedMatchId_UsesDatabaseUuidv7DefaultSql_AndPopulatesOnSave()
    {
        var npgsqlOptions = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=gitcgnetcord;Username=postgres;Password=postgres")
            .Options;
        using (var npgsqlContext = new AppDbContext(npgsqlOptions))
        {
            var entityType = npgsqlContext.Model.FindEntityType(typeof(TrackedMatch));
            Assert.NotNull(entityType);

            var idProperty = entityType!.FindProperty(nameof(TrackedMatch.Id));
            Assert.NotNull(idProperty);
            Assert.Equal("uuidv7()", idProperty!.GetDefaultValueSql());
            Assert.Equal(Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.OnAdd, idProperty.ValueGenerated);
        }

        using var dbContext = CreateInMemoryDbContext();
        var account = SeedAccount(dbContext);
        var service = new TrackedMatchService(dbContext);

        var first = await service.RecordMatchAsync(
            account,
            CreateReplay("Teammate Invitation", "Opp1", isWin: true, hour: 21, minute: 0),
            isWhitelisted: true,
            new Dictionary<string, int>()
        );
        var second = await service.RecordMatchAsync(
            account,
            CreateReplay("Teammate Invitation", "Opp2", isWin: false, hour: 21, minute: 5),
            isWhitelisted: true,
            new Dictionary<string, int>()
        );

        Assert.NotEqual(Guid.Empty, first.Id);
        Assert.NotEqual(Guid.Empty, second.Id);
        Assert.NotEqual(first.Id, second.Id);
    }
}
