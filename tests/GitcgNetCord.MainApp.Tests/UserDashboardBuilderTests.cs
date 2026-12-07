using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Enums;
using GitcgNetCord.MainApp.Commands.Interactions;
using GitcgNetCord.MainApp.Models;
using NetCord;
using NetCord.Rest;
using Xunit;

namespace GitcgNetCord.MainApp.Tests;

public class UserDashboardBuilderTests
{
    private static UserDashboardState CreateState(
        bool hasAccounts = true,
        bool hasActiveAccount = true,
        ulong? guildId = 2002UL,
        ulong? channelId = 7101UL,
        bool hasApprovedChannels = true,
        bool hasSnapshots = true,
        bool hasDestinations = true
    )
    {
        var accId = Guid.NewGuid();
        List<DashboardAccountItem> accounts = hasAccounts
            ?
            [
                new DashboardAccountItem(accId, "800000001", "os_asia", true, new DateOnly(2026, 12, 7), true),
                new DashboardAccountItem(Guid.NewGuid(), "800000002", "os_usa", false, null, false)
            ]
            : [];

        var active = hasAccounts && hasActiveAccount ? accounts[0] : null;

        List<DashboardSnapshotItem> snapshots = hasSnapshots && active != null
            ?
            [
                new DashboardSnapshotItem("pre-cup", SnapshotType.UserCustom, DateTimeOffset.UtcNow, 15, 10),
                new DashboardSnapshotItem("5.3", SnapshotType.GameVersion, DateTimeOffset.UtcNow.AddDays(-3), 5, 3)
            ]
            : [];

        List<DashboardReportDestinationItem> reportDests = hasDestinations && active != null
            ? [new DashboardReportDestinationItem(1, 9001UL, 0, DateTimeOffset.UtcNow)]
            : [];

        List<DashboardMatchDestinationItem> matchDests = hasDestinations && active != null
            ? [new DashboardMatchDestinationItem(1, 8001UL, 0, MatchTrackingDestinationType.DirectMessage, DateTimeOffset.UtcNow)]
            : [];

        List<DashboardApprovedChannelItem> approved = guildId is > 0 && hasApprovedChannels
            ? [new DashboardApprovedChannelItem(7101UL, guildId.Value)]
            : [];

        return new UserDashboardState(
            DiscordUserId: 1001UL,
            GuildId: guildId,
            ChannelId: channelId,
            Accounts: accounts,
            ActiveAccount: active,
            DailySnapshotCount: active != null ? 4 : 0,
            CustomSnapshotCount: snapshots.Count(s => s.SnapshotType == SnapshotType.UserCustom),
            VersionSnapshotCount: snapshots.Count(s => s.SnapshotType == SnapshotType.GameVersion),
            RecentSnapshots: snapshots,
            ReportDestinations: reportDests,
            MatchDestinations: matchDests,
            TotalTrackedMatches: active != null ? 12 : 0,
            IncludedTrackedMatches: active != null ? 10 : 0,
            LastMatch: active != null ? new DashboardLastMatchInfo(DateTimeOffset.UtcNow, true, "Matching Mode") : null,
            ApprovedReportChannels: approved,
            ApprovedMatchChannels: approved,
            SuggestedCommunityGuilds: []
        );
    }

    private static IEnumerable<string> CollectTextDisplays(ComponentContainerProperties container)
        => container.Components.OfType<TextDisplayProperties>().Select(t => t.Content);

    private static IEnumerable<ButtonProperties> CollectButtons(ComponentContainerProperties container)
        => container.Components
            .OfType<ActionRowProperties>()
            .SelectMany(r => r.OfType<ButtonProperties>());

    private static IEnumerable<StringMenuProperties> CollectMenus(ComponentContainerProperties container)
        => container.Components.OfType<StringMenuProperties>();

    [Fact]
    public void BuildDashboardComponents_UnlinkedUser_ShowsEnglishOnboardingAndLinkButton()
    {
        var state = CreateState(hasAccounts: false, hasActiveAccount: false, hasSnapshots: false, hasDestinations: false);

        var components = UserDashboardComponentBuilder.BuildDashboardComponents(state, UserDashboardView.Overview);
        var container = Assert.IsType<ComponentContainerProperties>(Assert.Single(components));

        var texts = string.Join("\n", CollectTextDisplays(container));
        Assert.Contains("GitCG Player Dashboard", texts);
        Assert.Contains("do not have any linked HoYoLAB accounts", texts);

        var buttons = CollectButtons(container).ToList();
        Assert.Contains(buttons, b => b.CustomId == AddHoyolabAccountComponentInteraction.CustomId && b.Label == "Link HoYoLAB Account");
        Assert.Single(CollectMenus(container), m => m.CustomId == DashboardCustomIds.NavMenu);
    }

