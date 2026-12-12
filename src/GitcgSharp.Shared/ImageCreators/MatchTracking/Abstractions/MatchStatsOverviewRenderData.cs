namespace GitcgSharp.Shared.ImageCreators.MatchTracking.Abstractions;

public record MatchStatsModeItem(
    string MatchType,
    int Games,
    int Wins,
    float WinRate
);

public record MatchStatsLineupItem(
    IReadOnlyList<MatchCardCharacterItem> Characters,
    int Games,
    int Wins,
    float WinRate
);

public record MatchStatsOverviewRenderData(
    string Uid,
    string Region,
    string ScopeText,
    int TotalGames,
    int TotalWins,
    int TotalLosses,
    float OverallWinRate,
    bool IsCurrentWinStreak,
    int CurrentStreakCount,
    int BestWinStreak,
    int WorstLossStreak,
    IReadOnlyList<bool> RecentResults,
    IReadOnlyList<MatchStatsModeItem> ModeStats,
    IReadOnlyList<MatchStatsLineupItem> TopLineups
);
