using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.Core.Extensions;
using GitcgNetCord.Core.Localization;
using GitcgNetCord.MainApp.Entities.Repositories;
using GitcgNetCord.MainApp.Extensions;
using NetCord;
using NetCord.Rest;
using NetCord.Services.ApplicationCommands;

namespace GitcgNetCord.MainApp.Commands.Slash;

public static class ServerSlashCommand
{
    private static readonly IBotLocalizer DefaultLocalizer = new JsonBotLocalizer();

    public static async Task OverviewShowAsync(
        DiscordGuildConfigService configService,
        DiscordCardCodeChannelService cardCodeService,
        DiscordDailyReportService reportService,
        MatchTrackingDestinationService destinationService,
        IBotLocaleResolver localeResolver,
        IBotLocalizer localizer,
        ApplicationCommandContext context
    )
    {
        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredMessage(MessageFlags.Ephemeral)
        );

        var locale = await localeResolver.ResolveInteractionAsync(
            context.User.Id,
            context.Interaction.GuildId,
            context.Interaction.UserLocale
        );

        if (await EnsureGuildAdminAsync(context, localizer, locale) is not { } guildId)
            return;

        var config = await configService.GetConfigAsync(guildId);
        var cardCodeChannels = await cardCodeService.GetByGuildAsync(guildId);
        var reportChannels = await reportService.GetReportChannelsByGuildAsync(guildId);
        var matchChannels = await destinationService.GetMatchChannelsByGuildAsync(guildId);

