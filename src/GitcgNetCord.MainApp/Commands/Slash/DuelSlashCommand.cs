using GitcgNetCord.Core.Enums;
using GitcgNetCord.Core.Localization;
using GitcgNetCord.MainApp.Enums;
using NetCord;
using NetCord.Rest;
using NetCord.Services.ApplicationCommands;

namespace GitcgNetCord.MainApp.Commands.Slash;

public static class DuelSlashCommand
{
    public static async Task ExecuteAsync(
        IServiceProvider serviceProvider,
        IBotLocaleResolver localeResolver,
        IBotLocalizer localizer,
        ApplicationCommandContext context,
        [
            SlashCommandParameter(
                Description = "Discord user to duel."
            )
        ]
        GuildUser opponent,
        [
            SlashCommandParameter(
                Description = "Duel type."
            )
        ]
        DuelType type
    )
    {
        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredMessage()
        );

        var locale = await localeResolver.ResolveInteractionAsync(
            context.User.Id,
            context.Interaction.GuildId,
            context.Interaction.UserLocale
        );

        await context.Interaction.ModifyResponseAsync(message =>
        {
            message.Content = localizer.Format(
                locale,
                "duel.challenge_body",
                ("challenger", context.User),
                ("opponent", opponent)
            );

            message.AddComponents(
                new ActionRowProperties()
                {
                    new ButtonProperties(
                        customId: "accept-duel",
                        label: localizer.Get(locale, "duel.btn_accept"),
                        style: ButtonStyle.Success
                    ),
                    new ButtonProperties(
                        customId: "decline-duel",
                        label: localizer.Get(locale, "common.cancel"),
                        style: ButtonStyle.Danger
                    )
                }
            );
        });
    }
}