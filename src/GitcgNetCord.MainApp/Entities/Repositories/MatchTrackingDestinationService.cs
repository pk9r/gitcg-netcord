using GitcgNetCord.MainApp.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace GitcgNetCord.MainApp.Entities.Repositories;

public class MatchTrackingDestinationService(AppDbContext dbContext)
{
    public async Task<bool> IsApprovedParentChannelAsync(
        ulong channelId,
        CancellationToken cancellationToken = default
    )
    {
        return await dbContext.DiscordDailyReportChannels
            .AnyAsync(x => x.Id == channelId, cancellationToken);
    }

    public async Task<MatchTrackingDestination> SubscribeDestinationAsync(
        ulong destinationId,
        ulong guildId,
        ulong discordUserId,
        Guid hoyolabAccountId,
        CancellationToken cancellationToken = default
    )
    {
        var existing = await dbContext.MatchTrackingDestinations
            .FirstOrDefaultAsync(
                x => x.DestinationId == destinationId && x.HoyolabAccountId == hoyolabAccountId,
                cancellationToken
            );

        if (existing == null)
        {
            existing = new MatchTrackingDestination
            {
                DestinationId = destinationId,
                GuildId = guildId,
                DiscordUserId = discordUserId,
                HoyolabAccountId = hoyolabAccountId,
                IsEnabled = true,
                CreatedAt = DateTimeOffset.UtcNow
            };
            await dbContext.MatchTrackingDestinations.AddAsync(existing, cancellationToken);
        }
        else
        {
            existing.GuildId = guildId;
            existing.DiscordUserId = discordUserId;
            existing.IsEnabled = true;
            existing.UpdatedAt = DateTimeOffset.UtcNow;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return existing;
    }

    public Task<MatchTrackingDestination> SubscribeDmAsync(
        ulong dmChannelId,
        ulong discordUserId,
        Guid hoyolabAccountId,
        CancellationToken cancellationToken = default
    ) => SubscribeDestinationAsync(dmChannelId, guildId: 0, discordUserId, hoyolabAccountId, cancellationToken);

    public Task<MatchTrackingDestination> SubscribeThreadAsync(
        ulong threadId,
        ulong guildId,
        ulong discordUserId,
        Guid hoyolabAccountId,
        CancellationToken cancellationToken = default
    ) => SubscribeDestinationAsync(threadId, guildId, discordUserId, hoyolabAccountId, cancellationToken);

    public async Task<bool> UnsubscribeDestinationAsync(
        ulong destinationId,
        Guid hoyolabAccountId,
        CancellationToken cancellationToken = default
    )
    {
        var existing = await dbContext.MatchTrackingDestinations
            .FirstOrDefaultAsync(
                x => x.DestinationId == destinationId && x.HoyolabAccountId == hoyolabAccountId,
                cancellationToken
            );

        if (existing == null)
            return false;

        dbContext.MatchTrackingDestinations.Remove(existing);
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> DisableDestinationAsync(
        int id,
        CancellationToken cancellationToken = default
    )
    {
        var existing = await dbContext.MatchTrackingDestinations
            .FindAsync([id], cancellationToken: cancellationToken);

        if (existing == null)
            return false;

        existing.IsEnabled = false;
        existing.UpdatedAt = DateTimeOffset.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<List<MatchTrackingDestination>> GetActiveDestinationsForAccountAsync(
        Guid hoyolabAccountId,
        CancellationToken cancellationToken = default
    )
    {
        return await dbContext.MatchTrackingDestinations
            .Where(x => x.HoyolabAccountId == hoyolabAccountId && x.IsEnabled)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<MatchTrackingDestination>> GetDestinationsForUserAsync(
        ulong discordUserId,
        CancellationToken cancellationToken = default
    )
    {
        return await dbContext.MatchTrackingDestinations
            .Include(x => x.HoyolabAccount)
            .Where(x => x.DiscordUserId == discordUserId && x.IsEnabled)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<MatchTrackingDestination>> GetThreadDestinationsAsync(
        ulong threadId,
        CancellationToken cancellationToken = default
    )
    {
        return await dbContext.MatchTrackingDestinations
            .Include(x => x.HoyolabAccount)
            .Where(x => x.DestinationId == threadId && x.IsEnabled)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> IsUserSubscriberAsync(
        ulong destinationId,
        ulong discordUserId,
        CancellationToken cancellationToken = default
    )
    {
        return await dbContext.MatchTrackingDestinations
            .AnyAsync(
                x => x.DestinationId == destinationId && x.DiscordUserId == discordUserId && x.IsEnabled,
                cancellationToken
            );
    }
}
