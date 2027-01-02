using GitcgNetCord.Core.Enums;
using GitcgNetCord.Core.Extensions;
using GitcgNetCord.Core.Localization;
using GitcgNetCord.MainApp.Commands.Slash;
using GitcgNetCord.MainApp.Enums;
using GitcgNetCord.MainApp.Infrastructure.DeckScanning;
using GitcgNetCord.MainApp.Infrastructure.HoyolabServices;
using GitcgNetCord.MainApp.Models;
using GitcgSharp.Shared.DeckScanning;
using Microsoft.Extensions.Options;
using NetCord;
using NetCord.Rest;
using NetCord.Services.ApplicationCommands;

namespace GitcgNetCord.MainApp.Commands.ContextMenus;

public static class ScanDeckImageMessageCommand
{
    public const string CommandName = "Scan Deck Image";

    public static async Task ExecuteAsync(
        IDeckImageScannerService scannerService,
        DeckImageAttachmentDownloader attachmentDownloader,
        HoyolabDecoder decoder,
        DeckImageCreatorCollection deckImageCreatorCollection,
        IOptions<DeckImageScannerOptions> rawOptions,
        IBotLocaleResolver localeResolver,
        ApplicationCommandContext context,
        RestMessage targetMessage
    )
    {
        await context.Interaction.SendResponseAsync(
            callback: InteractionCallback.DeferredMessage(MessageFlags.Ephemeral)
        );

        var resolvedLocale = await localeResolver.ResolveInteractionAsync(
            context.User.Id,
            context.Interaction.GuildId,
            context.Interaction.UserLocale
        );
        var cardLang = BotLocale.ToHoyolabLanguage(resolvedLocale);

        var options = rawOptions.Value;

        // Prefer the target message's own attachments; fall back to forwarded MessageSnapshots if empty.
        IEnumerable<Attachment> candidateAttachments = targetMessage.Attachments.Count > 0
            ? targetMessage.Attachments
            : targetMessage.MessageSnapshots.SelectMany(s => s.Message.Attachments);

        var selection = DeckImageAttachmentDownloader.SelectImageAttachments(candidateAttachments, options);
        if (selection.TotalImageLikeCount == 0 || selection.SupportedAttachments.Count == 0)
        {
            var reason = selection.HasOversizedOrUnsupportedImage
                ? $"No supported deck image attachment (PNG, JPEG, or WebP, max {options.MaxFileSizeBytes / (1024 * 1024)} MB) was found on this message."
                : "No supported deck image attachment was found on this message.";

            await SendEphemeralErrorAsync(context, "No deck image found", reason);
            return;
        }

        var toScan = selection.SupportedAttachments
            .Take(options.MaxAttachmentsPerMessage)
            .ToArray();

        var appEmojis = await context.Client.Rest.GetApplicationEmojisAsync(context.Client.Id);
        var emojis = appEmojis.ToSafeEmojiDictionary();

        var batch = await ScanAttachmentsAsync(
            toScan,
            scannerService,
            attachmentDownloader,
            decoder,
            deckImageCreatorCollection,
            options,
            emojis,
            cardLang
        );

        try
        {
            if (batch.Containers.Count == 0)
            {
                var errorSummary = batch.Errors.Count > 0
                    ? string.Join('\n', batch.Errors)
                    : "Could not recognize a valid exported deck image.";

                await SendEphemeralErrorAsync(context, "Unable to scan deck image", errorSummary);
                return;
            }

            await context.Interaction.ModifyResponseAsync(message =>
            {
                message.WithFlags(MessageFlags.Ephemeral | MessageFlags.IsComponentsV2);
                foreach (var attachmentProp in batch.Attachments)
                {
                    message.AddAttachments(attachmentProp);
                }

                if (batch.Errors.Count > 0)
                {
                    batch.Containers.Add(DeckImageAttachmentDownloader.BuildErrorContainer(
                        "Some attachments could not be scanned",
                        string.Join('\n', batch.Errors)
                    ));
                }

                message.AddComponents(batch.Containers);
            });
        }
        finally
        {
            await batch.DisposeAsync();
        }
    }

    private static async Task<ScanBatchResult> ScanAttachmentsAsync(
        Attachment[] toScan,
        IDeckImageScannerService scannerService,
        DeckImageAttachmentDownloader attachmentDownloader,
        HoyolabDecoder decoder,
        DeckImageCreatorCollection deckImageCreatorCollection,
        DeckImageScannerOptions options,
        IReadOnlyDictionary<string, ApplicationEmoji> emojis,
        string cardLang = "en-us"
    )
    {
        var batch = new ScanBatchResult();

        for (var i = 0; i < toScan.Length; i++)
        {
            var download = await attachmentDownloader.DownloadAsync(toScan[i], options);
            if (!download.Succeeded)
            {
                batch.Errors.Add($"Image #{i + 1}: {download.ErrorMessage}");
                continue;
            }

            var scanResult = await scannerService.ScanAsync(new DeckImageScanRequest(
                ImageBytes: download.Bytes,
                ContentType: download.ContentType,
                FileName: download.FileName,
                Lang: cardLang
            ));

            if (!scanResult.Succeeded || string.IsNullOrWhiteSpace(scanResult.SharingCode))
            {
                batch.Errors.Add($"Image #{i + 1}: {scanResult.ErrorMessage ?? "Unsupported or invalid deck image."}");
                continue;
            }

            var renderResult = await DeckSlashCommand.DecodeAndRenderDeckAsync(
                decoder,
                deckImageCreatorCollection,
                scanResult.SharingCode,
                SharingDecodeType.ImageGameBackground,
                SharingCodeValidationRuleType.Playable,
                cardLang,
                emojis
            );

            if (!renderResult.Success || renderResult.ImageStream is null)
            {
                await renderResult.DisposeAsync();
                batch.Errors.Add($"Image #{i + 1}: {renderResult.ErrorMessage ?? "Failed to validate encoded deck."}");
                continue;
            }

            batch.Streams.Add(renderResult.ImageStream);
            var fileName = $"deck{i + 1}.png";
            var labelPrefix = toScan.Length > 1 ? $"{i + 1}/{toScan.Length} - " : string.Empty;

            batch.Attachments.Add(new AttachmentProperties(fileName, renderResult.ImageStream));
            batch.Containers.Add(DeckImageAttachmentDownloader.BuildDeckContainer(
                title: $"{labelPrefix}{renderResult.Title ?? "Scanned Deck"}",
                deckImageUrl: $"attachment://{fileName}",
                sharingCode: scanResult.SharingCode,
                scanResult: scanResult
            ));
        }

        return batch;
    }

    private static Task SendEphemeralErrorAsync(
        ApplicationCommandContext context,
        string title,
        string description
    ) => context.Interaction.ModifyResponseAsync(message => message
        .WithFlags(MessageFlags.Ephemeral | MessageFlags.IsComponentsV2)
        .AddComponents([DeckImageAttachmentDownloader.BuildErrorContainer(title, description)])
    );

    private sealed class ScanBatchResult : IAsyncDisposable
    {
        public List<IMessageComponentProperties> Containers { get; } = [];
        public List<AttachmentProperties> Attachments { get; } = [];
        public List<Stream> Streams { get; } = [];
        public List<string> Errors { get; } = [];

        public async ValueTask DisposeAsync()
        {
            foreach (var stream in Streams)
            {
                await stream.DisposeAsync();
            }
        }
    }
}
