using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.Core.Infrastructure;
using NetCord;
using NetCord.Rest;
using NetCord.Services.ComponentInteractions;

namespace GitcgNetCord.MainApp.Commands.Interactions;

public static class TcgTrackToggleComponentInteraction
{
    internal sealed record ToggleInteractionResult(
        bool Success,
        string? ErrorMessage,
        MessageProperties? UpdatedMessage
    );

    public static async Task ToggleAsync(
        TrackedMatchService trackedMatchService,
        IMatchNotificationSender notificationSender,
        MatchTypeWhitelistFilter whitelistFilter,
        ButtonInteractionContext context,
        Guid matchId
    )
    {
        var hasCardImage = context.Interaction.Message.Attachments.Any(
            a => string.Equals(a.FileName, MatchNotificationDeliveryService.MatchCardFileName, StringComparison.OrdinalIgnoreCase)
        );

        var outcome = await ExecuteToggleCoreAsync(
            trackedMatchService,
            notificationSender,
            whitelistFilter,
            matchId,
            context.User.Id,
            hasCardImage
        );

        if (!outcome.Success || outcome.UpdatedMessage == null)
        {
            await context.Interaction.SendResponseAsync(
                InteractionCallback.Message(new InteractionMessageProperties
                {
                    Content = outcome.ErrorMessage ?? "Unable to update tracked match statistics.",
                    Flags = MessageFlags.Ephemeral
                })
            );
            return;
        }

        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredModifyMessage
        );

        await context.Interaction.ModifyResponseAsync(m =>
        {
            m.Embeds = outcome.UpdatedMessage.Embeds?.ToList() ?? [];
            m.Components = outcome.UpdatedMessage.Components?.ToList() ?? [];
        });
    }

    internal static async Task<ToggleInteractionResult> ExecuteToggleCoreAsync(
        TrackedMatchService trackedMatchService,
        IMatchNotificationSender notificationSender,
        MatchTypeWhitelistFilter whitelistFilter,
        Guid matchId,
        ulong requestingDiscordUserId,
        bool hasCardImage
    )
    {
        var result = await trackedMatchService.ToggleStatsInclusionAsync(matchId, requestingDiscordUserId);

        if (!result.Found || result.Match == null)
        {
            return new ToggleInteractionResult(false, "Tracked match record was not found.", null);
        }

        if (!result.Authorized)
        {
            return new ToggleInteractionResult(false, "Only the owner of this tracked match can exclude or restore it from statistics.", null);
        }

        if (!result.IsWhitelisted)
        {
            return new ToggleInteractionResult(false, "Non-whitelisted match modes cannot be included in tracked statistics.", null);
        }

        if (!result.IsToggleable)
        {
            return new ToggleInteractionResult(false, "Only teammate invitation matches can be excluded from or restored to statistics.", null);
        }

        var uid = string.IsNullOrWhiteSpace(result.Match.GameUid) ? "Unknown" : result.Match.GameUid;
        var region = string.IsNullOrWhiteSpace(result.Match.Region) ? "os_asia" : result.Match.Region;
        var emojis = hasCardImage ? null : await notificationSender.GetApplicationEmojisMapAsync();
        var notificationContext = await trackedMatchService.GetNotificationContextAsync(uid, region);
        var isToggleable = MatchNotificationDeliveryService.IsToggleableMatch(result.Match, whitelistFilter);

        var embed = MatchNotificationDeliveryService.BuildMatchNotificationEmbed(
            result.Match,
            uid,
            region,
            emojis,
            notificationContext,
            hasCardImage
        );

        var updatedMessage = new MessageProperties().AddEmbeds(embed);
        if (isToggleable)
        {
            var button = new ButtonProperties(
                customId: MatchNotificationDeliveryService.GetToggleCustomId(result.Match.Id),
                label: result.Match.IsStatsIncluded ? "Exclude from Stats" : "Restore to Stats",
                style: result.Match.IsStatsIncluded ? ButtonStyle.Secondary : ButtonStyle.Success
            );
            updatedMessage.AddComponents(new ActionRowProperties { button });
        }

        return new ToggleInteractionResult(true, null, updatedMessage);
    }
}