    [Theory]
    [InlineData(UserDashboardView.Overview)]
    [InlineData(UserDashboardView.Accounts)]
    [InlineData(UserDashboardView.Snapshots)]
    [InlineData(UserDashboardView.MatchTracking)]
    [InlineData(UserDashboardView.Lookup)]
    public void BuildDashboardComponents_AllViews_ProduceValidCustomIdsAndWithinComponentLimits(UserDashboardView view)
    {
        var state = CreateState();
        var components = UserDashboardComponentBuilder.BuildDashboardComponents(state, view);
        var container = Assert.IsType<ComponentContainerProperties>(Assert.Single(components));

        var buttons = CollectButtons(container).ToList();
        var menus = CollectMenus(container).ToList();

        Assert.All(buttons, b => Assert.InRange(b.CustomId.Length, 1, 100));
        Assert.All(menus, m => Assert.InRange(m.CustomId.Length, 1, 100));
        Assert.Single(menus, m => m.CustomId == DashboardCustomIds.NavMenu);
    }

    [Fact]
    public void BuildDashboardComponents_DmContext_OmitsGuildSubscriptionButtons()
    {
        var state = CreateState(guildId: null, channelId: 999UL, hasApprovedChannels: false);

        var snapContainer = Assert.IsType<ComponentContainerProperties>(
            Assert.Single(UserDashboardComponentBuilder.BuildDashboardComponents(state, UserDashboardView.Snapshots))
        );
        var snapButtons = CollectButtons(snapContainer).ToList();
        Assert.Contains(snapButtons, b => b.CustomId == DashboardCustomIds.ReportDmToggle);
        Assert.DoesNotContain(snapButtons, b => b.CustomId == DashboardCustomIds.ReportGuildAction);

        var trackContainer = Assert.IsType<ComponentContainerProperties>(
            Assert.Single(UserDashboardComponentBuilder.BuildDashboardComponents(state, UserDashboardView.MatchTracking))
        );
        var trackButtons = CollectButtons(trackContainer).ToList();
        Assert.Contains(trackButtons, b => b.CustomId == DashboardCustomIds.TrackingDmToggle);
        Assert.DoesNotContain(trackButtons, b => b.CustomId == DashboardCustomIds.TrackingGuildAction);
    }

    [Fact]
    public void BuildDashboardComponents_GuildContextWithApprovedChannels_IncludesGuildDestinationButton()
    {
        var state = CreateState(guildId: 2002UL, channelId: 7101UL, hasApprovedChannels: true);

        var snapContainer = Assert.IsType<ComponentContainerProperties>(
            Assert.Single(UserDashboardComponentBuilder.BuildDashboardComponents(state, UserDashboardView.Snapshots))
        );
        Assert.Contains(CollectButtons(snapContainer), b => b.CustomId == DashboardCustomIds.ReportGuildAction);

        var trackContainer = Assert.IsType<ComponentContainerProperties>(
            Assert.Single(UserDashboardComponentBuilder.BuildDashboardComponents(state, UserDashboardView.MatchTracking))
        );
        Assert.Contains(CollectButtons(trackContainer), b => b.CustomId == DashboardCustomIds.TrackingGuildAction);
    }

    [Fact]
    public void BuildDashboardComponents_LookupView_IncludesClickableCommandMentions()
    {
        var state = CreateState();
        var mentions = new DashboardCommandMentions(
            Deck: "</deck:1>",
            TcgCard: "</tcg-card:2>",
            Duel: "</duel:3>",
            Tcg: "</tcg:4>",
            Hoyolab: "</hoyolab:5>",
            Card: "</card:6>",
            CardSnapshot: "</card-snapshot:7>",
            TcgTrack: "</tcg-track:8>"
        );

        var container = Assert.IsType<ComponentContainerProperties>(
            Assert.Single(UserDashboardComponentBuilder.BuildDashboardComponents(state, UserDashboardView.Lookup, mentions))
        );
        var text = string.Join("\n", CollectTextDisplays(container));

        Assert.Contains("</deck:1>", text);
        Assert.Contains("</tcg-card:2>", text);
        Assert.Contains("</duel:3>", text);
        Assert.Contains("</tcg:4>", text);
        Assert.Contains(CollectButtons(container), b => b.CustomId == DashboardCustomIds.ActionDeckModalButton);
    }

