using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.MainApp.Entities.Repositories;
using GitcgNetCord.Core.Infrastructure;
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
    public async Task GetSnapshotsInRangeAsync_FiltersByAccountAndInclusiveDatesOrderedAscending()
    {
        await using var dbContext = CreateInMemoryDbContext();
        var accountId = Guid.NewGuid();
        var otherAccountId = Guid.NewGuid();
        var t0 = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

        dbContext.CardSnapshots.AddRange(
            new CardSnapshot
            {
                Id = Guid.NewGuid(),
                HoyolabAccountId = accountId,
                DiscordUserId = 1,
                Name = "daily-20261203",
                SnapshotType = SnapshotType.Daily,
                CreatedAt = t0.AddDays(2),
                TotalGames = 50,
                TotalWins = 30
            },
            new CardSnapshot
            {
                Id = Guid.NewGuid(),
                HoyolabAccountId = accountId,
                DiscordUserId = 1,
                Name = "5.6",
                SnapshotType = SnapshotType.GameVersion,
                CreatedAt = t0,
                TotalGames = 20,
                TotalWins = 12
            },
            new CardSnapshot
            {
                Id = Guid.NewGuid(),
                HoyolabAccountId = accountId,
                DiscordUserId = 1,
                Name = "before-range",
                SnapshotType = SnapshotType.Daily,
                CreatedAt = t0.AddDays(-1),
                TotalGames = 10,
                TotalWins = 5
            },
            new CardSnapshot
            {
                Id = Guid.NewGuid(),
                HoyolabAccountId = accountId,
                DiscordUserId = 1,
                Name = "after-range",
                SnapshotType = SnapshotType.Daily,
                CreatedAt = t0.AddDays(5),
                TotalGames = 90,
                TotalWins = 60
            },
            new CardSnapshot
            {
                Id = Guid.NewGuid(),
                HoyolabAccountId = otherAccountId,
                DiscordUserId = 2,
                Name = "other-account",
                SnapshotType = SnapshotType.Daily,
                CreatedAt = t0.AddDays(1),
                TotalGames = 40,
                TotalWins = 25
            }
        );
        await dbContext.SaveChangesAsync();

        var service = new CardSnapshotService(dbContext);
        var results = await service.GetSnapshotsInRangeAsync(accountId, t0, t0.AddDays(2));

        Assert.Equal(2, results.Count);
        Assert.Equal("5.6", results[0].Name);
        Assert.Equal(20, results[0].TotalGames);
        Assert.Equal("daily-20261203", results[1].Name);
        Assert.Equal(50, results[1].TotalGames);
    }
}
