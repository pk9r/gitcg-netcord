using System.Text;
using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Extensions;
using GitcgNetCord.Core.Localization;
using GitcgNetCord.MainApp.Extensions;
using GitcgNetCord.MainApp.Models;
using NetCord;
using NetCord.Rest;
using Color = System.Drawing.Color;

namespace GitcgNetCord.MainApp.Commands.Interactions;

public static class DashboardCustomIds
{
    public const string NavMenu = "dash-nav";
    public const string LanguageMenuPrefix = "dash-lang";
    public const string RefreshPrefix = "dash-refresh";
    public const string AccountSwitchMenu = "dash-acc-switch";
    public const string SnapshotTogglePrefix = "dash-snap-toggle";
    public const string SnapshotSaveButton = "dash-snap-save";
    public const string SnapshotSaveModal = "dash-snap-save-modal";
    public const string SnapshotSaveModalNameInput = "snapshot-name";
    public const string SnapshotDeleteMenu = "dash-snap-del";
    public const string ReportDmToggle = "dash-rpt-dm";
    public const string ReportGuildAction = "dash-rpt-here";
    public const string TrackingTogglePrefix = "dash-trk-toggle";
    public const string TrackingDmToggle = "dash-trk-dm";
    public const string TrackingGuildAction = "dash-trk-here";
    public const string TrackingChannelSelectMenu = "dash-trk-ch-pick";

    public const string ActionCardStats = "dash-act-card-stats";
    public const string ActionMatchStats = "dash-act-match-stats";
    public const string ActionMatchHistory = "dash-act-match-hist";
    public const string ActionLiveReplays = "dash-act-replays";
    public const string ActionDeckModalButton = "dash-act-deck-modal";
    public const string DeckDecodeModal = "dash-deck-modal";
    public const string DeckDecodeModalCodeInput = "sharing-code";

    public const string SharePrefix = "dash-share";
    public const string ShareDeckButton = "dash-share-deck";

    public static string Refresh(UserDashboardView view) => $"{RefreshPrefix}:{(int)view}";
    public static string SnapshotToggle(UserDashboardView view) => $"{SnapshotTogglePrefix}:{(int)view}";
    public static string TrackingToggle(UserDashboardView view) => $"{TrackingTogglePrefix}:{(int)view}";
    public static string LanguageMenu(ulong ownerUserId, UserDashboardView view) => $"{LanguageMenuPrefix}:{ownerUserId}:{(int)view}";
    public static string ShareFollowUp(string kind, Guid accountId) => $"{SharePrefix}:{kind}:{accountId:N}";
}

public sealed record DashboardCommandMentions(
    string Deck,
    string TcgCard,
    string Duel,
    string Tcg,
    string Hoyolab,
    string Card,
    string CardSnapshot,
    string TcgTrack
)
{
    public static readonly DashboardCommandMentions Fallback = new(
        Deck: "`/deck`",
        TcgCard: "`/tcg-card`",
        Duel: "`/duel`",
        Tcg: "`/tcg`",
        Hoyolab: "`/hoyolab`",
        Card: "`/card`",
        CardSnapshot: "`/card-snapshot`",
        TcgTrack: "`/tcg-track`"
    );

    public static DashboardCommandMentions FromCommands(IEnumerable<ApplicationCommand> commands)
    {
        var byName = commands
            .GroupBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Id, StringComparer.OrdinalIgnoreCase);

        string Mention(string name) => byName.TryGetValue(name, out var id) ? $"</{name}:{id}>" : $"`/{name}`";

        return new DashboardCommandMentions(
            Deck: Mention("deck"),
            TcgCard: Mention("tcg-card"),
            Duel: Mention("duel"),
            Tcg: Mention("tcg"),
            Hoyolab: Mention("hoyolab"),
            Card: Mention("card"),
            CardSnapshot: Mention("card-snapshot"),
            TcgTrack: Mention("tcg-track")
        );
    }
}

