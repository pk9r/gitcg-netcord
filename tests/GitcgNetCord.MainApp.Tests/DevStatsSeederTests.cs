using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Infrastructure;
using HoyolabHttpClient.Configuration;
using HoyolabHttpClient.Mock;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace GitcgNetCord.MainApp.Tests;

public class DevStatsSeederTests
{
    private sealed class StubHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "GitcgNetCord.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private static AppDbContext CreateInMemoryDbContext(string name)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(name)
            .Options;
        return new AppDbContext(options);
    }

    private static DevStatsSeeder CreateSeeder(
        AppDbContext dbContext,
        string environmentName,
        IDictionary<string, string?>? configValues = null,
        Func<string, CancellationToken, Task<ulong?>>? ownerResolver = null,
        DateTimeOffset? fixedNow = null)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(configValues ?? new Dictionary<string, string?>())
            .Build();

        var mockOptions = Options.Create(new HoyolabMockOptions
        {
            Enabled = true,
            MockToken = "dev-mock-token",
            MockHoyolabUserId = "900000001",
            MockGameRoleId = "800000001",
            MockRegion = "os_asia",
            MockNickname = "Traveler"
        });

        return new DevStatsSeeder(
            dbContext,
            new StubHostEnvironment(environmentName),
            config,
            mockOptions,
            NullLogger<DevStatsSeeder>.Instance,
            new FixedTimeProvider(fixedNow ?? new DateTimeOffset(2026, 12, 12, 12, 0, 0, TimeSpan.Zero)),
            ownerResolver ?? ((_, _) => Task.FromResult<ulong?>(null))
        );
    }

    [Fact]
    public async Task SeedAsync_InProduction_ThrowsAndWritesNothing()
    {
        await using var db = CreateInMemoryDbContext($"SeedProd_{Guid.NewGuid()}");
        var seeder = CreateSeeder(db, Environments.Production);

        await Assert.ThrowsAsync<InvalidOperationException>(() => seeder.SeedAsync(123456789UL));

        Assert.Empty(db.DiscordUsers);
        Assert.Empty(db.HoyolabAccounts);
        Assert.Empty(db.GameVersions);
        Assert.Empty(db.CardSnapshots);
        Assert.Empty(db.TrackedMatches);
    }

    [Fact]
    public async Task SeedAsync_RepeatedExecution_IsIdempotentAndProducesPositiveDeltas()
    {
        await using var db = CreateInMemoryDbContext($"SeedIdempotent_{Guid.NewGuid()}");
        var seeder = CreateSeeder(db, Environments.Development);

        var first = await seeder.SeedAsync(explicitDiscordUserId: 222333444555666777UL);
        var second = await seeder.SeedAsync(explicitDiscordUserId: 222333444555666777UL);

        Assert.Equal(222333444555666777UL, first.DiscordUserId);
        Assert.Equal(first.DiscordUserId, second.DiscordUserId);

        Assert.Single(db.DiscordUsers);
        var account = Assert.Single(db.HoyolabAccounts);
        Assert.True(account.IsDailySnapshotEnabled);
        Assert.True(account.IsMatchTrackingEnabled);
        Assert.Equal("dev-mock-token", account.Token);

        var active = Assert.Single(db.ActiveHoyolabAccounts);
        Assert.Equal(account.Id, active.HoyolabAccountId);

        Assert.Equal(3, await db.GameVersions.CountAsync());
        Assert.Equal(3, await db.CardSnapshots.CountAsync(x => x.SnapshotType == SnapshotType.GameVersion));
        Assert.Equal(14, await db.CardSnapshots.CountAsync(x => x.SnapshotType == SnapshotType.Daily));
        Assert.Equal(1, await db.CardSnapshots.CountAsync(x => x.SnapshotType == SnapshotType.UserCustom));
        Assert.Equal(30, await db.TrackedMatches.CountAsync());

        // Verify all snapshots remain strictly below HoyolabMock live CardList counts
        var liveCardList = HoyolabMockDatasetBuilder.BuildGcgCardListResponse(new HoyolabMockOptions()).Data!.CardList;
        var snapshots = await db.CardSnapshots.ToListAsync();
        var calculator = new CardStatsCalculator();

        foreach (var snapshot in snapshots)
        {
            foreach (var card in liveCardList)
            {
                Assert.True(snapshot.CardData.TryGetValue(card.Id, out var summary));
                Assert.True(summary.UseCount < card.UseCount, $"Snapshot '{snapshot.Name}' card {card.Id} UseCount {summary.UseCount} must be < live {card.UseCount}");
                if (card.Proficiency > 0)
                {
                    Assert.True(summary.Proficiency < card.Proficiency, $"Snapshot '{snapshot.Name}' card {card.Id} Proficiency {summary.Proficiency} must be < live {card.Proficiency}");
                }
            }

            var delta = calculator.Calculate(liveCardList, snapshot.CardData, null);
            Assert.True(delta.TotalGames > 0);
            Assert.NotEmpty(delta.TopUseCharacters);
            Assert.NotEmpty(delta.TopUseActions);
        }
    }

    [Fact]
    public async Task ResolveTargetDiscordUserIdAsync_RespectsPrecedenceOrder()
    {
        await using var db = CreateInMemoryDbContext($"SeedResolve_{Guid.NewGuid()}");

        // 1. Explicit CLI argument takes precedence over config and bot owner
        var seeder1 = CreateSeeder(
            db,
            Environments.Staging,
            new Dictionary<string, string?>
            {
                ["DevSeed:DiscordUserId"] = "555555555555555555",
                ["Discord:Token"] = "bot.token"
            },
            (_, _) => Task.FromResult<ulong?>(999999999999999999UL)
        );
        Assert.Equal(111111111111111111UL, await seeder1.ResolveTargetDiscordUserIdAsync(111111111111111111UL));

        // 2. Config value takes precedence over bot owner when explicit is null
        Assert.Equal(555555555555555555UL, await seeder1.ResolveTargetDiscordUserIdAsync(null));

        // 3. Bot owner via Discord REST when no explicit/config ID is present
        var seeder2 = CreateSeeder(
            db,
            Environments.Staging,
            new Dictionary<string, string?>
            {
                ["Discord:Token"] = "bot.token"
            },
            (_, _) => Task.FromResult<ulong?>(999999999999999999UL)
        );
        Assert.Equal(999999999999999999UL, await seeder2.ResolveTargetDiscordUserIdAsync(null));

        // 4. Offline Development fallback when token and explicit ID are absent
        var seeder3 = CreateSeeder(db, Environments.Development);
        Assert.Equal(DevStatsSeeder.OfflineFallbackDiscordUserId, await seeder3.ResolveTargetDiscordUserIdAsync(null));

        // 5. Staging without explicit ID or token fails fast
        var seeder4 = CreateSeeder(db, Environments.Staging);
        await Assert.ThrowsAsync<InvalidOperationException>(() => seeder4.ResolveTargetDiscordUserIdAsync(null));
    }

    [Fact]
    public async Task MainAppHost_SeedCli_WorksInDevelopmentAndBlocksProduction()
    {
        var prodExitCode = await MainAppHost.RunSeedAsync(
            ["--seed", "--environment", Environments.Production],
            useExternalBackingServices: false
        );
        Assert.Equal(1, prodExitCode);

        var dbName = $"MainSeedCli_{Guid.NewGuid()}";
        var devExitCode = await MainAppHost.RunSeedAsync(
            ["--seed", "--environment", Environments.Development, "--discord-user-id", "777888999000111222"],
            builder =>
            {
                builder.Services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(dbName));
            },
            useExternalBackingServices: false
        );
        Assert.Equal(0, devExitCode);

        var prevAspNetEnv = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
        var prevDotNetEnv = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");
        try
        {
            Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", null);
            Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", Environments.Development);
            var envVarExitCode = await MainAppHost.RunSeedAsync(
                ["--seed", "--discord-user-id", "777888999000111223"],
                builder =>
                {
                    builder.Services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(dbName));
                },
                useExternalBackingServices: false
            );
            Assert.Equal(0, envVarExitCode);
        }
        finally
        {
            Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", prevAspNetEnv);
            Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", prevDotNetEnv);
        }

        await using var verifyDb = CreateInMemoryDbContext(dbName);
        Assert.Single(verifyDb.DiscordUsers, u => u.Id == 777888999000111222UL);
        Assert.Equal(30, await verifyDb.TrackedMatches.CountAsync());
    }

    [Fact]
    public void MainAppHost_NormalStartupWithoutSeed_LeavesDatabaseEmpty()
    {
        var dbName = $"MainNormalStartup_{Guid.NewGuid()}";
        using var app = MainAppHost.Build(
            ["--environment", Environments.Development],
            builder =>
            {
                builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Discord:Token"] = "",
                    ["Token"] = "",
                    ["Discord:AllowHeadlessInDevelopment"] = "true"
                });
                builder.Services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(dbName));
            },
            useExternalBackingServices: false
        );

        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Empty(db.DiscordUsers);
        Assert.Empty(db.HoyolabAccounts);
        Assert.Empty(db.GameVersions);
        Assert.Empty(db.CardSnapshots);
        Assert.Empty(db.TrackedMatches);
    }
}
