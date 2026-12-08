using System.Net;
using System.Reflection;
using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.Core.Enums;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.MainApp.Commands.Interactions;
using GitcgNetCord.MainApp.Commands.Slash;
using GitcgNetCord.MainApp.Entities.Repositories;
using Microsoft.EntityFrameworkCore;
using NetCord;
using NetCord.JsonModels;
using NetCord.Rest;
using Xunit;

namespace GitcgNetCord.MainApp.Tests;

public class DashboardInteractionsTests
{
    private static AppDbContext CreateInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"DashboardInteractionsDb_{Guid.NewGuid()}")
            .Options;
        return new AppDbContext(options);
    }

    private static RestException CreateForbiddenRestException()
        => new(HttpStatusCode.Forbidden, "Cannot send messages to this user");

    private static GuildThread CreateThread(ulong threadId, ulong parentId, ulong guildId, ulong ownerId)
    {
        var json = new JsonChannel
        {
            Id = threadId,
            ParentId = parentId,
            GuildId = guildId,
            OwnerId = ownerId,
            Type = ChannelType.PublicGuildThread,
            Name = "test-thread"
        };

        var restClient = (RestClient)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(RestClient));
        return (GuildThread)Channel.CreateFromJson(json, restClient);
    }

    private static TextGuildChannel CreateTextChannel(ulong channelId, ulong guildId)
    {
        var json = new JsonChannel
        {
            Id = channelId,
            GuildId = guildId,
            Type = ChannelType.TextGuildChannel,
            Name = "general"
        };

        var restClient = (RestClient)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(RestClient));
        return (TextGuildChannel)Channel.CreateFromJson(json, restClient);
    }

    private static async Task<(HoyolabAccount Account, ActiveHoyolabAccountService ActiveService, HoyolabAccountService AccountService)> SeedUserWithAccountAsync(
        AppDbContext db,
        ulong userId,
        string uid = "800000001",
        bool dailyEnabled = false,
        bool trackingEnabled = false
    )
    {
        var userService = new DiscordUserService(db);
        var accountService = new HoyolabAccountService(db, userService);
        var activeService = new ActiveHoyolabAccountService(accountService, db);

        var account = await accountService.AddHoyolabAccountAsync(
            discordUserId: userId,
            hoyolabUserId: "12345",
            token: "tok",
            gameRoleId: uid,
            region: "os_asia"
        );

        account.IsDailySnapshotEnabled = dailyEnabled;
        account.IsMatchTrackingEnabled = trackingEnabled;
        await db.SaveChangesAsync();

        return (account, activeService, accountService);
    }

    [Fact]
    public async Task ResolveOwnedAccountAsync_RejectsAccountOwnedByAnotherUser()
    {
        await using var db = CreateInMemoryDbContext();
        var (acc, _, _) = await SeedUserWithAccountAsync(db, userId: 1001UL);

        Assert.NotNull(await DashboardComponentInteraction.ResolveOwnedAccountAsync(db, acc.Id, 1001UL));
        Assert.Null(await DashboardComponentInteraction.ResolveOwnedAccountAsync(db, acc.Id, 9999UL));
    }

    [Fact]
    public async Task ToggleDailySnapshotCoreAsync_TogglesStateAndHandlesMissingAccount()
    {
        await using var db = CreateInMemoryDbContext();
        var userService = new DiscordUserService(db);
        var accountService = new HoyolabAccountService(db, userService);
        var activeService = new ActiveHoyolabAccountService(accountService, db);

        var (missingOk, _) = await DashboardComponentInteraction.ToggleDailySnapshotCoreAsync(db, activeService, 555UL);
        Assert.False(missingOk);

        var (acc, active2, _) = await SeedUserWithAccountAsync(db, userId: 1001UL, dailyEnabled: false);
        var (ok1, notice1) = await DashboardComponentInteraction.ToggleDailySnapshotCoreAsync(db, active2, 1001UL);
        Assert.True(ok1);
        Assert.Contains("enabled", notice1);
        Assert.True((await db.HoyolabAccounts.FirstAsync(x => x.Id == acc.Id)).IsDailySnapshotEnabled);

        var (ok2, notice2) = await DashboardComponentInteraction.ToggleDailySnapshotCoreAsync(db, active2, 1001UL);
        Assert.True(ok2);
        Assert.Contains("disabled", notice2);
        Assert.False((await db.HoyolabAccounts.FirstAsync(x => x.Id == acc.Id)).IsDailySnapshotEnabled);
    }

    [Fact]
    public async Task DeleteCustomSnapshotForUserAsync_DeletesCustomOnlyAndRejectsSystemSnapshots()
    {
        await using var db = CreateInMemoryDbContext();
        var (acc, activeService, _) = await SeedUserWithAccountAsync(db, userId: 1001UL);
        var snapService = new CardSnapshotService(db);

        await snapService.SaveSnapshotAsync(acc.GameRoleId, acc.Region, 1001UL, "custom-1", SnapshotType.UserCustom, 10, 6, []);
        await snapService.SaveSnapshotAsync(acc.GameRoleId, acc.Region, null, "5.3", SnapshotType.GameVersion, 5, 3, []);

        var (delSysOk, delSysMsg) = await DashboardComponentInteraction.DeleteCustomSnapshotForUserAsync(activeService, snapService, 1001UL, "5.3");
        Assert.False(delSysOk);
        Assert.Contains("Only custom snapshots", delSysMsg);

        var (delCustomOk, delCustomMsg) = await DashboardComponentInteraction.DeleteCustomSnapshotForUserAsync(activeService, snapService, 1001UL, "custom-1");
        Assert.True(delCustomOk);
        Assert.Contains("Deleted custom snapshot", delCustomMsg);
        Assert.Null(await snapService.GetSnapshotByNameAsync(acc.GameRoleId, 1001UL, "custom-1"));
    }

    [Fact]
    public async Task ToggleDmReportCoreAsync_RequiresDailySnapshot_HandlesSubscribeUnsubscribeAndDmBlocked()
    {
        await using var db = CreateInMemoryDbContext();
        var (acc, activeService, _) = await SeedUserWithAccountAsync(db, userId: 1001UL, dailyEnabled: false);
        var reportService = new DiscordDailyReportService(db);

        var (notEnabledOk, notEnabledMsg) = await DashboardComponentInteraction.ToggleDmReportCoreAsync(
            reportService, activeService, _ => Task.FromResult(777UL), 1001UL);
        Assert.False(notEnabledOk);
        Assert.Contains("Enable Daily Snapshot first", notEnabledMsg);

        acc.IsDailySnapshotEnabled = true;
        await db.SaveChangesAsync();

        var (blockedOk, blockedMsg) = await DashboardComponentInteraction.ToggleDmReportCoreAsync(
            reportService, activeService, _ => throw CreateForbiddenRestException(), 1001UL);
        Assert.False(blockedOk);
        Assert.Contains("Allow direct messages", blockedMsg);

        var (subOk, subMsg) = await DashboardComponentInteraction.ToggleDmReportCoreAsync(
            reportService, activeService, _ => Task.FromResult(777UL), 1001UL);
        Assert.True(subOk);
        Assert.Contains("Subscribed", subMsg);
        Assert.NotNull(await reportService.FindDmSubscriptionAsync(1001UL, acc.Id));

        var (unsubOk, unsubMsg) = await DashboardComponentInteraction.ToggleDmReportCoreAsync(
            reportService, activeService, _ => Task.FromResult(777UL), 1001UL);
        Assert.True(unsubOk);
        Assert.Contains("Unsubscribed", unsubMsg);
        Assert.Null(await reportService.FindDmSubscriptionAsync(1001UL, acc.Id));
    }

    [Fact]
    public async Task HandleGuildReportActionCoreAsync_EnforcesThreadOwnershipAndParentApproval()
    {
        await using var db = CreateInMemoryDbContext();
        const ulong ownerId = 1001UL;
        const ulong intruderId = 2002UL;
        const ulong guildId = 5000UL;
        const ulong parentId = 5100UL;
        const ulong threadId = 5200UL;

        var (ownerAcc, ownerActive, _) = await SeedUserWithAccountAsync(db, ownerId, "800000001", dailyEnabled: true);
        await SeedUserWithAccountAsync(db, intruderId, "800000002", dailyEnabled: true);
        var intruderActive = new ActiveHoyolabAccountService(new HoyolabAccountService(db, new DiscordUserService(db)), db);
        var reportService = new DiscordDailyReportService(db);

        var thread = CreateThread(threadId, parentId, guildId, ownerId);

        // Non-owner, non-subscriber rejected
        var denied = await DashboardComponentInteraction.HandleGuildReportActionCoreAsync(
            reportService, intruderActive, intruderId, guildId, thread);
        Assert.False(denied.Success);
        Assert.Contains("owner, or subscriber", denied.Notice);

        // Owner rejected when parent channel is unapproved
        var unapproved = await DashboardComponentInteraction.HandleGuildReportActionCoreAsync(
            reportService, ownerActive, ownerId, guildId, thread);
        Assert.False(unapproved.Success);
        Assert.Contains("not registered as an approved daily report channel", unapproved.Notice);

        // Approve parent -> owner subscribes -> clicking again unsubscribes
        await reportService.AddReportChannelAsync(parentId, guildId);
        var subscribed = await DashboardComponentInteraction.HandleGuildReportActionCoreAsync(
            reportService, ownerActive, ownerId, guildId, thread);
        Assert.True(subscribed.Success);
        Assert.Contains("Subscribed", subscribed.Notice);

        var unsubscribed = await DashboardComponentInteraction.HandleGuildReportActionCoreAsync(
            reportService, ownerActive, ownerId, guildId, thread);
        Assert.True(unsubscribed.Success);
        Assert.Contains("Unsubscribed", unsubscribed.Notice);
    }

    [Fact]
    public async Task ToggleDmTrackingAndGuildTracking_EnforcesEnabledFlagApprovalOwnershipAndDmBlocked()
    {
        await using var db = CreateInMemoryDbContext();
        const ulong userId = 1001UL;
        const ulong otherUserId = 2002UL;
        const ulong guildId = 6000UL;
        const ulong channelId = 6100UL;
        const ulong threadId = 6200UL;

        var (acc, activeService, _) = await SeedUserWithAccountAsync(db, userId, "800000001", trackingEnabled: false);
        await SeedUserWithAccountAsync(db, otherUserId, "800000002", trackingEnabled: true);
        var otherActive = new ActiveHoyolabAccountService(new HoyolabAccountService(db, new DiscordUserService(db)), db);
        var destService = new MatchTrackingDestinationService(db);
        var reportService = new DiscordDailyReportService(db);

        // Requires tracking enabled
        var (notEnabledOk, notEnabledMsg) = await DashboardComponentInteraction.ToggleDmTrackingCoreAsync(
            destService, activeService, _ => Task.FromResult(888UL), userId);
        Assert.False(notEnabledOk);
        Assert.Contains("does not have match tracking enabled", notEnabledMsg);

        acc.IsMatchTrackingEnabled = true;
        await db.SaveChangesAsync();

        // DM blocked
        var (blockedOk, blockedMsg) = await DashboardComponentInteraction.ToggleDmTrackingCoreAsync(
            destService, activeService, _ => throw CreateForbiddenRestException(), userId);
        Assert.False(blockedOk);
        Assert.Contains("Allow direct messages", blockedMsg);

        // DM subscribe/unsubscribe
        var (subDmOk, _) = await DashboardComponentInteraction.ToggleDmTrackingCoreAsync(
            destService, activeService, _ => Task.FromResult(888UL), userId);
        Assert.True(subDmOk);
        Assert.Single(await destService.GetActiveDestinationsForAccountAsync(acc.Id));

        var (unsubDmOk, _) = await DashboardComponentInteraction.ToggleDmTrackingCoreAsync(
            destService, activeService, _ => Task.FromResult(888UL), userId);
        Assert.True(unsubDmOk);
        Assert.Empty(await destService.GetActiveDestinationsForAccountAsync(acc.Id));

        // Guild channel approval check
        var textChannel = CreateTextChannel(channelId, guildId);
        var (_, unapprovedMsg) = await DashboardComponentInteraction.HandleGuildTrackingActionCoreAsync(
            destService, reportService, activeService, userId, guildId, textChannel);
        Assert.Contains("not registered as an approved match-tracking channel", unapprovedMsg);

        await destService.AddMatchChannelAsync(channelId, guildId);
        var (_, subChannelMsg) = await DashboardComponentInteraction.HandleGuildTrackingActionCoreAsync(
            destService, reportService, activeService, userId, guildId, textChannel);
        Assert.Contains("Successfully subscribed", subChannelMsg);

        // Thread ownership check
        var thread = CreateThread(threadId, channelId, guildId, userId);
        var (_, intruderMsg) = await DashboardComponentInteraction.HandleGuildTrackingActionCoreAsync(
            destService, reportService, otherActive, otherUserId, guildId, thread);
        Assert.Contains("Only the owner or an existing subscriber", intruderMsg);
    }

    [Fact]
    public async Task SaveCustomSnapshotCoreAsync_RejectsEmptyOrOversizedName()
    {
        await using var db = CreateInMemoryDbContext();
        var (acc, _, _) = await SeedUserWithAccountAsync(db, userId: 1001UL);
        var snapService = new CardSnapshotService(db);

        var (emptyOk, _, _, emptyErr) = await CardSnapshotSlashCommand.SaveCustomSnapshotCoreAsync(
            null!, snapService, acc, 1001UL, "   ");
        Assert.False(emptyOk);
        Assert.Contains("between 1 and 50 characters", emptyErr);

        var (longOk, _, _, longErr) = await CardSnapshotSlashCommand.SaveCustomSnapshotCoreAsync(
            null!, snapService, acc, 1001UL, new string('a', 51));
        Assert.False(longOk);
        Assert.Contains("between 1 and 50 characters", longErr);

        await snapService.SaveSnapshotAsync(acc.GameRoleId, acc.Region, null, "5.7", SnapshotType.GameVersion, 20, 10, []);
        var (collisionOk, _, _, collisionErr) = await CardSnapshotSlashCommand.SaveCustomSnapshotCoreAsync(
            null!, snapService, acc, 1001UL, "5.7");
        Assert.False(collisionOk);
        Assert.Contains("conflicts with an existing", collisionErr);
    }

    [Fact]
    public async Task SetDailySnapshotByAccountCoreAsync_SupportsNonActiveAccountAndRejectsUnownedUid()
    {
        await using var db = CreateInMemoryDbContext();
        var (activeAcc, activeService, accountService) = await SeedUserWithAccountAsync(db, userId: 1001UL, uid: "800000001");
        var nonActiveAcc = await accountService.AddHoyolabAccountAsync(1001UL, "222", "tok-2", "800000002", "os_usa");
        await accountService.AddHoyolabAccountAsync(2002UL, "333", "tok-3", "800000003", "os_euro");

        // Omitting account targets active account
        var (defaultOk, defaultAcc, _) = await CardSnapshotSlashCommand.SetDailySnapshotByAccountCoreAsync(
            activeService, accountService, db, 1001UL, enabled: true);
        Assert.True(defaultOk);
        Assert.Equal(activeAcc.Id, defaultAcc!.Id);
        Assert.True((await db.HoyolabAccounts.SingleAsync(x => x.Id == activeAcc.Id)).IsDailySnapshotEnabled);

        // Specifying non-active UID toggles that non-active account without switching active account
        var (nonActiveOk, targetAcc, _) = await CardSnapshotSlashCommand.SetDailySnapshotByAccountCoreAsync(
            activeService, accountService, db, 1001UL, enabled: true, accountUid: "800000002");
        Assert.True(nonActiveOk);
        Assert.Equal(nonActiveAcc.Id, targetAcc!.Id);
        Assert.True((await db.HoyolabAccounts.SingleAsync(x => x.Id == nonActiveAcc.Id)).IsDailySnapshotEnabled);
        Assert.Equal(activeAcc.Id, (await activeService.GetActiveHoyolabAccountAsync(1001UL))!.Id);

        // Specifying another user's UID or unknown UID is rejected
        var (unownedOk, _, unownedErr) = await CardSnapshotSlashCommand.SetDailySnapshotByAccountCoreAsync(
            activeService, accountService, db, 1001UL, enabled: true, accountUid: "800000003");
        Assert.False(unownedOk);
        Assert.Contains("No Hoyolab account with UID '800000003'", unownedErr);
    }

    [Fact]
    public async Task FollowUpHelpers_OmitShareButtonInDmAndDisposeStreamsDeterministically()
    {
        Assert.False(DashboardComponentInteraction.ShouldIncludeShareButton(null));
        Assert.False(DashboardComponentInteraction.ShouldIncludeShareButton(0UL));
        Assert.True(DashboardComponentInteraction.ShouldIncludeShareButton(12345UL));

        var cardStream = new MemoryStream([1, 2, 3]);
        await using (var result = new CardSlashCommand.CardStatsImageResult(true, "Nick", cardStream, null, null))
        {
            Assert.True(result.ImageStream!.CanRead);
        }
        Assert.False(cardStream.CanRead);

        var deckStream = new MemoryStream([4, 5, 6]);
        await using (var result = new DeckSlashCommand.DeckDecodeRenderResult(true, "Deck", deckStream, null))
        {
            Assert.True(result.ImageStream!.CanRead);
        }
        Assert.False(deckStream.CanRead);
    }

    [Fact]
    public async Task ToggleApprovedMatchChannelCoreAsync_EnforcesTrackingEnabledApprovalAndToggles()
    {
        await using var db = CreateInMemoryDbContext();
        const ulong userId = 1001UL;
        const ulong guildId = 6000UL;
        const ulong channelId = 6100UL;

        var (acc, activeService, _) = await SeedUserWithAccountAsync(db, userId, "800000001", trackingEnabled: false);
        var destService = new MatchTrackingDestinationService(db);

        // Stale interaction when tracking disabled
        var (disabledOk, disabledMsg) = await DashboardComponentInteraction.ToggleApprovedMatchChannelCoreAsync(
            destService, activeService, userId, guildId, channelId);
        Assert.False(disabledOk);
        Assert.Contains("Enable Match Tracking first", disabledMsg);

        acc.IsMatchTrackingEnabled = true;
        await db.SaveChangesAsync();

        // Stale interaction when channel not approved
        var (unapprovedOk, unapprovedMsg) = await DashboardComponentInteraction.ToggleApprovedMatchChannelCoreAsync(
            destService, activeService, userId, guildId, channelId);
        Assert.False(unapprovedOk);
        Assert.Contains("no longer registered", unapprovedMsg);

        // Approve -> subscribe -> unsubscribe
        await destService.AddMatchChannelAsync(channelId, guildId);
        var (subOk, subMsg) = await DashboardComponentInteraction.ToggleApprovedMatchChannelCoreAsync(
            destService, activeService, userId, guildId, channelId);
        Assert.True(subOk);
        Assert.Contains("Successfully subscribed", subMsg);
        Assert.Single(await destService.GetActiveDestinationsForAccountAsync(acc.Id));

        var (unsubOk, unsubMsg) = await DashboardComponentInteraction.ToggleApprovedMatchChannelCoreAsync(
            destService, activeService, userId, guildId, channelId);
        Assert.True(unsubOk);
        Assert.Contains("Successfully unsubscribed", unsubMsg);
        Assert.Empty(await destService.GetActiveDestinationsForAccountAsync(acc.Id));
    }
}
