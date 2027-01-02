using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.Core.Localization;
using NetCord;
using NetCord.Rest;
using NetCord.Services.ComponentInteractions;

namespace GitcgNetCord.MainApp.Commands.Interactions;

public static class TcgTrackToggleComponentInteraction
{
    private static readonly IBotLocalizer DefaultLocalizer = new JsonBotLocalizer();

    internal sealed record ToggleInteractionResult(
        bool Success,
        string? ErrorMessage,
        MessageProperties? UpdatedMessage
    );

    public static async Task ToggleAsync(
        TrackedMatchService trackedMatchService,
        IMatchNotificationSender notificationSender,
        MatchTypeWhitelistFilter whitelistFilter,
        IBotLocaleResolver localeResolver,
        IBotLocalizer localizer,
        ButtonInteractionContext context,
        Guid matchId
    )
    {
        var locale = await localeResolver.ResolveInteractionAsync(
            context.User.Id,
            context.Interaction.GuildId,
            context.Interaction.UserLocale
        );

        var hasCardImage = context.Interaction.Message.Attachments.Any(
            a => string.Equals(a.FileName, MatchNotificationDeliveryService.MatchCardFileName, StringComparison.OrdinalIgnoreCase)
        );

        var outcome = await ExecuteToggleCoreAsync(
            trackedMatchService,
            notificationSender,
            whitelistFilter,
            matchId,
            context.User.Id,
            hasCardImage,
            localizer,
            locale
        );

        if (!outcome.Success || outcome.UpdatedMessage == null)
        {
            await context.Interaction.SendResponseAsync(
                InteractionCallback.Message(new InteractionMessageProperties
                {
                    Content = outcome.ErrorMessage ?? localizer.Get(locale, "tcg_track.toggle_not_allowed"),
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
        bool hasCardImage,
        IBotLocalizer? localizer = null,
        string? locale = null
    )
    {
        var loc = localizer ?? DefaultLocalizer;
        var resolvedLocale = BotLocale.Normalize(locale);
        var result = await trackedMatchService.ToggleStatsInclusionAsync(matchId, requestingDiscordUserId);

        if (!result.Found || result.Match == null)
        {
            return new ToggleInteractionResult(false, loc.Get(resolvedLocale, "tcg_track.no_history"), null);
        }

        if (!result.Authorized)
        {
            return new ToggleInteractionResult(false, loc.Get(resolvedLocale, "tcg_track.toggle_forbidden"), null);
        }

        if (!result.IsWhitelisted || !result.IsToggleable)
        {
            return new ToggleInteractionResult(false, loc.Get(resolvedLocale, "tcg_track.toggle_not_allowed"), null);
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
            hasCardImage,
            loc,
            resolvedLocale
        );

        var updatedMessage = new MessageProperties().AddEmbeds(embed);
        if (isToggleable)
        {
            var button = new ButtonProperties(
                customId: MatchNotificationDeliveryService.GetToggleCustomId(result.Match.Id),
                label: loc.Get(resolvedLocale, result.Match.IsStatsIncluded ? "match_notif.btn_exclude" : "match_notif.btn_restore"),
                style: result.Match.IsStatsIncluded ? ButtonStyle.Secondary : ButtonStyle.Success
            );
            updatedMessage.AddComponents(new ActionRowProperties { button });
        }

        return new ToggleInteractionResult(true, null, updatedMessage);
    }
}
