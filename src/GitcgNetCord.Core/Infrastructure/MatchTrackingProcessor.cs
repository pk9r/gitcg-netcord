using GitcgNetCord.Core.Configuration;
using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.Core.Infrastructure.HoyolabServices;
using HoyolabHttpClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GitcgNetCord.Core.Infrastructure;

public record MatchTrackingCycleResult(
    int ProcessedAccounts,
    int NewMatchesDetected,
    int NotificationsDelivered,
    int FailedAccounts
);

public class MatchTrackingProcessor(
    AppDbContext dbContext,
    HoyolabGcgMatchListService matchListService,
    HoyolabCardRoleService cardRoleService,
    MatchWindowDetector windowDetector,
    MatchTypeWhitelistFilter whitelistFilter,
    TrackedMatchService trackedMatchService,
    IMatchNotificationDispatcher notificationDispatcher,
    IOptions<MatchTrackingOptions> options,
    ILogger<MatchTrackingProcessor> logger
)
{
    public async Task<IReadOnlyList<string>> SeedBaselineAndEnableAsync(
        HoyolabAccount account,
        CancellationToken cancellationToken = default
    )
    {
        var authorize = new HoyolabAuthorize(
            HoyolabUserId: account.HoyolabUserId,
            Token: account.Token
        );

        var data = await matchListService.GetGcgMatchListAsync(
            server: account.Region,
            uid: account.GameRoleId,
            authorize: authorize,
            cancellationToken: cancellationToken
        );

        var baseline = windowDetector.BuildBaselineWindow(data.RecentMatches).ToList();
        account.RecentMatchWindow = baseline;
        account.IsMatchTrackingEnabled = true;
        await dbContext.SaveChangesAsync(cancellationToken);
        return baseline;
    }

    public async Task<MatchTrackingCycleResult> ProcessPendingAccountsAsync(
        CancellationToken cancellationToken = default
    )
    {
        var accounts = await dbContext.HoyolabAccounts
            .Where(x => x.IsMatchTrackingEnabled && x.Token != string.Empty)
            .OrderBy(x => x.Id)
            .ToListAsync(cancellationToken);

        if (accounts.Count == 0)
        {
            return new MatchTrackingCycleResult(0, 0, 0, 0);
        }

        var (iconMap, roleMetadata) = await BuildCardRoleMapsAsync(cardRoleService, logger);
        var throttleDelay = TimeSpan.FromMilliseconds(Math.Max(0, options.Value.AccountThrottleMs));

        var processed = 0;
        var newMatches = 0;
        var delivered = 0;
        var failed = 0;

        for (var i = 0; i < accounts.Count; i++)
        {
            if (cancellationToken.IsCancellationRequested)
                break;

            var account = accounts[i];
            try
            {
                var authorize = new HoyolabAuthorize(
                    HoyolabUserId: account.HoyolabUserId,
                    Token: account.Token
                );

                var data = await matchListService.GetGcgMatchListAsync(
                    server: account.Region,
                    uid: account.GameRoleId,
                    authorize: authorize,
                    cancellationToken: cancellationToken
                );

                var detection = windowDetector.DetectNewMatches(
                    account.RecentMatchWindow,
                    data.RecentMatches
                );

                account.RecentMatchWindow = detection.UpdatedWindowOldestFirst.ToList();
                await dbContext.SaveChangesAsync(cancellationToken);

                var currentOldestFirst = data.RecentMatches.Reverse().ToList();
                var occurrenceByPosition = new int[currentOldestFirst.Count];
                var signatureCounts = new Dictionary<string, int>(StringComparer.Ordinal);
                for (var idx = 0; idx < currentOldestFirst.Count; idx++)
                {
                    var sig = windowDetector.ComputeSignature(currentOldestFirst[idx]);
                    signatureCounts.TryGetValue(sig, out var count);
                    signatureCounts[sig] = count + 1;
                    occurrenceByPosition[idx] = count + 1;
                }

                var overlap = currentOldestFirst.Count - detection.NewMatchesOldestFirst.Count;
                for (var idx = 0; idx < detection.NewMatchesOldestFirst.Count; idx++)
                {
                    if (cancellationToken.IsCancellationRequested)
                        break;

                    var replay = detection.NewMatchesOldestFirst[idx];
                    var occurrenceIndex = occurrenceByPosition[overlap + idx];
                    var isWhitelisted = whitelistFilter.IsWhitelisted(replay.MatchType);
                    var tracked = await trackedMatchService.RecordMatchAsync(
                        account,
                        replay,
                        isWhitelisted,
                        iconMap,
                        cancellationToken,
                        occurrenceIndex
                    );
                    newMatches++;
                    delivered += await notificationDispatcher.DispatchMatchDetectedAsync(
                        account,
                        tracked,
                        emojis: null,
                        roleMetadata: roleMetadata,
                        cancellationToken: cancellationToken
                    );
                }

                processed++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                failed++;
                logger.LogWarning(
                    ex,
                    "Failed to poll TCG matches for account {AccountId} (UID: {UID}).",
                    account.Id,
                    account.GameRoleId
                );
            }

            if (i < accounts.Count - 1 && throttleDelay > TimeSpan.Zero)
            {
                await Task.Delay(throttleDelay, cancellationToken);
            }
        }

        return new MatchTrackingCycleResult(processed, newMatches, delivered, failed);
    }

    public static async Task<(Dictionary<string, int> IconToCardId, Dictionary<int, MatchCardRoleMetadata> RoleMetadata)> BuildCardRoleMapsAsync(
        HoyolabCardRoleService cardRoleService,
        ILogger logger
    )
    {
        try
        {
            var cardRoles = await cardRoleService.GetCardRolesAsync();
            var iconToCardId = cardRoles.Roles
                .Where(x => !string.IsNullOrWhiteSpace(x.Basic.IconSmall))
                .GroupBy(x => x.Basic.IconSmall)
                .ToDictionary(g => g.Key, g => g.First().Basic.ItemId);

            var roleMetadata = cardRoles.Roles
                .Where(x => x.Basic.ItemId > 0)
                .GroupBy(x => x.Basic.ItemId)
                .ToDictionary(
                    g => g.Key,
                    g =>
                    {
                        var first = g.First().Basic;
                        var icon = !string.IsNullOrWhiteSpace(first.IconSmall) ? first.IconSmall : first.Icon;
                        return new MatchCardRoleMetadata(first.Name, icon);
                    }
                );

            return (iconToCardId, roleMetadata);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to resolve card role icons for match tracking; falling back to empty icon map.");
            return ([], []);
        }
    }
}
