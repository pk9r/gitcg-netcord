using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.MainApp.Configuration;
using GitcgNetCord.MainApp.Infrastructure.MatchRecorder;
using GitcgNetCord.MainApp.Infrastructure.MatchRecorder.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace GitcgNetCord.MainApp.Tests.MatchRecorder;

public sealed class MatchRecordServiceTests
{
    private static MatchRecorderDbContext CreateDbContext(string dbName) =>
        new(new DbContextOptionsBuilder<MatchRecorderDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options);

    private static AppDbContext CreateCoreDbContext(string dbName) =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options);

    [Fact]
    public async Task CreateQueryUpdateDelete_RoundTripsAndCascadeDeletes()
    {
        var dbName = Guid.NewGuid().ToString("N");
        await using var db = CreateDbContext(dbName);
        var svc = new MatchRecordService(db);

        var record = new MatchRecord
        {
            Title = "Finals G1",
            GameVersion = "7.2",
            RngMode = "External",
            Status = "InProgress",
            Player1Name = "Alice",
            Player2Name = "Bob",
            Player1RoleCardIds = [1104, 1402, 2602],
            Player2RoleCardIds = [1310, 1408, 2306],
            CommandsJson = "[]"
        };
        var events = new[]
        {
            new MatchRecordEvent
            {
                Sequence = 1, SourceCommandSeq = 1, Round = 1, Phase = "ActionPhase", PlayerSide = "P1",
                EventType = "damage_calculated", PrimaryCardId = 1104, TargetCharacterCardId = 1310, DamageAmount = 5, PayloadJson = "{}"
            },
            new MatchRecordEvent
            {
                Sequence = 2, SourceCommandSeq = 1, Round = 1, Phase = "ActionPhase", PlayerSide = "P1",
                EventType = "elemental_reaction_triggered", PrimaryCardId = 1104, ReactionType = "Melt", TargetCharacterCardId = 1310, PayloadJson = "{}"
            }
        };

        var created = await svc.CreateAsync(record, events);
        Assert.Equal(1, created.ConcurrencyVersion);
        Assert.Equal(2, created.Events.Count);

        var loaded = await svc.GetByIdAsync(created.Id);
        Assert.NotNull(loaded);
        Assert.Equal([1, 2], loaded.Events.Select(e => e.Sequence).ToArray());

        var byCard = await svc.QueryEventsByCardAsync(1104);
        Assert.Equal(2, byCard.Count);

        var byReaction = await svc.QueryEventsByReactionAsync("Melt");
        Assert.Single(byReaction);

        // Update replaces events and bumps concurrency version
        loaded.Status = "Completed";
        loaded.WinnerSide = "P1";
        var updated = await svc.UpdateAsync(loaded, [events[0]], expectedConcurrencyVersion: 1);
        Assert.Equal(2, updated.ConcurrencyVersion);
        Assert.Single(updated.Events);

        // Stale update throws DbUpdateConcurrencyException
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() =>
            svc.UpdateAsync(loaded, [], expectedConcurrencyVersion: 1));

        // Delete removes match and events
        Assert.True(await svc.DeleteAsync(created.Id));
        Assert.Null(await svc.GetByIdAsync(created.Id));
        Assert.Empty(await db.MatchRecordEvents.ToListAsync());
    }

    [Fact]
    public async Task GameVersionProvider_UsesLatestRowOrFallsBackToConfig()
    {
        var dbName = Guid.NewGuid().ToString("N");
        await using var coreDb = CreateCoreDbContext(dbName);
        var opts = Options.Create(new MatchRecorderOptions { DefaultGameVersion = "current" });
        var provider = new GameVersionProvider(coreDb, opts);

        Assert.Equal("current", await provider.GetDefaultGameVersionAsync());

        coreDb.GameVersions.Add(new GameVersion
        {
            VersionNumber = "7.1",
            ReleaseDate = new DateTimeOffset(2026, 10, 1, 0, 0, 0, TimeSpan.Zero)
        });
        coreDb.GameVersions.Add(new GameVersion
        {
            VersionNumber = "7.2",
            ReleaseDate = new DateTimeOffset(2026, 11, 15, 0, 0, 0, TimeSpan.Zero)
        });
        await coreDb.SaveChangesAsync();

        Assert.Equal("7.2", await provider.GetDefaultGameVersionAsync());
    }
}
