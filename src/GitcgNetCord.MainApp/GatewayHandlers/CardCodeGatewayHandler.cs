using System.Collections.Immutable;
using System.Text;
using System.Text.RegularExpressions;
using GitcgNetCord.MainApp.Commands.Interactions;
using GitcgNetCord.MainApp.Commands.Slash;
using GitcgNetCord.Core.Configuration;
using GitcgNetCord.MainApp.Configuration;
using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.MainApp.Entities.Repositories;
using GitcgNetCord.Core.Enums;
using GitcgNetCord.MainApp.Enums;
using GitcgNetCord.Core.Extensions;
using GitcgNetCord.Core.Localization;
using GitcgNetCord.MainApp.Extensions;
using GitcgNetCord.MainApp.Infrastructure.DeckScanning;
using GitcgNetCord.Core.Infrastructure.HoyolabServices;
using GitcgNetCord.MainApp.Infrastructure.HoyolabServices;
using GitcgSharp.Shared.DeckScanning;
using HoyolabHttpClient.Models.Interfaces;
using Microsoft.Extensions.Options;
using NetCord;
using NetCord.Gateway;
using NetCord.Hosting.Gateway;
using NetCord.Rest;
using Color = System.Drawing.Color;
using DeckImageCreatorCollection = GitcgNetCord.MainApp.Models.DeckImageCreatorCollection;
using IDeckImageCreationService = GitcgSharp.Shared.ImageCreators.Deck.Abstractions.IDeckImageCreationService;

namespace GitcgNetCord.MainApp.GatewayHandlers;

