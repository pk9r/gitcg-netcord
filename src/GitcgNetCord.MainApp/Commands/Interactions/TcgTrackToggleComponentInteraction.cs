using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.MainApp.Entities.Repositories;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.MainApp.Infrastructure;
using Microsoft.EntityFrameworkCore;
using NetCord;
using NetCord.Rest;
using NetCord.Services.ComponentInteractions;

namespace GitcgNetCord.MainApp.Commands.Interactions;

public static class TcgTrackToggleComponentInteraction
{
    public static async Task ToggleAsync(
        TrackedMatchService trackedMatchService,
        AppDbContext dbContext,
        IMatchNotificationSender notificationSender,
        ButtonInteractionContext context,
        Guid matchId
    )
    {
        var result = await trackedMatchService.ToggleStatsInclusionAsync(matchId, context.User.Id);

        if (!result.Found || result.Match == null)
        {
            await context.Interaction.SendResponseAsync(
                InteractionCallback.Message(new InteractionMessageProperties
                {
                    Content = "Tracked match record was not found.",
                    Flags = MessageFlags.Ephemeral
                })
            );
            return;
        }

        if (!result.Authorized)
        {
            await context.Interaction.SendResponseAsync(
                InteractionCallback.Message(new InteractionMessageProperties
                {
                    Content = "Only the owner of this tracked match can exclude or restore it from statistics.",
                    Flags = MessageFlags.Ephemeral
                })
            );
            return;
        }

        if (!result.IsWhitelisted)
        {
            await context.Interaction.SendResponseAsync(
                InteractionCallback.Message(new InteractionMessageProperties
                {
                    Content = "Non-whitelisted match modes cannot be included in tracked statistics.",
                    Flags = MessageFlags.Ephemeral
                })
            );
            return;
        }

        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredModifyMessage
        );

        var account = result.Match.HoyolabAccountId.HasValue
            ? await dbContext.HoyolabAccounts
                .AsNoTracking()
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(x => x.Id == result.Match.HoyolabAccountId.Value)
            : null;

        var uid = account?.GameRoleId ?? "Unknown";
        var region = account?.Region ?? "os_asia";
        var emojis = await notificationSender.GetApplicationEmojisMapAsync();

        var updatedMessage = MatchNotificationDeliveryService.BuildMatchNotificationMessage(
            result.Match,
            uid,
            region,
            emojis
        );

        await context.Interaction.ModifyResponseAsync(m =>
        {
            m.Embeds = updatedMessage.Embeds?.ToList() ?? [];
            m.Components = updatedMessage.Components?.ToList() ?? [];
        });
    }
}
