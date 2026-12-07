using System.Text;
using GitcgNetCord.MainApp.Commands.Preconditions;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.MainApp.Infrastructure;
using GitcgSkia;
using HoyolabHttpClient;
using NetCord;
using NetCord.Rest;
using NetCord.Services.ApplicationCommands;
using SkiaSharp;

namespace GitcgNetCord.MainApp.Commands.Slash;

public static class UpdateEmojisSlashCommand
{
    internal const int MaxUploadConcurrency = 4;
    internal const int DiscordMessageMaxLength = 2000;

    internal sealed record EmojiUploadTarget(string EmojiName, string IconUrl);

    [RequireDevRole<ApplicationCommandContext>]
    public static async Task ExecuteAsync(
        HoyolabHttpClientService hoyolab,
        ImageCacheService imageCacheService,
        ApplicationEmojiCacheService emojiCacheService,
        ApplicationCommandContext context
    )
    {
        await context.Interaction.SendResponseAsync(
            callback: InteractionCallback.DeferredMessage()
        );

        var applicationId = context.Client.Id;

        var appEmojis = await context.Client.Rest
            .GetApplicationEmojisAsync(applicationId);
        var existingEmojiNames = appEmojis
            .Select(x => x.Name)
            .ToHashSet(StringComparer.Ordinal);

        var response = await hoyolab.GetCardRolesAsync();

        var targets = BuildPendingUploadTargets(response.Roles, existingEmojiNames);

        var createdMentions = await ExecuteWithBoundedConcurrencyAsync(
            targets,
            MaxUploadConcurrency,
            async (target, ct) =>
            {
                using var icon = await imageCacheService.LoadHttpImageAsync(target.IconUrl);
                using var encoded = icon.Encode(
                    format: SKEncodedImageFormat.Webp,
                    quality: 100
                );

                var image = new ImageProperties(
                    format: ImageFormat.Webp,
                    data: encoded.ToArray()
                );

                var emoji = await context.Client.Rest.CreateApplicationEmojiAsync(
                    applicationId,
                    new ApplicationEmojiProperties(name: target.EmojiName, image: image),
                    cancellationToken: ct
                );

                return emoji.ToString();
            }
        );

        await emojiCacheService.InvalidateAsync();

        var summary = FormatUpdateEmojisSummary(createdMentions);

        await context.Interaction.ModifyResponseAsync(message =>
        {
            message.Content = summary;
        });
    }

    internal static IReadOnlyList<EmojiUploadTarget> BuildPendingUploadTargets(
        IEnumerable<HoyolabHttpClient.Models.Role> roles,
        IReadOnlySet<string> existingEmojiNames
    )
    {
        var seen = new HashSet<string>(existingEmojiNames, StringComparer.Ordinal);
        var targets = new List<EmojiUploadTarget>();

        foreach (var role in roles)
        {
            var emojiName = role.Basic.ItemId.ToString();
            var url = role.Basic.IconSmall;
            if (string.IsNullOrWhiteSpace(url))
                continue;

            if (seen.Add(emojiName))
            {
                targets.Add(new EmojiUploadTarget(emojiName, HoyolabSharedUtils.NormalizeIconUrl(url)));
            }
        }

        foreach (var (emojiName, iconUrl) in HoyolabSharedUtils.GetUniqueSystemEmojiTargets())
        {
            if (seen.Add(emojiName))
            {
                targets.Add(new EmojiUploadTarget(emojiName, iconUrl));
            }
        }

        return targets;
    }

    internal static async Task<IReadOnlyList<TResult>> ExecuteWithBoundedConcurrencyAsync<TTarget, TResult>(
        IReadOnlyList<TTarget> targets,
        int maxConcurrency,
        Func<TTarget, CancellationToken, Task<TResult>> worker,
        CancellationToken cancellationToken = default
    )
    {
        if (targets.Count == 0)
            return [];

        var boundedConcurrency = Math.Max(1, maxConcurrency);
        using var semaphore = new SemaphoreSlim(boundedConcurrency, boundedConcurrency);

        var tasks = targets.Select(async target =>
        {
            await semaphore.WaitAsync(cancellationToken);
            try
            {
                return await worker(target, cancellationToken);
            }
            finally
            {
                semaphore.Release();
            }
        });

        return await Task.WhenAll(tasks);
    }

    internal static string FormatUpdateEmojisSummary(
        IReadOnlyList<string> createdEmojiMentions,
        int maxLength = DiscordMessageMaxLength
    )
    {
        if (createdEmojiMentions.Count == 0)
        {
            const string upToDate = "Emojis are already up to date (0 new emojis created).";
            return upToDate.Length <= maxLength ? upToDate : upToDate[..maxLength];
        }

        var header = $"Emojis updated! Created {createdEmojiMentions.Count} new emoji(s):";
        if (header.Length >= maxLength)
            return header[..maxLength];

        var sb = new StringBuilder(header);
        var appendedCount = 0;

        for (var i = 0; i < createdEmojiMentions.Count; i++)
        {
            var mention = createdEmojiMentions[i];
            var separator = appendedCount == 0 ? "\n" : " ";
            var remainingAfterThis = createdEmojiMentions.Count - (i + 1);
            var suffix = remainingAfterThis > 0 ? $"\n... and {remainingAfterThis} more." : string.Empty;

            if (sb.Length + separator.Length + mention.Length + suffix.Length > maxLength)
            {
                var remaining = createdEmojiMentions.Count - appendedCount;
                var truncationNotice = appendedCount == 0
                    ? $"\n({remaining} emoji(s) created; list omitted due to Discord message length limit.)"
                    : $"\n... and {remaining} more.";

                if (sb.Length + truncationNotice.Length <= maxLength)
                {
                    sb.Append(truncationNotice);
                }
                break;
            }

            sb.Append(separator);
            sb.Append(mention);
            appendedCount++;
        }

        return sb.ToString();
    }
}
