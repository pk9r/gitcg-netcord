using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace GitcgNetCord.Core.Entities.Repositories;

public class DiscordUserService(
    AppDbContext dbContext
)
{
    public async Task<DiscordUser>
        GetDiscordUserAsync(ulong discordUserId)
    {
        var discordUser =
            await dbContext.DiscordUsers
                .FirstOrDefaultAsync(x => x.Id == discordUserId) ??
            await AddDiscordUserAsync(discordUserId);

        return discordUser;
    }

    private async Task<DiscordUser>
        AddDiscordUserAsync(ulong discordUserId)
    {
        var discordUser = new DiscordUser { Id = discordUserId };
        await dbContext.DiscordUsers.AddAsync(discordUser);

        await dbContext.SaveChangesAsync();

        return discordUser;
    }

    public async Task<DiscordUser> SetPreferredLocaleAsync(
        ulong discordUserId,
        string? preferredLocale,
        CancellationToken cancellationToken = default
    )
    {
        var discordUser = await dbContext.DiscordUsers
            .FirstOrDefaultAsync(x => x.Id == discordUserId, cancellationToken);

        if (discordUser is null)
        {
            discordUser = new DiscordUser
            {
                Id = discordUserId,
                PreferredLocale = preferredLocale
            };
            await dbContext.DiscordUsers.AddAsync(discordUser, cancellationToken);
        }
        else
        {
            discordUser.PreferredLocale = preferredLocale;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return discordUser;
    }
}