public sealed record DashboardDisplayNames(
    IReadOnlyDictionary<ulong, string> ChannelNames,
    IReadOnlyDictionary<ulong, string> GuildNames
)
{
    public static readonly DashboardDisplayNames Empty = new(
        new Dictionary<ulong, string>(),
        new Dictionary<ulong, string>()
    );

    public static DashboardDisplayNames FromGateway(NetCord.Gateway.GatewayClient? client, ulong? guildId)
    {
        if (client == null)
            return Empty;

        var guildNames = new Dictionary<ulong, string>();
        var channelNames = new Dictionary<ulong, string>();

        foreach (var kvp in client.Cache.Guilds)
        {
            if (!string.IsNullOrWhiteSpace(kvp.Value.Name))
                guildNames[kvp.Key] = kvp.Value.Name;
        }

        if (guildId is > 0 && client.Cache.Guilds.TryGetValue(guildId.Value, out var guild))
        {
            foreach (var ch in guild.Channels)
            {
                if (!string.IsNullOrWhiteSpace(ch.Value.Name))
                    channelNames[ch.Key] = ch.Value.Name;
            }
        }

        return new DashboardDisplayNames(channelNames, guildNames);
    }
}

public static class UserDashboardComponentBuilder
{
    private static readonly IBotLocalizer DefaultLocalizer = new JsonBotLocalizer();

    public static IReadOnlyList<IMessageComponentProperties> BuildDashboardComponents(
        UserDashboardState state,
        UserDashboardView view,
        DashboardCommandMentions? mentions = null,
        string? statusNotice = null,
        DashboardDisplayNames? displayNames = null,
        IBotLocalizer? localizer = null,
        string? locale = null
    )
    {
        var loc = localizer ?? DefaultLocalizer;
        var resolvedLocale = BotLocale.Normalize(locale ?? state.PreferredLocale);
        mentions ??= DashboardCommandMentions.Fallback;
        displayNames ??= DashboardDisplayNames.Empty;
        var accentColor = state.ActiveAccount == null
            ? Color.Orange.ToNetCordColor()
            : Color.Purple.ToNetCordColor();

        var container = new ComponentContainerProperties()
            .WithAccentColor(accentColor);

        if (!string.IsNullOrWhiteSpace(statusNotice))
        {
            container.AddComponents(
                new TextDisplayProperties(statusNotice),
                new ComponentSeparatorProperties().WithSpacing(ComponentSeparatorSpacingSize.Small)
            );
        }

        switch (view)
        {
            case UserDashboardView.Accounts:
                BuildAccountsView(container, state);
                break;
            case UserDashboardView.Snapshots:
                BuildSnapshotsView(container, state);
                break;
            case UserDashboardView.MatchTracking:
                BuildMatchTrackingView(container, state, displayNames);
                break;
            case UserDashboardView.Lookup:
                BuildLookupView(container, mentions);
                break;
            case UserDashboardView.Overview:
            default:
                BuildOverviewView(container, state, loc, resolvedLocale);
                break;
        }

        container.AddComponents(
            new ComponentSeparatorProperties().WithSpacing(ComponentSeparatorSpacingSize.Small),
            BuildNavigationRow(view, loc, resolvedLocale),
            BuildLanguageRow(state, view, loc, resolvedLocale)
        );

        return [container];
    }

