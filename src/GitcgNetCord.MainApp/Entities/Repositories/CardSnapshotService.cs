using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.MainApp.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace GitcgNetCord.MainApp.Entities.Repositories;

public record CardSnapshotSummaryItem(
    string Name,
    SnapshotType SnapshotType,
    DateTimeOffset CreatedAt,
    int TotalGames,
    int TotalWins
);

public class CardSnapshotService(AppDbContext dbContext)
{
    public async Task<CardSnapshot> SaveSnapshotAsync(
        string gameUid,
        string region,
        ulong? discordUserId,
        string name,
        SnapshotType type,
        int totalGames,
        int totalWins,
        Dictionary<int, CardStatSummary> cardData,
        CancellationToken cancellationToken = default,
        DateTimeOffset? createdAt = null
    )
    {
        var timestamp = createdAt ?? DateTimeOffset.UtcNow;
        var normalizedName = name.ToLower();

        if (type == SnapshotType.UserCustom)
        {
            if (!discordUserId.HasValue)
            {
                throw new ArgumentException("Discord user ID is required for custom snapshots.", nameof(discordUserId));
            }

            var collidesWithSystem = await dbContext.CardSnapshots
                .AsNoTracking()
                .AnyAsync(
                    x => x.GameUid == gameUid &&
                         x.SnapshotType != SnapshotType.UserCustom &&
                         x.Name.ToLower() == normalizedName,
                    cancellationToken
                );

            if (collidesWithSystem)
            {
                throw new InvalidOperationException(
                    $"Snapshot name '{name}' conflicts with an existing daily or game-version snapshot."
                );
            }

            var existingCustom = await dbContext.CardSnapshots
                .FirstOrDefaultAsync(
                    x => x.GameUid == gameUid &&
                         x.SnapshotType == SnapshotType.UserCustom &&
                         x.DiscordUserId == discordUserId.Value &&
                         x.Name.ToLower() == normalizedName,
                    cancellationToken
                );

            if (existingCustom != null)
            {
                existingCustom.Name = name;
                existingCustom.Region = region;
                existingCustom.CreatedAt = timestamp;
                existingCustom.TotalGames = totalGames;
                existingCustom.TotalWins = totalWins;
                existingCustom.CardData = cardData;
                await dbContext.SaveChangesAsync(cancellationToken);
                return existingCustom;
            }
        }
        else
        {
            var existingSystem = await dbContext.CardSnapshots
                .FirstOrDefaultAsync(
                    x => x.GameUid == gameUid &&
                         x.SnapshotType != SnapshotType.UserCustom &&
                         x.Name.ToLower() == normalizedName,
                    cancellationToken
                );

            if (existingSystem != null)
            {
                existingSystem.Name = name;
                existingSystem.Region = region;
                existingSystem.DiscordUserId = null;
                existingSystem.SnapshotType = type;
                existingSystem.CreatedAt = timestamp;
                existingSystem.TotalGames = totalGames;
                existingSystem.TotalWins = totalWins;
                existingSystem.CardData = cardData;
                await dbContext.SaveChangesAsync(cancellationToken);
                return existingSystem;
            }
        }

        var snapshot = new CardSnapshot
        {
            Id = Guid.NewGuid(),
            GameUid = gameUid,
            Region = region,
            DiscordUserId = type == SnapshotType.UserCustom ? discordUserId : null,
            Name = name,
            SnapshotType = type,
            CreatedAt = timestamp,
            TotalGames = totalGames,
            TotalWins = totalWins,
            CardData = cardData
        };

        dbContext.CardSnapshots.Add(snapshot);
        await dbContext.SaveChangesAsync(cancellationToken);
        return snapshot;
    }

    public async Task<CardSnapshot?> GetSnapshotByNameAsync(
        string gameUid,
        ulong discordUserId,
        string name,
        CancellationToken cancellationToken = default
    )
    {
        var normalizedName = name.ToLower();
        return await dbContext.CardSnapshots
            .Where(x => x.GameUid == gameUid &&
                        x.Name.ToLower() == normalizedName &&
                        (x.SnapshotType != SnapshotType.UserCustom || x.DiscordUserId == discordUserId))
            .OrderBy(x => x.SnapshotType == SnapshotType.UserCustom ? 1 : 0)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<CardSnapshot?> GetSystemSnapshotByNameAsync(
        string gameUid,
        string name,
        CancellationToken cancellationToken = default
    )
    {
        var normalizedName = name.ToLower();
        return await dbContext.CardSnapshots
            .FirstOrDefaultAsync(
                x => x.GameUid == gameUid &&
                     x.SnapshotType != SnapshotType.UserCustom &&
                     x.Name.ToLower() == normalizedName,
                cancellationToken
            );
    }

    public async Task<List<CardSnapshot>> GetSnapshotsForAccountAsync(
        string gameUid,
        ulong discordUserId,
        CancellationToken cancellationToken = default
    )
    {
        return await dbContext.CardSnapshots
            .Where(x => x.GameUid == gameUid &&
                        (x.SnapshotType != SnapshotType.UserCustom || x.DiscordUserId == discordUserId))
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> DeleteSnapshotAsync(
        string gameUid,
        ulong discordUserId,
        string name,
        CancellationToken cancellationToken = default
    )
    {
        var normalizedName = name.ToLower();
        var snapshot = await dbContext.CardSnapshots
            .FirstOrDefaultAsync(
                x => x.GameUid == gameUid &&
                     x.SnapshotType == SnapshotType.UserCustom &&
                     x.DiscordUserId == discordUserId &&
                     x.Name.ToLower() == normalizedName,
                cancellationToken
            );

        if (snapshot == null) return false;

        dbContext.CardSnapshots.Remove(snapshot);
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<CardSnapshot?> GetEarliestSnapshotAsync(
        string gameUid,
        ulong discordUserId,
        CancellationToken cancellationToken = default
    )
    {
        return await dbContext.CardSnapshots
            .Where(x => x.GameUid == gameUid &&
                        (x.SnapshotType != SnapshotType.UserCustom || x.DiscordUserId == discordUserId))
            .OrderBy(x => x.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<CardSnapshot?> GetLatestSystemSnapshotAsync(
        string gameUid,
        CancellationToken cancellationToken = default
    )
    {
        return await dbContext.CardSnapshots
            .AsNoTracking()
            .Where(x => x.GameUid == gameUid && x.SnapshotType != SnapshotType.UserCustom)
            .OrderByDescending(x => x.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<List<CardSnapshotSummaryItem>> GetSnapshotsInRangeAsync(
        string gameUid,
        ulong discordUserId,
        DateTimeOffset? startCreatedAt,
        DateTimeOffset? endCreatedAt,
        CancellationToken cancellationToken = default
    )
    {
        var query = dbContext.CardSnapshots
            .AsNoTracking()
            .Where(x => x.GameUid == gameUid &&
                        (x.SnapshotType != SnapshotType.UserCustom || x.DiscordUserId == discordUserId));

        if (startCreatedAt.HasValue)
        {
            var start = startCreatedAt.Value;
            query = query.Where(x => x.CreatedAt >= start);
        }

        if (endCreatedAt.HasValue)
        {
            var end = endCreatedAt.Value;
            query = query.Where(x => x.CreatedAt <= end);
        }

        return await query
            .OrderBy(x => x.CreatedAt)
            .Select(x => new CardSnapshotSummaryItem(
                x.Name,
                x.SnapshotType,
                x.CreatedAt,
                x.TotalGames,
                x.TotalWins
            ))
            .ToListAsync(cancellationToken);
    }
}
