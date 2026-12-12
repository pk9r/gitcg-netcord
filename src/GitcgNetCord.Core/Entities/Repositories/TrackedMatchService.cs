using SharedUtils;
using System.Globalization;
using GitcgNetCord.Core.Infrastructure;
using HoyolabHttpClient.Responses.GcgBasicInfo;
using Microsoft.EntityFrameworkCore;

namespace GitcgNetCord.Core.Entities.Repositories;

public record ToggleMatchStatsResult(
    bool Found,
    bool Authorized,
    bool IsWhitelisted,
    TrackedMatch? Match,
    bool IsToggleable = true
);

public record MatchNotificationContext(
    bool IsCurrentWinStreak,
    int CurrentStreakCount,
    int TodayWins,
    int TodayLosses
);

public record CharacterTrackedStat(
    int CardId,
    int Games,
    int Wins,
    float WinRate
);

public record LineupTrackedStat(
    IReadOnlyList<int> CardIds,
    int Games,
    int Wins,
    float WinRate
);

public record ModeTrackedStat(
    string MatchType,
    int Games,
    int Wins,
    float WinRate
);

public record OpponentTrackedStat(
    string Name,
    int Games,
    int Wins,
    float WinRate
);

public record MatchFormSummary(
    bool IsCurrentWinStreak,
    int CurrentStreakCount,
    int BestWinStreak,
    int WorstLossStreak,
    IReadOnlyList<bool> RecentResults
);

public readonly record struct MinGamesRule(
    int FixedCount,
    float? Percentage,
    string NormalizedInput
)
{
    public bool IsPercentage => Percentage.HasValue;

    public int ResolveThreshold(int totalGames)
    {
        if (!Percentage.HasValue)
            return FixedCount;

        if (Percentage.Value <= 0f || totalGames <= 0)
            return 0;

        return Math.Max(1, (int)(totalGames * Percentage.Value / 100f));
    }
}

public record TrackedMatchStatsSummary(
    int TotalGames,
    int TotalWins,
    int TotalLosses,
    float OverallWinRate,
    IReadOnlyList<CharacterTrackedStat> CharacterStats,
    int MinGamesThreshold = 3,
    bool IsPercentThreshold = false,
    string MinGamesInput = "3",
    MatchFormSummary? Form = null,
    IReadOnlyList<ModeTrackedStat>? ModeStats = null,
    IReadOnlyList<LineupTrackedStat>? SelfLineupStats = null,
    IReadOnlyList<LineupTrackedStat>? BestWinRateLineups = null,
    IReadOnlyList<LineupTrackedStat>? LowestWinRateLineups = null,
    IReadOnlyList<CharacterTrackedStat>? BestWinRateCharacters = null,
    IReadOnlyList<CharacterTrackedStat>? LowestWinRateCharacters = null,
    IReadOnlyList<CharacterTrackedStat>? OpponentCharacterStats = null,
    IReadOnlyList<CharacterTrackedStat>? HardestOpponentCharacters = null,
    IReadOnlyList<LineupTrackedStat>? OpponentLineupStats = null,
    IReadOnlyList<OpponentTrackedStat>? FrequentOpponents = null
);