    private static void BuildOverviewView(
        ComponentContainerProperties container,
        UserDashboardState state,
        IBotLocalizer loc,
        string locale
    )
    {
        if (state.Accounts.Count == 0)
        {
            container.AddComponents(
                new TextDisplayProperties(
                    $"{loc.Get(locale, "dashboard.title")}\n{loc.Get(locale, "dashboard.onboarding_body")}"
                ),
                new ActionRowProperties
                {
                    new ButtonProperties(
                        customId: AddHoyolabAccountComponentInteraction.CustomId,
                        label: loc.Get(locale, "dashboard.btn_link_account"),
                        style: ButtonStyle.Success
                    ),
                    new ButtonProperties(
                        customId: DashboardCustomIds.Refresh(UserDashboardView.Overview),
                        label: loc.Get(locale, "common.refresh"),
                        style: ButtonStyle.Secondary
                    )
                }
            );
            return;
        }

        if (state.ActiveAccount == null)
        {
            container.AddComponents(
                new TextDisplayProperties(
                    $"{loc.Get(locale, "dashboard.title")}\n{loc.Format(locale, "dashboard.no_active_body", ("count", state.Accounts.Count))}"
                ),
                BuildAccountSwitchRow(state),
                new ActionRowProperties
                {
                    new ButtonProperties(
                        customId: DashboardCustomIds.Refresh(UserDashboardView.Overview),
                        label: loc.Get(locale, "common.refresh"),
                        style: ButtonStyle.Secondary
                    )
                }
            );
            return;
        }

        var acc = state.ActiveAccount;
        var dailyStatus = loc.Get(locale, acc.IsDailySnapshotEnabled ? "common.enabled" : "common.disabled");
        var lastCheckText = acc.LastDailyCheckDate.HasValue
            ? acc.LastDailyCheckDate.Value.ToString("yyyy-MM-dd")
            : loc.Get(locale, "common.pending");
        var reportDestSummary = FormatReportDestinationsSummary(state.ReportDestinations);

        var trackStatus = loc.Get(locale, acc.IsMatchTrackingEnabled ? "common.enabled" : "common.disabled");
        var matchDestSummary = FormatMatchDestinationsSummary(state.MatchDestinations);
        var lastMatchSummary = state.LastMatch != null
            ? $"{loc.Get(locale, state.LastMatch.IsWin ? "common.win" : "common.loss")} ({BotLocale.TranslateMatchType(loc, locale, state.LastMatch.MatchType)}) <t:{state.LastMatch.MatchTimeUtc.ToUnixTimeSeconds()}:R>"
            : loc.Get(locale, "common.none_recorded");

        var langLabel = BotLocale.GetDisplayLabel(state.PreferredLocale, loc, locale);

        container.AddComponents(
            new TextDisplayProperties(
                $"{loc.Get(locale, "dashboard.title")}\n" +
                loc.Format(
                    locale,
                    "dashboard.overview.summary",
                    ("uid", acc.GameRoleId),
                    ("region", acc.Region),
                    ("count", state.Accounts.Count),
                    ("language", langLabel),
                    ("daily_status", dailyStatus),
                    ("last_check", lastCheckText),
                    ("report_dest", reportDestSummary),
                    ("track_status", trackStatus),
                    ("tracked_count", state.TotalTrackedMatches),
                    ("match_dest", matchDestSummary),
                    ("last_match", lastMatchSummary)
                )
            ),
            new ActionRowProperties
            {
                new ButtonProperties(
                    customId: DashboardCustomIds.ActionCardStats,
                    label: loc.Get(locale, "dashboard.btn_card_stats"),
                    style: ButtonStyle.Primary
                ),
                new ButtonProperties(
                    customId: DashboardCustomIds.ActionMatchStats,
                    label: loc.Get(locale, "dashboard.btn_match_stats"),
                    style: ButtonStyle.Primary
                ),
                new ButtonProperties(
                    customId: DashboardCustomIds.ActionLiveReplays,
                    label: loc.Get(locale, "dashboard.btn_replays"),
                    style: ButtonStyle.Secondary
                ),
                new ButtonProperties(
                    customId: DashboardCustomIds.Refresh(UserDashboardView.Overview),
                    label: loc.Get(locale, "common.refresh"),
                    style: ButtonStyle.Secondary
                )
            },
            new ActionRowProperties
            {
                new ButtonProperties(
                    customId: DashboardCustomIds.SnapshotToggle(UserDashboardView.Overview),
                    label: loc.Get(locale, acc.IsDailySnapshotEnabled ? "dashboard.btn_disable_daily" : "dashboard.btn_enable_daily"),
                    style: acc.IsDailySnapshotEnabled ? ButtonStyle.Secondary : ButtonStyle.Success
                ),
                new ButtonProperties(
                    customId: DashboardCustomIds.TrackingToggle(UserDashboardView.Overview),
                    label: loc.Get(locale, acc.IsMatchTrackingEnabled ? "dashboard.btn_disable_tracking" : "dashboard.btn_enable_tracking"),
                    style: acc.IsMatchTrackingEnabled ? ButtonStyle.Secondary : ButtonStyle.Success
                )
            }
        );
    }

