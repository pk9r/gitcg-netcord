using Microsoft.EntityFrameworkCore;

namespace GitcgNetCord.MainApp.Infrastructure.MatchRecorder.Persistence;

public sealed class MatchRecordService(MatchRecorderDbContext db)
{
    public async Task<IReadOnlyList<MatchRecord>> ListAsync(
        string? gameVersion = null,
        string? status = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default
    )
    {
        var query = db.MatchRecords.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(gameVersion))
        {
            query = query.Where(x => x.GameVersion == gameVersion);
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            query = query.Where(x => x.Status == status);
        }

        return await query
            .OrderByDescending(x => x.UpdatedAt)
            .Skip(Math.Max(0, skip))
            .Take(Math.Clamp(take, 1, 200))
            .ToListAsync(cancellationToken);
    }

    public async Task<MatchRecord?> GetByIdAsync(Guid id, bool includeEvents = true, CancellationToken cancellationToken = default)
    {
        var query = db.MatchRecords.AsNoTracking().AsQueryable();
        if (includeEvents)
        {
            query = query.Include(x => x.Events.OrderBy(e => e.Sequence));
        }

        return await query.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
    }

    public async Task<MatchRecord> CreateAsync(
        MatchRecord record,
        IReadOnlyList<MatchRecordEvent> events,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(events);

        var now = DateTimeOffset.UtcNow;
        if (record.Id == Guid.Empty)
        {
            record.Id = Guid.CreateVersion7();
        }

        record.ConcurrencyVersion = 1;
        record.CreatedAt = now;
        record.UpdatedAt = now;

        record.Events = events
            .OrderBy(e => e.Sequence)
            .Select(e =>
            {
                if (e.Id == Guid.Empty)
                {
                    e.Id = Guid.CreateVersion7();
                }

                e.MatchRecordId = record.Id;
                return e;
            })
            .ToList();

        db.MatchRecords.Add(record);
        await db.SaveChangesAsync(cancellationToken);
        return record;
    }

    public async Task<MatchRecord> UpdateAsync(
        MatchRecord updated,
        IReadOnlyList<MatchRecordEvent> replacementEvents,
        int expectedConcurrencyVersion,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(updated);
        ArgumentNullException.ThrowIfNull(replacementEvents);

        var existing = await db.MatchRecords
            .Include(x => x.Events)
            .FirstOrDefaultAsync(x => x.Id == updated.Id, cancellationToken)
            ?? throw new KeyNotFoundException($"MatchRecord '{updated.Id}' was not found.");

        if (existing.ConcurrencyVersion != expectedConcurrencyVersion)
        {
            throw new DbUpdateConcurrencyException(
                $"MatchRecord '{updated.Id}' concurrency conflict: expected version {expectedConcurrencyVersion}, actual {existing.ConcurrencyVersion}."
            );
        }

        existing.Title = updated.Title;
        existing.GameVersion = updated.GameVersion;
        existing.RngMode = updated.RngMode;
        existing.Seed = updated.Seed;
        existing.Status = updated.Status;
        existing.Player1Name = updated.Player1Name;
        existing.Player2Name = updated.Player2Name;
        existing.Player1RoleCardIds = [.. updated.Player1RoleCardIds];
        existing.Player2RoleCardIds = [.. updated.Player2RoleCardIds];
        existing.Player1DeckCardIds = [.. updated.Player1DeckCardIds];
        existing.Player2DeckCardIds = [.. updated.Player2DeckCardIds];
        existing.Player1SharingCode = updated.Player1SharingCode;
        existing.Player2SharingCode = updated.Player2SharingCode;
        existing.WinnerSide = updated.WinnerSide;
        existing.EndReason = updated.EndReason;
        existing.TotalRounds = updated.TotalRounds;
        existing.IsPartialInfo = updated.IsPartialInfo;
        existing.CommandsJson = updated.CommandsJson;
        existing.ConcurrencyVersion = existing.ConcurrencyVersion + 1;
        existing.UpdatedAt = DateTimeOffset.UtcNow;

        var isRelational = db.Database.IsRelational();
        await using var tx = isRelational ? await db.Database.BeginTransactionAsync(cancellationToken) : null;

        db.MatchRecordEvents.RemoveRange(existing.Events);
        await db.SaveChangesAsync(cancellationToken);

        var newEvents = replacementEvents
            .OrderBy(e => e.Sequence)
            .Select(e => new MatchRecordEvent
            {
                Id = Guid.CreateVersion7(),
                MatchRecordId = existing.Id,
                Sequence = e.Sequence,
                SourceCommandSeq = e.SourceCommandSeq,
                Round = e.Round,
                Phase = e.Phase,
                PlayerSide = e.PlayerSide,
                EventType = e.EventType,
                PrimaryCardId = e.PrimaryCardId,
                ReactionType = e.ReactionType,
                TargetCharacterCardId = e.TargetCharacterCardId,
                DamageAmount = e.DamageAmount,
                PayloadJson = e.PayloadJson
            })
            .ToList();

        db.MatchRecordEvents.AddRange(newEvents);
        await db.SaveChangesAsync(cancellationToken);

        if (tx is not null)
        {
            await tx.CommitAsync(cancellationToken);
        }

        existing.Events = newEvents;
        return existing;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var existing = await db.MatchRecords.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (existing is null)
        {
            return false;
        }

        db.MatchRecords.Remove(existing);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<IReadOnlyList<MatchRecordEvent>> QueryEventsByCardAsync(
        int cardId,
        int take = 100,
        CancellationToken cancellationToken = default
    ) => await db.MatchRecordEvents
        .AsNoTracking()
        .Where(e => e.PrimaryCardId == cardId)
        .OrderBy(e => e.Round)
        .ThenBy(e => e.Sequence)
        .Take(Math.Clamp(take, 1, 500))
        .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<MatchRecordEvent>> QueryEventsByReactionAsync(
        string reactionType,
        int take = 100,
        CancellationToken cancellationToken = default
    ) => await db.MatchRecordEvents
        .AsNoTracking()
        .Where(e => e.ReactionType == reactionType)
        .OrderBy(e => e.Round)
        .ThenBy(e => e.Sequence)
        .Take(Math.Clamp(take, 1, 500))
        .ToListAsync(cancellationToken);
}
