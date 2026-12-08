using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.MainApp.Entities.Repositories;
using GitcgNetCord.MainApp.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GitcgNetCord.MainApp.Tests;

public class CardSnapshotServiceTests
{
    private static AppDbContext CreateInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"CardSnapshotServiceTests_{Guid.NewGuid()}")
            .Options;
        return new AppDbContext(options);
    }

    [Fact]
    public async Task GetSnapshotsInRangeAsync_FiltersByGameUidVisibilityAndInclusiveDatesOrderedAscending()
    {
        await using var dbContext = CreateInMemoryDbContext();
        const string gameUid = "800123456";
        const string otherGameUid = "800999999";
        const ulong userA = 1001UL;
        const ulong userB = 1002UL;
        var t0 = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

        dbContext.CardSnapshots.AddRange(
            new CardSnapshot
            {
                Id = Guid.NewGuid(),
                GameUid = gameUid,
                Region = "os_asia",
                DiscordUserId = null,
                Name = "daily-20261203",
                SnapshotType = SnapshotType.Daily,
                CreatedAt = t0.AddDays(2),
                TotalGames = 50,
                TotalWins = 30
            },
            new CardSnapshot
            {
                Id = Guid.NewGuid(),
                GameUid = gameUid,
                Region = "os_asia",
                DiscordUserId = null,
                Name = "5.6",
                SnapshotType = SnapshotType.GameVersion,
                CreatedAt = t0,
                TotalGames = 20,
                TotalWins = 12
            },
            new CardSnapshot
            {
                Id = Guid.NewGuid(),
                GameUid = gameUid,
                Region = "os_asia",
                DiscordUserId = userA,
                Name = "userA-custom",
                SnapshotType = SnapshotType.UserCustom,
                CreatedAt = t0.AddDays(1),
                TotalGames = 35,
                TotalWins = 20
            },
            new CardSnapshot
            {
                Id = Guid.NewGuid(),
                GameUid = gameUid,
                Region = "os_asia",
                DiscordUserId = userB,
                Name = "userB-custom",
                SnapshotType = SnapshotType.UserCustom,
                CreatedAt = t0.AddDays(1),
                TotalGames = 36,
                TotalWins = 21
            },
            new CardSnapshot
            {
                Id = Guid.NewGuid(),
                GameUid = gameUid,
                Region = "os_asia",
                DiscordUserId = null,
                Name = "before-range",
                SnapshotType = SnapshotType.Daily,
                CreatedAt = t0.AddDays(-1),
                TotalGames = 10,
                TotalWins = 5
            },
            new CardSnapshot
            {
                Id = Guid.NewGuid(),
                GameUid = gameUid,
                Region = "os_asia",
                DiscordUserId = null,
                Name = "after-range",
                SnapshotType = SnapshotType.Daily,
                CreatedAt = t0.AddDays(5),
                TotalGames = 90,
                TotalWins = 60
            },
            new CardSnapshot
            {
                Id = Guid.NewGuid(),
                GameUid = otherGameUid,
                Region = "os_asia",
                DiscordUserId = null,
                Name = "other-account",
                SnapshotType = SnapshotType.Daily,
                CreatedAt = t0.AddDays(1),
                TotalGames = 40,
                TotalWins = 25
            }
        );
        await dbContext.SaveChangesAsync();

        var service = new CardSnapshotService(dbContext);
        var resultsForUserA = await service.GetSnapshotsInRangeAsync(gameUid, userA, t0, t0.AddDays(2));

        Assert.Equal(3, resultsForUserA.Count);
        Assert.Equal("5.6", resultsForUserA[0].Name);
        Assert.Equal(20, resultsForUserA[0].TotalGames);
        Assert.Equal("userA-custom", resultsForUserA[1].Name);
        Assert.Equal("daily-20261203", resultsForUserA[2].Name);
        Assert.Equal(50, resultsForUserA[2].TotalGames);
    }

    [Fact]
    public async Task SaveSnapshotAsync_SystemSnapshotsHaveNullDiscordUserId_AndCustomSnapshotsAreIsolatedPerUser()
    {
        await using var dbContext = CreateInMemoryDbContext();
        var service = new CardSnapshotService(dbContext);
        const string gameUid = "800123456";
        const ulong userA = 1001UL;
        const ulong userB = 1002UL;

        var daily = await service.SaveSnapshotAsync(
            gameUid, "os_asia", userA, "daily-20261208", SnapshotType.Daily, 10, 6, []
        );
        Assert.Null(daily.DiscordUserId);

        var customA = await service.SaveSnapshotAsync(
            gameUid, "os_asia", userA, "tourney", SnapshotType.UserCustom, 12, 8, []
        );
        var customB = await service.SaveSnapshotAsync(
            gameUid, "os_asia", userB, "tourney", SnapshotType.UserCustom, 15, 9, []
        );

        Assert.NotEqual(customA.Id, customB.Id);
        Assert.Equal(userA, customA.DiscordUserId);
        Assert.Equal(userB, customB.DiscordUserId);

        var resolvedA = await service.GetSnapshotByNameAsync(gameUid, userA, "TOURNEY");
        var resolvedB = await service.GetSnapshotByNameAsync(gameUid, userB, "tourney");
        Assert.Equal(12, resolvedA?.TotalGames);
        Assert.Equal(15, resolvedB?.TotalGames);

        var deletedByWrongUser = await service.DeleteSnapshotAsync(gameUid, userB, "only-a");
        Assert.False(deletedByWrongUser);

        // User B deleting "tourney" only deletes User B's custom snapshot
        Assert.True(await service.DeleteSnapshotAsync(gameUid, userB, "tourney"));
        Assert.NotNull(await service.GetSnapshotByNameAsync(gameUid, userA, "tourney"));
        Assert.Null(await service.GetSnapshotByNameAsync(gameUid, userB, "tourney"));
    }

    [Fact]
    public async Task SaveSnapshotAsync_RejectsCustomSnapshotCollidingWithSystemSnapshotName()
    {
        await using var dbContext = CreateInMemoryDbContext();
        var service = new CardSnapshotService(dbContext);
        const string gameUid = "800123456";

        await service.SaveSnapshotAsync(
            gameUid, "os_asia", null, "5.7", SnapshotType.GameVersion, 20, 10, []
        );
        await service.SaveSnapshotAsync(
            gameUid, "os_asia", null, "daily-20261208", SnapshotType.Daily, 22, 11, []
        );

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.SaveSnapshotAsync(gameUid, "os_asia", 1001UL, "5.7", SnapshotType.UserCustom, 25, 12, [])
        );

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.SaveSnapshotAsync(gameUid, "os_asia", 1001UL, "DAILY-20261208", SnapshotType.UserCustom, 25, 12, [])
        );
    }

    [Fact]
    public async Task GetLatestSystemSnapshotAsync_IgnoresUserCustomSnapshots()
    {
        await using var dbContext = CreateInMemoryDbContext();
        var service = new CardSnapshotService(dbContext);
        const string gameUid = "800123456";
        var t0 = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

        await service.SaveSnapshotAsync(
            gameUid, "os_asia", null, "daily-20261201", SnapshotType.Daily, 40, 20, [], createdAt: t0
        );
        await service.SaveSnapshotAsync(
            gameUid, "os_asia", 1001UL, "manual-midday", SnapshotType.UserCustom, 45, 23, [], createdAt: t0.AddHours(6)
        );

        var latestSystem = await service.GetLatestSystemSnapshotAsync(gameUid);
        Assert.NotNull(latestSystem);
        Assert.Equal("daily-20261201", latestSystem.Name);
        Assert.Equal(40, latestSystem.TotalGames);
    }
}
