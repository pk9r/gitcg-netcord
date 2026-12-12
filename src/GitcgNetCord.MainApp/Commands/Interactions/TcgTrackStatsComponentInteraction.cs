using System.Text.Json;
using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.Core.Infrastructure.HoyolabServices;
using GitcgNetCord.MainApp.Commands.Slash;
using GitcgSharp.Shared.ImageCreators.MatchTracking.Abstractions;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using NetCord;
using NetCord.Rest;
using NetCord.Services.ComponentInteractions;

namespace GitcgNetCord.MainApp.Commands.Interactions;

public enum TcgTrackStatsTab
{
    Overview = 0,
    Lineups = 1,
    Characters = 2,
    Matchups = 3
}

public sealed record TcgTrackStatsSessionState(
    ulong InvokerUserId,
    string GameUid,
    string Region,
    string? MatchTypeFilter,
    int? Days,
    int? CharacterCardId,
    string MinGames
);

public static class TcgTrackStatsComponentInteraction
{
    public const string TabCustomId = "ttrk-stab";
    public const string RangeCustomId = "ttrk-srange";

    private static readonly DistributedCacheEntryOptions SessionCacheOptions = new()
    {
        AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(24)
    };

    public static string GetTabCustomId(Guid sessionId, TcgTrackStatsTab tab)
        => $"{TabCustomId}:{sessionId:N}:{(int)tab}";

    public static string GetRangeCustomId(Guid sessionId, TcgTrackStatsTab currentTab, int daysValue)
        => $"{RangeCustomId}:{sessionId:N}:{(int)currentTab}:{daysValue}";

    public static string GetCacheKey(Guid sessionId)
        => $"ttrk-stats-session:{sessionId:N}";

    public static async Task SaveSessionAsync(
        IDistributedCache cache,
        Guid sessionId,
        TcgTrackStatsSessionState state,
        CancellationToken cancellationToken = default
    )
    {
        var json = JsonSerializer.Serialize(state);
        await cache.SetStringAsync(GetCacheKey(sessionId), json, SessionCacheOptions, cancellationToken);
    }

