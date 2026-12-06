using GitcgNetCord.MainApp.Infrastructure;
using HoyolabHttpClient.Responses.GcgBasicInfo;
using Microsoft.EntityFrameworkCore;

namespace GitcgNetCord.MainApp.Entities.Repositories;

public record ToggleMatchStatsResult(
    bool Found,
    bool Authorized,
    bool IsWhitelisted,
    TrackedMatch? Match
);

public record CharacterTrackedStat(
    int CardId,
    int Games,
    int Wins,
    float WinRate
);

public record TrackedMatchStatsSummary(
    int TotalGames,
    int TotalWins,
    int TotalLosses,
    float OverallWinRate,
    IReadOnlyList<CharacterTrackedStat> CharacterStats
);

public class TrackedMatchService(
    AppDbContext dbContext,
    TimeProvider? timeProvider = null
)
{
    public async Task<TrackedMatch> RecordMatchAsync(
        HoyolabAccount account,
        Replay replay,
        bool isWhitelisted,
        IReadOnlyDictionary<string, int> iconUrlToCardId,
        CancellationToken cancellationToken = default
    )
    {
        var matchTimeUtc = ConvertMatchTimeToUtc(replay.MatchTime, account.Region, timeProvider);
        var selfCardIds = ResolveLineupCardIds(replay.Self?.Linups, iconUrlToCardId);
        var oppCardIds = ResolveLineupCardIds(replay.Opposite?.Linups, iconUrlToCardId);

        var entity = new TrackedMatch
        {
            Id = Guid.NewGuid(),
            HoyolabAccountId = account.Id,
            DiscordUserId = account.DiscordUserId,
            GameId = replay.GameId,
            MatchType = replay.MatchType,
            MatchTimeUtc = matchTimeUtc,
            IsWin = replay.IsWin,
            SelfName = replay.Self?.Name ?? string.Empty,
            OppositeName = replay.Opposite?.Name ?? string.Empty,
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

        if (match.DiscordUserId != requestingDiscordUserId)
        {
            return new ToggleMatchStatsResult(Found: true, Authorized: false, IsWhitelisted: match.IsWhitelistedMode, Match: match);
        }

        if (!match.IsWhitelistedMode)
        {
            return new ToggleMatchStatsResult(Found: true, Authorized: true, IsWhitelisted: false, Match: match);
        }

        match.IsStatsIncluded = !match.IsStatsIncluded;
        await dbContext.SaveChangesAsync(cancellationToken);

        return new ToggleMatchStatsResult(Found: true, Authorized: true, IsWhitelisted: true, Match: match);
    }

    public async Task<TrackedMatchStatsSummary> GetStatsAsync(
        Guid hoyolabAccountId,
        string? matchTypeFilter = null,
        int? days = null,
        CancellationToken cancellationToken = default
    )
    {
        var query = dbContext.TrackedMatches
            .AsNoTracking()
            .Where(x => x.HoyolabAccountId == hoyolabAccountId && x.IsStatsIncluded);

        if (days is > 0)
        {
            var cutoff = (timeProvider ?? TimeProvider.System).GetUtcNow().AddDays(-days.Value);
            query = query.Where(x => x.MatchTimeUtc >= cutoff);
        }

        var matches = await query.ToListAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(matchTypeFilter))
        {
            var trimmed = matchTypeFilter.Trim();
            matches = matches
                .Where(x => string.Equals(x.MatchType, trimmed, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        var totalGames = matches.Count;
        var totalWins = matches.Count(x => x.IsWin);
        var totalLosses = totalGames - totalWins;
        var overallWinRate = totalGames > 0 ? (float)totalWins / totalGames : 0f;

        var charAggregates = new Dictionary<int, (int Games, int Wins)>();
        foreach (var match in matches)
        {
            foreach (var cardId in match.SelfLineupCardIds.Where(id => id > 0).Distinct())
            {
                charAggregates.TryGetValue(cardId, out var current);
                charAggregates[cardId] = (
                    current.Games + 1,
                    current.Wins + (match.IsWin ? 1 : 0)
                );
            }
        }

        var characterStats = charAggregates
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

        return new TrackedMatchStatsSummary(
            TotalGames: totalGames,
            TotalWins: totalWins,
            TotalLosses: totalLosses,
            OverallWinRate: overallWinRate,
            CharacterStats: characterStats
        );
    }

    public async Task<List<TrackedMatch>> GetRecentHistoryAsync(
        Guid hoyolabAccountId,
        int limit = 10,
        string? matchTypeFilter = null,
        bool includedOnly = false,
        CancellationToken cancellationToken = default
    )
    {
        var query = dbContext.TrackedMatches
            .AsNoTracking()
            .Where(x => x.HoyolabAccountId == hoyolabAccountId);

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
        var offset = DailySnapshotProcessor.GetServerUtcOffset(region);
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