        var embed = BuildOverviewEmbed(config, cardCodeChannels, reportChannels, matchChannels, localizer, locale);
        await context.Interaction.ModifyResponseAsync(m => m.AddEmbeds(embed));
    }

    internal static EmbedProperties BuildOverviewEmbed(
        DiscordGuildConfig? config,
        IReadOnlyList<DiscordCardCodeChannel> cardCodeChannels,
        IReadOnlyList<DiscordDailyReportChannel> reportChannels,
        IReadOnlyList<DiscordMatchTrackingChannel> matchChannels,
        IBotLocalizer? localizer = null,
        string? locale = null
    )
    {
        var loc = localizer ?? DefaultLocalizer;
        var resolvedLocale = BotLocale.Normalize(locale);

        var inviteValue = config != null && !string.IsNullOrWhiteSpace(config.InviteUrl)
            ? loc.Format(resolvedLocale, "server.overview.invite_set", ("url", config.InviteUrl), ("ts", (config.UpdatedAt ?? config.CreatedAt).ToUnixTimeSeconds()))
            : loc.Get(resolvedLocale, "server.overview.invite_empty");

        var languageValue = config?.DefaultLocale is not null
            ? loc.Format(resolvedLocale, "server.overview.language_set", ("language", BotLocale.GetDisplayLabel(config.DefaultLocale, loc, resolvedLocale)))
            : loc.Get(resolvedLocale, "server.overview.language_empty");

        var cardCodeValue = cardCodeChannels.Count > 0
            ? string.Join("\n", cardCodeChannels.Select(c => $"• <#{c.Id}> (`{c.SharingDecodeType}`)"))
            : loc.Get(resolvedLocale, "server.overview.cardcode_empty");

        var reportValue = reportChannels.Count > 0
            ? string.Join("\n", reportChannels.Select(c => loc.Format(resolvedLocale, "server.overview.added_item", ("id", c.Id), ("ts", c.CreatedAt.ToUnixTimeSeconds()))))
            : loc.Get(resolvedLocale, "server.overview.report_empty");

        var matchChannelValue = matchChannels.Count > 0
            ? string.Join("\n", matchChannels.Select(c => loc.Format(resolvedLocale, "server.overview.added_item", ("id", c.Id), ("ts", c.CreatedAt.ToUnixTimeSeconds()))))
            : loc.Get(resolvedLocale, "server.overview.match_empty");

        var quickCommandsValue = loc.Get(resolvedLocale, "server.overview.quick_commands");

        return new EmbedProperties()
            .WithTitle(loc.Get(resolvedLocale, "server.overview.title"))
            .WithColor(System.Drawing.Color.Green.ToNetCordColor())
            .AddFields(
                new EmbedFieldProperties().WithName(loc.Get(resolvedLocale, "server.overview.field_invite")).WithValue(inviteValue),
                new EmbedFieldProperties().WithName(loc.Get(resolvedLocale, "server.overview.field_language")).WithValue(languageValue),
                new EmbedFieldProperties().WithName(loc.Format(resolvedLocale, "server.overview.field_cardcode", ("count", cardCodeChannels.Count))).WithValue(cardCodeValue),
                new EmbedFieldProperties().WithName(loc.Format(resolvedLocale, "server.overview.field_report", ("count", reportChannels.Count))).WithValue(reportValue),
                new EmbedFieldProperties().WithName(loc.Format(resolvedLocale, "server.overview.field_match", ("count", matchChannels.Count))).WithValue(matchChannelValue),
                new EmbedFieldProperties().WithName(loc.Get(resolvedLocale, "server.overview.field_quick")).WithValue(quickCommandsValue)
            );
    }

    public static async Task LanguageSetAsync(
        DiscordGuildConfigService configService,
        IBotLocaleResolver localeResolver,
        IBotLocalizer localizer,
        ApplicationCommandContext context,
        [SlashCommandParameter(Description = "Default bot language for this server (auto, en-US, or vi-VN).")]
        string locale
    )
    {
        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredMessage(MessageFlags.Ephemeral)
        );

        var currentLocale = await localeResolver.ResolveInteractionAsync(
            context.User.Id,
            context.Interaction.GuildId,
            context.Interaction.UserLocale
        );

        if (await EnsureGuildAdminAsync(context, localizer, currentLocale) is not { } guildId)
            return;

        if (!BotLocale.TryNormalizePreference(locale, out var normalized))
        {
            await context.Interaction.ModifyResponseAsync(m =>
                m.Content = localizer.Get(currentLocale, "common.invalid_locale"));
            return;
        }

        await configService.SetDefaultLocaleAsync(guildId, normalized);
        await localeResolver.InvalidateGuildAsync(guildId);

        var updatedLocale = await localeResolver.ResolveInteractionAsync(
            context.User.Id,
            guildId,
            context.Interaction.UserLocale
        );

        var message = normalized is null
            ? localizer.Get(updatedLocale, "server.language.reset_success")
            : localizer.Format(updatedLocale, "server.language.set_success", ("language", BotLocale.GetDisplayLabel(normalized, localizer, updatedLocale)));

        await context.Interaction.ModifyResponseAsync(m => m.Content = message);
    }

    public static async Task LanguageViewAsync(
        DiscordGuildConfigService configService,
        IBotLocaleResolver localeResolver,
        IBotLocalizer localizer,
        ApplicationCommandContext context
    )
    {
        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredMessage(MessageFlags.Ephemeral)
        );

        var currentLocale = await localeResolver.ResolveInteractionAsync(
            context.User.Id,
            context.Interaction.GuildId,
            context.Interaction.UserLocale
        );

        if (await EnsureGuildAdminAsync(context, localizer, currentLocale) is not { } guildId)
            return;

        var config = await configService.GetConfigAsync(guildId);
        var message = config?.DefaultLocale is null
            ? localizer.Get(currentLocale, "server.language.view_auto")
            : localizer.Format(currentLocale, "server.language.view_set", ("language", BotLocale.GetDisplayLabel(config.DefaultLocale, localizer, currentLocale)));

        await context.Interaction.ModifyResponseAsync(m => m.Content = message);
    }

    public static async Task LanguageResetAsync(
        DiscordGuildConfigService configService,
        IBotLocaleResolver localeResolver,
        IBotLocalizer localizer,
        ApplicationCommandContext context
    )
    {
        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredMessage(MessageFlags.Ephemeral)
        );

        var currentLocale = await localeResolver.ResolveInteractionAsync(
            context.User.Id,
            context.Interaction.GuildId,
            context.Interaction.UserLocale
        );

        if (await EnsureGuildAdminAsync(context, localizer, currentLocale) is not { } guildId)
            return;

        await configService.SetDefaultLocaleAsync(guildId, null);
        await localeResolver.InvalidateGuildAsync(guildId);

        var updatedLocale = await localeResolver.ResolveInteractionAsync(
            context.User.Id,
            guildId,
            context.Interaction.UserLocale
        );

        await context.Interaction.ModifyResponseAsync(m =>
            m.Content = localizer.Get(updatedLocale, "server.language.reset_success"));
    }

    public static async Task MatchChannelAddAsync(
        MatchTrackingDestinationService destinationService,
        IBotLocaleResolver localeResolver,
        IBotLocalizer localizer,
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

        var locale = await localeResolver.ResolveInteractionAsync(
            context.User.Id,
            context.Interaction.GuildId,
            context.Interaction.UserLocale
        );

        if (await EnsureGuildAdminAsync(context, localizer, locale) is not { } guildId)
            return;

        var targetChannel = channel ?? context.Channel;
        var (channelId, errorMsg) = ResolveDirectMatchChannelTarget(targetChannel, guildId, localizer, locale);
        if (errorMsg != null)
        {
            await context.Interaction.ModifyResponseAsync(m => m.Content = errorMsg);
            return;
        }

        var (_, isNew) = await destinationService.AddMatchChannelAsync(channelId, guildId);
        var action = localizer.Get(locale, isNew ? "server.match_channel.registered" : "server.match_channel.updated");

        await context.Interaction.ModifyResponseAsync(m =>
        {
            m.Content = localizer.Format(locale, "server.match_channel.add_success", ("action", action), ("channel_id", channelId));
        });
    }

    public static async Task MatchChannelRemoveAsync(
        MatchTrackingDestinationService destinationService,
        IBotLocaleResolver localeResolver,
        IBotLocalizer localizer,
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

        var locale = await localeResolver.ResolveInteractionAsync(
            context.User.Id,
            context.Interaction.GuildId,
            context.Interaction.UserLocale
        );

        if (await EnsureGuildAdminAsync(context, localizer, locale) is not { } guildId)
            return;

        var targetChannel = channel ?? context.Channel;
        var (channelId, errorMsg) = ResolveDirectMatchChannelTarget(targetChannel, guildId, localizer, locale);
        if (errorMsg != null)
        {
            await context.Interaction.ModifyResponseAsync(m => m.Content = errorMsg);
            return;
        }

        var removed = await destinationService.RemoveMatchChannelAsync(channelId, guildId);
        await context.Interaction.ModifyResponseAsync(m =>
        {
            m.Content = localizer.Format(
                locale,
                removed ? "server.match_channel.remove_success" : "server.match_channel.remove_empty",
                ("channel_id", channelId)
            );
        });
    }

    public static async Task MatchChannelListAsync(
        MatchTrackingDestinationService destinationService,
        IBotLocaleResolver localeResolver,
        IBotLocalizer localizer,
        ApplicationCommandContext context
    )
    {
        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredMessage(MessageFlags.Ephemeral)
        );

        var locale = await localeResolver.ResolveInteractionAsync(
            context.User.Id,
            context.Interaction.GuildId,
            context.Interaction.UserLocale
        );

        if (await EnsureGuildAdminAsync(context, localizer, locale) is not { } guildId)
            return;

        var channels = await destinationService.GetMatchChannelsByGuildAsync(guildId);
        if (channels.Count == 0)
        {
            await context.Interaction.ModifyResponseAsync(m =>
            {
                m.Content = localizer.Get(locale, "server.match_channel.list_empty");
            });
            return;
        }

        var embed = BuildMatchChannelsListEmbed(channels, localizer, locale);
        await context.Interaction.ModifyResponseAsync(m => m.AddEmbeds(embed));
    }

    internal static EmbedProperties BuildMatchChannelsListEmbed(
        IReadOnlyList<DiscordMatchTrackingChannel> channels,
        IBotLocalizer? localizer = null,
        string? locale = null
    )
    {
        var loc = localizer ?? DefaultLocalizer;
        var resolvedLocale = BotLocale.Normalize(locale);
        var description = string.Join("\n", channels.Select(c => loc.Format(resolvedLocale, "server.overview.added_item", ("id", c.Id), ("ts", c.CreatedAt.ToUnixTimeSeconds()))));
        return new EmbedProperties()
            .WithTitle(loc.Get(resolvedLocale, "server.match_channel.list_title"))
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
        ulong guildId,
        IBotLocalizer? localizer = null,
        string? locale = null
    )
    {
        var loc = localizer ?? DefaultLocalizer;
        var resolvedLocale = BotLocale.Normalize(locale);

        if (targetChannel is not TextGuildChannel || targetChannel is GuildThread)
        {
            return (0, loc.Get(resolvedLocale, "server.match_channel.invalid_type"));
        }

        if (targetChannel is IGuildChannel guildChannel && guildChannel.GuildId != guildId)
        {
            return (0, loc.Get(resolvedLocale, "common.channel_not_in_guild"));
        }

        return (targetChannel.Id, null);
    }

    private static async Task<ulong?> EnsureGuildAdminAsync(
        ApplicationCommandContext context,
        IBotLocalizer localizer,
        string locale
    )
    {
        if (context.Interaction.GuildId is not { } guildId)
        {
            await context.Interaction.ModifyResponseAsync(m => m.Content = localizer.Get(locale, "common.guild_only"));
            return null;
        }

        if (!IsAuthorizedGuildAdmin(context.User))
        {
            await context.Interaction.ModifyResponseAsync(m => m.Content = localizer.Get(locale, "common.manage_guild_required"));
            return null;
        }

        return guildId;
    }

    public static async Task InviteSetAsync(
        DiscordGuildConfigService configService,
        IBotLocaleResolver localeResolver,
        IBotLocalizer localizer,
        ApplicationCommandContext context,
        [SlashCommandParameter(Description = "Public Discord invite URL (e.g. https://discord.gg/xyz).")]
        string url
    )
    {
        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredMessage(MessageFlags.Ephemeral)
        );

        var locale = await localeResolver.ResolveInteractionAsync(
            context.User.Id,
            context.Interaction.GuildId,
            context.Interaction.UserLocale
        );

        if (await EnsureGuildAdminAsync(context, localizer, locale) is not { } guildId)
            return;

        var cleanUrl = url.Trim();
        if (!Uri.TryCreate(cleanUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            await context.Interaction.ModifyResponseAsync(m =>
                m.Content = localizer.Get(locale, "server.invite.invalid_url"));
            return;
        }

        await configService.SetInviteUrlAsync(guildId, cleanUrl);

        await context.Interaction.ModifyResponseAsync(m =>
        {
            m.Content = localizer.Format(locale, "server.invite.set_success", ("url", cleanUrl));
        });
    }

    public static async Task InviteViewAsync(
        DiscordGuildConfigService configService,
        IBotLocaleResolver localeResolver,
        IBotLocalizer localizer,
        ApplicationCommandContext context
    )
    {
        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredMessage(MessageFlags.Ephemeral)
        );

        var locale = await localeResolver.ResolveInteractionAsync(
            context.User.Id,
            context.Interaction.GuildId,
            context.Interaction.UserLocale
        );

        if (await EnsureGuildAdminAsync(context, localizer, locale) is not { } guildId)
            return;

        var config = await configService.GetConfigAsync(guildId);
        if (config == null || string.IsNullOrWhiteSpace(config.InviteUrl))
        {
            await context.Interaction.ModifyResponseAsync(m => m.Content = localizer.Get(locale, "server.invite.view_empty"));
            return;
        }

        var timestamp = (config.UpdatedAt ?? config.CreatedAt).ToUnixTimeSeconds();
        var embed = new EmbedProperties()
            .WithTitle(localizer.Get(locale, "server.invite.view_title"))
            .WithColor(System.Drawing.Color.Green.ToNetCordColor())
            .AddFields(
                new EmbedFieldProperties().WithName(localizer.Get(locale, "server.invite.field_url")).WithValue(config.InviteUrl),
                new EmbedFieldProperties().WithName(localizer.Get(locale, "server.invite.field_updated")).WithValue($"<t:{timestamp}:R>")
            );

        await context.Interaction.ModifyResponseAsync(m => m.AddEmbeds(embed));
    }

    public static async Task InviteRemoveAsync(
        DiscordGuildConfigService configService,
        IBotLocaleResolver localeResolver,
        IBotLocalizer localizer,
        ApplicationCommandContext context
    )
    {
        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredMessage(MessageFlags.Ephemeral)
        );

        var locale = await localeResolver.ResolveInteractionAsync(
            context.User.Id,
            context.Interaction.GuildId,
            context.Interaction.UserLocale
        );

        if (await EnsureGuildAdminAsync(context, localizer, locale) is not { } guildId)
            return;

        var removed = await configService.RemoveInviteUrlAsync(guildId);
        await context.Interaction.ModifyResponseAsync(m =>
        {
            m.Content = localizer.Get(locale, removed ? "server.invite.removed" : "server.invite.remove_empty");
        });
    }
}
