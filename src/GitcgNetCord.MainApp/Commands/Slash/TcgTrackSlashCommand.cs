using SharedUtils;
using System.Globalization;
using System.Text;
using GitcgNetCord.MainApp.Commands.Autocompletes;
using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.Core.Enums;
using GitcgNetCord.MainApp.Entities.Repositories;
using GitcgNetCord.Core.Extensions;
using GitcgNetCord.MainApp.Extensions;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.MainApp.Infrastructure;
using GitcgNetCord.Core.Infrastructure.HoyolabServices;
using GitcgNetCord.MainApp.Infrastructure.HoyolabServices;
using NetCord;
using NetCord.Gateway;
using NetCord.Rest;
using NetCord.Services.ApplicationCommands;
using Color = System.Drawing.Color;

namespace GitcgNetCord.MainApp.Commands.Slash;

public static class TcgTrackSlashCommand
{
    private const string ThreadPermissionDeniedMessage =
        "Only the owner or an existing subscriber of this thread can manage subscriptions here.";

    public static async Task EnableAsync(
        ActiveHoyolabAccountService activeAccountService,
        HoyolabAccountService accountService,
        MatchTrackingProcessor trackingProcessor,
        MatchTrackingDestinationService destinationService,
        ApplicationCommandContext context,
        [SlashCommandParameter(
            Description = "Hoyolab account UID (defaults to active account).",
            AutocompleteProviderType = typeof(HoyolabAccountAutocompleteProvider)
        )]
        string? account = null
    )
    {
        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredMessage(MessageFlags.Ephemeral)
        );

        var (targetAccount, errorMsg) = await ResolveUserAccountAsync(
            activeAccountService, accountService, context.User.Id, account
        );

        if (targetAccount == null)
        {
            await ModifyErrorEmbedAsync(context, errorMsg!);
            return;
        }

        var enableResult = await EnableTrackingCoreAsync(
            trackingProcessor,
            destinationService,
            context.Client.Rest,
            targetAccount,
            context.User.Id
        );

        if (!enableResult.Success)
        {
            await ModifyErrorEmbedAsync(context, enableResult.ErrorMessage!);
            return;
        }

        if (enableResult.DmBlockedWarning)
        {
            await context.Interaction.ModifyResponseAsync(m =>
            {
                m.AddEmbeds(new EmbedProperties()
                    .WithTitle("Match Tracking Enabled (Destination Needed)")
                    .WithColor(Color.Orange.ToNetCordColor())
                    .WithDescription(
                        $"Periodic TCG match tracking is now **enabled** for UID `{targetAccount.GameRoleId}` ({enableResult.BaselineCount} current match(es) seeded as baseline).\n\n" +
                        "However, I could not open a Direct Message channel with you. Please enable **Allow direct messages from server members** in your Discord privacy settings, or run `/tcg-track subscribe` targeting an approved server channel or thread."
                    )
                );
            });
            return;
        }

