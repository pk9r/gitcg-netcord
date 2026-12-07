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
}