    private static void BuildAccountsView(ComponentContainerProperties container, UserDashboardState state)
    {
        var sb = new StringBuilder();
        sb.AppendLine("## HoYoLAB Accounts");

        if (state.Accounts.Count == 0)
        {
            sb.AppendLine("No HoYoLAB accounts are linked yet. Click **Add Account** below to link one.");
        }
        else
        {
            foreach (var acc in state.Accounts)
            {
                var activeBadge = state.ActiveAccount?.Id == acc.Id ? " **[Active]**" : string.Empty;
                var flags = $"Snapshot: {(acc.IsDailySnapshotEnabled ? "On" : "Off")} | Tracking: {(acc.IsMatchTrackingEnabled ? "On" : "Off")}";
                sb.AppendLine($"• UID `{acc.GameRoleId}` ({acc.Region}){activeBadge} — {flags}");
            }
        }

        container.AddComponents(new TextDisplayProperties(sb.ToString().TrimEnd()));

        if (state.Accounts.Count > 0)
        {
            container.AddComponents(BuildAccountSwitchRow(state));
        }

        var buttons = new ActionRowProperties
        {
            new ButtonProperties(
                customId: AddHoyolabAccountComponentInteraction.CustomId,
                label: "Add Account",
                style: ButtonStyle.Success
            )
        };

        if (state.Accounts.Count > 0)
        {
            buttons.Add(
                new ButtonProperties(
                    customId: UpdateActiveHoyolabAccountComponentInteraction.CustomId,
                    label: "Update Active UID",
                    style: ButtonStyle.Secondary
                )
            );
            buttons.Add(
                new ButtonProperties(
                    customId: RemoveHoyolabAccountComponentInteraction.CustomId,
                    label: "Remove Account",
                    style: ButtonStyle.Danger
                )
            );
        }

        buttons.Add(
            new ButtonProperties(
                customId: DashboardCustomIds.Refresh(UserDashboardView.Accounts),
                label: "Refresh",
                style: ButtonStyle.Secondary
            )
        );

        container.AddComponents(buttons);
    }

