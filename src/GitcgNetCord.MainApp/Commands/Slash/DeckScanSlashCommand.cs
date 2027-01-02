using GitcgNetCord.Core.Enums;
using GitcgNetCord.Core.Extensions;
using GitcgNetCord.Core.Localization;
using GitcgNetCord.MainApp.Commands.Autocompletes;
using GitcgNetCord.MainApp.Enums;
using GitcgNetCord.MainApp.Infrastructure.DeckScanning;
using GitcgNetCord.MainApp.Infrastructure.HoyolabServices;
using GitcgNetCord.MainApp.Models;
using GitcgSharp.Shared.DeckScanning;
using Microsoft.Extensions.Options;
using NetCord;
using NetCord.Rest;
using NetCord.Services.ApplicationCommands;

namespace GitcgNetCord.MainApp.Commands.Slash;

public static class DeckScanSlashCommand
{
    public static async Task ExecuteAsync(
        IDeckImageScannerService scannerService,
        DeckImageAttachmentDownloader attachmentDownloader,
        HoyolabDecoder decoder,
        DeckImageCreatorCollection deckImageCreatorCollection,
        IOptions<DeckImageScannerOptions> rawOptions,
        IBotLocaleResolver localeResolver,
        ApplicationCommandContext context,
        [SlashCommandParameter(Description = "In-game exported Genius Invokation TCG deck image (PNG, JPEG, or WebP).")]
        Attachment image,
        [SlashCommandParameter(Description = "Decode deck code type. Default: `ImageGameBackground`.")]
        SharingDecodeType type = SharingDecodeType.ImageGameBackground,
        [SlashCommandParameter(Description = "Validation rule. Default: `Playable`.")]
        SharingCodeValidationRuleType validationRule = SharingCodeValidationRuleType.Playable,
        [SlashCommandParameter(
            Description = "Language. Defaults to your bot language.",
            AutocompleteProviderType = typeof(LanguageAutocompleteProvider)
        )]
        string? lang = null
    )
    {
        await context.Interaction.SendResponseAsync(
            callback: InteractionCallback.DeferredMessage()
        );

        var locale = await localeResolver.ResolveInteractionAsync(
            context.User.Id,
            context.Interaction.GuildId,
            context.Interaction.UserLocale
        );
        var effectiveLang = string.IsNullOrWhiteSpace(lang)
            ? BotLocale.ToHoyolabLanguage(locale)
            : lang;

        var options = rawOptions.Value;
        var downloadResult = await attachmentDownloader.DownloadAsync(image, options);
        if (!downloadResult.Succeeded)
        {
            await context.Interaction.ModifyResponseAsync(message => message
                .WithFlags(MessageFlags.IsComponentsV2)
                .AddComponents([
                    DeckImageAttachmentDownloader.BuildErrorContainer(
                        "Unable to scan deck image",
                        downloadResult.ErrorMessage ?? "The attachment could not be downloaded."
                    )
                ])
            );
            return;
        }

        var scanResult = await scannerService.ScanAsync(new DeckImageScanRequest(
            ImageBytes: downloadResult.Bytes,
            ContentType: downloadResult.ContentType,
            FileName: downloadResult.FileName,
            Lang: effectiveLang
        ));

        if (!scanResult.Succeeded || string.IsNullOrWhiteSpace(scanResult.SharingCode))
        {
            await context.Interaction.ModifyResponseAsync(message => message
                .WithFlags(MessageFlags.IsComponentsV2)
                .AddComponents([
                    DeckImageAttachmentDownloader.BuildErrorContainer(
                        "Unable to scan deck image",
                        scanResult.ErrorMessage ?? "Could not recognize a valid exported deck image."
                    )
                ])
            );
            return;
        }

        var appEmojis = await context.Client.Rest.GetApplicationEmojisAsync(context.Client.Id);
        var emojis = appEmojis.ToSafeEmojiDictionary();

        await using var renderResult = await DeckSlashCommand.DecodeAndRenderDeckAsync(
            decoder,
            deckImageCreatorCollection,
            scanResult.SharingCode,
            type,
            validationRule,
            effectiveLang,
            emojis
        );

        if (!renderResult.Success || renderResult.ImageStream is null)
        {
            await context.Interaction.ModifyResponseAsync(message => message
                .WithFlags(MessageFlags.IsComponentsV2)
                .AddComponents([
                    DeckImageAttachmentDownloader.BuildErrorContainer(
                        "Scanned deck failed validation",
                        renderResult.ErrorMessage ?? "The encoded sharing code could not be validated."
                    )
                ])
            );
            return;
        }

        const string fileName = "deck.png";
        const string deckImageUrl = $"attachment://{fileName}";

        await context.Interaction.ModifyResponseAsync(message => message
            .WithFlags(MessageFlags.IsComponentsV2)
            .AddAttachments(new AttachmentProperties(fileName, renderResult.ImageStream))
            .AddComponents([
                DeckImageAttachmentDownloader.BuildDeckContainer(
                    title: renderResult.Title ?? "Scanned Deck",
                    deckImageUrl: deckImageUrl,
                    sharingCode: scanResult.SharingCode,
                    scanResult: scanResult
                )
            ])
        );
    }
}
