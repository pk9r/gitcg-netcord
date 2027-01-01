using GitcgNetCord.MainApp.Configuration;
using GitcgNetCord.MainApp.Infrastructure.MatchRecorder;
using Microsoft.Extensions.Options;
using Xunit;

namespace GitcgNetCord.MainApp.Tests.MatchRecorder;

public sealed class MatchRecorderOperatorAuthServiceTests
{
    private sealed class FakeTimeProvider(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan delta) => _now = _now.Add(delta);
    }

    [Fact]
    public void TryUnlock_WhenTokenNotConfigured_FailsClosed()
    {
        var svc = new MatchRecorderOperatorAuthService(Options.Create(new MatchRecorderOptions
        {
            OperatorToken = null
        }));

        Assert.False(svc.IsConfigured);
        var res = svc.TryUnlock("anything");
        Assert.False(res.Succeeded);
        Assert.False(svc.IsUnlocked);
    }

    [Fact]
    public void TryUnlock_ValidToken_IsScopedPerCircuitAndLockClears()
    {
        var opts = Options.Create(new MatchRecorderOptions
        {
            OperatorToken = "super-secret-token"
        });
        var circuitA = new MatchRecorderOperatorAuthService(opts);
        var circuitB = new MatchRecorderOperatorAuthService(opts);

        Assert.True(circuitA.IsConfigured);
        Assert.True(circuitA.TryUnlock("super-secret-token").Succeeded);
        Assert.True(circuitA.IsUnlocked);
        Assert.False(circuitB.IsUnlocked);

        circuitA.Lock();
        Assert.False(circuitA.IsUnlocked);
    }

    [Fact]
    public void TryUnlock_RepeatedFailures_LockOutThenRecoverAfterWindow()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var svc = new MatchRecorderOperatorAuthService(Options.Create(new MatchRecorderOptions
        {
            OperatorToken = "correct-token",
            MaxFailedTokenAttempts = 3,
            TokenLockoutMinutes = 5
        }), clock);

        Assert.False(svc.TryUnlock("wrong-1").Succeeded);
        Assert.False(svc.TryUnlock("wrong-2").Succeeded);
        var third = svc.TryUnlock("wrong-3");
        Assert.False(third.Succeeded);
        Assert.True(third.IsLockedOut);
        Assert.NotNull(svc.LockoutUntilUtc);

        // Even the correct token is rejected while locked out
        var duringLockout = svc.TryUnlock("correct-token");
        Assert.False(duringLockout.Succeeded);
        Assert.True(duringLockout.IsLockedOut);

        // After lockout window expires, unlock succeeds
        clock.Advance(TimeSpan.FromMinutes(6));
        Assert.Null(svc.LockoutUntilUtc);
        Assert.True(svc.TryUnlock("correct-token").Succeeded);
        Assert.True(svc.IsUnlocked);
    }
}