    private static void BuildSnapshotsView(ComponentContainerProperties container, UserDashboardState state)
    {
        if (state.ActiveAccount == null)
        {
            container.AddComponents(
                new TextDisplayProperties(
                    """
                    ## Snapshots & Daily Reports
                    You need an active HoYoLAB account to manage snapshots and daily reports.
                    Switch to **Accounts** below to link or activate an account.
                    """
                )
            );
            return;
        }

        var acc = state.ActiveAccount;
        var sb = new StringBuilder();
        sb.AppendLine("## Snapshots & Daily Reports");
        sb.AppendLine($"**Account:** `{acc.GameRoleId}` ({acc.Region})");
        sb.AppendLine($"**Daily Snapshot:** {(acc.IsDailySnapshotEnabled ? "Enabled" : "Disabled")} (Last check: {(acc.LastDailyCheckDate.HasValue ? acc.LastDailyCheckDate.Value.ToString("yyyy-MM-dd") : "Pending")})");
        sb.AppendLine($"**Daily Report Destinations:** {FormatReportDestinationsSummary(state.ReportDestinations)}");
        sb.AppendLine();

        if (state.RecentSnapshots.Count == 0)
        {
            sb.AppendLine($"*No custom or version snapshots saved yet* (+ {state.DailySnapshotCount} daily snapshots).");
        }
        else
        {
            sb.AppendLine($"**Recent Milestones** (+ {state.DailySnapshotCount} daily snapshots):");
            foreach (var snap in state.RecentSnapshots.Take(8))
            {
                var tag = snap.SnapshotType == SnapshotType.GameVersion ? "[Version]" : "[Custom]";
                sb.AppendLine($"• {tag} **{snap.Name}** — {snap.TotalGames} games ({snap.TotalWins} wins) • <t:{snap.CreatedAt.ToUnixTimeSeconds()}:d>");
            }
        }

        container.AddComponents(new TextDisplayProperties(sb.ToString().TrimEnd()));

        var customSnapshots = state.RecentSnapshots
            .Where(s => s.SnapshotType == SnapshotType.UserCustom)
            .Take(25)
            .ToList();

        if (customSnapshots.Count > 0)
        {
            var deleteMenu = new StringMenuProperties(DashboardCustomIds.SnapshotDeleteMenu)
                .WithPlaceholder("Delete a custom snapshot...");

            foreach (var snap in customSnapshots)
            {
                deleteMenu.AddOptions(
                    new StringMenuSelectOptionProperties(
                        label: TruncateLabel(snap.Name),
                        value: snap.Name
                    ).WithDescription($"{snap.TotalGames} games, {snap.TotalWins} wins")
                );
            }

            container.AddComponents(deleteMenu);
        }

        var hasDmReport = state.ReportDestinations.Any(d => d.IsDirectMessage);

        var row1 = new ActionRowProperties
        {
            new ButtonProperties(
                customId: DashboardCustomIds.SnapshotToggle(UserDashboardView.Snapshots),
                label: acc.IsDailySnapshotEnabled ? "Disable Daily Snapshot" : "Enable Daily Snapshot",
                style: acc.IsDailySnapshotEnabled ? ButtonStyle.Secondary : ButtonStyle.Success
            ),
            new ButtonProperties(
                customId: DashboardCustomIds.SnapshotSaveButton,
                label: "Save Snapshot",
                style: ButtonStyle.Primary
            ),
            new ButtonProperties(
                customId: DashboardCustomIds.ActionCardStats,
                label: "View Card Stats",
                style: ButtonStyle.Primary
            )
        };

        var row2 = new ActionRowProperties
        {
            new ButtonProperties(
                customId: DashboardCustomIds.ReportDmToggle,
                label: hasDmReport ? "Unsubscribe DM Report" : "Subscribe DM Report",
                style: hasDmReport ? ButtonStyle.Danger : ButtonStyle.Success
            )
        };

        if (state.IsInGuild)
        {
            var isHereSubscribed = state.ChannelId.HasValue &&
                state.ReportDestinations.Any(d => !d.IsDirectMessage && d.ThreadOrChannelId == state.ChannelId.Value);

            if (isHereSubscribed || state.ApprovedReportChannels.Count > 0)
            {
                row2.Add(
                    new ButtonProperties(
                        customId: DashboardCustomIds.ReportGuildAction,
                        label: isHereSubscribed ? "Unsubscribe Here" : "Subscribe / Create Thread",
                        style: isHereSubscribed ? ButtonStyle.Danger : ButtonStyle.Primary
                    )
                );
            }
        }

        row2.Add(
            new ButtonProperties(
                customId: DashboardCustomIds.Refresh(UserDashboardView.Snapshots),
                label: "Refresh",
                style: ButtonStyle.Secondary
            )
        );

        container.AddComponents(row1, row2);
    }

