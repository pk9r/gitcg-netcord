using GitcgNetCord.MainApp.Configuration;
using GitcgNetCord.MainApp.Infrastructure;
using HoyolabHttpClient;
using HoyolabHttpClient.Responses.GameRecordCard;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Xunit;

namespace GitcgNetCord.MainApp.Tests;

public class HoyolabWebAuthSessionStoreTests
{
    private sealed class FakeTimeProvider(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan delta) => _now = _now.Add(delta);
    }

    private static (HoyolabWebAuthSessionStore Store, FakeTimeProvider Clock) CreateStore(
        HoyolabWebAuthOptions? options = null
    )
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 8, 0, 0, 0, TimeSpan.Zero));
        var cache = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
        var store = new HoyolabWebAuthSessionStore(
            cache,
            Options.Create(options ?? new HoyolabWebAuthOptions()),
            clock
        );
        return (store, clock);
    }

    [Fact]
    public async Task CreateGetAndConsumeSession_EnforcesSingleUseAndTtl()
    {
        var (store, clock) = CreateStore(new HoyolabWebAuthOptions { SessionTtlMinutes = 5 });

        var created = await store.CreateSessionAsync(123456UL, 999UL, "interaction-tok");

        Assert.False(string.IsNullOrWhiteSpace(created.SessionId));
        Assert.True(Guid.TryParse(created.DeviceId, out _));
        Assert.Equal(HoyolabWebAuthSessionState.PendingLogin, created.State);
        Assert.Equal(0, created.LoginAttempts);

        var fetched = await store.GetSessionAsync(created.SessionId);
        Assert.NotNull(fetched);
        Assert.Equal(123456UL, fetched.DiscordUserId);

        await store.ConsumeSessionAsync(created.SessionId);
        Assert.Null(await store.GetSessionAsync(created.SessionId));

        // Verify TTL expiration via FakeTimeProvider
        var second = await store.CreateSessionAsync(123456UL, 999UL, "interaction-tok-2");
        clock.Advance(TimeSpan.FromMinutes(6));
        Assert.Null(await store.GetSessionAsync(second.SessionId));
    }

    [Fact]
    public async Task TryIncrementSessionAttemptAsync_StopsAtMaxAttempts()
    {
        var (store, _) = CreateStore(new HoyolabWebAuthOptions { MaxLoginAttemptsPerSession = 2 });
        var session = await store.CreateSessionAsync(123UL, 456UL, "tok");

        var first = await store.TryIncrementSessionAttemptAsync(session.SessionId);
        Assert.True(first.Allowed);
        Assert.Equal(1, first.Session?.LoginAttempts);

        var second = await store.TryIncrementSessionAttemptAsync(session.SessionId);
        Assert.True(second.Allowed);
        Assert.Equal(2, second.Session?.LoginAttempts);

        var third = await store.TryIncrementSessionAttemptAsync(session.SessionId);
        Assert.False(third.Allowed);
    }

    [Fact]
    public async Task SetPendingCharacterSelectionAsync_StoresAuthorizeAndRecordsWithoutPassword()
    {
        var (store, _) = CreateStore();
        var session = await store.CreateSessionAsync(123UL, 456UL, "tok");
        var records = new List<GameRecord>
        {
            new() { GameId = 2, GameRoleId = "800111222", Nickname = "Aether", Level = 60, Region = "os_asia", RegionName = "Asia Server" },
            new() { GameId = 2, GameRoleId = "600333444", Nickname = "Lumine", Level = 55, Region = "os_usa", RegionName = "America Server" }
        };

        var updated = await store.SetPendingCharacterSelectionAsync(
            session.SessionId,
            new HoyolabAuthorize("hoyo1", "v2_token"),
            records
        );

        Assert.NotNull(updated);
        Assert.Equal(HoyolabWebAuthSessionState.PendingCharacterSelection, updated.State);
        Assert.Equal("hoyo1", updated.HoyolabUserId);
        Assert.Equal("v2_token", updated.Token);
        Assert.Equal(2, updated.GameRecords?.Count);

        var reloaded = await store.GetSessionAsync(session.SessionId);
        Assert.NotNull(reloaded);
        Assert.Equal(HoyolabWebAuthSessionState.PendingCharacterSelection, reloaded.State);
    }

    [Fact]
    public async Task CheckAndConsumeUserAttemptAsync_EnforcesRateLimitAndResetsAfterWindow()
    {
        var (store, clock) = CreateStore(new HoyolabWebAuthOptions
        {
            UserRateLimitMaxAttempts = 2,
            UserRateLimitWindowMinutes = 10
        });

        var r1 = await store.CheckAndConsumeUserAttemptAsync(555UL);
        Assert.True(r1.Allowed);
        Assert.Equal(1, r1.RemainingAttempts);

        var r2 = await store.CheckAndConsumeUserAttemptAsync(555UL);
        Assert.True(r2.Allowed);
        Assert.Equal(0, r2.RemainingAttempts);

        var r3 = await store.CheckAndConsumeUserAttemptAsync(555UL);
        Assert.False(r3.Allowed);
        Assert.NotNull(r3.RetryAfter);

        clock.Advance(TimeSpan.FromMinutes(11));

        var r4 = await store.CheckAndConsumeUserAttemptAsync(555UL);
        Assert.True(r4.Allowed);
        Assert.Equal(1, r4.RemainingAttempts);
    }
}
