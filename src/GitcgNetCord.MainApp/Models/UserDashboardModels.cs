using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Enums;

namespace GitcgNetCord.MainApp.Models;

public enum UserDashboardView
{
    Overview = 0,
    Accounts = 1,
    Snapshots = 2,
    MatchTracking = 3,
    Lookup = 4
}

public record DashboardAccountItem(
    Guid Id,
    string GameRoleId,
    string Region,
    bool IsDailySnapshotEnabled,
    DateOnly? LastDailyCheckDate,
    bool IsMatchTrackingEnabled
);

public record DashboardSnapshotItem(
    string Name,
    SnapshotType SnapshotType,
    DateTimeOffset CreatedAt,
    int TotalGames,
    int TotalWins
);

public record DashboardReportDestinationItem(
    int SubscriptionId,
    ulong ThreadOrChannelId,
    ulong GuildId,
    DateTimeOffset CreatedAt
)
{
    public bool IsDirectMessage => GuildId == 0;
}

public record DashboardMatchDestinationItem(
    int DestinationRecordId,
    ulong DestinationId,
    ulong GuildId,
    MatchTrackingDestinationType DestinationType,
    DateTimeOffset CreatedAt
)
{
    public bool IsDirectMessage => GuildId == 0 || DestinationType == MatchTrackingDestinationType.DirectMessage;
}

public record DashboardApprovedChannelItem(
    ulong ChannelId,
    ulong GuildId
);

public record DashboardLastMatchInfo(
    DateTimeOffset MatchTimeUtc,
    bool IsWin,
    string MatchType
);

public record DashboardSuggestedGuildItem(
    ulong GuildId,
    string InviteUrl,
    int MatchChannelCount,
    int ReportChannelCount
);

public record UserDashboardState(
    ulong DiscordUserId,
    ulong? GuildId,
    ulong? ChannelId,
    IReadOnlyList<DashboardAccountItem> Accounts,
    DashboardAccountItem? ActiveAccount,
    int DailySnapshotCount,
    int CustomSnapshotCount,
    int VersionSnapshotCount,
    IReadOnlyList<DashboardSnapshotItem> RecentSnapshots,
    IReadOnlyList<DashboardReportDestinationItem> ReportDestinations,
    IReadOnlyList<DashboardMatchDestinationItem> MatchDestinations,
    int TotalTrackedMatches,
    int IncludedTrackedMatches,
    DashboardLastMatchInfo? LastMatch,
    IReadOnlyList<DashboardApprovedChannelItem> ApprovedReportChannels,
    IReadOnlyList<DashboardApprovedChannelItem> ApprovedMatchChannels,
    IReadOnlyList<DashboardSuggestedGuildItem> SuggestedCommunityGuilds,
    string? PreferredLocale = null
)
{
    public bool IsInGuild => GuildId is > 0;
    public int TotalSnapshotCount => DailySnapshotCount + CustomSnapshotCount + VersionSnapshotCount;
}