    private static void BuildMatchTrackingView(
        ComponentContainerProperties container,
        UserDashboardState state,
        DashboardDisplayNames displayNames
    )
    {
        if (state.ActiveAccount == null)
        {
            container.AddComponents(
                new TextDisplayProperties(
                    """
                    ## TCG Match Tracking
                    You need an active HoYoLAB account to configure automatic match tracking.
                    Switch to **Accounts** below to link or activate an account.
                    """
                )
            );
            return;
        }

        var acc = state.ActiveAccount;
        var lastMatchLine = state.LastMatch != null
            ? $"{(state.LastMatch.IsWin ? "Win" : "Loss")} ({state.LastMatch.MatchType}) • <t:{state.LastMatch.MatchTimeUtc.ToUnixTimeSeconds()}:R>"
            : "No matches tracked yet";

        var sb = new StringBuilder();
        sb.AppendLine("## TCG Match Tracking");
        sb.AppendLine($"**Account:** `{acc.GameRoleId}` ({acc.Region})");
        sb.AppendLine($"**Tracking Status:** {(acc.IsMatchTrackingEnabled ? "Enabled" : "Disabled")}");
        sb.AppendLine($"**Tracked Matches:** {state.TotalTrackedMatches} total ({state.IncludedTrackedMatches} included in stats)");
        sb.AppendLine($"**Last Match:** {lastMatchLine}");
        sb.AppendLine($"**Active Destinations:** {FormatMatchDestinationsSummary(state.MatchDestinations)}");

        var hasGuildChannels = state.IsInGuild &&
            (state.ApprovedMatchChannels.Count > 0 || state.ApprovedReportChannels.Count > 0);

        if (state.IsInGuild && state.ApprovedMatchChannels.Count > 0)
        {
            var suggestedChannels = string.Join(", ", state.ApprovedMatchChannels.Select(c => $"<#{c.ChannelId}>"));
            sb.AppendLine($"**Suggested Server Channels:** {suggestedChannels}");
        }

        if (state.IsInGuild && state.ApprovedReportChannels.Count > 0)
        {
            var parentChannels = string.Join(", ", state.ApprovedReportChannels.Select(c => $"<#{c.ChannelId}>"));
            sb.AppendLine($"**Thread Option:** Open a thread in {parentChannels} and run `/dashboard` or `/tcg-track subscribe` there.");
        }

        if (!hasGuildChannels && state.SuggestedCommunityGuilds.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("**Community Servers with Match Tracking:**");
            foreach (var guild in state.SuggestedCommunityGuilds)
            {
                var guildName = displayNames.GuildNames.TryGetValue(guild.GuildId, out var name) && !string.IsNullOrWhiteSpace(name)
                    ? name
                    : "Community Server";
                sb.AppendLine($"• **{guildName}** ({guild.MatchChannelCount} direct, {guild.ReportChannelCount} report channel(s))");
            }
        }

        container.AddComponents(new TextDisplayProperties(sb.ToString().TrimEnd()));

        if (state.IsInGuild && state.ApprovedMatchChannels.Count > 0)
        {
            var channelMenu = new StringMenuProperties(DashboardCustomIds.TrackingChannelSelectMenu)
                .WithPlaceholder(acc.IsMatchTrackingEnabled
                    ? "Subscribe or unsubscribe an approved channel..."
                    : "Enable Match Tracking first to subscribe a channel")
                .WithDisabled(!acc.IsMatchTrackingEnabled);

            foreach (var ch in state.ApprovedMatchChannels.Take(25))
            {
                var isSubscribed = state.MatchDestinations.Any(d =>
                    !d.IsDirectMessage && d.GuildId == ch.GuildId && d.DestinationId == ch.ChannelId);

                var label = displayNames.ChannelNames.TryGetValue(ch.ChannelId, out var chName) && !string.IsNullOrWhiteSpace(chName)
                    ? $"#{chName}"
                    : $"Channel {ch.ChannelId}";

                channelMenu.AddOptions(
                    new StringMenuSelectOptionProperties(
                        label: TruncateLabel(label),
                        value: ch.ChannelId.ToString()
                    ).WithDescription(isSubscribed
                        ? "Subscribed — Select to unsubscribe"
                        : "Approved channel — Select to subscribe")
                );
            }

            container.AddComponents(channelMenu);
        }

        var row1 = new ActionRowProperties
        {
            new ButtonProperties(
                customId: DashboardCustomIds.TrackingToggle(UserDashboardView.MatchTracking),
                label: acc.IsMatchTrackingEnabled ? "Disable Tracking" : "Enable Tracking",
                style: acc.IsMatchTrackingEnabled ? ButtonStyle.Secondary : ButtonStyle.Success
            ),
            new ButtonProperties(
                customId: DashboardCustomIds.ActionMatchStats,
                label: "Match Stats",
                style: ButtonStyle.Primary
            ),
            new ButtonProperties(
                customId: DashboardCustomIds.ActionMatchHistory,
                label: "Match History",
                style: ButtonStyle.Primary
            ),
            new ButtonProperties(
                customId: DashboardCustomIds.ActionLiveReplays,
                label: "Recent Replays",
                style: ButtonStyle.Secondary
            )
        };

        var hasDmTracking = state.MatchDestinations.Any(d => d.IsDirectMessage);
        var row2 = new ActionRowProperties
        {
            new ButtonProperties(
                customId: DashboardCustomIds.TrackingDmToggle,
                label: hasDmTracking ? "Unsubscribe DM" : "Subscribe DM",
                style: hasDmTracking ? ButtonStyle.Danger : ButtonStyle.Success
            )
        };

        if (state.IsInGuild)
        {
            var isHereSubscribed = state.ChannelId.HasValue &&
                state.MatchDestinations.Any(d => !d.IsDirectMessage && d.DestinationId == state.ChannelId.Value);

            if (isHereSubscribed || state.ApprovedMatchChannels.Count > 0 || state.ApprovedReportChannels.Count > 0)
            {
                row2.Add(
                    new ButtonProperties(
                        customId: DashboardCustomIds.TrackingGuildAction,
                        label: isHereSubscribed ? "Unsubscribe Here" : "Subscribe This Channel/Thread",
                        style: isHereSubscribed ? ButtonStyle.Danger : ButtonStyle.Primary
                    )
                );
            }
        }

        row2.Add(
            new ButtonProperties(
                customId: DashboardCustomIds.Refresh(UserDashboardView.MatchTracking),
                label: "Refresh",
                style: ButtonStyle.Secondary
            )
        );

        container.AddComponents(row1, row2);

        if (!hasGuildChannels && state.SuggestedCommunityGuilds.Count > 0)
        {
            var communityRow = new ActionRowProperties();
            foreach (var guild in state.SuggestedCommunityGuilds.Take(5))
            {
                var guildName = displayNames.GuildNames.TryGetValue(guild.GuildId, out var name) && !string.IsNullOrWhiteSpace(name)
                    ? name
                    : "Community Server";
                var buttonLabel = $"Join {guildName}";
                if (buttonLabel.Length > 80)
                    buttonLabel = $"{buttonLabel[..77]}...";

                communityRow.Add(new LinkButtonProperties(
                    url: guild.InviteUrl,
                    label: buttonLabel
                ));
            }

            if (communityRow.Any())
            {
                container.AddComponents(communityRow);
            }
        }
    }

