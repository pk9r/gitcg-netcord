using GitcgNetCord.Core.Enums;
using GitcgNetCord.Core.Extensions;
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
        RestMessage targetMessage,
        IDeckImageScannerService scannerService,
        DeckImageAttachmentDownloader attachmentDownloader,
        HoyolabDecoder decoder,
        DeckImageCreatorCollection deckImageCreatorCollection,
        IOptions<DeckImageScannerOptions> rawOptions,
        ApplicationCommandContext context
    )
    {
        await context.Interaction.SendResponseAsync(
            callback: InteractionCallback.DeferredMessage(MessageFlags.Ephemeral)
        );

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

            await context.Interaction.ModifyResponseAsync(message => message
                .WithFlags(MessageFlags.Ephemeral | MessageFlags.IsComponentsV2)
                .AddComponents([
                    DeckImageAttachmentDownloader.BuildErrorContainer("No deck image found", reason)
                ])
            );
            return;
        }

        var toScan = selection.SupportedAttachments
            .Take(options.MaxAttachmentsPerMessage)
            .ToArray();

        var appEmojis = await context.Client.Rest.GetApplicationEmojisAsync(context.Client.Id);
        var emojis = appEmojis.ToSafeEmojiDictionary();

        var containers = new List<IMessageComponentProperties>();
        var attachments = new List<AttachmentProperties>();
        var streamsToDispose = new List<Stream>();
        var errors = new List<string>();

        try
        {
            for (var i = 0; i < toScan.Length; i++)
            {
                var attachment = toScan[i];
                var download = await attachmentDownloader.DownloadAsync(attachment, options);
                if (!download.Succeeded)
                {
                    errors.Add($"Image #{i + 1}: {download.ErrorMessage}");
                    continue;
                }

                var scanResult = await scannerService.ScanAsync(new DeckImageScanRequest(
                    ImageBytes: download.Bytes,
                    ContentType: download.ContentType,
                    FileName: download.FileName
                ));

                if (!scanResult.Succeeded || string.IsNullOrWhiteSpace(scanResult.SharingCode))
                {
                    errors.Add($"Image #{i + 1}: {scanResult.ErrorMessage ?? "Unsupported or invalid deck image."}");
                    continue;
                }

                var renderResult = await DeckSlashCommand.DecodeAndRenderDeckAsync(
                    decoder,
                    deckImageCreatorCollection,
                    scanResult.SharingCode,
                    SharingDecodeType.ImageGameBackground,
                    SharingCodeValidationRuleType.Playable,
                    "en-us",
                    emojis
                );

                if (!renderResult.Success || renderResult.ImageStream is null)
                {
                    await renderResult.DisposeAsync();
                    errors.Add($"Image #{i + 1}: {renderResult.ErrorMessage ?? "Failed to validate encoded deck."}");
                    continue;
                }

                streamsToDispose.Add(renderResult.ImageStream);
                var fileName = $"deck{i + 1}.png";
                var deckImageUrl = $"attachment://{fileName}";
                var labelPrefix = toScan.Length > 1 ? $"{i + 1}/{toScan.Length} - " : string.Empty;

                attachments.Add(new AttachmentProperties(fileName, renderResult.ImageStream));
                containers.Add(DeckImageAttachmentDownloader.BuildDeckContainer(
                    title: $"{labelPrefix}{renderResult.Title ?? "Scanned Deck"}",
                    deckImageUrl: deckImageUrl,
                    sharingCode: scanResult.SharingCode,
                    scanResult: scanResult
                ));
            }

            if (containers.Count == 0)
            {
                var errorSummary = errors.Count > 0
                    ? string.Join('\n', errors)
                    : "Could not recognize a valid exported deck image.";

                await context.Interaction.ModifyResponseAsync(message => message
                    .WithFlags(MessageFlags.Ephemeral | MessageFlags.IsComponentsV2)
                    .AddComponents([
                        DeckImageAttachmentDownloader.BuildErrorContainer("Unable to scan deck image", errorSummary)
                    ])
                );
                return;
            }

            await context.Interaction.ModifyResponseAsync(message =>
            {
                message.WithFlags(MessageFlags.Ephemeral | MessageFlags.IsComponentsV2);
                foreach (var attachmentProp in attachments)
                {
                    message.AddAttachments(attachmentProp);
                }

                if (errors.Count > 0)
                {
                    containers.Add(DeckImageAttachmentDownloader.BuildErrorContainer(
                        "Some attachments could not be scanned",
                        string.Join('\n', errors)
                    ));
                }

                message.AddComponents(containers);
            });
        }
        finally
        {
            foreach (var stream in streamsToDispose)
            {
                await stream.DisposeAsync();
            }
        }
    }
}
