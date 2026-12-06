using System.Globalization;
using System.Text;
using GitcgNetCord.MainApp.Commands.Autocompletes;
using GitcgNetCord.MainApp.Entities;
using GitcgNetCord.MainApp.Entities.Repositories;
using GitcgNetCord.MainApp.Extensions;
using GitcgNetCord.MainApp.Infrastructure;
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

        IReadOnlyList<string> baseline;
        try
        {
            baseline = await trackingProcessor.SeedBaselineAndEnableAsync(targetAccount);
        }
        catch (Exception ex)
        {
            await ModifyErrorEmbedAsync(context, $"Failed to initialize match tracking from HoYoLAB: {ex.Message}");
            return;
        }

        var activeDestinations = await destinationService.GetActiveDestinationsForAccountAsync(targetAccount.Id);
        var dmBlockedWarning = false;

        if (activeDestinations.Count == 0)
        {
            try
            {
                var dmChannel = await context.Client.Rest.GetDMChannelAsync(context.User.Id);
                await destinationService.SubscribeDmAsync(dmChannel.Id, context.User.Id, targetAccount.Id);
                activeDestinations = await destinationService.GetActiveDestinationsForAccountAsync(targetAccount.Id);
            }
            catch (RestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.Forbidden)
            {
                dmBlockedWarning = true;
            }
        }

        if (dmBlockedWarning)
        {
            await context.Interaction.ModifyResponseAsync(m =>
            {
                m.AddEmbeds(new EmbedProperties()
                    .WithTitle("Match Tracking Enabled (Destination Needed)")
                    .WithColor(Color.Orange.ToNetCordColor())
                    .WithDescription(
                        $"Periodic TCG match tracking is now **enabled** for UID `{targetAccount.GameRoleId}` ({baseline.Count} current match(es) seeded as baseline).\n\n" +
                        "However, I could not open a Direct Message channel with you. Please enable **Allow direct messages from server members** in your Discord privacy settings, or run `/tcg-track subscribe` inside an approved server thread."
                    )
                );
            });
            return;
        }

        var destSummary = string.Join(", ", activeDestinations.Select(d => d.GuildId == 0 ? "Direct Messages" : $"<#{d.DestinationId}>"));
        await context.Interaction.ModifyResponseAsync(m =>
        {
            m.AddEmbeds(new EmbedProperties()
                .WithTitle("TCG Match Tracking Enabled")
                .WithColor(Color.Green.ToNetCordColor())
                .WithDescription(
                    $"Periodic TCG match tracking is now **enabled** for UID `{targetAccount.GameRoleId}` ({targetAccount.Region}).\n" +
                    $"Seeded **{baseline.Count}** existing match(es) silently as baseline."
                )
                .AddFields(
                    new EmbedFieldProperties().WithName("Notification Destinations").WithValue(destSummary)
                )
            );
        });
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

        targetAccount.IsMatchTrackingEnabled = false;
        await dbContext.SaveChangesAsync();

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

        if (!targetAccount.IsMatchTrackingEnabled)
        {
            await context.Interaction.ModifyResponseAsync(m =>
            {
                m.Content = $"Account (UID: `{targetAccount.GameRoleId}`) does not have match tracking enabled. Please run `/tcg-track enable` first.";
            });
            return;
        }

        if (context.Channel is GuildThread thread)
        {
            var canManage = await CanManageThreadSubscriptionAsync(destinationService, reportService, thread, context.User.Id);
            if (!canManage)
            {
                await context.Interaction.ModifyResponseAsync(m =>
                {
                    m.Content = ThreadPermissionDeniedMessage;
                });
                return;
            }

            var isApproved = await destinationService.IsApprovedParentChannelAsync(thread.ParentId);
            if (!isApproved)
            {
                await context.Interaction.ModifyResponseAsync(m =>
                {
                    m.Content = "This thread's parent channel is not registered as an approved report channel. Server match tracking requires a thread under an approved report channel (or use Direct Messages).";
                });
                return;
            }

            await destinationService.SubscribeThreadAsync(
                threadId: thread.Id,
                guildId: thread.GuildId,
                discordUserId: context.User.Id,
                hoyolabAccountId: targetAccount.Id
            );

            await context.Interaction.ModifyResponseAsync(m =>
            {
                m.Content = $"Successfully subscribed match notifications for UID `{targetAccount.GameRoleId}` ({targetAccount.Region}) to this thread.";
            });
            return;
        }

        if (context.Channel is DMChannel || context.Interaction.GuildId == null)
        {
            ulong dmChannelId;
            try
            {
                var dm = await context.Client.Rest.GetDMChannelAsync(context.User.Id);
                dmChannelId = dm.Id;
            }
            catch (RestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.Forbidden)
            {
                await context.Interaction.ModifyResponseAsync(m =>
                {
                    m.Content = "Cannot send Direct Messages to you. Please enable 'Allow direct messages from server members' in your Discord privacy settings and try again.";
                });
                return;
            }

            await destinationService.SubscribeDmAsync(
                dmChannelId: dmChannelId,
                discordUserId: context.User.Id,
                hoyolabAccountId: targetAccount.Id
            );

            await context.Interaction.ModifyResponseAsync(m =>
            {
                m.Content = $"Successfully subscribed match notifications for UID `{targetAccount.GameRoleId}` to your Direct Messages.";
            });
            return;
        }

        await context.Interaction.ModifyResponseAsync(m =>
        {
            m.Content = "Server match tracking requires a Discord Thread under an approved report channel. Run this command inside an approved thread or in Direct Messages.";
        });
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

        if (context.Channel is GuildThread thread)
        {
            var canManage = await CanManageThreadSubscriptionAsync(destinationService, reportService, thread, context.User.Id);
            if (!canManage)
            {
                await context.Interaction.ModifyResponseAsync(m =>
                {
                    m.Content = ThreadPermissionDeniedMessage;
                });
                return;
            }

            var removed = await destinationService.UnsubscribeDestinationAsync(thread.Id, targetAccount.Id);
            await context.Interaction.ModifyResponseAsync(m =>
            {
                m.Content = removed
                    ? $"Successfully unsubscribed match notifications for UID `{targetAccount.GameRoleId}` from this thread."
                    : $"Account (UID: `{targetAccount.GameRoleId}`) is not subscribed to match notifications in this thread.";
            });
            return;
        }

        if (context.Channel is DMChannel || context.Interaction.GuildId == null)
        {
            var dmChannelId = context.Channel.Id;
            try
            {
                var dm = await context.Client.Rest.GetDMChannelAsync(context.User.Id);
                dmChannelId = dm.Id;
            }
            catch
            {
                // Fallback to current DM context channel ID
            }

            var removed = await destinationService.UnsubscribeDestinationAsync(dmChannelId, targetAccount.Id);
            await context.Interaction.ModifyResponseAsync(m =>
            {
                m.Content = removed
                    ? $"Successfully unsubscribed match notifications for UID `{targetAccount.GameRoleId}` from your Direct Messages."
                    : $"Account (UID: `{targetAccount.GameRoleId}`) is not currently subscribed to match notifications in Direct Messages.";
            });
            return;
        }

        await context.Interaction.ModifyResponseAsync(m =>
        {
            m.Content = "This command must be executed inside a Discord Thread or in Direct Messages.";
        });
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
        [SlashCommandParameter(Description = "Filter by match type (e.g. Matching Mode, Arena of Champions).")]
        string? matchType = null,
        [SlashCommandParameter(Description = "Include matches from the last N days.")]
        int? days = null,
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

        var (targetAccount, errorMsg) = await ResolveUserAccountAsync(
            activeAccountService, accountService, context.User.Id, account
        );

        if (targetAccount == null)
        {
            await ModifyErrorEmbedAsync(context, errorMsg!);
            return;
        }

        var summary = await trackedMatchService.GetStatsAsync(targetAccount.Id, matchType, days);
        var roleNames = await TryGetRoleNamesMapAsync(cardRoleService);
        var emojis = await notificationSender.GetApplicationEmojisMapAsync();

        var embed = BuildStatsEmbed(targetAccount, summary, matchType, days, roleNames, emojis);
        await context.Interaction.ModifyResponseAsync(m => m.AddEmbeds(embed));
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
            targetAccount.Id, clampedLimit, matchType, includedOnly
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
                    "• Run `/tcg-track subscribe` in Direct Messages or inside an approved server thread."
                );
        }

        var dmDests = destinations.Where(d => d.GuildId == 0).ToList();
        var threadDests = destinations.Where(d => d.GuildId != 0).ToList();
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

        if (threadDests.Count > 0)
        {
            sb.AppendLine("🧵 **Server Threads**");
            foreach (var d in threadDests)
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
        }

        return new EmbedProperties()
            .WithTitle("Match Tracking Destinations")
            .WithColor(Color.Purple.ToNetCordColor())
            .WithDescription(sb.ToString().TrimEnd());
    }

    internal static EmbedProperties BuildStatsEmbed(
        HoyolabAccount account,
        TrackedMatchStatsSummary summary,
        string? matchTypeFilter,
        int? days,
        IReadOnlyDictionary<int, string>? roleNames = null,
        IReadOnlyDictionary<string, string>? emojis = null
    )
    {
        var scopeParts = new List<string>();
        if (!string.IsNullOrWhiteSpace(matchTypeFilter))
            scopeParts.Add($"Mode: {matchTypeFilter.Trim()}");
        if (days is > 0)
            scopeParts.Add($"Last {days.Value} day(s)");
        var scopeText = scopeParts.Count > 0 ? string.Join(" • ", scopeParts) : "All Tracked Matches";

        var embed = new EmbedProperties()
            .WithTitle("Tracked TCG Match Statistics")
            .WithColor(Color.Purple.ToNetCordColor())
            .AddFields(
                new EmbedFieldProperties().WithName("UID").WithValue(account.GameRoleId).WithInline(),
                new EmbedFieldProperties().WithName("Region").WithValue(account.Region).WithInline(),
                new EmbedFieldProperties().WithName("Scope").WithValue(scopeText).WithInline()
            );

        if (summary.TotalGames == 0)
        {
            embed.AddFields(
                new EmbedFieldProperties()
                    .WithName("Notice")
                    .WithValue("No tracked matches are included in statistics for the selected scope.")
            );
            return embed;
        }

        embed.AddFields(
            new EmbedFieldProperties().WithName("Games").WithValue(summary.TotalGames.ToString()).WithInline(),
            new EmbedFieldProperties().WithName("Wins").WithValue($"{summary.TotalWins} ({FormatWinRate(summary.OverallWinRate)})").WithInline(),
            new EmbedFieldProperties().WithName("Losses").WithValue(summary.TotalLosses.ToString()).WithInline()
        );

        if (summary.CharacterStats.Count > 0)
        {
            var sb = new StringBuilder();
            foreach (var (stat, idx) in summary.CharacterStats.Take(10).Select((s, i) => (s, i)))
            {
                var emojiPrefix = emojis != null && emojis.TryGetValue(stat.CardId.ToString(), out var emoji)
                    ? $"{emoji} "
                    : string.Empty;
                var name = roleNames != null && roleNames.TryGetValue(stat.CardId, out var roleName)
                    ? roleName
                    : $"Card #{stat.CardId}";
                sb.AppendLine($"{idx + 1}. {emojiPrefix}**{name}** - {stat.Games} games ({FormatWinRate(stat.WinRate)} - {stat.Wins}W/{stat.Games - stat.Wins}L)");
            }

            embed.AddFields(
                new EmbedFieldProperties()
                    .WithName("Top Characters")
                    .WithValue(sb.ToString().TrimEnd())
            );
        }

        return embed;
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

        var offset = DailySnapshotProcessor.GetServerUtcOffset(account.Region);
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

    private static async Task<Dictionary<int, string>> TryGetRoleNamesMapAsync(HoyolabCardRoleService cardRoleService)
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