    public static async Task<TcgTrackStatsSessionState?> LoadSessionAsync(
        IDistributedCache cache,
        Guid sessionId,
        CancellationToken cancellationToken = default
    )
    {
        var json = await cache.GetStringAsync(GetCacheKey(sessionId), cancellationToken);
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            return JsonSerializer.Deserialize<TcgTrackStatsSessionState>(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static async Task SwitchTabAsync(
        IDistributedCache cache,
        TrackedMatchService trackedMatchService,
        HoyolabCardRoleService cardRoleService,
        IMatchNotificationSender notificationSender,
        IMatchStatsOverviewImageCreator overviewImageCreator,
        ILoggerFactory loggerFactory,
        ButtonInteractionContext context,
        Guid sessionId,
        int tabIndex
    )
    {
        var targetTab = Enum.IsDefined(typeof(TcgTrackStatsTab), tabIndex)
            ? (TcgTrackStatsTab)tabIndex
            : TcgTrackStatsTab.Overview;

        await HandleUpdateAsync(
            cache,
            trackedMatchService,
            cardRoleService,
            notificationSender,
            overviewImageCreator,
            loggerFactory.CreateLogger(typeof(TcgTrackStatsComponentInteraction)),
            context,
            sessionId,
            targetTab,
            newDaysOverride: null,
            applyDaysOverride: false
        );
    }

    public static async Task SwitchRangeAsync(
        IDistributedCache cache,
        TrackedMatchService trackedMatchService,
        HoyolabCardRoleService cardRoleService,
        IMatchNotificationSender notificationSender,
        IMatchStatsOverviewImageCreator overviewImageCreator,
        ILoggerFactory loggerFactory,
        ButtonInteractionContext context,
        Guid sessionId,
        int tabIndex,
        int daysValue
    )
    {
        var currentTab = Enum.IsDefined(typeof(TcgTrackStatsTab), tabIndex)
            ? (TcgTrackStatsTab)tabIndex
            : TcgTrackStatsTab.Overview;

        int? newDays = daysValue > 0 ? daysValue : null;

        await HandleUpdateAsync(
            cache,
            trackedMatchService,
            cardRoleService,
            notificationSender,
            overviewImageCreator,
            loggerFactory.CreateLogger(typeof(TcgTrackStatsComponentInteraction)),
            context,
            sessionId,
            currentTab,
            newDaysOverride: newDays,
            applyDaysOverride: true
        );
    }

    private static async Task HandleUpdateAsync(
        IDistributedCache cache,
        TrackedMatchService trackedMatchService,
        HoyolabCardRoleService cardRoleService,
        IMatchNotificationSender notificationSender,
        IMatchStatsOverviewImageCreator overviewImageCreator,
        ILogger logger,
        ButtonInteractionContext context,
        Guid sessionId,
        TcgTrackStatsTab targetTab,
        int? newDaysOverride,
        bool applyDaysOverride
    )
    {
        var session = await LoadSessionAsync(cache, sessionId);
        if (session == null)
        {
            await context.Interaction.SendResponseAsync(
                InteractionCallback.Message(new InteractionMessageProperties
                {
                    Content = "This stats report has expired. Please run `/tcg-track stats` again.",
                    Flags = MessageFlags.Ephemeral
                })
            );
            return;
        }

        if (session.InvokerUserId != context.User.Id)
        {
            await context.Interaction.SendResponseAsync(
                InteractionCallback.Message(new InteractionMessageProperties
                {
                    Content = "Only the user who ran this command can switch tabs or timeframes. Run `/tcg-track stats` to view your own stats.",
                    Flags = MessageFlags.Ephemeral
                })
            );
            return;
        }

        await context.Interaction.SendResponseAsync(InteractionCallback.DeferredModifyMessage);

        if (applyDaysOverride)
        {
            session = session with { Days = newDaysOverride };
            await SaveSessionAsync(cache, sessionId, session);
        }

        var view = await BuildViewForSessionAsync(
            sessionId,
            session,
            targetTab,
            trackedMatchService,
            cardRoleService,
            notificationSender,
            overviewImageCreator,
            logger
        );

        using var overviewStream = view.OverviewImageBytes != null
            ? new MemoryStream(view.OverviewImageBytes, writable: false)
            : null;

        await context.Interaction.ModifyResponseAsync(m =>
        {
            m.Embeds = [view.Embed];
            m.Components = view.Components;
            m.Attachments = overviewStream != null
                ? [new AttachmentProperties(TcgTrackSlashCommand.StatsOverviewFileName, overviewStream)]
                : [];
        });
    }

    internal static async Task<TcgTrackSlashCommand.InteractiveStatsViewResult> BuildViewForSessionAsync(
        Guid sessionId,
        TcgTrackStatsSessionState session,
        TcgTrackStatsTab activeTab,
        TrackedMatchService trackedMatchService,
        HoyolabCardRoleService cardRoleService,
        IMatchNotificationSender notificationSender,
        IMatchStatsOverviewImageCreator? overviewImageCreator,
        ILogger? logger = null
    )
    {
        var account = new HoyolabAccount
        {
            GameRoleId = session.GameUid,
            Region = session.Region
        };

        var summary = await trackedMatchService.GetStatsAsync(
            session.GameUid,
            session.MatchTypeFilter,
            session.Days,
            session.CharacterCardId,
            session.MinGames
        );

        var roleMetadata = await TcgTrackSlashCommand.TryGetRoleMetadataMapAsync(cardRoleService);
        var emojis = await notificationSender.GetApplicationEmojisMapAsync();

        return await TcgTrackSlashCommand.BuildInteractiveStatsViewAsync(
            account,
            summary,
            sessionId,
            activeTab,
            session.MatchTypeFilter,
            session.Days,
            session.CharacterCardId,
            roleMetadata,
            emojis,
            overviewImageCreator,
            logger
        );
    }
}