    private static void BuildLookupView(ComponentContainerProperties container, DashboardCommandMentions mentions)
    {
        container.AddComponents(
            new TextDisplayProperties(
                $"""
                 ## Lookup & Play Shortcuts
                 Use the quick shortcuts or clickable commands below (autocomplete and player pickers work directly in Discord):

                 • {mentions.Deck} — Decode a Genius Invokation deck sharing code or inspect your saved in-game decks
                 • {mentions.TcgCard} — Search any character or action card with full skill details
                 • {mentions.Duel} — Challenge another server member to a match
                 • {mentions.Tcg} — Inspect recent match replays for any UID

                 *Tip: You can also click **Quick Decode Deck** below to paste a sharing code without leaving the dashboard.*
                 """
            ),
            new ActionRowProperties
            {
                new ButtonProperties(
                    customId: DashboardCustomIds.ActionDeckModalButton,
                    label: "Quick Decode Deck",
                    style: ButtonStyle.Primary
                ),
                new ButtonProperties(
                    customId: DashboardCustomIds.ActionLiveReplays,
                    label: "My Recent Replays",
                    style: ButtonStyle.Secondary
                ),
                new ButtonProperties(
                    customId: DashboardCustomIds.Refresh(UserDashboardView.Lookup),
                    label: "Refresh",
                    style: ButtonStyle.Secondary
                )
            }
        );
    }

