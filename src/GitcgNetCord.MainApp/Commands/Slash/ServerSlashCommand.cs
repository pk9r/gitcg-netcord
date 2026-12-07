using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.MainApp.Entities.Repositories;
using GitcgNetCord.Core.Extensions;
using GitcgNetCord.MainApp.Extensions;
using NetCord;
using NetCord.Rest;
using NetCord.Services.ApplicationCommands;

namespace GitcgNetCord.MainApp.Commands.Slash;

public static class ServerSlashCommand
{
    public static async Task OverviewShowAsync(
        DiscordGuildConfigService configService,
        DiscordCardCodeChannelService cardCodeService,
        DiscordDailyReportService reportService,
        MatchTrackingDestinationService destinationService,
        ApplicationCommandContext context
    )
    {
        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredMessage(MessageFlags.Ephemeral)
        );

        if (await EnsureGuildAdminAsync(context) is not { } guildId)
            return;

        var config = await configService.GetConfigAsync(guildId);
        var cardCodeChannels = await cardCodeService.GetByGuildAsync(guildId);
        var reportChannels = await reportService.GetReportChannelsByGuildAsync(guildId);
        var matchChannels = await destinationService.GetMatchChannelsByGuildAsync(guildId);

        var embed = BuildOverviewEmbed(config, cardCodeChannels, reportChannels, matchChannels);
        await context.Interaction.ModifyResponseAsync(m => m.AddEmbeds(embed));
    }

    internal static EmbedProperties BuildOverviewEmbed(
        DiscordGuildConfig? config,
        IReadOnlyList<DiscordCardCodeChannel> cardCodeChannels,
        IReadOnlyList<DiscordDailyReportChannel> reportChannels,
        IReadOnlyList<DiscordMatchTrackingChannel> matchChannels
    )
    {
        var inviteValue = config != null && !string.IsNullOrWhiteSpace(config.InviteUrl)
            ? $"{config.InviteUrl} (Updated: <t:{(config.UpdatedAt ?? config.CreatedAt).ToUnixTimeSeconds()}:R>)"
            : "*Not configured* — Use `/server invite set <url>` to configure.";

        var cardCodeValue = cardCodeChannels.Count > 0
            ? string.Join("\n", cardCodeChannels.Select(c => $"• <#{c.Id}> (`{c.SharingDecodeType}`)"))
            : "*None registered* — Use `/server cardcode add [channel] [style]` to register.";

        var reportValue = reportChannels.Count > 0
            ? string.Join("\n", reportChannels.Select(c => $"• <#{c.Id}> (Added: <t:{c.CreatedAt.ToUnixTimeSeconds()}:d>)"))
            : "*None registered* — Use `/server report-channel add [channel]` to register.";

        var matchChannelValue = matchChannels.Count > 0
            ? string.Join("\n", matchChannels.Select(c => $"• <#{c.Id}> (Added: <t:{c.CreatedAt.ToUnixTimeSeconds()}:d>)"))
            : "*None registered* — Use `/server match-channel add [channel]` to register.";

        const string quickCommandsValue =
            "• `/server overview show` — Show this overview\n" +
            "• `/server invite set <url>` — Set server invite URL\n" +
            "• `/server cardcode add [channel] [style]` — Register card code channel\n" +
            "• `/server report-channel add [channel]` — Register daily report parent channel\n" +
            "• `/server match-channel add [channel]` — Register direct match-tracking channel";

        return new EmbedProperties()
            .WithTitle("Server Configuration Overview")
            .WithColor(System.Drawing.Color.Green.ToNetCordColor())
            .AddFields(
                new EmbedFieldProperties().WithName("🔗 Server Invite URL").WithValue(inviteValue),
                new EmbedFieldProperties().WithName($"🃏 Card Code Channels ({cardCodeChannels.Count})").WithValue(cardCodeValue),
                new EmbedFieldProperties().WithName($"📊 Daily Report Channels ({reportChannels.Count})").WithValue(reportValue),
                new EmbedFieldProperties().WithName($"🎯 Match Tracking Channels ({matchChannels.Count})").WithValue(matchChannelValue),
                new EmbedFieldProperties().WithName("💡 Quick Admin Commands").WithValue(quickCommandsValue)
            );
    }

    public static async Task MatchChannelAddAsync(
        MatchTrackingDestinationService destinationService,
        ApplicationCommandContext context,
        [SlashCommandParameter(
            Description = "Text channel to approve for direct match tracking. Defaults to current channel.",
            AllowedChannelTypes = [ChannelType.TextGuildChannel, ChannelType.AnnouncementGuildChannel]
        )]
        Channel? channel = null
    )
    {
        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredMessage(MessageFlags.Ephemeral)
        );

        if (await EnsureGuildAdminAsync(context) is not { } guildId)
            return;

        var targetChannel = channel ?? context.Channel;
        var (channelId, errorMsg) = ResolveDirectMatchChannelTarget(targetChannel, guildId);
        if (errorMsg != null)
        {
            await context.Interaction.ModifyResponseAsync(m => m.Content = errorMsg);
            return;
        }

        var (_, isNew) = await destinationService.AddMatchChannelAsync(channelId, guildId);
        var action = isNew ? "registered" : "updated";

        await context.Interaction.ModifyResponseAsync(m =>
        {
            m.Content =
                $"Successfully {action} <#{channelId}> as an approved direct match-tracking channel. " +
                "Members can now run `/tcg-track subscribe` for this channel (ensure the bot has `View Channel` and `Send Messages` permissions there).";
        });
    }

    public static async Task MatchChannelRemoveAsync(
        MatchTrackingDestinationService destinationService,
        ApplicationCommandContext context,
        [SlashCommandParameter(
            Description = "Direct match-tracking channel to unregister. Defaults to current channel.",
            AllowedChannelTypes = [ChannelType.TextGuildChannel, ChannelType.AnnouncementGuildChannel]
        )]
        Channel? channel = null
    )
    {
        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredMessage(MessageFlags.Ephemeral)
        );

        if (await EnsureGuildAdminAsync(context) is not { } guildId)
            return;

        var targetChannel = channel ?? context.Channel;
        var (channelId, errorMsg) = ResolveDirectMatchChannelTarget(targetChannel, guildId);
        if (errorMsg != null)
        {
            await context.Interaction.ModifyResponseAsync(m => m.Content = errorMsg);
            return;
        }

        var removed = await destinationService.RemoveMatchChannelAsync(channelId, guildId);
        await context.Interaction.ModifyResponseAsync(m =>
        {
            m.Content = removed
                ? $"Successfully removed <#{channelId}> from approved direct match-tracking channels and disabled active subscriptions targeting it."
                : $"Channel <#{channelId}> was not registered as an approved direct match-tracking channel.";
        });
    }

    public static async Task MatchChannelListAsync(
        MatchTrackingDestinationService destinationService,
        ApplicationCommandContext context
    )
    {
        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredMessage(MessageFlags.Ephemeral)
        );

        if (await EnsureGuildAdminAsync(context) is not { } guildId)
            return;

        var channels = await destinationService.GetMatchChannelsByGuildAsync(guildId);
        if (channels.Count == 0)
        {
            await context.Interaction.ModifyResponseAsync(m =>
            {
                m.Content = "No direct match-tracking channels are currently registered for this server.";
            });
            return;
        }

        var embed = BuildMatchChannelsListEmbed(channels);
        await context.Interaction.ModifyResponseAsync(m => m.AddEmbeds(embed));
    }

    internal static EmbedProperties BuildMatchChannelsListEmbed(
        IReadOnlyList<DiscordMatchTrackingChannel> channels
    )
    {
        var description = string.Join("\n", channels.Select(c => $"• <#{c.Id}> (Added: <t:{c.CreatedAt.ToUnixTimeSeconds()}:d>)"));
        return new EmbedProperties()
            .WithTitle("Approved Direct Match-Tracking Channels")
            .WithColor(System.Drawing.Color.Green.ToNetCordColor())
            .WithDescription(description);
    }

    internal static bool IsAuthorizedGuildAdmin(User user)
    {
        if (user is not GuildInteractionUser guildUser)
            return false;

        return guildUser.Permissions.HasFlag(Permissions.ManageGuild) ||
               guildUser.Permissions.HasFlag(Permissions.Administrator);
    }

    internal static (ulong ChannelId, string? ErrorMessage) ResolveDirectMatchChannelTarget(
        Channel targetChannel,
        ulong guildId
    )
    {
        if (targetChannel is not TextGuildChannel || targetChannel is GuildThread)
        {
            return (
                0,
                "Only standard guild text or announcement channels can be registered for direct match tracking. Threads, forums, voice, and category channels are not supported."
            );
        }

        if (targetChannel is IGuildChannel guildChannel && guildChannel.GuildId != guildId)
        {
            return (0, "The selected channel does not belong to this server.");
        }

        return (targetChannel.Id, null);
    }

    private static async Task<ulong?> EnsureGuildAdminAsync(ApplicationCommandContext context)
    {
        if (context.Interaction.GuildId is not { } guildId)
        {
            await context.Interaction.ModifyResponseAsync(m => m.Content = "This command can only be used in a server.");
            return null;
        }

        if (!IsAuthorizedGuildAdmin(context.User))
        {
            await context.Interaction.ModifyResponseAsync(m => m.Content = "You do not have permission to manage server settings (ManageGuild).");
            return null;
        }

        return guildId;
    }

    public static async Task InviteSetAsync(
        DiscordGuildConfigService configService,
        ApplicationCommandContext context,
        [SlashCommandParameter(Description = "Public Discord invite URL (e.g. https://discord.gg/xyz).")]
        string url
    )
    {
        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredMessage(MessageFlags.Ephemeral)
        );

        if (context.Interaction.GuildId is not { } guildId)
        {
            await context.Interaction.ModifyResponseAsync(m => m.Content = "This command can only be used in a server.");
            return;
        }

        if (context.User is GuildInteractionUser guildUser &&
            !guildUser.Permissions.HasFlag(Permissions.ManageGuild) &&
            !guildUser.Permissions.HasFlag(Permissions.Administrator))
        {
            await context.Interaction.ModifyResponseAsync(m => m.Content = "You do not have permission to manage server settings (ManageGuild).");
            return;
        }

        var cleanUrl = url.Trim();
        if (!Uri.TryCreate(cleanUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            await context.Interaction.ModifyResponseAsync(m =>
                m.Content = "Invalid invite URL. Please provide a valid HTTP or HTTPS Discord invite link (e.g. https://discord.gg/xyz).");
            return;
        }

        await configService.SetInviteUrlAsync(guildId, cleanUrl);

        await context.Interaction.ModifyResponseAsync(m =>
        {
            m.Content = $"Successfully configured server invite URL to: {cleanUrl}";
        });
    }

    public static async Task InviteViewAsync(
        DiscordGuildConfigService configService,
        ApplicationCommandContext context
    )
    {
        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredMessage(MessageFlags.Ephemeral)
        );

        if (context.Interaction.GuildId is not { } guildId)
        {
            await context.Interaction.ModifyResponseAsync(m => m.Content = "This command can only be used in a server.");
            return;
        }

        if (context.User is GuildInteractionUser guildUser &&
            !guildUser.Permissions.HasFlag(Permissions.ManageGuild) &&
            !guildUser.Permissions.HasFlag(Permissions.Administrator))
        {
            await context.Interaction.ModifyResponseAsync(m => m.Content = "You do not have permission to manage server settings (ManageGuild).");
            return;
        }

        var config = await configService.GetConfigAsync(guildId);
        if (config == null || string.IsNullOrWhiteSpace(config.InviteUrl))
        {
            await context.Interaction.ModifyResponseAsync(m => m.Content = "No invite URL is currently configured for this server.");
            return;
        }

        var timestamp = (config.UpdatedAt ?? config.CreatedAt).ToUnixTimeSeconds();
        var embed = new EmbedProperties()
            .WithTitle("Server Invite Configuration")
            .WithColor(System.Drawing.Color.Green.ToNetCordColor())
            .AddFields(
                new EmbedFieldProperties().WithName("Invite URL").WithValue(config.InviteUrl),
                new EmbedFieldProperties().WithName("Last Updated").WithValue($"<t:{timestamp}:R>")
            );

        await context.Interaction.ModifyResponseAsync(m => m.AddEmbeds(embed));
    }

    public static async Task InviteRemoveAsync(
        DiscordGuildConfigService configService,
        ApplicationCommandContext context
    )
    {
        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredMessage(MessageFlags.Ephemeral)
        );

        if (context.Interaction.GuildId is not { } guildId)
        {
            await context.Interaction.ModifyResponseAsync(m => m.Content = "This command can only be used in a server.");
            return;
        }

        if (context.User is GuildInteractionUser guildUser &&
            !guildUser.Permissions.HasFlag(Permissions.ManageGuild) &&
            !guildUser.Permissions.HasFlag(Permissions.Administrator))
        {
            await context.Interaction.ModifyResponseAsync(m => m.Content = "You do not have permission to manage server settings (ManageGuild).");
            return;
        }

        var removed = await configService.RemoveInviteUrlAsync(guildId);
        await context.Interaction.ModifyResponseAsync(m =>
        {
            m.Content = removed
                ? "Successfully removed the server invite URL."
                : "No invite URL was configured for this server.";
        });
    }
}
