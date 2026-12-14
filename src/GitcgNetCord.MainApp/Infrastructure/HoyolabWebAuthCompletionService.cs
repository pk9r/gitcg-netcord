using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.MainApp.Commands.Interactions;
using HoyolabHttpClient;
using HoyolabHttpClient.Responses.GameRecordCard;
using Microsoft.EntityFrameworkCore;
using NetCord.Rest;
using Npgsql;

namespace GitcgNetCord.MainApp.Infrastructure;

public interface IHoyolabLinkNotifier
{
    Task<bool> NotifyAccountLinkedAsync(
        HoyolabWebAuthSession session,
        GameRecord gameRecord,
        Guid addedAccountId,
        CancellationToken cancellationToken = default
    );
}

public sealed class NoOpHoyolabLinkNotifier(
    ILogger<NoOpHoyolabLinkNotifier> logger
) : IHoyolabLinkNotifier
{
    public Task<bool> NotifyAccountLinkedAsync(
        HoyolabWebAuthSession session,
        GameRecord gameRecord,
        Guid addedAccountId,
        CancellationToken cancellationToken = default
    )
    {
        logger.LogInformation(
            "Headless Development mode active; skipping Discord link notification for user {DiscordUserId} (UID {GameRoleId}).",
            session.DiscordUserId,
            gameRecord.GameRoleId
        );
        return Task.FromResult(false);
    }
}

public sealed class DiscordHoyolabLinkNotifier(
    RestClient restClient,
    ILogger<DiscordHoyolabLinkNotifier> logger
) : IHoyolabLinkNotifier
{
    public async Task<bool> NotifyAccountLinkedAsync(
        HoyolabWebAuthSession session,
        GameRecord gameRecord,
        Guid addedAccountId,
        CancellationToken cancellationToken = default
    )
    {
        var (embed, components) = HoyolabAccountResponseHelper.CreateAccountAddedResponse(
            gameRecord: gameRecord,
            addedAccountId: addedAccountId
        );

        try
        {
            await restClient.ModifyInteractionResponseAsync(
                session.ApplicationId,
                session.InteractionToken,
                message =>
                {
                    message.Content = null;
                    message.AddEmbeds(embed);
                    message.AddComponents(components);
                },
                cancellationToken: cancellationToken
            );
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogInformation(
                ex,
                "Could not modify originating Discord interaction for user {DiscordUserId}; falling back to DM.",
                session.DiscordUserId
            );
        }

        try
        {
            var dmChannel = await restClient.GetDMChannelAsync(
                session.DiscordUserId,
                cancellationToken: cancellationToken
            );
            await dmChannel.SendMessageAsync(
                new MessageProperties
                {
                    Embeds = [embed],
                    Components = [components]
                },
                cancellationToken: cancellationToken
            );
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(
                ex,
                "Failed to deliver HoYoLAB link confirmation DM to user {DiscordUserId}.",
                session.DiscordUserId
            );
            return false;
        }
    }
}

public enum WebAuthCompletionOutcome
{
    Linked,
    CharacterSelectionRequired,
    NoGenshinCharacters,
    SessionInvalidOrExpired,
    AlreadyLinkedConflict,
    Failed
}

public sealed record WebAuthSelectableCharacter(
    string GameRoleId,
    string Nickname,
    int Level,
    string Region,
    string RegionName,
    bool IsAlreadyLinked
);

public sealed record WebAuthCompletionResult(
    WebAuthCompletionOutcome Outcome,
    string Message,
    GameRecord? LinkedCharacter = null,
    bool DiscordNotified = false,
    IReadOnlyList<WebAuthSelectableCharacter>? SelectableCharacters = null
);