    private static StringMenuProperties BuildNavigationRow(
        UserDashboardView currentView,
        IBotLocalizer loc,
        string locale
    )
    {
        var navMenu = new StringMenuProperties(DashboardCustomIds.NavMenu)
            .WithPlaceholder(loc.Get(locale, "dashboard.nav.placeholder"));

        navMenu.AddOptions(
            new StringMenuSelectOptionProperties(loc.Get(locale, "dashboard.nav.overview"), ((int)UserDashboardView.Overview).ToString())
                .WithDescription(TruncateLabel(loc.Get(locale, "dashboard.nav.overview_desc")))
                .WithDefault(currentView == UserDashboardView.Overview),
            new StringMenuSelectOptionProperties(loc.Get(locale, "dashboard.nav.accounts"), ((int)UserDashboardView.Accounts).ToString())
                .WithDescription(TruncateLabel(loc.Get(locale, "dashboard.nav.accounts_desc")))
                .WithDefault(currentView == UserDashboardView.Accounts),
            new StringMenuSelectOptionProperties(loc.Get(locale, "dashboard.nav.snapshots"), ((int)UserDashboardView.Snapshots).ToString())
                .WithDescription(TruncateLabel(loc.Get(locale, "dashboard.nav.snapshots_desc")))
                .WithDefault(currentView == UserDashboardView.Snapshots),
            new StringMenuSelectOptionProperties(loc.Get(locale, "dashboard.nav.tracking"), ((int)UserDashboardView.MatchTracking).ToString())
                .WithDescription(TruncateLabel(loc.Get(locale, "dashboard.nav.tracking_desc")))
                .WithDefault(currentView == UserDashboardView.MatchTracking),
            new StringMenuSelectOptionProperties(loc.Get(locale, "dashboard.nav.lookup"), ((int)UserDashboardView.Lookup).ToString())
                .WithDescription(TruncateLabel(loc.Get(locale, "dashboard.nav.lookup_desc")))
                .WithDefault(currentView == UserDashboardView.Lookup)
        );

        return navMenu;
    }

    private static StringMenuProperties BuildLanguageRow(
        UserDashboardState state,
        UserDashboardView currentView,
        IBotLocalizer loc,
        string locale
    )
    {
        var menu = new StringMenuProperties(DashboardCustomIds.LanguageMenu(state.DiscordUserId, currentView))
            .WithPlaceholder(loc.Get(locale, "locale.selector_placeholder"));

        menu.AddOptions(
            new StringMenuSelectOptionProperties(loc.Get(locale, "locale.auto"), BotLocale.Auto)
                .WithDescription(TruncateLabel(loc.Get(locale, "locale.option_auto_desc")))
                .WithDefault(state.PreferredLocale is null),
            new StringMenuSelectOptionProperties("English (en-US)", BotLocale.EnUs)
                .WithDescription(TruncateLabel(loc.Get(locale, "locale.option_en_desc")))
                .WithDefault(string.Equals(state.PreferredLocale, BotLocale.EnUs, StringComparison.OrdinalIgnoreCase)),
            new StringMenuSelectOptionProperties("Tiếng Việt (vi-VN)", BotLocale.ViVn)
                .WithDescription(TruncateLabel(loc.Get(locale, "locale.option_vi_desc")))
                .WithDefault(string.Equals(state.PreferredLocale, BotLocale.ViVn, StringComparison.OrdinalIgnoreCase))
        );

        return menu;
    }

    private static StringMenuProperties BuildAccountSwitchRow(UserDashboardState state)
    {
        var switchMenu = new StringMenuProperties(DashboardCustomIds.AccountSwitchMenu)
            .WithPlaceholder("Switch active HoYoLAB account...");

        foreach (var acc in state.Accounts.Take(25))
        {
            var isActive = state.ActiveAccount?.Id == acc.Id;
            switchMenu.AddOptions(
                new StringMenuSelectOptionProperties(
                    label: TruncateLabel($"{acc.GameRoleId} ({acc.Region})"),
                    value: acc.GameRoleId
                )
                .WithDescription(isActive ? "Currently active account" : "Click to set as active account")
                .WithDefault(isActive)
            );
        }

        return switchMenu;
    }

    private static string FormatReportDestinationsSummary(IReadOnlyList<DashboardReportDestinationItem> destinations)
    {
        if (destinations.Count == 0)
            return "*None configured*";

        return string.Join(", ", destinations.Select(d => d.IsDirectMessage ? "Direct Messages" : $"<#{d.ThreadOrChannelId}>"));
    }

    private static string FormatMatchDestinationsSummary(IReadOnlyList<DashboardMatchDestinationItem> destinations)
    {
        if (destinations.Count == 0)
            return "*None configured*";

        return string.Join(", ", destinations.Select(d => d.IsDirectMessage ? "Direct Messages" : $"<#{d.DestinationId}>"));
    }

    private static string TruncateLabel(string text)
        => text.Length <= 100 ? text : $"{text[..97]}...";
}