public partial class CardCodeGatewayHandler(
    GatewayClient client,
    HoyolabDecoder decoder,
    IOptions<CardCodeModuleOptions> rawOptions,
    IOptions<DeckImageScannerOptions> rawScannerOptions,
    DeckImageCreatorCollection deckImageCreatorCollection,
    IDeckImageScannerService deckImageScanner,
    DeckImageAttachmentDownloader attachmentDownloader,
    IServiceScopeFactory serviceScopeFactory,
    ILogger<CardCodeGatewayHandler> logger
) : IMessageCreateGatewayHandler
{
    private readonly CardCodeModuleOptions _options = rawOptions.Value;
    private readonly DeckImageScannerOptions _scannerOptions = rawScannerOptions.Value;

    public async ValueTask HandleAsync(Message message)
    {
        if (message.Author.IsBot)
            return;

        var dbChannel = await FindDbChannelAsync(message.ChannelId);

        var guildThread = message.Channel as GuildThread;

        if (dbChannel == null && guildThread == null)
            return;

        if (guildThread != null)
        {
            dbChannel = await FindDbChannelAsync(guildThread.ParentId);

            if (dbChannel == null)
                return;
        }

        var channel = message.Channel;
        if (channel == null)
            return;

        var contentBuilder = new StringBuilder();
        contentBuilder.AppendLine(message.Content);
        foreach (var snapshot in message.MessageSnapshots)
            contentBuilder.AppendLine(snapshot.Message.Content);

        var content = contentBuilder.ToString();

        var matches = await MatchesAsync(content);

        var count = matches.Items.Count;

        if (count == 0)
        {
            await HandleImageAttachmentsAsync(message, channel, guildThread, dbChannel);
            return;
        }

        await message.AddReactionAsync(
            emoji: new ReactionEmojiProperties("🔍")
        );

        var appEmojis = await client.Rest.GetApplicationEmojisAsync(
            applicationId: client.Id
        );
        var emojis = appEmojis.ToSafeEmojiDictionary();

        RestMessage? summaryMessage = null;
        var summaryEmbed = new EmbedProperties()
            .WithTitle("Sharing code list")
            .WithColor(Color.Purple.ToNetCordColor());

        if (count > 1)
        {
            summaryMessage = await message.ReplyAsync(
                replyMessage: new ReplyMessageProperties()
                    .WithEmbeds([summaryEmbed])
            );

            if (guildThread == null)
            {
                var id = Convert.ToBase64String(
                    BitConverter.GetBytes(message.Id)
                );

                channel = await summaryMessage.CreateGuildThreadAsync(
                    new GuildThreadFromMessageProperties(
                        name: $"Sharing code list #{id}"
                    )
                );
            }
        }

        IDeckImageCreationService deckImageCreator = dbChannel?.SharingDecodeType switch
        {
            SharingDecodeType.ImageGenshincards => deckImageCreatorCollection.Genshincards,
            _ => deckImageCreatorCollection.GameBackground
        };

        for (var i = 0; i < count; i++)
        {
            var deck = matches.Items[i].Deck;
            var sharingCode = matches.Items[i].SharingCode;

            var fileName = $"deck{i + 1}.png";
            var deckImageUrl = $"attachment://{fileName}";

            var deckEmojis = deck.RoleCards.Select(
                selector: x => emojis.GetEmojiOrFallback(x.Basic.ItemId.ToString())
            );
            var deckEmojisString = string.Join(
                separator: " ",
                values: deckEmojis
            );
            var roleCardString = string.Join(
                separator: ", ",
                values: deck.RoleCards.Select(x => x.Basic.Name)
            );

            var labelBuilder = new StringBuilder();
            if (count > 1) labelBuilder.Append($"{i + 1}/{count} - ");
            labelBuilder.Append($"{deckEmojisString} - {roleCardString}");
            var label = labelBuilder.ToString();

            await using var stream = await deckImageCreator.CreateImageAsync(deck);

            var deckMessage = new MessageProperties();
            if (count == 1)
            {
                deckMessage.MessageReference =
                    MessageReferenceProperties.Reply(
                        message.Id,
                        failIfNotExists: true
                    );
            }

            await channel.SendMessageAsync(
                message: deckMessage
                    .AddAttachments(new AttachmentProperties(
                        fileName: fileName,
                        stream: stream
                    ))
                    .AddEmbeds(new EmbedProperties()
                        .WithTitle(label)
                        .AddFields(
                            new EmbedFieldProperties()
                                .WithName("Sharing code")
                                .WithValue(sharingCode)
                        )
                        .WithImage(new EmbedImageProperties(deckImageUrl))
                        .WithColor(Color.Purple.ToNetCordColor())
                    )
                    .AddComponents(
                        new ActionRowProperties()
                        {
                            CopySharingCodeComponentInteraction
                                .CreateCopySharingCodeButton(sharingCode)
                        }
                    )
            );

            await UpdateSummaryMessageAsync();

            continue;

            async ValueTask UpdateSummaryMessageAsync()
            {
                if (summaryMessage == null)
                    return;

                summaryEmbed.AddFields(new EmbedFieldProperties()
                    .WithName(label)
                    .WithValue(sharingCode)
                );

                await summaryMessage.ModifyAsync(m => { m.WithEmbeds([summaryEmbed]); });
            }
        }

        await message.DeleteCurrentUserReactionAsync(
            emoji: new ReactionEmojiProperties("🔍")
        );

        await message.AddReactionAsync(
            emoji: new ReactionEmojiProperties("✅")
        );

        // await message.ReplyAsync(new ReplyMessageProperties()
        //     .WithEmbeds());
    }

    private async ValueTask HandleImageAttachmentsAsync(
        Message message,
        TextChannel channel,
        GuildThread? guildThread,
        DiscordCardCodeChannel? dbChannel
    )
    {
        var allAttachments = message.Attachments
            .Concat(message.MessageSnapshots.SelectMany(s => s.Message.Attachments))
            .ToArray();

        var selection = DeckImageAttachmentDownloader.SelectImageAttachments(allAttachments, _scannerOptions);
        var decision = DetermineImageScanAction(selection);

        if (decision == ImageScanAction.ReactFailure)
        {
            await message.AddReactionAsync(emoji: new ReactionEmojiProperties("❌"));
            return;
        }

        if (decision == ImageScanAction.IgnoreSilently)
            return;

        var searchingEmoji = new ReactionEmojiProperties("🔍");
        await message.AddReactionAsync(emoji: searchingEmoji);

        var removedSearching = false;
        try
        {
            var decodeType = dbChannel?.SharingDecodeType switch
            {
                SharingDecodeType.ImageGenshincards => SharingDecodeType.ImageGenshincards,
                _ => SharingDecodeType.ImageGameBackground
            };

            string resolvedLocale;
            await using (var scope = serviceScopeFactory.CreateAsyncScope())
            {
                var localeResolver = scope.ServiceProvider.GetRequiredService<IBotLocaleResolver>();
                resolvedLocale = await localeResolver.ResolveGatewayAsync(message.Author.Id, message.GuildId);
            }
            var cardLang = BotLocale.ToHoyolabLanguage(resolvedLocale);

            var scannedDecks = await ScanValidDecksAsync(
                selection.SupportedAttachments,
                message.ChannelId,
                decodeType,
                cardLang
            );

            try
            {
                if (scannedDecks.Count == 0)
                {
                    await message.DeleteCurrentUserReactionAsync(emoji: searchingEmoji);
                    removedSearching = true;
                    await message.AddReactionAsync(emoji: new ReactionEmojiProperties("❌"));
                    return;
                }

                await PublishScannedDecksAsync(message, channel, guildThread, scannedDecks);

                await message.DeleteCurrentUserReactionAsync(emoji: searchingEmoji);
                removedSearching = true;
                await message.AddReactionAsync(emoji: new ReactionEmojiProperties("✅"));
            }
            finally
            {
                foreach (var (_, renderResult) in scannedDecks)
                {
                    await renderResult.DisposeAsync();
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed while scanning deck image attachment(s) in channel {ChannelId}.", message.ChannelId);
            await CleanupReactionsAfterErrorAsync(message, searchingEmoji, removedSearching);
        }
    }

    private async Task<List<(DeckImageScanResult Scan, DeckSlashCommand.DeckDecodeRenderResult Render)>> ScanValidDecksAsync(
        IReadOnlyList<Attachment> attachments,
        ulong channelId,
        SharingDecodeType decodeType,
        string cardLang = "en-us"
    )
    {
        var appEmojis = await client.Rest.GetApplicationEmojisAsync(applicationId: client.Id);
        var emojis = appEmojis.ToSafeEmojiDictionary();
        var scannedDecks = new List<(DeckImageScanResult Scan, DeckSlashCommand.DeckDecodeRenderResult Render)>();

        foreach (var attachment in attachments)
        {
            var download = await attachmentDownloader.DownloadAsync(attachment, _scannerOptions);
            if (!download.Succeeded)
            {
                logger.LogDebug(
                    "Skipped cardcode attachment {FileName} in channel {ChannelId}: {Error}",
                    attachment.FileName,
                    channelId,
                    download.ErrorMessage
                );
                continue;
            }

            var scanResult = await deckImageScanner.ScanAsync(new DeckImageScanRequest(
                ImageBytes: download.Bytes,
                ContentType: download.ContentType,
                FileName: download.FileName,
                Lang: cardLang
            ));

            if (!scanResult.Succeeded || string.IsNullOrWhiteSpace(scanResult.SharingCode))
            {
                logger.LogDebug(
                    "Attachment {FileName} in channel {ChannelId} did not match a valid deck ({Reason}).",
                    attachment.FileName,
                    channelId,
                    scanResult.FailureReason
                );
                continue;
            }

            var renderResult = await DeckSlashCommand.DecodeAndRenderDeckAsync(
                decoder,
                deckImageCreatorCollection,
                scanResult.SharingCode,
                decodeType,
                SharingCodeValidationRuleType.Playable,
                cardLang,
                emojis
            );

            if (!renderResult.Success || renderResult.ImageStream is null)
            {
                await renderResult.DisposeAsync();
                continue;
            }

            scannedDecks.Add((scanResult, renderResult));
        }

        return scannedDecks;
    }

    private static async Task PublishScannedDecksAsync(
        Message message,
        TextChannel channel,
        GuildThread? guildThread,
        IReadOnlyList<(DeckImageScanResult Scan, DeckSlashCommand.DeckDecodeRenderResult Render)> scannedDecks
    )
    {
        var targetChannel = channel;
        RestMessage? summaryMessage = null;
        var summaryLines = new List<string> { "## Scanned deck list" };

        if (scannedDecks.Count > 1)
        {
            summaryMessage = await message.ReplyAsync(
                replyMessage: new ReplyMessageProperties()
                    .WithFlags(MessageFlags.IsComponentsV2)
                    .AddComponents([
                        new ComponentContainerProperties()
                            .WithAccentColor(Color.Purple.ToNetCordColor())
                            .AddComponents(new TextDisplayProperties(string.Join('\n', summaryLines)))
                    ])
            );

            if (guildThread == null)
            {
                var id = Convert.ToBase64String(BitConverter.GetBytes(message.Id));
                targetChannel = await summaryMessage.CreateGuildThreadAsync(
                    new GuildThreadFromMessageProperties(name: $"Scanned deck list #{id}")
                );
            }
        }

        for (var i = 0; i < scannedDecks.Count; i++)
        {
            var (scanResult, renderResult) = scannedDecks[i];
            var sharingCode = scanResult.SharingCode!;
            var fileName = $"deck{i + 1}.png";
            var label = scannedDecks.Count > 1
                ? $"{i + 1}/{scannedDecks.Count} - {renderResult.Title}"
                : renderResult.Title ?? "Scanned Deck";

            var deckMessage = new MessageProperties()
                .WithFlags(MessageFlags.IsComponentsV2)
                .AddAttachments(new AttachmentProperties(fileName, renderResult.ImageStream!))
                .AddComponents([
                    DeckImageAttachmentDownloader.BuildDeckContainer(
                        title: label,
                        deckImageUrl: $"attachment://{fileName}",
                        sharingCode: sharingCode,
                        scanResult: scanResult
                    )
                ]);

            if (scannedDecks.Count == 1)
            {
                deckMessage.MessageReference = MessageReferenceProperties.Reply(message.Id, failIfNotExists: true);
            }

            await targetChannel.SendMessageAsync(message: deckMessage);

            if (summaryMessage != null)
            {
                var warningMarker = scanResult.NeedsReview ? " ⚠️" : string.Empty;
                summaryLines.Add($"- {label}{warningMarker}: `{sharingCode}`");
                await summaryMessage.ModifyAsync(m =>
                {
                    m.WithFlags(MessageFlags.IsComponentsV2)
                        .WithComponents([
                            new ComponentContainerProperties()
                                .WithAccentColor(Color.Purple.ToNetCordColor())
                                .AddComponents(new TextDisplayProperties(string.Join('\n', summaryLines)))
                        ]);
                });
            }
        }
    }

    private static async Task CleanupReactionsAfterErrorAsync(
        Message message,
        ReactionEmojiProperties searchingEmoji,
        bool removedSearching
    )
    {
        if (!removedSearching)
        {
            try
            {
                await message.DeleteCurrentUserReactionAsync(emoji: searchingEmoji);
            }
            catch
            {
                // Ignore cleanup failures if reaction was already removed or message deleted.
            }
        }

        try
        {
            await message.AddReactionAsync(emoji: new ReactionEmojiProperties("❌"));
        }
        catch
        {
            // Ignore reaction failures on deleted/restricted messages.
        }
    }

    internal enum ImageScanAction
    {
        Scan,
        ReactFailure,
        IgnoreSilently
    }

    internal static ImageScanAction DetermineImageScanAction(AttachmentSelectionResult selection)
    {
        if (selection.TotalImageLikeCount == 0)
            return ImageScanAction.ReactFailure;

        if (selection.ExceedsMessageLimit)
            return ImageScanAction.IgnoreSilently;

        if (selection.SupportedAttachments.Count == 0)
            return ImageScanAction.ReactFailure;

        return ImageScanAction.Scan;
    }

    internal static bool ShouldScanImageAttachments(int validTextCodeCount) => validTextCodeCount == 0;

    private async ValueTask<DiscordCardCodeChannel?>
        FindDbChannelAsync(ulong? channelId)
    {
        await using var scope = serviceScopeFactory.CreateAsyncScope();
        var cardCodeChannelService = scope.ServiceProvider
            .GetRequiredService<DiscordCardCodeChannelService>();

        var dbChannel = await cardCodeChannelService
            .FindAsync(channelId);

        return dbChannel;
    }

    [Obsolete]
    private bool IsCardCodeChannel(ulong channelId)
    {
        return _options.CardCodeChannels.Contains(channelId);
    }

    private async Task<MatchesResult>
        MatchesAsync(string input, int limit = 20)
    {
        var matches = SharingCodeRegex().Matches(input);

        List<ItemResult> items = [];

        var count = 0;
        foreach (Match match in matches)
        {
            var sharingCode = match.Value;

            var result = await decoder.DecodeAsync(sharingCode);

            var added = false;
            if (result.Validate.Succeeded)
            {
                var deck = result.Deck;
                items.Add(new ItemResult(deck, sharingCode));
                added = true;
            }

            if (added && ++count >= limit) break;
        }

        return new MatchesResult(items);
    }

    private record MatchesResult(
        List<ItemResult> Items
    );

    private record ItemResult(
        IDeckData Deck,
        string SharingCode
    );

    [GeneratedRegex(@"[A-Za-z0-9+\/]{68}")]
    private static partial Regex SharingCodeRegex();
}