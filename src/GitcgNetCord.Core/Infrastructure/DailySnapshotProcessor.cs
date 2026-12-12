using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.Core.Models;
using HoyolabHttpClient;
using HoyolabHttpClient.Responses.GcgCardList;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SharedUtils;

namespace GitcgNetCord.Core.Infrastructure;

public class DailySnapshotProcessor(
    AppDbContext dbContext,
    CardSnapshotService cardSnapshotService,
    HoyolabHttpClientService hoyolab,
    DailyReportDeliveryService deliveryService,
    ILogger<DailySnapshotProcessor> logger,
    TimeProvider? timeProvider = null
)
{
    private static readonly TimeSpan AccountThrottleDelay = TimeSpan.FromMilliseconds(1500);

    private sealed record DueAccountEntry(
        HoyolabAccount Account,
        DateTime LocalGameDate,
        DateOnly LocalGameDateOnly,
        string SnapshotName
    );

    public async Task<DailyReportTriggerResponse> ProcessSnapshotsAsync(
        DailyReportTriggerRequest request,
        CancellationToken cancellationToken = default
    )
    {
        var accounts = await LoadCandidateAccountsAsync(request, cancellationToken);
        if (accounts.Count == 0)
        {
            var notFoundMsg = !string.IsNullOrWhiteSpace(request.Uid)
                ? $"No Hoyolab account found with UID '{request.Uid}'."
                : "No accounts with daily snapshots enabled found.";

            return new DailyReportTriggerResponse(
                Success: string.IsNullOrWhiteSpace(request.Uid),
                Message: notFoundMsg,
                ProcessedCount: 0,
                Accounts: []
            );
        }

        var results = new List<AccountReportResult>();
        var nowUtc = (timeProvider ?? TimeProvider.System).GetUtcNow();
        var accountGroups = accounts
            .GroupBy(x => x.GameRoleId, StringComparer.Ordinal)
            .ToList();

        for (var i = 0; i < accountGroups.Count; i++)
        {
            if (cancellationToken.IsCancellationRequested) break;

            var processed = await ProcessAccountGroupAsync(
                accountGroups[i].Key,
                accountGroups[i].ToList(),
                nowUtc,
                request.ForceUpdate,
                results,
                cancellationToken
            );

            if (processed && i < accountGroups.Count - 1)
            {
                await Task.Delay(AccountThrottleDelay, cancellationToken);
            }
        }

        var successCount = results.Count(x => x.Error == null);
        return new DailyReportTriggerResponse(
            Success: true,
            Message: $"Processed {results.Count} account(s) ({successCount} succeeded).",
            ProcessedCount: results.Count,
            Accounts: results
        );
    }

    private async Task<List<HoyolabAccount>> LoadCandidateAccountsAsync(
        DailyReportTriggerRequest request,
        CancellationToken cancellationToken
    )
    {
        IQueryable<HoyolabAccount> query = dbContext.HoyolabAccounts
            .Where(x => x.Token != string.Empty);

        if (!string.IsNullOrWhiteSpace(request.Uid))
        {
            var targetUid = request.Uid.Trim();
            query = query.Where(x => x.GameRoleId == targetUid);
        }
        else
        {
            query = query.Where(x => x.IsDailySnapshotEnabled);
        }

        return (await query
                .OrderBy(x => x.Id)
                .ToListAsync(cancellationToken))
            .Where(x => !string.IsNullOrWhiteSpace(x.Token))
            .ToList();
    }

    private async Task<bool> ProcessAccountGroupAsync(
        string gameUid,
        IReadOnlyList<HoyolabAccount> groupAccounts,
        DateTimeOffset nowUtc,
        bool forceUpdate,
        List<AccountReportResult> results,
        CancellationToken cancellationToken
    )
    {
        var dueEntries = CollectDueEntries(groupAccounts, nowUtc, forceUpdate);
        if (dueEntries.Count == 0)
        {
            return false;
        }

        var (data, succeededRegion, fetchError) = await FetchCardListWithFallbackAsync(
            gameUid,
            dueEntries,
            groupAccounts,
            cancellationToken
        );

        if (data == null)
        {
            AddFetchFailureResults(results, dueEntries, fetchError);
            return true;
        }

        var snapshot = await ResolveOrSaveDailySnapshotAsync(
            gameUid,
            succeededRegion,
            dueEntries[0].SnapshotName,
            data,
            nowUtc,
            forceUpdate,
            cancellationToken
        );

        await DeliverGroupReportsAsync(
            dueEntries,
            data,
            snapshot,
            results,
            cancellationToken
        );

        return true;
    }

    private List<DueAccountEntry> CollectDueEntries(
        IReadOnlyList<HoyolabAccount> groupAccounts,
        DateTimeOffset nowUtc,
        bool forceUpdate
    )
    {
        var dueEntries = new List<DueAccountEntry>();

        foreach (var account in groupAccounts)
        {
            var offset = ServerTimeUtils.GetServerUtcOffset(account.Region);
            var localServerTime = nowUtc.ToOffset(offset);
            var localGameDate = (localServerTime - TimeSpan.FromHours(4)).Date;
            var localGameDateOnly = DateOnly.FromDateTime(localGameDate);
            var snapshotName = $"daily-{localGameDate:yyyyMMdd}";

            if (!forceUpdate && account.LastDailyCheckDate == localGameDateOnly)
            {
                logger.LogInformation(
                    "Skipping daily snapshot for account {AccountId} (UID: {UID}): {SnapshotName} already checked.",
                    account.Id,
                    account.GameRoleId,
                    snapshotName
                );
                continue;
            }

            dueEntries.Add(new DueAccountEntry(account, localGameDate, localGameDateOnly, snapshotName));
        }

        return dueEntries;
    }

    private static void AddFetchFailureResults(
        List<AccountReportResult> results,
        IReadOnlyList<DueAccountEntry> dueEntries,
        string? fetchError
    )
    {
        foreach (var entry in dueEntries)
        {
            results.Add(new AccountReportResult(
                AccountId: entry.Account.Id,
                GameRoleId: entry.Account.GameRoleId,
                Region: entry.Account.Region,
                SnapshotName: entry.SnapshotName,
                TotalGames: 0,
                TotalWins: 0,
                DeliveredThreadsCount: 0,
                Error: fetchError ?? "Failed to retrieve HoYoLAB card list."
            ));
        }
    }

    private async Task<CardSnapshot> ResolveOrSaveDailySnapshotAsync(
        string gameUid,
        string succeededRegion,
        string snapshotName,
        Data data,
        DateTimeOffset nowUtc,
        bool forceUpdate,
        CancellationToken cancellationToken
    )
    {
        var cardData = data.CardList.ToDictionary(
            x => x.Id,
            x => new CardStatSummary(x.UseCount, x.Proficiency)
        );

        var characters = data.CardList
            .Where(x => x.CardType == "CardTypeCharacter")
            .ToList();

        var totalGames = characters.Sum(x => x.UseCount) / 3;
        var totalWins = characters.Sum(x => x.Proficiency) / 3;

        var existing = await cardSnapshotService.GetSystemSnapshotByNameAsync(
            gameUid,
            snapshotName,
            cancellationToken
        );

        if (existing != null && !forceUpdate)
        {
            logger.LogInformation(
                "Reusing existing daily snapshot {SnapshotName} for UID {UID}.",
                snapshotName,
                gameUid
            );
            return existing;
        }

        var latestSystemSnapshot = await cardSnapshotService.GetLatestSystemSnapshotAsync(gameUid, cancellationToken);
        var shouldPersistSnapshot = existing != null
            || latestSystemSnapshot == null
            || totalGames != latestSystemSnapshot.TotalGames;

        if (shouldPersistSnapshot)
        {
            var saved = await cardSnapshotService.SaveSnapshotAsync(
                gameUid: gameUid,
                region: succeededRegion,
                discordUserId: null,
                name: snapshotName,
                type: SnapshotType.Daily,
                totalGames: totalGames,
                totalWins: totalWins,
                cardData: cardData,
                cancellationToken: cancellationToken,
                createdAt: nowUtc
            );

            logger.LogInformation(
                "Processed daily snapshot {SnapshotName} for UID {UID}.",
                snapshotName,
                gameUid
            );
            return saved;
        }

        logger.LogInformation(
            "Skipped persisting unchanged daily snapshot {SnapshotName} for UID {UID}: total games unchanged ({TotalGames}).",
            snapshotName,
            gameUid,
            totalGames
        );

        return new CardSnapshot
        {
            Id = Guid.Empty,
            GameUid = gameUid,
            Region = succeededRegion,
            DiscordUserId = null,
            Name = snapshotName,
            SnapshotType = SnapshotType.Daily,
            CreatedAt = nowUtc,
            TotalGames = totalGames,
            TotalWins = totalWins,
            CardData = cardData
        };
    }

    private async Task DeliverGroupReportsAsync(
        IReadOnlyList<DueAccountEntry> dueEntries,
        Data data,
        CardSnapshot snapshot,
        List<AccountReportResult> results,
        CancellationToken cancellationToken
    )
    {
        foreach (var entry in dueEntries)
        {
            if (cancellationToken.IsCancellationRequested) break;

            try
            {
                entry.Account.LastDailyCheckDate = entry.LocalGameDateOnly;
                await dbContext.SaveChangesAsync(cancellationToken);

                var deliveredCount = await deliveryService.DeliverReportsAsync(
                    account: entry.Account,
                    allCardsMetadata: data.CardList,
                    currentSnapshot: snapshot,
                    localGameDate: entry.LocalGameDate,
                    cancellationToken: cancellationToken
                );

                results.Add(new AccountReportResult(
                    AccountId: entry.Account.Id,
                    GameRoleId: entry.Account.GameRoleId,
                    Region: entry.Account.Region,
                    SnapshotName: entry.SnapshotName,
                    TotalGames: snapshot.TotalGames,
                    TotalWins: snapshot.TotalWins,
                    DeliveredThreadsCount: deliveredCount
                ));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(
                    ex,
                    "Failed to deliver daily report for account {AccountId} (UID: {UID}).",
                    entry.Account.Id,
                    entry.Account.GameRoleId
                );

                results.Add(new AccountReportResult(
                    AccountId: entry.Account.Id,
                    GameRoleId: entry.Account.GameRoleId,
                    Region: entry.Account.Region,
                    SnapshotName: entry.SnapshotName,
                    TotalGames: snapshot.TotalGames,
                    TotalWins: snapshot.TotalWins,
                    DeliveredThreadsCount: 0,
                    Error: ex.Message
                ));
            }
        }
    }

    private async Task<(Data? Data, string Region, string? LastError)> FetchCardListWithFallbackAsync(
        string gameUid,
        IReadOnlyList<DueAccountEntry> dueEntries,
        IReadOnlyList<HoyolabAccount> groupAccounts,
        CancellationToken cancellationToken
    )
    {
        var candidateAccounts = dueEntries
            .Select(x => x.Account)
            .Concat(groupAccounts)
            .DistinctBy(x => x.Id)
            .ToList();

        string? lastError = null;
        foreach (var account in candidateAccounts)
        {
            if (cancellationToken.IsCancellationRequested) break;

            try
            {
                var authorize = new HoyolabAuthorize(
                    HoyolabUserId: account.HoyolabUserId,
                    Token: account.Token
                );

                var data = await hoyolab.GetGcgCardListAsync(
                    server: account.Region,
                    roleId: account.GameRoleId,
                    authorize: authorize
                );

                return (data, account.Region, null);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                lastError = ex.Message;
                logger.LogWarning(
                    ex,
                    "Failed to fetch daily snapshot data using account {AccountId} (UID: {UID}).",
                    account.Id,
                    gameUid
                );
            }
        }

        return (null, dueEntries[0].Account.Region, lastError);
    }

    public static TimeSpan GetServerUtcOffset(string region) =>
        ServerTimeUtils.GetServerUtcOffset(region);
}