    [Fact]
    public void BuildDashboardComponents_MatchTrackingInGuild_ShowsChannelPickerAndThreadHint()
    {
        var state = CreateState(guildId: 2002UL, channelId: 7101UL, hasApprovedChannels: true);
        var names = new DashboardDisplayNames(
            ChannelNames: new Dictionary<ulong, string> { [7101UL] = "tcg-matches" },
            GuildNames: new Dictionary<ulong, string>()
        );

        var container = Assert.IsType<ComponentContainerProperties>(
            Assert.Single(UserDashboardComponentBuilder.BuildDashboardComponents(
                state,
                UserDashboardView.MatchTracking,
                displayNames: names
            ))
        );

        var text = string.Join("\n", CollectTextDisplays(container));
        Assert.Contains("<#7101>", text);
        Assert.Contains("Open a thread in <#7101>", text);

        var picker = Assert.Single(CollectMenus(container), m => m.CustomId == DashboardCustomIds.TrackingChannelSelectMenu);
        Assert.False(picker.Disabled);
        var option = Assert.Single(picker.Options!);
        Assert.Equal("#tcg-matches", option.Label);
        Assert.Equal("7101", option.Value);
    }

    [Fact]
    public void BuildDashboardComponents_MatchTrackingDisabled_RendersDisabledChannelPicker()
    {
        var accId = Guid.NewGuid();
        var disabledAcc = new DashboardAccountItem(accId, "800000001", "os_asia", false, null, false);
        var state = new UserDashboardState(
            DiscordUserId: 1001UL,
            GuildId: 2002UL,
            ChannelId: 7101UL,
            Accounts: [disabledAcc],
            ActiveAccount: disabledAcc,
            DailySnapshotCount: 0,
            CustomSnapshotCount: 0,
            VersionSnapshotCount: 0,
            RecentSnapshots: [],
            ReportDestinations: [],
            MatchDestinations: [],
            TotalTrackedMatches: 0,
            IncludedTrackedMatches: 0,
            LastMatch: null,
            ApprovedReportChannels: [],
            ApprovedMatchChannels: [new DashboardApprovedChannelItem(7101UL, 2002UL)],
            SuggestedCommunityGuilds: []
        );

        var container = Assert.IsType<ComponentContainerProperties>(
            Assert.Single(UserDashboardComponentBuilder.BuildDashboardComponents(state, UserDashboardView.MatchTracking))
        );

        var picker = Assert.Single(CollectMenus(container), m => m.CustomId == DashboardCustomIds.TrackingChannelSelectMenu);
        Assert.True(picker.Disabled);
    }

    [Fact]
    public void BuildDashboardComponents_MatchTrackingInDmOrUnconfiguredGuild_ShowsCommunityLinkButtons()
    {
        var accId = Guid.NewGuid();
        var acc = new DashboardAccountItem(accId, "800000001", "os_asia", false, null, true);
        var state = new UserDashboardState(
            DiscordUserId: 1001UL,
            GuildId: null,
            ChannelId: 999UL,
            Accounts: [acc],
            ActiveAccount: acc,
            DailySnapshotCount: 0,
            CustomSnapshotCount: 0,
            VersionSnapshotCount: 0,
            RecentSnapshots: [],
            ReportDestinations: [],
            MatchDestinations: [],
            TotalTrackedMatches: 0,
            IncludedTrackedMatches: 0,
            LastMatch: null,
            ApprovedReportChannels: [],
            ApprovedMatchChannels: [],
            SuggestedCommunityGuilds:
            [
                new DashboardSuggestedGuildItem(4001UL, "https://discord.gg/gitcg", 2, 1)
            ]
        );

        var names = new DashboardDisplayNames(
            ChannelNames: new Dictionary<ulong, string>(),
            GuildNames: new Dictionary<ulong, string> { [4001UL] = "GitCG Hub" }
        );

        var container = Assert.IsType<ComponentContainerProperties>(
            Assert.Single(UserDashboardComponentBuilder.BuildDashboardComponents(
                state,
                UserDashboardView.MatchTracking,
                displayNames: names
            ))
        );

        var text = string.Join("\n", CollectTextDisplays(container));
        Assert.Contains("GitCG Hub", text);

        var linkButtons = container.Components
            .OfType<ActionRowProperties>()
            .SelectMany(r => r.OfType<LinkButtonProperties>())
            .ToList();

        var link = Assert.Single(linkButtons);
        Assert.Equal("https://discord.gg/gitcg", link.Url);
        Assert.Equal("Join GitCG Hub", link.Label);
    }
}
