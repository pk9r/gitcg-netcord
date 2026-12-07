namespace GitcgSharp.Shared.ImageCreators.CardStats.Abstractions;

public record CardStatRenderItem(
    int Id,
    string Name,
    string CardType,
    string IconUrl,
    int UseCount,
    int Proficiency,
    float WinRate
);

public record SnapshotTrendPoint(
    string Label,
    DateTimeOffset Timestamp,
    int TotalGames,
    int TotalWins,
    float WinRate
);

public record CardStatsRenderData(
    string Nickname,
    string Uid,
    string PeriodDescription,
    int TotalGames,
    int TotalWins,
    float OverallWinRate,
    int MinUseCountThreshold,
    bool IsPercentThreshold,
    string MinUseCountInput,
    IReadOnlyList<CardStatRenderItem> BestWinRateCharacters,
    IReadOnlyList<CardStatRenderItem> LowestWinRateCharacters,
    IReadOnlyList<CardStatRenderItem> TopUseCharacters,
    IReadOnlyList<CardStatRenderItem> TopUseActions,
    IReadOnlyList<CardStatRenderItem> UsedCharacters,
    IReadOnlyList<SnapshotTrendPoint> SnapshotTrend,
    bool IsIntervalTrend = false
);
