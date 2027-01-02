using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.Core.Enums;
using GitcgNetCord.Core.Extensions;
using GitcgNetCord.Core.Localization;
using GitcgNetCord.MainApp.Entities.Repositories;
using GitcgNetCord.MainApp.Enums;
using GitcgNetCord.MainApp.Extensions;
using NetCord;
using NetCord.Rest;
using NetCord.Services.ApplicationCommands;
using Color = System.Drawing.Color;

namespace GitcgNetCord.MainApp.Commands.Slash;

public static class CardCodeChannelSlashCommand
{
    public static async Task AddAsync(
        DiscordCardCodeChannelService channelService,
        IBotLocaleResolver localeResolver,
        IBotLocalizer localizer,
        ApplicationCommandContext context,
        [
            SlashCommandParameter(
                Description = "Channel to register for card code decoding. Defaults to the current channel."
            )
        ]
        Channel? channel = null,
        [
            SlashCommandParameter(
                Description = "Deck visual decode style. Default: ImageGameBackground."
            )
        ]
        SharingDecodeType type = SharingDecodeType.ImageGameBackground
    )
    {
        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredMessage(flags: MessageFlags.Ephemeral)
        );

        var locale = await localeResolver.ResolveInteractionAsync(
            context.User.Id,
            context.Interaction.GuildId,
            context.Interaction.UserLocale
        );

        if (context.Interaction.GuildId is not { } guildId)
        {
            await context.Interaction.ModifyResponseAsync(m =>
            {
                m.Content = localizer.Get(locale, "common.guild_only");
            });
            return;
        }

        if (context.User is GuildInteractionUser guildUser &&
            !guildUser.Permissions.HasFlag(Permissions.ManageGuild) &&
            !guildUser.Permissions.HasFlag(Permissions.Administrator))
        {
            await context.Interaction.ModifyResponseAsync(m => m.Content = localizer.Get(locale, "common.manage_guild_required"));
            return;
        }

        var targetChannelId = channel?.Id ?? context.Channel.Id;

        var result = await channelService.AddAsync(targetChannelId, guildId, type);

        var action = localizer.Get(locale, result.IsNew ? "server.match_channel.registered" : "server.match_channel.updated");
        await context.Interaction.ModifyResponseAsync(m =>
        {
            m.Content = localizer.Format(locale, "server.cardcode.add_success", ("action", action), ("channel_id", targetChannelId), ("style", type));
        });
    }

    public static async Task RemoveAsync(
        DiscordCardCodeChannelService channelService,
        IBotLocaleResolver localeResolver,
        IBotLocalizer localizer,
        ApplicationCommandContext context,
        [
            SlashCommandParameter(
                Description = "Channel to unregister from card code decoding. Defaults to the current channel."
            )
        ]
        Channel? channel = null
    )
    {
        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredMessage(flags: MessageFlags.Ephemeral)
        );

        var locale = await localeResolver.ResolveInteractionAsync(
            context.User.Id,
            context.Interaction.GuildId,
            context.Interaction.UserLocale
        );

        if (context.Interaction.GuildId is not { } guildId)
        {
            await context.Interaction.ModifyResponseAsync(m =>
            {
                m.Content = localizer.Get(locale, "common.guild_only");
            });
            return;
        }

        if (context.User is GuildInteractionUser guildUser &&
            !guildUser.Permissions.HasFlag(Permissions.ManageGuild) &&
            !guildUser.Permissions.HasFlag(Permissions.Administrator))
        {
            await context.Interaction.ModifyResponseAsync(m => m.Content = localizer.Get(locale, "common.manage_guild_required"));
            return;
        }

        var targetChannelId = channel?.Id ?? context.Channel.Id;

        var removed = await channelService.RemoveAsync(targetChannelId);

        await context.Interaction.ModifyResponseAsync(m =>
        {
            m.Content = localizer.Format(
                locale,
                removed ? "server.cardcode.remove_success" : "server.cardcode.remove_empty",
                ("channel_id", targetChannelId)
            );
        });
    }

    public static async Task ListAsync(
        DiscordCardCodeChannelService channelService,
        IBotLocaleResolver localeResolver,
        IBotLocalizer localizer,
        ApplicationCommandContext context
    )
    {
        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredMessage(flags: MessageFlags.Ephemeral)
        );

        var locale = await localeResolver.ResolveInteractionAsync(
            context.User.Id,
            context.Interaction.GuildId,
            context.Interaction.UserLocale
        );

        if (context.Interaction.GuildId is not { } guildId)
        {
            await context.Interaction.ModifyResponseAsync(m =>
            {
                m.Content = localizer.Get(locale, "common.guild_only");
            });
            return;
        }

        if (context.User is GuildInteractionUser guildUser &&
            !guildUser.Permissions.HasFlag(Permissions.ManageGuild) &&
            !guildUser.Permissions.HasFlag(Permissions.Administrator))
        {
            await context.Interaction.ModifyResponseAsync(m => m.Content = localizer.Get(locale, "common.manage_guild_required"));
            return;
        }

        var channels = await channelService.GetByGuildAsync(guildId);

        if (channels.Count == 0)
        {
            await context.Interaction.ModifyResponseAsync(m =>
            {
                m.Content = localizer.Get(locale, "server.cardcode.list_empty");
            });
            return;
        }

        var description = string.Join("\n", channels.Select(c => $"• <#{c.Id}> (`{c.SharingDecodeType}`)"));

        var embed = new EmbedProperties()
            .WithTitle(localizer.Get(locale, "server.cardcode.list_title"))
            .WithColor(Color.Purple.ToNetCordColor())
            .WithDescription(description);

        await context.Interaction.ModifyResponseAsync(m =>
        {
            m.AddEmbeds(embed);
        });
    }
}