public sealed class HoyolabWebAuthCompletionService(
    HoyolabHttpClientService hoyolab,
    HoyolabAccountService hoyolabAccountService,
    HoyolabWebAuthSessionStore sessionStore,
    IHoyolabLinkNotifier notifier,
    ILogger<HoyolabWebAuthCompletionService> logger
)
{
    public async Task<WebAuthCompletionResult> CompleteAfterLoginAsync(
        HoyolabWebAuthSession session,
        HoyolabAuthorize authorize,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(authorize);

        IReadOnlyList<GameRecord> genshinRecords;
        try
        {
            var card = await hoyolab.GetGameRecordCardAsync(authorize, cancellationToken);
            genshinRecords = card.List
                .Where(x => x.GameId == 2)
                .DistinctBy(x => x.GameRoleId)
                .ToList();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Failed to fetch game record card during HoYoLAB web auth for user {DiscordUserId}.", session.DiscordUserId);
            return new WebAuthCompletionResult(
                WebAuthCompletionOutcome.Failed,
                "Login succeeded, but fetching Genshin Impact game records from HoYoLAB failed. Please try again."
            );
        }

        if (genshinRecords.Count == 0)
        {
            return new WebAuthCompletionResult(
                WebAuthCompletionOutcome.NoGenshinCharacters,
                "No Genshin Impact characters were found on this HoYoLAB account. Please create a character and link it to HoYoLAB first."
            );
        }

        if (genshinRecords.Count == 1)
        {
            return await PersistAndNotifyAsync(session, authorize, genshinRecords[0], cancellationToken);
        }

        var existingAccounts = await hoyolabAccountService.GetHoyolabAccountsAsync(session.DiscordUserId);
        var existingUids = existingAccounts.Select(x => x.GameRoleId).ToHashSet(StringComparer.Ordinal);

        var updatedSession = await sessionStore.SetPendingCharacterSelectionAsync(
            session.SessionId,
            authorize,
            genshinRecords,
            cancellationToken
        );

        if (updatedSession is null)
        {
            return new WebAuthCompletionResult(
                WebAuthCompletionOutcome.SessionInvalidOrExpired,
                "This login session has expired. Please start again from Discord."
            );
        }

        var selectable = genshinRecords
            .Select(x => new WebAuthSelectableCharacter(
                GameRoleId: x.GameRoleId,
                Nickname: x.Nickname,
                Level: x.Level,
                Region: x.Region,
                RegionName: x.RegionName,
                IsAlreadyLinked: existingUids.Contains(x.GameRoleId)
            ))
            .ToList();

        return new WebAuthCompletionResult(
            WebAuthCompletionOutcome.CharacterSelectionRequired,
            "Select the Genshin Impact character you want to link.",
            SelectableCharacters: selectable
        );
    }

    public async Task<WebAuthCompletionResult> CompleteCharacterSelectionAsync(
        string sessionId,
        string gameRoleId,
        CancellationToken cancellationToken = default
    )
    {
        var session = await sessionStore.GetSessionAsync(sessionId, cancellationToken);
        if (session is null
            || session.State != HoyolabWebAuthSessionState.PendingCharacterSelection
            || string.IsNullOrWhiteSpace(session.HoyolabUserId)
            || string.IsNullOrWhiteSpace(session.Token)
            || session.GameRecords is null)
        {
            return new WebAuthCompletionResult(
                WebAuthCompletionOutcome.SessionInvalidOrExpired,
                "This login session has expired or is no longer awaiting character selection. Please start again from Discord."
            );
        }

        var record = session.GameRecords.FirstOrDefault(x => x.GameRoleId == gameRoleId.Trim());
        if (record is null)
        {
            return new WebAuthCompletionResult(
                WebAuthCompletionOutcome.Failed,
                "The selected Genshin Impact character was not found in this session."
            );
        }

        var authorize = new HoyolabAuthorize(session.HoyolabUserId, session.Token);
        return await PersistAndNotifyAsync(session, authorize, record, cancellationToken);
    }

    private async Task<WebAuthCompletionResult> PersistAndNotifyAsync(
        HoyolabWebAuthSession session,
        HoyolabAuthorize authorize,
        GameRecord record,
        CancellationToken cancellationToken
    )
    {
        HoyolabAccount addedAccount;
        try
        {
            addedAccount = await hoyolabAccountService.AddHoyolabAccountAsync(
                discordUserId: session.DiscordUserId,
                hoyolabUserId: authorize.HoyolabUserId,
                token: authorize.Token,
                gameRoleId: record.GameRoleId,
                region: record.Region
            );
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505" })
        {
            await sessionStore.ConsumeSessionAsync(session.SessionId, cancellationToken);
            return new WebAuthCompletionResult(
                WebAuthCompletionOutcome.AlreadyLinkedConflict,
                "This HoYoLAB account is already linked."
            );
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Failed to persist HoYoLAB account during web auth for user {DiscordUserId}.", session.DiscordUserId);
            return new WebAuthCompletionResult(
                WebAuthCompletionOutcome.Failed,
                "Failed to save your HoYoLAB account. Please try again."
            );
        }

        await sessionStore.ConsumeSessionAsync(session.SessionId, cancellationToken);

        var discordNotified = await notifier.NotifyAccountLinkedAsync(
            session,
            record,
            addedAccount.Id,
            cancellationToken
        );

        return new WebAuthCompletionResult(
            WebAuthCompletionOutcome.Linked,
            discordNotified
                ? "Your HoYoLAB account has been linked! Return to Discord to configure Daily Snapshot."
                : "Your HoYoLAB account has been linked! Return to Discord and run /hoyolab list to manage your account.",
            LinkedCharacter: record,
            DiscordNotified: discordNotified
        );
    }
}