public class TrackedMatchService(
    AppDbContext dbContext,
    TimeProvider? timeProvider = null,
    MatchTypeWhitelistFilter? whitelistFilter = null
)
{
    public async Task<TrackedMatch> RecordMatchAsync(
        HoyolabAccount account,
        Replay replay,
        bool isWhitelisted,
        IReadOnlyDictionary<string, int> iconUrlToCardId,
        CancellationToken cancellationToken = default,
        int occurrenceIndex = 1
    )
    {
        var matchTimeUtc = ConvertMatchTimeToUtc(replay.MatchTime, account.Region, timeProvider);
        var selfCardIds = ResolveLineupCardIds(replay.Self?.Linups, iconUrlToCardId);
        var oppCardIds = ResolveLineupCardIds(replay.Opposite?.Linups, iconUrlToCardId);
        var selfName = replay.Self?.Name ?? string.Empty;
        var oppositeName = replay.Opposite?.Name ?? string.Empty;

        var candidates = await dbContext.TrackedMatches
            .Where(x => x.GameUid == account.GameRoleId &&
                        x.MatchTimeUtc == matchTimeUtc &&
                        x.GameId == replay.GameId &&
                        x.MatchType == replay.MatchType &&
                        x.IsWin == replay.IsWin &&
                        x.SelfName == selfName &&
                        x.OppositeName == oppositeName)
            .OrderBy(x => x.CreatedAt)
            .ThenBy(x => x.Id)
            .ToListAsync(cancellationToken);

        var matchingExisting = candidates
            .Where(x => x.SelfLineupCardIds.SequenceEqual(selfCardIds) &&
                        x.OppositeLineupCardIds.SequenceEqual(oppCardIds))
            .ToList();

        var normalizedOccurrence = Math.Max(1, occurrenceIndex);
        if (matchingExisting.Count >= normalizedOccurrence)
        {
            return matchingExisting[normalizedOccurrence - 1];
        }

        var entity = new TrackedMatch
        {
            Id = Guid.NewGuid(),
            GameUid = account.GameRoleId,
            Region = account.Region,
            GameId = replay.GameId,
            MatchType = replay.MatchType,
            MatchTimeUtc = matchTimeUtc,
            IsWin = replay.IsWin,
            SelfName = selfName,
            OppositeName = oppositeName,
            SelfLineupCardIds = selfCardIds,
            OppositeLineupCardIds = oppCardIds,
            IsWhitelistedMode = isWhitelisted,
            IsStatsIncluded = isWhitelisted,
            CreatedAt = (timeProvider ?? TimeProvider.System).GetUtcNow()
        };

        await dbContext.TrackedMatches.AddAsync(entity, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return entity;
    }

    public async Task<ToggleMatchStatsResult> ToggleStatsInclusionAsync(
        Guid matchId,
        ulong requestingDiscordUserId,
        CancellationToken cancellationToken = default
    )
    {
        var match = await dbContext.TrackedMatches
            .FirstOrDefaultAsync(x => x.Id == matchId, cancellationToken);

        if (match == null)
        {
            return new ToggleMatchStatsResult(Found: false, Authorized: false, IsWhitelisted: false, Match: null);
        }

        var isAuthorized = await dbContext.HoyolabAccounts
            .AsNoTracking()
            .AnyAsync(
                x => x.DiscordUserId == requestingDiscordUserId && x.GameRoleId == match.GameUid,
                cancellationToken
            );

        if (!isAuthorized)
        {
            return new ToggleMatchStatsResult(Found: true, Authorized: false, IsWhitelisted: match.IsWhitelistedMode, Match: match);
        }

        if (!match.IsWhitelistedMode)
        {
            return new ToggleMatchStatsResult(Found: true, Authorized: true, IsWhitelisted: false, Match: match, IsToggleable: false);
        }

        var isToggleable = whitelistFilter?.IsToggleable(match.MatchType)
            ?? string.Equals(match.MatchType?.Trim(), "Teammate Invitation", StringComparison.OrdinalIgnoreCase);

        if (!isToggleable)
        {
            return new ToggleMatchStatsResult(Found: true, Authorized: true, IsWhitelisted: true, Match: match, IsToggleable: false);
        }

        match.IsStatsIncluded = !match.IsStatsIncluded;
        await dbContext.SaveChangesAsync(cancellationToken);

        return new ToggleMatchStatsResult(Found: true, Authorized: true, IsWhitelisted: true, Match: match, IsToggleable: true);
    }

    public async Task<MatchNotificationContext> GetNotificationContextAsync(
        string gameUid,
        string region,
        CancellationToken cancellationToken = default
    )
    {
        var rows = await dbContext.TrackedMatches
            .AsNoTracking()
            .Where(x => x.GameUid == gameUid && x.IsStatsIncluded)
            .OrderBy(x => x.MatchTimeUtc)
            .ThenBy(x => x.CreatedAt)
            .Select(x => new { x.MatchTimeUtc, x.IsWin })
            .ToListAsync(cancellationToken);

        if (rows.Count == 0)
            return new MatchNotificationContext(false, 0, 0, 0);

        var offset = ServerTimeUtils.GetServerUtcOffset(region);
        var todayGameDate = ((timeProvider ?? TimeProvider.System).GetUtcNow().ToOffset(offset) - TimeSpan.FromHours(4)).Date;

        var todayWins = 0;
        var todayLosses = 0;
        foreach (var row in rows)
        {
            if ((row.MatchTimeUtc.ToOffset(offset) - TimeSpan.FromHours(4)).Date != todayGameDate)
                continue;

            if (row.IsWin)
                todayWins++;
            else
                todayLosses++;
        }

        var lastWin = rows[^1].IsWin;
        var streakCount = 0;
        for (var i = rows.Count - 1; i >= 0; i--)
        {
            if (rows[i].IsWin != lastWin)
                break;
            streakCount++;
        }

        return new MatchNotificationContext(
            IsCurrentWinStreak: lastWin,
            CurrentStreakCount: streakCount,
            TodayWins: todayWins,
            TodayLosses: todayLosses
        );
    }

    public static bool TryParseMinGames(
        string? input,
        out MinGamesRule rule,
        out string? errorMessage
    )
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            rule = new MinGamesRule(FixedCount: 3, Percentage: null, NormalizedInput: "3");
            errorMessage = null;
            return true;
        }

        var trimmed = input.Trim();
        if (trimmed.EndsWith('%'))
        {
            var numberPart = trimmed[..^1].Trim();
            if (!float.TryParse(numberPart, NumberStyles.Float, CultureInfo.InvariantCulture, out var percent) ||
                float.IsNaN(percent) ||
                float.IsInfinity(percent) ||
                percent < 0f ||
                percent > 100f)
            {
                rule = default;
                errorMessage = "The 'min_games' percentage must be between 0% and 100% (e.g. `10%`).";
                return false;
            }

            rule = new MinGamesRule(FixedCount: 0, Percentage: percent, NormalizedInput: $"{percent.ToString("0.##", CultureInfo.InvariantCulture)}%");
            errorMessage = null;
            return true;
        }

        if (!int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out var count) || count < 0)
        {
            rule = default;
            errorMessage = "The 'min_games' parameter must be a non-negative integer or a percentage (e.g. `3` or `10%`).";
            return false;
        }

        rule = new MinGamesRule(FixedCount: count, Percentage: null, NormalizedInput: count.ToString(CultureInfo.InvariantCulture));
        errorMessage = null;
        return true;
    }

    public async Task<TrackedMatchStatsSummary> GetStatsAsync(
        string gameUid,
        string? matchTypeFilter = null,
        int? days = null,
        int? characterCardId = null,
        string? minGames = null,
        CancellationToken cancellationToken = default
    )
    {
        if (!TryParseMinGames(minGames, out var minGamesRule, out var error))
            throw new ArgumentException(error, nameof(minGames));

        var query = dbContext.TrackedMatches
            .AsNoTracking()
            .Where(x => x.GameUid == gameUid && x.IsStatsIncluded);

        if (days is > 0)
        {
            var cutoff = (timeProvider ?? TimeProvider.System).GetUtcNow().AddDays(-days.Value);
            query = query.Where(x => x.MatchTimeUtc >= cutoff);
        }

        var matches = await query
            .OrderBy(x => x.MatchTimeUtc)
            .ThenBy(x => x.CreatedAt)
            .ToListAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(matchTypeFilter))
        {
            var trimmed = matchTypeFilter.Trim();
            matches = matches
                .Where(x => string.Equals(x.MatchType, trimmed, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        if (characterCardId is > 0)
        {
            matches = matches
                .Where(x => x.SelfLineupCardIds.Contains(characterCardId.Value))
                .ToList();
        }

        var totalGames = matches.Count;
        var totalWins = matches.Count(x => x.IsWin);
        var totalLosses = totalGames - totalWins;
        var overallWinRate = totalGames > 0 ? (float)totalWins / totalGames : 0f;
        var threshold = minGamesRule.ResolveThreshold(totalGames);

        var characterStats = AggregateCharacters(matches, m => m.SelfLineupCardIds);
        var bestWinRateCharacters = characterStats
            .Where(x => x.Games >= threshold)
            .OrderByDescending(x => x.WinRate)
            .ThenByDescending(x => x.Games)
            .ThenBy(x => x.CardId)
            .ToList();
        var lowestWinRateCharacters = characterStats
            .Where(x => x.Games >= threshold)
            .OrderBy(x => x.WinRate)
            .ThenByDescending(x => x.Games)
            .ThenBy(x => x.CardId)
            .ToList();

        var selfLineupStats = AggregateLineups(matches, m => m.SelfLineupCardIds);
        var bestWinRateLineups = selfLineupStats
            .Where(x => x.Games >= threshold)
            .OrderByDescending(x => x.WinRate)
            .ThenByDescending(x => x.Games)
            .ToList();
        var lowestWinRateLineups = selfLineupStats
            .Where(x => x.Games >= threshold)
            .OrderBy(x => x.WinRate)
            .ThenByDescending(x => x.Games)
            .ToList();

        var opponentCharacterStats = AggregateCharacters(matches, m => m.OppositeLineupCardIds);
        var hardestOpponentCharacters = opponentCharacterStats
            .Where(x => x.Games >= threshold)
            .OrderBy(x => x.WinRate)
            .ThenByDescending(x => x.Games)
            .ThenBy(x => x.CardId)
            .ToList();

        var opponentLineupStats = AggregateLineups(matches, m => m.OppositeLineupCardIds);
        var modeStats = AggregateModes(matches);
        var frequentOpponents = AggregateFrequentOpponents(matches);
        var form = BuildFormSummary(matches);

        return new TrackedMatchStatsSummary(
            TotalGames: totalGames,
            TotalWins: totalWins,
            TotalLosses: totalLosses,
            OverallWinRate: overallWinRate,
            CharacterStats: characterStats,
            MinGamesThreshold: threshold,
            IsPercentThreshold: minGamesRule.IsPercentage,
            MinGamesInput: minGamesRule.NormalizedInput,
            Form: form,
            ModeStats: modeStats,
            SelfLineupStats: selfLineupStats,
            BestWinRateLineups: bestWinRateLineups,
            LowestWinRateLineups: lowestWinRateLineups,
            BestWinRateCharacters: bestWinRateCharacters,
            LowestWinRateCharacters: lowestWinRateCharacters,
            OpponentCharacterStats: opponentCharacterStats,
            HardestOpponentCharacters: hardestOpponentCharacters,
            OpponentLineupStats: opponentLineupStats,
            FrequentOpponents: frequentOpponents
        );
    }

    private static List<CharacterTrackedStat> AggregateCharacters(
        IEnumerable<TrackedMatch> matches,
        Func<TrackedMatch, IEnumerable<int>> lineupSelector
    )
    {
        var aggregates = new Dictionary<int, (int Games, int Wins)>();
        foreach (var match in matches)
        {
            foreach (var cardId in lineupSelector(match).Where(id => id > 0).Distinct())
            {
                aggregates.TryGetValue(cardId, out var current);
                aggregates[cardId] = (
                    current.Games + 1,
                    current.Wins + (match.IsWin ? 1 : 0)
                );
            }
        }

        return aggregates
            .Select(kvp => new CharacterTrackedStat(
                CardId: kvp.Key,
                Games: kvp.Value.Games,
                Wins: kvp.Value.Wins,
                WinRate: kvp.Value.Games > 0 ? (float)kvp.Value.Wins / kvp.Value.Games : 0f
            ))
            .OrderByDescending(x => x.Games)
            .ThenByDescending(x => x.WinRate)
            .ThenBy(x => x.CardId)
            .ToList();
    }

    private static List<LineupTrackedStat> AggregateLineups(
        IEnumerable<TrackedMatch> matches,
        Func<TrackedMatch, IReadOnlyList<int>> lineupSelector
    )
    {
        var aggregates = new Dictionary<(int A, int B, int C), (int Games, int Wins)>();
        foreach (var match in matches)
        {
            if (!TryCanonicalizeLineup(lineupSelector(match), out var key))
                continue;

            aggregates.TryGetValue(key, out var current);
            aggregates[key] = (
                current.Games + 1,
                current.Wins + (match.IsWin ? 1 : 0)
            );
        }

        return aggregates
            .Select(kvp => new LineupTrackedStat(
                CardIds: [kvp.Key.A, kvp.Key.B, kvp.Key.C],
                Games: kvp.Value.Games,
                Wins: kvp.Value.Wins,
                WinRate: kvp.Value.Games > 0 ? (float)kvp.Value.Wins / kvp.Value.Games : 0f
            ))
            .OrderByDescending(x => x.Games)
            .ThenByDescending(x => x.WinRate)
            .ThenBy(x => x.CardIds[0])
            .ThenBy(x => x.CardIds[1])
            .ThenBy(x => x.CardIds[2])
            .ToList();
    }

    private static bool TryCanonicalizeLineup(IReadOnlyList<int> cardIds, out (int A, int B, int C) key)
    {
        if (cardIds.Count != 3 || cardIds[0] <= 0 || cardIds[1] <= 0 || cardIds[2] <= 0)
        {
            key = default;
            return false;
        }

        int a = cardIds[0], b = cardIds[1], c = cardIds[2];
        if (a > b) (a, b) = (b, a);
        if (b > c) (b, c) = (c, b);
        if (a > b) (a, b) = (b, a);

        key = (a, b, c);
        return true;
    }

    private static List<ModeTrackedStat> AggregateModes(IEnumerable<TrackedMatch> matches)
    {
        return matches
            .Where(m => !string.IsNullOrWhiteSpace(m.MatchType))
            .GroupBy(m => m.MatchType.Trim(), StringComparer.Ordinal)
            .Select(g =>
            {
                var games = g.Count();
                var wins = g.Count(m => m.IsWin);
                return new ModeTrackedStat(
                    MatchType: g.Key,
                    Games: games,
                    Wins: wins,
                    WinRate: games > 0 ? (float)wins / games : 0f
                );
            })
            .OrderByDescending(x => x.Games)
            .ThenByDescending(x => x.WinRate)
            .ThenBy(x => x.MatchType, StringComparer.Ordinal)
            .ToList();
    }

    private static List<OpponentTrackedStat> AggregateFrequentOpponents(IEnumerable<TrackedMatch> matches)
    {
        return matches
            .Select(m => (Name: m.OppositeName.Trim(), m.IsWin))
            .Where(x => !string.IsNullOrEmpty(x.Name))
            .GroupBy(x => x.Name, StringComparer.Ordinal)
            .Select(g =>
            {
                var games = g.Count();
                var wins = g.Count(x => x.IsWin);
                return new OpponentTrackedStat(
                    Name: g.Key,
                    Games: games,
                    Wins: wins,
                    WinRate: games > 0 ? (float)wins / games : 0f
                );
            })
            .Where(x => x.Games >= 2)
            .OrderByDescending(x => x.Games)
            .ThenByDescending(x => x.WinRate)
            .ThenBy(x => x.Name, StringComparer.Ordinal)
            .ToList();
    }

    private static MatchFormSummary BuildFormSummary(IReadOnlyList<TrackedMatch> orderedMatches)
    {
        if (orderedMatches.Count == 0)
            return new MatchFormSummary(false, 0, 0, 0, []);

        var bestWinStreak = 0;
        var worstLossStreak = 0;
        var runningWin = 0;
        var runningLoss = 0;

        foreach (var match in orderedMatches)
        {
            if (match.IsWin)
            {
                runningWin++;
                runningLoss = 0;
                if (runningWin > bestWinStreak)
                    bestWinStreak = runningWin;
            }
            else
            {
                runningLoss++;
                runningWin = 0;
                if (runningLoss > worstLossStreak)
                    worstLossStreak = runningLoss;
            }
        }

        var isCurrentWin = orderedMatches[^1].IsWin;
        var currentStreak = isCurrentWin ? runningWin : runningLoss;
        var recentResults = orderedMatches
            .Skip(Math.Max(0, orderedMatches.Count - 10))
            .Select(m => m.IsWin)
            .ToList();

        return new MatchFormSummary(
            IsCurrentWinStreak: isCurrentWin,
            CurrentStreakCount: currentStreak,
            BestWinStreak: bestWinStreak,
            WorstLossStreak: worstLossStreak,
            RecentResults: recentResults
        );
    }

    public async Task<List<TrackedMatch>> GetRecentHistoryAsync(
        string gameUid,
        int limit = 10,
        string? matchTypeFilter = null,
        bool includedOnly = false,
        CancellationToken cancellationToken = default
    )
    {
        var query = dbContext.TrackedMatches
            .AsNoTracking()
            .Where(x => x.GameUid == gameUid);

        if (includedOnly)
        {
            query = query.Where(x => x.IsStatsIncluded);
        }

        var matches = await query
            .OrderByDescending(x => x.MatchTimeUtc)
            .ThenByDescending(x => x.CreatedAt)
            .Take(Math.Clamp(limit, 1, 50) * (string.IsNullOrWhiteSpace(matchTypeFilter) ? 1 : 3))
            .ToListAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(matchTypeFilter))
        {
            var trimmed = matchTypeFilter.Trim();
            matches = matches
                .Where(x => string.Equals(x.MatchType, trimmed, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        return matches.Take(Math.Clamp(limit, 1, 50)).ToList();
    }

    public static List<int> ResolveLineupCardIds(
        IEnumerable<string>? lineupUrls,
        IReadOnlyDictionary<string, int> iconUrlToCardId
    )
    {
        if (lineupUrls == null)
            return [];

        return lineupUrls
            .Select(url => iconUrlToCardId.TryGetValue(url, out var id) ? id : 0)
            .ToList();
    }

    public static DateTimeOffset ConvertMatchTimeToUtc(
        MatchTime matchTime,
        string region,
        TimeProvider? timeProvider = null
    )
    {
        var offset = ServerTimeUtils.GetServerUtcOffset(region);
        try
        {
            var serverTime = new DateTimeOffset(
                matchTime.Year,
                matchTime.Month,
                matchTime.Day,
                matchTime.Hour,
                matchTime.Minute,
                matchTime.Second,
                offset
            );
            return serverTime.ToUniversalTime();
        }
        catch (ArgumentOutOfRangeException)
        {
            return (timeProvider ?? TimeProvider.System).GetUtcNow();
        }
    }
}
