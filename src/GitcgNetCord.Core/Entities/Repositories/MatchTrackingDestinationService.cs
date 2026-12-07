using GitcgNetCord.Core.Enums;
using GitcgNetCord.Core.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace GitcgNetCord.Core.Entities.Repositories;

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

    public async Task<bool> IsApprovedMatchChannelAsync(
        ulong channelId,
        ulong guildId,
        CancellationToken cancellationToken = default
    )
    {
        return await dbContext.DiscordMatchTrackingChannels
            .AnyAsync(x => x.Id == channelId && x.GuildId == guildId, cancellationToken);
    }

    public async Task<(DiscordMatchTrackingChannel Channel, bool IsNew)> AddMatchChannelAsync(
        ulong channelId,
        ulong guildId,
        CancellationToken cancellationToken = default
    )
    {
        var existing = await dbContext.DiscordMatchTrackingChannels
            .FindAsync([channelId], cancellationToken: cancellationToken);

        var isNew = existing == null;
        if (existing == null)
        {
            existing = new DiscordMatchTrackingChannel
            {
                Id = channelId,
                GuildId = guildId,
                CreatedAt = DateTimeOffset.UtcNow
            };
            await dbContext.DiscordMatchTrackingChannels.AddAsync(existing, cancellationToken);
        }
        else
        {
            existing.GuildId = guildId;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return (existing, isNew);
    }

    public async Task<bool> RemoveMatchChannelAsync(
        ulong channelId,
        ulong guildId,
        CancellationToken cancellationToken = default
    )
    {
        var existing = await dbContext.DiscordMatchTrackingChannels
            .FirstOrDefaultAsync(x => x.Id == channelId && x.GuildId == guildId, cancellationToken);

        if (existing == null)
            return false;

        dbContext.DiscordMatchTrackingChannels.Remove(existing);

        var activeDestinations = await dbContext.MatchTrackingDestinations
            .Where(x => x.DestinationId == channelId && x.GuildId == guildId && x.IsEnabled)
            .ToListAsync(cancellationToken);

        var now = DateTimeOffset.UtcNow;
        foreach (var destination in activeDestinations)
        {
            destination.IsEnabled = false;
            destination.UpdatedAt = now;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<List<DiscordMatchTrackingChannel>> GetMatchChannelsByGuildAsync(
        ulong guildId,
        CancellationToken cancellationToken = default
    )
    {
        return await dbContext.DiscordMatchTrackingChannels
            .Where(x => x.GuildId == guildId)
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public Task<MatchTrackingDestination> SubscribeDestinationAsync(
        ulong destinationId,
        ulong guildId,
        ulong discordUserId,
        Guid hoyolabAccountId,
        CancellationToken cancellationToken = default
    ) => SubscribeDestinationAsync(
        destinationId,
        guildId,
        discordUserId,
        hoyolabAccountId,
        guildId == 0 ? MatchTrackingDestinationType.DirectMessage : MatchTrackingDestinationType.Thread,
        cancellationToken
    );

    public async Task<MatchTrackingDestination> SubscribeDestinationAsync(
        ulong destinationId,
        ulong guildId,
        ulong discordUserId,
        Guid hoyolabAccountId,
        MatchTrackingDestinationType destinationType,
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
                DestinationType = destinationType,
                IsEnabled = true,
                CreatedAt = DateTimeOffset.UtcNow
            };
            await dbContext.MatchTrackingDestinations.AddAsync(existing, cancellationToken);
        }
        else
        {
            existing.GuildId = guildId;
            existing.DiscordUserId = discordUserId;
            existing.DestinationType = destinationType;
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
    ) => SubscribeDestinationAsync(
        dmChannelId,
        guildId: 0,
        discordUserId,
        hoyolabAccountId,
        MatchTrackingDestinationType.DirectMessage,
        cancellationToken
    );

    public Task<MatchTrackingDestination> SubscribeThreadAsync(
        ulong threadId,
        ulong guildId,
        ulong discordUserId,
        Guid hoyolabAccountId,
        CancellationToken cancellationToken = default
    ) => SubscribeDestinationAsync(
        threadId,
        guildId,
        discordUserId,
        hoyolabAccountId,
        MatchTrackingDestinationType.Thread,
        cancellationToken
    );

    public Task<MatchTrackingDestination> SubscribeChannelAsync(
        ulong channelId,
        ulong guildId,
        ulong discordUserId,
        Guid hoyolabAccountId,
        CancellationToken cancellationToken = default
    ) => SubscribeDestinationAsync(
        channelId,
        guildId,
        discordUserId,
        hoyolabAccountId,
        MatchTrackingDestinationType.Channel,
        cancellationToken
    );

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
