using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.MainApp.Models;
using Microsoft.EntityFrameworkCore;

namespace GitcgNetCord.MainApp.Entities.Repositories;

/// <summary>
/// Aggregates read-only user state for the interactive /dashboard hub from PostgreSQL without calling HoYoLAB APIs.
/// </summary>
public class UserDashboardService(AppDbContext dbContext)
{
    public async Task<UserDashboardState> GetDashboardStateAsync(
        ulong discordUserId,
        ulong? guildId = null,
        ulong? channelId = null,
        CancellationToken cancellationToken = default
    )
    {
        var accounts = await dbContext.HoyolabAccounts
            .AsNoTracking()
            .Where(x => x.DiscordUserId == discordUserId)
            .OrderBy(x => x.GameRoleId)
            .Select(x => new DashboardAccountItem(
                x.Id,
                x.GameRoleId,
                x.Region,
                x.IsDailySnapshotEnabled,
                x.LastDailyCheckDate,
                x.IsMatchTrackingEnabled
            ))
            .ToListAsync(cancellationToken);

        var activeAccountId = await dbContext.ActiveHoyolabAccounts
            .AsNoTracking()
            .Where(x => x.DiscordUserId == discordUserId)
            .Select(x => x.HoyolabAccountId)
            .FirstOrDefaultAsync(cancellationToken);

        var activeAccount = activeAccountId.HasValue
            ? accounts.FirstOrDefault(x => x.Id == activeAccountId.Value)
            : null;

        var dailySnapshotCount = 0;
        var customSnapshotCount = 0;
        var versionSnapshotCount = 0;
        List<DashboardSnapshotItem> recentSnapshots = [];
        List<DashboardReportDestinationItem> reportDestinations = [];
        List<DashboardMatchDestinationItem> matchDestinations = [];
        var totalTrackedMatches = 0;
        var includedTrackedMatches = 0;
        DashboardLastMatchInfo? lastMatch = null;

        if (activeAccount != null)
        {
            var snapshotCounts = await dbContext.CardSnapshots
                .AsNoTracking()
                .Where(x => x.GameUid == activeAccount.GameRoleId &&
                            (x.SnapshotType != SnapshotType.UserCustom || x.DiscordUserId == discordUserId))
                .GroupBy(x => x.SnapshotType)
                .Select(g => new { Type = g.Key, Count = g.Count() })
                .ToListAsync(cancellationToken);

            foreach (var entry in snapshotCounts)
            {
                switch (entry.Type)
                {
                    case SnapshotType.Daily:
                        dailySnapshotCount = entry.Count;
                        break;
                    case SnapshotType.UserCustom:
                        customSnapshotCount = entry.Count;
                        break;
                    case SnapshotType.GameVersion:
                        versionSnapshotCount = entry.Count;
                        break;
                }
            }

            recentSnapshots = await dbContext.CardSnapshots
                .AsNoTracking()
                .Where(x => x.GameUid == activeAccount.GameRoleId &&
                            x.SnapshotType != SnapshotType.Daily &&
                            (x.SnapshotType != SnapshotType.UserCustom || x.DiscordUserId == discordUserId))
                .OrderByDescending(x => x.CreatedAt)
                .Take(10)
                .Select(x => new DashboardSnapshotItem(
                    x.Name,
                    x.SnapshotType,
                    x.CreatedAt,
                    x.TotalGames,
                    x.TotalWins
                ))
                .ToListAsync(cancellationToken);

            reportDestinations = await dbContext.DiscordDailyReportThreads
                .AsNoTracking()
                .Where(x => x.HoyolabAccountId == activeAccount.Id && x.IsEnabled)
                .OrderBy(x => x.GuildId)
                .ThenBy(x => x.ThreadId)
                .Select(x => new DashboardReportDestinationItem(
                    x.Id,
                    x.ThreadId,
                    x.GuildId,
                    x.CreatedAt
                ))
                .ToListAsync(cancellationToken);

            matchDestinations = await dbContext.MatchTrackingDestinations
                .AsNoTracking()
                .Where(x => x.HoyolabAccountId == activeAccount.Id && x.IsEnabled)
                .OrderBy(x => x.GuildId)
                .ThenBy(x => x.DestinationId)
                .Select(x => new DashboardMatchDestinationItem(
                    x.Id,
                    x.DestinationId,
                    x.GuildId,
                    x.DestinationType,
                    x.CreatedAt
                ))
                .ToListAsync(cancellationToken);

            totalTrackedMatches = await dbContext.TrackedMatches
                .AsNoTracking()
                .CountAsync(x => x.GameUid == activeAccount.GameRoleId, cancellationToken);

            includedTrackedMatches = totalTrackedMatches == 0
                ? 0
                : await dbContext.TrackedMatches
                    .AsNoTracking()
                    .CountAsync(x => x.GameUid == activeAccount.GameRoleId && x.IsStatsIncluded, cancellationToken);

            lastMatch = await dbContext.TrackedMatches
                .AsNoTracking()
                .Where(x => x.GameUid == activeAccount.GameRoleId)
                .OrderByDescending(x => x.MatchTimeUtc)
                .Select(x => new DashboardLastMatchInfo(
                    x.MatchTimeUtc,
                    x.IsWin,
                    x.MatchType
                ))
                .FirstOrDefaultAsync(cancellationToken);
        }

        List<DashboardApprovedChannelItem> approvedReportChannels = [];
        List<DashboardApprovedChannelItem> approvedMatchChannels = [];

        if (guildId is > 0)
        {
            approvedReportChannels = await dbContext.DiscordDailyReportChannels
                .AsNoTracking()
                .Where(x => x.GuildId == guildId.Value)
                .OrderBy(x => x.CreatedAt)
                .Select(x => new DashboardApprovedChannelItem(x.Id, x.GuildId))
                .ToListAsync(cancellationToken);

            approvedMatchChannels = await dbContext.DiscordMatchTrackingChannels
                .AsNoTracking()
                .Where(x => x.GuildId == guildId.Value)
                .OrderBy(x => x.CreatedAt)
                .Select(x => new DashboardApprovedChannelItem(x.Id, x.GuildId))
                .ToListAsync(cancellationToken);
        }

        List<DashboardSuggestedGuildItem> suggestedCommunityGuilds = [];
        if (approvedReportChannels.Count == 0 && approvedMatchChannels.Count == 0)
        {
            var excludeGuildId = guildId is > 0 ? guildId.Value : (ulong?)null;
            var candidateGuilds = await dbContext.DiscordGuildConfigs
                .AsNoTracking()
                .Where(c => c.InviteUrl != null && c.InviteUrl != "" &&
                            (!excludeGuildId.HasValue || c.GuildId != excludeGuildId.Value) &&
                            (dbContext.DiscordMatchTrackingChannels.Any(m => m.GuildId == c.GuildId) ||
                             dbContext.DiscordDailyReportChannels.Any(r => r.GuildId == c.GuildId)))
                .Select(c => new
                {
                    c.GuildId,
                    InviteUrl = c.InviteUrl!,
                    MatchChannelCount = dbContext.DiscordMatchTrackingChannels.Count(m => m.GuildId == c.GuildId),
                    ReportChannelCount = dbContext.DiscordDailyReportChannels.Count(r => r.GuildId == c.GuildId)
                })
                .OrderByDescending(x => x.MatchChannelCount)
                .ThenByDescending(x => x.ReportChannelCount)
                .ThenBy(x => x.GuildId)
                .Take(10)
                .ToListAsync(cancellationToken);

            suggestedCommunityGuilds = candidateGuilds
                .Select(x => new
                {
                    x.GuildId,
                    TrimmedUrl = x.InviteUrl.Trim(),
                    x.MatchChannelCount,
                    x.ReportChannelCount
                })
                .Where(x => Uri.TryCreate(x.TrimmedUrl, UriKind.Absolute, out var uri) &&
                            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
                .Take(3)
                .Select(x => new DashboardSuggestedGuildItem(
                    x.GuildId,
                    x.TrimmedUrl,
                    x.MatchChannelCount,
                    x.ReportChannelCount
                ))
                .ToList();
        }

        var preferredLocale = await dbContext.DiscordUsers
            .AsNoTracking()
            .Where(x => x.Id == discordUserId)
            .Select(x => x.PreferredLocale)
            .FirstOrDefaultAsync(cancellationToken);

        return new UserDashboardState(
            DiscordUserId: discordUserId,
            GuildId: guildId,
            ChannelId: channelId,
            Accounts: accounts,
            ActiveAccount: activeAccount,
            DailySnapshotCount: dailySnapshotCount,
            CustomSnapshotCount: customSnapshotCount,
            VersionSnapshotCount: versionSnapshotCount,
            RecentSnapshots: recentSnapshots,
            ReportDestinations: reportDestinations,
            MatchDestinations: matchDestinations,
            TotalTrackedMatches: totalTrackedMatches,
            IncludedTrackedMatches: includedTrackedMatches,
            LastMatch: lastMatch,
            ApprovedReportChannels: approvedReportChannels,
            ApprovedMatchChannels: approvedMatchChannels,
            SuggestedCommunityGuilds: suggestedCommunityGuilds,
            PreferredLocale: preferredLocale
        );
    }
}