        var destSummary = string.Join(", ", enableResult.ActiveDestinations.Select(d => d.GuildId == 0 ? "Direct Messages" : $"<#{d.DestinationId}>"));
        await context.Interaction.ModifyResponseAsync(m =>
        {
            m.AddEmbeds(new EmbedProperties()
                .WithTitle("TCG Match Tracking Enabled")
                .WithColor(Color.Green.ToNetCordColor())
                .WithDescription(
                    $"Periodic TCG match tracking is now **enabled** for UID `{targetAccount.GameRoleId}` ({targetAccount.Region}).\n" +
                    $"Seeded **{enableResult.BaselineCount}** existing match(es) silently as baseline."
                )
                .AddFields(
                    new EmbedFieldProperties().WithName("Notification Destinations").WithValue(destSummary)
                )
            );
        });
    }

    internal sealed record EnableTrackingResult(
        bool Success,
        int BaselineCount,
        IReadOnlyList<MatchTrackingDestination> ActiveDestinations,
        bool DmBlockedWarning,
        string? ErrorMessage
    );

    internal static async Task<EnableTrackingResult> EnableTrackingCoreAsync(
        MatchTrackingProcessor trackingProcessor,
        MatchTrackingDestinationService destinationService,
        RestClient rest,
        HoyolabAccount targetAccount,
        ulong discordUserId
    )
    {
        IReadOnlyList<string> baseline;
        try
        {
            baseline = await trackingProcessor.SeedBaselineAndEnableAsync(targetAccount);
        }
        catch (Exception ex)
        {
            return new EnableTrackingResult(false, 0, [], false, $"Failed to initialize match tracking from HoYoLAB: {ex.Message}");
        }

        var activeDestinations = await destinationService.GetActiveDestinationsForAccountAsync(targetAccount.Id);
        var dmBlockedWarning = false;

        if (activeDestinations.Count == 0)
        {
            try
            {
                var dmChannel = await rest.GetDMChannelAsync(discordUserId);
                await destinationService.SubscribeDmAsync(dmChannel.Id, discordUserId, targetAccount.Id);
                activeDestinations = await destinationService.GetActiveDestinationsForAccountAsync(targetAccount.Id);
            }
            catch (RestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.Forbidden)
            {
                dmBlockedWarning = true;
            }
        }

        return new EnableTrackingResult(true, baseline.Count, activeDestinations, dmBlockedWarning, null);
    }

    internal static async Task DisableTrackingCoreAsync(
        AppDbContext dbContext,
        HoyolabAccount targetAccount
    )
    {
        targetAccount.IsMatchTrackingEnabled = false;
        await dbContext.SaveChangesAsync();
    }

    public static async Task DisableAsync(
        ActiveHoyolabAccountService activeAccountService,
        HoyolabAccountService accountService,
        AppDbContext dbContext,
        ApplicationCommandContext context,
        [SlashCommandParameter(
            Description = "Hoyolab account UID (defaults to active account).",
            AutocompleteProviderType = typeof(HoyolabAccountAutocompleteProvider)
        )]
        string? account = null
    )
    {
        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredMessage(MessageFlags.Ephemeral)
        );

        var (targetAccount, errorMsg) = await ResolveUserAccountAsync(
            activeAccountService, accountService, context.User.Id, account
        );

        if (targetAccount == null)
        {
            await ModifyErrorEmbedAsync(context, errorMsg!);
            return;
        }

        await DisableTrackingCoreAsync(dbContext, targetAccount);

        await context.Interaction.ModifyResponseAsync(m =>
        {
            m.AddEmbeds(new EmbedProperties()
                .WithTitle("TCG Match Tracking Disabled")
                .WithColor(Color.Gray.ToNetCordColor())
                .WithDescription($"Periodic TCG match tracking is now **disabled** for UID `{targetAccount.GameRoleId}`. Previously tracked matches remain preserved.")
            );
        });
    }

    public static async Task SubscribeAsync(
        ActiveHoyolabAccountService activeAccountService,
        HoyolabAccountService accountService,
        MatchTrackingDestinationService destinationService,
        DiscordDailyReportService reportService,
        ApplicationCommandContext context,
        [SlashCommandParameter(
            Description = "Hoyolab account UID (defaults to active account).",
            AutocompleteProviderType = typeof(HoyolabAccountAutocompleteProvider)
        )]
        string? account = null,
        [SlashCommandParameter(
            Description = "Target server channel or thread (defaults to current channel/DM).",
            AllowedChannelTypes =
            [
                ChannelType.TextGuildChannel,
                ChannelType.AnnouncementGuildChannel,
                ChannelType.PublicGuildThread,
                ChannelType.PrivateGuildThread,
                ChannelType.AnnouncementGuildThread
            ]
        )]
        Channel? channel = null
    )
    {
        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredMessage(MessageFlags.Ephemeral)
        );

        var (targetAccount, errorMsg) = await ResolveUserAccountAsync(
            activeAccountService, accountService, context.User.Id, account
        );

        if (targetAccount == null)
        {
            await ModifyErrorEmbedAsync(context, errorMsg!);
            return;
        }

        if (!targetAccount.IsMatchTrackingEnabled)
        {
            await context.Interaction.ModifyResponseAsync(m =>
            {
                m.Content = $"Account (UID: `{targetAccount.GameRoleId}`) does not have match tracking enabled. Please run `/tcg-track enable` first.";
            });
            return;
        }

        var dmChannelId = await TryResolveDmChannelIdAsync(context, channel, isSubscribe: true);
        if (dmChannelId.ErrorMessage != null)
        {
            await context.Interaction.ModifyResponseAsync(m => m.Content = dmChannelId.ErrorMessage);
            return;
        }

        if (dmChannelId.ChannelId is { } resolvedDmId)
        {
            await destinationService.SubscribeDmAsync(
                dmChannelId: resolvedDmId,
                discordUserId: context.User.Id,
                hoyolabAccountId: targetAccount.Id
            );

            await context.Interaction.ModifyResponseAsync(m =>
            {
                m.Content = $"Successfully subscribed match notifications for UID `{targetAccount.GameRoleId}` to your Direct Messages.";
            });
            return;
        }

        var responseMessage = await SubscribeGuildTargetAsync(
            destinationService,
            reportService,
            targetAccount,
            context.User.Id,
            context.Interaction.GuildId!.Value,
            channel ?? context.Channel
        );

        await context.Interaction.ModifyResponseAsync(m => m.Content = responseMessage);
    }

    public static async Task UnsubscribeAsync(
        ActiveHoyolabAccountService activeAccountService,
        HoyolabAccountService accountService,
        MatchTrackingDestinationService destinationService,
        DiscordDailyReportService reportService,
        ApplicationCommandContext context,
        [SlashCommandParameter(
            Description = "Hoyolab account UID (defaults to active account).",
            AutocompleteProviderType = typeof(HoyolabAccountAutocompleteProvider)
        )]
        string? account = null,
        [SlashCommandParameter(
            Description = "Target server channel or thread (defaults to current channel/DM).",
            AllowedChannelTypes =
            [
                ChannelType.TextGuildChannel,
                ChannelType.AnnouncementGuildChannel,
                ChannelType.PublicGuildThread,
                ChannelType.PrivateGuildThread,
                ChannelType.AnnouncementGuildThread
            ]
        )]
        Channel? channel = null
    )
    {
        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredMessage(MessageFlags.Ephemeral)
        );

        var (targetAccount, errorMsg) = await ResolveUserAccountAsync(
            activeAccountService, accountService, context.User.Id, account
        );

        if (targetAccount == null)
        {
            await ModifyErrorEmbedAsync(context, errorMsg!);
            return;
        }

        var dmChannelId = await TryResolveDmChannelIdAsync(context, channel, isSubscribe: false);
        if (dmChannelId.ErrorMessage != null)
        {
            await context.Interaction.ModifyResponseAsync(m => m.Content = dmChannelId.ErrorMessage);
            return;
        }

        if (dmChannelId.ChannelId is { } resolvedDmId)
        {
            var removed = await destinationService.UnsubscribeDestinationAsync(resolvedDmId, targetAccount.Id);
            await context.Interaction.ModifyResponseAsync(m =>
            {
                m.Content = removed
                    ? $"Successfully unsubscribed match notifications for UID `{targetAccount.GameRoleId}` from your Direct Messages."
                    : $"Account (UID: `{targetAccount.GameRoleId}`) is not currently subscribed to match notifications in Direct Messages.";
            });
            return;
        }

        var responseMessage = await UnsubscribeGuildTargetAsync(
            destinationService,
            reportService,
            targetAccount,
            context.User.Id,
            context.Interaction.GuildId!.Value,
            channel ?? context.Channel
        );

        await context.Interaction.ModifyResponseAsync(m => m.Content = responseMessage);
    }

    internal static string? ValidateExplicitChannelInDmContext(bool isDmContext, Channel? explicitChannel)
        => isDmContext && explicitChannel != null
            ? "Specifying a target channel is only supported inside a server."
            : null;

    private static async Task<(ulong? ChannelId, string? ErrorMessage)> TryResolveDmChannelIdAsync(
        ApplicationCommandContext context,
        Channel? explicitChannel,
        bool isSubscribe
    )
    {
        var isDmContext = context.Channel is DMChannel || context.Interaction.GuildId == null;
        if (!isDmContext)
            return (null, null);

        if (ValidateExplicitChannelInDmContext(isDmContext, explicitChannel) is { } dmError)
            return (null, dmError);

        try
        {
            var dm = await context.Client.Rest.GetDMChannelAsync(context.User.Id);
            return (dm.Id, null);
        }
        catch (RestException ex) when (isSubscribe && ex.StatusCode == System.Net.HttpStatusCode.Forbidden)
        {
            return (
                null,
                "Cannot send Direct Messages to you. Please enable 'Allow direct messages from server members' in your Discord privacy settings and try again."
            );
        }
        catch when (!isSubscribe)
        {
            return (context.Channel.Id, null);
        }
    }

    internal static async Task<string> SubscribeGuildTargetAsync(
        MatchTrackingDestinationService destinationService,
        DiscordDailyReportService reportService,
        HoyolabAccount targetAccount,
        ulong discordUserId,
        ulong guildId,
        Channel targetChannel
    )
    {
        if (targetChannel is IGuildChannel guildChannel && guildChannel.GuildId != guildId)
            return "The selected channel does not belong to this server.";

        if (targetChannel is GuildThread thread)
        {
            var canManage = await CanManageThreadSubscriptionAsync(destinationService, reportService, thread, discordUserId);
            if (!canManage)
                return ThreadPermissionDeniedMessage;

            var isApprovedParent = await destinationService.IsApprovedParentChannelAsync(thread.ParentId);
            if (!isApprovedParent)
            {
                return "This thread's parent channel is not registered as an approved report channel. Server match tracking requires an approved match-tracking channel, a thread under an approved report channel, or Direct Messages.";
            }

            await destinationService.SubscribeThreadAsync(
                threadId: thread.Id,
                guildId: thread.GuildId,
                discordUserId: discordUserId,
                hoyolabAccountId: targetAccount.Id
            );

            return $"Successfully subscribed match notifications for UID `{targetAccount.GameRoleId}` ({targetAccount.Region}) to thread <#{thread.Id}>.";
        }

        if (targetChannel is TextGuildChannel)
        {
            var isApprovedChannel = await destinationService.IsApprovedMatchChannelAsync(targetChannel.Id, guildId);
            if (!isApprovedChannel)
            {
                return "This channel is not registered as an approved match-tracking channel. Server match tracking requires an approved match-tracking channel (via `/server match-channel add`), a thread under an approved report channel, or Direct Messages.";
            }

            await destinationService.SubscribeChannelAsync(
                channelId: targetChannel.Id,
                guildId: guildId,
                discordUserId: discordUserId,
                hoyolabAccountId: targetAccount.Id
            );

            return $"Successfully subscribed match notifications for UID `{targetAccount.GameRoleId}` ({targetAccount.Region}) to <#{targetChannel.Id}>.";
        }

        return "Server match tracking requires an approved match-tracking channel, a thread under an approved report channel, or Direct Messages.";
    }

    internal static async Task<string> UnsubscribeGuildTargetAsync(
        MatchTrackingDestinationService destinationService,
        DiscordDailyReportService reportService,
        HoyolabAccount targetAccount,
        ulong discordUserId,
        ulong guildId,
        Channel targetChannel
    )
    {
        if (targetChannel is IGuildChannel guildChannel && guildChannel.GuildId != guildId)
            return "The selected channel does not belong to this server.";

        if (targetChannel is GuildThread thread)
        {
            var canManage = await CanManageThreadSubscriptionAsync(destinationService, reportService, thread, discordUserId);
            if (!canManage)
                return ThreadPermissionDeniedMessage;

            var removed = await destinationService.UnsubscribeDestinationAsync(thread.Id, targetAccount.Id);
            return removed
                ? $"Successfully unsubscribed match notifications for UID `{targetAccount.GameRoleId}` from thread <#{thread.Id}>."
                : $"Account (UID: `{targetAccount.GameRoleId}`) is not subscribed to match notifications in thread <#{thread.Id}>.";
        }

        if (targetChannel is TextGuildChannel)
        {
            var removed = await destinationService.UnsubscribeDestinationAsync(targetChannel.Id, targetAccount.Id);
            return removed
                ? $"Successfully unsubscribed match notifications for UID `{targetAccount.GameRoleId}` from <#{targetChannel.Id}>."
                : $"Account (UID: `{targetAccount.GameRoleId}`) is not currently subscribed to match notifications in <#{targetChannel.Id}>.";
        }

        return "This command must target a Discord channel, thread, or Direct Messages.";
    }

    public static async Task DestinationsAsync(
        MatchTrackingDestinationService destinationService,
        ApplicationCommandContext context
    )
    {
        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredMessage(MessageFlags.Ephemeral)
        );

        var destinations = await destinationService.GetDestinationsForUserAsync(context.User.Id);
        var gatewayClient = context.Client as GatewayClient;

        var embed = BuildDestinationsEmbed(destinations, gatewayClient);
        await context.Interaction.ModifyResponseAsync(m => m.AddEmbeds(embed));
    }

    public static async Task StatsAsync(
        ActiveHoyolabAccountService activeAccountService,
        HoyolabAccountService accountService,
        TrackedMatchService trackedMatchService,
        HoyolabCardRoleService cardRoleService,
        IMatchNotificationSender notificationSender,
        ApplicationCommandContext context,
        [SlashCommandParameter(
            Description = "Filter by match type (e.g. Matching Mode, Arena of Champions).",
            AutocompleteProviderType = typeof(MatchTypeAutocompleteProvider)
        )]
        string? matchType = null,
        [SlashCommandParameter(Description = "Include matches from the last N days.")]
        int? days = null,
        [SlashCommandParameter(
            Description = "Filter to matches using a specific character card.",
            AutocompleteProviderType = typeof(CharacterAutocompleteProvider)
        )]
        int? character = null,
        [SlashCommandParameter(Description = "Minimum games for Best/Lowest win rate rankings (e.g. 3 or 10%). Default: 3.")]
        string minGames = "3",
        [SlashCommandParameter(
            Description = "Hoyolab account UID (defaults to active account).",
            AutocompleteProviderType = typeof(HoyolabAccountAutocompleteProvider)
        )]
        string? account = null
    )
    {
        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredMessage()
        );

        if (days is <= 0)
        {
            await ModifyErrorEmbedAsync(context, "The 'days' parameter must be a positive number.");
            return;
        }

        if (character is <= 0)
        {
            await ModifyErrorEmbedAsync(context, "The 'character' parameter must be a valid character card ID.");
            return;
        }

        if (!TrackedMatchService.TryParseMinGames(minGames, out _, out var minGamesError))
        {
            await ModifyErrorEmbedAsync(context, minGamesError!);
            return;
        }

        var (targetAccount, errorMsg) = await ResolveUserAccountAsync(
            activeAccountService, accountService, context.User.Id, account
        );

        if (targetAccount == null)
        {
            await ModifyErrorEmbedAsync(context, errorMsg!);
            return;
        }

        var summary = await trackedMatchService.GetStatsAsync(targetAccount.GameRoleId, matchType, days, character, minGames);
        var roleNames = await TryGetRoleNamesMapAsync(cardRoleService);
        var emojis = await notificationSender.GetApplicationEmojisMapAsync();

        var embeds = BuildStatsEmbeds(targetAccount, summary, matchType, days, character, roleNames, emojis);
        await context.Interaction.ModifyResponseAsync(m => m.AddEmbeds(embeds));
    }

    public static async Task HistoryAsync(
        ActiveHoyolabAccountService activeAccountService,
        HoyolabAccountService accountService,
        TrackedMatchService trackedMatchService,
        IMatchNotificationSender notificationSender,
        ApplicationCommandContext context,
        [SlashCommandParameter(Description = "Number of recent matches to show (1-25, default 10).")]
        int limit = 10,
        [SlashCommandParameter(Description = "Filter by match type (e.g. Matching Mode, Duel).")]
        string? matchType = null,
        [SlashCommandParameter(Description = "Show only matches included in statistics (default false).")]
        bool includedOnly = false,
        [SlashCommandParameter(
            Description = "Hoyolab account UID (defaults to active account).",
            AutocompleteProviderType = typeof(HoyolabAccountAutocompleteProvider)
        )]
        string? account = null
    )
    {
        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredMessage()
        );

        var (targetAccount, errorMsg) = await ResolveUserAccountAsync(
            activeAccountService, accountService, context.User.Id, account
        );

        if (targetAccount == null)
        {
            await ModifyErrorEmbedAsync(context, errorMsg!);
            return;
        }

        var clampedLimit = Math.Clamp(limit, 1, 25);
        var matches = await trackedMatchService.GetRecentHistoryAsync(
            targetAccount.GameRoleId, clampedLimit, matchType, includedOnly
        );
        var emojis = await notificationSender.GetApplicationEmojisMapAsync();

        var embed = BuildHistoryEmbed(targetAccount, matches, matchType, includedOnly, emojis);
        await context.Interaction.ModifyResponseAsync(m => m.AddEmbeds(embed));
    }

    internal static async Task<(HoyolabAccount? Account, string? ErrorMessage)> ResolveUserAccountAsync(
        ActiveHoyolabAccountService activeAccountService,
        HoyolabAccountService accountService,
        ulong discordUserId,
        string? accountUid
    )
    {
        if (string.IsNullOrWhiteSpace(accountUid))
        {
            var active = await activeAccountService.GetActiveHoyolabAccountAsync(discordUserId);
            return active != null
                ? (active, null)
                : (null, "You don't have an active Hoyolab account. Please use `/hoyolab list` to link or select one.");
        }

        var trimmed = accountUid.Trim();
        var accounts = await accountService.GetHoyolabAccountsAsync(discordUserId);
        var match = accounts.FirstOrDefault(x => x.GameRoleId == trimmed);
        return match != null
            ? (match, null)
            : (null, $"No Hoyolab account with UID '{trimmed}' found belonging to you.");
    }

    internal static Task<bool> CanManageThreadSubscriptionAsync(
        MatchTrackingDestinationService destinationService,
        DiscordDailyReportService reportService,
        GuildThread thread,
        ulong discordUserId
    ) => CanManageThreadSubscriptionAsync(
        destinationService,
        reportService,
        thread.Id,
        thread.OwnerId,
        discordUserId
    );

    internal static async Task<bool> CanManageThreadSubscriptionAsync(
        MatchTrackingDestinationService destinationService,
        DiscordDailyReportService reportService,
        ulong threadId,
        ulong? threadOwnerId,
        ulong discordUserId
    )
    {
        if (threadOwnerId == discordUserId)
            return true;

        if (await destinationService.IsUserSubscriberAsync(threadId, discordUserId))
            return true;

        return await reportService.IsUserSubscriberAsync(threadId, discordUserId);
    }

    internal static EmbedProperties BuildDestinationsEmbed(
        IReadOnlyList<MatchTrackingDestination> destinations,
        GatewayClient? gatewayClient = null
    )
    {
        if (destinations.Count == 0)
        {
            return new EmbedProperties()
                .WithTitle("Match Tracking Destinations")
                .WithColor(Color.Purple.ToNetCordColor())
                .WithDescription(
                    "You do not have any active match-tracking destinations configured.\n\n" +
                    "• Run `/tcg-track enable` to activate tracking and auto-configure Direct Messages.\n" +
                    "• Run `/tcg-track subscribe` in Direct Messages, an approved server channel, or an approved server thread."
                );
        }

        var dmDests = destinations.Where(d => d.GuildId == 0).ToList();
        var channelDests = destinations
            .Where(d => d.GuildId != 0 && d.DestinationType == MatchTrackingDestinationType.Channel)
            .ToList();
        var threadDests = destinations
            .Where(d => d.GuildId != 0 && d.DestinationType != MatchTrackingDestinationType.Channel)
            .ToList();
        var sb = new StringBuilder();

        if (dmDests.Count > 0)
        {
            sb.AppendLine("📩 **Direct Messages**");
            foreach (var d in dmDests)
            {
                var info = d.HoyolabAccount != null
                    ? $"UID: `{d.HoyolabAccount.GameRoleId}` ({d.HoyolabAccount.Region})"
                    : "Unknown Account";
                sb.AppendLine($"• {info}");
            }
            sb.AppendLine();
        }

        AppendGuildDestinationsSection(sb, "📢 **Server Channels**", channelDests, gatewayClient);
        AppendGuildDestinationsSection(sb, "🧵 **Server Threads**", threadDests, gatewayClient);

        return new EmbedProperties()
            .WithTitle("Match Tracking Destinations")
            .WithColor(Color.Purple.ToNetCordColor())
            .WithDescription(sb.ToString().TrimEnd());
    }

    private static void AppendGuildDestinationsSection(
        StringBuilder sb,
        string header,
        IReadOnlyList<MatchTrackingDestination> destinations,
        GatewayClient? gatewayClient
    )
    {
        if (destinations.Count == 0)
            return;

        sb.AppendLine(header);
        foreach (var d in destinations)
        {
            var info = d.HoyolabAccount != null
                ? $"UID: `{d.HoyolabAccount.GameRoleId}`"
                : "Unknown Account";
            var guildName = gatewayClient != null &&
                            gatewayClient.Cache.Guilds.TryGetValue(d.GuildId, out var g) &&
                            !string.IsNullOrWhiteSpace(g.Name)
                ? g.Name
                : $"Server {d.GuildId}";
            sb.AppendLine($"• {info} in **{guildName}**: <#{d.DestinationId}>");
        }
        sb.AppendLine();
    }

    internal static EmbedProperties[] BuildStatsEmbeds(
        HoyolabAccount account,
        TrackedMatchStatsSummary summary,
        string? matchTypeFilter,
        int? days,
        int? characterCardId = null,
        IReadOnlyDictionary<int, string>? roleNames = null,
        IReadOnlyDictionary<string, string>? emojis = null
    )
    {
        var purple = Color.Purple.ToNetCordColor();
        var scopeText = BuildScopeText(matchTypeFilter, days, characterCardId, roleNames);

        var overviewEmbed = new EmbedProperties()
            .WithTitle("Tracked TCG Match Statistics")
            .WithColor(purple)
            .AddFields(
                new EmbedFieldProperties().WithName("UID").WithValue(account.GameRoleId).WithInline(),
                new EmbedFieldProperties().WithName("Region").WithValue(account.Region).WithInline(),
                new EmbedFieldProperties().WithName("Scope").WithValue(scopeText).WithInline()
            );

        if (summary.TotalGames == 0)
        {
            overviewEmbed.AddFields(
                new EmbedFieldProperties()
                    .WithName("Notice")
                    .WithValue("No tracked matches are included in statistics for the selected scope.")
            );
            return [overviewEmbed];
        }

        overviewEmbed.AddFields(
            new EmbedFieldProperties().WithName("Games").WithValue(summary.TotalGames.ToString(CultureInfo.InvariantCulture)).WithInline(),
            new EmbedFieldProperties().WithName("Wins").WithValue($"{summary.TotalWins} ({FormatWinRate(summary.OverallWinRate)})").WithInline(),
            new EmbedFieldProperties().WithName("Losses").WithValue(summary.TotalLosses.ToString(CultureInfo.InvariantCulture)).WithInline()
        );

        if (summary.Form is { RecentResults.Count: > 0 } form)
        {
            var streakPrefix = form.IsCurrentWinStreak ? "W" : "L";
            var recentMarks = string.Join(" ", form.RecentResults.Select(w => w ? "W" : "L"));
            var recentWins = form.RecentResults.Count(w => w);
            var recentLosses = form.RecentResults.Count - recentWins;
            var recentWinRate = (float)recentWins / form.RecentResults.Count;

            overviewEmbed.AddFields(
                new EmbedFieldProperties()
                    .WithName("Current Streak")
                    .WithValue($"{streakPrefix}{form.CurrentStreakCount}")
                    .WithInline(),
                new EmbedFieldProperties()
                    .WithName("Best / Worst Streak")
                    .WithValue($"Best Win: W{form.BestWinStreak} • Worst Loss: L{form.WorstLossStreak}")
                    .WithInline(),
                new EmbedFieldProperties()
                    .WithName($"Recent Form (Last {form.RecentResults.Count})")
                    .WithValue($"`{recentMarks}` ({recentWins}W/{recentLosses}L • {FormatWinRate(recentWinRate)})")
            );
        }

        if (string.IsNullOrWhiteSpace(matchTypeFilter) && summary.ModeStats is { Count: > 0 } modeStats)
        {
            var modeLines = modeStats.Select(m =>
                $"• **{m.MatchType}** - {m.Games} games ({FormatWinRate(m.WinRate)} - {m.Wins}W/{m.Games - m.Wins}L)"
            );
            overviewEmbed.AddFields(
                new EmbedFieldProperties()
                    .WithName("By Mode")
                    .WithValue(BuildBoundedFieldText(modeLines, "No mode breakdown available."))
            );
        }

        var thresholdNote = summary.IsPercentThreshold
            ? $"at least {summary.MinGamesThreshold} game(s) ({summary.MinGamesInput} of {summary.TotalGames} games)."
            : $"at least {summary.MinGamesThreshold} game(s).";

        var lineupsEmbed = new EmbedProperties()
            .WithTitle("Your Lineups")
            .WithColor(purple)
            .AddFields(
                new EmbedFieldProperties()
                    .WithName("Most Played Lineups")
                    .WithValue(BuildLineupListText(
                        summary.SelfLineupStats?.Take(5) ?? [],
                        roleNames,
                        emojis,
                        includeNames: true,
                        compact: false,
                        emptyFallback: "No complete 3-character lineups recorded."
                    )),
                new EmbedFieldProperties()
                    .WithName("Best Win Rate")
                    .WithValue(BuildLineupListText(
                        summary.BestWinRateLineups?.Take(5) ?? [],
                        roleNames,
                        emojis,
                        includeNames: false,
                        compact: true,
                        emptyFallback: $"No lineups with at least {summary.MinGamesThreshold} game(s)."
                    ))
                    .WithInline(),
                new EmbedFieldProperties()
                    .WithName("Lowest Win Rate")
                    .WithValue(BuildLineupListText(
                        summary.LowestWinRateLineups?.Take(5) ?? [],
                        roleNames,
                        emojis,
                        includeNames: false,
                        compact: true,
                        emptyFallback: $"No lineups with at least {summary.MinGamesThreshold} game(s)."
                    ))
                    .WithInline()
            )
            .WithFooter(new EmbedFooterProperties()
                .WithText($"Win rate rankings include complete lineups with {thresholdNote}")
            );

        var charactersEmbed = new EmbedProperties()
            .WithTitle("Your Characters")
            .WithColor(purple)
            .AddFields(
                new EmbedFieldProperties()
                    .WithName("Most Used Characters")
                    .WithValue(BuildCharacterListText(
                        summary.CharacterStats.Take(10),
                        roleNames,
                        emojis,
                        compact: false,
                        emptyFallback: "No character data recorded."
                    )),
                new EmbedFieldProperties()
                    .WithName("Best Win Rate")
                    .WithValue(BuildCharacterListText(
                        summary.BestWinRateCharacters?.Take(5) ?? [],
                        roleNames,
                        emojis,
                        compact: true,
                        emptyFallback: $"No characters with at least {summary.MinGamesThreshold} game(s)."
                    ))
                    .WithInline(),
                new EmbedFieldProperties()
                    .WithName("Lowest Win Rate")
                    .WithValue(BuildCharacterListText(
                        summary.LowestWinRateCharacters?.Take(5) ?? [],
                        roleNames,
                        emojis,
                        compact: true,
                        emptyFallback: $"No characters with at least {summary.MinGamesThreshold} game(s)."
                    ))
                    .WithInline()
            )
            .WithFooter(new EmbedFooterProperties()
                .WithText($"Win rate rankings include characters with {thresholdNote}")
            );

        var oppLines = (summary.FrequentOpponents ?? [])
            .Take(5)
            .Select((opp, idx) =>
                $"{idx + 1}. **{opp.Name}** - {opp.Games} games ({FormatWinRate(opp.WinRate)} - {opp.Wins}W/{opp.Games - opp.Wins}L)"
            );

        var matchupsEmbed = new EmbedProperties()
            .WithTitle("Matchups & Opponents")
            .WithColor(purple)
            .AddFields(
                new EmbedFieldProperties()
                    .WithName("Most Faced Opp. Characters")
                    .WithValue(BuildCharacterListText(
                        summary.OpponentCharacterStats?.Take(5) ?? [],
                        roleNames,
                        emojis,
                        compact: true,
                        emptyFallback: "No opponent character data recorded."
                    ))
                    .WithInline(),
                new EmbedFieldProperties()
                    .WithName("Hardest Opp. Characters")
                    .WithValue(BuildCharacterListText(
                        summary.HardestOpponentCharacters?.Take(5) ?? [],
                        roleNames,
                        emojis,
                        compact: true,
                        emptyFallback: $"No opponent characters with at least {summary.MinGamesThreshold} game(s)."
                    ))
                    .WithInline(),
                new EmbedFieldProperties()
                    .WithName("Most Faced Opp. Lineups")
                    .WithValue(BuildLineupListText(
                        summary.OpponentLineupStats?.Take(5) ?? [],
                        roleNames,
                        emojis,
                        includeNames: true,
                        compact: false,
                        emptyFallback: "No complete opponent lineups recorded."
                    )),
                new EmbedFieldProperties()
                    .WithName("Frequent Opponents")
                    .WithValue(BuildBoundedFieldText(
                        oppLines,
                        "No opponents faced 2 or more times in this scope."
                    ))
            )
            .WithFooter(new EmbedFooterProperties()
                .WithText("Win rates shown are your win rates against each opponent character, lineup, or player.")
            );

        return [overviewEmbed, lineupsEmbed, charactersEmbed, matchupsEmbed];
    }

    private static string BuildScopeText(
        string? matchTypeFilter,
        int? days,
        int? characterCardId,
        IReadOnlyDictionary<int, string>? roleNames
    )
    {
        var scopeParts = new List<string>();
        if (!string.IsNullOrWhiteSpace(matchTypeFilter))
            scopeParts.Add($"Mode: {matchTypeFilter.Trim()}");
        if (days is > 0)
            scopeParts.Add($"Last {days.Value} day(s)");
        if (characterCardId is > 0)
        {
            var charName = roleNames != null && roleNames.TryGetValue(characterCardId.Value, out var name)
                ? name
                : $"Card #{characterCardId.Value}";
            scopeParts.Add($"Character: {charName}");
        }

        return scopeParts.Count > 0 ? string.Join(" • ", scopeParts) : "All Tracked Matches";
    }

    private static string BuildCharacterListText(
        IEnumerable<CharacterTrackedStat> stats,
        IReadOnlyDictionary<int, string>? roleNames,
        IReadOnlyDictionary<string, string>? emojis,
        bool compact,
        string emptyFallback
    )
    {
        var lines = stats.Select((stat, idx) =>
        {
            var emojiPrefix = emojis != null && emojis.TryGetValue(stat.CardId.ToString(CultureInfo.InvariantCulture), out var emoji)
                ? $"{emoji} "
                : string.Empty;
            var name = roleNames != null && roleNames.TryGetValue(stat.CardId, out var roleName)
                ? roleName
                : $"Card #{stat.CardId}";

            return compact
                ? $"{idx + 1}. {emojiPrefix}**{name}** - {FormatWinRate(stat.WinRate)} ({stat.Wins}/{stat.Games})"
                : $"{idx + 1}. {emojiPrefix}**{name}** - {stat.Games} games ({FormatWinRate(stat.WinRate)} - {stat.Wins}W/{stat.Games - stat.Wins}L)";
        });

        return BuildBoundedFieldText(lines, emptyFallback);
    }

    private static string BuildLineupListText(
        IEnumerable<LineupTrackedStat> stats,
        IReadOnlyDictionary<int, string>? roleNames,
        IReadOnlyDictionary<string, string>? emojis,
        bool includeNames,
        bool compact,
        string emptyFallback
    )
    {
        var lines = stats.Select((stat, idx) =>
        {
            var hasAllEmojis = emojis != null &&
                               stat.CardIds.All(id => emojis.ContainsKey(id.ToString(CultureInfo.InvariantCulture)));

            var emojiPart = hasAllEmojis
                ? string.Join(" ", stat.CardIds.Select(id => emojis![id.ToString(CultureInfo.InvariantCulture)]))
                : string.Empty;

            var namesPart = string.Join(" / ", stat.CardIds.Select(id =>
                roleNames != null && roleNames.TryGetValue(id, out var roleName) ? roleName : $"#{id}"
            ));

            var label = includeNames || !hasAllEmojis
                ? (string.IsNullOrEmpty(emojiPart) ? $"**{namesPart}**" : $"{emojiPart} **{namesPart}**")
                : emojiPart;

            return compact
                ? $"{idx + 1}. {label} - {FormatWinRate(stat.WinRate)} ({stat.Wins}/{stat.Games})"
                : $"{idx + 1}. {label} - {stat.Games} games ({FormatWinRate(stat.WinRate)} - {stat.Wins}W/{stat.Games - stat.Wins}L)";
        });

        return BuildBoundedFieldText(lines, emptyFallback);
    }

    internal static string BuildBoundedFieldText(
        IEnumerable<string> lines,
        string emptyFallback,
        int maxLength = 1024
    )
    {
        var sb = new StringBuilder();
        foreach (var line in lines)
        {
            var candidate = line.Length > maxLength
                ? line[..Math.Max(0, maxLength - 3)] + "..."
                : line;

            var addedLength = sb.Length == 0 ? candidate.Length : candidate.Length + 1;
            if (sb.Length + addedLength > maxLength)
                break;

            if (sb.Length > 0)
                sb.Append('\n');
            sb.Append(candidate);
        }

        return sb.Length > 0 ? sb.ToString() : emptyFallback;
    }

    internal static EmbedProperties BuildHistoryEmbed(
        HoyolabAccount account,
        IReadOnlyList<TrackedMatch> matches,
        string? matchTypeFilter,
        bool includedOnly,
        IReadOnlyDictionary<string, string>? emojis = null
    )
    {
        var embed = new EmbedProperties()
            .WithTitle($"Tracked Match History (UID {account.GameRoleId})")
            .WithColor(Color.Purple.ToNetCordColor());

        if (matches.Count == 0)
        {
            var filterDesc = includedOnly ? "included in statistics " : string.Empty;
            var modeDesc = !string.IsNullOrWhiteSpace(matchTypeFilter) ? $"for mode '{matchTypeFilter.Trim()}' " : string.Empty;
            embed.WithDescription($"No tracked matches {filterDesc}{modeDesc}were found.");
            return embed;
        }

        var offset = ServerTimeUtils.GetServerUtcOffset(account.Region);
        var sb = new StringBuilder();
        foreach (var match in matches)
        {
            var serverTime = match.MatchTimeUtc.ToOffset(offset);
            var outcome = match.IsWin ? "Win" : "Loss";
            var badge = !match.IsWhitelistedMode
                ? "[Excluded Mode]"
                : match.IsStatsIncluded
                    ? "[Included]"
                    : "[Skipped]";
            var selfLineup = MatchNotificationDeliveryService.FormatLineupEmojis(match.SelfLineupCardIds, emojis);
            var line = $"• **{match.MatchType}** {badge} — **{outcome}** vs `{match.OppositeName}` ({selfLineup}) • {serverTime:yyyy/MM/dd HH:mm}";

            if (sb.Length + line.Length + 1 > 3900)
                break;

            sb.AppendLine(line);
        }

        embed.WithDescription(sb.ToString().TrimEnd());
        return embed;
    }

    internal static string FormatWinRate(float winRate) =>
        winRate.ToString("0.00%", CultureInfo.InvariantCulture);

    internal static async Task<Dictionary<int, string>> TryGetRoleNamesMapAsync(HoyolabCardRoleService cardRoleService)
    {
        try
        {
            var roles = await cardRoleService.GetCardRolesAsync();
            return roles.Roles
                .GroupBy(x => x.Basic.ItemId)
                .ToDictionary(g => g.Key, g => g.First().Basic.Name);
        }
        catch
        {
            return [];
        }
    }

    private static Task ModifyErrorEmbedAsync(ApplicationCommandContext context, string message)
    {
        return context.Interaction.ModifyResponseAsync(m =>
        {
            m.AddEmbeds(new EmbedProperties()
                .WithTitle("Error")
                .WithDescription(message)
                .WithColor(Color.Red.ToNetCordColor())
            );
        });
    }
}
