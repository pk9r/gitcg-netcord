using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.MainApp.Infrastructure;
using HoyolabHttpClient.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace GitcgNetCord.MainApp.Tests;

public class DevStatsSeederTests
{
    [Fact]
    public async Task SeedAsync_IsIdempotentAcrossRepeatedRuns()
    {
        var dbOptions = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"dev-seed-{Guid.NewGuid()}")
            .Options;

        await using var dbContext = new AppDbContext(dbOptions);
        var fixedNow = new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);
        var seeder = new DevStatsSeeder(dbContext, new FixedTimeProvider(fixedNow));
        var mockOptions = new HoyolabMockOptions();

        var first = await seeder.SeedAsync(DevStatsSeeder.OfflineDevelopmentPlaceholderDiscordUserId, mockOptions);
        var second = await seeder.SeedAsync(DevStatsSeeder.OfflineDevelopmentPlaceholderDiscordUserId, mockOptions);

        Assert.Equal(3, first.GameVersionsAdded);
        Assert.Equal(15, first.CardSnapshotsAdded);
        Assert.Equal(30, first.TrackedMatchesAdded);

        Assert.Equal(0, second.GameVersionsAdded);
        Assert.Equal(0, second.CardSnapshotsAdded);
        Assert.Equal(0, second.TrackedMatchesAdded);

        Assert.Equal(1, await dbContext.DiscordUsers.CountAsync());
        Assert.Equal(1, await dbContext.HoyolabAccounts.CountAsync());
        Assert.Equal(1, await dbContext.ActiveHoyolabAccounts.CountAsync());
        Assert.Equal(3, await dbContext.GameVersions.CountAsync());
        Assert.Equal(15, await dbContext.CardSnapshots.CountAsync());
        Assert.Equal(30, await dbContext.TrackedMatches.CountAsync());
        Assert.Contains(await dbContext.CardSnapshots.ToListAsync(), x => x.SnapshotType == SnapshotType.GameVersion);
        Assert.Contains(await dbContext.CardSnapshots.ToListAsync(), x => x.SnapshotType == SnapshotType.Daily);
        Assert.Contains(await dbContext.CardSnapshots.ToListAsync(), x => x.SnapshotType == SnapshotType.UserCustom);
    }

    [Fact]
    public async Task ResolveTargetDiscordUserIdAsync_UsesOfflinePlaceholderInDevelopment()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>())
            .Build();
        var env = new TestHostEnvironment(Environments.Development);

        var resolved = await DevStatsSeeder.ResolveTargetDiscordUserIdAsync([], config, env);

        Assert.Equal(DevStatsSeeder.OfflineDevelopmentPlaceholderDiscordUserId, resolved);
    }

    [Fact]
    public async Task ResolveTargetDiscordUserIdAsync_PrefersCliOverrideOverConfig()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DevSeed:DiscordUserId"] = "222222222222222222"
            })
            .Build();
        var env = new TestHostEnvironment(Environments.Staging);

        var resolved = await DevStatsSeeder.ResolveTargetDiscordUserIdAsync(
            ["--seed", "--discord-user-id", "333333333333333333"],
            config,
            env
        );

        Assert.Equal(333333333333333333UL, resolved);
    }

    [Fact]
    public async Task ResolveTargetDiscordUserIdAsync_OutsideDevelopmentWithoutIdOrToken_ThrowsInvalidOperationException()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>())
            .Build();
        var env = new TestHostEnvironment(Environments.Staging);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            DevStatsSeeder.ResolveTargetDiscordUserIdAsync(["--seed"], config, env)
        );
    }

    [Fact]
    public async Task RunSeedAsync_InProduction_ReturnsNonZeroExitCode()
    {
        var exitCode = await MainAppHost.RunSeedAsync(["--seed", "--environment=Production"]);

        Assert.Equal(1, exitCode);
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class TestHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "GitcgNetCord.MainApp.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
