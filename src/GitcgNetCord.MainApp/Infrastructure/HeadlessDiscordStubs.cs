using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.MainApp.Models;
using HoyolabHttpClient.Responses.GameRecordCard;
using NetCord.Rest;

namespace GitcgNetCord.MainApp.Infrastructure;

internal sealed class HeadlessHoyolabLinkNotifier(
    ILogger<HeadlessHoyolabLinkNotifier> logger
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
            "Headless mode: skipping Discord notification for linked account {AccountId} (UID: {GameRoleId}).",
            addedAccountId,
            gameRecord.GameRoleId
        );
        return Task.FromResult(false);
    }
}

internal sealed class HeadlessMatchNotificationSender(
    ILogger<HeadlessMatchNotificationSender> logger
) : IMatchNotificationSender
{
    public Task SendMessageAsync(
        ulong channelId,
        MessageProperties message,
        CancellationToken cancellationToken = default
    )
    {
        logger.LogInformation("Headless mode: skipping Discord match notification to channel {ChannelId}.", channelId);
        return Task.CompletedTask;
    }

    public Task<Dictionary<string, string>> GetApplicationEmojisMapAsync(
        CancellationToken cancellationToken = default
    )
        => Task.FromResult(new Dictionary<string, string>());
}
