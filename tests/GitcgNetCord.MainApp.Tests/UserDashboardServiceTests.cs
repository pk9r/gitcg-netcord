using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Enums;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.MainApp.Entities.Repositories;
using GitcgNetCord.MainApp.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GitcgNetCord.MainApp.Tests;

public class UserDashboardServiceTests
{
    private static AppDbContext CreateInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"UserDashboardDb_{Guid.NewGuid()}")
            .Options;
        return new AppDbContext(options);
    }

    [Fact]
    public async Task GetDashboardStateAsync_UnlinkedUserInDm_ReturnsEmptyState()
    {
        await using var db = CreateInMemoryDbContext();
        await db.DiscordDailyReportChannels.AddAsync(new DiscordDailyReportChannel { Id = 100UL, GuildId = 555UL });
        await db.SaveChangesAsync();

        var service = new UserDashboardService(db);
        var state = await service.GetDashboardStateAsync(discordUserId: 42UL, guildId: null, channelId: 999UL);

        Assert.Equal(42UL, state.DiscordUserId);
        Assert.False(state.IsInGuild);
        Assert.Empty(state.Accounts);
        Assert.Null(state.ActiveAccount);
        Assert.Equal(0, state.TotalSnapshotCount);
        Assert.Empty(state.RecentSnapshots);
        Assert.Empty(state.ReportDestinations);
        Assert.Empty(state.MatchDestinations);
        Assert.Equal(0, state.TotalTrackedMatches);
        Assert.Null(state.LastMatch);
        Assert.Empty(state.ApprovedReportChannels);
        Assert.Empty(state.ApprovedMatchChannels);
    }

    [Fact]
    public async Task GetDashboardStateAsync_MultiAccountAndGuildContext_AggregatesActiveAccountAndGuildChannels()
    {
        await using var db = CreateInMemoryDbContext();
        const ulong userId = 1001UL;
        const ulong guildId = 2002UL;
        const ulong otherGuildId = 3003UL;

        var acc1 = new HoyolabAccount
        {
            Id = Guid.NewGuid(),
            DiscordUserId = userId,
            HoyolabUserId = "111",
            Token = "tok1",
            GameRoleId = "800000001",
            Region = "os_asia",
            IsDailySnapshotEnabled = true,
            LastDailyCheckDate = new DateOnly(2026, 12, 7),
            IsMatchTrackingEnabled = true
        };
        var acc2 = new HoyolabAccount
        {
            Id = Guid.NewGuid(),
            DiscordUserId = userId,
            HoyolabUserId = "222",
            Token = "tok2",
            GameRoleId = "800000002",
            Region = "os_usa"
        };
        var deletedAcc = new HoyolabAccount
        {
            Id = Guid.NewGuid(),
            DiscordUserId = userId,
            HoyolabUserId = "333",
            Token = "tok3",
            GameRoleId = "800000003",
            Region = "os_euro",
            IsDeleted = true
        };

        await db.DiscordUsers.AddAsync(new DiscordUser { Id = userId });
        await db.HoyolabAccounts.AddRangeAsync(acc1, acc2, deletedAcc);
        await db.ActiveHoyolabAccounts.AddAsync(new ActiveHoyolabAccount
        {
            DiscordUserId = userId,
            HoyolabAccountId = acc1.Id
        });

        var now = DateTimeOffset.UtcNow;
        await db.CardSnapshots.AddRangeAsync(
            new CardSnapshot
            {
                Id = Guid.NewGuid(),
                GameUid = acc1.GameRoleId,
                Region = acc1.Region,
                DiscordUserId = null,
                Name = "daily-20261206",
                SnapshotType = SnapshotType.Daily,
                CreatedAt = now.AddDays(-1),
                TotalGames = 10,
                TotalWins = 6
            },
            new CardSnapshot
            {
                Id = Guid.NewGuid(),
                GameUid = acc1.GameRoleId,
                Region = acc1.Region,
                DiscordUserId = null,
                Name = "5.3",
                SnapshotType = SnapshotType.GameVersion,
                CreatedAt = now.AddDays(-5),
                TotalGames = 5,
                TotalWins = 3
            },
            new CardSnapshot
            {
                Id = Guid.NewGuid(),
                GameUid = acc1.GameRoleId,
                Region = acc1.Region,
                DiscordUserId = userId,
                Name = "pre-cup",
                SnapshotType = SnapshotType.UserCustom,
                CreatedAt = now.AddHours(-2),
                TotalGames = 12,
                TotalWins = 8
            },
            new CardSnapshot
            {
                Id = Guid.NewGuid(),
                GameUid = acc1.GameRoleId,
                Region = acc1.Region,
                DiscordUserId = 9999UL,
                Name = "other-user-custom",
                SnapshotType = SnapshotType.UserCustom,
                CreatedAt = now.AddHours(-1),
                TotalGames = 13,
                TotalWins = 9
            },
            new CardSnapshot
            {
                Id = Guid.NewGuid(),
                GameUid = acc2.GameRoleId,
                Region = acc2.Region,
                DiscordUserId = userId,
                Name = "other-acc-snap",
                SnapshotType = SnapshotType.UserCustom,
                CreatedAt = now,
                TotalGames = 1,
                TotalWins = 1
            }
        );

        await db.DiscordDailyReportThreads.AddRangeAsync(
            new DiscordDailyReportThread
            {
                ThreadId = 9001UL,
                GuildId = 0,
                DiscordUserId = userId,
                HoyolabAccountId = acc1.Id,
                IsEnabled = true
            },
            new DiscordDailyReportThread
            {
                ThreadId = 9002UL,
                GuildId = guildId,
                DiscordUserId = userId,
                HoyolabAccountId = acc1.Id,
                IsEnabled = false
            }
        );

        await db.MatchTrackingDestinations.AddRangeAsync(
            new MatchTrackingDestination
            {
                DestinationId = 8001UL,
                GuildId = guildId,
                DiscordUserId = userId,
                HoyolabAccountId = acc1.Id,
                DestinationType = MatchTrackingDestinationType.Channel,
                IsEnabled = true
            },
            new MatchTrackingDestination
            {
                DestinationId = 8002UL,
                GuildId = 0,
                DiscordUserId = userId,
                HoyolabAccountId = acc1.Id,
                DestinationType = MatchTrackingDestinationType.DirectMessage,
                IsEnabled = false
            }
        );

        await db.TrackedMatches.AddRangeAsync(
            new TrackedMatch
            {
                Id = Guid.NewGuid(),
                GameUid = acc1.GameRoleId,
                Region = acc1.Region,
                MatchType = "Matching Mode",
                MatchTimeUtc = now.AddHours(-3),
                IsWin = false,
                IsStatsIncluded = false
            },
            new TrackedMatch
            {
                Id = Guid.NewGuid(),
                GameUid = acc1.GameRoleId,
                Region = acc1.Region,
                MatchType = "Arena of Champions",
                MatchTimeUtc = now.AddMinutes(-15),
                IsWin = true,
                IsStatsIncluded = true
            }
        );

        await db.DiscordDailyReportChannels.AddRangeAsync(
            new DiscordDailyReportChannel { Id = 7001UL, GuildId = guildId },
            new DiscordDailyReportChannel { Id = 7002UL, GuildId = otherGuildId }
        );
        await db.DiscordMatchTrackingChannels.AddRangeAsync(
            new DiscordMatchTrackingChannel { Id = 7101UL, GuildId = guildId },
            new DiscordMatchTrackingChannel { Id = 7102UL, GuildId = otherGuildId }
        );

        await db.SaveChangesAsync();

        var service = new UserDashboardService(db);
        var state = await service.GetDashboardStateAsync(userId, guildId, channelId: 7101UL);

        Assert.True(state.IsInGuild);
        Assert.Equal(2, state.Accounts.Count);
        Assert.NotNull(state.ActiveAccount);
        Assert.Equal(acc1.Id, state.ActiveAccount.Id);
        Assert.Equal("800000001", state.ActiveAccount.GameRoleId);

        Assert.Equal(1, state.DailySnapshotCount);
        Assert.Equal(1, state.CustomSnapshotCount);
        Assert.Equal(1, state.VersionSnapshotCount);
        Assert.Equal(3, state.TotalSnapshotCount);
        Assert.Equal(2, state.RecentSnapshots.Count);
        Assert.Equal("pre-cup", state.RecentSnapshots[0].Name);
        Assert.Equal("5.3", state.RecentSnapshots[1].Name);

        Assert.Single(state.ReportDestinations);
        Assert.True(state.ReportDestinations[0].IsDirectMessage);

        Assert.Single(state.MatchDestinations);
        Assert.Equal(8001UL, state.MatchDestinations[0].DestinationId);

        Assert.Equal(2, state.TotalTrackedMatches);
        Assert.Equal(1, state.IncludedTrackedMatches);
        Assert.NotNull(state.LastMatch);
        Assert.True(state.LastMatch.IsWin);
        Assert.Equal("Arena of Champions", state.LastMatch.MatchType);

        Assert.Single(state.ApprovedReportChannels);
        Assert.Equal(7001UL, state.ApprovedReportChannels[0].ChannelId);
        Assert.Single(state.ApprovedMatchChannels);
        Assert.Equal(7101UL, state.ApprovedMatchChannels[0].ChannelId);
    }

    [Fact]
    public async Task GetDashboardStateAsync_DmOrUnconfiguredGuild_SuggestsValidCommunityGuilds()
    {
        await using var db = CreateInMemoryDbContext();
        const ulong validMatchGuild = 4001UL;
        const ulong validReportGuild = 4002UL;
        const ulong invalidUrlGuild = 4003UL;
        const ulong noChannelGuild = 4004UL;
        const ulong unconfiguredCurrentGuild = 4005UL;

        await db.DiscordGuildConfigs.AddRangeAsync(
            new DiscordGuildConfig { GuildId = validMatchGuild, InviteUrl = "https://discord.gg/match" },
            new DiscordGuildConfig { GuildId = validReportGuild, InviteUrl = "https://discord.gg/report" },
            new DiscordGuildConfig { GuildId = invalidUrlGuild, InviteUrl = "javascript:alert(1)" },
            new DiscordGuildConfig { GuildId = noChannelGuild, InviteUrl = "https://discord.gg/empty" },
            new DiscordGuildConfig { GuildId = unconfiguredCurrentGuild, InviteUrl = "https://discord.gg/self" }
        );

        await db.DiscordMatchTrackingChannels.AddRangeAsync(
            new DiscordMatchTrackingChannel { Id = 8101UL, GuildId = validMatchGuild },
            new DiscordMatchTrackingChannel { Id = 8102UL, GuildId = invalidUrlGuild }
        );
        await db.DiscordDailyReportChannels.AddAsync(
            new DiscordDailyReportChannel { Id = 8201UL, GuildId = validReportGuild }
        );
        await db.SaveChangesAsync();

        var service = new UserDashboardService(db);

        // DM context -> suggests validMatchGuild (ranked first because MatchChannelCount=1) and validReportGuild
        var dmState = await service.GetDashboardStateAsync(discordUserId: 99UL, guildId: null);
        Assert.Equal(2, dmState.SuggestedCommunityGuilds.Count);
        Assert.Equal(validMatchGuild, dmState.SuggestedCommunityGuilds[0].GuildId);
        Assert.Equal("https://discord.gg/match", dmState.SuggestedCommunityGuilds[0].InviteUrl);
        Assert.Equal(validReportGuild, dmState.SuggestedCommunityGuilds[1].GuildId);

        // Unconfigured guild context -> still suggests external valid guilds, excluding itself
        var guildState = await service.GetDashboardStateAsync(discordUserId: 99UL, guildId: unconfiguredCurrentGuild);
        Assert.Equal(2, guildState.SuggestedCommunityGuilds.Count);
        Assert.DoesNotContain(guildState.SuggestedCommunityGuilds, g => g.GuildId == unconfiguredCurrentGuild);

        // Configured guild context -> skips community suggestions
        var configuredState = await service.GetDashboardStateAsync(discordUserId: 99UL, guildId: validMatchGuild);
        Assert.Empty(configuredState.SuggestedCommunityGuilds);
    }

    [Fact]
    public void AddAppServices_RegistersUserDashboardService()
    {
        var services = new ServiceCollection();
        services.AddAppServices();

        Assert.Contains(services, d => d.ServiceType == typeof(UserDashboardService));
    }
}
